using System.Security.Claims;
using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

public class SupportModel(Database db,SupportTickets service):PageModel
{
    public record Row(long Id,Guid UserId,string Nick,string Category,string Subject,string State,string Assigned,string Updated);
    public List<Row> Rows {get;}=[];
    public List<SupportTickets.Reply> Replies {get;private set;}=[];
    public List<string> Notes {get;}=[];
    public Dictionary<Guid,string> Staff {get;}=[];
    [BindProperty(SupportsGet=true)]public long Id {get;set;}
    [BindProperty(SupportsGet=true)]public Guid? Member {get;set;}
    [BindProperty(SupportsGet=true)]public string? State {get;set;}
    [BindProperty(SupportsGet=true)]public string? Q {get;set;}
    [BindProperty(SupportsGet=true)]public DateOnly? From {get;set;}
    [BindProperty(SupportsGet=true)]public DateOnly? Until {get;set;}
    [BindProperty(SupportsGet=true)]public int Number {get;set;}=1;
    public bool HasMore {get;private set;}
    public string? PageLink(int number)=>Url.Page("/Admin/Support",new {Member,State,Q,
        From=From?.ToString("yyyy-MM-dd"),Until=Until?.ToString("yyyy-MM-dd"),Number=number});
    [BindProperty]public int Revision {get;set;}
    [BindProperty]public Guid? Assignee {get;set;}
    [BindProperty]public Guid Key {get;set;}=Guid.NewGuid();
    [BindProperty]public string? Body {get;set;}
    public string? Device,MatchId,Source;
    public Row? Current;
    [TempData]public string? Saved {get;set;}
    bool Allowed=>User.IsInRole("Owner")||User.IsInRole("Operator");
    public async Task<IActionResult> OnGetAsync()
    {
        if(!Allowed)return Forbid(AdminSecurity.Scheme);
        if(!ModelState.IsValid||Number is <1 or >100000||From>Until)return BadRequest("검색 조건과 접수 기간을 확인하세요.");
        await using var c=await db.Source.OpenConnectionAsync();
        await using(var cmd=Database.Command(c,"""
            SELECT t.id,t.user_id,u.nickname,t.category,t.subject,t.state,coalesce(a.login_id,'미배정'),t.updated_at,
                   t.device,t.match_id,t.revision,t.assigned_to,t.message_id,t.previous_id
            FROM support_tickets t JOIN users u ON u.id=t.user_id LEFT JOIN admin_users a ON a.id=t.assigned_to
            WHERE ($1=0 OR t.id=$1) AND ($2::uuid IS NULL OR t.user_id=$2)
              AND ($3='' OR t.state=$3 OR ($3='Pending' AND t.state IN ('Open','Working')))
              AND ($4='' OR concat_ws(' ',t.id,t.user_id,u.nickname,t.match_id,t.category,t.subject,a.login_id,
                   to_char(t.created_at AT TIME ZONE 'Asia/Seoul','YYYY-MM-DD')) ILIKE '%'||$4||'%')
              AND ($5::date IS NULL OR t.created_at >= ($5::date::timestamp AT TIME ZONE 'Asia/Seoul'))
              AND ($6::date IS NULL OR t.created_at < (($6::date+1)::timestamp AT TIME ZONE 'Asia/Seoul'))
            ORDER BY (t.state IN ('Open','Working')) DESC,t.updated_at DESC,t.id DESC LIMIT 51 OFFSET $7
            """,Id,(object?)Member??DBNull.Value,State??"",Q?.Trim()??"",
                (object?)From??DBNull.Value,(object?)Until??DBNull.Value,Id==0?(Number-1)*50:0))
        await using(var r=await cmd.ExecuteReaderAsync())
            while(await r.ReadAsync()){
                var row=new Row(r.GetInt64(0),r.GetGuid(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetDateTime(7).AddHours(9).ToString("yyyy.MM.dd HH:mm"));
                Rows.Add(row);
                if(Id>0){Current=row;Device=r.GetString(8);MatchId=r.IsDBNull(9)?null:r.GetString(9);Revision=r.GetInt32(10);
                    Assignee=r.IsDBNull(11)?null:r.GetGuid(11);
                    Source=(!r.IsDBNull(12)?"메시지 #"+r.GetInt64(12):"")+(!r.IsDBNull(13)?" 이전 접수 #"+r.GetInt64(13):"");}
            }
        if(Id==0){
            HasMore=Rows.Count>50;
            if(HasMore)Rows.RemoveAt(50);
            return Page();
        }
        if(Current==null)return NotFound();
        await using(var cmd=Database.Command(c,"SELECT id,login_id FROM admin_users WHERE role IN ('Owner','Operator') AND NOT disabled ORDER BY login_id"))
        await using(var r=await cmd.ExecuteReaderAsync())while(await r.ReadAsync())Staff.Add(r.GetGuid(0),r.GetString(1));
        await using(var cmd=Database.Command(c,"SELECT login_id,body,n.created_at FROM support_notes n JOIN admin_users a ON a.id=n.admin_id WHERE ticket_id=$1 ORDER BY n.id",Id))
        await using(var r=await cmd.ExecuteReaderAsync())while(await r.ReadAsync())Notes.Add($"{r.GetString(0)} · {r.GetDateTime(2).AddHours(9):MM.dd HH:mm}   {r.GetString(1)}");
        Replies=await service.Thread(Current.UserId,Id);return Page();
    }

    public async Task<IActionResult> OnPostAsync(string action)
    {
        if(!Allowed)return Forbid(AdminSecurity.Scheme);
        if(!ModelState.IsValid||Id<=0||action is not ("reply" or "note" or "assign" or "close"))return BadRequest();
        if(action is "reply" or "note" && (string.IsNullOrWhiteSpace(Body)||Body.Length>2000||Key==Guid.Empty))return BadRequest();
        var admin=Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var c=await db.Source.OpenConnectionAsync();await using var tx=await c.BeginTransactionAsync();
        Guid user;string old;int version;
        await using(var gate=Database.Command(c,"SELECT user_id,state,revision FROM support_tickets WHERE id=$1 FOR UPDATE",Id))
        await using(var r=await gate.ExecuteReaderAsync()){
            if(!await r.ReadAsync())return NotFound();
            user=r.GetGuid(0);old=r.GetString(1);version=r.GetInt32(2);
        }
        if(action=="reply"){
            await using var retry=Database.Command(c,"SELECT body FROM support_replies WHERE ticket_id=$1 AND admin_id=$2 AND request_key=$3",Id,admin,Key);
            if(await retry.ExecuteScalarAsync() is string existing)
                return existing==Body?RedirectToPage(new {Id}):StatusCode(409);
        }
        if(version!=Revision||old=="Closed"&&action!="note")return StatusCode(409,"변경된 문의입니다. 새로고침 후 다시 확인해 주세요.");
        string next=action switch{"reply"=>"Answered","close"=>"Closed","assign" when old=="Open"=>"Working",_=>old};
        if(action=="note"){
            await using var note=Database.Command(c,"INSERT INTO support_notes(ticket_id,admin_id,body) VALUES($1,$2,$3)",Id,admin,Body!);
            await note.ExecuteNonQueryAsync();
        }
        if(action=="assign"){
            await using var assign=Database.Command(c,"""
                UPDATE support_tickets SET assigned_to=$2 WHERE id=$1 AND EXISTS(
                    SELECT FROM admin_users WHERE id=$2 AND NOT disabled AND role IN ('Owner','Operator'))
                """,Id,Assignee??admin);
            if(await assign.ExecuteNonQueryAsync()!=1)return BadRequest();
        }
        if(action=="reply"){
            await using var reply=Database.Command(c,"INSERT INTO support_replies(ticket_id,admin_id,body,request_key) VALUES($1,$2,$3,$4) RETURNING id",Id,admin,Body!,Key);
            var replyId=(long)(await reply.ExecuteScalarAsync())!;
            long message=await OperationMessages.Send(c,admin,user,"Reply","문의 답변이 도착했습니다","고객센터에서 확인해 주세요.",false,
                "문의 답변 알림",DateTime.UtcNow.AddDays(30),Key,HttpContext.TraceIdentifier);
            await using var link=Database.Command(c,"UPDATE operation_messages SET ticket_id=$1,reply_id=$2 WHERE id=$3",Id,replyId,message);
            await link.ExecuteNonQueryAsync();
        }
        await using var update=Database.Command(c,"""
            UPDATE support_tickets SET state=$2,revision=revision+1,updated_at=CASE WHEN $3 THEN updated_at ELSE now() END
            WHERE id=$1
            """,Id,next,action=="note");
        await update.ExecuteNonQueryAsync();
        await using var audit=Database.Command(c,"""
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,reason,before_value,after_value)
            VALUES($1,$2,$3,$4,$5,jsonb_build_object('state',$6::text,'revision',$7::int),
                jsonb_build_object('state',$8::text,'revision',$7::int+1))
            """,admin,"Support."+action,Id.ToString(),HttpContext.TraceIdentifier,"고객센터 처리",old,Revision,next);
        await audit.ExecuteNonQueryAsync();await tx.CommitAsync();
        Saved=action=="note"?"내부 메모를 저장했습니다.":"문의 처리를 반영했습니다.";
        return RedirectToPage(new {Id});
    }
}
