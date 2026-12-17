using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        // Build 92 inputs from the horse, its foot contacts and the local route.
        // These models only modify the 28 bounded joint targets and strengths.
        [Serializable]
        internal sealed class ImpulseOptions
        {
            public float gate, aggressiveness, cooldown, pull, side, power, load;
            public float onset, limit, decay;
            public float[] matrix;
        }

        const int Inputs = 51, Columns = 92;
        readonly float[,] prevGain = new float[HorseCount, 28];
        readonly float[] fx = new float[Columns];
        static float Amplitude(int j) => j >= 16 ? .13f : j % 4 == 1 ? .128f : j % 4 == 0 ? .044f : .054f;
        void Impulse(int id, HorseAction a)
        {
            var p = entrants[id].impulse;
            var h = horses[id];
            var r = race.Results[id];
            var s = stamina[id];
            if (!s.Sprinting || s.SprintAge < p.onset || h.Condition != HorseCondition.Standing)
            {
                for (int j = 0; j < 28; j++)
                    prevGain[id, j] = 0;
                return;
            }

            var axes = route.Sample(r.routeS);
            var d = h.LocalDirection(Vector3.down);
            var w = h.LocalDirection(h.Torso.angularVelocity);
            var vel = h.Torso.linearVelocity;
            float v = h.RouteSpeed, drift = Vector3.Dot(vel, axes.right);
            float phase = h.Locomotion.Phase * PI * 2;
            float roll = d.x + .07f - .11f * w.z, pitch = d.z + .02f + .11f * w.x;
            float gate = Clamp01(Max((Abs(roll) - .095f) / .18f, (pitch - .018f) / .145f));
            var x = fx;
            x[0] = 1;
            x[1] = Sin(phase);
            x[2] = Cos(phase);
            x[3] = Sin(2 * phase);
            x[4] = Cos(2 * phase);
            x[5] = (v - 5) * .56f;
            x[6] = drift * .76f;
            x[7] = vel.y;
            x[8] = (d.x + .07f) * 6;
            x[9] = (d.z + .02f) * 9;
            x[10] = w.x;
            x[11] = w.y * 1.5f;
            x[12] = w.z;
            x[13] = (h.TorsoClearance / h.RestTorsoClearance - .93f) * 11;
            x[14] = r.headingError * 3;
            x[15] = h.Locomotion.DesiredYaw * 2;
            x[16] = (r.lateralError - h.GuidanceOffset) * .33f;
            x[17] = Clamp01(1 - s.SprintAge / 3f);
            x[18] = SpeedPriority(id) ? 1 : -1;
            x[19] = lift[id];
            x[20] = gate;
            x[21] = roll * 6;
            x[22] = pitch * 7;
            x[23] = Abs(roll) * 6 - .8f;
            x[24] = Clamp01((s.SprintAge - 4) * .32f);
            for (int i = 0; i < 4; i++)
            {
                int j = 25 + 5 * i;
                var foot = h.bodies[6 + i * 4];
                var u = foot.linearVelocity;
                x[j] = (h.HoofContact[i] ? 1 : 0) - .28f;
                x[j + 1] = DotScaled(u, axes.tangent, .15f) - .56f;
                x[j + 2] = u.y * .35f;
                x[j + 3] = DotScaled(u, axes.right, .42f);
                x[j + 4] = Clamp((foot.position.y - axes.position.y - .23f) * 4, -2f, 2f);
            }

            x[45] = Clamp01(1 - s.SprintAge);
            x[46] = Max(0, roll * 6);
            x[47] = Max(0, pitch * 8);
            x[48] = gate * roll * 6;
            x[49] = gate * pitch * 7;
            x[50] = Clamp01((rate[id] - 4.55f) / 1.6f);
            for (int k = 5; k < Inputs; k++)
                x[k] = Clamp(x[k], -2.4f, 2.4f);
            for (int k = 5; k < 25; k++)
            {
                x[Inputs + k - 5] = x[k] * x[1];
                x[Inputs + 20 + k - 5] = x[k] * x[2];
            }

            x[91] = Clamp01((Abs(roll) - .17f) * 6) * Sign(roll);
            var matrix = p.matrix;
            float enter = Lerp(1, gate, Clamp01(p.gate));
            float risk = Clamp(1 + p.aggressiveness * gate, .05f, 3);
            float fade = p.cooldown <= 0 ? 1 : SmoothStep(0, 1, Clamp01((s.SprintAge - p.onset) / p.cooldown));
            float smooth = Clamp01(p.decay);
            for (int j = 0; j < 28; j++)
            {
                float z = 0;
                for (int k = 0; k < Columns; k++)
                    z += matrix[Columns * j + k] * x[k];
                float gain = j >= 16 ? p.power : j % 4 == 1 ? p.side : p.pull;
                bool contact = h.HoofContact[j >= 16 ? (j - 16) / 3 : j / 4];
                float change = gain * enter * fade * risk * Clamp(z, -p.limit, p.limit) * (contact ? p.load : 1);
                change = prevGain[id, j] = Lerp(change, prevGain[id, j], smooth);
                a.values[j] = Z(a.values[j] + Amplitude(j) * change);
            }

            Sustain(id, a, x);
        }

        static float DotScaled(Vector3 a, Vector3 b, float scale) => Vector3.Dot(a, b) * scale;
        // This policy can only add a bounded correction to normal motor actions
        // during sustained gallop. No control over gait, timers, pace or stamina.
        [Serializable]
        internal sealed class Maintain
        {
            public float[] speed, line;
            public float start, fade, gain, side, limb, force, alert, loaded, smooth, ceiling;
            public float lineScale, fastScale, normal, high;
        }

        readonly float[,] sustainedAction = new float[HorseCount, 28];
        readonly int[] lastHold = new int[HorseCount], heldCalls = new int[HorseCount];
        readonly float[] topChange = new float[HorseCount], firstAge = new float[HorseCount], minAge = new float[HorseCount], maxAge = new float[HorseCount];
        bool maintainReady;
        void PrepareSustain()
        {
            var u = setup.maintain;
            if (u == null || u.gain == 0)
                throw new InvalidDataException("Missing strongHold weights");
            if (!(u.gain > 0 && u.gain <= .55f && u.ceiling > 0 && u.ceiling <= .65f && u.fade > 0 && u.start >= 2.1f && u.smooth >= 0 && u.smooth < 1 && u.fastScale >= 0 && u.lineScale >= 0 && u.high > u.normal))
                throw new InvalidDataException("Invalid sustained action settings");
            foreach (var values in new[]
            {
                u.speed,
                u.line
            }

            )
            {
                if (values == null || values.Length != 28 * Columns)
                    throw new InvalidDataException("Expected 28 x 92 motor weights");
                foreach (var z in values)
                    if (!float.IsFinite(z))
                        throw new InvalidDataException("Invalid motor coefficient");
            }

            maintainReady = true;
            Debug.Log("SUSTAIN_READY two branches 28x92");
        }

        void Sustain(int id, HorseAction a, float[] x)
        {
            if (!maintainReady)
                return;
            var p = setup.maintain;
            var s = stamina[id];
            var horse = horses[id];
            if (!s.Sprinting || s.SprintAge <= p.start || horse.Condition != HorseCondition.Standing)
                return;
            if (!horse.Locomotion.RacingSprint || horse.GaitProgram.Current.gait != "gallop" || s.RemainingSeconds <= 0)
                throw new InvalidOperationException("Only a live gallop can receive a sustained correction");
            float fade = SmoothStep(0, 1, InverseLerp(p.start, p.start + p.fade, s.SprintAge));
            float fast = SmoothStep(0, 1, InverseLerp(p.normal, p.high, rate[id]));
            float amp = p.gain * fade * (SpeedPriority(id) ? p.fastScale : p.lineScale) * fast * (1 + p.alert * x[20]);
            if (amp <= 0)
                return;
            var v = a.values;
            var param = SpeedPriority(id) ? p.speed : p.line;
            float limit = p.ceiling * fade * fast;
            float smoothing = tick == lastHold[id] + 5 ? p.smooth : 0;
            lastHold[id] = tick;
            if (heldCalls[id]++ == 0)
            {
                minAge[id] = firstAge[id] = s.SprintAge;
                Record("Holding", id, s.SprintAge);
            }

            minAge[id] = Min(minAge[id], s.SprintAge);
            maxAge[id] = Max(maxAge[id], s.SprintAge);
            for (int j = 0; j < 28; j++)
            {
                int slot = Columns * j;
                float y = 0;
                for (int k = 0; k < Columns; k++)
                    y += param[slot + k] * x[k];
                float gain = j >= 16 ? p.force : j % 4 == 1 ? p.side : p.limb;
                bool contact = horse.HoofContact[j >= 16 ? (j - 16) / 3 : j / 4];
                float raw = amp * gain * (contact ? p.loaded : 1) * Clamp(y, -2, 2);
                float filtered = Lerp(raw, sustainedAction[id, j], smoothing);
                float diff = Amplitude(j) * Clamp(filtered, -limit, limit);
                sustainedAction[id, j] = Clamp(filtered, -limit, limit);
                float before = v[j];
                v[j] = Z(before + diff);
                topChange[id] = Max(topChange[id], Abs(v[j] - before));
            }
        }

        void ReportSustain()
        {
            if (!maintainReady || checkFolder.Length == 0)
                return;
            using (var f = new StreamWriter(Path.Combine(checkFolder, "sustain.csv"), false))
            {
                f.WriteLine("id,calls,first,minAge,maxAge,peak");
                for (int i = 0; i < HorseCount; i++)
                    f.WriteLine(FormattableString.Invariant($"{i + 1},{heldCalls[i]},{firstAge[i]:F4},{minAge[i]:F4},{maxAge[i]:F4},{topChange[i]:F7}"));
            }
        }
    }
}
