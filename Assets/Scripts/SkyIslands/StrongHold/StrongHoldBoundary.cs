using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        [Serializable]
        internal sealed class ReturnFromEdge
        {
            public float threshold, start, minDrift, horizon, hold, gain, fade, steer, limit;
            public float fore, hind, lower, load, stride, power, ankle, press, servo;
            public float[] matrix;
        }

        readonly float[,] lastX = new float[HorseCount, 5];
        readonly int[,] lastXTick = new int[HorseCount, 5];
        readonly float[] inwardSide = new float[HorseCount], returnTime = new float[HorseCount], alertness = new float[HorseCount];
        void CheckDrift(int id)
        {
            var g = entrants[id].rim;
            if (g == null || g.threshold <= 0)
                return;
            var h = horses[id];
            var r = race.Results[id];
            int slot = tick / 5 % 5;
            float x = r.lateralError;
            float drift = 4 * (x - lastX[id, slot]);
            bool contiguous = lastXTick[id, slot] + 25 == tick;
            lastX[id, slot] = x;
            lastXTick[id, slot] = tick;
            if (tick < 600 || !contiguous || h.Condition != HorseCondition.Standing)
            {
                alertness[id] = 0;
                returnTime[id] = 0;
                return;
            }

            float sign = Sign(x), outward = sign * drift;
            if (Abs(x) >= g.start && outward >= g.minDrift && Abs(x) + g.horizon * outward > g.threshold)
            {
                if (returnTime[id] <= 0 && events != null)
                    Record("Outward", id, x);
                inwardSide[id] = sign;
                returnTime[id] = Max(.1f, g.hold);
            }

            if (returnTime[id] <= 0)
            {
                alertness[id] = 0;
                return;
            }

            float away = inwardSide[id];
            float f = Clamp01(returnTime[id] / Max(.1f, g.fade)) * Clamp01((away * drift + 1.15f) / 1.8f);
            returnTime[id] -= .05f;
            float urgency = Min(1, Abs(x) / 12 + Max(0, outward - 1) * .14f);
            float gain = away * urgency * f;
            float target = Clamp(x - away * g.limit, -8.4f, 8.4f);
            h.GuidanceOffset = Lerp(h.GuidanceOffset, target, g.steer * Abs(gain));
            alertness[id] = gain;
        }

        void ResistDrift(int id, HorseAction cmd)
        {
            var g = entrants[id].rim;
            float u = alertness[id];
            if (g == null || g.threshold <= 0 || Abs(u) < .0001f)
                return;
            var h = horses[id];
            var r = race.Results[id];
            var axis = route.Sample(r.routeS);
            var a = cmd.values;
            for (int l = 0; l < 4; l++)
            {
                float side = (l % 2 == 0 ? -1 : 1), front = l < 2 ? 1 : -1;
                int j = l * 4;
                float contact = h.HoofContact[l] ? 1 : 0;
                var foot = h.bodies[6 + 4 * l];
                var velocity = foot.linearVelocity;
                float low = Clamp((foot.position.y - axis.position.y - .23f) * 4, -2, 2);
                float closing = Clamp01(.48f - .72f * low - .79f * velocity.y * .35f) * (1 - contact);
                float sliding = Z(Vector3.Dot(velocity, axis.tangent) * .15f - .46f) * (1 - contact);
                float stance = Lerp(1, g.load, contact);
                if (g.gain != 0 && g.matrix != null && g.matrix.Length == 112)
                {
                    for (int n = 0; n < 7; n++)
                    {
                        int k = n < 4 ? j + n : 16 + l * 3 + n - 4;
                        float response = g.matrix[k * 4] + g.matrix[k * 4 + 1] * (contact - .32f) + g.matrix[k * 4 + 2] * (closing - .31f) + g.matrix[k * 4 + 3] * sliding;
                        a[k] = Z(a[k] + Amplitude(k) * u * g.gain * Clamp(response, -1.65f, 1.65f));
                    }
                }

                float weight = u * stance;
                a[j + 1] = Z(a[j + 1] + weight * (l < 2 ? g.fore : g.hind));
                a[j] = Z(a[j] + weight * side * (g.stride + front * g.lower));
                a[j + 2] = Z(a[j + 2] + weight * side * g.press);
                a[j + 3] = Z(a[j + 3] + weight * side * g.ankle);
                for (int n = 16 + 3 * l; n < 19 + 3 * l; n++)
                    a[n] = Z(a[n] + weight * side * g.power);
                if (g.servo != 0)
                    SolveHeight(id, cmd, l, h.LocalDirection(Vector3.down), h.LocalDirection(axis.tangent), 0, g.servo * side * u * (contact > .5f ? -1 : 1), .005f, 10);
            }
        }

        [Serializable]
        internal sealed class RailResponse
        {
            public float begin, limit, at, peak, window, drift, lean, close, impact, guide, turn, gain, fade, load, tilt;
        }

        readonly float[] shakenAt = new float[HorseCount], railAim = new float[HorseCount], railAction = new float[HorseCount];
        void FollowRail(int id)
        {
            var c = setup.rail;
            if (c == null || c.at <= 0)
                return;
            var h = horses[id];
            var r = race.Results[id];
            if (h.Condition != HorseCondition.Standing || race.Elapsed < c.begin)
            {
                railAim[id] = railAction[id] = 0;
                return;
            }

            var axes = route.Sample(r.routeS);
            float side = Sign(r.lateralError), x = Abs(r.lateralError);
            float vx = side * Lerp(planSpeed[id], Vector3.Dot(h.Torso.linearVelocity, axes.right), .28f);
            float outward = side * Vector3.Dot(h.Torso.rotation * Vector3.forward, axes.right);
            float other = 0;
            for (int j = 0; j < HorseCount; j++)
            {
                var a = race.Results[j];
                if (j == id || a.dnf || a.finished || horses[j].Condition != HorseCondition.Standing)
                    continue;
                float gap = x - side * a.lateralError;
                if (gap <= 0 || gap > 3.15f)
                    continue;
                float offset = a.routeS - r.routeS;
                float approach = Clamp01(.52f + .42f * (side * planSpeed[j] - vx));
                other = Max(other, Clamp01(1 - Abs(offset) / 3.6f) * Clamp01((3.15f - gap) / 1.65f) * approach);
            }

            float impact = shakenAt[id] > .001f ? Clamp01(1 - (race.Elapsed - shakenAt[id]) / c.window) : 0;
            float reach = x + c.drift * Max(-.6f, vx) + c.lean * Clamp(outward, -.5f, .7f) + c.close * other + c.impact * impact;
            float risk = SmoothStep(0, 1, InverseLerp(c.at, c.peak, reach)) * SmoothStep(0, 1, InverseLerp(c.limit - 2.1f, c.limit, x));
            risk *= SmoothStep(0, 1, InverseLerp(c.begin, c.begin + .65f, race.Elapsed));
            float wish = side * risk;
            float applied = railAim[id] = MoveTowards(railAim[id], wish, Abs(wish) > Abs(railAim[id]) ? .15f : c.fade);
            if (Abs(applied) < .001f || side * applied < 0)
            {
                railAction[id] = 0;
                return;
            }

            float limit = x - c.turn;
            float steer = Min(h.GuidanceOffset * side, limit);
            h.GuidanceOffset = Lerp(h.GuidanceOffset, steer * side, c.guide * Abs(applied));
            railAction[id] = c.gain * applied * InverseLerp(-1.7f, .7f, vx);
        }

        void ReactRail(int id, HorseAction cmd)
        {
            float amount = railAction[id];
            if (Abs(amount) < .0001f)
                return;
            var c = setup.rail;
            var h = horses[id];
            for (int leg = 0; leg < 4; leg++)
            {
                float strength = h.HoofContact[leg] ? c.load : 1;
                int j = leg * 4;
                cmd.values[j + 1] = Z(cmd.values[j + 1] + strength * amount * (leg < 2 ? 1 + c.tilt : 1 - c.tilt));
            }
        }

        readonly float[] turnAfterFall = new float[HorseCount], riskSignal = new float[HorseCount], riskDrive = new float[HorseCount], engagement = new float[HorseCount];
        readonly int[] riskTarget = new int[HorseCount], sampleRun = new int[HorseCount], lastStep = new int[HorseCount];
        readonly float[,] recentOffset = new float[HorseCount, 13], recentRate = new float[HorseCount, 13];
        readonly float[] vector = new float[31];
        Quaternion FaceGap(int id, Vector3 anchor, Quaternion facing)
        {
            // The orientation is part of the existing standing-up placement. The
            // unmodified physics query below must still accept that exact pose.
            turnAfterFall[id] = 0;
            if (setup.yawLimit <= 0)
                return facing;
            foreach (var h in course.items)
            {
                if (!h.High || Abs(h.station - race.Results[id].routeS) > 22)
                    continue;
                var axis = route.Sample(h.station);
                float ahead = Vector3.Dot(axis.position - anchor, axis.tangent);
                if (ahead < -.65f || ahead > setup.yawLead)
                    continue;
                float side = h.Side * Vector3.Dot(anchor - axis.position, axis.right);
                if (side <= Abs(h.x) - h.Radius - 1.3f)
                    continue;
                float offset = Max(0, side - setup.yawAim);
                float alpha = Atan2(offset, Max(1.8f, ahead - SkyObstacle.HighDepth - .45f)) * Rad2Deg;
                float w = SmoothStep(0, 1, InverseLerp(5.2f, 6.4f, side));
                float angle = -h.Side * Min(setup.yawLimit, alpha) * w;
                turnAfterFall[id] = angle;
                return Quaternion.AngleAxis(angle, Vector3.up) * facing;
            }

            if (setup.edgeAngle > 0)
            {
                // If the last recovery was close to the lip, face a few degrees
                // into the course. A return to a historical point uses that
                // point's actual lateral offset and still pays the full setback.
                var basis = route.Sample(redirect[id] ? trailPoint[id].s : race.Results[id].routeS);
                float x = Vector3.Dot(anchor - basis.position, basis.right);
                float u = SmoothStep(0, 1, InverseLerp(setup.edgeAt, setup.edgeAt + 1.05f, Abs(x)));
                if (u > 0)
                {
                    float angle = -Sign(x) * u * Min(30, setup.edgeAngle);
                    turnAfterFall[id] = angle;
                    return Quaternion.AngleAxis(angle, Vector3.up) * facing;
                }
            }

            return facing;
        }

        void WatchBreach(int id)
        {
            if (setup.watch == null || setup.watch.Length == 0)
                return;
            if (setup.watch.Length != 31)
                throw new InvalidOperationException("Expected 31 risk coefficients");
            var r = race.Results[id];
            var h = horses[id];
            float x = tick == 0 ? traffic.Home(id) : r.lateralError;
            int slot = (tick / 5) % 13;
            if (tick - lastStep[id] != 5 || h.Condition != HorseCondition.Standing)
                sampleRun[id] = 0;
            lastStep[id] = tick;
            recentOffset[id, slot] = x;
            recentRate[id, slot] = rate[id];
            riskSignal[id] = riskTarget[id] = 0;
            if (h.Condition != HorseCondition.Standing)
            {
                engagement[id] = riskDrive[id] = 0;
                return;
            }

            sampleRun[id]++;
            float control = 0, confidence = 0;
            for (int index = 0; index < course.items.Count; index++)
            {
                var b = course.items[index];
                if (!b.High)
                    continue;
                float z = b.station - r.routeS;
                if (z > setup.watchSpan)
                    break;
                if (z < -2.5f)
                    continue;
                float side = b.Side;
                float drift(int n) => sampleRun[id] <= n ? 0 : (x - recentOffset[id, (slot + 13 - n) % 13]) * 20f / n * side;
                int ago = Min(6, sampleRun[id] - 1);
                float acceleration = rate[id] - recentRate[id, (slot + 13 - ago) % 13];
                float inside = 0, outside = 0, sumIn = 0, sumOut = 0;
                for (int other = 0; other < HorseCount; other++)
                {
                    if (other == id || horses[other].Condition != HorseCondition.Standing)
                        continue;
                    var q = race.Results[other];
                    if (q.finished || q.dnf)
                        continue;
                    float dx = ((tick == 0 ? traffic.Home(other) : q.lateralError) - x) * side;
                    float scale = Max(0, 1 - Abs(dx) / 3.9f) * Max(0, 1 - Abs(q.routeS - r.routeS - .7f) / 4.8f);
                    if (dx < 0)
                    {
                        inside = Max(inside, scale);
                        sumIn += scale;
                    }
                    else
                    {
                        outside = Max(outside, scale);
                        sumOut += scale;
                    }
                }

                float w = Clamp((x * side - 5) * .25f, -2, 1.75f), u = (Min(z, 40) - 16) / 16;
                float v = Clamp((rate[id] - 4.5f) / 3, -1, 1.3f);
                float a = Clamp((side * traffic.Lane(id) - 5) * .25f, -2, 1.75f);
                float d = Clamp(drift(6), -2.5f, 2.5f) * .5f, f = Clamp(drift(3), -3, 3) * .5f, l = Clamp(drift(12), -2.5f, 2.5f) * .5f;
                var g = vector;
                g[0] = 1;
                g[1] = w;
                g[2] = side;
                g[3] = u;
                g[4] = v;
                g[5] = stamina[id].Sprinting ? 1 : 0;
                g[6] = id < 4 ? 1 : 0;
                g[7] = a;
                g[8] = d;
                g[9] = f;
                g[10] = l;
                g[11] = inside;
                g[12] = outside;
                g[13] = sumIn;
                g[14] = sumOut;
                g[15] = w * u;
                g[16] = w * d;
                g[17] = v * d;
                g[18] = d * u;
                g[19] = Max(0, w);
                g[20] = Max(0, d);
                g[21] = Max(0, -d);
                g[22] = w * w;
                g[23] = Max(-v, 0);
                g[24] = f - l;
                g[25] = w * a;
                g[26] = w * (f - l);
                g[27] = a * d;
                g[28] = Clamp(acceleration * .3f, -1, 1);
                g[29] = v * u;
                g[30] = side * w;
                float score = 0;
                for (int k = 0; k < 31; k++)
                    score += g[k] * setup.watch[k];
                float p = 1 / (1 + Exp(-Clamp(score, -32, 32)));
                riskSignal[id] = p;
                riskTarget[id] = index + 1;
                float ramp = SmoothStep(0, 1, InverseLerp(setup.watchSpan, setup.watchSpan - 6, z)) * SmoothStep(0, 1, InverseLerp(-2.5f, 0, z));
                confidence = SmoothStep(0, 1, InverseLerp(setup.watchOff, setup.watchFull, p)) * ramp;
                float mix = MoveTowards(engagement[id], confidence, confidence > engagement[id] ? setup.watchRamp : setup.watchRelease);
                engagement[id] = mix;
                float desire = Min(setup.watchCut, side * x - setup.watchSteer - setup.watchVel * Max(0, d));
                h.GuidanceOffset = Lerp(h.GuidanceOffset, side * Min(side * h.GuidanceOffset, desire), mix * setup.watchSharp);
                float relax = InverseLerp(-1.7f, -.1f, d * 2);
                control = side * setup.watchLimit * mix * Lerp(setup.watchEase, 1, relax);
                break;
            }

            if (riskTarget[id] == 0)
                engagement[id] = 0;
            riskDrive[id] = MoveTowards(riskDrive[id], control, Max(.01f, setup.watchKnee));
        }

        void WatchAction(int id, HorseAction cmd)
        {
            float u = riskDrive[id];
            if (Abs(u) < .00001f)
                return;
            var h = horses[id];
            for (int n = 0; n < 4; n++)
            {
                float s = n % 2 == 0 ? -1 : 1;
                float g = u * (h.HoofContact[n] ? setup.watchLoad : 1);
                int j = n * 4;
                cmd.values[j + 1] = Z(cmd.values[j + 1] + g * (n < 2 ? 1 + setup.watchSplit : 1 - setup.watchSplit));
                cmd.values[j + 3] = Z(cmd.values[j + 3] + g * s * setup.watchToe);
                if (setup.watchPower != 0)
                    for (int k = 16 + n * 3; k < 19 + n * 3; k++)
                        cmd.values[k] = Z(cmd.values[k] + g * s * setup.watchPower);
            }
        }
    }
}
