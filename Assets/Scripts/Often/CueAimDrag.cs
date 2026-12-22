using UnityEngine;

namespace Assets.Scripts.Often
{
    // Relative yaw on the table plane. Never feed the cue's own rotation back
    // into the pointer angle, even when crossing the +/-180 degree seam.
    internal struct CueAimDrag
    {
        Vector3 previous;
        float deadZoneSquared;
        bool tapToAim;

        public void Begin(Vector3 offset, float radius, bool onTargetBall)
        {
            offset.y = 0f;
            previous = offset;
            deadZoneSquared = Mathf.Max(radius * radius, 1e-10f);
            tapToAim = onTargetBall && offset.sqrMagnitude > deadZoneSquared;
        }

        public bool TapToAim => tapToAim;

        public float Move(Vector3 offset)
        {
            tapToAim = false;
            offset.y = 0f;
            Vector3 from = previous;
            previous = offset;

            // Also catch fast swipes that skip over the ball between frames.
            Vector3 step = offset - from;
            if (step.sqrMagnitude == 0f) return 0f;
            float t = Mathf.Clamp01(-Vector3.Dot(from, step) / step.sqrMagnitude);
            if ((from + step * t).sqrMagnitude <= deadZoneSquared) return 0f;

            return Mathf.Atan2(from.z * offset.x - from.x * offset.z,
                Vector3.Dot(from, offset)) * Mathf.Rad2Deg;
        }
    }
}
