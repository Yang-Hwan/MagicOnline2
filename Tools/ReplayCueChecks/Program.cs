using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
int checks=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
foreach(string grade in new[]{"C","B","A","S"}){
 var profile=new MatchEquipmentProfile{UserId="private",CharacterId=77,Messages=new[]{"private message"},CueId=17,CueVisual="Gameplay/ShopCues/Seraphim",Power=72,FollowThrough=65,Tip=54,Guide=33,ShotSeconds=61,CueTimeMin=20,CueTimeMax=40,Ability=new CueAbilitySettings{Grade=grade}};
 var snapshot=ReplayCueSnapshot.Copy(profile);profile.Power=100;profile.Ability.Initial[0]=1;
 Check(snapshot.Power==72&&snapshot.Ability.Initial[0]==85,"Snapshot detached from live growth/equipment: "+grade);
 Check(snapshot.UserId==""&&snapshot.CharacterId==0&&snapshot.Messages.Length==0,"No account/character/message data copied: "+grade);
 using var stream=new MemoryStream();using(var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true))ReplayCueSnapshot.Write(writer,snapshot);
 stream.Position=0;MatchEquipmentProfile loaded;using(var reader=new BinaryReader(stream,System.Text.Encoding.UTF8,true))loaded=ReplayCueSnapshot.Read(reader);
 Check(loaded.CueId==17&&loaded.CueVisual==snapshot.CueVisual,"Cue identity round-trips: "+grade);
 Check(loaded.PowerScale==snapshot.PowerScale&&loaded.TipScale==snapshot.TipScale&&loaded.GuideScale==snapshot.GuideScale&&loaded.TurnSeconds(30)==snapshot.TurnSeconds(30),"Effective behavior round-trips without repeated grade conversion: "+grade);
 var resolved=ReplayCueSnapshot.Resolve(null,loaded);Check(resolved.Power==72,"Recorded values become mission defaults: "+grade);
 var overridden=ReplayCueSnapshot.Resolve(new MatchEquipmentProfile{Power=10},loaded);Check(overridden.PowerScale==1.1f&&loaded.Power==72,"Explicit mission override wins without modifying recording: "+grade);
}
var legacy=ReplayCueSnapshot.Resolve(null,null);Check(legacy.PowerScale==1&&legacy.TipScale==1&&legacy.GuideScale==1&&legacy.TurnSeconds(30)==30,"Recordings without metadata retain prior neutral stage behavior");
using(var s=new MemoryStream()){using(var w=new BinaryWriter(s,System.Text.Encoding.UTF8,true))ReplayCueSnapshot.Write(w,new MatchEquipmentProfile());s.Position=0;using var r=new BinaryReader(s);Check(ReplayCueSnapshot.Read(r).PowerScale==1,"Basic cue round-trips");}
using(var s=new MemoryStream(new byte[]{99,0,0,0})){bool failed=false;try{using var r=new BinaryReader(s);ReplayCueSnapshot.Read(r);}catch(InvalidDataException){failed=true;}Check(failed,"Unsupported metadata rejected");}
Console.WriteLine($"PASS: {checks} replay cue snapshot checks");
