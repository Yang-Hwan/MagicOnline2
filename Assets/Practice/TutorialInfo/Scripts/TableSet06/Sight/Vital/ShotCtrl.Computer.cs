using Assets.Scripts.Often;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    public partial class ShotCtrl
    {
        MatchShotCommand preparedComputerStroke;
        public bool HasPreparedComputerStroke => preparedComputerStroke != null;
        public Vector2 PreparedComputerContact => preparedComputerStroke != null ? preparedComputerStroke.contact : Vector2.zero;
        public void PrepareComputerStroke(MatchShotCommand shot)
        {
            CueReadyShot();
            preparedComputerStroke=shot;
            cuePivot.rotation=Quaternion.Euler(0,shot.yaw,0);
            cueDisplacement.localPosition=Vector3.zero;
            Vector3 forward=Quaternion.Euler(0,shot.yaw,0)*Vector3.forward;
            float radius=cueBall.GetComponent<SphereCollider>().radius*Mathf.Abs(cueBall.transform.lossyScale.x);
            cueDisplacement.position+=radius*(Vector3.Cross(Vector3.up,forward)*shot.contact.x+Vector3.up*shot.contact.y);
            pushNormal=shot.contact;
            UpdateComputerStrokePreparation(0);
            OnCueRotateState?.Invoke(cuePivot.localRotation);
        }
        public void UpdateComputerStrokePreparation(float progress)
        {
            if(preparedComputerStroke==null)return;
            float power=preparedComputerStroke.power*Mathf.SmoothStep(0,1,Mathf.Clamp01(progress));
            ShowOnlineStroke(power,preparedComputerStroke.followThrough);
            cueSlider.localPosition=new Vector3(0,0,forceSliderYPos*forceSliderToCueRate);
            ringCue.SetFloat("_Percentage",force);
        }
        public bool PlayComputerStroke()
        {
            if(!physicsManager.IsComputerTurn || physicsManager.inMove || IsShotAnimating ||
                physicsManager.IsPracticeReplay || physicsManager.IsBallPlacement || preparedComputerStroke==null)return false;
            // Finish at the exact planned strength even when the last preview frame was skipped.
            UpdateComputerStrokePreparation(1);
            if(force<=0)return false;
            WaitAndStartShot().Forget();
            return true;
        }
        public Impulse BuildPreparedComputerImpulse() => BuildOnlineImpulse(preparedComputerStroke);
    }
}
