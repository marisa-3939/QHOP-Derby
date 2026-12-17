using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        void SelectPath(int id)
        {
            var r = race.Results[id];
            var horse = horses[id];
            int target = traffic.Target(id) + 1;
            if (target != 0 && target != avoiding[id])
                Record("Avoid", id, target);
            avoiding[id] = target;
            float lane = traffic.Lane(id);
            horse.GuidanceOffset = Lerp(lane, course.Guide(r.routeS, lane, r.lateralError), setup.guide);
        }

        readonly List<(float s, float x, float width, bool high)> roots = new();
        readonly float[] aim = new float[HorseCount], lift = new float[HorseCount];
        void Steer(int id)
        {
            var h = horses[id];
            var r = race.Results[id];
            float target = 0;
            lift[id] = 0;
            foreach (var b in roots)
            {
                float z = b.s - r.routeS, dx = r.lateralError - b.x;
                if (z < -1.5f || z > 16)
                    continue;
                if (!b.high)
                {
                    if (Mathf.Abs(dx) < b.width * .5f + .3f && z < 2.1f && z > -.8f)
                        lift[id] = 1;
                }
                else if (setup.pilot && Mathf.Abs(dx) < b.width * .5f + 1.5f)
                {
                    float dir = Mathf.Abs(aim[id]) > .35f ? Mathf.Sign(aim[id]) : (dx >= 0 ? 1 : -1);
                    float gap = b.width * .5f + 1.25f - dir * dx;
                    target = dir * Mathf.Clamp(gap * 1.5f, 0, 5);
                }
            }

            aim[id] = Mathf.MoveTowards(aim[id], target, .16f);
            if (aim[id] != 0)
                h.GuidanceOffset = Mathf.Clamp(r.lateralError + aim[id], -10, 10);
            if (W(14) > 0 && tick > 0 && aim[id] == 0)
                h.GuidanceOffset = Mathf.Clamp(Mathf.Lerp(h.GuidanceOffset, r.lateralError, W(14)), -9.5f, 9.5f);
            if (W(16) > 0 && tick > 0)
            {
                float projected = r.lateralError + 1.2f * Vector3.Dot(h.Torso.linearVelocity, route.Sample(r.routeS).right);
                float inset = Mathf.Clamp((Mathf.Abs(projected) - 7.2f) * W(16), 0, 5f);
                if (inset > 0)
                    h.GuidanceOffset = projected > 0 ? Mathf.Min(h.GuidanceOffset, 7.2f - inset) : Mathf.Max(h.GuidanceOffset, -7.2f + inset);
            }
        }

        void AdjustLine(int id)
        {
            var h = horses[id];
            var r = race.Results[id];
            if (entrants[id].nearTime > 0 && tick > 0 && aim[id] == 0)
                h.GuidanceOffset = Clamp(h.GuidanceOffset, r.lateralError - entrants[id].nearTime, r.lateralError + entrants[id].nearTime);
        }

        // Time-to-wall and usable lateral space, in course metres. Reservations
        // are soft costs, not exclusive channels or speed commands.
        [Serializable]
        internal sealed class PilotSettings
        {
            public float predict, minimum, margin, allow, forward, drift, crowd, coast, guide, gain, contact, cruise, smooth;
            public float edge, brake, hold, intercept, diff, ankle, power, curve, home, offset;
        }

        readonly float[] gateSide = new float[HorseCount], gateStation = new float[HorseCount], planX = new float[HorseCount], planSpeed = new float[HorseCount], cue = new float[HorseCount], idle = new float[HorseCount];
        void PlanPass(int id)
        {
            var p = entrants[id].pilot;
            if (p == null || p.predict <= 0 || tick < 5)
                return;
            var h = horses[id];
            var r = race.Results[id];
            var dir = route.Sample(r.routeS);
            float x = r.lateralError, v = Clamp(rate[id], 2.25f, 9f);
            float vx = planSpeed[id] = Lerp(planSpeed[id], Vector3.Dot(h.Torso.linearVelocity, dir.right), .23f);
            float intent = Vector3.Dot(h.Torso.rotation * Vector3.forward, dir.right);
            float current = h.GuidanceOffset;
            if (h.AwaitingRecoveryAction)
            {
                gateStation[id] = 0;
                planSpeed[id] = 0;
                cue[id] = 0;
            }

            idle[id] = rate[id] < .55f ? idle[id] + .05f : 0;
            float sideDrive = 0;
            float horizon = Min(38f, p.minimum + p.predict * v);
            bool around = false;
            if (setup.pilot)
                foreach (var b in roots)
                {
                    float z = b.s - r.routeS;
                    if (!b.high || z < -2.5f || z > horizon && gateStation[id] != b.s)
                        continue;
                    float dt = Max(.5f, z / v);
                    float gap = b.width * .5f + p.margin;
                    float predicted = x + Clamp(vx, -2.2f, 2.2f) * Min(dt, p.drift) + intent * p.forward;
                    float desired = Clamp(traffic.Home(id) + traffic.Offset(id), -8f, 8f);
                    float crossing = Lerp(predicted, desired, Clamp01((dt - 1.2f) * p.coast));
                    bool urgent = Abs(crossing - b.x) < gap + .2f || Abs(predicted - b.x) < gap || (predicted - b.x) * (x - b.x) <= 0 || Abs(x - b.x) < gap + .15f;
                    if (gateStation[id] != b.s && !urgent)
                        continue;
                    if (gateStation[id] != b.s || idle[id] > 1.4f)
                    {
                        float Cost(int side)
                        {
                            float tx = b.x + side * gap;
                            float c = Abs(tx - predicted) + .28f * Abs(tx - desired) + Max(0, Abs(tx) - 8.25f) * 2.4f;
                            if ((tx - x) * side < 0)
                                c *= .42f;
                            for (int j = 0; j < HorseCount; j++)
                                if (j != id)
                                {
                                    var other = race.Results[j];
                                    if (other.finished || other.dnf || Abs(r.routeS - other.routeS) > 6)
                                        continue;
                                    c += p.crowd * Clamp01(1 - Abs(other.lateralError - tx) / 2.45f);
                                }

                            return c;
                        }

                        gateSide[id] = Cost(1) <= Cost(-1) ? 1 : -1;
                        gateStation[id] = b.s;
                        planX[id] = x;
                        idle[id] = 0;
                    }

                    if ((x - b.x) * gateSide[id] < -gap)
                        gateSide[id] = -gateSide[id];
                    if (setup.inside)
                        gateSide[id] = -Sign(b.x);
                    float sign = gateSide[id];
                    float goal = b.x + sign * gap;
                    float error = sign * (goal - x);
                    float desiredV = sign * Clamp((error + p.offset) / Max(.9f, p.intercept * dt), -.25f, p.allow);
                    if (error < -.55f && sign * vx > 0)
                        desiredV = 0;
                    float drive = Clamp(vx - desiredV + intent * p.curve, -2.2f, 2.2f);
                    float blend = Clamp01((horizon - z + 1.2f) / 3f) * Clamp01((z + 2.5f) / 1.5f);
                    float wish = Clamp(x + p.guide * (desiredV - .4f * vx), -9.1f, 9.1f);
                    planX[id] = MoveTowards(planX[id], wish, p.smooth);
                    h.GuidanceOffset = Lerp(current, planX[id], blend);
                    sideDrive = p.gain * drive * blend;
                    around = true;
                    break;
                }

            if (!around)
                gateStation[id] = 0;
            float risk = 0;
            if (p.edge > 0)
            {
                float projected = x + .8f * vx + vx * Abs(vx) * p.brake + intent * 1.4f;
                float sign = Sign(projected);
                risk = Clamp01((Abs(projected) - p.edge) / 2.6f) * SmoothStep(0, 1, InverseLerp(380, 625, tick));
                float edgeV = sign * (-.48f - .28f * Clamp01(Abs(x) - 9.1f));
                float correction = Clamp(p.hold * (vx - edgeV) + p.home * sign, -.54f, .54f);
                sideDrive = Lerp(sideDrive, correction, risk);
                float inward = Clamp(x - sign * (1.85f + Max(0, vx * sign) * 1.2f), -8.8f, 8.8f);
                h.GuidanceOffset = Lerp(h.GuidanceOffset, inward, risk);
            }

            cue[id] = MoveTowards(cue[id], Clamp(sideDrive, -.52f, .52f), .085f);
        }

        void FollowPass(int id, HorseAction cmd)
        {
            var p = entrants[id].pilot;
            if (p == null || p.predict <= 0)
                return;
            var h = horses[id];
            float rate = Clamp(cue[id] + passingCorrection[id], -.52f, .52f) * ReturnGain(id) * (stamina[id].Sprinting ? 1 : p.cruise);
            if (Abs(rate) < 1e-5f)
                return;
            var a = cmd.values;
            for (int i = 0; i < 4; i++)
            {
                int j = 4 * i;
                float s = i % 2 == 0 ? -1 : 1;
                float gain = h.HoofContact[i] ? p.contact : 1;
                a[j + 1] = Z(a[j + 1] + rate * gain * (i < 2 ? 1 + p.diff : 1 - p.diff));
                a[j + 3] = Z(a[j + 3] + rate * gain * s * p.ankle);
                for (int k = 16 + 3 * i; k < 19 + 3 * i; k++)
                    a[k] = Z(a[k] + rate * s * p.power);
            }
        }

        [Serializable]
        internal sealed class Chase
        {
            public float start, reach, closing, horizon, width, turn, gain, blend, persist, bias, crowd, limit;
            public bool fastOnly;
        }

        readonly int[] mark = new int[HorseCount];
        readonly float[] passingCorrection = new float[HorseCount];
        readonly float[] commitment = new float[HorseCount], passingSide = new float[HorseCount], passOffset = new float[HorseCount];
        // Plan a pass only when closing on a live runner. Another horse can
        // contest the same space. Neither side can request a speed restriction.
        void FollowThrough(int id)
        {
            var p = setup.chase;
            if (p == null || p.horizon <= 0)
                return;
            passingCorrection[id] = 0;
            var a = race.Results[id];
            var h = horses[id];
            float x = a.lateralError, v = rate[id], dx = planSpeed[id];
            if (h.Condition != HorseCondition.Standing || h.AwaitingRecoveryAction || race.Elapsed < p.start || v < 2.65f || Abs(x) > p.limit || p.fastOnly && !stamina[id].Sprinting)
            {
                mark[id] = 0;
                commitment[id] = passOffset[id] = 0;
                return;
            }

            // Keep a previous pass through brief differences in stride speed,
            // unless we are past it or the leader has left that space.
            int old = mark[id] - 1, foe = -1;
            float best = 100;
            commitment[id] = Max(0, commitment[id] - .05f);
            for (int j = 0; j < HorseCount; j++)
            {
                var b = race.Results[j];
                if (j == id || b.finished || b.dnf || horses[j].Condition != HorseCondition.Standing)
                    continue;
                float gap = b.routeS - a.routeS, side = b.lateralError - x, closing = v - rate[j];
                if (j == old && commitment[id] > 0 && gap >= -1.35f && gap < p.reach && Abs(side) < 2.55f)
                {
                    foe = j;
                    break;
                }

                if (gap < .45f || gap > p.reach || closing < p.closing || Abs(side) > 2.48f)
                    continue;
                float arrival = Max(0, gap - 2.1f) / Max(.15f, closing);
                if (arrival > p.horizon)
                    continue;
                float drift = side + Clamp(planSpeed[j] - dx, -1.75f, 1.75f) * Min(arrival, 1.15f);
                if (Abs(drift) > p.width)
                    continue;
                float eta = arrival + .18f * Abs(drift) + .035f * gap;
                if (eta < best)
                {
                    best = eta;
                    foe = j;
                }
            }

            if (foe < 0)
            {
                mark[id] = 0;
                passOffset[id] = MoveTowards(passOffset[id], 0, .13f);
                return;
            }

            var b0 = race.Results[foe];
            float center = b0.lateralError + Clamp(.62f * planSpeed[foe], -1.06f, 1.06f);
            float goalLo = -8.15f, goalHi = 8.15f;
            // Going around a tall barrier and staying on the course take
            // precedence over catch-up. There is no reservation of the opening.
            foreach (var b in course.items)
            {
                if (!b.High)
                    continue;
                float distance = b.station - a.routeS;
                if (distance > 25)
                    break;
                if (distance < -3)
                    continue;
                if (b.Side > 0)
                    goalHi = Min(goalHi, 4.38f);
                else
                    goalLo = Max(goalLo, -4.38f);
            }

            float Price(float side)
            {
                float goal = center + side * p.turn;
                float cost = 3.8f * Abs(goal - Clamp(goal, goalLo, goalHi));
                cost += Abs(goal - x - dx * .78f) + p.bias * Abs(goal - h.GuidanceOffset);
                for (int k = 0; k < HorseCount; k++)
                {
                    var c = race.Results[k];
                    if (k == foe || k == id || c.finished || c.dnf || horses[k].Condition != HorseCondition.Standing)
                        continue;
                    float gap = c.routeS - a.routeS + .8f * (rate[k] - v);
                    cost += p.crowd * Clamp01(1 - Abs(gap) / 3.4f) * Max(0, 1.72f - Abs(c.lateralError + .7f * planSpeed[k] - goal));
                }

                return cost;
            }

            if (foe != old)
            {
                passingSide[id] = Price(-1) <= Price(1) ? -1 : 1;
                Record("GoBy", id, (foe + 1) * passingSide[id]);
                mark[id] = foe + 1;
                passOffset[id] = 0;
            }

            if (b0.routeS - a.routeS > .38f && v - rate[foe] >= p.closing)
                commitment[id] = p.persist;
            float target = Clamp(center + p.turn * passingSide[id], goalLo, goalHi);
            float error = Clamp(target - x, -2.85f, 2.85f);
            // Avoid dragging a passing horse back toward a leader that is
            // moving out of the way.
            if (error * passingSide[id] <= 0)
                return;
            float steer = passOffset[id] = MoveTowards(passOffset[id], error, .12f);
            float pressure = SmoothStep(0, 1, InverseLerp(p.limit, p.limit - 1.28f, Abs(x)));
            float push = Clamp(x + 1.4f * steer - .45f * dx, goalLo, goalHi);
            h.GuidanceOffset = Lerp(h.GuidanceOffset, push, pressure * p.blend);
            float correction = p.gain * Clamp(dx - .82f * steer, -1.65f, 1.65f) * pressure;
            passingCorrection[id] = correction;
        }
    }
}
