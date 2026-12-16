using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

public class RankingsModel(PlayerRanking rankings) : PageModel
{
    [BindProperty(SupportsGet=true)] public string Period { get; set; } = "weekly";
    [BindProperty(SupportsGet=true)] public string Ball { get; set; } = "all";
    [BindProperty(SupportsGet=true)] public DateOnly? Day { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Member { get; set; }
    [BindProperty(SupportsGet=true)] public string? Match { get; set; }
    [BindProperty(SupportsGet=true)] public int Cursor { get; set; } = 1;
    public RankingBoard Board { get; private set; } = null!;
    public List<RankingEntry> Entries { get; private set; } = [];
    public static string[] Tiers => ["입문","초급","중급","고급","마스터"];
    public static string Kst(DateTimeOffset value) => value.ToOffset(TimeSpan.FromHours(9)).ToString("yyyy-MM-dd HH:mm:ss.fff");
    public static string Label(string? value) => value switch {
        "GuildWar" => "길드 공식전", "Friendly" => "친선전", "NonCompetitive" => "대상 외 경기",
        "BeforeLaunch" => "시행 전 등록", "TestAccount" => "제외 회원", "Void" => "무효",
        "DailyLimit" => "일일 한도 초과", "Surrender" => "기권", "DisconnectForfeit" => "접속 종료",
        "MutualConfirmation" => "결과 확정", "Win" => "승", "Loss" or "Lose" => "패", "Draw" => "무",
        _ => value ?? "반영"
    };
    public async Task<IActionResult> OnGetAsync()
    {
        if (!ModelState.IsValid || Cursor is < 1 or > 1000000 || Match?.Length > 200 || Day?.Year is < 1970 or > 9998)
            return BadRequest("조회 조건을 확인해 주세요. 회원 ID는 UUID로 입력합니다.");
        var anchor = Day.HasValue ? new DateTimeOffset(Day.Value.ToDateTime(TimeOnly.MinValue),TimeSpan.FromHours(9)) : DateTimeOffset.UtcNow;
        try {
            Board = await rankings.Board(Period,Ball,100,Member,anchor);
            Entries = await rankings.Entries(Period,Ball,anchor,Member,Match?.Trim(),Cursor);
        } catch (ApiFault e) when (e.Status == 400) { return BadRequest("기간과 종목을 확인해 주세요."); }
        ViewData["Title"] = "개인 순위";
        return Page();
    }
    public string? AuditUrl(int page) => Url.Page("/Admin/Rankings", new { Period,Ball,Day=Day?.ToString("yyyy-MM-dd"),Member,Match,Cursor=page }) + "#history";
}
