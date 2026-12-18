using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    public partial class ShotCtrl
    {
        static float EffectiveGuideScale => Assets.Scripts.Exert.Network.MatchEquipmentRuntime.ArenaGuideScale(
            Assets.Scripts.Exert.Network.MatchEquipmentRuntime.Shooter, Assets.Scripts.Often.PracticeSceneFlow.Configuration.HallId);
        ShotPrediction prediction;
        bool predictionDirty=true;
        Impulse previousPreviewImpulse;
        Vector3 previousPreviewDirection;
        int previousPreviewCue=-1;
        Vector3[] previousPreviewPositions;
        float nextPreviewTime;
        float quickPreviewDistance;
        public int PreviewPartialUpdates { get; private set; }
        bool pendingPreview;
        bool[] previousPreviewActive;
        int previousPhysicsKey;
        readonly List<Vector3> quickPreview=new List<Vector3>(2);
        Vector3[] previewRenderBuffer=new Vector3[1024];
        public int PreviewSceneBuilds { get; private set; }
        public int PreviewCancellations { get; private set; }
        public int PreviewCompleted { get; private set; }
        public bool PreviewIsCalculating => prediction!=null && prediction.IsCalculating;
        public double PreviewMaxSliceMs => prediction?.MaxSliceMilliseconds ?? 0;

        public void HideLiveAimPrediction()
        {
            prediction?.Cancel();pendingPreview=false;
            GuideLineReset();
            if(ballCheckerRenderer)ballCheckerRenderer.enabled=false;
        }

        // Call when board geometry changes; ordinary aim/ball changes only reset the actors.
        public void InvalidatePredictionGeometry() { prediction?.Dispose();prediction=null;predictionDirty=true;pendingPreview=false; }
        void OnDisable() { prediction?.Cancel();pendingPreview=false;predictionDirty=true; }

        int PreviewPhysicsKey()
        {
            var c=physicsManager.clothPhysics;
            unchecked {
                int key=c.slidingFriction.GetHashCode();
                key=key*31+c.rollingResistance.GetHashCode();key=key*31+c.spinDeceleration.GetHashCode();
                key=key*31+c.stationarySpinDamping.GetHashCode();key=key*31+c.stopSpeed.GetHashCode();
                key=key*31+c.stopSpin.GetHashCode();key=key*31+c.stopDelay.GetHashCode();
                key=key*31+c.substeps;key=key*31+Time.fixedDeltaTime.GetHashCode();
                key=key*31+Physics.gravity.GetHashCode();return key*31+lineLength.GetHashCode();
            }
        }

        void RenderQuickPreview()
        {
            if(Assets.Scripts.Often.ElevatedCuePhysics.Angle(cueSlider.forward)>.001f) {
                quickPreviewDistance=0;
                foreach(var line in cueBallLines)if(line)line.positionCount=0;
                foreach(var line in targetBallLines)if(line)line.positionCount=0;
                return; // A straight cast would misrepresent a curved masse approach.
            }
            Vector3 origin=cueBall.body.position,dir=Vector3.ProjectOnPlane(cueSlider.forward,Vector3.up).normalized;
            float radius=cueBall.GetComponent<SphereCollider>().radius*Mathf.Abs(cueBall.transform.lossyScale.x);
            float nearest=Assets.Scripts.Often.CueGuideLength.Approach;BallC target=null;float thickness=0;
            foreach(var ball in physicsManager.ballcs) {
                if(ball==cueBall || !ball.gameObject.activeInHierarchy)continue;
                float r=ball.GetComponent<SphereCollider>().radius*Mathf.Abs(ball.transform.lossyScale.x);
                if(TryAimOverlap(origin,dir,radius,ball.body.position,r,out var distance,out _,out var amount) && distance<nearest)
                {nearest=distance;target=ball;thickness=amount;}
            }
            if(physicsManager.gameObject.scene.GetPhysicsScene().SphereCast(origin,radius,dir,out var rail,nearest,boardLayer,QueryTriggerInteraction.Ignore))
            {nearest=rail.distance;target=null;}
            quickPreviewDistance=nearest;
            quickPreview.Clear();quickPreview.Add(origin);quickPreview.Add(origin+dir*nearest);
            DrawPredictedPath(cueBallLines,cueBallLineMaterials,quickPreview,nearest);
            foreach(var line in targetBallLines)line.positionCount=0;
            SetBallChecker(origin+dir*nearest,target ? target.id : -1);
            if(target)ringCue.SetFloat("_Figure",thickness);
        }
        bool previousImpactTrial;
        bool previousFollowProfile;
        bool previousNaturalFollowDraw;
        bool previousThicknessBlend;
        float previousTopspinCarry;
        float previousImpactPowerAngle, previousImpactSpinAngle;

        void LateUpdate()
        {
            UpdateCueAppearance();
            UpdateGaugeValueLabels();
            UpdateOverlapPreview();
            // The contact-position ghost belongs to live aiming, not the recorded balls.
            // Clearing only the guide lines left this renderer at the last predicted impact.
            bool liveAim=physicsManager && physicsManager.CueGuideEnabled && cueBall && cueBall.isCueball &&
                cueVertical.parent==cuePivot && canControl && !IsShotAnimating && !physicsManager.inMove &&
                !physicsManager.IsPracticeReplay && !physicsManager.IsBallPlacement;
            if(ballCheckerRenderer)ballCheckerRenderer.enabled=liveAim;
            if(!physicsManager || !physicsManager.CueGuideEnabled || !physicsManager.useCalibratedPhysics || !cueBall || !cueBall.isCueball || cueVertical.parent!=cuePivot || !canControl || IsShotAnimating ||
                physicsManager.inMove || physicsManager.IsPracticeReplay || physicsManager.IsBallPlacement) {
                prediction?.Cancel();pendingPreview=false;predictionDirty=true;
                if(!liveAim && ballChecker)ballChecker.position=new Vector3(0,0,2f);
                foreach(var line in cueBallLines)if(line)line.positionCount=0;
                foreach(var line in targetBallLines)if(line)line.positionCount=0;
                return;
            }
            // Selected power uses the real stroke; idle aim uses a reference stroke with the same equipment.
            var impulse=BuildGuideImpulse();
            // At zero power the impulse remains zero through every rotation, so
            // track aim geometry separately from the physical shot impulse.
            Vector3 previewDirection=Vector3.ProjectOnPlane(cueSlider.forward,Vector3.up).normalized;
            if(previewDirection!=previousPreviewDirection)predictionDirty=true;
            int physicsKey=PreviewPhysicsKey();
            if(previousPhysicsKey!=physicsKey)predictionDirty=true;
            if(previousThicknessBlend!=physicsManager.blendFollowDrawByThickness)predictionDirty=true;
            if(previousNaturalFollowDraw!=physicsManager.useNaturalFollowDraw)predictionDirty=true;
            if(previousTopspinCarry!=physicsManager.topspinForwardCarryGain)predictionDirty=true;
            if(previousFollowProfile!=physicsManager.FollowThroughProfileActive || previousPreviewImpulse.followThrough!=impulse.followThrough || previousPreviewImpulse.spinPersistence!=impulse.spinPersistence)predictionDirty=true;
            if(previousImpactTrial!=physicsManager.BallImpactTrialActive || previousImpactPowerAngle!=physicsManager.impactPowerAngle ||
                previousImpactSpinAngle!=physicsManager.impactSpinAngle) predictionDirty=true;
            if(impulse.point!=previousPreviewImpulse.point || impulse.impulse!=previousPreviewImpulse.impulse || previousPreviewCue!=cueBall.id) predictionDirty=true;
            if(previousPreviewPositions==null || previousPreviewPositions.Length!=physicsManager.ballcs.Length)
            { previousPreviewPositions=new Vector3[physicsManager.ballcs.Length];previousPreviewActive=new bool[previousPreviewPositions.Length]; InvalidatePredictionGeometry(); }
            for(int i=0;i<previousPreviewPositions.Length;i++)
                if(previousPreviewPositions[i]!=physicsManager.ballcs[i].body.position || previousPreviewActive[i]!=physicsManager.ballcs[i].gameObject.activeInHierarchy) predictionDirty=true;
            if(predictionDirty) {
                if(prediction!=null && prediction.IsCalculating)PreviewCancellations++;
                prediction?.Cancel();pendingPreview=true;nextPreviewTime=Time.unscaledTime;
                RenderQuickPreview();
                previousPreviewImpulse=impulse;previousPreviewCue=cueBall.id;
                previousPreviewDirection=previewDirection;
                previousFollowProfile=physicsManager.FollowThroughProfileActive;
                previousNaturalFollowDraw=physicsManager.useNaturalFollowDraw;
                previousThicknessBlend=physicsManager.blendFollowDrawByThickness;
                previousTopspinCarry=physicsManager.topspinForwardCarryGain;
                previousImpactTrial=physicsManager.BallImpactTrialActive;
                previousImpactPowerAngle=physicsManager.impactPowerAngle;previousImpactSpinAngle=physicsManager.impactSpinAngle;
                for(int i=0;i<previousPreviewPositions.Length;i++) {
                    previousPreviewPositions[i]=physicsManager.ballcs[i].body.position;
                    previousPreviewActive[i]=physicsManager.ballcs[i].gameObject.activeInHierarchy;
                }
                previousPhysicsKey=physicsKey;predictionDirty=false;
                return;
            }
            // A cue with no effective power cannot produce a physical trajectory.
            // Preserve its geometric approach line instead of an invisible path.
            if(impulse.impulse.sqrMagnitude<=1e-12f) {
                prediction?.Cancel();pendingPreview=false;
                return;
            }
            if(pendingPreview && Time.unscaledTime>=nextPreviewTime) {
                if(prediction==null) {prediction=new ShotPrediction(physicsManager);PreviewSceneBuilds++;}
                prediction.Begin(Array.IndexOf(physicsManager.ballcs,cueBall),previousPreviewImpulse,8,Assets.Scripts.Often.CueGuideLength.Approach+Assets.Scripts.Often.CueGuideLength.AfterContact,true,Assets.Scripts.Often.CueGuideLength.AfterContact);
                pendingPreview=false;
            }
            if(prediction!=null && prediction.IsCalculating) {
                // Spend more work only after input stabilizes; publish without waiting for the full path.
                bool complete=prediction.Advance(8,64);
                // Keep the already visible full approach line until the simulation reaches its endpoint.
                if(!complete && prediction.targetIndex<0 && prediction.PathDistance<quickPreviewDistance)return;
                // Very small powers may stop within a fraction of a pixel; preserve
                // the approach preview rather than publishing an invisible path.
                if(prediction.cuePath.Count<2 || prediction.PathDistance<.0001f)return;
                // Keep the geometric approach when a weak shot stops before contact.
                if(prediction.FirstContactDistance<0 && Assets.Scripts.Often.ElevatedCuePhysics.Angle(cueSlider.forward)<=.001f)return;
                float cueLimit=Assets.Scripts.Often.CueGuideLength.CueLimit(prediction.FirstContactDistance,EffectiveGuideScale);
                DrawPredictedPath(cueBallLines,cueBallLineMaterials,prediction.cuePath,cueLimit);
                bool reachesTarget=Assets.Scripts.Often.CueGuideLength.ReachesContact(prediction.cuePath,
                    cueLimit,1f,prediction.ContactPathIndex);
                if(reachesTarget)RenderPredictedPath(targetBallLines,targetBallLineMaterials,prediction.targetPath,Assets.Scripts.Often.CueGuideLength.Target);
                else foreach(var line in targetBallLines)if(line)line.positionCount=0;
                SetBallChecker(prediction.contactCentre,prediction.targetIndex<0 ? -1 : physicsManager.ballcs[prediction.targetIndex].id);
                if(prediction.targetIndex>=0)ringCue.SetFloat("_Figure",prediction.contactThickness);
                if(complete)PreviewCompleted++;else PreviewPartialUpdates++;
            }
        }

        void RenderPredictedPath(LineRenderer[] lines,Material[] materials,List<Vector3> points,float limit)
        {
            limit=Assets.Scripts.Often.CueGuideLength.Limit(points,limit,EffectiveGuideScale);
            DrawPredictedPath(lines,materials,points,limit);
        }
        void DrawPredictedPath(LineRenderer[] lines,Material[] materials,List<Vector3> points,float limit)
        {
            foreach(var line in lines) line.positionCount=0;
            if(points.Count<2 || lines.Length==0) return;
            if(limit<=0)return;
            if(previewRenderBuffer.Length<points.Count+1)Array.Resize(ref previewRenderBuffer,Mathf.NextPowerOfTwo(points.Count+1));
            int count=1;previewRenderBuffer[0]=points[0];float length=0;
            for(int i=1;i<points.Count;i++)
            {
                float segment=Vector3.Distance(points[i-1],points[i]);
                if(segment<.000001f) continue;
                if(length+segment>limit) { previewRenderBuffer[count++]=Vector3.Lerp(points[i-1],points[i],(limit-length)/segment); length=limit; break; }
                previewRenderBuffer[count++]=points[i];length+=segment;
            }
            lines[0].positionCount=count;
            lines[0].SetPositions(previewRenderBuffer);
            materials[0].SetVector("_Tiling",new Vector2(length*20,1));
        }
    }
}
