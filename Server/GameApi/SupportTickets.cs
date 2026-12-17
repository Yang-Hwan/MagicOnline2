using System.Security.Claims;
using Npgsql;

namespace MagicOnline.GameApi;

public sealed class SupportTickets(Database db)
{
    public static readonly string[] Categories=["게임 오류","경기 결과·순위","코인·보상","결제·환불","계정·로그인","불량 사용자 신고","건의","기타"];
    public static string Status(string state)=>state switch{"Open"=>"접수","Working"=>"처리 중","Answered"=>"답변 완료","Closed"=>"종료",_=>"전체"};
    public sealed record Input(Guid RequestKey,string Category,string Subject,string Body,string? MatchId,long MessageId,long PreviousId,string? Device);
    public sealed record Follow(Guid RequestKey,string Body);
    public sealed record Ticket(long Id,string Category,string Subject,string State,DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt,string? MatchId,bool Unread,int Revision);
    public sealed record Reply(long Id,string Body,bool Staff,DateTimeOffset CreatedAt);
    public sealed record Game(string Id,int Ball,string Hall,string Result,DateTimeOffset PlayedAt);

    public static void Map(WebApplication app)
    {
        static Guid User(ClaimsPrincipal p)=>Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var g=app.MapGroup("/api/me/support").RequireAuthorization();
        g.MapGet("/matches",async (ClaimsPrincipal p,SupportTickets s)=>new {Rows=await s.Recent(User(p))});
        g.MapPost("/tickets",async (ClaimsPrincipal p,Input input,SupportTickets s)=>new {Id=await s.Create(User(p),input)});
        g.MapGet("/tickets",async (ClaimsPrincipal p,SupportTickets s)=>new {Rows=await s.List(User(p))});
        g.MapGet("/tickets/{id:long}",async (ClaimsPrincipal p,long id,SupportTickets s)=>{
            var ticket=(await s.List(User(p),id)).SingleOrDefault()??throw new ApiFault(404,"TicketNotFound");
            return new {Ticket=ticket,Rows=await s.Thread(User(p),id)};
        });
        g.MapPost("/tickets/{id:long}/read",async (ClaimsPrincipal p,long id,long through,SupportTickets s)=>{
            await s.Mark(User(p),id,through);return Results.NoContent();});
        g.MapPost("/tickets/{id:long}/replies",async (ClaimsPrincipal p,long id,Follow input,SupportTickets s)=>{
            await s.Append(User(p),id,input);return Results.NoContent();});
    }
    async Task<List<Game>> Recent(Guid owner)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var q=Database.Command(c,"""
            SELECT m.id,(m.state->'Registration'->>'Ball')::integer,
                   coalesce('경기장 '||(m.state->'Registration'->>'HallId'),'경기장'),
                   CASE WHEN m.user_a=$1 THEN r.data->>'ResultA' ELSE r.data->>'ResultB' END,r.settled_at,
                   m.state->'Registration'->>'RulesSnapshot'
            FROM matches m JOIN settlement_receipts r ON r.match_id=m.id
            WHERE (m.user_a=$1 OR m.user_b=$1) ORDER BY r.settled_at DESC,m.id LIMIT 30
            """,owner);
        await using var r=await q.ExecuteReaderAsync();var list=new List<Game>();
        while(await r.ReadAsync()){
            string hall=r.GetString(2);
            if(!r.IsDBNull(5)){
                try{
                    using var doc=System.Text.Json.JsonDocument.Parse(r.GetString(5));
                    if(doc.RootElement.ValueKind==System.Text.Json.JsonValueKind.Object &&
                        doc.RootElement.TryGetProperty("HallName",out var name) &&
                        name.ValueKind==System.Text.Json.JsonValueKind.String && name.GetString() is {Length:>0} text)hall=text;
                }catch(System.Text.Json.JsonException){ /* Historical snapshots can contain plain text. */ }
            }
            list.Add(new(r.GetString(0),r.GetInt32(1),hall,
                (r.IsDBNull(3)?"":r.GetString(3)) switch{"Win"=>"승리","Lose"=>"패배","Draw"=>"무승부",_=>"무효"},r.GetDateTime(4)));
        }
        return list;
    }
    public async Task<List<Ticket>> List(Guid owner,long? id=null)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"""
            SELECT t.id,category,subject,state,created_at,updated_at,match_id,
               EXISTS(SELECT FROM support_replies WHERE ticket_id=t.id AND admin_id IS NOT NULL AND read_at IS NULL),revision
            FROM support_tickets t WHERE user_id=$1 AND ($2::bigint IS NULL OR t.id=$2)
            ORDER BY updated_at DESC,t.id DESC
            """,owner,(object?)id??DBNull.Value);
        var rows=new List<Ticket>();await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync())rows.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),
            r.GetDateTime(4),r.GetDateTime(5),r.IsDBNull(6)?null:r.GetString(6),r.GetBoolean(7),r.GetInt32(8)));
        return rows;
    }
    public async Task<List<Reply>> Thread(Guid owner,long id)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"""
            SELECT r.id,r.body,r.admin_id IS NOT NULL,r.created_at FROM support_replies r
            JOIN support_tickets t ON t.id=r.ticket_id WHERE t.user_id=$1 AND t.id=$2 ORDER BY r.id
            """,owner,id);
        var list=new List<Reply>();await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync())list.Add(new(r.GetInt64(0),r.GetString(1),r.GetBoolean(2),r.GetDateTime(3)));
        return list;
    }
    async Task Mark(Guid owner,long id,long through)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"""
            UPDATE support_replies r SET read_at=coalesce(read_at,now()) FROM support_tickets t
            WHERE t.id=$1 AND t.user_id=$2 AND r.ticket_id=t.id AND r.id<=$3 AND r.admin_id IS NOT NULL
              AND EXISTS(SELECT FROM support_replies WHERE ticket_id=t.id AND id=$3)
            """,id,owner,through);
        if(await cmd.ExecuteNonQueryAsync()==0)throw new ApiFault(404,"ReplyNotFound");
    }
    static void Validate(Guid key,string? body)
    {
        if(key==Guid.Empty||string.IsNullOrWhiteSpace(body)||body.Length>2000)throw new ApiFault(400,"InvalidTicket");
    }
    public async Task<long> Create(Guid user,Input data)
    {
        Validate(data.RequestKey,data.Body);
        if(!Categories.Contains(data.Category)||string.IsNullOrWhiteSpace(data.Subject)||data.Subject.Length>100||
            data.Device?.Length>180||data.MatchId?.Length>64||data.MessageId<0||data.PreviousId<0)throw new ApiFault(400,"InvalidTicket");
        await using var c=await db.Source.OpenConnectionAsync();await using var tx=await c.BeginTransactionAsync();
        await using(var gate=Database.Command(c,"SELECT pg_advisory_xact_lock(hashtextextended($1,42))",user.ToString()))
            await gate.ExecuteNonQueryAsync();
        var match=data.MatchId??"";var device=data.Device??"";
        await using(var old=Database.Command(c,"""
            SELECT t.id,category=$3 AND subject=$4 AND device=$5 AND coalesce(match_id,'')=$6 AND coalesce(message_id,0)=$7
              AND coalesce(previous_id,0)=$8 AND r.body=$9 FROM support_tickets t JOIN support_replies r
              ON t.id=r.ticket_id AND r.request_key=t.request_key WHERE t.user_id=$1 AND t.request_key=$2
            """,user,data.RequestKey,data.Category,data.Subject,device,match,data.MessageId,data.PreviousId,data.Body))
        await using(var r=await old.ExecuteReaderAsync())
            if(await r.ReadAsync())return r.GetBoolean(1)?r.GetInt64(0):throw new ApiFault(409,"TicketRequestConflict");
        await using var insert=Database.Command(c,"""
            INSERT INTO support_tickets(user_id,category,subject,device,match_id,message_id,previous_id,request_key)
            SELECT $1,$2,$3,$4,nullif($5,''),nullif($6,0),nullif($7,0),$8
            WHERE ($5='' OR EXISTS(SELECT FROM matches WHERE id=$5 AND (user_a=$1 OR user_b=$1)))
              AND ($6=0 OR EXISTS(SELECT FROM operation_messages m JOIN operation_message_recipients r ON m.id=r.message_id
                  WHERE m.id=$6 AND r.user_id=$1 AND m.withdrawn_at IS NULL AND m.expires_at>now()))
              AND ($7=0 OR EXISTS(SELECT FROM support_tickets WHERE id=$7 AND user_id=$1 AND state='Closed'))
            RETURNING id
            """,user,data.Category,data.Subject,device,match,data.MessageId,data.PreviousId,data.RequestKey);
        if(await insert.ExecuteScalarAsync() is not long id)throw new ApiFault(404,"TicketReferenceUnavailable");
        await using var question=Database.Command(c,"INSERT INTO support_replies(ticket_id,body,request_key) VALUES($1,$2,$3)",id,data.Body,data.RequestKey);
        await question.ExecuteNonQueryAsync();await tx.CommitAsync();return id;
    }
    public async Task Append(Guid user,long id,Follow input)
    {
        Validate(input.RequestKey,input.Body);
        await using var c=await db.Source.OpenConnectionAsync();await using var tx=await c.BeginTransactionAsync();
        await using var gate=Database.Command(c,"SELECT state FROM support_tickets WHERE id=$1 AND user_id=$2 FOR UPDATE",id,user);
        if(await gate.ExecuteScalarAsync() is not string state)throw new ApiFault(404,"TicketNotFound");
        await using var previous=Database.Command(c,"SELECT body FROM support_replies WHERE ticket_id=$1 AND request_key=$2 AND admin_id IS NULL",id,input.RequestKey);
        if(await previous.ExecuteScalarAsync() is string before){
            if(input.Body!=before)throw new ApiFault(409,"TicketRequestConflict");
            return;
        }
        if(state=="Closed")throw new ApiFault(409,"TicketClosed");
        await using var post=Database.Command(c,"INSERT INTO support_replies(ticket_id,body,request_key) VALUES($1,$2,$3)",id,input.Body,input.RequestKey);
        await post.ExecuteNonQueryAsync();
        await using var update=Database.Command(c,"UPDATE support_tickets SET state='Working',updated_at=now(),revision=revision+1 WHERE id=$1",id);
        await update.ExecuteNonQueryAsync();await tx.CommitAsync();
    }
}
