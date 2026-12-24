using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Consist;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class StageCoursesValidation
{
    const string Folder="Logs/StageCourses/";
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static StageCoursesValidation(){EditorApplication.update+=()=>{
        if(!File.Exists(Folder+"run.request")||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        File.Delete(Folder+"run.request");Run();
    };}
    [MenuItem("Tools/Magic Online/Validate Stage Courses")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("Stage course validation");root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        var oldCourse=StageMissions.SelectedCourse;int oldStage=StageMissions.Current;
        int checks=0;string context="";
        try {
            Array.Clear((Array)typeof(StageMissions).GetField("catalogs",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null),0,2);
            void Check(bool ok,string label){if(!ok)throw new Exception(context+": "+label);checks++;}
            var table=root.AddComponent<PhysicsMng>();table.ballcs=new BallC[4];
            var read=typeof(PhysicsMng).GetMethod("ReadReplay",Flags);
            foreach(var course in new[]{StageMissions.Course.Training,StageMissions.Course.Normal}) {
                StageMissions.Select(course);int episode=0,slot=0;var ids=new HashSet<string>();
                Check(StageMissions.Count==(StageMissions.IsTraining?149:69),"All populated source slots bundled");
                for(int id=1;id<=StageMissions.Count;id++) {
                    var m=StageMissions.Get(id);context=course+" "+id+" "+m.reference+" "+m.originalSlot;
                    Check(ids.Add(m.id),"Stable unique mission ID");
                    Check(m.episode>episode||m.episode==episode&&m.originalSlot>slot,"Episode then slot ordering");episode=m.episode;slot=m.originalSlot;
                    var asset=Resources.Load<TextAsset>(m.source);Check(asset,"Bundled source, no PC file dependency");
                    var frames=(IList)Activator.CreateInstance(read.GetParameters()[1].ParameterType);object[] args={null,frames,0,0f,null};
                    using(var reader=new BinaryReader(new MemoryStream(asset.bytes))){args[0]=reader;read.Invoke(table,args);Check(reader.BaseStream.Position==reader.BaseStream.Length,"Production replay reader consumes full recording");}
                    Check((int)args[2]==m.cue&&m.scoreFrame<frames.Count,"Cue and scoring frame");
                    var positions=frames[0].GetType().GetField("positions");
                    var path=new List<Vector2>();
                    for(int f=0;f<=m.scoreFrame;f++){var p=((Vector3[])positions.GetValue(frames[f]))[m.cue];path.Add(new Vector2((p.x+1.304f)/2.606f,(.473f-p.z)/1.265f));}
                    var markers=StageMissions.FindDemoCushions(m,path);
                    Check(markers.Length==Math.Min(StageMissions.OrderedCushionLimit,m.order.Replace("O","").Length),"Only first three cushions have required markers");
                    Check(!string.IsNullOrEmpty(m.reference)==StageMissions.IsTraining,"Training attribution only");
                    Check(m.objectBalls!=null && m.objectBalls.Length==m.order.Length-m.order.Replace("O","").Length,"Actual ball ID for every object contact");
                    var exact=new StageMissions.Shot(m);var reversed=new StageMissions.Shot(m);int objectIndex=0;
                    foreach(char c in m.order) {
                        if(c=='O') {
                            int ball=m.objectBalls[objectIndex++];
                            Check(ball>=0&&ball<m.balls&&ball!=m.cue&&(m.balls!=4||ball>=2),"Valid recorded object identity");
                            exact.Ball(ball);reversed.Ball(ball==m.FirstObject?m.SecondObject:m.FirstObject);
                        } else {exact.Rail(c);reversed.Rail(c);}
                    }
                    Check(exact.RouteMatched && exact.Passed==(m.balls==3),"Only three-ball wins at the scoring contact");
                    exact.Finish();reversed.Finish();
                    Check(exact.Passed,"Demonstration ball identities pass");
                    Check(reversed.Scored&&reversed.Passed==m.AllowsObjectSwap,"Reversed objects allowed only for three opening banks");
                    Resources.UnloadAsset(asset);
                }
            }
            var cue=StageMissions.CreateCue();Check(cue.CueId==0&&cue.CueVisual==""&&cue.PowerScale==1&&cue.FollowScale==1&&cue.TipScale==1&&Mathf.Abs(cue.GuideScale-.2f)<.0001f&&cue.Ability.Percent(cue.ShotSeconds)==100,"Fixed basic cue stats in both courses");
            context="First three cushion scoring";
            StageMissions.Shot Shoot(int balls,string expected,string actual,bool finish=true,int cueId=0) {
                var shot=new StageMissions.Shot(new StageMissions.Mission{balls=balls,cue=cueId,order=expected,objectBalls=balls==3?new[]{1,2}:new[]{2,3}});
                foreach(char contact in actual) {
                    if(char.IsDigit(contact))shot.Ball(contact-'0');else shot.Rail(contact);
                }
                if(finish)shot.Finish();
                return shot;
            }
            Check(StageMissions.RequiredOrder("OLTRBLO")=="OLTRO","Five rails reduce to three without removing object contacts");
            Check(Shoot(3,"OLTRBLO","1LTR2").Passed,"Three required rails suffice instead of five");
            Check(Shoot(3,"OLTRBLO","1LTRTTBB2").Passed,"Different extra rails do not invalidate score");
            Check(Shoot(4,"OLTRBLO","2LTR3").Passed,"Same relaxed rule in four-ball");
            Check(Shoot(4,"OLTRBLO","2LTRLLBT3").Passed,"Four-ball additional rails ignored");
            Check(!Shoot(3,"OLTRBLO","1LRT2").Passed,"Wrong early order still fails");
            Check(!Shoot(3,"OLTRBLO","1LT2").Scored,"Three-ball still needs three rails");
            Check(!Shoot(4,"OLTRBLO","2LT3").Passed,"Four-ball still needs all required rails");
            Check(!Shoot(3,"OLTRBLO","1LTR").Passed,"Matching rails alone is not success");
            Check(!Shoot(4,"OLTRBLO","2LTR13").Passed,"Four-ball opponent cue still fouls");
            var pending=Shoot(4,"OLTRO","2LTR3",finish:false);
            Check(pending.RouteMatched&&!pending.Passed&&!pending.Decided,"Do not award stars while four balls are moving");
            pending.Rail('B');pending.Ball(2);
            Check(pending.RouteMatched&&pending.Cushions==3,"Later rails and red contacts do not change the route");
            pending.Ball(1);pending.Finish();
            Check(pending.Fouled&&!pending.Scored&&!pending.Passed,"Late opponent cue contact invalidates an otherwise correct shot");
            var stopped=Shoot(4,"OLTRO","2LTR3B2");
            stopped.Ball(1);
            Check(stopped.Passed&&!stopped.Fouled,"No new contacts count after all balls stop");
            Check(Shoot(4,"OLTRO","2LTR30",cueId:1).Fouled,"Yellow cue fouls on late contact with white");
            Check(Shoot(4,"TRBOO","TRB321").Fouled,"Swapping reds after three banks still checks late fouls");
            Check(Shoot(3,"OLTRO","1LTR2",finish:false).Passed,"Three-ball still wins immediately");
            Check(Shoot(3,"LTBROO","LTB1RR2").Passed,"Four-bank demonstration accepts first three banks and two objects");
            Check(!Shoot(3,"OLTRO","L1TR2").Passed,"Object versus bank contact order preserved");
            Check(Shoot(3,"OLLTBO","1LLT2").Passed,"Repeated same side counts as separate rail contacts");
            Check(Shoot(4,"OTBO","2TB3").Passed&&!Shoot(4,"OTBO","2TL3").Passed,"Short missions keep their full required sequence");
            Check(Shoot(3,"OLTRO","1LTR2BBBB").Passed,"Post-score contacts remain ignored");
            Check(Shoot(3,"TRBOO","TRB21").Passed,"Three-bank example permits reversed objects");
            Check(Shoot(4,"TRBOO","TRB32").Passed,"Four-ball three-bank permits reversed reds");
            var twoBank=Shoot(3,"TROBO","TR2B1");
            Check(twoBank.Scored&&!twoBank.Passed,"Two-bank example scores but fails with reversed objects");
            foreach(var stageSound in new[]{SoundCue.StageStar,SoundCue.StageFailure,SoundCue.StageFoul,SoundCue.StageExhausted})
                GameAudioValidation.Check(stageSound.ToString(),ref checks,"Audio/Results/");
            Check(StageResultAudio.ForShot(Shoot(3,"OLTRO","1LTR2"),6)==null,"Winning shot stays silent until stars land");
            Check(StageResultAudio.ForShot(stopped,1)==null,"Last-attempt win also waits for its half star");
            Check(StageResultAudio.ForShot(twoBank,2)==SoundCue.StageFailure,"Wrong route plays retry cue");
            Check(StageResultAudio.ForShot(pending,2)==SoundCue.StageFoul,"Late opponent cue plays foul cue");
            Check(StageResultAudio.ForShot(twoBank,1)==SoundCue.StageExhausted &&
                  StageResultAudio.ForShot(pending,1)==SoundCue.StageExhausted,"Final failure plays only exhaustion cue");

            var stamp=root.AddComponent<StageStarStamp>();
            var stars=new Image[3];
            for(int i=0;i<stars.Length;i++){
                var star=new GameObject("Test star",typeof(RectTransform),typeof(Image));
                star.transform.SetParent(root.transform,false);stars[i]=star.GetComponent<Image>();
            }
            stamp.Initialize(stars);
            int hits=0;
            stamp.Begin(5,()=>hits++);
            stamp.Advance(.29f);Check(hits==0,"No sound before landing");
            stamp.Advance(.02f);stamp.Advance(.78f);Check(hits==1,"First landing sounds once");
            stamp.Advance(.02f);Check(hits==2,"Second star lands at 1.1s");
            stamp.Advance(.8f);stamp.Advance(1);
            Check(hits==3 && stars[2].fillAmount==.5f,"Half star also sounds once");
            stamp.Begin(1,()=>hits++);stamp.Advance(.31f);stamp.Advance(.8f);
            Check(hits==4,"Only earned stars sound on a new win");
            stamp.Begin(6,()=>hits++);stamp.Advance(.1f);stamp.Begin(6);stamp.Advance(.31f);
            Check(hits==4,"Reopening a result before first landing silences pending stars");
            stamp.Begin(6,()=>hits++);stamp.Advance(1.91f);stamp.Clear();stamp.Advance(1);
            Check(hits==5,"Skip stale impacts after a long frame");
            Check(Shoot(3,"TROBO","TR1B2").Passed,"Two-bank original order passes");
            Check(!Shoot(3,"TRBOO","TBR21").Passed,"Three-bank still requires correct cushion order");
            Check(!Shoot(3,"TRBOO","TRB221").Passed,"Extra object contacts still fail");
            Check(!Shoot(4,"TRBOO","TRB312").Passed,"Three-bank exception does not waive four-ball foul");
            Check(Shoot(3,"TRBLOO","TRB21").Passed,"Extra opening rails remain optional");
            var key=typeof(StageMissions).GetMethod("Key",BindingFlags.Static|BindingFlags.NonPublic);
            StageMissions.Select(StageMissions.Course.Training);string training=(string)key.Invoke(null,new object[]{1});
            StageMissions.Select(StageMissions.Course.Normal);string normal=(string)key.Invoke(null,new object[]{1});
            Check(training!=normal&&normal.EndsWith(StageMissions.Get(1).id),"Separate, stable progress keys");
            // Exercise actual menu construction and selection, not a copy of its layout.
            var menu=root.AddComponent<BottomMenuView>();
            var design=new GameObject("Design",typeof(RectTransform));design.transform.SetParent(root.transform,false);((RectTransform)design.transform).sizeDelta=new Vector2(1672,941);
            typeof(BottomMenuView).GetField("design",Flags).SetValue(menu,design.GetComponent<RectTransform>());
            typeof(BottomMenuView).GetField("font",Flags).SetValue(menu,Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF"));
            typeof(BottomMenuView).GetMethod("OpenStageSelection",Flags).Invoke(menu,null);
            var buttons=design.GetComponentsInChildren<Button>(true);
            var trainingButton=Array.Find(buttons,b=>b.name=="훈련");var normalButton=Array.Find(buttons,b=>b.name=="일반");
            Check(trainingButton&&normalButton,"Two mode choices");trainingButton.onClick.Invoke();
            Check(StageMissions.IsTraining&&design.transform.Find("StageList"),"Training choice opens mission list");
            var back=Array.Find(design.GetComponentsInChildren<Button>(true),b=>b.name=="Back");back.onClick.Invoke();
            normalButton=Array.Find(design.GetComponentsInChildren<Button>(true),b=>b.name=="일반");normalButton.onClick.Invoke();
            Check(!StageMissions.IsTraining,"Normal choice opens independent course");
            File.WriteAllText(Folder+"result.txt",$"PASS {checks} checks; training 149, normal 69; bundled sources, markers, cue stats, progress isolation, menu navigation");
        } catch(Exception ex){File.WriteAllText(Folder+"result.txt",context+"\n"+ex);Debug.LogException(ex);}
        finally {
            StageMissions.Select(oldCourse);typeof(StageMissions).GetField("<Current>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,oldStage);
            UnityEngine.Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
