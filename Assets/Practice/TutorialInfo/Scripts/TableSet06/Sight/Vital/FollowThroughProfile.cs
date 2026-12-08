using UnityEngine;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    public static class FollowThroughProfile
    {
        // Change to false and rebuild both clients to restore the previous stroke model.
        public static readonly bool UseIndependentSpin = true;
        public static string ProtocolSuffix => (UseIndependentSpin ? "-tipspin7-rail2" : "") + "-masse1-drawrail2";
        public const float IndependentSpinGain = 1.5f;
        public const float SideSpinDecayScale = .45f;

        // Boost the old 40%-power reference stroke by 50%. The impulse still scales with power;
        // compensate its lever arm so torque depends on the tip offset only.
        // Zero power must produce neither translation nor rotation.
        public static float SpinLeverScale(float power) => power <= 0 ? 0 :
            UseIndependentSpin ? .46f * .4f * IndependentSpinGain / power : .46f;

        // Preserve ordinary strokes exactly. Smoothly enter the high-elevation model;
        // a fixed, bounded lever makes masse torque proportional to the stroke impulse.
        // Cloth friction alone turns this horizontal-axis spin into a curved path.
        public static float MasseWeight(float elevation) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 75f, elevation));

        public static float SpinLeverScale(float power, float elevation)
        {
            float ordinary = SpinLeverScale(power);
            if (power <= 0 || elevation <= 45f) return ordinary;
            return Mathf.Lerp(ordinary, .8f, MasseWeight(elevation));
        }

        public static float Persistence(float power, float tipOffset, float follow, float elevation)
        {
            float ordinary = Persistence(power, tipOffset, follow);
            if (elevation <= 45f) return ordinary;
            // Remove only the extra gameplay damping at full masse elevation.
            // Physical cloth friction, rolling resistance and spin settling still apply.
            return Mathf.Lerp(ordinary, 1f, MasseWeight(elevation));
        }

        // Deep low-angle draw is the exception to power-independent tip spin.
        // Change only the lower-tip lever: side spin and linear impulse stay unchanged.
        public static void AdjustPowerDraw(ref Vector3 offset, ref float persistence,
            Vector3 forward, float radius, float power)
        {
            if (!UseIndependentSpin || radius <= 0 || power <= .4f) return;
            float elevation = Assets.Scripts.Often.ElevatedCuePhysics.Angle(forward);
            if (elevation >= 45f) return;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 cueUp = Vector3.Cross(forward, right).normalized;
            float lower = Vector3.Dot(offset, cueUp);
            // UI permits roughly 80% of ball radius: its deep 65-85% band is .52-.68 here.
            float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.52f, .68f, -lower / radius)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(30, 45, elevation)));
            if (weight <= 0) return;
            float gain = Mathf.Lerp(1, Mathf.Clamp(power / .4f, 1, 2.5f), weight);
            offset += cueUp * (lower * (gain - 1));
            persistence = Mathf.Lerp(persistence, 1, weight * Mathf.InverseLerp(.4f, .7f, power));
        }

        // Planar-table cushion correction for excess spin driving INTO the rail.
        // Retain that component instead of allowing the constrained 3D contact to
        // consume it all. No linear kick, new spin, or energy beyond the incoming
        // ball is introduced. Ordinary rolling (surface speed == approach) is unchanged.
        public static void PreserveRailOverspin(ref Vector3 outgoingSpin, Vector3 outgoing,
            Vector3 incoming, Vector3 incomingSpin, Vector3 normal, float radius)
        {
            if (radius <= 0) return;
            normal = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            float approach = -Vector3.Dot(incoming, normal);
            if (approach <= .05f || Vector3.Dot(outgoing, normal) <= 0) return;
            Vector3 axis = Vector3.Cross(Vector3.up, normal);
            float before = Vector3.Dot(incomingSpin, axis);
            float drive = -before * radius;
            float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.1f, 1.8f, drive / approach));
            float after = Vector3.Dot(outgoingSpin, axis);
            if (weight <= 0 || before >= after) return;
            Vector3 other = outgoingSpin - axis * after;
            float inertia = .4f * radius * radius;
            float budget = incoming.sqrMagnitude + inertia * incomingSpin.sqrMagnitude;
            float available = (budget - outgoing.sqrMagnitude) / inertia - other.sqrMagnitude;
            if (available <= 0) return;
            float retained = Mathf.Max(Mathf.Lerp(after, before, weight), -Mathf.Sqrt(available));
            if (retained < after) outgoingSpin = other + axis * retained;
        }

        public static void PreserveRailOverspin(Rigidbody body, Collision collision,
            Vector3 incoming, Vector3 incomingSpin, float radius)
        {
            // Corner manifolds need the native multi-contact solver.
            if (collision.contactCount != 1) return;
            Vector3 spin = body.angularVelocity;
            PreserveRailOverspin(ref spin, body.linearVelocity, incoming, incomingSpin,
                collision.GetContact(0).normal, radius);
            body.angularVelocity = spin;
        }

        // On the second rail only, convert a small part of the remaining side spin
        // into an extra tangential deflection while preserving planar rebound speed.
        public static void ApplySecondRailEnglish(ref int hits, Rigidbody body, Collision collision,
            Vector3 incoming, float sideSpin, float radius)
        {
            if (!UseIndependentSpin || collision.contactCount == 0) return;
            Vector3 normal = Vector3.ProjectOnPlane(collision.GetContact(0).normal, Vector3.up).normalized;
            float approach = -Vector3.Dot(incoming, normal);
            if (approach <= .001f || ++hits != 2) return;

            Vector3 velocity = body.linearVelocity;
            Vector3 planar = Vector3.ProjectOnPlane(velocity, Vector3.up);
            float speed = planar.magnitude;
            if (speed <= .001f || Mathf.Abs(sideSpin) * radius < .001f) return;
            float limit = Mathf.Min(speed, approach) * .05f;
            float shift = Mathf.Clamp(sideSpin * radius * .12f, -limit, limit);
            Vector3 bent = planar + Vector3.Cross(Vector3.up, normal) * shift;
            body.linearVelocity = bent.normalized * speed + Vector3.up * velocity.y;
        }

        public static float Thickness(Vector3 incoming,Vector3 towardTarget)
        {
            Vector3 direction=Vector3.ProjectOnPlane(incoming,Vector3.up);
            Vector3 normal=Vector3.ProjectOnPlane(towardTarget,Vector3.up);
            if(direction.sqrMagnitude<.000001f || normal.sqrMagnitude<.000001f)return 1f;
            return Mathf.Clamp01(1f-Mathf.Abs(Vector3.Dot(direction.normalized,Vector3.Cross(Vector3.up,normal.normalized))));
        }
        public static float ThicknessWeight(float thickness) => 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.5f,1f,thickness));

        public static float Persistence(float power,float tipOffset,float follow)
        {
            // Reduce additional spin damping by 20% at every power level.
            if (UseIndependentSpin) return Mathf.Lerp(.36f, .92f, Mathf.Clamp01(power));
            return LegacyPersistence(power, tipOffset, follow);
        }

        public static float LegacyPersistence(float power,float tipOffset,float follow)
        {
            power=Mathf.Clamp01(power);tipOffset=Mathf.Clamp01(tipOffset);follow=Mathf.Clamp01(follow);
            float baseline=Mathf.Lerp(.4f,1f,power*tipOffset);
            // Smooth peak at 40% power; preserve the original endpoints and centre hits.
            float powerWeight=power<=.4f ? Mathf.SmoothStep(0f,1f,power/.4f) :
                1f-Mathf.SmoothStep(0f,1f,(power-.4f)/.6f);
            float followWeight=1f-Mathf.SmoothStep(0f,1f,follow);
            return Mathf.Clamp01(baseline*(1f+.2f*powerWeight*followWeight*tipOffset));
        }
        public static float ContactInfluence(float follow) => 1f-Mathf.Clamp01(follow);

        // Gameplay damping using the persistence captured with the shot.
        public static void ApplyPersistence(Vector3 velocity,ref Vector3 spin,float radius,float dt,float persistence,float stopSpeed)
        {
            if(radius<=0 || dt<=0 || persistence<0)return;
            Vector3 planar=Vector3.ProjectOnPlane(velocity,Vector3.up);
            if(planar.magnitude<=stopSpeed)return; // Retain the existing fast stationary-spin settling.
            float decay=Mathf.Exp(-(1f-Mathf.Clamp01(persistence))*1.5f*dt);
            Vector3 slip=planar+Vector3.Cross(spin,Vector3.down*radius);
            if(slip.magnitude>stopSpeed) { spin.x*=decay;spin.z*=decay; }
            // Let side spin survive soft shots longer without changing follow/draw damping.
            float sideDecay = UseIndependentSpin ?
                Mathf.Exp(-(1f-Mathf.Clamp01(persistence))*1.5f*SideSpinDecayScale*dt) : decay;
            spin.y*=sideDecay;
        }

        // Remaining forward surface speed relative to incoming translation, not the selected tip.
        public static float ForwardSpinRatio(Vector3 spin,Vector3 incoming,float radius)
        {
            Vector3 planar=Vector3.ProjectOnPlane(incoming,Vector3.up);
            if(radius<=0 || planar.sqrMagnitude<.000001f)return 0;
            return Mathf.Clamp01(Vector3.Dot(Vector3.Cross(spin,Vector3.up)*radius,planar)/planar.sqrMagnitude);
        }

        // Reduce separation speed at ball contact, returning some normal momentum
        // from the target to the cue. Pair momentum is conserved and energy decreases.
        public static void ForwardCarry(ref Vector3 cueVelocity,ref Vector3 targetVelocity,
            Vector3 towardTarget,float cueMass,float targetMass,float follow,float topspinRatio=0,float topspinGain=0)
        {
            if(follow<=0 || cueMass<=0 || targetMass<=0)return;
            Vector3 normal=Vector3.ProjectOnPlane(towardTarget,Vector3.up).normalized;
            float separation=Vector3.Dot(targetVelocity-cueVelocity,normal);
            if(separation<=0)return;
            // Bounded gameplay restitution adjustment. No angular velocity is added or replaced.
            float carry=Mathf.Clamp(.25f+Mathf.Clamp01(topspinRatio)*Mathf.Clamp(topspinGain,0,.5f),0,.75f);
            float impulse=carry*Mathf.Clamp01(follow)*separation/(1f/cueMass+1f/targetMass);
            cueVelocity+=normal*(impulse/cueMass);
            targetVelocity-=normal*(impulse/targetMass);
        }

        public static void ForwardCarry(Rigidbody cue,Rigidbody target,float follow,Vector3 incoming,float radius,float topspinGain)
        {
            if(!cue || !target || cue.isKinematic || target.isKinematic)return;
            Vector3 a=cue.linearVelocity,b=target.linearVelocity;
            ForwardCarry(ref a,ref b,target.position-cue.position,cue.mass,target.mass,follow,ForwardSpinRatio(cue.angularVelocity,incoming,radius),topspinGain);
            cue.linearVelocity=a;target.linearVelocity=b;
        }
    }
    public partial class PhysicsMng
    {
        [Header("Power/tip persistence and follow-through contact profile")]
        public bool enableFollowThroughProfile=true;
        [Tooltip("Follow/draw comes from cloth friction over time. Off restores the previous instantaneous carry and vertical-tip angle correction.")]
        public bool useNaturalFollowDraw=true;
        [Tooltip("Combine cloth curves with instant correction: full through 50% thickness, smoothly zero at 100%. Off uses Use Natural Follow Draw.")]
        public bool blendFollowDrawByThickness=true;
        public float InstantFollowDrawWeight(Vector3 incoming,Vector3 towardTarget) =>
            blendFollowDrawByThickness ? FollowThroughProfile.ThicknessWeight(FollowThroughProfile.Thickness(incoming,towardTarget)) : (useNaturalFollowDraw ? 0f : 1f);
        [Tooltip("Extra forward carry from remaining topspin. Zero restores the previous 25% carry. Local practice only.")]
        [Range(0f,.5f)] public float topspinForwardCarryGain=.3f;
        public bool FollowThroughProfileActive => enableFollowThroughProfile && useCalibratedPhysics && UsesPracticePhysics;
    }
}
