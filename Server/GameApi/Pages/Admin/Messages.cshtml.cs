using System.Security.Claims;
using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;
public class MessagesModel(Database db) : PageModel
{
    public record Delivery(long Id,string Recipient,string Sender,string Subject,string Sent,string Read,string Status,
        long? TicketId,long? BatchId,int Count);
    public List<Delivery> Rows {get;}=[];
    [BindProperty(SupportsGet=true)]public Guid? Member {get;set;}
    [BindProperty]public string? Kind {get;set;}="General";
    [BindProperty]public string? Subject {get;set;}
    [BindProperty]public string? Body {get;set;}
    [BindProperty]public string? Reason {get;set;}
    [BindProperty]public bool Popup {get;set;}
    [BindProperty]public Guid Key {get;set;}=Guid.NewGuid();
    [BindProperty]public DateTime Until {get;set;}=DateTime.UtcNow.AddHours(9).AddDays(30);
    [TempData]public string? Saved {get;set;}
    public string? Nick {get;private set;}
    public bool Preview {get;private set;}
    bool Allowed=>User.IsInRole("Owner")||User.IsInRole("Operator");
    public async Task<IActionResult> OnGetAsync()
    {
        if(!Allowed)return Forbid(AdminSecurity.Scheme);
        await using var c=await db.Source.OpenConnectionAsync();
        if(Member.HasValue){
            await using var read=Database.Command(c,"SELECT nickname FROM users WHERE id=$1 AND NOT disabled AND deleted_at IS NULL",Member.Value);
            Nick=await read.ExecuteScalarAsync() as string;
            if(Nick==null)return NotFound();
        }
        await using var cmd=Database.Command(c,"""
            SELECT m.id,u.nickname,a.login_id,m.subject,m.sent_at,r.read_at,m.withdrawn_at IS NOT NULL,m.expires_at,
                u.id,m.ticket_id,b.id,coalesce(b.recipient_count,1) FROM operation_messages m JOIN operation_message_recipients r ON m.id=r.message_id
            LEFT JOIN message_batches b ON b.message_id=m.id
            JOIN users u ON u.id=r.user_id JOIN admin_users a ON a.id=m.sender
            WHERE ($1::uuid IS NULL OR r.user_id=$1) ORDER BY m.id DESC LIMIT 200
            """,(object?)Member??DBNull.Value);
        await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync())Rows.Add(new(r.GetInt64(0),r.GetString(1)+" · "+r.GetGuid(8),r.GetString(2),r.GetString(3),
            r.GetDateTime(4).AddHours(9).ToString("yyyy.MM.dd HH:mm"),r.IsDBNull(5)?"미열람":r.GetDateTime(5).AddHours(9).ToString("MM.dd HH:mm"),
            r.GetBoolean(6)?"회수":r.GetDateTime(7)<DateTime.UtcNow?"만료":r.GetDateTime(7).AddHours(9).ToString("MM.dd HH:mm"),
            r.IsDBNull(9)?null:r.GetInt64(9),r.IsDBNull(10)?null:r.GetInt64(10),r.GetInt32(11)));
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(string action,long id=0)
    {
        if(!Allowed)return Forbid(AdminSecurity.Scheme);
        if(!ModelState.IsValid||string.IsNullOrWhiteSpace(Reason)||Reason.Length>300)return BadRequest("사유와 일정을 확인해 주세요.");
        var admin=Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var c=await db.Source.OpenConnectionAsync();await using var tx=await c.BeginTransactionAsync();
        if(action=="withdraw"){
            await using var withdraw=Database.Command(c,"""
                UPDATE operation_messages SET withdrawn_at=now() WHERE id=$1 AND withdrawn_at IS NULL AND kind<>'Reply'
                  AND ($2 OR NOT EXISTS(SELECT FROM message_batches WHERE message_id=$1))
                """,id,User.IsInRole("Owner"));
            if(await withdraw.ExecuteNonQueryAsync()==0)return NotFound();
            await using var audit=Database.Command(c,"INSERT INTO admin_audit_logs(admin_id,action,target,request_id,reason) VALUES($1,'MessageWithdrawn',$2,$3,$4)",admin,id.ToString(),HttpContext.TraceIdentifier,Reason);
            await audit.ExecuteNonQueryAsync();Saved="메시지를 회수했습니다.";
        }else{
            if(!Member.HasValue || Key==Guid.Empty || Kind is not ("General" or "Important") ||
                string.IsNullOrWhiteSpace(Subject)||Subject.Length>100||string.IsNullOrWhiteSpace(Body)||Body.Length>4000 ||
                Until.Year>2100||Until<=DateTime.UtcNow.AddHours(9))return BadRequest("수신자, 제목, 본문과 표시 기한을 확인해 주세요.");
            if(action=="preview"){Preview=true;return await OnGetAsync();}
            if(action!="send")return BadRequest();
            await OperationMessages.Send(c,admin,Member.Value,Kind,Subject.Trim(),Body.Trim(),Popup&&Kind=="Important",
                Reason.Trim(),DateTime.SpecifyKind(Until.AddHours(-9),DateTimeKind.Utc),Key,HttpContext.TraceIdentifier);
            Saved="회원 1명에게 발송했습니다.";
        }
        await tx.CommitAsync();
        return RedirectToPage(new {Member});
    }
}
