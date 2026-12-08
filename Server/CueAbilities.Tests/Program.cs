using System.Text.Json;
using System.Reflection;
using Assets.Scripts.Prack.BackSys.GameData;
using MagicOnline.GameApi;
using MagicOnline.MatchSettlement;
using Microsoft.Extensions.Configuration;
using Npgsql;
int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine("PASS "+text);checks++;}
var artEnvironment=Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder().Environment;
var shopArt=new ShopImages(new ConfigurationBuilder().Build(),artEnvironment);
Check(shopArt.List().Count(x=>x.Key.StartsWith("Gameplay/CueShop/Display/"))==51,"all fifty-one display illustrations packaged for admin");
Check(shopArt.Preview("Gameplay/DailyCues20261126/AbyssalSoul")=="/shop-images/builtin/Gameplay/CueShop/Display/AbyssalSoul","admin resolves separate illustration from original skin key");
var ability=new CueAbilitySettings{Grade="B",Initial=[60,70,55,55],Maximum=[62,71,56,57],Reach=2};
Check(ability.Valid(),"valid B cue settings");Check(ability.Percent(60)==54 && ability.Percent(55)==50,"B grade multiplies by 90 percent and rounds halves up");
var levels=ability.Levels(5);Check(levels.SequenceEqual(new[]{62,71,56,57}),"four levels grow independently and cap at maxima");
var profile=new MatchEquipmentProfile{Ability=ability,Power=60,FollowThrough=70,Tip=55,ShotSeconds=55,CueTimeMin=20,CueTimeMax=40};
Check(Math.Abs(profile.PowerScale-.54f)<.00001 && Math.Abs(profile.EffectiveFollow(1)-.54f)<.00001,"follow maximum capability uses power, ignoring retired follow slot");
Check(profile.TipScale==.50f && profile.TurnSeconds(30)==30,"tip radius and Cue/Sec interpolation");
Check(new CueAbilitySettings{Grade="S"}.Valid() && new CueAbilitySettings{Grade="S"}.Percent(60)==60,"S grade accepts full capability");
Check(new CueAbilitySettings{Grade="C"}.Percent(60)==48,"C grade multiplies by 80 percent");
Check(!new CueAbilitySettings{Grade="X"}.Valid() && !new CueAbilitySettings{Initial=[101,0,0,0]}.Valid() && !new CueAbilitySettings{Reach=0}.Valid(),"invalid grade/levels/reach rejected");
foreach(var (grade,expected) in new[]{("C",80),("B",90),("A",100),("S",100)}) {
 var full=new CueAbilitySettings{Grade=grade,Initial=[100,100,100,100,100]};
 Check(full.Valid() && full.Percent(100)==expected && full.Percent(-1)==0 && full.Percent(101)==expected,"grade reduction and bounds "+grade);
 var fullProfile=new MatchEquipmentProfile{Ability=full,Power=100,Tip=100,Guide=100};
 Check(Math.Abs(fullProfile.TipScale-expected/100f)<.00001 && Math.Abs(fullProfile.PowerScale-expected/100f)<.00001 && Math.Abs(fullProfile.GuideScale-expected/100f)<.00001,"runtime uses grade reduction "+grade);
}
var edit = new MagicOnline.GameApi.Pages.Admin.ShopEditModel(null!, null!);
edit.PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() };
edit.HttpContext.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(new[]{new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role,"Owner")},"test"));
edit.Input.Kind="Cue"; edit.Input.Grade="C"; edit.Input.Visual="cue-test"; edit.Input.Price=0;
edit.Input.Initial=[100,0,83,42,67]; edit.Input.Maximum=[100,100,95,60,80];
edit.ModelState.AddModelError("Input.Name","exercise validation without saving a product");
await edit.OnPostAsync(null);
Check(edit.Input.Initial.SequenceEqual(new[]{100,0,83,42,67}) && edit.Input.Maximum.SequenceEqual(new[]{100,100,95,60,80}),"admin post preserves custom per-stat initial and maximum levels");
var legacy=new MatchEquipmentProfile{Power=20,ShotSeconds=5};Check(Math.Abs(legacy.PowerScale-1.2f)<.00001 && legacy.TurnSeconds(30)==35,"legacy frozen equipment remains compatible");
Check(profile.GuideScale==1 && legacy.GuideScale==1,"existing four-stat and frozen profiles keep full guide");
var guideAbility=new CueAbilitySettings{Grade="A",Initial=[60,70,55,55,50],Maximum=[62,71,56,57,52],Reach=2};
Check(guideAbility.Valid() && guideAbility.Levels(5)[4]==52,"guide grows and caps with other stats");
Check(new MatchEquipmentProfile{Ability=guideAbility,Guide=50}.GuideScale==.5f,"50 effective guide is half length");
Check(!new CueAbilitySettings{Initial=[100,100,100,50,101]}.Valid(),"guide above 100 rejected");
Check(!new CueAbilitySettings{Initial=[100,100,100,50,-1]}.Valid(),"negative guide rejected");
var bowl=new CueBowlState{Maximum=[20,10,30,20,40],Filled=[10,10,0,0,10]};
for(int i=0;i<60;i++){var sample=new CueBowlState{Maximum=[20,10,30,20,40],Filled=[10,10,0,0,10]};sample.Add(i);Check(sample.Filled[1]==10&&sample.Filled.Sum()==31,"full follow bowl excluded, one point only");}
bowl.Filled=(int[])bowl.Maximum.Clone();Check(!bowl.Add(0)&&!bowl.Complete,"full unapproved round discards points without completing");
bowl.Auto=true;Check(!bowl.Add(0),"automatic flag alone cannot invent a point");
Check(!new CueAbilitySettings{BowlMaximum=[0,1,1,1,1]}.Valid()&&!new CueAbilitySettings{BowlMaximum=[1,1]}.Valid(),"invalid bowl limits rejected");
var config=new ConfigurationBuilder().AddUserSecrets<Database>().Build();var cs=new NpgsqlConnectionStringBuilder(config.GetConnectionString("GameDb"));
if(cs.Host is not ("localhost" or "127.0.0.1"))throw new Exception("Local database only");
await using var root=NpgsqlDataSource.Create(cs.ConnectionString);string schema="cue_abilities_test_"+Guid.NewGuid().ToString("N");
await using(var q=root.CreateCommand("CREATE SCHEMA "+schema))await q.ExecuteNonQueryAsync();
try {
 cs.SearchPath=schema;await using var source=NpgsqlDataSource.Create(cs.ConnectionString);var db=new Database(source);await db.Migrate();
 await using var c=await source.OpenConnectionAsync();
 async Task<object?> Sql(string sql,params object[] args){object? result=null;foreach(var statement in sql.Split(';',StringSplitOptions.RemoveEmptyEntries)){var used=System.Text.RegularExpressions.Regex.Matches(statement,@"\$(\d+)").Select(m=>int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();await using var cmd=Database.Command(c,statement,args.Take(used).ToArray());result=await cmd.ExecuteScalarAsync();}return result;}
 Check(CueProgress.TimeRange(c)==(20,40),"fresh schema receives Cue/Sec seed");
 Check((bool)(await Sql("SELECT valid_cue_ability($1::jsonb)",JsonSerializer.Serialize(guideAbility,Database.Json)))!,"database accepts five-stat guide");
 Check(!(bool)(await Sql("SELECT valid_cue_ability($1::jsonb)","{\"Grade\":\"A\",\"Initial\":[100,100,100,50,101],\"Maximum\":[100,100,100,100,100],\"Reach\":100}"))!,"database rejects invalid guide");
 ability.Initial=[60,70,55,55,50];ability.Maximum=[62,71,56,57,52];
 var a=Guid.NewGuid();var b=Guid.NewGuid();foreach(var user in new[]{a,b})await Sql("INSERT INTO users(id,login_id,normalized_login,password_hash,nickname) VALUES($1,$2,$2,'test','test');INSERT INTO wallets(user_id,coin) VALUES($1,100000);INSERT INTO user_stats(user_id) VALUES($1)",user,user.ToString());
 await Sql("INSERT INTO shop_content_assets(asset_key) VALUES('cue-test') ON CONFLICT DO NOTHING");
 var cue=(long)(await Sql("INSERT INTO shop_products(kind,name,price_gem,visible,purchasable) VALUES('Cue','cue-test',0,true,true) RETURNING id"))!;
 await Sql("INSERT INTO shop_cues(product_id,visual,power_pct,follow_pct,tip_pct,shot_seconds,ability) VALUES($1,'cue-test',0,0,0,0,$2::jsonb)",cue,JsonSerializer.Serialize(ability,Database.Json));
 foreach(var user in new[]{a,b})await Sql("INSERT INTO shop_user_inventory(user_id,product_id) VALUES($1,$2);INSERT INTO shop_user_equipment(user_id,slot,product_id) VALUES($1,'Cue',$2)",user,cue);
 var sCue=(long)(await Sql("SELECT c.product_id FROM shop_cues c WHERE c.ability->>'Grade'='S' LIMIT 1"))!;
 var sPrice=(int)(await Sql("SELECT price_gem FROM shop_products WHERE id=$1",sCue))!;
 var sRevision=(int)(await Sql("SELECT revision FROM shop_products WHERE id=$1",sCue))!;
 bool membershipRequired=false;try{await new ShopPurchases(db).Buy(a,new ShopPurchaseRequest(Guid.NewGuid(),sCue,sPrice,sRevision));}catch(ApiFault error){membershipRequired=error.Message=="ShopCueRequiresMembership";}
 Check(membershipRequired,"S cue cannot be purchased permanently through the gem API");
 var service=new MatchEquipment(db);var id=Guid.NewGuid().ToString("N");var snapshot=await service.Freeze(id,a,b);
 Check(snapshot.Players.All(p=>p.Power==60 && p.TurnSeconds(30)==30 && p.TipScale==.50f),"database cue config reaches immutable match snapshot");
 Check(snapshot.Players[0].Guide==50 && Math.Abs(snapshot.Players[0].GuideScale-.45f)<.00001,"guide level and B grade reach frozen match profile");
 await Sql("INSERT INTO shop_cue_progress(user_id,product_id,bowls) VALUES($1,$2,$3::jsonb)",a,cue,JsonSerializer.Serialize(new CueBowlState{Maximum=[1,1,1,1,1],Auto=true},Database.Json));
 ability.BowlMaximum=[1,1,1,1,1];ability.BowlAuto=true;await Sql("UPDATE shop_cues SET ability=$2::jsonb WHERE product_id=$1",cue,JsonSerializer.Serialize(ability,Database.Json));
 var award=typeof(CueProgress).GetMethod("Award",BindingFlags.Static|BindingFlags.NonPublic)!;
 award.Invoke(null,[c,a,cue,"practice-one",1]);award.Invoke(null,[c,a,cue,"practice-one",1]);
 Check((long)(await Sql("SELECT shots FROM shop_cue_progress WHERE user_id=$1 AND product_id=$2",a,cue))! ==1,"point retry advances only once");
 award.Invoke(null,[c,a,cue,"practice-two",9]);
 var next=await service.Freeze(Guid.NewGuid().ToString("N"),a,b);
 Check(next.Players[0].Power==61 && next.Players[0].FollowThrough==71,"reach threshold upgrades owned cue on next match");
 Check((await service.Read(id,a)).Players[0].Power==60,"ongoing match retains pre-growth power");
 Check(next.Players[0].Guide==51 && (await service.Read(id,a)).Players[0].Guide==50,"guide growth affects next match only");
 Check(next.Players[1].Power==60,"other member progression remains independent");
 ability.Reach=100;await Sql("UPDATE shop_cues SET ability=$2::jsonb WHERE product_id=$1",cue,JsonSerializer.Serialize(ability,Database.Json));
 var retained=await service.Freeze(Guid.NewGuid().ToString("N"),a,b);Check(retained.Players[0].Power==61,"changing reach preserves earned level increases");
 // Exercise the actual first-settlement hook with one two-point bank event and one normal event.
 var rules=new MatchRulesContract{Version=5,Runtime=0,TargetScore=5,EntryCoin=1000,CoinPolicy=2};
 var store=new PostgresSettlementStore(db);var settlement=new SettlementService(store,new ServerClock());string match=Guid.NewGuid().ToString("N");
 settlement.Register(new(match,a.ToString(),b.ToString(),"A","B",3,1,1000,CoinPolicy.ScoreTransfer,"{}",rules));
 await service.Freeze(match,a,b);settlement.Ready(match,a.ToString(),rules);settlement.Ready(match,b.ToString(),rules);
 var coins=new ScoreCoinLedger(100000,100000,1000,5);coins.Add(1,0,1,2,true);coins.Add(2,0,3,1);
 var result=new ResultReport(5,0,0,coins.Events);settlement.ConfirmResult(match,a.ToString(),result);settlement.ConfirmResult(match,b.ToString(),result);settlement.ConfirmResult(match,a.ToString(),result);
 Check((long)(await Sql("SELECT shots FROM shop_cue_progress WHERE user_id=$1 AND product_id=$2",a,cue))! ==13,"bank contributes two points; settlement retries do not duplicate bowl points");
 await Sql("UPDATE shop_cue_progress SET shots=100000,steps=100000,progress=0 WHERE user_id=$1 AND product_id=$2",a,cue);
 var capped=await service.Freeze(Guid.NewGuid().ToString("N"),a,b);Check(capped.Players[0].Power==62 && capped.Players[0].Tip==56,"maximum levels enforced after many shots");
 var equipmentService=new ShopEquipment(db);var packIds=new List<long>();
 for(int n=0;n<7;n++){
  long pack=(long)(await Sql("INSERT INTO shop_products(kind,name,price_gem,visible,purchasable) VALUES('MessagePack',$1,0,true,true) RETURNING id","limit-test-"+n))!;
  packIds.Add(pack);await Sql("INSERT INTO shop_message_packs VALUES($1,'test');INSERT INTO shop_messages VALUES($1,1,$2);INSERT INTO shop_user_inventory(user_id,product_id) VALUES($3,$1)",pack,"message-"+n,a);
 }
 foreach(long pack in packIds.Take(4))await equipmentService.Set(a,new("MessagePack",pack,true));
 async Task<bool> TryEquip(long pack){try{await equipmentService.Set(a,new("MessagePack",pack,true));return true;}catch(ApiFault e) when(e.Message=="EquipmentMessagePackLimit"){return false;}}
 var concurrent=await Task.WhenAll(packIds.Skip(4).Take(2).Select(TryEquip));
 Check(concurrent.Count(ok=>ok)==1,"concurrent fifth and sixth equips admit exactly one under per-user lock");
 long fifth=(long)(await Sql("SELECT product_id FROM shop_user_selected_message_packs WHERE user_id=$1 AND product_id IN ($2,$3)",a,packIds[4],packIds[5]))!;
 await equipmentService.Set(a,new("MessagePack",fifth,true));
 Check((long)(await Sql("SELECT count(*) FROM shop_user_selected_message_packs WHERE user_id=$1",a))! ==5,"five selections retained and retry remains idempotent at capacity");
 Check(!await TryEquip(packIds[6]),"sixth selection rejected by API");
 var selectedPacks=await service.Freeze(Guid.NewGuid().ToString("N"),a,b);
 Check(selectedPacks.Players[0].MessagePacks.Length==5&&selectedPacks.Players[0].Messages.Length==5,"match contains five equipped packs only, excluding owned unequipped packs");
 await equipmentService.Set(a,new("MessagePack",fifth,false));await equipmentService.Set(a,new("MessagePack",packIds[6],true));
 Check((long)(await Sql("SELECT count(*) FROM shop_user_selected_message_packs WHERE user_id=$1",a))! ==5,"unequip frees a slot for replacement pack");
 // In-match cue changes use server-owned profiles and retain shot history for growth awards.
 var spare=(long)(await Sql("INSERT INTO shop_products(kind,name,price_gem,visible,purchasable) VALUES('Cue','spare',0,false,false) RETURNING id"))!;
 await Sql("INSERT INTO shop_cues(product_id,visual,power_pct,follow_pct,tip_pct,shot_seconds,ability) VALUES($1,'cue-test',0,0,0,0,$2::jsonb)",spare,JsonSerializer.Serialize(guideAbility,Database.Json));
 await Sql("INSERT INTO shop_user_inventory(user_id,product_id) VALUES($1,$2)",a,spare);
 string changing=Guid.NewGuid().ToString("N");
 settlement.Register(new(changing,a.ToString(),b.ToString(),"A","B",3,1,1000,CoinPolicy.ScoreTransfer,"{}",rules));
 await service.Freeze(changing,a,b);settlement.Ready(changing,a.ToString(),rules);settlement.Ready(changing,b.ToString(),rules);
 var selected=await service.SelectCue(changing,a,new MatchEquipment.CueSelection(spare,2));
 Check(selected.Players[0].CueId==cue&&selected.ForShot(0,1).CueId==cue&&selected.ForShot(0,2).CueId==spare,"cue switches from next shot without rewriting past profile");
 Check(selected.ForShot(1,2).CueId==cue,"opponent equipment unchanged");
 Check(selected.ForShot(0,2).Power==guideAbility.Initial[0],"selected cue stats loaded from server catalog");
 Check((await service.Read(changing,b)).ForShot(0,2).CueId==spare,"opponent can verify new cue independently");
 Check((long)(await Sql("SELECT product_id FROM shop_user_equipment WHERE user_id=$1 AND slot='Cue'",a))! == spare,"selection persisted for future matches");
 var again=await service.SelectCue(changing,a,new MatchEquipment.CueSelection(spare,2));
 Check(again.CueSelections.Length==1,"same-shot retry is idempotent");
 async Task Reject(Func<Task> action,string reason){try{await action();throw new Exception("Expected rejection: "+reason);}catch(ApiFault){Check(true,reason);}}
 await Reject(()=>service.SelectCue(changing,b,new MatchEquipment.CueSelection(spare,3)),"unowned cue rejected");
 await Reject(()=>service.SelectCue(changing,Guid.NewGuid(),new MatchEquipment.CueSelection(spare,3)),"nonparticipant rejected");
 await Reject(()=>service.SelectCue(changing,a,new MatchEquipment.CueSelection(spare,0)),"invalid shot index rejected");
 await Reject(()=>service.SelectCue(changing,a,new MatchEquipment.CueSelection(spare,1)),"out-of-order cue change rejected");
 var beforeGrowth=(long)(await Sql("SELECT shots FROM shop_cue_progress WHERE user_id=$1 AND product_id=$2",a,cue))!;
 var switchedCoins=new ScoreCoinLedger(100000,100000,1000,5);switchedCoins.Add(1,0,1,1);switchedCoins.Add(2,0,2,2,true);
 var switchedResult=new ResultReport(5,0,0,switchedCoins.Events);settlement.ConfirmResult(changing,a.ToString(),switchedResult);settlement.ConfirmResult(changing,b.ToString(),switchedResult);
 Check((long)(await Sql("SELECT shots FROM shop_cue_progress WHERE user_id=$1 AND product_id=$2",a,cue))! >=beforeGrowth,"old cue progression remains valid");
 Check((long)(await Sql("SELECT shots FROM shop_cue_progress WHERE user_id=$1 AND product_id=$2",a,spare))! ==2,"post-switch growth awarded to the cue used for that shot");
 await Reject(()=>service.SelectCue(changing,a,new MatchEquipment.CueSelection(0,3)),"settled match rejects changes");
 string casual=Guid.NewGuid().ToString("N");await service.Freeze(casual,a,b,true);
 var basic=await service.SelectCue(casual,a,new MatchEquipment.CueSelection(0,1));
 Check(basic.ForShot(0,1).CueId==0&&basic.ForShot(0,1).PowerScale==1,"basic cue can be equipped without ownership row");
 var retainedAbility=new CueAbilitySettings{Grade="C",Initial=[65,65,65,65,65],Maximum=[80,80,80,80,80]};
 await Sql("UPDATE shop_user_inventory SET cue_ability=$3::jsonb WHERE user_id=$1 AND product_id=$2",a,cue,JsonSerializer.Serialize(retainedAbility,Database.Json));
 var catalogQuery=(string)typeof(ShopCatalog).GetField("Query",BindingFlags.Static|BindingFlags.NonPublic)!.GetRawConstantValue()!;
 async Task<int[]> ReadInitial(bool inventory){
  await using var command=Database.Command(c,catalogQuery,a,inventory);
  using var json=JsonDocument.Parse((string)(await command.ExecuteScalarAsync())!);
  return json.RootElement.GetProperty("Products").EnumerateArray().Single(p=>p.GetProperty("Id").GetInt64()==cue).GetProperty("CueAbility").GetProperty("Initial").EnumerateArray().Select(n=>n.GetInt32()).ToArray();
 }
 Check((await ReadInitial(false)).SequenceEqual(ability.Initial),"shop uses current administrator catalog levels even when owned cue has older snapshot");
 Check((await ReadInitial(true)).SequenceEqual(retainedAbility.Initial),"inventory retains purchase-time cue ability snapshot");
 Check((long)(await Sql("SELECT shots FROM shop_cue_progress WHERE user_id=$1 AND product_id=$2",a,cue))! >=beforeGrowth,"reading current shop catalog does not reset owned cue growth");
 Console.WriteLine($"{checks} cue ability checks passed; live accounts unchanged");
}finally {await using var q=root.CreateCommand("DROP SCHEMA "+schema+" CASCADE");await q.ExecuteNonQueryAsync();}
