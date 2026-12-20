using System.Net;
using System.Text.Json;
using Assets.Scripts.Prack.BackSys.GameData;

internal static class UserSeriesChecks
{
    public static async Task Run(string at,string bt,Func<string,object?,string?,string,Task<(HttpStatusCode Status,JsonElement Body)>> call,Action<bool,string> check)
    {
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../Assets/Resources"));
        var samples=new List<SeriesEntry>();
        foreach(string catalog in new[]{"training","normal"}){
            using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"StageCourses",catalog+".json")));
            foreach(var mission in json.RootElement.GetProperty("missions").EnumerateArray()){
                if(!mission.TryGetProperty("source",out var source)||!source.GetString()!.StartsWith("StageCourses/"))continue;
                var shot=UserMissionReplay.Analyze(File.ReadAllBytes(Path.Combine(root,source.GetString()!+".bytes")),true);
                if(shot.Order!=mission.GetProperty("order").GetString()||shot.Score!=mission.GetProperty("scoreFrame").GetInt32())
                    throw new Exception("Mission analysis mismatch "+source);
                samples.Add(new SeriesEntry{Title="테스트",Id=Guid.NewGuid().ToString("N"),Data=Convert.ToBase64String(shot.Bytes)});
            }
        }
        check(samples.Count>=2,"analyzed recorded stage shots: "+samples.Count);
        const string path="/api/user-series";
        var item=new MissionSeries{Title="쓰리뱅크",Id=Guid.NewGuid().ToString("N"),Missions=samples.Take(2).ToList()};
        var url=path+"/"+item.Id;
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.OK,"save private series");
        check((await call(url,null,bt,"GET")).Status==HttpStatusCode.NotFound,"private series hidden");
        item.Public=true;item.Revision=1;item.Missions.Reverse();
        check((await call(path,item,bt,"POST")).Status==HttpStatusCode.Conflict,"prevent foreign overwrite");
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.OK,"publish series");
        var first=(await call(url,null,bt,"GET")).Body.GetProperty("Missions")[0];
        check(first.GetProperty("Data").GetString()==samples[1].Data,"public shot data and order");
        item.Id=Guid.NewGuid().ToString("N");item.Revision=0;
        item.OrderIds=new[]{item.Id,Guid.NewGuid().ToString("N")};
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.Conflict,"invalid order rolls back new series");
        item.OrderIds=new[]{url.Split('/').Last(),item.Id};
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.OK,"second series");
        var order=new {Ids=new[]{item.Id,url.Split('/').Last()}};
        check((await call(path+"/order",order,bt,"POST")).Status==HttpStatusCode.Conflict,"foreign sort denied");
        check((await call(path+"/order",order,at,"POST")).Status==HttpStatusCode.OK,"sort own series");
        check((await call(path,null,at,"GET")).Body.GetProperty("Items")[0].GetProperty("Id").GetString()==item.Id,"read custom order");
        item.Missions[0].Data="AAAA";item.Revision=1;
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.BadRequest,"reject broken replay");
    }
}
