using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        void ApplySteps(int id, HorseAction a)
        {
            var d = entrants[id].step;
            if (d == null || d.Length < 12)
                return;
            var h = horses[id];
            var r = race.Results[id];
            if (h.Condition != HorseCondition.Standing)
                return;
            foreach (var b in roots)
            {
                float ds = b.s - r.routeS;
                if (b.high || ds > 5.5f || ds < -3f || Abs(r.lateralError - b.x) > b.width * .5f + .4f)
                    continue;
                var axes = route.Sample(b.s);
                var v = a.values;
                for (int leg = 0; leg < 4; leg++)
                {
                    var foot = h.bodies[6 + leg * 4];
                    bool fore = leg < 2;
                    float move = Vector3.Dot(foot.linearVelocity, axes.tangent);
                    float relative = Vector3.Dot(axes.position - foot.position, axes.tangent);
                    float lean = setup.skew * (Vector3.Dot(foot.position - axes.position, axes.right) - b.x);
                    relative += lean;
                    float center = ds + lean - (fore ? .75f : -.75f);
                    float pred = Lerp(center - d[6] * r.routeSpeed, relative - d[6] * Clamp(move, 0f, 12f), d[8]);
                    float overlap = Clamp01((d[7] + .15f - Abs(pred)) / .3f);
                    float val = overlap * (h.HoofContact[leg] ? d[9] : 1);
                    int j = leg * 4;
                    v[j + 2] = Z(v[j + 2] + val * d[fore ? 0 : 1]);
                    v[j + 3] = Z(v[j + 3] + val * d[fore ? 2 : 3]);
                    v[j] = Z(v[j] + val * d[fore ? 4 : 5]);
                    for (int k = 16 + leg * 3; k < 19 + leg * 3; k++)
                        v[k] = Z(v[k] + overlap * d[fore ? 10 : 11]);
                }

                break;
            }
        }

        [Serializable]
        internal sealed class Crossing
        {
            public bool enabled;
            public float first, trailing, early, late, front, rear, width, over, side;
            public float tip, ankle, knee, reach, tuck, slide, loaded;
            public float arm, back, takeoff, timing, brace, thrust, soften;
            public float roll, lean, power, extend, push, stepOut, rollBias, forecast;
            public float slow, smooth, look, recover;
        }

        // A continuous approach/plant/release response to a visible low rise.
        // All changes are bounded motor targets. Position, velocity, stamina,
        // contacts and the time step are read-only here.
        readonly float[] crossingFilter = new float[HorseCount], crossingPitch = new float[HorseCount];
        void CrossingAction(int id, HorseAction cmd, Crossing p)
        {
            if (p == null || !p.enabled)
                return;
            var h = horses[id];
            var r = race.Results[id];
            if (h.Condition == HorseCondition.Standing)
                foreach (var b in roots)
                {
                    float distance = b.s - r.routeS + setup.skew * (r.lateralError - b.x);
                    if (b.high || distance > 5.5f || distance < -4.4f || Abs(r.lateralError - b.x) > b.width * .5f + .55f)
                        continue;
                    var axis = route.Sample(b.s);
                    float speed = Clamp(rate[id], 2.45f, 8);
                    float t = distance / speed;
                    float gain = SmoothStep(0, 1, Clamp01((5.5f - distance) * 1.6f)) * SmoothStep(0, 1, Clamp01((distance + 4.4f) * 1.3f));
                    gain *= Lerp(p.slow, 1, InverseLerp(3.3f, 5.25f, speed));
                    float dh = stepHeights[b.s];
                    var down = h.LocalDirection(Vector3.down);
                    var v = h.LocalDirection(h.Torso.angularVelocity);
                    var tangent = h.LocalDirection(axis.tangent);
                    float tilt = Z((down.z + .02f + p.forecast * v.x) * 6);
                    float pitch = crossingPitch[id] = Lerp(tilt, crossingPitch[id], p.smooth);
                    float roll = crossingFilter[id] = Lerp(Z((down.x + p.rollBias - p.look * v.z) * 5), crossingFilter[id], p.smooth);
                    float prepare = SmoothStep(0, 1, 1 - Clamp01(Abs(t - p.timing) / Max(.08f, p.takeoff)));
                    float land = SmoothStep(0, 1, InverseLerp(.36f, .08f, t)) * SmoothStep(0, 1, InverseLerp(-.71f, -.38f, t));
                    float behind = Clamp01(1 - Abs(t + .14f) / .39f);
                    var a = cmd.values;
                    for (int i = 0; i < 4; i++)
                    {
                        var leg = h.bodies[i * 4 + 6];
                        var delta = axis.position - leg.position;
                        if (Abs(Vector3.Dot(-delta, axis.right) - b.x) > b.width * .5f + .30f)
                            continue;
                        int j = i * 4;
                        bool fore = i < 2;
                        float side = i % 2 == 0 ? -1 : 1, sign = fore ? 1 : -1;
                        float s = Vector3.Dot(delta, axis.tangent) + setup.skew * (Vector3.Dot(-delta, axis.right) - b.x);
                        float footV = Clamp(Vector3.Dot(leg.linearVelocity, axis.tangent), -.6f, 15f);
                        float clearance = -delta.y - .097f;
                        float vy = Clamp(leg.linearVelocity.y, -2, 2);
                        float horizon = fore ? p.first : p.trailing;
                        // Forecast swing from both instantaneous motion and the
                        // measured typical longitudinal foot placement under load.
                        float projected = Lerp(s - footV * horizon, distance - (fore ? 1.03f : -.49f) - speed * horizon, p.over);
                        float w = SmoothStep(0, 1, InverseLerp(p.width + .28f, p.width - .14f, Abs(projected)));
                        float low = Clamp01((dh + .055f - clearance - vy * .06f) / Max(.05f, dh));
                        float support = h.HoofContact[i] ? Lerp(.55f, 1, Clamp01(h.Contacts.Load[i] * 1.1f)) : 0;
                        float landing = Max(support, Clamp01((.11f - clearance - .082f * vy) / .12f) * .7f);
                        float at = Clamp01(1 - Abs(s - .27f) / .54f);
                        float toe = w * Lerp(1, low, p.early) * Lerp(1, p.loaded, support) + p.late * at * low;
                        float reaction = (land * pitch + p.tip * behind) * sign;
                        float raise = (fore ? p.front : p.rear) * toe;
                        float thrust = prepare * (fore ? p.arm : p.back) * support;
                        float defend = landing * (p.brace * reaction + p.lean * side * roll * land);
                        float fallAway = (fore ? 0 : p.tuck) * behind * Clamp01(pitch + .4f);
                        float dz = toe * p.reach + landing * p.push * land * pitch + (fore ? p.extend : -p.slide) * behind;
                        SolveHeight(id, cmd, i, -down, tangent, gain * Clamp(raise - thrust - defend + fallAway, -.14f, .17f), gain * Clamp(dz, -.12f, .14f), .0045f, 13);
                        float press = p.thrust * support * prepare - p.soften * toe + p.power * reaction * landing;
                        a[j] = Z(a[j] + gain * p.recover * pitch * land);
                        a[j + 1] = Z(a[j + 1] + gain * (p.roll * roll * land + p.stepOut * side * behind + p.side * side * toe));
                        a[j + 2] = Z(a[j + 2] + gain * p.knee * toe);
                        a[j + 3] = Z(a[j + 3] + gain * p.ankle * toe);
                        for (int k = 16 + 3 * i; k < 19 + 3 * i; k++)
                            a[k] = Z(a[k] + gain * press);
                    }

                    return;
                }

            crossingFilter[id] = crossingPitch[id] = 0;
        }

        // This policy is only armed by an actual recovery on top of a root.
        // The actor owns the recovery point, energy, pose and reaction time.
        [Serializable]
        internal sealed class Departure
        {
            public float duration, ahead, behind, steer, damp, center;
            public float hold, delay, offset, frequency, stride, radius, lead;
            public float front, height, knee, ankle, draw, push, widening, brace;
            public float roll, pitch, load, force, swing, rear, cadence;
            public bool separate;
        }

        readonly bool[] freeing = new bool[HorseCount];
        readonly float[] embeddedRoot = new float[HorseCount], releaseOffset = new float[HorseCount];
        void OnRootRestart(int id)
        {
            freeing[id] = false;
            var p = entrants[id].departure;
            if (p == null || p.duration <= 0 || !setup.pilot)
                return;
            var h = horses[id];
            var r = race.Results[id];
            foreach (var b in roots)
            {
                if (b.high)
                    continue;
                float ds = b.s - r.routeS;
                if (ds < -p.behind || ds > p.ahead)
                    continue;
                var axes = route.Sample(b.s);
                if (Abs(Vector3.Dot(h.Torso.position - axes.position, axes.right) - b.x) > b.width * .5f + .30f)
                    continue;
                freeing[id] = true;
                embeddedRoot[id] = b.s;
                releaseOffset[id] = ds;
                if (events != null)
                    Record("RootRestart", id, ds);
                break;
            }
        }

        float ReleaseWeight(int id)
        {
            if (!freeing[id])
                return 0;
            var p = entrants[id].departure;
            float age = horses[id].ControlAge, d = race.Results[id].routeS - embeddedRoot[id];
            if (age >= p.duration || d > 2.3f || d < -1.9f || stamina[id].Sprinting)
            {
                freeing[id] = false;
                return 0;
            }

            return InverseLerp(p.duration, p.duration - .43f, age) * InverseLerp(2.3f, 1.58f, d);
        }

        void StartLine(int id)
        {
            float gain = ReleaseWeight(id);
            if (gain <= 0)
                return;
            var p = entrants[id].departure;
            var h = horses[id];
            var r = race.Results[id];
            var a = route.Sample(r.routeS);
            float vx = Vector3.Dot(h.Torso.linearVelocity, a.right);
            float wish = r.lateralError + Clamp(p.center * (traffic.Home(id) - r.lateralError) - p.damp * vx, -.8f, .8f);
            h.GuidanceOffset = Lerp(h.GuidanceOffset, wish, p.steer * gain);
        }

        void Unhook(int id, HorseAction cmd)
        {
            float g = ReleaseWeight(id);
            if (g <= 0)
                return;
            var p = entrants[id].departure;
            var h = horses[id];
            var r = race.Results[id];
            float age = h.ControlAge;
            var axes = route.Sample(embeddedRoot[id]);
            var down = h.LocalDirection(Vector3.down);
            var forward = h.LocalDirection(axes.tangent);
            var angular = h.LocalDirection(h.Torso.angularVelocity);
            float tilt = Clamp((down.z + angular.x * .095f) * 6, -1, 1);
            float roll = Clamp((down.x - angular.z * .095f) * 5, -1, 1);
            float start = SmoothStep(0, 1, InverseLerp(p.delay, p.delay + .14f, age));
            float theta = 2 * PI * (p.offset + p.frequency * age + p.cadence * releaseOffset[id]);
            for (int leg = 0; leg < 4; leg++)
            {
                bool fore = leg < 2;
                float side = leg % 2 == 0 ? -1 : 1;
                int j = 4 * leg;
                var foot = h.bodies[6 + 4 * leg];
                Vector3 dp = axes.position - foot.position;
                float z = Vector3.Dot(dp, axes.tangent);
                float v = Clamp(Vector3.Dot(foot.linearVelocity, axes.tangent), -3, 6);
                float near = InverseLerp(p.radius + .3f, p.radius - .13f, Abs(z - p.lead * v - .12f));
                float planted = h.HoofContact[leg] ? 1 : 0;
                float arc = .5f + .5f * Cos(theta + (leg % 2 == 0 ? PI : 0) + (fore ? p.stride : 0));
                float step = Lerp(1, arc, p.swing) * start * near * Lerp(1, p.hold, planted);
                float pull = planted * (1 - arc * .85f);
                float clear = Clamp01((dp.y + .18f + stepHeights[embeddedRoot[id]] - foot.linearVelocity.y * .06f) / .15f);
                float lift = (fore ? p.front : p.height) * step * Lerp(1, clear, .66f);
                float y = lift - p.brace * pull - (p.roll * roll * side + (fore ? 1 : -1) * p.pitch * tilt) * planted;
                float dz = p.draw * step - (fore ? p.push : p.rear) * pull;
                SolveHeight(id, cmd, leg, -down, forward, g * Clamp(y, -.16f, .20f), g * Clamp(dz, -.17f, .18f), .004f, 18);
                var a = cmd.values;
                a[j + 1] = Z(a[j + 1] + g * side * p.widening);
                if (!fore)
                {
                    a[j + 2] = Z(a[j + 2] + g * p.knee * step);
                    a[j + 3] = Z(a[j + 3] + g * p.ankle * step);
                }

                for (int k = 16 + 3 * leg; k < 19 + 3 * leg; k++)
                    a[k] = Z(a[k] + g * (p.load * pull + p.force * step));
            }
        }
    }
}
