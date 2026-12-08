using System;
using System.Collections.Generic;
using Assets.Scripts.Exert.Match;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Often;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace Assets.Scripts.Sight.Vital.Pavilion
{
    [DefaultExecutionOrder(500)]
    public sealed class LegacyBallMotion : MonoBehaviour, IOnEventCallback
    {
        const byte MotionCode = 174;
        readonly BallMotionBuffer buffer = new BallMotionBuffer();
        readonly Queue<float[]> samples = new Queue<float[]>();
        readonly Queue<object[]> early = new Queue<object[]>();
        readonly Queue<(double time, float gain)> impacts = new Queue<(double,float)>();
        float pendingImpact;
        double lastImpact = -1;
        PhysicsMng physics;
        PunNetwork network;
        string match;
        int serial, sequence, received = -1;
        bool remote, started, finalSent, restored;
        double nextSend;
        public bool Receiving => started && remote;
        public bool Drained => !Receiving || buffer.Complete;
        public static LegacyBallMotion Install(PhysicsMng physics)
        {
            var motion = physics.GetComponent<LegacyBallMotion>() ?? physics.gameObject.AddComponent<LegacyBallMotion>();
            motion.physics = physics; return motion;
        }
        void OnEnable() => PhotonNetwork.AddCallbackTarget(this);
        void OnDisable() { PhotonNetwork.RemoveCallbackTarget(this); ResetSession(); }
        public void ResetSession() { ReleaseBodies(); started = false; early.Clear(); buffer.Clear(); samples.Clear(); impacts.Clear(); }
        public void Begin(PunNetwork owner, int shot)
        {
            ReleaseBodies(); network = owner; match = owner.LegacyMatchId; serial = shot;
            sequence = 0; received = -1; nextSend = 0; finalSent = restored = false;
            remote = PoolLogic.controlFromNetwork; started = true; buffer.Clear(); samples.Clear();
            impacts.Clear(); pendingImpact = 0; lastImpact = -1;
            if (remote)
            {
                foreach (var ball in physics.balls) if (ball) ball.body.isKinematic = true;
                while (early.Count > 0) Accept(early.Dequeue());
            }
            else { early.Clear(); Capture(false); }
        }
        // Called after every complete physics tick; packets overlap four 10ms samples.
        public void Capture(bool final)
        {
            if (!started || remote || !network || network.LegacyMatchId != match || finalSent) return;
            var state = CaptureState(); var sample = new float[state.Length + 2];
            sample[0] = physics.moveTime; sample[1] = pendingImpact; pendingImpact = 0;
            Array.Copy(state, 0, sample, 2, state.Length);
            samples.Enqueue(sample); while (samples.Count > 4) samples.Dequeue();
            if (!final && Time.unscaledTimeAsDouble < nextSend) return;
            var packed = new float[samples.Count * sample.Length]; int at = 0;
            foreach (var frame in samples) { Array.Copy(frame, 0, packed, at, frame.Length); at += frame.Length; }
            PhotonNetwork.RaiseEvent(MotionCode, new object[] { match, serial, sequence++, final, packed },
                new RaiseEventOptions { Receivers = ReceiverGroup.Others }, new SendOptions { Reliability = final });
            nextSend = Time.unscaledTimeAsDouble + 1.0/30; finalSent = final;
        }
        public float[] CaptureState()
        {
            int count = (int)PoolCoach.Instance.matchBall;
            var values = new float[count * 13];
            for (int i = 0; i < count; i++)
            {
                var body = physics.balls[i].body; int n = i * 13;
                var p = body.position; var q = body.rotation;
                var v = body.isKinematic ? Vector3.zero : body.linearVelocity;
                var w = body.isKinematic ? Vector3.zero : body.angularVelocity;
                values[n]=p.x;values[n+1]=p.y;values[n+2]=p.z;
                values[n+3]=q.x;values[n+4]=q.y;values[n+5]=q.z;values[n+6]=q.w;
                values[n+7]=v.x;values[n+8]=v.y;values[n+9]=v.z;values[n+10]=w.x;values[n+11]=w.y;values[n+12]=w.z;
            }
            return values;
        }
        public void OnEvent(EventData message)
        {
            if (message.Code != MotionCode || !(message.CustomData is object[] packet) || packet.Length != 5 ||
                !NetworkManager.TryGetExistingNetwork(out var net) || !(net is PunNetwork pun) || !pun.HasLegacyMatch ||
                message.Sender != pun.LegacyPeerActor || !(packet[0] is string id) || id != pun.LegacyMatchId ||
                !(packet[1] is int shot) || shot < pun.LegacyShotSerial || shot > pun.LegacyShotSerial + 1 ||
                !(packet[2] is int) || !(packet[3] is bool) || !(packet[4] is float[] values) || values.Length > 216) return;
            if (shot > pun.LegacyShotSerial || !started || serial != shot)
            {
                if (early.Count >= 32) early.Dequeue(); early.Enqueue(packet); return;
            }
            Accept(packet);
        }
        void Accept(object[] packet)
        {
            if (!Receiving || (string)packet[0] != match || (int)packet[1] != serial || (int)packet[2] <= received) return;
            var packed = (float[])packet[4]; int size = (int)PoolCoach.Instance.matchBall * 13 + 2;
            if (packed.Length == 0 || packed.Length % size != 0) return;
            foreach (float value in packed) if (float.IsNaN(value) || float.IsInfinity(value)) return;
            received = (int)packet[2];
            for (int offset = 0; offset < packed.Length; offset += size)
            {
                var state = new float[size-2]; Array.Copy(packed, offset+2, state, 0, state.Length);
                buffer.Add(packed[offset], state, (bool)packet[3] && offset+size == packed.Length);
                if (packed[offset+1] > 0 && packed[offset] > lastImpact)
                { impacts.Enqueue((packed[offset], Mathf.Clamp01(packed[offset+1]))); lastImpact = packed[offset]; }
            }
        }
        public void ObserveImpact(Ball ball, Collision collision)
        {
            if (!started || remote) return;
            var other = collision.collider.GetComponent<Ball>();
            if (!other || ball.id >= other.id) return;
            float speed = collision.contactCount > 0 ? Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal)) : collision.relativeVelocity.magnitude;
            if (speed >= .08f) pendingImpact = Mathf.Max(pendingImpact, Mathf.Clamp(speed/5, .08f, .85f));
        }
        // The reliable shot-end transcript carries a second copy of the exact final pose.
        public void AcceptFinal(float time, float[] state)
        {
            if (Receiving) buffer.Add(time, state, true);
        }
        void LateUpdate()
        {
            if (!Receiving || !network || network.LegacyMatchId != match) return;
            var values = buffer.Sample(Time.unscaledDeltaTime);
            if (values == null) return;
            while (impacts.Count > 0 && impacts.Peek().time <= buffer.Time)
                GameAudio.Play(SoundCue.Ball, impacts.Dequeue().gain);
            for (int i = 0; i < values.Length/13; i++)
            {
                int n = i*13; var ball = physics.balls[i];
                var p = new Vector3(values[n],values[n+1],values[n+2]);
                var q = new Quaternion(values[n+3],values[n+4],values[n+5],values[n+6]);
                ball.body.position = p; ball.body.rotation = q; ball.transform.SetPositionAndRotation(p,q);
                ball.SetBallShadowAndBlickBlick();
                if (ball.isCueBall && physics.inMove) physics.DrawCueLinePath(p);
            }
            if (buffer.Complete) { ReleaseBodies(); started = false; }
        }
        void ReleaseBodies()
        {
            if (!remote || restored || !physics || physics.balls == null) return;
            foreach (var ball in physics.balls) if (ball && ball.body)
            { ball.body.isKinematic = false; ball.body.linearVelocity = Vector3.zero; ball.body.angularVelocity = Vector3.zero; ball.body.Sleep(); }
            restored = true;
        }
    }
}
