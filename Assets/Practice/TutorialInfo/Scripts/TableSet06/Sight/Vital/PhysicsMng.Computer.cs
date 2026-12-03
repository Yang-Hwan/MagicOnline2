using System.Collections;
using System.Collections.Generic;
using Assets.Scripts.Often;
using Assets.TutorialInfo.Scripts.TableSet06.Excert.Match;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Surface;
using UnityEngine;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    public partial class PhysicsMng
    {
        public bool ComputerOpponentEnabled { get; private set; } = PracticeSceneFlow.Configuration.HasComputerOpponent;
        public float ComputerSkill { get; set; } = .8f;
        readonly System.Random computerAccuracyRandom=new System.Random();
        public bool IsComputerTurn => ComputerOpponentEnabled && IsLocalPractice && !IsReplayBrowser && !IsStage && PoolPlayer.turnId == 1;
        public bool ComputerIsThinking { get; private set; }
        public int ComputerShotsPlayed { get; private set; }
        public int ComputerCandidatesEvaluated { get; private set; }
        public int ComputerCandidatesCompleted { get; private set; }
        public float ComputerBestScore { get; private set; }
        public float ComputerSearchSeconds { get; private set; }
        public int ComputerFreeFlightSteps { get; private set; }
        public bool ComputerSearchTimedOut { get; private set; }
        public int ComputerObjectCandidates { get; private set; }
        public int ComputerBankCandidates { get; private set; }
        public string ComputerRouteChoice { get; private set; }
        public bool ComputerFoundObjectRoute { get; private set; }
        public bool ComputerFoundBankRoute { get; private set; }
        public MatchShotCommand LastComputerShot { get; private set; }

        Coroutine computerRoutine;
        ShotPrediction computerPrediction;
        bool CanComputerAim => isActiveAndEnabled && IsComputerTurn && PoolCoach.Instance.isMatchTimePlay &&
            PoolCoach.Instance.calculateTime && !PoolLogic.gameState.gameIsComplete && !PoolCoach.Instance.PracticeTimedOut &&
            !inMove && !scatterPending && !recordingShot && !shotController.IsShotAnimating && !IsPracticeReplay &&
            !IsBallPlacement && !replayLoadMode && !replaySavePanelOpen && Time.timeScale > 0;

        public void SetComputerOpponentEnabled(bool enabled)
        {
            if (!IsLocalPractice || IsReplayBrowser || IsStage || inMove || shotController.IsShotAnimating ||
                IsPracticeReplay || IsBallPlacement || replayLoadMode) return;
            StopComputerOpponent();
            ComputerOpponentEnabled=enabled;
            if (PoolPlayer.players!=null && PoolPlayer.players.Length>1)
                PoolPlayer.players[1].name=enabled ? "컴퓨터" : "Player 2";
            var panel=FindAnyObjectByType<PnlMatch>();
            if(panel)panel.RefreshComputerOpponent();
            if(!PoolLogic.gameState.gameIsComplete)ShotCtrl.canControl=!IsComputerTurn;
            PoolCoach.Instance.SetMatchInfo(enabled ? "컴퓨터 대전 · 상대 차례에는 자동으로 샷합니다" : "직접 연습 · 양쪽 선수를 조작할 수 있습니다");
        }

        void UpdateComputerOpponent()
        {
            if(ComputerIsThinking && !CanComputerAim)StopComputerOpponent();
            if(CanComputerAim && !ComputerIsThinking)
                computerRoutine=StartCoroutine(PlayComputerTurn());
        }
        void StopComputerOpponent()
        {
            if(computerRoutine!=null){StopCoroutine(computerRoutine);computerRoutine=null;}
            computerPrediction?.Dispose();computerPrediction=null;ComputerIsThinking=false;
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        void LogComputerSearch()
        {
            Debug.Log($"[Computer AI] balls={ballcs.Length} completed={ComputerCandidatesCompleted} score={ComputerBestScore:F1} seconds={ComputerSearchSeconds:F2} freeSteps={ComputerFreeFlightSteps} timeout={ComputerSearchTimedOut} objectTests={ComputerObjectCandidates} bankTests={ComputerBankCandidates} objectFound={ComputerFoundObjectRoute} bankFound={ComputerFoundBankRoute} choice={ComputerRouteChoice}",this);
        }

        IEnumerator PlayComputerTurn()
        {
            ComputerIsThinking=true;
            int version=simulationVersion, undo=undoVersion;
            var positions=System.Array.ConvertAll(ballcs,b=>b.body.position);
            bool Valid()
            {
                if(!CanComputerAim || version!=simulationVersion || undo!=undoVersion)return false;
                for(int i=0;i<ballcs.Length;i++)if((ballcs[i].body.position-positions[i]).sqrMagnitude>.000001f)return false;
                return true;
            }
            try
            {
                PoolCoach.Instance.SetMatchInfo("컴퓨터가 샷을 생각하고 있습니다…");
                shotController.HideLiveAimPrediction();
                // Yield before doing work so the thinking indication is displayed first.
                yield return null;
                if(!Valid())yield break;
                computerPrediction=new ShotPrediction(this);
                var directCandidates=new List<MatchShotCommand>();var bankCandidates=new List<MatchShotCommand>();
                ComputerShotPlanner.Candidates(ballcs,1,ComputerShotPlanner.PlayingArea(this),PoolCoach.Instance.Configuration.CushionCount,directCandidates,bankCandidates);
                // Try visible, centre-ball fallback shots first. They still go through
                // the same collision/thickness validation as every scoring route.
                directCandidates.InsertRange(0,ComputerShotPlanner.SafeFallbacks(ballcs,1));
                MatchShotCommand best=null;
                MatchShotCommand objectFirst=null,bank=null;
                float objectFirstScore=float.NegativeInfinity,bankScore=float.NegativeInfinity;
                bool bestIsBank=false;
                float bestScore=float.NegativeInfinity;
                float started=Time.realtimeSinceStartup, deadline=started+6f;
                long frameStart=System.Diagnostics.Stopwatch.GetTimestamp();
                double FrameMs() => (System.Diagnostics.Stopwatch.GetTimestamp()-frameStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                double FrameBudget() => System.Math.Max(10,System.Math.Min(28,Time.unscaledDeltaTime*650));
                int directIndex=0,bankIndex=0,iteration=0,directIteration=0,bankIteration=0;
                var directRefinements=new Queue<MatchShotCommand>();var bankRefinements=new Queue<MatchShotCommand>();
                float directMissScore=100,bankMissScore=100;
                var tested=new HashSet<string>();
                ComputerCandidatesEvaluated=ComputerCandidatesCompleted=ComputerFreeFlightSteps=0;
                ComputerBestScore=float.NegativeInfinity;ComputerSearchTimedOut=false;
                ComputerObjectCandidates=ComputerBankCandidates=0;
                ComputerFoundObjectRoute=ComputerFoundBankRoute=false;ComputerRouteChoice="none";
                while(true)
                {
                    bool directAvailable=objectFirst==null && (directIndex<directCandidates.Count || directRefinements.Count>0);
                    bool bankAvailable=bank==null && (bankIndex<bankCandidates.Count || bankRefinements.Count>0);
                    if(!directAvailable && !bankAvailable)break;
                    // Spend three of four search slots on object-first routes. Once either
                    // kind scores, all remaining work goes to the still-missing kind.
                    bool searchDirect=directAvailable && (!bankAvailable || ++iteration%4!=0);
                    var routes=searchDirect?directCandidates:bankCandidates;
                    var refinements=searchDirect?directRefinements:bankRefinements;
                    int index=searchDirect?directIndex:bankIndex;
                    int routeIteration=searchDirect?++directIteration:++bankIteration;
                    bool refine=refinements.Count>0 && (routeIteration%3==0 || index>=routes.Count);
                    var candidate=refine?refinements.Dequeue():routes[index];
                    if(!refine){if(searchDirect)directIndex++;else bankIndex++;}
                    string key=$"{candidate.yaw:F3}/{candidate.power:F3}/{candidate.contact.x:F2}/{candidate.contact.y:F2}";
                    if(!tested.Add(key))continue;
                    if(!Valid())yield break;
                    computerPrediction.Begin(1,shotController.BuildOnlineImpulse(candidate),24f,80f,
                        caromCushions:PoolCoach.Instance.Configuration.CushionCount);
                    bool interrupted=false;
                    while(!computerPrediction.Advance(System.Math.Max(.1,FrameBudget()-FrameMs()),2048))
                    {
                        yield return null;frameStart=System.Diagnostics.Stopwatch.GetTimestamp();
                        if(!Valid())yield break;
                        if(Time.realtimeSinceStartup>=deadline && ComputerCandidatesCompleted>0)
                        {interrupted=true;ComputerSearchTimedOut=true;break;}
                    }
                    if(interrupted)break; // An unfinished path cannot beat a verified shot.
                    float score=ComputerShotPlanner.Score(computerPrediction,ballcs,1,candidate.power,PoolCoach.Instance.Configuration.CushionCount);
                    ComputerCandidatesEvaluated++;ComputerCandidatesCompleted++;
                    ComputerFreeFlightSteps+=computerPrediction.FreeFlightSteps;
                    bool isBank=computerPrediction.RailsBeforeFirstObject>0;
                    if(searchDirect)ComputerObjectCandidates++;else ComputerBankCandidates++;
                    if(score>bestScore){bestScore=score;best=candidate;bestIsBank=isBank;}
                    if(score>=10000)
                    {
                        if(isBank && score>bankScore){bank=candidate;bankScore=score;}
                        if(!isBank && score>objectFirstScore){objectFirst=candidate;objectFirstScore=score;}
                    }
                    // Finding one scoring route must not prevent discovering the other kind.
                    if(objectFirst!=null && bank!=null)break;
                    // Refine improving misses in the missing route class, never an already scoring bank.
                    if(score<10000 && score>(isBank?bankMissScore:directMissScore) && (isBank?bank==null:objectFirst==null))
                    {
                        var missingRefinements=isBank?bankRefinements:directRefinements;
                        missingRefinements.Clear();
                        foreach(var neighbour in ComputerShotPlanner.Refine(candidate))missingRefinements.Enqueue(neighbour);
                        if(isBank)bankMissScore=score;else directMissScore=score;
                    }
                    if(Time.realtimeSinceStartup>=deadline){ComputerSearchTimedOut=true;break;}
                    if(FrameMs()>=FrameBudget()){yield return null;frameStart=System.Diagnostics.Stopwatch.GetTimestamp();}
                }
                var scoringChoice=ComputerShotPlanner.ChooseScoringRoute(objectFirst,bank,computerAccuracyRandom);
                if(scoringChoice!=null)
                {
                    best=scoringChoice;bestIsBank=ReferenceEquals(best,bank);
                    bestScore=bestIsBank?bankScore:objectFirstScore;
                }
                ComputerBestScore=bestScore;
                ComputerFoundObjectRoute=objectFirst!=null;ComputerFoundBankRoute=bank!=null;
                ComputerRouteChoice=best==null?"none":(bestIsBank?"bank":"object")+
                    (objectFirst!=null && bank!=null?"/80:20":scoringChoice!=null?"/only-found":"/fallback");
                if(best==null) {
                    ComputerSearchSeconds=Time.realtimeSinceStartup-started;
                    LogComputerSearch();
                    if(Valid()) {
                        PoolLogic.Instance.ShotEnded();
                        PoolCoach.Instance.ChangeTurnReady();
                        PoolCoach.Instance.SetMatchInfo("컴퓨터가 안전한 경로를 찾지 못해 차례를 넘겼습니다");
                    }
                    yield break; // Do not restart the same rejected search every frame.
                }
                var inaccurate=ComputerShotPlanner.ApplyAccuracy(best,computerAccuracyRandom,ComputerSkill);
                if(!ReferenceEquals(inaccurate,best)) {
                    computerPrediction.Begin(1,shotController.BuildOnlineImpulse(inaccurate),24f,80f,
                        caromCushions:PoolCoach.Instance.Configuration.CushionCount);
                    bool accuracyComplete=false;
                    while(Time.realtimeSinceStartup<deadline) {
                        if(computerPrediction.Advance(FrameBudget(),2048)){accuracyComplete=true;break;}
                        yield return null;if(!Valid())yield break;
                    }
                    // Keep the verified shot when optional error checking runs out of time.
                    if(accuracyComplete && ComputerShotPlanner.AllowedRoute(computerPrediction) &&
                        (computerPrediction.RailsBeforeFirstObject>0)==bestIsBank)best=inaccurate;
                }
                LastComputerShot=best;
                ComputerSearchSeconds=Time.realtimeSinceStartup-started;
                LogComputerSearch();
                computerPrediction.Dispose();computerPrediction=null;
                if(!Valid())yield break;
                shotController.PrepareComputerStroke(best);
                float readyStarted=Time.time;
                PoolCoach.Instance.SetMatchInfo("컴퓨터가 샷합니다");
                while(Time.time-readyStarted<.55f)
                {
                    shotController.UpdateComputerStrokePreparation((Time.time-readyStarted)/.55f);
                    yield return null;
                    if(!Valid())yield break;
                }
                shotController.PlayComputerStroke();
            }
            finally
            {
                computerPrediction?.Dispose();computerPrediction=null;
                computerRoutine=null;ComputerIsThinking=false;
            }
        }
    }
}
