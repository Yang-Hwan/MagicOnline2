using System.Text.Json;
using Assets.Scripts.Often;
string resources=Path.GetFullPath("Assets/Resources/StageReplaySeeds");
var catalog=JsonSerializer.Deserialize<BundledStageReplays.Catalog>(File.ReadAllText(Path.Combine(resources,"catalog.json")),new JsonSerializerOptions{IncludeFields=true})!;
byte[] Read(int slot)=>File.ReadAllBytes(Path.Combine(resources,$"slot{slot:00}.bytes"));
int checks=0;void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
string temp=Path.Combine(Path.GetTempPath(),"MagicOnlineStageReplayChecks-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
try{
 Check(catalog.entries.Length==61&&catalog.entries.Select(e=>e.slot).SequenceEqual(Enumerable.Range(1,61)),"61 source slots retain order 1..61");
 string fresh=Path.Combine(temp,"fresh");Check(BundledStageReplays.Install(fresh,catalog,Read)==61,"Fresh device imports all 61 records");
 foreach(var entry in catalog.entries){
  Check(File.ReadAllBytes(Path.Combine(fresh,$"slot{entry.slot:00}.bin")).SequenceEqual(Read(entry.slot)),"Identical replay bytes: "+entry.slot);
  Check(File.ReadAllText(Path.Combine(fresh,$"slot{entry.slot:00}.title.txt"))==entry.title,"Identical replay title: "+entry.slot);
 }
 File.Delete(Path.Combine(fresh,"slot01.bin"));File.Delete(Path.Combine(fresh,"slot01.title.txt"));
 Check(BundledStageReplays.Install(fresh,catalog,Read)==0&&!File.Exists(Path.Combine(fresh,"slot01.bin")),"Repeated open does not restore user-deleted slots");
 string occupied=Path.Combine(temp,"occupied");Directory.CreateDirectory(occupied);
 File.WriteAllBytes(Path.Combine(occupied,"slot01.bin"),new byte[]{7,8});File.WriteAllText(Path.Combine(occupied,"slot01.title.txt"),"my recording");
 File.WriteAllText(Path.Combine(occupied,"slot02.title.txt"),"reserved title");
 Check(BundledStageReplays.Install(occupied,catalog,Read)==59,"Existing recordings and title-only slots are preserved");
 Check(File.ReadAllBytes(Path.Combine(occupied,"slot01.bin")).SequenceEqual(new byte[]{7,8})&&File.ReadAllText(Path.Combine(occupied,"slot01.title.txt"))=="my recording","Local slot content and title not overwritten");
 Check(!File.Exists(Path.Combine(occupied,"slot02.bin"))&&File.ReadAllText(Path.Combine(occupied,"slot02.title.txt"))=="reserved title","Title-only local slot not overwritten");
 string corrupt=Path.Combine(temp,"corrupt");bool rejected=false;
 try{BundledStageReplays.Install(corrupt,catalog,slot=>slot==61?new byte[]{0}:Read(slot));}catch(InvalidDataException){rejected=true;}
 Check(rejected&&!Directory.Exists(corrupt),"Corrupt resource rejected before any slot is written");
 var invalid=new BundledStageReplays.Catalog{revision="invalid",entries=new[]{new BundledStageReplays.Entry{slot=101}}};rejected=false;
 try{BundledStageReplays.Install(corrupt,invalid,Read);}catch(InvalidDataException){rejected=true;}
 Check(rejected,"Out-of-range slot rejected");
 Console.WriteLine($"PASS: {checks} stage replay sharing checks; original recordings unchanged");
}finally{Directory.Delete(temp,true);}
