using System.Security.Claims;
using Npgsql;

namespace MagicOnline.GameApi;

public sealed class OperationMessages(Database db)
{
    public sealed record Letter(long Id,string Kind,string Subject,string Body,DateTimeOffset SentAt,DateTimeOffset ExpiresAt,bool Popup,bool Read,long TicketId,
        string RewardCurrency,long RewardAmount,bool RewardClaimed);
    public static void Map(WebApplication app)
    {
        var g=app.MapGroup("/api/me/messages").RequireAuthorization();
        static Guid Id(ClaimsPrincipal p)=>Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
        g.MapGet("",async (ClaimsPrincipal p,OperationMessages s)=>new { Rows=await s.List(Id(p)) });
        g.MapGet("/{id:long}",async (ClaimsPrincipal p,OperationMessages s,long id)=>
            (await s.List(Id(p),id)).FirstOrDefault()??throw new ApiFault(404,"MessageNotFound"));
        g.MapPost("/{id:long}/read",async (ClaimsPrincipal p,OperationMessages s,long id,bool? popup)=>{
            await s.Read(Id(p),id,false,popup==true);return Results.NoContent();});
        g.MapPost("/read-all",async (ClaimsPrincipal p,OperationMessages s,long through)=>{
            await s.Read(Id(p),through,true,false);return Results.NoContent();});
    }
    internal const string Visible="m.withdrawn_at IS NULL AND m.expires_at>now()";
    public async Task<List<Letter>> List(Guid user,long? id=null)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,$"""
            SELECT m.id,m.kind,m.subject,m.body,m.sent_at,m.expires_at,m.popup,r.read_at IS NOT NULL,coalesce(m.ticket_id,0),
                   coalesce(p.currency_name,''),coalesce(p.reward_val,0),p.claimed_at IS NOT NULL
            FROM operation_messages m JOIN operation_message_recipients r ON m.id=r.message_id
            LEFT JOIN user_post_reward p ON p.post_id=r.reward_post_id AND p.user_id=r.user_id
            WHERE r.user_id=$1 AND {Visible} AND ($2::bigint IS NULL OR m.id=$2)
            ORDER BY m.id DESC
            """,user,(object?)id??DBNull.Value);
        await using var r=await cmd.ExecuteReaderAsync();
        var rows=new List<Letter>();
        while(await r.ReadAsync())rows.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),
            r.GetDateTime(4),r.GetDateTime(5),r.GetBoolean(6),r.GetBoolean(7),r.GetInt64(8),
            r.GetString(9),r.GetInt64(10),r.GetBoolean(11)));
        return rows;
    }
    async Task Read(Guid user,long id,bool all,bool popup)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,$"""
            UPDATE operation_message_recipients r SET read_at=coalesce(read_at,now()),
                popup_at=CASE WHEN $4 THEN coalesce(popup_at,now()) ELSE popup_at END
            FROM operation_messages m WHERE r.user_id=$1 AND r.message_id=m.id AND {Visible}
              AND (m.id=$2 OR ($3 AND m.id<$2)) AND EXISTS(
                  SELECT FROM operation_message_recipients WHERE user_id=$1 AND message_id=$2)
            """,user,id,all,popup);
        if(await cmd.ExecuteNonQueryAsync()==0&&!all)throw new ApiFault(404,"MessageNotFound");
    }
    // Serialize allocation per recipient so read-all cannot consume a later, still uncommitted delivery.
    public static async Task<long> Send(NpgsqlConnection c,Guid admin,Guid user,string kind,string subject,
        string body,bool popup,string reason,DateTime expiry,Guid key,string trace)
    {
        await using(var check=Database.Command(c,"SELECT id FROM users WHERE id=$1 AND NOT disabled AND deleted_at IS NULL FOR UPDATE",user))
            if(await check.ExecuteScalarAsync()==null)throw new ApiFault(409,"사용할 수 없는 회원입니다.");
        await using var send=Database.Command(c,"""
            INSERT INTO operation_messages AS m(kind,subject,body,popup,reason,expires_at,sender,request_key)
            VALUES($1,$2,$3,$4,$5,$6,$7,$8) ON CONFLICT(request_key) DO NOTHING RETURNING id
            """,kind,subject,body,popup,reason,expiry,admin,key);
        if(await send.ExecuteScalarAsync() is not long id){
            await using var retry=Database.Command(c,"""
                SELECT m.id FROM operation_messages m JOIN operation_message_recipients r ON r.message_id=m.id
                WHERE m.request_key=$1 AND r.user_id=$2 AND m.sender=$3 AND m.kind=$4 AND m.subject=$5
                AND m.body=$6 AND m.popup=$7 AND m.reason=$8 AND m.expires_at=$9
                AND NOT EXISTS(SELECT FROM message_batches b WHERE b.message_id=m.id)
                """,key,user,admin,kind,subject,body,popup,reason,expiry);
            return await retry.ExecuteScalarAsync() is long old?old:throw new ApiFault(409,"이미 사용된 요청 번호입니다.");
        }
        await using var deliver=Database.Command(c,"INSERT INTO operation_message_recipients(user_id,message_id) VALUES($1,$2)",user,id);
        await deliver.ExecuteNonQueryAsync();
        await using var audit=Database.Command(c,"""
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,reason,after_value)
            VALUES($1,'MessageSent',$2,$3,$4,jsonb_build_object('messageId',$5::bigint,'kind',$6::text))
            """,admin,user.ToString(),trace,reason,id,kind);
        await audit.ExecuteNonQueryAsync();
        return id;
    }
}
