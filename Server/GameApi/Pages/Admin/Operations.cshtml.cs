using System.Security.Claims;
using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Npgsql;

namespace MagicOnline.GameApi.Pages.Admin;

public class OperationsModel(Database db) : PageModel
{
    public class Edit
    {
        public long Id { get; set; }
        public int Revision { get; set; }
        public string? Title { get; set; }
        public string? Body { get; set; }
        public string Scope { get; set; }="Shop";
        public bool Emergency { get; set; }
        public bool Pinned { get; set; }
        public bool LoginPopup { get; set; }
        public bool Republish { get; set; }
        public int Priority { get; set; }
        public DateTime Start { get; set; }=Kst(DateTime.UtcNow.AddHours(1));
        public DateTime End { get; set; }=Kst(DateTime.UtcNow.AddHours(3));
        public int Notify { get; set; }=30;
        public int Cutoff { get; set; }=5;
        public string? Reason { get; set; }
        public string Status { get; set; }="";
        public bool Restricted => Emergency || Scope=="All";
    }
    [BindProperty(SupportsGet=true)] public bool Schedule { get; set; }
    [BindProperty] public Edit Item { get; set; }=new();
    [TempData] public string? Saved { get; set; }
    public List<Edit> Rows { get; }=[];
    public bool CanEdit => User.IsInRole("Operator") || Owner;
    public bool Owner => User.IsInRole("Owner");
    public bool Preview { get; private set; }
    public static string ScopeText(string scope)=>scope switch {"All"=>"전체 서비스","Shop"=>"상점 구매",_=>"신규 대전"};
    static DateTime Kst(DateTime utc)=>DateTime.SpecifyKind(utc.AddHours(9),DateTimeKind.Unspecified);
    static DateTime Utc(DateTime kst)=>DateTime.SpecifyKind(kst.AddHours(-9),DateTimeKind.Utc);
    public string Link(long id=0)=>"/admin/operations?schedule="+Schedule+"&id="+id;

