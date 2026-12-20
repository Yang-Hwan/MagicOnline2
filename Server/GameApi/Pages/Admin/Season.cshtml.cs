using MagicOnline.GameApi.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MagicOnline.GameApi.Pages.Admin;

public class SeasonModel(Database db) : PageModel
{
    public sealed class Form
    {
        public int Revision { get; set; }
        public bool Enabled { get; set; }
        public DateOnly Starts { get; set; }
        public DateOnly Ends { get; set; }
        public bool Snow { get; set; }
        public bool Lights { get; set; }
        public bool Practice { get; set; }
        public bool AllHalls { get; set; }
        public int[] Halls { get; set; } = [];
    }
    [BindProperty] public Form Settings { get; set; } = new();
    public List<(int Id,string Name)> Arenas { get; } = [];
    public bool CanEdit => User.IsInRole("Operator") || User.IsInRole("Owner");
    [TempData] public string? Notice { get; set; }

    async Task LoadHalls()
    {
        var chart = await new AdminReadService(db).Chart("SkillMatch");
        int code = Array.IndexOf(chart.Columns,"HallIdx"), name = Array.IndexOf(chart.Columns,"HallName");
        foreach(var row in chart.Rows) Arenas.Add((int.Parse(row[code]),row[name]));
    }
    public async Task OnGetAsync()
    {
        var s = await ChristmasSettings.Load(db);
        Settings = new Form { Revision=s.Revision,Enabled=s.Enabled,Starts=s.Starts,Ends=s.Ends,
            Lights=s.Lights,Snow=s.Snow,Practice=s.Practice,AllHalls=s.AllHalls,Halls=s.Halls };
        await LoadHalls();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if(!CanEdit) return Forbid(AdminSecurity.Scheme);
        await LoadHalls();
        var ids = Settings.Halls.Distinct().Order().ToArray();
        if(Settings.Starts == default || Settings.Ends < Settings.Starts)
            ModelState.AddModelError("", "시작일과 종료일을 확인해 주세요.");
        if(ids.Any(id=>!Arenas.Any(h=>h.Id==id)))
            ModelState.AddModelError("", "경기장 목록이 변경됐습니다. 새로고침해 주세요.");
        if(Settings.Enabled && !Settings.Practice && !Settings.AllHalls && ids.Length==0)
            ModelState.AddModelError("", "적용할 경기장이나 싱글플레이를 선택해 주세요.");
        if(!ModelState.IsValid) return Page();
        var updated=new ChristmasSettings(Settings.Revision,Settings.Enabled,Settings.Starts,Settings.Ends,
            Settings.Lights,Settings.Snow,Settings.Practice,Settings.AllHalls,ids);
        if(!await updated.Save(db,User,HttpContext.TraceIdentifier))
        {
            Response.StatusCode=409;
            ModelState.AddModelError("", "다른 관리자가 변경했습니다. 새로고침 후 다시 시도해 주세요.");
            return Page();
        }
        Notice="시즌 설정을 저장했습니다. 다음 로그인부터 적용됩니다.";
        return RedirectToPage();
    }
}
