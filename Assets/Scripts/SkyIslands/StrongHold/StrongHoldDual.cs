using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    [Serializable]
    internal sealed class StrongHoldData
    {
        public float[] center, track, dir, speed, line, sClock, lClock, knots, pat, w, force, par, plan, coef, grad, pulse;
    }

    // Additive deltas are relative to the original checkpoint. Each family
    // receives its own schedule. A zero delta is the identity.
    [Serializable]
    internal sealed class SprintTiming
    {
        public float onset, fade, slow, shape, step, growth, knots, negative, positive, tail;
        public float tracking, steering, drive, lateStrength, cadence, frequency, settle;
        public float phaseHint, lineDrive;
        public float Amount(float age, float speed)
        {
            if (fade <= 0)
                return 0;
            return SmoothStep(0, 1, Clamp01((age - onset) / fade)) * Lerp(1, InverseLerp(7.7f, 5.15f, speed), slow);
        }
    }

    // Per-runner adapter for the shared network. Keep the cruise observation anchor
    // during gallop and blend its 28 outputs with the two 28-channel sprint heads.
    internal sealed class StrongHoldRunner
    {
        readonly SprintTiming schedule;
        readonly StrongHoldData d;
        readonly bool fast;
        readonly float[] blend;
        public int Decisions { get; private set; }

        public StrongHoldRunner(StrongHoldData data, bool speedPriority, float[] mix, SprintTiming timing)
        {
            d = data;
            fast = speedPriority;
            blend = mix;
            schedule = timing;
        }

        float A(int i) => blend[i];
        float[] last, raw;
        readonly float[] features = new float[HorseRaceObservation.Size + 2];
        readonly float[] anchor = new float[HorseRaceObservation.Size];
        static readonly int[] Keep =
        {
            9,
            27,
            30,
            31,
            32,
            33
        };
        // The phase feedback reads at most the last 15 frames. Keep a bounded ring.
        readonly float[][] hist = Enumerable.Range(0, 15).Select(_ => new float[243]).ToArray();
        readonly List<float> speeds = new();
        int lf = -100, rf = -100;
        readonly List<(float[] key, float[] val)> samples = new();
        public float[] Prepare(float[] o, bool sprint)
        {
            raw = o;
            if (!sprint)
            {
                last = o;
                Decisions = 0;
                speeds.Clear();
                samples.Clear();
                lf = rf = -100;
            }
            else
                Decisions++;
            float gate = o[1114] * 15;
            if (!fast && Decisions >= 950)
            {
                speeds.Add(gate);
                if (speeds.Count > 56)
                    speeds.RemoveAt(0);
                gate = speeds.Max();
            }

            var x = features;
            o.CopyTo(x, 0);
            x[1389] = .2f * Clamp01(((Decisions - 1) * .05f - 17) / 1.5f);
            x[1390] = gate;
            if (!fast && schedule != null && schedule.phaseHint != 0 && Decisions > 340)
            {
                float gain = schedule.Amount(Decisions * .05f, o[1114] * 15f);
                x[1389] *= Clamp01(1 + schedule.phaseHint * gain);
            }

            return x;
        }

        public float[] Anchor()
        {
            if (Decisions == 0)
                return raw;
            var x = anchor;
            raw.CopyTo(x, 0);
            Array.Copy(last, 1078, x, 1078, 12);
            x[1090] = Min(1, last[1090] + Decisions * .05f / 8);
            foreach (int k in Keep)
                x[1106 + k] = last[1106 + k];
            return x;
        }

        static float C(float v) => Clamp(v, -1, 1);
        static float Ramp(int j, int len) => Clamp01(Min(j + 1, len - j) / 14f);
        public HorseAction Apply(float[] output, int id, HorseAction medium)
        {
            var a = new HorseAction();
            var u = a.values;
            var f = hist[(Decisions - 1) % hist.Length];
            Array.Copy(raw, 729, f, 0, f.Length);
            var p = fast ? d.speed : d.line;
            float x = raw[1130], y = raw[1131], age = Decisions * .05f;
            var change = schedule;
            float gainT = change == null ? 0 : change.Amount(age, raw[1114] * 15f);
            float[] b =
            {
                1,
                x,
                y,
                x * x - y * y,
                2 * x * y,
                x * (x * x - 3 * y * y),
                y * (3 * x * x - y * y)
            };
            float basis(float[] table, int off, int size, int j, int terms)
            {
                float sum = 0;
                for (int l = 0; l < terms; l++)
                    sum += b[l] * table[off + l * size + j];
                return sum;
            }

            for (int j = 0; j < 28; j++)
            {
                float mix = j >= 16 ? .8f + A(0) : j % 4 == 1 ? .8f + A(1) : A(2);
                if (gainT > 0)
                    mix += gainT * (j >= 16 ? change.lateStrength : j % 4 == 1 ? change.steering : change.drive);
                if (fast && j >= 16 && f[174 + (j - 16) / 3 * 4] > .5f)
                    mix -= .15f * Clamp01(Min(Decisions - 60, 101 - Decisions) / 7f);
                u[j] = C(output[id * 56 + j] * (1 - mix) + medium.values[j] * mix + (1f + A(j >= 16 ? 3 : j % 4 == 1 ? 4 : 5)) * output[id * 56 + 28 + j]);
            }

            if (Decisions >= 40)
            {
                float e = raw[1108] * raw[1112] * 6;
                // Route error is also stored in the frame at index 199.
                float drift = (e - hist[(Decisions - 11) % hist.Length][199] * raw[1112] * 6) * 2;
                for (int i = 0; i < 4; i++)
                {
                    int h = i / 2;
                    float gain = 1;
                    for (int k = 0; k < 9; k++)
                        gain += Clamp01(1 - Abs(age - 26 - .5f * k) / 2) * p[726 + 2 * k + h];
                    float q = (d.track[h] * Clamp(e, -1.5f, 1.5f) + d.track[h + 2] * C(drift)) * gain * (1 - .85f * raw[1092 + i]);
                    if (gainT > 0)
                        q *= 1 + gainT * change.tracking;
                    u[i * 4 + 1] = C(u[i * 4 + 1] + (1f + A(6)) * Clamp(q, -.24f, .24f));
                }
            }

            if (Decisions > 100)
            {
                for (int j = 0; j < 16; j++)
                {
                    int h = j / 8;
                    if (j % 4 != 1 && Decisions > 240)
                    {
                        float gain = (h == 0 ? .16f : j % 4 == 3 ? .11f : .06f) + h * .065f * Clamp01((Decisions - 280) / 20f) + A(7 + h) + d.track[4 + h] + d.track[6 + h] * Clamp01((Decisions - 330) / 30f);
                        if (gainT > 0)
                            gain *= 1 + gainT * change.growth;
                        u[j] = C(u[j] + (u[j] - d.center[j]) * gain * Clamp01((Decisions - 240) / 20f));
                        u[j] = C(u[j] - (u[j] - d.center[j]) * .025f * Clamp01((Decisions - 350) / 20f));
                    }

                    float delta = 0;
                    for (int k = 0; k < 15; k++)
                        delta += Clamp01(1 - Abs(age - (k < 8 ? 7 + 2 * k : 6 + 2 * k)) / 2) * basis(p, 48 * k, 16, j, 3);
                    if (gainT > 0)
                        delta *= 1 + gainT * change.shape;
                    u[j] = C(u[j] + delta);
                    if (j % 4 != 1)
                    {
                        float g = 0;
                        for (int k = 0; k < 3; k++)
                            g += Clamp01(1 - Abs(age - 7 - 3 * k) / 2) * p[720 + 2 * k + h];
                        if (gainT > 0)
                            g *= 1 + gainT * change.step;
                        u[j] = C(u[j] + g * basis(d.dir, 0, 12, j / 4 * 3 + (j % 4 == 0 ? 0 : j % 4 - 1), 5));
                    }
                }
            }

            if (fast)
            {
                int m = Decisions - 1;
                float P(int j)
                {
                    float c = d.plan[22 * m + j];
                    if (gainT <= 0)
                        return c;
                    if (j < 4)
                        c *= 1 + gainT * (c < 0 ? change.negative : change.positive);
                    if (j < 12 && m > 350)
                        c *= 1 + gainT * change.tail * Clamp01((m - 350) / 24f);
                    return c;
                }

                Vector3 V(int i) => new Vector3(f[i], f[i + 1], f[i + 2]);
                var down = V(6);
                var vel = V(0) * 15;
                float speed = (vel - down * Vector3.Dot(vel, down)).magnitude;
                for (int j = 0; j < 28; j++)
                {
                    int h = j / 8;
                    if (j < 16)
                    {
                        int k = (Decisions - 100) / 20;
                        float s = (Decisions - 100) % 20 / 20f;
                        if (Decisions > 100 && k <= 30)
                        {
                            float before = k == 0 ? 0 : (1 - s) * basis(d.knots, 48 * (k - 1), 16, j, 3);
                            float next = k == 30 ? 0 : s * basis(d.knots, 48 * k, 16, j, 3);
                            if (gainT > 0)
                            {
                                before *= 1 + gainT * change.knots;
                                next *= 1 + gainT * change.knots;
                            }

                            u[j] = C(u[j] + before + next);
                        }

                        u[j] = C(u[j] + P(h + (j % 4 == 1 ? 2 : 0)) * (basis(d.coef, 0, 28, j, 7) - u[j]));
                    }

                    float g = basis(d.grad, 0, 28, j, 7), r = basis(d.grad, 196, 28, j, 7);
                    u[j] = C(u[j] + g * P(j < 16 ? 4 : 5) + r * P(j < 16 ? 6 : 7));
                    if (j < 16)
                    {
                        u[j] = C(u[j] + C((8.45f - speed) / .6f) * (g * P(10) + r * P(11)));
                        if (j % 4 == 1)
                            u[j] = C(u[j] + P(8 + h));
                    }
                }

                if (m >= 870)
                {
                    var key = new List<float>
                    {
                        .8f * x,
                        .8f * y
                    };
                    for (int i = 0; i < 4; i++)
                        key.Add(.65f * f[174 + 4 * i]);
                    for (int i = 0; i < 4; i++)
                        key.Add(3 * Clamp(Vector3.Dot(V(175 + 4 * i), down), -.4f, .4f));
                    key.AddRange(new[] { 4 * f[6], 4 * f[8], 2 * f[3], 2 * f[4], 2 * f[5] });
                    if (m <= 960)
                    {
                        if (speed >= 8.15f)
                            samples.Add((key.ToArray(), (float[])u.Clone()));
                    }
                    else if (samples.Count >= 12)
                    {
                        for (int foot = -1; foot < 4; foot++)
                        {
                            int[] ix = foot < 0 ? Enumerable.Range(0, 15).ToArray() : new[]
                            {
                                0,
                                1,
                                2 + foot,
                                6 + foot,
                                10,
                                11,
                                12,
                                13,
                                14
                            };
                            var near = samples.Select(v => (v.val, w: 1 / (.05f + ix.Sum(k => (key[k] - v.key[k]) * (key[k] - v.key[k]))))).OrderByDescending(v => v.w).Take(4).ToArray();
                            for (int j = 0; j < 16; j++)
                                if (foot < 0 || j / 4 == foot)
                                    u[j] = C(u[j] + P((foot < 0 ? 12 : 14) + j / 8) * (near.Sum(v => v.val[j] * v.w) / near.Sum(v => v.w) - u[j]));
                        }
                    }
                }

                var right = Vector3.Cross(-down, V(9)).normalized;
                float forecast = f[199] + Vector3.Dot(vel, right) * (1200 - m) * .05f / 12;
                for (int i = 0; i < 4; i++)
                {
                    bool contact = f[174 + i * 4] > .5f;
                    if (m >= 1000)
                        u[4 * i] = C(u[4 * i] - Sign(forecast) * Clamp01((Abs(forecast) - .94f) * 2) * P(16 + i / 2) * (i % 2 == 0 ? 1 : -1) * (contact ? 1 : .3f));
                    u[4 * i + 1] = C(u[4 * i + 1] + (contact ? P(20 + i / 2) : P(18 + i / 2) * Clamp01(Vector3.Dot(V(175 + i * 4), down) * 15 + .3f)));
                }

                for (int j = 0; j < 16; j++)
                    u[j] = C(u[j] + d.pulse[16 * Decisions + j]);
            }
            else
                Follow(f, u, gainT);
            return a;
        }

        void Follow(float[] f, float[] u, float gainT)
        {
            float[] z = d.par;
            float limit(int j, float delta)
            {
                float a = f[215 + j];
                if (j >= 16)
                    return Clamp(Clamp(u[j], Max(-1, a - .2f), Min(1, a + .2f)) + delta, Max(-1, a - .2f), Min(1, a + .2f));
                int k = j % 4;
                bool back = j >= 8;
                float pos = k == 0 ? (back ? 45 : 55) : k == 1 ? 1 : k == 2 ? (back ? 60 : 75) : (back ? 65 : 100);
                float neg = k == 0 ? (back ? 55 : 45) : k == 1 ? 1 : 8;
                float v = a * (a >= 0 ? pos : neg), rate = k == 1 ? .75f : 30;
                float lo = Max(k == 0 ? 10 - neg : k == 1 ? -1 : -3, v - rate), hi = Min(k == 1 ? 1 : pos - (k == 0 ? 10 : 15), v + rate);
                lo /= lo >= 0 ? pos : neg;
                hi /= hi >= 0 ? pos : neg;
                return Clamp(Clamp(u[j], lo, hi) + delta, lo, hi);
            }

            void drive(int j, float delta)
            {
                if (gainT > 0)
                    delta *= 1 + schedule.lineDrive * gainT;
                if (delta != 0)
                    u[j] = limit(j, delta);
            }

            if (f[174] > .5f && (Decisions == 1 || hist[(Decisions - 2) % hist.Length][174] < .5f))
                lf = Decisions;
            if (f[178] > .5f && (Decisions == 1 || hist[(Decisions - 2) % hist.Length][178] < .5f))
                rf = Decisions;
            if (Decisions >= 515 && Decisions < 578)
                foreach (int j in new[]
                {
                    0,
                    12
                }

                )
                {
                    float peak = f[215 + j];
                    for (int k = 2; k <= 14; k++)
                        peak = Max(peak, hist[(Decisions - k) % hist.Length][215 + j]);
                    drive(j, Clamp(((j == 0 ? .78f : .505f) - peak) * z[j / 12], -.06f, .06f) * Ramp(Decisions - 515, 63) * Clamp01((limit(j, 0) - (j == 0 ? .35f : .15f)) / (j == 0 ? .25f : .2f)));
                }

            if (Decisions >= 573 && Decisions < 608 && Decisions - rf < 7)
                for (int j = 0; j < 16; j++)
                    drive(j, Clamp(d.pat[(Decisions - rf) * 28 + j] * z[5 + j / 8] * Ramp(Decisions - 573, 35), -.045f, .045f));
            if (Decisions >= 640 && Decisions - lf < 7)
            {
                float e = 12 * f[199], v = (e - 12 * hist[(Decisions - 15) % hist.Length][199]) / .7f;
                float k = Ramp(Decisions - 640, 84) * z[10] + Ramp(Decisions - 816, 140) * z[12] + Ramp(Decisions - 1034, 70) * z[24];
                float g = Ramp(Decisions - 816, 140) * (z[13] + z[22] * Clamp01((Decisions - 874) / 14f)) + Ramp(Decisions - 1034, 70) * z[25];
                for (int j = 0; j < 12; j++)
                    drive(j + 16, k * C((e + 3 * v) / 2) * d.w[(Decisions - lf) * 12 + j] + (j < 6 ? g * d.force[(Decisions - lf) * 6 + j] : 0));
            }

            if (Decisions >= 678 && Decisions < 748)
                for (int i = 2; i < 4; i++)
                {
                    int h = 174 + i * 4;
                    float slip = 15 * (f[h + 1] * f[9] + f[h + 2] * f[10] + f[h + 3] * f[11]);
                    float q = z[15] * Ramp(Decisions - 678, 70) * Clamp01((slip - 2) / 5) * f[h];
                    int j = 17 + i * 3;
                    float r = Min(limit(j, 0) - limit(j, q), limit(j + 1, -q) - limit(j + 1, 0));
                    drive(j, -r);
                    drive(j + 1, r);
                }
        }
    }
}
