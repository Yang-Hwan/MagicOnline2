using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

public class RankingPolicyModel(PlayerRanking rankings) : PageModel
{
    [BindProperty] public int Revision { get; set; }
    [BindProperty] public int[] Wins { get; set; } = [];
    [BindProperty] public int[] Draws { get; set; } = [];
    [BindProperty] public int[] Losses { get; set; } = [];
    [BindProperty] public int[] Thresholds { get; set; } = [];
    [BindProperty] public int[] Bonuses { get; set; } = [];
    [BindProperty] public int DailyLimit { get; set; }
    [BindProperty] public string? Excluded { get; set; }
    [BindProperty] public string? Reason { get; set; }
    [TempData] public string? Notice { get; set; }
    public string? Error { get; set; }
    public bool CanEdit => PlayerRanking.CanEdit(User);
    public List<RankingVersion> Versions { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Versions = await rankings.Policies();
        var latest = Versions[0];
        var policy = latest.Rules;
        Revision = latest.Version;
        Wins = policy.Tiers.Select(t=>t.Win).ToArray();
        Draws = policy.Tiers.Select(t=>t.Draw).ToArray();
        Losses = policy.Tiers.Select(t=>t.Lose).ToArray();
        Thresholds = policy.Bonuses.Select(b=>b.Wins).ToArray();
        Bonuses = policy.Bonuses.Select(b=>b.Points).ToArray();
        DailyLimit = policy.DailyLimit;
        Excluded = string.Join("\n",policy.ExcludedUsers);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!CanEdit) return Forbid(AdminSecurity.Scheme);
        if (!ModelState.IsValid || Wins.Length!=5 || Draws.Length!=5 || Losses.Length!=5 ||
            Thresholds.Length!=4 || Bonuses.Length!=4) return BadRequest("모든 항목에 정수를 입력해 주세요.");
        try {
            var ids = (Excluded ?? "").Split(new[]{'\r','\n',',',' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            if (ids.Length > 500 || ids.Any(id => !Guid.TryParse(id,out _)))
                throw new ArgumentException("제외 회원 ID는 UUID 형식으로 최대 500개까지 입력할 수 있습니다.");
            var policy = new RankingPolicy(
                Wins.Select((win,i) => new TierPoints(win,Draws[i],Losses[i])).ToArray(),
                Thresholds.Select((min,i) => new StreakBonus(min,Bonuses[i])).ToArray(),
                DailyLimit,ids.Select(Guid.Parse).ToArray());
            int version = await rankings.SavePolicy(User,Revision,policy,Reason ?? "",HttpContext.TraceIdentifier);
            Notice = $"정책 v{version}을 저장했습니다. 새로 등록하는 경기부터 적용합니다.";
            return RedirectToPage();
        } catch (ApiFault ex) when (ex.Status == 409) {
            Response.StatusCode = 409;
            Error = "다른 관리자가 정책을 변경했습니다. 새로고침 후 다시 입력해 주세요.";
        } catch (ArgumentException ex) {
            Error = ex.Message;
        }
        Versions = await rankings.Policies();
        return Page();
    }
}