    async Task Load()
    {
        await using var cmd=db.Source.CreateCommand(Schedule?"""
            SELECT id,revision,scope,message,starts_at,ends_at,emergency,reason,
             (extract(epoch FROM starts_at-notify_at)/60)::integer,
             (extract(epoch FROM starts_at-stop_matches_at)/60)::integer,
             CASE WHEN stopped_at<starts_at THEN '취소' WHEN stopped_at IS NOT NULL OR ends_at<=now() THEN '종료'
                  WHEN starts_at>now() THEN '예약' ELSE '점검 중' END
            FROM maintenance_windows ORDER BY id DESC
            """:"""
            SELECT id,revision,title,body,starts_at,ends_at,priority,pinned,login_popup,
             CASE WHEN status='Draft' THEN '초안' WHEN status='Ended' OR ends_at<=now() THEN '종료'
                  WHEN starts_at>now() THEN '예약' ELSE '게시 중' END
            FROM announcements ORDER BY id DESC
            """);
        await using var r=await cmd.ExecuteReaderAsync();
        while(await r.ReadAsync()){
            var o=new Edit{Id=r.GetInt64(0),Revision=r.GetInt32(1),Body=r.GetString(3),Start=Kst(r.GetDateTime(4)),End=Kst(r.GetDateTime(5))};
            if(Schedule){
                o.Scope=r.GetString(2);o.Emergency=r.GetBoolean(6);o.Reason=CanEdit?r.GetString(7):null;
                o.Notify=r.GetInt32(8);o.Cutoff=r.GetInt32(9);o.Status=r.GetString(10);
            }else{
                o.Title=r.GetString(2);o.Priority=r.GetInt16(6);o.Pinned=r.GetBoolean(7);o.LoginPopup=r.GetBoolean(8);o.Status=r.GetString(9);
                if(!CanEdit && o.Status!="게시 중")continue;
            }
            Rows.Add(o);
        }
    }
    public async Task<IActionResult> OnGetAsync(long id=0)
    {
        await Load();
        if(id>0){
            var selected=Rows.Find(x=>x.Id==id);
            if(selected==null)return NotFound();
            Item=selected;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string action)
    {
        if(!CanEdit || Schedule && Item.Restricted && !Owner)return Forbid(AdminSecurity.Scheme);
        var o=Item;
        if(action is not ("preview" or "save" or "now" or "stop" or "draft") || Schedule&&action=="draft")return BadRequest();
        if(action!="stop"){
            if(string.IsNullOrWhiteSpace(o.Body)||o.Body.Length>(Schedule?300:4000))ModelState.AddModelError("","안내문 길이를 확인해 주세요.");
            if(!Schedule && (string.IsNullOrWhiteSpace(o.Title)||o.Title.Length>100||o.Priority is <0 or >2))ModelState.AddModelError("","공지 제목과 중요도를 확인해 주세요.");
            if(Schedule && (o.Scope is not ("All" or "Shop" or "NewMatch") || o.Notify is <0 or >43200 || o.Cutoff<0 || o.Cutoff>o.Notify))
                ModelState.AddModelError("","예고 시간은 대전 중지 시간보다 짧을 수 없습니다.");
            if(o.Start.Year is <2000 or >2100||o.End.Year is <2000 or >2100||o.End<= (action=="now"?Kst(DateTime.UtcNow):o.Start) || o.End<=Kst(DateTime.UtcNow))
                ModelState.AddModelError("","종료 시각은 시작 시각과 현재 시각 이후여야 합니다.");
        }
        if(action!="preview" && (string.IsNullOrWhiteSpace(o.Reason)||o.Reason.Length>300))
            ModelState.AddModelError("","변경 사유를 300자 이내로 적어 주세요.");
        if(!ModelState.IsValid||action=="preview"){Preview=ModelState.IsValid;await Load();return Page();}
        var admin=Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var c=await db.Source.OpenConnectionAsync();await using var tx=await c.BeginTransactionAsync();
        var table=Schedule?"maintenance_windows":"announcements";
        if(Schedule){
            await using var gate=Database.Command(c,"SELECT pg_advisory_xact_lock(687451041)");
            await gate.ExecuteNonQueryAsync();
        }
        string before="null";
        DateTime start=action=="now"?DateTime.UtcNow:Utc(o.Start),end=Utc(o.End);
        if(o.Id!=0){
            await using var old=Database.Command(c,Schedule?
                "SELECT to_jsonb(w)::text,revision,emergency OR scope='All',starts_at,stopped_at IS NOT NULL OR ends_at<=now(),scope FROM maintenance_windows w WHERE id=$1 FOR UPDATE":
                "SELECT to_jsonb(w)::text,revision,false,starts_at,false,'' FROM announcements w WHERE id=$1 FOR UPDATE",o.Id);
            await using var r=await old.ExecuteReaderAsync();
            if(!await r.ReadAsync())return NotFound();
            if(r.GetBoolean(2)&&!Owner)return Forbid(AdminSecurity.Scheme);
            if(o.Revision!=r.GetInt32(1)||r.GetBoolean(4))return ConflictResult();
            before=r.GetString(0);
            if(Schedule && r.GetDateTime(3)<=DateTime.UtcNow){
                start=r.GetDateTime(3);
                if(action!="stop"&&r.GetString(5)!=o.Scope)return BadRequest("진행 중인 점검의 범위는 변경할 수 없습니다.");
            }
        }else if(action=="stop")return BadRequest();
        NpgsqlCommand change;
        if(action=="stop"){
            change=Database.Command(c,Schedule?
                "UPDATE maintenance_windows w SET stopped_at=now(),revision=revision+1,updated_at=now() WHERE id=$1 RETURNING id,to_jsonb(w)::text":
                "UPDATE announcements w SET status='Ended',revision=revision+1,updated_at=now() WHERE id=$1 RETURNING id,to_jsonb(w)::text",o.Id);
        }else if(Schedule){
            DateTime cutoff=start.AddMinutes(o.Scope=="Shop"||action=="now"?0:-o.Cutoff);
            await using var check=Database.Command(c,"""
                SELECT EXISTS(SELECT FROM maintenance_windows WHERE stopped_at IS NULL AND id<>$1 AND scope=$2
                    AND ends_at>$3 AND stop_matches_at<$4 AND ends_at>now())
                """,o.Id,o.Scope,cutoff,end);
            if(await check.ExecuteScalarAsync() is true){
                await tx.RollbackAsync();ModelState.AddModelError("","같은 범위의 점검 일정과 겹칩니다. 이전 일정을 수정하거나 종료해 주세요.");
                await Load();return Page();
            }
            change=Database.Command(c,o.Id==0?"""
                INSERT INTO maintenance_windows AS w(scope,emergency,message,reason,notify_at,stop_matches_at,starts_at,ends_at,author_id)
                VALUES($1,$2,$3,$4,$5,$6,$7,$8,$9) RETURNING id,to_jsonb(w)::text
                """:"""
                UPDATE maintenance_windows w SET scope=$1,emergency=$2,message=$3,reason=$4,notify_at=$5,stop_matches_at=$6,
                starts_at=$7,ends_at=$8,author_id=$9,revision=revision+1,updated_at=now() WHERE id=$10 RETURNING id,to_jsonb(w)::text
                """,o.Scope,o.Emergency,o.Body!.Trim(),o.Reason!.Trim(),action=="now"?start:start.AddMinutes(-o.Notify),cutoff,start,end,admin);
        }else{
            var state=action=="draft"?"Draft":"Published";
            change=Database.Command(c,o.Id==0?"""
                INSERT INTO announcements AS w(title,body,priority,pinned,login_popup,starts_at,ends_at,status,author_id)
                VALUES($1,$2,$3,$4,$5,$6,$7,$8,$9) RETURNING id,to_jsonb(w)::text
                """:"""
                UPDATE announcements w SET title=$1,body=$2,priority=$3,pinned=$4,login_popup=$5,starts_at=$6,ends_at=$7,
                status=$8,author_id=$9,revision=revision+1,display_version=display_version+$11,updated_at=now()
                WHERE id=$10 RETURNING id,to_jsonb(w)::text
                """,o.Title!.Trim(),o.Body!.Trim(),(short)o.Priority,o.Pinned,o.LoginPopup,start,end,state,admin);
        }
        if(o.Id!=0&&action!="stop"){
            change.Parameters.AddWithValue(o.Id);
            if(!Schedule)change.Parameters.AddWithValue(o.Republish&&o.Priority>0&&action!="draft"?1:0);
        }
        long id;string after;
        await using(change)
        await using(var r=await change.ExecuteReaderAsync()){
            if(!await r.ReadAsync())return ConflictResult();
            id=r.GetInt64(0);after=r.GetString(1);
        }
        await using var audit=Database.Command(c,"""
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,before_value,after_value,reason)
            VALUES($1,$2,$3,$4,$5::jsonb,$6::jsonb,$7)
            """,admin,table+"."+action,id.ToString(),HttpContext.TraceIdentifier,before,after,o.Reason!.Trim());
        await audit.ExecuteNonQueryAsync();await tx.CommitAsync();
        Saved=action=="stop"?"일정을 종료하거나 취소했습니다.":"변경 사항을 저장했습니다.";
        return LocalRedirect(Link(id));
    }
    IActionResult ConflictResult()=>StatusCode(409,"이미 변경되었거나 종료된 항목입니다. 목록을 다시 확인해 주세요.");
}
