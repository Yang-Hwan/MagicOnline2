using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

public class IndexModel(AdminReadService read,Database db) : PageModel
{
    public List<string> Operations { get; }=[];
    public long? PendingTickets { get; private set; }
    public string? OldestTicket { get; private set; }
    public string Section { get; set; } = "dashboard";
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public string? State { get; set; }
    [BindProperty(SupportsGet = true)] public string? Name { get; set; }
    [BindProperty(SupportsGet = true, Name = "p")] public int Number { get; set; } = 1;
    public AdminDashboard? Dashboard { get; set; }
    public AdminTable? Table { get; set; }
    public AdminTable? Extra { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Planned { get; set; }
    public async Task<IActionResult> OnGetAsync(string? section)
    {
        Section = section ?? "dashboard";
        Number = Math.Clamp(Number, 1, 10000);
        switch (Section)
        {
            case "dashboard": Title="대시보드"; Description="실제 게임 DB의 회원·대전·정산 현황"; Dashboard=await read.Dashboard(); Table=await read.Matches(null,"disputed",1); break;
            case "members": Title="회원 관리"; Description="회원 검색과 프로필·전적·원장 조회 및 삭제"; Table=await read.Members(Q,State,Number); ViewData["MemberSelectAllUrl"]=PageUrl(Number)+"&selectAll=true"; ViewData["MemberSelectNoneUrl"]=PageUrl(Number); break;
            case "matches": Title="대전 관리"; Description="경기 상태·종료 사유·결과 보고·정산 기록"; Table=await read.Matches(Q,State,Number); break;
            case "wallet": Title="재화 원장"; Description="회원·요청 키·경기 ID별 Coin·Jem 변동"; Table=await read.Ledger(Q,State,Number); if(Guid.TryParse(Q,out var user))Extra=await read.WalletCheck(user); break;
            case "charts": Title="차트 관리"; Description="경기장 규칙·출석 보상·공통 코드 조회 및 추가·수정·삭제"; Name=Name is "PostReward" or "Attendance" or "CommonCode" ? Name : "SkillMatch"; Table=await read.Chart(Name); break;
            case "system": Title="시스템 관리"; Description="관리자 계정·역할과 인증·회원 변경 기록"; if(User.IsInRole("Owner")){Table=await read.Audit(Number); Extra=await read.Admins();} break;
            case "stats": Title="기본 통계"; Description="현재 누적 집계 · 테스트 계정 포함"; Dashboard=await read.Dashboard(); break;
            case "payments": Title="결제 관리"; Description="Android·iOS 결제 연동은 3차 개발 범위입니다."; Planned=true; break;
            case "operations": return RedirectToPage("/Admin/Operations");
            case "support": return RedirectToPage("/Admin/Support");
            default: return NotFound();
        }
        if(Section=="dashboard"){
            if(User.IsInRole("Owner")||User.IsInRole("Operator")){
                await using var pending=db.Source.CreateCommand("SELECT count(*),min(created_at) FROM support_tickets WHERE state IN ('Open','Working')");
                await using var tickets=await pending.ExecuteReaderAsync();
                await tickets.ReadAsync();
                PendingTickets=tickets.GetInt64(0);
                if(!tickets.IsDBNull(1))OldestTicket=tickets.GetDateTime(1).AddHours(9).ToString("MM.dd HH:mm");
            }
            await using var cmd=db.Source.CreateCommand("""
                SELECT scope,starts_at,ends_at,starts_at<=now() FROM maintenance_windows
                WHERE stopped_at IS NULL AND ends_at>now() ORDER BY starts_at LIMIT 4
                """);
            await using var r=await cmd.ExecuteReaderAsync();
            while(await r.ReadAsync())Operations.Add($"{OperationsModel.ScopeText(r.GetString(0))} {(r.GetBoolean(3)?"점검 중":"예정")} · {r.GetDateTime(1).AddHours(9):MM.dd HH:mm} ~ {r.GetDateTime(2).AddHours(9):MM.dd HH:mm}");
        }
        ViewData["Title"]=Title;
        return Page();
    }
    public string PageUrl(int page) => "/admin/"+Section+"?"+Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("", new Dictionary<string,string?> { ["q"]=Q,["state"]=State,["name"]=Name,["p"]=page.ToString() }).TrimStart('?');
}
