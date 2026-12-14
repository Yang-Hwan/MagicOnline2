using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Often;
[InitializeOnLoad] public static class ReplayVisualAudit
{
 static ReplayVisualAudit(){EditorApplication.update+=()=>{if(!File.Exists("Logs/replay-visual.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Logs/replay-visual.request");Run();};}
 public static void Run(){var log=new StringBuilder();try{
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Common/Prefabs/CoinAni.prefab");
  if(prefab.transform.Find("Root").localPosition!=Vector3.zero)throw new Exception("Coin emitter offset");
  foreach(var path in Directory.GetFiles(Path.Combine(Application.persistentDataPath,"MatchReplays"),"slot*.bin")){
   using var r=new BinaryReader(File.OpenRead(path));r.ReadInt32();int v=r.ReadInt32(),balls=r.ReadInt32();r.ReadInt32();r.ReadSingle();int count=r.ReadInt32();if(v>=2&&r.ReadBoolean())r.BaseStream.Position+=32;
   if(v==5){r.ReadInt32();int n=r.ReadInt32();r.BaseStream.Position+=n;}else if(v==4)r.BaseStream.Position+=count*(4L+52L*balls+54L);else continue;
   var data=MatchReplayPresentation.Read(r,count);
   var nodes=data.events.Where(e=>e.kind=="visual-node").Select(e=>JsonUtility.FromJson<ReplayVisualNode>(e.value)).ToDictionary(n=>n.id);
   var states=data.events.Where(e=>e.kind=="visual-state").Select(e=>JsonUtility.FromJson<ReplayVisualState>(e.value)).ToArray();
   var effectIds=nodes.Values.Where(n=>n.name.StartsWith("s")&&n.name.Contains("_")||n.name.Contains("thunderstorm")||n.name.Contains("weather")||n.name.StartsWith("Lightning")).Select(n=>n.id).ToHashSet();
   var frames=states.Where(s=>s.active&&s.enabled&&effectIds.Contains(s.id)).GroupBy(s=>s.id).Select(g=>g.First().frame).Distinct().OrderBy(f=>f).ToArray();
   foreach(var n in nodes.Values.Where(n=>n.canvas!=null&&n.canvas.root)){
    var active=states.FirstOrDefault(s=>s.id==n.id&&s.active);
    log.AppendLine($"{Path.GetFileName(path)} CANVAS {n.name} initial={n.canvas.size} active={active.size}");
   }
   var owner=new GameObject("Visual audit owner");MatchReplayStateDisplay display=null;
   try{display=new MatchReplayStateDisplay(owner.transform,data,null);
    var samples=states.Where(s=>s.active && s.enabled && nodes.TryGetValue(s.id,out var n) &&
        (n.name=="Held gauge percent" || n.kind=="particle" && n.particle.EndsWith("|deadLeaves_multi") && s.particleTime>.5f && s.particleTime<1.8f))
        .GroupBy(s=>s.id).Select(g=>g.First()).ToArray();
    foreach(int frame in frames.Concat(samples.Select(s=>s.frame)).Distinct().OrderBy(f=>f)){
     display.Apply(frame);
     foreach(var sample in samples.Where(s=>s.frame==frame)){
      if(nodes[sample.id].kind=="particle"){
       var ps=display.Root.GetComponentsInChildren<ParticleSystem>().First(p=>p.transform.parent.name=="s5_5"||p.transform.parent.name=="DeadLeaves");
       var mat=ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
       log.AppendLine($"Leaves frame={frame} count={ps.particleCount} queue={mat.renderQueue} atlas={mat.GetTexture("_BaseMap")?.name}");
       if(ps.particleCount==0||mat.renderQueue!=3000||!mat.GetTexture("_BaseMap"))throw new Exception("Missing leaf rendering data");
      }else{
       var label=display.Root.GetComponentsInChildren<TMPro.TMP_Text>().First(t=>t.name=="Held gauge percent");
       if(!label.enableVertexGradient||label.colorGradient.bottomLeft!=Assets.Scripts.Sight.Surface.Pavilion.ElasticShotControls.DigitColor(int.Parse(sample.text)))throw new Exception("Gauge gradient missing");
       log.AppendLine($"Gauge frame={frame} value={sample.text} color={label.colorGradient.bottomLeft}");
      }
     }
    }
    foreach(var c in display.Root.GetComponentsInChildren<CanvasScaler>(true))if(c.gameObject.activeInHierarchy&&c.name.Contains("weather")&&c.referenceResolution.x<=100)throw new Exception("Weather canvas still using temporary bounds");
    log.AppendLine($"PASS {Path.GetFileName(path)} nodes={nodes.Count} effect sample frames={frames.Length}");
   }finally{display?.Dispose();UnityEngine.Object.DestroyImmediate(owner);}
  }
  log.AppendLine("PASS visual archive reconstruction / centred coin prefab");
 }catch(Exception e){log.AppendLine(e.ToString());}File.WriteAllText("Logs/replay-visual-audit.txt",log.ToString());}
}
