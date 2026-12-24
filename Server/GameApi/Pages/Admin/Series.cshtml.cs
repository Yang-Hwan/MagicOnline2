using System.Security.Claims;
using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

public sealed class SeriesModel(Database db) : PageModel
{
    public sealed record Row(Guid Id, int Revision, string Title, string Author, Guid Owner,
        bool Hidden, bool Published, string[] Missions, string[] Reports);
    public sealed record Player(Guid Id,string Name,bool Restricted,bool Excluded);
    public List<Row> Items { get; } = new();
    public Player? Account { get; private set; }
    public bool CanEdit => User.IsInRole("Owner");
    [TempData] public string? Notice { get; set; }
    [BindProperty(SupportsGet=true)] public Guid? Member { get; set; }
    [BindProperty(SupportsGet=true)] public int Offset { get; set; }

    public async Task OnGetAsync()
    {
        Offset=Math.Clamp(Offset,0,1000000);
        await using var c=await db.Source.OpenConnectionAsync();
        if(Member is Guid member){
            await using var query=Database.Command(c,"""
                SELECT u.nickname,coalesce(a.restricted,false),coalesce(a.excluded,false)
                FROM users u LEFT JOIN series_accounts a ON a.user_id=u.id WHERE u.id=$1
                """,member);
            await using var row=await query.ExecuteReaderAsync();
            if(await row.ReadAsync())Account=new(member,row.GetString(0),row.GetBoolean(1),row.GetBoolean(2));
        }
        await using var list=Database.Command(c,"""
            SELECT s.id,s.revision,s.title,u.nickname,s.owner_id,s.hidden,s.published,
                CASE WHEN s.published OR s.hidden THEN ARRAY(SELECT m->>'Title' FROM jsonb_array_elements(s.missions) m)
                     ELSE '{}'::text[] END,
                ARRAY(SELECT concat('v',r.revision,' · ',r.title,' · ',r.reason,' · ',r.created_at AT TIME ZONE 'Asia/Seoul')
                      FROM series_reports r WHERE r.series_id=s.id AND r.reviewed_at IS NULL ORDER BY r.created_at)
            FROM user_series s JOIN users u ON u.id=s.owner_id
            LEFT JOIN (SELECT series_id,min(created_at) oldest FROM series_reports WHERE reviewed_at IS NULL GROUP BY series_id) p
              ON p.series_id=s.id
            WHERE (s.published OR s.hidden OR p.oldest IS NOT NULL)
              AND ($1='00000000-0000-0000-0000-000000000000'::uuid OR s.owner_id=$1)
            ORDER BY p.oldest NULLS LAST,s.hidden DESC,s.first_public_at DESC,s.id LIMIT 31 OFFSET $2
            """,Member??Guid.Empty,Offset);
        await using var r=await list.ExecuteReaderAsync();
        while(await r.ReadAsync())Items.Add(new(r.GetGuid(0),r.GetInt32(1),r.GetString(2),r.GetString(3),r.GetGuid(4),
            r.GetBoolean(5),r.GetBoolean(6),r.GetFieldValue<string[]>(7),r.GetFieldValue<string[]>(8)));
    }

    public async Task<IActionResult> OnPostAsync(Guid id,int revision,string operation,string reason)
    {
        if(!CanEdit)return Forbid(AdminSecurity.Scheme);
        if(string.IsNullOrWhiteSpace(reason)||reason.Length>200||id==Guid.Empty)return BadRequest();
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        bool accountAction=operation is "restrict" or "allow" or "exclude" or "include";
        if(accountAction)
        {
            if(Member!=id)return BadRequest();
            await using var init=Database.Command(c,"""
                INSERT INTO series_accounts(user_id) SELECT id FROM users WHERE id=$1 ON CONFLICT DO NOTHING
                """,id);
            await init.ExecuteNonQueryAsync();
        }
        async Task<string?> State(){
            await using var query=Database.Command(c,accountAction?
                "SELECT to_jsonb(a)::text FROM series_accounts a WHERE user_id=$1 FOR UPDATE":
                """
                SELECT jsonb_build_object('hidden',hidden,'public',published,'revision',revision,
                    'open',(SELECT count(*) FROM series_reports WHERE series_id=$1 AND reviewed_at IS NULL))::text
                FROM user_series WHERE id=$1 FOR UPDATE
                """,id);
            return (string?)await query.ExecuteScalarAsync();
        }
        var before=await State();
        if(before is null)return NotFound();
        var sql=operation switch{
            "hide"=>"UPDATE user_series SET published=false,hidden=true,revision=revision+1 WHERE id=$1 AND revision=$2 AND published",
            "release"=>"UPDATE user_series SET hidden=false,revision=revision+1 WHERE id=$1 AND revision=$2 AND hidden",
            "review"=>"UPDATE series_reports SET reviewed_at=now() WHERE series_id=$1 AND revision<=$2 AND reviewed_at IS NULL AND EXISTS(SELECT 1 FROM user_series WHERE id=$1 AND revision=$2)",
            "restrict"=>"UPDATE series_accounts SET restricted=true WHERE user_id=$1 AND NOT restricted",
            "allow"=>"UPDATE series_accounts SET restricted=false WHERE user_id=$1 AND restricted",
            "exclude"=>"UPDATE series_accounts SET excluded=true WHERE user_id=$1 AND NOT excluded",
            "include"=>"UPDATE series_accounts SET excluded=false WHERE user_id=$1 AND excluded",
            _=>null
        };
        if(sql==null)return BadRequest();
        await using var change=Database.Command(c,sql,id);
        if(!accountAction)change.Parameters.AddWithValue(revision);
        if(await change.ExecuteNonQueryAsync()==0)return StatusCode(409,"상태가 변경되었습니다. 새로고침하세요.");
        await using var audit=Database.Command(c,"""
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,before_value,after_value,reason)
            VALUES($1,$2,$3,$4,$5::jsonb,$6::jsonb,$7)
            """,Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), "Series."+operation, id.ToString(),
            HttpContext.TraceIdentifier,before,(await State())!,reason.Trim());
        await audit.ExecuteNonQueryAsync();
        await tx.CommitAsync();
        Notice="처리 결과를 저장했습니다.";
        return RedirectToPage(new{Member,Offset});
    }
}
