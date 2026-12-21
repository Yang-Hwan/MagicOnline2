using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

[Authorize(Roles = "Owner")]
public class PrivacyQueueModel(Database db) : PageModel
{
    public record Entry(Guid Id, DateTime Created, string Kind, string Nickname, string Email, string Method, bool Working);
    public List<Entry> Rows { get; } = [];
    [BindProperty(SupportsGet = true)] public int Offset { get; set; }

    public async Task OnGetAsync()
    {
        Offset = Math.Clamp(Offset, 0, 1000000);
        await using var c = await db.Source.OpenConnectionAsync();
        await using var q = Database.Command(c, """
            SELECT id,created_at,kind,nickname,email,method,working FROM privacy_requests
            ORDER BY created_at,id LIMIT 31 OFFSET $1
            """, Offset);
        await using var r = await q.ExecuteReaderAsync();
        while (await r.ReadAsync())
            Rows.Add(new(r.GetGuid(0),r.GetDateTime(1).AddHours(9),r.GetString(2),r.GetString(3),
                r.GetString(4),r.GetString(5),r.GetBoolean(6)));
    }

    public async Task<IActionResult> OnPostAsync(Guid id, string actionName, bool confirmed)
    {
        string sql = actionName switch
        {
            "start" => "UPDATE privacy_requests SET working=true WHERE id=$1",
            "close" when confirmed => "DELETE FROM privacy_requests WHERE id=$1 AND working",
            _ => ""
        };
        if (sql == "") return BadRequest();
        await using var c = await db.Source.OpenConnectionAsync();
        await using var q = Database.Command(c,sql,id);
        await q.ExecuteNonQueryAsync();
        return RedirectToPage(new { Offset });
    }
}
