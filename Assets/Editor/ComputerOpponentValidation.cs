using System;
using System.IO;
using System.Reflection;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Pavilion;
using Assets.TutorialInfo.Scripts.TableSet06.Excert.Match;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PracticeBallPointSmall = Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.BallPointSmall;
using PracticeBallPointBig = Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface.BallPointBig;

// Opt-in, local-only play-mode regression. Restores the original editor scene.
[InitializeOnLoad]
public static class ComputerOpponentValidation
{
    const string Key="ComputerOpponentValidation.Running", Request="Logs/computer-opponent.request", Report="Logs/computer-opponent-validation.txt";
    static int phase, balls, checks, beforeShots;
    static double changed;
    static PhysicsMng manager;
    static float previousGauge;
    static int gaugeChanges;
    static bool computerClockAdvanced, computerHudAdvanced;
    static bool computerPointShown;
    static ComputerOpponentValidation(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=State;}
    static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;}
    static void Next(int value){phase=value;if(value==2){gaugeChanges=0;previousGauge=0;computerClockAdvanced=computerHudAdvanced=computerPointShown=false;}changed=EditorApplication.timeSinceStartup;SessionState.SetInt(Key+".Checks",checks);File.WriteAllText("Logs/computer-opponent-progress.txt",$"balls={balls}, phase={phase}, checks={checks}");}
    static void Configure(int count)
    {
        typeof(PracticeSceneFlow).GetField("<Configuration>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,MatchConfiguration.VersusComputer(count));
        typeof(PracticeSceneFlow).GetField("<SelectedMode>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,count==3?PracticeSceneFlow.Mode.ThreeBall:PracticeSceneFlow.Mode.FourBall);
        SceneManager.LoadScene(PracticeSceneFlow.ScenePath);balls=count;Next(1);
    }
    [MenuItem("Tools/Magic Online/Validate Computer Opponent")]
    public static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new Exception("Save the current scene before validation.");
        SessionState.SetString(Key+".Scene",SceneManager.GetActiveScene().path);
        SessionState.SetBool(Key+".Background",Application.runInBackground);
        SessionState.SetBool(Key,true);
        SessionState.SetBool(Key+".Failed",false);
        bool expert=File.Exists("Logs/computer-expert.request");
        SessionState.SetBool(Key+".Expert",expert);
        if(expert)File.Delete("Logs/computer-expert.request");
        bool strength=File.Exists("Logs/computer-strength.request");
        SessionState.SetBool(Key+".Strength",strength);
        if(strength)File.Delete("Logs/computer-strength.request");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorApplication.isPlaying=true;
    }
    static void State(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){Application.runInBackground=true;checks=0;Next(0);}
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key,false);Application.runInBackground=SessionState.GetBool(Key+".Background",false);
            string original=SessionState.GetString(Key+".Scene","");if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);
            if(!SessionState.GetBool(Key+".Failed",false))File.WriteAllText(Report,$"PASS: {SessionState.GetInt(Key+".Checks",0)} checks. 3/4 ball automatic computer shots, input lock, tools-open play and replay suspension, opponent toggle, legacy practice configuration.");
        }
    }
    static void Tick()
    {
        if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(!SessionState.GetBool(Key,false))
        {
            if(File.Exists(Request)&&!EditorApplication.isPlayingOrWillChangePlaymode){File.Delete(Request);Run();}return;
        }
        if(!EditorApplication.isPlaying)return;
        try
        {
            double elapsed=EditorApplication.timeSinceStartup-changed;
            if(elapsed>(phase==8?420:60))throw new Exception($"Computer opponent timed out: balls={balls}, phase={phase}");
            if(phase==0){
                var direct=new MatchShotCommand{yaw=10};var bank=new MatchShotCommand{yaw=90};
                var routeRandom=new System.Random(2718);
                Check(ComputerShotPlanner.ChooseScoringRoute(null,bank,routeRandom)==bank,"Bank-only scoring route rejected");
                Check(ComputerShotPlanner.ChooseScoringRoute(direct,null,routeRandom)==direct,"Object-only scoring route rejected");
                Check(ComputerShotPlanner.ChooseScoringRoute(null,null,routeRandom)==null,"Missing scoring route invented");
                int banks=0;
                for(int sample=0;sample<10000;sample++)
                    if(ComputerShotPlanner.ChooseScoringRoute(direct,bank,routeRandom)==bank)banks++;
                Check(banks>=1850 && banks<=2150,"Bank choice is not approximately 20 percent");
                File.WriteAllText("Logs/computer-route-selection.txt",$"PASS: bank-only, object-only, no scoring route; both available: object={10000-banks}, bank={banks} / 10000.");
                Check(ComputerShotPlanner.ForbiddenBankRoute(1,2,false),"One bank/object/rail/object accepted");
                Check(ComputerShotPlanner.ForbiddenBankRoute(3,4,false),"Multiple banks/object/rail/object accepted");
                Check(!ComputerShotPlanner.ForbiddenBankRoute(1,3,true),"Ticky exception rejected");
                Check(!ComputerShotPlanner.ForbiddenBankRoute(3,3,false),"Banks/object/object rejected");
                Check(!ComputerShotPlanner.ForbiddenBankRoute(0,3,false),"Object-first route rejected");
                Check(!ComputerShotPlanner.ForbiddenBankRoute(1,-1,false),"Missing second object treated as complete");
                Check(!MatchConfiguration.Practice(4).HasComputerOpponent,"Legacy practice changed");Configure(4);
            }
            else if(phase==1)
            {
                manager=UnityEngine.Object.FindAnyObjectByType<PhysicsMng>();
                if(!manager||manager.inMove||!PoolCoach.Instance.isMatchTimePlay)return;
                Check(manager.ballcs.Length==balls && manager.ComputerOpponentEnabled,"Computer configuration not applied");
                Check(PoolPlayer.turnId==0 && !manager.IsComputerTurn && ShotCtrl.canControl,"Human first turn locked");
                Check(PoolPlayer.players[1].name=="컴퓨터","Opponent name incorrect");
                var controller=manager.GetComponent<ShotCtrl>();
                var indicator=UnityEngine.Object.FindAnyObjectByType<PracticeBallPointSmall>();
                var selector=indicator.pointBig.GetComponent<PracticeBallPointBig>();
                // Exercise the real countdown-expiry path without moving any balls.
                void DirtyControls()
                {
                    var aim=controller.CapturePracticeAim();aim.vertical=Quaternion.Euler(35,0,0);
                    aim.contact=new Vector3(.01f,.01f,0);aim.normal=new Vector2(.4f,.3f);aim.follow=.8f;
                    controller.RestorePracticeAim(aim);controller.ShowOnlineStroke(.7f,.8f);
                    indicator.pointBig.SetActive(true);
                    selector.ShowComputerPoint(aim.normal,indicator.transform.localRotation);
                    if(indicator.blindBack)indicator.blindBack.SetActive(true);
                }
                void CheckDefaults()
                {
                    var aim=controller.CapturePracticeAim();
                    Check(controller.force==0 && controller.forceHandle.localPosition==Vector3.zero,"Turn power did not reset");
                    Check(Mathf.Abs(controller.pull-ShotCtrl.DefaultFollowThrough)<.0001f,"Turn follow-through did not reset");
                    Check(aim.normal==Vector2.zero && aim.contact.sqrMagnitude<.000001f,"Physical contact did not reset");
                    Check(Quaternion.Angle(aim.vertical,Quaternion.identity)<.001f,"Elevation did not reset");
                    Check(selector.transform.Find("BallFrm/Point").GetComponent<RectTransform>().anchoredPosition==Vector2.zero &&
                        indicator.transform.Find("Point").GetComponent<RectTransform>().anchoredPosition==Vector2.zero,"Contact UI did not reset");
                    Check(!indicator.pointBig.activeSelf && (!indicator.blindBack || !indicator.blindBack.activeSelf),"Old selector remained open");
                }
                DirtyControls();controller.CueReadyShot();CheckDefaults();
                for(int timeout=0;timeout<2;timeout++)
                {
                    DirtyControls();int previousTurn=PoolPlayer.turnId;
                    typeof(PoolCoach).GetMethod("CallOnUpdateTime",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(PoolCoach.Instance,new object[]{100000f});
                    Check(PoolPlayer.turnId!=previousTurn,"Timeout did not change turn");
                    Check(PoolCoach.Instance.playTime==0 && PoolCoach.Instance.calculateTime,"Timeout did not restart clock");
                    CheckDefaults();
                }
                var originalAim=controller.CapturePracticeAim();
                var dot=selector.transform.Find("BallFrm/Point").GetComponent<RectTransform>();
                float pointRadius=(indicator.bigBallFrm.sizeDelta.x-dot.sizeDelta.x)*.5f;
                foreach(var contact in new[]{new Vector2(.45f,.3f),new Vector2(-.4f,-.2f),Vector2.zero})
                {
                    selector.ShowComputerPoint(contact,indicator.transform.localRotation);
                    Check(Vector2.Distance(dot.anchoredPosition,contact*pointRadius)<.01f,"Computer point coordinates incorrect");
                    Check(controller.CapturePracticeAim().contact==originalAim.contact && controller.pushNormal==originalAim.normal,"Indicator changed physical cue contact");
                    Check(!indicator.pointBig.activeSelf && ShotCtrl.canControl,"Showing contact opened popup or locked human input");
                }
                beforeShots=manager.ComputerShotsPlayed;
                if(SessionState.GetBool(Key+".Expert",false)){Next(8);manager.StartCoroutine(ComputerExpertValidation.Run(manager));}
                else if(SessionState.GetBool(Key+".Strength",false)){Next(8);manager.StartCoroutine(ComputerStrengthValidation.Run(manager));}
                else {PoolCoach.Instance.ChangeTurnReady();Next(2);}
            }
            else if(phase==8 && (SessionState.GetBool(Key+".Expert",false)?ComputerExpertValidation.Finished:ComputerStrengthValidation.Finished))
            {
                Check(SessionState.GetBool(Key+".Expert",false)?ComputerExpertValidation.Passed:ComputerStrengthValidation.Passed,"Computer benchmark failed; see Logs/computer-expert-"+balls+".txt");
                beforeShots=manager.ComputerShotsPlayed;
                PoolCoach.Instance.ChangeTurnReady();Next(2);
            }
            else if(phase==2)
            {
                if(manager.ComputerShotsPlayed<=beforeShots)
                {
                    var preparingShot=manager.GetComponent<ShotCtrl>();
                    if(manager.ComputerIsThinking && !preparingShot.IsShotAnimating)
                    {
                        float gauge=preparingShot.forceHandle.localPosition.y;
                        if(Mathf.Abs(gauge-previousGauge)>.001f)gaugeChanges++;
                        previousGauge=gauge;
                        computerClockAdvanced |= PoolCoach.Instance.playTime>.0001f;
                        var hud=UnityEngine.Object.FindAnyObjectByType<MatchHudView>();
                        computerHudAdvanced |= hud && hud.TimerRunning && hud.RemainingRatio<.9999f;
                        if(preparingShot.HasPreparedComputerStroke)
                        {
                            var indicator=UnityEngine.Object.FindAnyObjectByType<PracticeBallPointSmall>();
                            var bigDot=indicator.bigBallFrm.Find("Point").GetComponent<RectTransform>();
                            float radius=(indicator.bigBallFrm.sizeDelta.x-bigDot.sizeDelta.x)*.5f;
                            var expected=Vector2.ClampMagnitude(preparingShot.PreparedComputerContact,1)*radius;
                            float scale=((RectTransform)indicator.transform).sizeDelta.x/indicator.bigBallFrm.sizeDelta.x;
                            var displayed=indicator.transform.Find("Point").GetComponent<RectTransform>().anchoredPosition;
                            computerPointShown |= Vector2.Distance(displayed,expected*scale)<.01f;
                        }
                    }
                    return;
                }
                Check(gaugeChanges>=2,"Computer pre-shot gauge did not animate across frames");
                Check(computerClockAdvanced,"Computer thinking froze the turn countdown");
                Check(computerHudAdvanced,"Computer thinking froze the green HUD countdown bar");
                Check(computerPointShown,"Computer contact was not shown before the shot");
                Check(manager.ComputerCandidatesEvaluated>0,"Computer did not evaluate candidates");
                Check(manager.inMove,"Computer shot did not move balls");
                Check(manager.IsComputerTurn && !ShotCtrl.canControl,"Computer input was not locked");Next(3);
            }
            else if(phase==3)
            {
                var shot=manager.GetComponent<ShotCtrl>();
                if(manager.inMove||shot.IsShotAnimating||!PoolCoach.Instance.calculateTime)return;
                manager.SetComputerOpponentEnabled(false);
                Check(!manager.ComputerIsThinking && !manager.IsComputerTurn && ShotCtrl.canControl,"Toggle did not restore manual input");
                PoolPlayer.SetTurn(1);PoolCoach.Instance.TurnChanged();beforeShots=manager.ComputerShotsPlayed;Next(4);
            }
            else if(phase==4 && elapsed>.8)
            {
                Check(manager.ComputerShotsPlayed==beforeShots,"Disabled computer still shot");
                typeof(PhysicsMng).GetMethod("TogglePracticeTools",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(manager,null);
                manager.SetComputerOpponentEnabled(true);Next(5);
            }
            else if(phase==5 && manager.ComputerShotsPlayed>beforeShots)
            {
                Check(manager.PracticeToolsVisible,"Tools unexpectedly closed");
                Check(manager.LastComputerShot.power>=.15f,"Invisible fallback shot selected");
                Check(manager.ComputerSearchSeconds<8,"Computer search exceeded response budget");
                Next(9);
            }
            else if(phase==9)
            {
                if(manager.inMove||manager.GetComponent<ShotCtrl>().IsShotAnimating||!PoolCoach.Instance.calculateTime)return;
                manager.SetComputerOpponentEnabled(false);
                PoolPlayer.SetTurn(1);PoolCoach.Instance.TurnChanged();beforeShots=manager.ComputerShotsPlayed;
                manager.SetComputerOpponentEnabled(true);
                manager.OpenReplaySlots();Next(6);
            }
            else if(phase==6 && elapsed>.8)
            {
                Check(manager.ReplayLoadMode && !manager.ComputerIsThinking && manager.ComputerShotsPlayed==beforeShots,"Replay browser did not suspend computer");
                manager.ExitPracticeReplay();
                if(balls==4)Configure(3);else{Next(7);EditorApplication.isPlaying=false;}
            }
        }
        catch(Exception e){SessionState.SetBool(Key+".Failed",true);File.WriteAllText(Report,"FAIL: "+e);Debug.LogException(e);EditorApplication.isPlaying=false;}
    }
}
