using System.Security.Claims;
using Npgsql;
using MagicOnline.MatchSettlement;

namespace MagicOnline.GameApi;

public sealed class ServiceOperations(Database db)
{
    public sealed record Window(long Id,string Scope,bool Emergency,string Message,DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,DateTimeOffset StopMatchesAt,int Revision,bool Active);
    public sealed record Notice(long Id,string Title,string Body,int Priority,bool Pinned,bool LoginPopup,
        DateTimeOffset StartsAt,DateTimeOffset EndsAt,DateTimeOffset UpdatedAt,int Version,bool Read);
    public sealed record PlayUpdate(int LatestCode,int MinimumCode,string Message);
    public sealed record Status(DateTimeOffset ServerTime,string State,string[] BlockedFeatures,
        Window[] Windows,int RetryAfterSeconds,PlayUpdate? AndroidPlayUpdate);

    public static void Map(WebApplication app)
    {
        static Guid Id(ClaimsPrincipal p) => Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
        app.MapGet("/api/operations/status",(ServiceOperations service)=>service.Current());
        app.MapGet("/api/announcements",async (ServiceOperations service)=>new { Rows = await service.List(null) });
        app.MapGet("/api/announcements/{id:long}",async (long id,ServiceOperations service)=>
            (await service.List(null,id)).SingleOrDefault() ?? throw new ApiFault(404,"NoticeNotFound"));
        app.MapGet("/api/me/announcements",async (ClaimsPrincipal p,ServiceOperations service)=>
            new { Rows = await service.List(Id(p)) }).RequireAuthorization();
        app.MapPost("/api/me/announcements/{id:long}/read",async (ClaimsPrincipal p,long id,int version,
            bool? popup,ServiceOperations service)=>{
            await service.Read(Id(p),id,version,popup==true);
            return Results.NoContent();
        }).RequireAuthorization();
        app.MapGet("/api/me/notifications/summary",(ClaimsPrincipal p,ServiceOperations service)=>
            service.Summary(Id(p))).RequireAuthorization();
    }

    async Task<object> Summary(Guid user)
    {
        await using var cmd=db.Source.CreateCommand($"""
            SELECT
                (SELECT count(*) FROM announcements a
                 WHERE a.status='Published' AND a.starts_at<=now() AND a.ends_at>now()
                   AND NOT EXISTS (SELECT FROM announcement_reads r WHERE r.user_id=$1
                     AND r.announcement_id=a.id AND r.display_version=a.display_version)),
                (SELECT count(*) FROM support_tickets t WHERE t.user_id=$1 AND EXISTS
                    (SELECT FROM support_replies WHERE ticket_id=t.id AND admin_id IS NOT NULL AND read_at IS NULL)),
                (SELECT count(*) FROM operation_message_recipients r JOIN operation_messages m ON m.id=r.message_id
                 WHERE r.user_id=$1 AND r.read_at IS NULL AND {OperationMessages.Visible})
            """);
        cmd.Parameters.AddWithValue(user);
        await using var r=await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        return new { UnreadAnnouncements=r.GetInt64(0), UnreadAnswers=r.GetInt64(1), UnreadMessages=r.GetInt64(2) };
    }

