using UnityEngine;
using Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital;
using PreviewImpulse = Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.Impulse;

namespace Assets.Scripts.Sight.Vital.Pavilion
{
    public partial class ShotCtrl
    {
        public const float DefaultFollowThrough = .2f;
        bool shotAnimating;
        public bool IsShotAnimating => shotAnimating ||
            (Assets.Scripts.Exert.Network.NetworkManager.TryGetExistingNetwork(out var net) &&
             net is Assets.Scripts.Exert.Network.PunNetwork pun && pun.WaitingForTurnShot);
        Material[] cueBallLineMaterials, targetBallLineMaterials;
        float lastSentPower = -1, lastSentFollowPosition = -1;

        public void SetFollowThrough(float value)
        {
            pull = float.IsNaN(value) ? DefaultFollowThrough : Mathf.Clamp01(value);
            pullSliderYPos = Mathf.Lerp(pullSliderMinYPos, pullSliderMaxYPos, pull);
            pullSliderDisplacementY = pullSliderYPos;
            if (pullBarHandle) pullBarHandle.localPosition = new Vector3(0, pullSliderYPos, 0);
        }

        public Impulse BuildShotImpulse()
        {
            var shot = BuildImpulseForPower(force);
            return new Impulse(shot.point, shot.impulse, Vector3.zero, cueBall.id, shot.followThrough, shot.spinPersistence);
        }

        // Aiming must remain visible before power is chosen and after a shot resets it.
        // Match the practice guide default; BuildShotImpulse still uses the real power.
        public PreviewImpulse BuildGuideImpulse() => BuildImpulseForPower(force > 0f ? force : .5f);

        PreviewImpulse BuildImpulseForPower(float power) => BuildImpulseForPower(power, Assets.Scripts.Exert.Network.MatchEquipmentRuntime.Shooter);

        PreviewImpulse BuildImpulseForPower(float power, Assets.Scripts.Prack.BackSys.GameData.MatchEquipmentProfile equipment)
        {
            float follow = equipment.EffectiveFollow(pull);
            power = Mathf.Clamp01(power)*equipment.PowerScale;
            Vector3 forward = Assets.Scripts.Often.ElevatedCuePhysics.Direction(cueSlider.forward);
            float elevation = Assets.Scripts.Often.ElevatedCuePhysics.Angle(forward);
            Vector3 impulse = power * (maxVelocity * cueBall.body.mass) * forward;
            Vector3 centre = cueBall.body.worldCenterOfMass;
            Vector3 offset = cueDisplacement.position - centre;
            float radius = cueBall.GetComponent<SphereCollider>().radius * Mathf.Abs(cueBall.transform.lossyScale.x);
            float contact = Mathf.Clamp01(Vector3.ProjectOnPlane(offset, forward).magnitude / Mathf.Max(radius, .001f));
            float persistence = FollowThroughProfile.Persistence(power, contact, follow, elevation);
            FollowThroughProfile.AdjustPowerDraw(ref offset, ref persistence, forward, radius, power);
            float blend = follow <= DefaultFollowThrough ? follow / DefaultFollowThrough : (follow - DefaultFollowThrough) / (1 - DefaultFollowThrough);
            float speed = follow <= DefaultFollowThrough ? Mathf.Lerp(1.04f, 1f, blend) : Mathf.Lerp(1f, .92f, blend);
            return new PreviewImpulse(centre + offset * (FollowThroughProfile.SpinLeverScale(power, elevation) / speed), impulse * speed, Vector3.zero,
                follow, persistence);
        }

        void OnDestroy()
        {
            if (shopFinish) Destroy(shopFinish);
            prediction?.Dispose();
            if (cueBallLineMaterials != null) foreach (var material in cueBallLineMaterials) if (material) Destroy(material);
            if (targetBallLineMaterials != null) foreach (var material in targetBallLineMaterials) if (material) Destroy(material);
        }
    }
}
