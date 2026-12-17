using System.Security.Claims;
using Npgsql;

namespace MagicOnline.GameApi;

public enum PushResult { Delivered, Unregistered, Retry, Rejected }
public interface IPushGateway
{
    string? Project {get;}
    Task<PushResult> Send(string token,Guid binding,long message,long delivery,CancellationToken cancellation);
}

public sealed class PushDelivery(Database db,IPushGateway gateway)
{
    public sealed record Device(Guid Installation,Guid Binding,string Token,string Project);
    public static void Map(WebApplication app)
    {
        var group=app.MapGroup("/api/me/push").RequireAuthorization();
        static Guid Session(ClaimsPrincipal p)=>Guid.Parse(p.FindFirstValue("session")!);
        group.MapGet("",(IPushGateway g)=>new {Enabled=g.Project!=null,Project=g.Project??""});
        group.MapPost("",async (ClaimsPrincipal p,Device d,PushDelivery service)=>{
            await service.Register(Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!),Session(p),d);
            return Results.NoContent();
        });
        group.MapDelete("",async (ClaimsPrincipal p,PushDelivery service)=>{
            await service.Remove(Session(p));
            return Results.NoContent();
        });
    }

    public async Task Register(Guid user,Guid session,Device d)
    {
        if(gateway.Project==null || d.Project!=gateway.Project)throw new ApiFault(409,"PushUnavailable");
        if(d.Installation==Guid.Empty||d.Binding==Guid.Empty||d.Token is not {Length:>=20 and <=4096} ||
            d.Token.Any(ch=>ch<33||ch>126))throw new ApiFault(400,"InvalidPushDevice");
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        await using(var q=Database.Command(c,"""
            SELECT id FROM auth_sessions WHERE id=$1 AND user_id=$2 AND NOT revoked AND refresh_expires>now() FOR UPDATE
            """,session,user))
            if(await q.ExecuteScalarAsync()==null)throw new ApiFault(401,"InvalidToken");
        await using(var gate=Database.Command(c,"SELECT pg_advisory_xact_lock(hashtextextended($1,44))",d.Installation.ToString()))
            await gate.ExecuteNonQueryAsync();
        // Drop pending pushes for a previous account before rebinding an installation.
        await using(var drop=Database.Command(c,"""
            DELETE FROM push_devices
            WHERE (installation=$1 OR token=$2 OR session_id=$3)
                AND (installation<>$1 OR user_id<>$4 OR binding<>$5)
            """,d.Installation,d.Token,session,user,d.Binding))
            await drop.ExecuteNonQueryAsync();
        await using var upsert=Database.Command(c,"""
            INSERT INTO push_devices(installation,user_id,session_id,binding,token)
            VALUES($1,$2,$3,$4,$5)
            ON CONFLICT(installation) DO UPDATE SET token=excluded.token,session_id=excluded.session_id,refreshed_at=now()
            WHERE push_devices.user_id=excluded.user_id AND push_devices.binding=excluded.binding
            """,d.Installation,user,session,d.Binding,d.Token);
        if(await upsert.ExecuteNonQueryAsync()!=1)throw new ApiFault(409,"PushBindingChanged");
        await tx.CommitAsync();
    }
    public async Task Remove(Guid session)
    {
        await using var cmd=db.Source.CreateCommand("DELETE FROM push_devices WHERE session_id=$1");
        cmd.Parameters.AddWithValue(session);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<bool> Dispatch(CancellationToken cancellation)
    {
        if(gateway.Project==null)return false;
        await using var c=await db.Source.OpenConnectionAsync(cancellation);
        // Lease one item. No transaction is held while contacting Firebase.
        await using var claim=Database.Command(c,"""
            WITH work AS (
                SELECT id FROM push_outbox WHERE finished_at IS NULL AND due_at<=now()
                ORDER BY due_at,id LIMIT 1 FOR UPDATE SKIP LOCKED
            )
            UPDATE push_outbox o SET due_at=now()+interval '2 minutes',attempts=attempts+1
            FROM work w WHERE o.id=w.id RETURNING o.id,o.attempts
            """);
        long id;int attempt;
        await using(var r=await claim.ExecuteReaderAsync(cancellation)){
            if(!await r.ReadAsync(cancellation))return false;
            id=r.GetInt64(0);attempt=r.GetInt32(1);
        }
        await using var lookup=Database.Command(c,$"""
            SELECT d.token,d.binding,m.id FROM push_outbox o
            JOIN push_devices d ON d.binding=o.binding
            JOIN auth_sessions s ON s.id=d.session_id AND s.user_id=d.user_id
            JOIN users u ON u.id=d.user_id
            JOIN operation_messages m ON m.id=o.message_id
            JOIN operation_message_recipients r ON r.message_id=m.id AND r.user_id=d.user_id
            WHERE o.id=$1 AND NOT s.revoked AND s.refresh_expires>now() AND NOT u.disabled
              AND u.deleted_at IS NULL AND r.read_at IS NULL AND {OperationMessages.Visible}
              AND m.sent_at>now()-interval '24 hours'
            """,id);
        string? token=null;Guid binding=default;long message=0;
        await using(var r=await lookup.ExecuteReaderAsync(cancellation))
            if(await r.ReadAsync(cancellation)){token=r.GetString(0);binding=r.GetGuid(1);message=r.GetInt64(2);}
        var result=PushResult.Rejected;
        if(token!=null && attempt<=5){
            try {result=await gateway.Send(token,binding,message,id,cancellation);}
            catch(Exception) when(!cancellation.IsCancellationRequested){result=PushResult.Retry;}
        }
        if(result==PushResult.Unregistered){
            await using var revoke=Database.Command(c,"DELETE FROM push_devices WHERE binding=$1 AND token=$2",binding,token!);
            await revoke.ExecuteNonQueryAsync(cancellation);
        }
        bool retry=result==PushResult.Retry && attempt<5;
        await using var finish=Database.Command(c,"""
            UPDATE push_outbox SET result=$2,finished_at=CASE WHEN $3 THEN NULL ELSE now() END,
                due_at=now()+$4*interval '1 second' WHERE id=$1 AND attempts=$5
            """,id,token==null?"Skipped":retry?"Retry":result==PushResult.Retry?"Failed":result.ToString(),
            retry,60*(1<<Math.Min(attempt-1,4)),attempt);
        await finish.ExecuteNonQueryAsync(cancellation);
        return true;
    }
}

public sealed class PushWorker(Database db,IPushGateway gateway,PushDelivery queue,ILogger<PushWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        DateTime cleanup=DateTime.MinValue;
        while(!token.IsCancellationRequested){
            try{
                if(cleanup<=DateTime.UtcNow){
                    await using var prune=db.Source.CreateCommand("""
                        DELETE FROM push_devices d WHERE NOT EXISTS (
                            SELECT FROM auth_sessions s JOIN users u ON u.id=s.user_id WHERE s.id=d.session_id
                            AND NOT s.revoked AND s.refresh_expires>now() AND NOT u.disabled AND u.deleted_at IS NULL);
                        DELETE FROM push_outbox WHERE finished_at<now()-interval '7 days';
                        """);
                    await prune.ExecuteNonQueryAsync(token);
                    cleanup=DateTime.UtcNow.AddHours(1);
                }
                if(gateway.Project!=null && await queue.Dispatch(token))continue;
            }catch(Exception e) when(!token.IsCancellationRequested){log.LogWarning("Push delivery deferred ({Type})",e.GetType().Name);}
            await Task.Delay(TimeSpan.FromSeconds(gateway.Project==null?3600:5),token);
        }
    }
}
