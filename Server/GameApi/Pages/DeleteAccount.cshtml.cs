using System.Net.Mail;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace MagicOnline.GameApi.Pages;

[EnableRateLimiting("privacy")]
[RequestSizeLimit(8192)]
public class DeleteAccountModel(Database db) : PageModel
{
    public static readonly string[] Methods = ["게스트", "Google", "네이버", "직접 가입", "모름"];
    public static readonly string[] Kinds = ["회원탈퇴 및 계정 데이터 삭제", "개인정보 열람", "정정·일부 삭제", "처리정지·동의 철회", "기타 개인정보 문의"];
    [BindProperty] public string? Nickname { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Method { get; set; }
    [BindProperty] public string? Kind { get; set; }
    [BindProperty] public bool Consent { get; set; }
    [BindProperty] public Guid RequestId { get; set; } = Guid.NewGuid();
    public string? Error { get; private set; }
    public bool Accepted { get; private set; }

    public async Task<IActionResult> OnPostAsync()
    {
        Nickname = Nickname?.Trim();
        Email = Email?.Trim();
        if (!ModelState.IsValid || RequestId == Guid.Empty || !Consent ||
            !Methods.Contains(Method) || !Kinds.Contains(Kind) ||
            string.IsNullOrEmpty(Nickname) || Nickname.Length > 48 || Nickname.Any(char.IsControl) ||
            string.IsNullOrEmpty(Email) || Email.Length > 254 || Email.Any(char.IsControl) ||
            !MailAddress.TryCreate(Email, out var address) || address.Address != Email || !address.Host.Contains('.'))
        {
            Error = "닉네임과 회신 이메일, 요청 종류, 로그인 방식 및 동의 여부를 확인해 주세요.";
            return Page();
        }
        try
        {
            await using var c = await db.Source.OpenConnectionAsync();
            await using var q = Database.Command(c, """
                INSERT INTO privacy_requests(id,kind,nickname,email,method)
                VALUES($1,$2,$3,$4,$5) ON CONFLICT(id) DO NOTHING
                """, RequestId, Kind!, Nickname, Email, Method!);
            await q.ExecuteNonQueryAsync();
            Accepted = true;
            return Page();
        }
        catch (Exception ex) when (ex is Npgsql.NpgsqlException or TimeoutException)
        {
            Response.StatusCode = 503;
            Error = "접수를 확인하지 못했습니다. 다시 시도하거나 아래 이메일로 문의해 주세요.";
            return Page();
        }
    }
}

public class PrivacyExpiry(Database db, ILogger<PrivacyExpiry> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var cmd = db.Source.CreateCommand("DELETE FROM privacy_requests WHERE created_at <= now() - interval '30 days'");
                await cmd.ExecuteNonQueryAsync(token);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                log.LogError("Privacy expiry failed ({Type})", ex.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(token));
    }
}
