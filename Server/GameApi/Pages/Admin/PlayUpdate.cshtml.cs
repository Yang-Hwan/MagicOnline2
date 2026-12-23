using System.Security.Claims;
using System.Text.Json;
using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

public class PlayUpdateModel(Database db) : PageModel
{
    public sealed record Policy(int Revision, int LatestCode, int MinimumCode, string Message);
    public Policy Current { get; private set; } = null!;
    public bool CanEdit => User.IsInRole("Owner");
    [BindProperty] public int Revision { get; set; }
    [BindProperty] public int LatestCode { get; set; }
    [BindProperty] public int MinimumCode { get; set; }
    [BindProperty] public string? Message { get; set; }
    [BindProperty] public string? Reason { get; set; }
    [BindProperty] public bool ConfirmRequired { get; set; }
    [TempData] public string? Notice { get; set; }

    async Task<Policy> Load()
    {
        await using var cmd = db.Source.CreateCommand(
            "SELECT revision,latest_code,minimum_code,message FROM android_play_update WHERE singleton");
        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        return new(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3));
    }

    public async Task OnGetAsync()
    {
        Current = await Load();
        (Revision, LatestCode, MinimumCode, Message) = Current;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!CanEdit) return Forbid(AdminSecurity.Scheme);
        Current = await Load();
        if (LatestCode is < 1 or > 2100000000 || MinimumCode < 1 || MinimumCode > LatestCode)
            ModelState.AddModelError("", "최소 지원 코드는 1 이상, 최신 코드 이하여야 합니다. 최신 코드는 최대 2100000000입니다.");
        if (MinimumCode > Current.MinimumCode && !ConfirmRequired)
            ModelState.AddModelError("", "최소 지원 코드를 올리려면 모든 대상자가 업데이트할 수 있는지 확인해 주세요.");
        if (Message?.Length > 160)
            ModelState.AddModelError("", "안내 문구는 160자까지 입력해 주세요.");
        if (string.IsNullOrWhiteSpace(Reason) || Reason.Length > 200)
            ModelState.AddModelError("", "변경 사유를 200자 이내로 입력해 주세요.");
        if (!ModelState.IsValid) return Page();

        var next = new Policy(Revision + 1, LatestCode, MinimumCode, Message?.Trim() ?? "");
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        await using var update = Database.Command(c, """
            UPDATE android_play_update SET revision=revision+1,latest_code=$1,minimum_code=$2,message=$3
            WHERE singleton AND revision=$4
            """, next.LatestCode, next.MinimumCode, next.Message, Revision);
        if (Current.Revision != Revision || await update.ExecuteNonQueryAsync() != 1)
        {
            Response.StatusCode = 409;
            ModelState.AddModelError("", "다른 관리자가 설정을 변경했습니다. 새로고침 후 다시 시도해 주세요.");
            return Page();
        }
        await using var audit = Database.Command(c, """
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,before_value,after_value,reason)
            VALUES($1,'PlayUpdateChanged','com.starloft.magiccushion',$2,$3::jsonb,$4::jsonb,$5)
            """, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), HttpContext.TraceIdentifier,
            JsonSerializer.Serialize(Current), JsonSerializer.Serialize(next), Reason!.Trim());
        await audit.ExecuteNonQueryAsync();
        await tx.CommitAsync();
        Notice = "업데이트 설정을 저장했습니다. 게임 실행 또는 다음 로그인 시 적용됩니다.";
        return RedirectToPage();
    }
}
