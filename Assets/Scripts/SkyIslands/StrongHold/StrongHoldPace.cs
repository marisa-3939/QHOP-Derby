using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        readonly float[,] speeds = new float[HorseCount, 20];
        readonly float[] rate = new float[HorseCount];
        void SpeedSample(int id)
        {
            float v = horses[id].RouteSpeed;
            int k = tick / 5 % 20;
            rate[id] += (v - speeds[id, k]) * .05f;
            speeds[id, k] = v;
        }

        bool Eligible(int id)
        {
            var h = horses[id];
            return Live && sprintPolicy != null && h.Condition == HorseCondition.Standing && stamina[id].Ready &&
                rate[id] >= entrants[id].slowGate && h.RouteSpeed >= Max(.15f, entrants[id].gateLow);
        }

        float CadenceDelta(int id)
        {
            var h = horses[id];
            var budget = stamina[id];
            var down = h.LocalDirection(Vector3.down);
            float v = rate[id];
            float risk = Clamp01((Max(Abs(down.x), Abs(down.z)) - .12f) * 4);
            float vGain = entrants[id].velocityHz * Clamp((v - 5.8f) / 2, -1, 1) * budget.ShiftBlend;
            return Lerp(entrants[id].hz0, entrants[id].hz1, budget.ShiftBlend) + vGain + entrants[id].safetyHz * risk;
        }

        // Motor commands in the first few seconds after a confirmed sprint.
        // No changes to the physical time step, budget, scoring or actual velocity.
        [Serializable]
        internal sealed class Acceleration
        {
            public float[] gains;
        }

        float RequestedPace(int id, float start, float target)
        {
            float age = stamina[id].SprintAge;
            float duration = Clamp(5f - BGain(0), 2f, 6.9f);
            float f = SmoothStep(0, 1, Clamp01(age / duration));
            float toe = SmoothStep(0, 1, InverseLerp(0, .24f, age)) * SmoothStep(0, 1, InverseLerp(2.0f, .5f, age));
            return Clamp(Lerp(start, target, f) + BGain(1) * toe, 1, target);
        }

        float InitialCadence(int id)
        {
            float age = stamina[id].SprintAge;
            float scale = SmoothStep(0, 1, InverseLerp(4.5f, 2.2f, age));
            return Lerp(BGain(2), BGain(3), SmoothStep(0, 1, Clamp01(age * .52f))) * scale;
        }

        void Accelerate(int id, HorseAction cmd)
        {
            if (!stamina[id].Sprinting || stamina[id].SprintAge > 4.6f)
                return;
            var h = horses[id];
            if (h.Condition != HorseCondition.Standing)
                return;
            float age = stamina[id].SprintAge;
            float gain = SmoothStep(0, 1, InverseLerp(.0f, .22f, age)) * SmoothStep(0, 1, InverseLerp(4.6f, 3.2f, age));
            var down = h.LocalDirection(Vector3.down);
            var w = h.LocalDirection(h.Torso.angularVelocity);
            float pitch = Clamp((down.z + .02f + .09f * w.x) * 7, -1, 1);
            float lean = Clamp((down.x + .06f - .1f * w.z) * 6, -1, 1);
            var v = cmd.values;
            for (int l = 0; l < 4; l++)
            {
                int j = 4 * l;
                float side = l % 2 == 0 ? -1 : 1, fore = l < 2 ? 1 : -1, load = h.HoofContact[l] ? 1 : 0;
                float step = BGain(4) * (v[j] + .02f) + BGain(5) * (load - .34f) + BGain(6) * fore * pitch;
                float knee = BGain(7) * (1 - load) + BGain(8) * load;
                float pressure = BGain(9) + fore * BGain(10);
                v[j] = Z(v[j] + gain * step);
                v[j + 1] = Z(v[j + 1] + gain * BGain(11) * lean * (1 - .48f * load));
                v[j + 2] = Z(v[j + 2] + gain * knee);
                v[j + 3] = Z(v[j + 3] + gain * (.42f * knee + .12f * side * lean * step));
                for (int k = 16 + 3 * l; k < 19 + 3 * l; k++)
                    v[k] = Z(v[k] + gain * pressure);
            }
        }

        float BGain(int index) => setup.burst.gains[index];
        [Serializable]
        internal sealed class RiseDrive
        {
            public float[] taps;
            public float span, ramp;
        }

        void FirstSteps(int id, HorseAction cmd)
        {
            var m = setup.rise;
            if (m == null || m.span <= 0 || recoveries[id] <= 0 || stamina[id].Sprinting)
                return;
            var h = horses[id];
            float age = h.ControlAge;
            if (h.Condition != HorseCondition.Standing || age > m.span)
                return;
            float A(int i) => m.taps[i];
            float fade = SmoothStep(0, 1, InverseLerp(0, m.ramp, age)) * SmoothStep(0, 1, InverseLerp(m.span, m.span - .5f, age));
            var d = h.LocalDirection(Vector3.down);
            var w = h.LocalDirection(h.Torso.angularVelocity);
            float lean = Z((d.x + .055f - .083f * w.z) * 6);
            float pitch = Z((d.z + .02f + .103f * w.x) * 7);
            var v = cmd.values;
            for (int l = 0; l < 4; l++)
            {
                int k = l * 4;
                float sign = l % 2 == 0 ? -1 : 1;
                bool fore = l < 2;
                float loaded = h.HoofContact[l] ? 1f : 0;
                float active = 1f - loaded, axle = fore ? 1f : -1f;
                float speed = v[k];
                float urge = A(fore ? 0 : 1) + speed * A(2) + loaded * A(3) + A(4) * pitch;
                float fold = A(fore ? 5 : 6) * active + A(7) * loaded + A(8) * pitch * axle;
                float pressure = A(fore ? 9 : 10) + A(11) * (loaded - .4f);
                v[k] = Z(v[k] + fade * urge);
                v[k + 1] = Z(v[k + 1] + fade * (sign * A(12) + lean * A(13)) * (1 - .5f * loaded));
                v[k + 2] = Z(v[k + 2] + fade * fold);
                v[k + 3] = Z(v[k + 3] + fade * .39f * fold);
                for (int j = 16 + l * 3; j < 19 + l * 3; j++)
                    v[j] = Z(v[j] + fade * pressure);
            }
        }
    }
}
