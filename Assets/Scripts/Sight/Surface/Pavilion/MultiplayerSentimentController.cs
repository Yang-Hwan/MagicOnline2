using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Vital.Pavilion;
using Coach = Assets.Scripts.Exert.Match.PoolCoach;
using Logic = Assets.Scripts.Exert.Match.PoolLogic;
using Player = Assets.Scripts.Exert.Match.PoolPlayer;
using RunPath = Assets.Scripts.Often.RunPath;
using HitKind = Assets.Scripts.Often.HitKind;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    // Multiplayer adapter: authority chooses emotions; peers only present validated motion messages.
    public sealed class MultiplayerSentimentController : MonoBehaviour
    {
        public static MultiplayerSentimentController Instance { get; private set; }
        public static bool Active => Instance && Instance.isActiveAndEnabled;
        public event Action ShotStarted;
        public PracticeSentimentActor[] Actors { get; private set; }
        readonly List<PracticeSentimentActor>[] groups = new List<PracticeSentimentActor>[10];
        readonly int[] previous = new int[10];
        readonly List<PracticeSentimentActor>[] animationGroups = new List<PracticeSentimentActor>[10];
        readonly int[] previousAnimation = new int[10];
        SentimentVoices voices;
        readonly bool[] shown = new bool[10];
        readonly bool[] contacts = new bool[16];
        readonly Vector3[] startingPositions = new Vector3[16];
        readonly RaycastHit[] hits = new RaycastHit[16];
        PhysicsMng physics;
        Coach coach;
        Camera worldCamera;
        Ball cue, target;
        RawImage image;
        RectTransform canvasRect, imageRect;
        Canvas canvas;
        Transform clothSpace;
        readonly Vector2[] tableCorners = new Vector2[4];
        readonly Vector2[] ballPoints = new Vector2[16];
        readonly Vector2[] ballAhead = new Vector2[16];
        readonly float[] ballClearance = new float[16];
        int visibleBalls;
        Vector2 reservedSize;
        float nextSafetyCheck, earlyFade;
        PracticeSentimentActor active;
        Vector2 origin;
        float elapsed, nextSample, nearest;
        bool running, resolved, kissed, passed, approaching, subscribed;
        public bool UseLegacy { get; private set; }
        const float SlowSpeed = .7f;
        static readonly string[] EmotionNames = { "구감정", "분노", "격려", "실망", "불만", "좌절", "기쁨", "감사", "안도", "불안" };
        readonly System.Text.StringBuilder emotionHistory = new System.Text.StringBuilder(96);
        int shotNumber;
        bool fourBall;
        bool shotAuthority;
        float foulContactSpeed = -1;

        readonly SentimentTimingTrace timingTrace = new();
        int presentationGeneration;
        public void Initialize(Transform actorRoot)
        {
            Instance=this;
            fourBall=Coach.Instance.matchBall==MatchBall.FourBall;
            voices = new SentimentVoices();
            PracticeSentimentActor.EnsureAnxietyActors(actorRoot);
            Actors = actorRoot.GetComponentsInChildren<PracticeSentimentActor>(true);
            // ClothSpace is authored as the full playable width/depth, excluding the cushions.
            clothSpace=actorRoot.parent.parent.Find("ClothSpace");
            Array.Sort(Actors, (a,b) => string.CompareOrdinal(a.name,b.name));
            for (int i=0;i<10;i++) {
                groups[i]=new List<PracticeSentimentActor>(); animationGroups[i]=new List<PracticeSentimentActor>();
                previous[i]=previousAnimation[i]=-1;
            }
            foreach (var actor in Actors) {
                actor.ConfigurePracticeTableEffects(clothSpace);
                actor.PrepareAnimation();
                if (actor.category>=1 && actor.category<=9)
                    (actor.HasAnimation ? animationGroups[actor.category] : groups[actor.category]).Add(actor);
                actor.gameObject.SetActive(false);
            }
            StartCoroutine(SentimentPreparation.Run(Actors));
            canvas = GetComponentInParent<Canvas>().rootCanvas;
            canvasRect = (RectTransform)canvas.transform;
            var go = new GameObject("MultiplayerSentimentDisplay",typeof(RectTransform),typeof(Canvas),typeof(RawImage));
            go.layer=canvas.gameObject.layer;
            go.transform.SetParent(canvas.transform,false);
            // Keep animated reaction geometry out of the main HUD's batch rebuild.
            // Inherit sorting so the authored overlay order remains unchanged.
            go.GetComponent<Canvas>().overrideSorting=false;
            image=go.GetComponent<RawImage>(); image.raycastTarget=false; image.enabled=false;
            imageRect=(RectTransform)go.transform;
            imageRect.anchorMin=imageRect.anchorMax=new Vector2(.5f,.5f);
            physics=FindAnyObjectByType<PhysicsMng>(); coach=Coach.Instance; worldCamera=Camera.main;
            if (!physics) return;
            physics.OnStartShot+=StartShot;
            physics.OnSentimentContact+=Contact;
            physics.OnBallHitBall+=AfterContactAdjudication;
            coach.OnScoreChanged+=Scored;
            subscribed=true;
        }
        public void SetLegacy(bool value) { UseLegacy=value; Hide(); }
        public Vector3 PreviewPosition {
            get {
                if(physics) foreach(var ball in coach.balls)
                    if(ball && ball.isCueBall)return ball.transform.position;
                return Vector3.zero;
            }
        }
        void StartShot(string info)
        {
            // Initialization/scatter is movement, not a cue stroke. Reset any old
            // tracking without raising ShotStarted or emitting an emotion.
            if (!physics || !physics.IsCueStroke || MatchPhaseMotion.BlocksInput) {
                running = false; resolved = true; cue = null; target = null;
                Hide(); return;
            }
            if(!isActiveAndEnabled) { running=false;return; }
            shotNumber++;emotionHistory.Clear();
            ShotStarted?.Invoke();
            Hide(); Array.Clear(shown,0,shown.Length); Array.Clear(contacts,0,contacts.Length);
            cue=null; target=null;
            foreach(var ball in coach.balls) if(ball) {
                if(ball.id>=0 && ball.id<startingPositions.Length) startingPositions[ball.id]=ball.transform.position;
                // Player seat (turnId) is not the physical white/yellow ball ID (ord).
                if(ball.isCueBall) cue=ball;
            }
            shotAuthority=Logic.controlInNetwork;
            fourBall=coach.matchBall==MatchBall.FourBall;
            running=cue!=null && coach.isMatchTimePlay; resolved=kissed=passed=approaching=false;
            nearest=float.MaxValue; nextSample=0;
            foulContactSpeed=-1;
        }
        void Contact(Ball ball,Ball other)
        {
            if(!isActiveAndEnabled || !running || resolved || !cue || !shotAuthority) return;
            Ball touched=ball==cue ? other : other==cue ? ball : null;
            if(!touched || touched.id<0 || touched.id>=contacts.Length) return;
            if(fourBall && touched.id==1-cue.id) {
                // Preserve impact speed; the ball may slow sharply before the official contact result.
                foulContactSpeed=cue.impactIncomingVelocity.sqrMagnitude>0
                    ? cue.impactIncomingVelocity.magnitude : cue.body.linearVelocity.magnitude;
                return; // The opponent's cue is a foul, never a kiss or scoring target.
            }
            if(fourBall && touched.id!=2 && touched.id!=3)return;
            // Once both reds are hit, later harmless kisses cannot spoil the success emotion.
            // Contact observation runs before collision-exit adjudication, so also use observed hits.
            // Keep the opponent-cue check above active until the shot's final result.
            if(fourBall && (Logic.gameState.ballHitBall_2>=0 || (contacts[2] && contacts[3])))return;
            // A repeat contact with an already contacted object is a kiss, not the first valid hit.
            if(contacts[touched.id] || (touched.transform.position-startingPositions[touched.id]).sqrMagnitude>.03f*.03f) {
                kissed=true;
                if(cue.body.linearVelocity.sqrMagnitude<=SlowSpeed*SlowSpeed) Emit(4);
            }
            contacts[touched.id]=true;
        }
        void Scored(int player,int points,int reward,RunPath path)
        {
            if(!running || resolved || points<=0 || fourBall || !shotAuthority) return;
            Resolve(true,false);
        }
        void AfterContactAdjudication(Ball ball,Ball other,bool inMove)
        {
            if(!running || resolved || !inMove || ball!=cue || !shotAuthority)return;
            // PoolCoach subscribed first and has already adjudicated this contact.
            var state=Logic.gameState;
            if(!fourBall) {
                // A premature final object hit is anger even at low speed. Presentation only;
                // do not turn a three-ball miss into a score-deducting four-ball foul.
                if(other && other!=cue && !state.shotAchieve && Player.currentPlayer.checkCushion==3 &&
                    state.ballHitBall_1>=0 && other.id!=state.ballHitBall_1 &&
                    state.ballsHitBoardCount>=1 && state.ballsHitBoardCount<=2) {
                    resolved=true;
                    Emit(1);
                }
                return;
            }
            if(state.hitKinds.Contains(HitKind.Ball_Foul))Resolve(false,true);
        }
        public void CompleteShot()
        {
            if(!running) return;
            bool foul=Logic.gameState.hitKinds.Contains(HitKind.Ball_Foul);
            if(!resolved && shotAuthority) Resolve(Logic.gameState.shotAchieve && !foul,foul);
            LogShotHistory();
            running=false;
        }
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        public void LogDisplayed(int category,string detail,bool preview=false)
        {
            if (!SentimentPreparation.VerboseLogging) return;
            string label=category>=0 && category<EmotionNames.Length ? EmotionNames[category] : "알 수 없음";
            if(!preview && running) {
                if(emotionHistory.Length>0)emotionHistory.Append(" > ");
                emotionHistory.Append(label);
            }
            Debug.Log($"[감정{(preview ? " 미리보기" : "")}] {label} · {detail}",this);
        }
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void LogShotHistory()
        {
            if (!SentimentPreparation.VerboseLogging) return;
            Debug.Log($"[감정 흐름 · {shotNumber}번째 샷 종료] {(emotionHistory.Length>0 ? emotionHistory.ToString() : "표현 없음")}",this);
        }
        public static int SuccessCategory(bool hasKiss,bool hasPassed) => hasKiss ? 7 : hasPassed ? 8 : 6;
        void Resolve(bool success,bool foul)
        {
            if(resolved) return;
            resolved=true;
            float failureSpeed=foul && foulContactSpeed>=0 ? foulContactSpeed : cue ? cue.body.linearVelocity.magnitude : 0;
            int category=success ? SuccessCategory(kissed,passed) : foul && failureSpeed>SlowSpeed ? 1 : 5;
            Emit(category);
        }
        void Update()
        {
            timingTrace.Tick();
            if (running && (!physics || !physics.IsCueStroke || MatchPhaseMotion.BlocksInput)) {
                running = false; resolved = true; Hide(); return;
            }
            Animate();
            if(!running || resolved || !cue || !shotAuthority || Time.unscaledTime<nextSample) return;
            nextSample=Time.unscaledTime+.1f;
            var state=Logic.gameState;
            if(state.hitKinds.Contains(HitKind.Ball_Foul)) { Resolve(false,true);return; }
            if(state.shotAchieve && !fourBall) { Resolve(true,false); return; }
            if(fourBall && FoulRisk()) { Emit(9); return; }
            // Both reds have been contacted, but a later opponent-cue contact can still invalidate it.
            if(fourBall && state.ballHitBall_2>=0)return;
            // Only track a near miss after the three-ball cushion requirement is met.
            // Discard earlier approaches so a pre-cushion pass cannot trigger disappointment later.
            if(!fourBall && state.ballsHitBoardCount<Player.currentPlayer.checkCushion) {
                nearest=float.MaxValue;
                approaching=false;
                return;
            }
            if(cue.body.linearVelocity.sqrMagnitude>SlowSpeed*SlowSpeed || state.ballHitBall_1<0) return;
            if(!target) foreach(var ball in coach.balls)
                if(ball && ball.gameObject.activeInHierarchy && ball!=cue && ball.id!=state.ballHitBall_1 &&
                    (!fourBall || ball.id==2 || ball.id==3)) { target=ball; break; }
            if(!target) return;
            Vector3 delta=Vector3.ProjectOnPlane(target.transform.position-cue.transform.position,Vector3.up);
            Vector3 velocity=Vector3.ProjectOnPlane(cue.body.linearVelocity,Vector3.up);
            float distance=delta.magnitude;
            if(distance>1.6f || velocity.sqrMagnitude<.0001f) return;
            float along=Vector3.Dot(delta,velocity.normalized);
            if(along>0) {
                nearest=Mathf.Min(nearest,distance);
                float across=(delta-velocity.normalized*along).magnitude;
                float contactRadius=cue.ballRadius+target.ballRadius;
                // Four-ball has no cushion minimum; three-ball retains its configured minimum.
                if(across<contactRadius*1.25f && state.ballsHitBoardCount>=Player.currentPlayer.checkCushion && DirectTarget(velocity.normalized,distance)) {
                    approaching=true; Emit(2);
                }
            } else if((approaching || nearest<.35f) && distance<.65f) {
                passed=true; Emit(3);
            }
        }
        bool FoulRisk()
        {
            if(!cue.body || cue.id<0 || cue.id>1)return false;
            Vector3 velocity=Vector3.ProjectOnPlane(cue.body.linearVelocity,Vector3.up);
            foreach(var other in coach.balls) {
                if(!other || !other.gameObject.activeInHierarchy || other.id!=1-cue.id)continue;
                Vector3 delta=Vector3.ProjectOnPlane(other.transform.position-cue.transform.position,Vector3.up);
                if(!PracticeSentimentActor.IsAnxietyApproach(delta,velocity,cue.ballRadius+other.ballRadius))return false;
                return DirectTarget(velocity.normalized,delta.magnitude,other);
            }
            return false;
        }
        bool DirectTarget(Vector3 direction,float distance,Ball expected=null)
        {
            int mask=cue.boardLayer|cue.ballLayer|cue.cueBallLayer;
            int count=Physics.SphereCastNonAlloc(cue.transform.position,Mathf.Max(.01f,cue.ballRadius),direction,hits,distance,mask,QueryTriggerInteraction.Ignore);
            float best=float.MaxValue; Ball first=null;
            for(int i=0;i<count;i++) {
                var ball=hits[i].collider.GetComponentInParent<Ball>();
                if(ball==cue || hits[i].distance>=best) continue;
                best=hits[i].distance; first=ball;
            }
            return count<hits.Length && first==(expected ? expected : target);
        }
        void Emit(int category)
        {
            if(shown[category])return;
            shown[category]=true;
            if(NetworkManager.TryGetExistingNetwork(out var network) && network is PunNetwork pun && pun.HasLegacyMatch)
                if(cue)pun.PublishSentiment(category,cue.transform.position);
        }
        // Only presentation RPCs reach here. Scores, turns and settlement are never modified.
        public void Present(int category,int seed,Vector3 shotPosition)
        {
            if(!isActiveAndEnabled || category<1 || category>9)return;
            var random=new System.Random(seed);
            bool animated=animationGroups[category].Count>0 && (groups[category].Count==0 || random.Next(2)==0);
            var choices=animated ? animationGroups[category] : groups[category];
            var last=animated ? previousAnimation : previous;
            if(choices.Count==0)return;
            int index=random.Next(choices.Count);
            if(choices.Count>1 && index==last[category])index=(index+1+random.Next(choices.Count-1))%choices.Count;
            last[category]=index;
            Play(choices[index],shotPosition);
        }
        static readonly Unity.Profiling.ProfilerMarker PresentationMarker = new("Sentiment.Present");
        public void Play(PracticeSentimentActor actor,Vector3 position,bool preview=false)
        {
            using var sample = PresentationMarker.Auto();
            using var timing = timingTrace.Begin(actor);
            Hide(); if(!actor) return;
            var voice = voices?.Get(actor.name);
            if(!actor.ResourcesPrepared || (voice && voice.loadState == AudioDataLoadState.Loading)) {
                StartCoroutine(PlayWhenPrepared(actor,voice,position,preview,presentationGeneration));
                return;
            }
            if(actor.HasAnimation) {
                active=actor;elapsed=0;
                actor.PlayAnimation(position);
                timing.VisualReady();
                GameAudio.Emotion(actor.category, actor.name, actor.gameObject);
                timing.AudioReady();
                LogDisplayed(actor.category,$"{actor.name} · {actor.phrase}",preview);
                return;
            }
            if(!actor.artwork || !image || !worldCamera) return;
            float ratio=actor.artwork.height*actor.uv.height/(actor.artwork.width*actor.uv.width);
            if(!ProjectTable() || !Project(position,out var source)) return;
            CollectBalllearance();
            Vector2 direction=Vector2.zero;
            if(cue && cue.body && Project(position+cue.body.linearVelocity*.35f,out var ahead)) direction=(ahead-source).normalized;
            bool found=false;
            Vector2 size=Vector2.zero;
            for(int attempt=0;attempt<3;attempt++) {
                size=new Vector2(actor.width,actor.width*ratio)*(1-attempt*.15f);
                // Reserve the peak pop (1.14), horizontal shake and the full upward exit drift.
                reservedSize=size*1.14f+new Vector2(8,34);
                if(TryPlace(tableCorners,canvasRect.rect,source,direction,reservedSize,
                    ballPoints,ballAhead,ballClearance,visibleBalls,out origin)) { found=true;break; }
            }
            // With no safe location, omit this cosmetic reaction rather than cover a ball.
            if(!found)return;
            active=actor; active.gameObject.SetActive(true);
            image.texture=actor.artwork; image.uvRect=actor.uv;
            imageRect.sizeDelta=size;imageRect.anchoredPosition=origin;imageRect.localScale=Vector3.one;
            image.color=Color.white;
            elapsed=0;earlyFade=-1;nextSafetyCheck=0;image.enabled=true;
            timing.VisualReady();
            SentimentVoices.Play(image.gameObject, voice, actor.category, actor.gameObject);
            timing.AudioReady();
            LogDisplayed(actor.category,$"{actor.name} · {actor.phrase}",preview);
        }
        bool Project(Vector3 world,out Vector2 point)
        {
            Vector3 screen=worldCamera.WorldToScreenPoint(world);
            point=Vector2.zero;
            return screen.z>0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,screen,
                canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,out point);
        }
        bool ProjectTable()
        {
            if(!clothSpace)return false;
            for(int i=0;i<4;i++) {
                var local=new Vector3(i==0||i==3 ? -.5f : .5f,0,i<2 ? -.5f : .5f);
                if(!Project(clothSpace.TransformPoint(local),out tableCorners[i]))return false;
            }
            return true;
        }
        void CollectBalllearance()
        {
            visibleBalls=0;
            if(!physics || coach.balls==null)return;
            foreach(var ball in coach.balls) {
                if(!ball || !ball.gameObject.activeInHierarchy || visibleBalls==ballPoints.Length)continue;
                var world=ball.transform.position;
                if(!Project(world,out var point))continue;
                float radius=8;
                if(Project(world+worldCamera.transform.right*ball.ballRadius,out var edge))radius=Mathf.Max(radius,Vector2.Distance(point,edge));
                if(Project(world+worldCamera.transform.up*ball.ballRadius,out edge))radius=Mathf.Max(radius,Vector2.Distance(point,edge));
                ballPoints[visibleBalls]=point;
                ballAhead[visibleBalls]=point;
                if(ball.body && Project(world+ball.body.linearVelocity*.35f,out var ahead))ballAhead[visibleBalls]=ahead;
                ballClearance[visibleBalls]=radius+(ball==cue ? 38 : 24);
                visibleBalls++;
            }
        }
        // Allocation-free bounded search: 8 nearby candidates + 35 table-grid points at each scale.
        public static bool TryPlace(Vector2[] table,Rect viewport,Vector2 source,Vector2 travel,Vector2 size,
            Vector2[] balls,Vector2[] ahead,float[] radii,int count,out Vector2 result)
        {
            result=Vector2.zero;float best=float.PositiveInfinity;
            Vector2 min=table[0],max=table[0];
            for(int i=1;i<4;i++){min=Vector2.Min(min,table[i]);max=Vector2.Max(max,table[i]);}
            for(int i=0;i<43;i++) {
                Vector2 candidate;
                if(i<8) {
                    float angle=i*Mathf.PI/4;
                    candidate=source+new Vector2(Mathf.Cos(angle)*(size.x*.5f+80),Mathf.Sin(angle)*(size.y*.5f+80));
                } else {
                    int cell=i-8;
                    candidate=new Vector2(Mathf.Lerp(min.x,max.x,(cell%7+.5f)/7),Mathf.Lerp(min.y,max.y,(cell/7+.5f)/5));
                }
                var box=new Rect(candidate-size*.5f,size);
                if(!FitsTable(table,viewport,box))continue;
                if(IntersectsBalls(box,balls,ahead,radii,count))continue;
                Vector2 offset=candidate-source;
                // Prefer nearby empty space behind the cue's current travel direction.
                float score=offset.magnitude+Mathf.Max(0,Vector2.Dot(offset.normalized,travel))*220;
                if(score<best){best=score;result=candidate;}
            }
            return !float.IsPositiveInfinity(best);
        }
        public static bool FitsTable(Vector2[] table,Rect viewport,Rect box)
        {
            for(int i=0;i<4;i++) {
                Vector2 point=new Vector2(i==0||i==3?box.xMin:box.xMax,i<2?box.yMin:box.yMax);
                if(!viewport.Contains(point))return false;
                float sign=0;
                for(int j=0;j<4;j++) {
                    Vector2 edge=table[(j+1)%4]-table[j],delta=point-table[j];
                    float cross=edge.x*delta.y-edge.y*delta.x;
                    // Eight canvas units of inset from the projected cushion boundary.
                    if(Mathf.Abs(cross)<8*edge.magnitude)return false;
                    if(j==0)sign=Mathf.Sign(cross);
                    else if(sign*cross<=0)return false;
                }
            }
            return true;
        }
        public static bool IntersectsBalls(Rect box,Vector2[] balls,Vector2[] ahead,float[] radii,int count)
        {
            for(int i=0;i<count;i++) {
                // Expand the box by the ball's radius and spacing, then test its short travel segment.
                var area=Rect.MinMaxRect(box.xMin-radii[i],box.yMin-radii[i],box.xMax+radii[i],box.yMax+radii[i]);
                Vector2 from=balls[i],delta=ahead[i]-from;
                float enter=0,exit=1;
                if(ClipAxis(from.x,delta.x,area.xMin,area.xMax,ref enter,ref exit) &&
                   ClipAxis(from.y,delta.y,area.yMin,area.yMax,ref enter,ref exit))return true;
            }
            return false;
        }
        static bool ClipAxis(float start,float delta,float min,float max,ref float enter,ref float exit)
        {
            if(Mathf.Abs(delta)<.00001f)return start>=min&&start<=max;
            float a=(min-start)/delta,b=(max-start)/delta;
            if(a>b){float temp=a;a=b;b=temp;}
            enter=Mathf.Max(enter,a);exit=Mathf.Min(exit,b);return enter<=exit;
        }
        void Animate()
        {
            if(!active || !image) return;
            elapsed+=Time.unscaledDeltaTime;
            if(active.HasAnimation) {
                if(active.AnimationFinished(elapsed))Hide();
                return;
            }
            if(earlyFade<0 && Time.unscaledTime>=nextSafetyCheck) {
                nextSafetyCheck=Time.unscaledTime+.05f;
                CollectBalllearance();
                var box=new Rect(origin-reservedSize*.5f,reservedSize);
                if(!ProjectTable() || !FitsTable(tableCorners,canvasRect.rect,box) ||
                    IntersectsBalls(box,ballPoints,ballAhead,ballClearance,visibleBalls))earlyFade=0;
            }
            if(earlyFade>=0) {
                earlyFade+=Time.unscaledDeltaTime;
                if(earlyFade>=.18f){HideVisual();return;}
            }
            float t=elapsed/active.duration;
            if(t>=1) { HideVisual(); return; }
            float pop=elapsed<.22f ? 1+.14f*Mathf.Sin(elapsed/.22f*Mathf.PI) : 1;
            imageRect.localScale=Vector3.one*pop;
            float shake=active.category==1 || active.category==4 || active.category==9 ? Mathf.Sin(elapsed*45)*3*(1-t) : 0;
            imageRect.anchoredPosition=origin+new Vector2(shake,Mathf.Max(0,t-.65f)*45);
            float alpha=1-Mathf.Clamp01((t-.7f)/.3f);
            if(earlyFade>=0)alpha=Mathf.Min(alpha,1-earlyFade/.18f);
            image.color=new Color(1,1,1,alpha);
        }
        System.Collections.IEnumerator PlayWhenPrepared(PracticeSentimentActor actor,AudioClip voice,Vector3 position,bool preview,int generation)
        {
            while(actor && generation==presentationGeneration && isActiveAndEnabled &&
                (!actor.ResourcesPrepared || (voice && voice.loadState==AudioDataLoadState.Loading)))yield return null;
            if(actor && actor.ResourcesPrepared && generation==presentationGeneration && isActiveAndEnabled)Play(actor,position,preview);
        }
        public void Hide() {
            if (image) SentimentAudioPlayer.StopFor(image.gameObject);
            HideVisual();
        }
        void HideVisual() {
            presentationGeneration++;
            if(active) { active.StopAnimation(); active.gameObject.SetActive(false); }
            active=null; if(image)image.enabled=false;
        }
        void OnEnable() { if(Actors!=null)StartCoroutine(SentimentPreparation.Run(Actors)); }
        void OnDisable() { StopAllCoroutines();running=false; Hide(); timingTrace.Save("multiplayer"); }
        void OnDestroy()
        {
            if(Instance==this)Instance=null;
            if(subscribed) {
                if(physics) { physics.OnStartShot-=StartShot; physics.OnSentimentContact-=Contact; physics.OnBallHitBall-=AfterContactAdjudication; }
                coach.OnScoreChanged-=Scored;
            }
            if(image) Destroy(image.gameObject);
        }
    }
}
