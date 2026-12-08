using System;
using System.Collections.Generic;

namespace Assets.Scripts.Often
{
    // Pure presentation clock. All balls share one timeline; never predicts collisions.
    public sealed class BallMotionBuffer
    {
        sealed class Frame { public double time; public float[] values; }
        readonly List<Frame> frames = new List<Frame>();
        float[] output;
        double time, end = double.PositiveInfinity;
        bool running;
        public int Count => frames.Count;
        public double Time => time;
        public bool Complete => running && time >= end;
        public void Clear() { frames.Clear(); output = null; time = 0; end = double.PositiveInfinity; running = false; }
        public bool Add(double stamp, float[] values, bool final = false)
        {
            if (double.IsNaN(stamp) || double.IsInfinity(stamp) || stamp < 0 || stamp > 3600 ||
                values == null || (values.Length != 39 && values.Length != 52) ||
                output != null && output.Length != values.Length || stamp > end) return false;
            foreach (float v in values) if (float.IsNaN(v) || float.IsInfinity(v)) return false;
            if (final)
            {
                stamp = Math.Max(stamp, time); end = stamp;
                // A prolonged outage cannot be reconstructed from one endpoint.
                // Settle exactly instead of inventing seconds of motion across the table.
                if (running && stamp-time > .5) { frames.Clear(); time = stamp; }
                frames.RemoveAll(f => f.time > end);
            }
            if (running && stamp < time) return false;
            int index = frames.FindIndex(f => f.time >= stamp);
            if (index >= 0 && frames[index].time == stamp) { if (final) frames[index].values = (float[])values.Clone(); return true; }
            var frame = new Frame { time = stamp, values = (float[])values.Clone() };
            if (index < 0) frames.Add(frame); else frames.Insert(index, frame);
            if (frames.Count > 256) frames.RemoveAt(0);
            if (output == null) output = new float[values.Length];
            return true;
        }
        public float[] Sample(double delta, double delay = .12)
        {
            if (frames.Count == 0) return null;
            double newest = frames[frames.Count - 1].time;
            if (!running)
            {
                time = frames[0].time;
                if (newest - time < delay && double.IsPositiveInfinity(end)) return frames[0].values;
                running = true;
            }
            double available = newest - time;
            // Recover the buffer gradually after jitter; never jump the display clock.
            double rate = !double.IsPositiveInfinity(end) ? 1 : available > delay + .06 ? 1.04 : available < delay - .03 ? .96 : 1;
            time = Math.Min(Math.Min(newest, end), time + Math.Max(0, Math.Min(delta, .1)) * rate);
            while (frames.Count > 2 && frames[1].time <= time) frames.RemoveAt(0);
            var a = frames[0]; var b = frames.Count > 1 ? frames[1] : a;
            float blend = b.time > a.time ? (float)Math.Max(0, Math.Min(1, (time - a.time) / (b.time - a.time))) : 0;
            Interpolate(a.values, b.values, blend, output);
            return output;
        }
        public static void Interpolate(float[] a, float[] b, float t, float[] target)
        {
            for (int i = 0; i < target.Length; i++) target[i] = a[i] + (b[i] - a[i]) * t;
            for (int ball = 0; ball < target.Length; ball += 13)
            {
                int q = ball + 3; float dot = 0, length = 0;
                for (int i = 0; i < 4; i++) dot += a[q+i] * b[q+i];
                for (int i = 0; i < 4; i++) { target[q+i] = a[q+i] * (1-t) + b[q+i] * (dot < 0 ? -t : t); length += target[q+i]*target[q+i]; }
                if (length > .000001f) for (int i = 0; i < 4; i++) target[q+i] /= (float)Math.Sqrt(length);
            }
        }
    }
}
