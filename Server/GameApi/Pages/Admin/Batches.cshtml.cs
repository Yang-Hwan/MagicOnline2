using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MagicOnline.GameApi.Admin;
using static MagicOnline.GameApi.MessageBatches;

namespace MagicOnline.GameApi.Pages.Admin;

public class BatchesModel(Database db, MessageBatches batches) : PageModel
{
    [BindProperty(SupportsGet=true)] public long Id {get;set;}
    [BindProperty(SupportsGet=true)] public int Number {get;set;}=1;
    [BindProperty] public Guid Key {get;set;}=Guid.NewGuid();
    [BindProperty] public string? Audience {get;set;}="Members";
    [BindProperty] public string? MemberIds {get;set;}
    [BindProperty] public Guid? Guild {get;set;}
    [BindProperty] public string? Subject {get;set;}
    [BindProperty] public string? Body {get;set;}
    [BindProperty] public bool Important {get;set;}
    [BindProperty] public string? Reason {get;set;}
    [BindProperty] public string? Currency {get;set;}
    [BindProperty] public int Amount {get;set;}
    [BindProperty] public DateTime? SendAt {get;set;}
    [BindProperty] public DateTime Until {get;set;}=DateTime.UtcNow.AddHours(9).AddDays(30);
    [TempData] public string? Saved {get;set;}
    public List<Batch> Rows {get;}=[];
    public List<(Guid Id,string Nick)> Members {get;}=[];
    public List<(Guid Id,string Name)> Guilds {get;}=[];
    public bool HasMore {get;private set;}
    public bool Owner=>User.IsInRole("Owner");
    bool Allowed=>Owner||User.IsInRole("Operator");
    static DateTime Utc(DateTime value)=>DateTime.SpecifyKind(value.AddHours(-9),DateTimeKind.Utc);
    public async Task<IActionResult> OnGetAsync(Guid? member=null)
    {
        if(!Allowed)return Forbid(AdminSecurity.Scheme);
        if(member.HasValue)MemberIds=member.Value.ToString();
        Number=Math.Clamp(Number,1,100000);
        await using var c=await db.Source.OpenConnectionAsync();
        await using(var q=Database.Command(c,"""
            SELECT b.id,audience,subject,body,important,currency,amount,recipient_count,reason,a.login_id,
                o.login_id,send_at,expires_at,state,failure,message_id,g.name
            FROM message_batches b JOIN admin_users a ON a.id=b.author
            LEFT JOIN admin_users o ON o.id=b.approved_by LEFT JOIN guilds g ON g.id=b.guild_id
            WHERE $1=0 OR b.id=$1 ORDER BY b.id DESC LIMIT 31 OFFSET $2
            """,Id,Id==0?(Number-1)*30:0))
        await using(var r=await q.ExecuteReaderAsync())
            while(await r.ReadAsync())Rows.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),
                r.GetBoolean(4),r.GetString(5),r.GetInt32(6),r.GetInt32(7),r.GetString(8),r.GetString(9),
                r.IsDBNull(10)?null:r.GetString(10),r.GetDateTime(11).AddHours(9),r.GetDateTime(12).AddHours(9),
                r.GetString(13),r.IsDBNull(14)?null:r.GetString(14),r.IsDBNull(15)?null:r.GetInt64(15),r.IsDBNull(16)?null:r.GetString(16)));
        if(Id>0){
            if(Rows.Count==0)return NotFound();
            await using var names=Database.Command(c,"""
                SELECT u.id,u.nickname FROM message_batch_users t JOIN users u ON u.id=t.user_id
                WHERE t.batch_id=$1 ORDER BY u.id LIMIT 31 OFFSET $2
                """,Id,(Number-1)*30);
            await using var r=await names.ExecuteReaderAsync();
            while(await r.ReadAsync())Members.Add((r.GetGuid(0),r.GetString(1)));
            HasMore=Members.Count>30;
        }else{
            HasMore=Rows.Count>30;
            await using var guilds=Database.Command(c,"SELECT id,name FROM guilds WHERE deleted_at IS NULL ORDER BY name");
            await using var r=await guilds.ExecuteReaderAsync();
            while(await r.ReadAsync())Guilds.Add((r.GetGuid(0),r.GetString(1)));
        }
        return Page();
    }
    public async Task<IActionResult> OnPostSelectAsync(Guid[] ids)
    {
        if(!Allowed)return Forbid(AdminSecurity.Scheme);
        if(ids.Length==0)ModelState.AddModelError("","회원을 선택해 주세요.");
        MemberIds=string.Join("\n",ids.Distinct());
        return await OnGetAsync();
    }
    public async Task<IActionResult> OnPostAsync(string action,int count,long total,bool confirm)
    {
        if(!Allowed)return Forbid(AdminSecurity.Scheme);
        var admin=Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if(!ModelState.IsValid)return await OnGetAsync();
        try{
            if(action=="submit" && Id==0){
                var members=new List<Guid>();
                if(Audience=="Members")
                    foreach(var item in (MemberIds??"").Split(new[]{',',' ','\t','\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
                        if(!Guid.TryParse(item,out var guid))throw new ApiFault(400,"회원 ID를 확인하세요.");
                        members.Add(guid);
                    }
                if(Until.Year<2000 || SendAt?.Year<2000)throw new ApiFault(400,"기간을 확인하세요.");
                var d=new Draft(Key,Audience??"",members.ToArray(),Guild,Subject?.Trim()??"",Body?.Trim()??"",Important,
                    Currency??"",Amount,Reason?.Trim()??"",SendAt.HasValue?Utc(SendAt.Value):null,Utc(Until));
                Id=await batches.Submit(admin,d,HttpContext.TraceIdentifier);
                Saved="수신자를 확정했습니다. Owner 승인 전까지 발송되지 않습니다.";
            }else{
                if(!Owner)return Forbid(AdminSecurity.Scheme);
                if(Id<=0||action is not ("approve" or "cancel"))return BadRequest();
                if(action=="approve"&&!confirm)throw new ApiFault(400,"수신 대상과 총 지급액을 확인하세요.");
                await batches.Decide(Id,admin,action=="approve",count,total,HttpContext.TraceIdentifier);
                Saved=action=="approve"?"승인했습니다. 지정한 시각에 발송됩니다.":"발송을 취소했습니다.";
            }
            return RedirectToPage(new {Id});
        }catch(ApiFault e){
            ModelState.AddModelError("",e.Message);
            return await OnGetAsync();
        }
    }
}
