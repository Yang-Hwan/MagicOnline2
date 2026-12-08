using Assets.Scripts.Often;
string temp=Path.Combine(Path.GetTempPath(),"MagicOnlineSlotDeleteChecks-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
int checks=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
try{
 foreach(var fixture in new[]{("practice",20,0),("match",20,19),("stage",100,60)}){
  string dir=Path.Combine(temp,fixture.Item1);Directory.CreateDirectory(dir);int slot=fixture.Item3;string stem=$"slot{slot+1:00}";
  File.WriteAllBytes(Path.Combine(dir,stem+".bin"),new byte[]{1,2,3});File.WriteAllText(Path.Combine(dir,stem+".title.txt"),"title");
  File.WriteAllText(Path.Combine(dir,"slot02.bin"),"neighbor");File.WriteAllText(Path.Combine(dir,".shared-stage-imported"),"revision");
  string backup=ReplaySlotDeletion.Delete(dir,slot,fixture.Item2);
  Check(!File.Exists(Path.Combine(dir,stem+".bin"))&&!File.Exists(Path.Combine(dir,stem+".title.txt")),"Selected replay and title removed: "+fixture.Item1);
  Check(File.ReadAllBytes(Path.Combine(backup,stem+".bin")).SequenceEqual(new byte[]{1,2,3})&&File.ReadAllText(Path.Combine(backup,stem+".title.txt"))=="title","Backup retains full recording and title: "+fixture.Item1);
  Check(File.ReadAllText(Path.Combine(dir,"slot02.bin"))=="neighbor","Other slots unchanged: "+fixture.Item1);
  Check(File.ReadAllText(Path.Combine(dir,".shared-stage-imported"))=="revision","Seed import marker preserved: "+fixture.Item1);
  Check(ReplaySlotDeletion.Delete(dir,slot,fixture.Item2)==null,"Repeated delete is safe: "+fixture.Item1);
  bool rejected=false;try{ReplaySlotDeletion.Delete(dir,fixture.Item2,fixture.Item2);}catch(ArgumentOutOfRangeException){rejected=true;}
  Check(rejected,"Out-of-range slot rejected: "+fixture.Item1);
 }
 string titles=Path.Combine(temp,"titles");Directory.CreateDirectory(titles);File.WriteAllText(Path.Combine(titles,"slot01.title.txt"),"orphan");
 Check(ReplaySlotDeletion.Delete(titles,0,20)!=null&&!File.Exists(Path.Combine(titles,"slot01.title.txt")),"Title-only slot can be cleaned up");
 if(OperatingSystem.IsWindows()){
  string locked=Path.Combine(temp,"locked");Directory.CreateDirectory(locked);File.WriteAllText(Path.Combine(locked,"slot01.bin"),"recording");File.WriteAllText(Path.Combine(locked,"slot01.title.txt"),"locked title");
  using(var held=new FileStream(Path.Combine(locked,"slot01.title.txt"),FileMode.Open,FileAccess.Read,FileShare.None)){
   bool failed=false;try{ReplaySlotDeletion.Delete(locked,0,20);}catch(IOException){failed=true;}
   Check(failed&&File.ReadAllText(Path.Combine(locked,"slot01.bin"))=="recording","Partial failure rolls replay back when title is locked");
  }
  Check(File.ReadAllText(Path.Combine(locked,"slot01.title.txt"))=="locked title","Locked title survives failed deletion");
 }
 Console.WriteLine($"PASS: {checks} replay slot deletion checks; user recordings untouched");
}finally{Directory.Delete(temp,true);}
