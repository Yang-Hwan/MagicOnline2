using System.IO;
using Assets.Scripts.Exert.BackSys;
using SeriesAction=Assets.Scripts.Prack.BackSys.GameData.SeriesAction;
using Assets.Scripts.Often;
using Assets.TutorialInfo.Scripts.TableSet06.Excert.Match;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    public partial class PhysicsMng
    {
        enum StagePhase { Loading, Intro, Guide, Demo, Aim, Shooting, Failed, Won, Exhausted, Waiting, Error }
        StagePhase stagePhase;
        StageMissions.Mission mission;
        StageMissions.Shot stageShot;
        int stageAward;
        float penaltySeconds;
        RectTransform stageBar, introCard;
        StageCushionNumber guideMarker;
        RectTransform guideBadge;
        readonly RectTransform[] stageObjectLabels = new RectTransform[2];
        CanvasGroup guideOpacity;
        ParticleSystem guideLine;
        Vector2 guideCenter;
        int guideContact, guideNumber;
        StageMissions.DemoCushion[] demoCushions;
        int demoCushionCursor;
        float markerAge;
        TMP_Text stageMessage, stageActionLabel;
        Button stageAction;
        public bool IsStage => PracticeSceneFlow.SelectedMode == PracticeSceneFlow.Mode.Stage && IsLocalPractice;

        public async UniTask OpenStage()
        {
            ShotCtrl.canControl=false;
            Assets.Scripts.Exert.Network.MatchEquipmentRuntime.SetStageCue(StageMissions.CreateCue());
            ResetStageShotState();
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate,this.GetCancellationTokenOnDestroy());
            inMove=false;
            foreach(var ball in ballcs)
            {
                ball.body.linearVelocity=Vector3.zero;
                ball.body.angularVelocity=Vector3.zero;
                ball.body.Sleep();
            }
            undoButton.gameObject.SetActive(false);
            optionsRect.gameObject.SetActive(false);
            CreateStageBar();
            mission=StageMissions.Get(StageMissions.Current);
            replayFrames.Clear();
            try
            {
                if(mission.objectBalls==null || mission.objectBalls.Length<2
                    || mission.FirstObject==mission.SecondObject)
                    throw new InvalidDataException("Missing stage object identities");
                byte[] source;
                if(mission.userReplay!=null)source=mission.userReplay;
                else if(mission.replaySlot>0){
                    if(mission.replaySlot>100)throw new InvalidDataException();
                    string path=Path.Combine(Application.persistentDataPath,"PracticeReplays","Folders",StageReplayFolderId,$"slot{mission.replaySlot:00}.bin");
                    if(File.Exists(path))source=File.ReadAllBytes(path);
                    else{var shared=Resources.Load<TextAsset>($"StageReplaySeeds/slot{mission.replaySlot:00}");if(!shared)throw new FileNotFoundException();source=shared.bytes;}
                }else{var resource=Resources.Load<TextAsset>(mission.source);if(!resource)throw new FileNotFoundException();source=resource.bytes;}
                using(var reader=new BinaryReader(new MemoryStream(source,false)))
                    ReadReplay(reader,replayFrames,out replayCueId,out replayStep,out replayStroke);
                Assets.Scripts.Exert.Network.MatchEquipmentRuntime.SetStageCue(StageMissions.CreateCue());
                if(mission.scoreFrame>=replayFrames.Count || mission.first<0 || mission.first>=mission.scoreFrame)
                    throw new InvalidDataException();
                // Keep the recorded follow-through after scoring for the complete demonstration.
                if(mission.first>0) replayFrames.RemoveRange(0,mission.first);
                foreach(var frame in replayFrames)
                {
                    for(int i=0;i<frame.positions.Length;i++)
                    {
                        if(mission.mirrorX) frame.positions[i].x=-.002f-frame.positions[i].x;
                        if(mission.mirrorZ) frame.positions[i].z=-.319f-frame.positions[i].z;
                        var rotation=frame.rotations[i];
                        if(mission.mirrorX) { rotation.y=-rotation.y; rotation.z=-rotation.z; }
                        if(mission.mirrorZ) { rotation.x=-rotation.x; rotation.y=-rotation.y; }
                        frame.rotations[i]=rotation;
                    }
                    if(mission.mirrorX || mission.mirrorZ) frame.cueRecorded=false;
                }
                if(mission.mirrorX || mission.mirrorZ) replayStroke=default;
                // Mission contact guides describe only the path up to the scoring contact.
                var cuePositions=new Vector2[mission.scoreFrame-mission.first+1];
                for(int f=0;f<cuePositions.Length;f++)
                {
                    var p=replayFrames[f].positions[replayCueId];
                    cuePositions[f]=new Vector2((p.x+1.304f)/2.606f,(.473f-p.z)/1.265f);
                }
                demoCushions=StageMissions.FindDemoCushions(mission,cuePositions);
            }
            catch(System.Exception error) when(error is IOException || error is InvalidDataException)
            {
                SetStagePhase(StagePhase.Error,"시범 기록을 읽을 수 없습니다.");
                return;
            }
            if(StageMissions.Spent(StageMissions.Current)>=StageMissions.Chances) ExhaustStage();
            else
            {
                PlaceStageBalls();
                shotController.cueVertical.gameObject.SetActive(false);
                introCard.gameObject.SetActive(true);
                SetStagePhase(StagePhase.Intro,StageDirections(mission.order));
                PositionOnTable(introCard,new Vector2(.5f,.5f));
            }
        }
        void PlayStageDemo()
        {
            ResetPracticeReplay();
            if(!IsPracticeReplay) { SetStagePhase(StagePhase.Error,"시범을 시작할 수 없습니다."); return; }
            replayPlaying=true;
            demoCushionCursor=0;
            ClearStageCushion();
            SetStagePhase(StagePhase.Demo,"시범 리플레이 · "+StageDirections(mission.order));
        }
        static string StageDirections(string order)
        {
            order=StageMissions.RequiredOrder(order);
            var labels=new string[order.Length];
            for(int i=0;i<labels.Length;i++)
                labels[i]=order[i]=='O'?"적구":order[i]=='T'?"위":order[i]=='B'?"아래":order[i]=='L'?"왼쪽":"오른쪽";
            return string.Join(" → ",labels);
        }
        void PlaceStageBalls()
        {
            var start=replayFrames[0];
            ApplyReplayFrame(start);
            foreach(var ball in ballcs)
            {
                ball.body.linearVelocity=Vector3.zero;
                ball.body.angularVelocity=Vector3.zero;
                ball.body.Sleep();
                ball.OnState(BallState.SetState);
            }
            line.positionCount=0;
        }
        void AimStage()
        {
            StopReplayView();
            StopStageAttempt();
            PlaceStageBalls();
            ResetStageShotState();
            PoolPlayer.SetTurn(replayCueId);
            PoolCoach.Instance.RestorePracticeTurn(0,Assets.Scripts.Exert.Network.MatchEquipmentRuntime.Shooter.TurnSeconds(30));
            shotController.cueVertical.gameObject.SetActive(true);
            SetStagePhase(StagePhase.Aim,"★ "+StageMissions.Stars(6-StageMissions.Spent(StageMissions.Current))+"   "+StageDirections(mission.order),"시범 보기");
        }
        void StopStageAttempt()
        {
            simulationVersion++;undoVersion++;
            inMove=false;IsCueStroke=false;moveTime=0;settledTime=0;
            shotController.CancelStageStroke();
            ClearStageCushion();TechniqueTrace.Clear();
            Assets.Scripts.Sight.Surface.Pavilion.ThreeCushionTechniqueMotion.Hide();
            foreach(var ball in ballcs) {
                ball.strokeFollowThrough=-1f;ball.strokeSpinPersistence=-1f;ball.strokeRailHits=0;
                ball.body.linearVelocity=Vector3.zero;ball.body.angularVelocity=Vector3.zero;ball.body.Sleep();
            }
            line.positionCount=0;
            if(ObjectPooler.instance)ObjectPooler.instance.SetAllInactivePool();
            foreach(var particles in cushionHit.GetComponentsInChildren<ParticleSystem>(true))
                particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        void RestartMovingStage()
        {
            if(!IsStage || stagePhase!=StagePhase.Shooting)return;
            // BeginAttempt already charged this shot; retry itself never spends a star.
            if(StageMissions.Spent(StageMissions.Current)>=StageMissions.Chances) {
                StopStageAttempt();ResetStageShotState();
                PlaceStageBalls();ExhaustStage();return;
            }
            AimStage();
        }
        // Start once for a real shot. Dropping a pending ticket never grants progress.
        System.Threading.Tasks.Task<SeriesAction> seriesTicket;
        static async System.Threading.Tasks.Task<SeriesAction> SendAttempt(string path,SeriesAction action)
        {
            try{return await GameApiClient.Request<SeriesAction>(path,"POST",action);}
            catch(System.Exception e){Debug.LogWarning("Series activity: "+e.GetType().Name);return null;}
        }
        async void FinishSeriesAttempt(bool passed)
        {
            var request=seriesTicket;
            seriesTicket=null;
            var series=StageMissions.CurrentSeries;
            if(request==null||series==null)return;
            string player=GameApiClient.UserId;
            var ticket=await request;
            if(ticket==null||string.IsNullOrEmpty(ticket.Ticket)||player!=GameApiClient.UserId)return;
            await SendAttempt("/api/user-series/"+series.Id+"/finish",
                new SeriesAction{Revision=series.Revision,Ticket=ticket.Ticket,Value=passed});
        }
        bool BeginStageShot()
        {
            if(stagePhase!=StagePhase.Aim) return false;
            stageAward=StageMissions.BeginAttempt();
            if(stageAward<=0) { ExhaustStage(); return false; }
            ResetStageShotState();
            stageShot=new StageMissions.Shot(mission);
            var series=StageMissions.CurrentSeries;
            if(StageMissions.IsUser&&series!=null&&(series.Public||series.Owner==GameApiClient.UserId))
                seriesTicket=SendAttempt("/api/user-series/"+series.Id+"/begin",
                    new SeriesAction{Revision=series.Revision,Entry=series.Missions[StageMissions.Current-1].Id});
            SetStagePhase(StagePhase.Shooting,"");
            return true;
        }
        void ResetStageShotState()
        {
            // Stage completion bypasses the normal match turn lifecycle, and PoolLogic
            // survives scene changes. Never inherit an interrupted shot or demo's contacts.
            PoolLogic.Instance.RessetTurnState();
            Assets.Scripts.Sight.Surface.Pavilion.CushionCountMotion.Hide();
            stageShot=null;
            seriesTicket=null;
        }
        internal void RecordStageRail(int ballId,string rail)
        {
            // Table colliders use BoardT/B/L/R, the same names used by BallC's cushion callback.
            if(stagePhase!=StagePhase.Shooting || ballId!=replayCueId || string.IsNullOrEmpty(rail) ||
                rail.Length<=5 || "TBLR".IndexOf(rail[5])<0)return;
            int before=stageShot.Cushions;
            stageShot.Rail(rail[5]);
            RefreshStageRoute();
            if(stageShot.Cushions>before)
                Assets.Scripts.Sight.Surface.Pavilion.CushionCountMotion.Show(stageShot.Cushions);
            var side=rail[5]=='T'?CushionDir.T:rail[5]=='B'?CushionDir.B:rail[5]=='L'?CushionDir.L:CushionDir.R;
            LightStageCushion(side);
        }
        internal void RecordStageBall(int cueId,int targetId)
        {
            if(stagePhase!=StagePhase.Shooting || cueId!=replayCueId || stageShot.Decided) return;
            stageShot.Ball(targetId);
            RefreshStageRoute();
            if(stageShot.Decided || stageShot.Scored) Assets.Scripts.Sight.Surface.Pavilion.CushionCountMotion.Hide();
            if(stageShot.Fouled)
            {
                stageMessage.text="파울 · 상대 수구에 맞았습니다";
                stageMessage.gameObject.SetActive(true);
            }
            else if(stageShot.Passed)
            {
                StageMissions.Win(stageAward);
                stageMessage.text="미션 성공 · 공이 멈추면 결과를 표시합니다";
            }
            else if(stageShot.RouteMatched)
            {
                stageMessage.text="경로 일치 · 공이 멈추면 판정합니다";
                stageMessage.gameObject.SetActive(true);
            }
        }
        void FinishStageShot()
        {
            if(stagePhase!=StagePhase.Shooting) return;
            Assets.Scripts.Sight.Surface.Pavilion.CushionCountMotion.Hide();
            stageShot.Finish();
            FinishSeriesAttempt(stageShot.Passed);
            if(StageResultAudio.ForShot(stageShot,stageAward) is SoundCue resultCue)
                GameAudio.Play(resultCue,.85f);
            if(stageShot.Passed)
            {
                if(mission.balls==4) StageMissions.Win(stageAward);
                SetStagePhase(StagePhase.Won,"성공!   ★ "+StageMissions.Stars(stageAward),
                    "다시하기");
            }
            else if(stageAward==1) ExhaustStage();
            else SetStagePhase(StagePhase.Failed,(stageShot.Scored?"득점 · 미션 순서 불일치":"미션 실패")+" · 남은 별 "+StageMissions.Stars(stageAward-1),"다시하기");
        }
        void ExhaustStage() => SetStagePhase(StagePhase.Exhausted,"도전 기회를 모두 사용했습니다.","15초 대기 후 충전");
        void SetStagePhase(StagePhase phase,string message,string action=null)
        {
            foreach(var label in stageObjectLabels)if(label)label.gameObject.SetActive(false);
            if(phase!=StagePhase.Guide && phase!=StagePhase.Demo)ClearStageCushion();
            stagePhase=phase;
            ShotCtrl.canControl=phase==StagePhase.Aim;
            stageMessage.text=message;
            stageAction.gameObject.SetActive(action!=null);
            stageActionLabel.text=action;
            RefreshStageComicUI(onStarLanding: phase==StagePhase.Won?PlayStageStar:null);
            UpdateStageQuickRetry();
        }
        static void PlayStageStar()=>GameAudio.Play(SoundCue.StageStar,.55f);
        void OnStageAction()
        {
            if(stageModalDismissed){RefreshStageComicUI();return;}
            switch(stagePhase)
            {
                case StagePhase.Aim:
                    if(!shotController.IsShotAnimating) PlayStageDemo();
                    break;
                case StagePhase.Failed: AimStage(); break;
                case StagePhase.Won: AimStage(); break;
                case StagePhase.Exhausted:
                    penaltySeconds=15;
                    SetStagePhase(StagePhase.Waiting,"기회 충전 중 · 15초");
                    break;
            }
        }
        void PositionOnTable(RectTransform rect, Vector2 point)
        {
            var world = new Vector3(Mathf.Lerp(-1.304f,1.302f,point.x),
                ballcs[replayCueId].body.position.y, Mathf.Lerp(.473f,-.792f,point.y));
            var screen = PlacementCamera.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)rect.parent,screen,Assets.Scripts.Often.GameplayViewport.EventCamera((RectTransform)rect.parent),out var local);
            rect.anchoredPosition = local;
        }
        void StartStageGuide()
        {
            if (stagePhase != StagePhase.Intro) return;
            introCard.gameObject.SetActive(false);
            SetStagePhase(StagePhase.Guide,StageDirections(mission.order));
            guideContact = -1;
            guideNumber = 0;
            markerAge = 0;
            ClearStageCushion();
            ShowStageObjectLabels();
        }
        void ShowStageObjectLabels()
        {
            for(int i=0;i<2;i++) {
                if(!stageObjectLabels[i]) {
                    var rect=StageNode(stageBar.parent,"Stage Object "+(i+1),Vector2.zero,new Vector2(118,58));
                    var panel=rect.gameObject.AddComponent<StageObjectMarker>();panel.Index=i;panel.raycastTarget=false;
                    var halo=StageNode(rect,"Ball Halo",new Vector2(0,-54),new Vector2(72,28)).gameObject.AddComponent<StageObjectHalo>();
                    halo.color=i==0?new Color(1f,.79f,.2f,.85f):new Color(.2f,1f,.9f,.85f);halo.raycastTarget=false;
                    stageObjectLabels[i]=rect;
                }
                var label=stageObjectLabels[i];
                label.gameObject.SetActive(true);
                int id=i==0?mission.FirstObject:mission.SecondObject;
                var p=ballcs[id].body.position;
                PositionOnTable(label,new Vector2((p.x+1.304f)/2.606f,(.473f-p.z)/1.265f));
                label.anchoredPosition+=new Vector2(0,46);
            }
        }
        void NextGuideCushion()
        {
            foreach(var label in stageObjectLabels)if(label)label.gameObject.SetActive(false);
            do { guideContact++; }
            while (guideContact < mission.order.Length && mission.order[guideContact] == 'O');
            if (guideContact == mission.order.Length || guideNumber>=StageMissions.OrderedCushionLimit)
            {
                guideBadge.gameObject.SetActive(false);
                AimStage();
                return;
            }
            ShowStageCushion(mission.order[guideContact],++guideNumber);
            RefreshStageRoute();
        }
        void ClearStageCushion()
        {
            if(guideLine)guideLine.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            guideLine=null;
            if(guideBadge)guideBadge.gameObject.SetActive(false);
        }
        void LightStageCushion(CushionDir side)
        {
            if(guideLine)guideLine.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            guideLine=cushionHit.PlayLine(side,true);
        }
        void ShowStageCushion(char contact,int number)
        {
            ClearStageCushion();
            markerAge=0;
            CushionDir side;
            switch (contact)
            {
                case 'T': side = CushionDir.T; guideCenter = new Vector2(.5f,.065f); break;
                case 'B': side = CushionDir.B; guideCenter = new Vector2(.5f,.935f); break;
                case 'L': side = CushionDir.L; guideCenter = new Vector2(.035f,.5f); break;
                case 'R': side = CushionDir.R; guideCenter = new Vector2(.965f,.5f); break;
                default: throw new InvalidDataException("Unknown stage cushion");
            }
            // Both numbered introduction and recorded demo contacts illuminate their cushion.
            LightStageCushion(side);
            guideMarker.SetNumber(number);
            guideBadge.gameObject.SetActive(true);
            DrawGuideMarker();
        }
        void DrawGuideMarker()
        {
            PositionOnTable(guideBadge,guideCenter);
            float scale = markerAge < .12f
                ? Mathf.SmoothStep(.78f,1.12f,markerAge/.12f)
                : Mathf.SmoothStep(1.12f,1f,(markerAge-.12f)/.15f);
            guideBadge.localScale = Vector3.one * scale;
            guideOpacity.alpha = 1f - Mathf.Clamp01((markerAge-.88f)/.12f);
        }
        void UpdateStage()
        {
            UpdateStageQuickRetry();
            if(stagePhase==StagePhase.Intro)
                PositionOnTable(introCard,new Vector2(.5f,.5f));
            else if(stagePhase==StagePhase.Guide)
            {
                markerAge += Time.unscaledDeltaTime;
                if(markerAge >= (guideContact<0?1.5f:1f)) NextGuideCushion();
                else if(guideContact<0)ShowStageObjectLabels();
                else if(guideContact>=0) DrawGuideMarker();
            }
            else if(stagePhase==StagePhase.Demo)
            {
                markerAge+=Time.unscaledDeltaTime;
                if(guideBadge.gameObject.activeSelf)
                {
                    if(markerAge>=1f)guideBadge.gameObject.SetActive(false);
                    else DrawGuideMarker();
                }
                replayClock+=Time.unscaledDeltaTime;
                int advance=Mathf.FloorToInt(replayClock/replayStep);
                if(advance<=0) return;
                replayClock-=advance*replayStep;
                ReplayFrameIndex=Mathf.Min(ReplayFrameIndex+advance,replayFrames.Count-1);
                ApplyReplayFrame(replayFrames[ReplayFrameIndex]);
                while(demoCushionCursor<demoCushions.Length && demoCushions[demoCushionCursor].frame<=ReplayFrameIndex)
                {
                    var contact=demoCushions[demoCushionCursor++];
                    ShowStageCushion(contact.side,contact.number);
                    RefreshStageRoute();
                }
                if(ReplayFrameIndex==replayFrames.Count-1) AimStage();
            }
            else if(stagePhase==StagePhase.Waiting)
            {
                penaltySeconds-=Mathf.Min(Time.unscaledDeltaTime,.25f);
                stageMessage.text=$"기회 충전 중 · {Mathf.Max(0,Mathf.CeilToInt(penaltySeconds))}초";
                if(resultDetail)resultDetail.text=stageMessage.text;
                if(penaltySeconds<=0) { StageMissions.Refill(); AimStage(); }
            }
        }
        void CreateStageBar()
        {
            BuildStageComicUI();
            var overlay = stageBar.parent;
            var badge = new GameObject("Stage Cushion Badge",typeof(RectTransform),typeof(CanvasGroup));
            guideBadge = (RectTransform)badge.transform;
            guideBadge.SetParent(overlay,false);
            guideBadge.sizeDelta = new Vector2(88,88);
            guideOpacity = badge.GetComponent<CanvasGroup>();
            guideOpacity.blocksRaycasts = false;
            guideMarker = StageNode(guideBadge,"Stage Cushion Number",Vector2.zero,new Vector2(88,88))
                .gameObject.AddComponent<StageCushionNumber>();
            guideBadge.gameObject.SetActive(false);
        }
    }

}