    public async Task<Status> Current()
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"""
            WITH t AS (SELECT statement_timestamp() AS ts)
            SELECT ts, operation_blocked('All',ts), operation_blocked('NewMatch',ts),operation_blocked('Shop',ts),
                w.id,w.scope,w.emergency,w.message,w.starts_at,w.ends_at,w.stop_matches_at,w.revision,
                (SELECT min(edge) FROM maintenance_windows m,
                    LATERAL unnest(ARRAY[m.notify_at,m.starts_at-interval '10 minutes',m.stop_matches_at,m.starts_at,m.ends_at]) edge
                    WHERE m.stopped_at IS NULL AND edge>ts),
                u.latest_code,u.minimum_code,u.message
            FROM t LEFT JOIN maintenance_windows w ON w.stopped_at IS NULL AND w.notify_at<=ts AND w.ends_at>ts
            LEFT JOIN android_play_update u ON u.singleton
            ORDER BY (w.scope='All' AND w.starts_at<=ts) DESC,w.emergency DESC,
                (w.starts_at<=ts) DESC,w.starts_at,w.id
            """);
        await using var r=await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        DateTimeOffset now=r.GetDateTime(0);
        var flags=new List<string>();
        if(r.GetBoolean(1))flags.Add("All");
        if(r.GetBoolean(2))flags.Add("NewMatch");
        if(r.GetBoolean(3))flags.Add("Shop");
        int retry=r.IsDBNull(12)?30:Math.Clamp((int)Math.Ceiling((r.GetDateTime(12)-now.UtcDateTime).TotalSeconds),1,30);
        var update=r.IsDBNull(13)?null:new PlayUpdate(r.GetInt32(13),r.GetInt32(14),r.GetString(15));
        var windows=new List<Window>();
        do {
            if(!r.IsDBNull(4)) windows.Add(new(r.GetInt64(4),r.GetString(5),r.GetBoolean(6),r.GetString(7),
                r.GetDateTime(8),r.GetDateTime(9),r.GetDateTime(10),r.GetInt32(11),r.GetDateTime(8)<=now.UtcDateTime));
        } while(await r.ReadAsync());
        return new(now,flags.Contains("All")?"Maintenance":windows.Any(w=>w.Active)?"Partial":
            windows.Count>0?"Scheduled":"Normal",flags.ToArray(),windows.ToArray(),retry,update);
    }

    public async Task<List<Notice>> List(Guid? user,long? id=null)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"""
            SELECT a.id,a.title,a.body,a.priority,a.pinned,a.login_popup,a.starts_at,a.ends_at,a.updated_at,
                   a.display_version,r.read_at IS NOT NULL
            FROM announcements a LEFT JOIN announcement_reads r
              ON r.user_id=$1::uuid AND r.announcement_id=a.id AND r.display_version=a.display_version
            WHERE a.status='Published' AND a.starts_at<=now() AND a.ends_at>now()
              AND ($2::bigint IS NULL OR a.id=$2)
            ORDER BY a.pinned DESC,a.priority DESC,a.starts_at DESC,a.id DESC
            """,(object?)user??DBNull.Value,(object?)id??DBNull.Value);
        await using var r=await cmd.ExecuteReaderAsync();
        var list=new List<Notice>();
        while(await r.ReadAsync())list.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetInt16(3),
            r.GetBoolean(4),r.GetBoolean(5),r.GetDateTime(6),r.GetDateTime(7),r.GetDateTime(8),r.GetInt32(9),r.GetBoolean(10)));
        return list;
    }

    public async Task Read(Guid user,long id,int version,bool popup)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"""
            INSERT INTO announcement_reads(user_id,announcement_id,display_version,popup_at)
            SELECT $1,id,display_version,CASE WHEN $4 THEN now() END FROM announcements
            WHERE id=$2 AND display_version=$3 AND status='Published' AND starts_at<=now() AND ends_at>now()
            ON CONFLICT(user_id,announcement_id,display_version)
            DO UPDATE SET popup_at=coalesce(announcement_reads.popup_at,excluded.popup_at)
            """,user,id,version,popup);
        if(await cmd.ExecuteNonQueryAsync()==0)throw new ApiFault(404,"NoticeNotFound");
    }

    public const string GateSql="SELECT operation_blocked($1,clock_timestamp())";
    public static async Task Require(NpgsqlConnection c,string feature)
    {
        await using var gate=Database.Command(c,GateSql,feature);
        if(await gate.ExecuteScalarAsync() is true) throw new ApiFault(503,"Maintenance");
    }
    public static void RequireMatch(NpgsqlConnection c)
    {
        using var gate=Database.Command(c,GateSql,"NewMatch");
        if(gate.ExecuteScalar() is true)throw new ApiFault(503,"Maintenance");
    }
    // Login/registration only. Token renewal, provider callbacks and game recovery must remain available.
    public static async Task CheckLogin(HttpContext ctx,RequestDelegate next)
    {
        string path=(ctx.Request.Path.Value??"").TrimEnd('/').ToLowerInvariant();
        if(HttpMethods.IsPost(ctx.Request.Method) && (path is "/api/auth/login" or "/api/auth/guest" or "/api/auth/register" ||
            path.StartsWith("/api/social/") && (path.EndsWith("/begin")||path.EndsWith("/begin-auto"))))
        {
            await using var c=await ctx.RequestServices.GetRequiredService<Database>().Source.OpenConnectionAsync();
            await Require(c,"All");
        }
        await next(ctx);
    }
}
