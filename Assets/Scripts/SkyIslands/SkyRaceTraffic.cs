using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace QHop.Sky
{
    // A passing hint for the race, never a speed cap or a displacement of the body.
    // Track offsets and speeds are in physical metres, before the broadcast scale.
    internal sealed class SkyRaceTraffic
    {
        const float Horizon = 1.25f;
        const float PassShift = .85f;
        const float SprintShift = .52f;
        const float SideHold = .30f;
        readonly bool raw, predict;
        static readonly float[] empty = new float[HorseRaceObservation.Opponent * HorseRaceObservation.Opponents];
        readonly Runner[] pack;

        struct Runner
        {
            public float home, s, x, speed, drift, bias, hold, target;
            public int yieldingTo;
            public int blocker;
            public float blockedTime, blockedStation, bypass;
            public bool retired, standing, fallen;
        }

        public SkyRaceTraffic(int count)
        {
            // Only the sky race opts into this. The training observation contract stays intact.
            string mode = HorseExperimentSettings.Text("sky-traffic", "predict");
            raw = mode == "raw";
            predict = mode == "predict";
            if (!predict && !raw && mode != "blind")
                throw new ArgumentException("Expected --qhop-sky-traffic=predict, raw or blind");
            pack = new Runner[count];
        }

        public void Register(HorseActor horse)
        {
            horse.Lidar.IgnoreHorses = !raw;
            pack[horse.Id] = new Runner { home = horse.GuidanceOffset, yieldingTo = -1, blocker = -1 };
        }

        // Do not count a blocked pass or an inward correction as a new avoidance.
        public int Target(int id) => pack[id].bias * pack[id].target > 0f ? pack[id].yieldingTo : -1;
        public float Home(int id) => pack[id].home;
        public float Offset(int id) => pack[id].bias;
        public float Lane(int id) => pack[id].home + pack[id].bias;

        // Do not present horses as static obstacles to the gait policies. They still
        // receive terrain, other LiDAR returns and the same-sized observation history.
        public float[] Features(HorseActor horse, IReadOnlyList<HorseActor> horses, HorseRaceSession race)
        {
            if (!raw) return empty;
            var nearest = horses.Where(x => x != horse && !x.PassiveFall && (x.Torso.position-horse.Torso.position).sqrMagnitude < 64f)
                .OrderBy(x => (x.Torso.position-horse.Torso.position).sqrMagnitude).ToArray();
            return HorseRaceObservation.OpponentData(horse,nearest,race.Results);
        }

        // Same snapshot for all runners. Filter hoof-strike velocity spikes before extrapolating.
        public void Update(IReadOnlyList<HorseActor> horses, HorseRaceSession race, float dt)
        {
            if (!predict || race.Elapsed <= 0f) return;
            float mix = 1f - Mathf.Exp(-dt / .18f);
            for (int i = 0; i < pack.Length; i++)
            {
                ref var a = ref pack[i];
                var r = race.Results[i];
                a.retired = r.finished || r.dnf;
                if (a.retired) continue;
                var horse = horses[i];
                a.fallen = horse.PassiveFall;
                a.s = r.routeS;
                a.x = r.lateralError;
                a.standing = horse.Condition == HorseCondition.Standing;
                var right = race.Route.Sample(a.s).right;
                a.speed = a.standing ? Mathf.Lerp(a.speed, r.routeSpeed, mix) : 0f;
                a.drift = a.standing ? Mathf.Lerp(a.drift, Vector3.Dot(horse.Torso.linearVelocity,right),mix) : 0f;
            }

            float edge = race.Route.HalfWidth - 2.15f;
            for (int i = 0; i < pack.Length; i++)
            {
                if (pack[i].retired) continue;
                Advance(i, edge, horses[i].Locomotion.RacingSprint, dt);
            }
        }

        void Advance(int i, float edge, bool sprinting, float dt)
        {
            ref var a = ref pack[i];
            if (!a.standing)
            {
                a.hold = a.target = a.bias = 0f;
                a.yieldingTo = a.blocker = -1;
                a.blockedTime = a.bypass = 0f;
                return;
            }
            int obstacle = Threat(i);
            if (Blocked(i, edge, dt))
            {
                a.target = a.bypass;
                a.yieldingTo = a.blocker;
                a.hold = .8f;
            }
            else if (obstacle >= 0)
            {
                // Keep the chosen side through short gaps between strides.
                if (a.hold <= 0f || obstacle != a.yieldingTo || a.target == 0f)
                    a.target = ChooseSide(i, obstacle, edge);
                float limit = sprinting ? SprintShift : PassShift;
                a.target = Math.Sign(a.target) * limit;
                a.yieldingTo = obstacle;
                a.hold = SideHold;
            }
            else if ((a.yieldingTo >= 0 && pack[a.yieldingTo].fallen) || (a.hold -= dt) <= 0f)
            {
                a.hold = a.target = 0f;
                a.yieldingTo = -1;
            }
            // Allow for the time it takes a galloping horse to turn. The edge takes
            // precedence over an outward pass, without overriding the physical motion.
            float boundary = Mathf.Max(edge, Mathf.Abs(a.home));
            float wanted = Mathf.Clamp(a.target, -boundary-a.home, boundary-a.home);
            float inset = sprinting ? 1.85f : 0f;
            float projected = a.x + (sprinting ? 1.45f : .9f) * a.drift;
            float excess = Mathf.Abs(projected) - (boundary - inset);
            if (excess > 0f)
            {
                float pull = Mathf.Min(2f, excess * 1.35f);
                wanted = projected > 0f ? Mathf.Min(wanted,-pull) : Mathf.Max(wanted,pull);
            }
            a.bias = Mathf.MoveTowards(a.bias, wanted, (wanted == 0f ? .7f : 1.25f) * dt);
        }

        // A runner that has drifted several metres from its own line can keep
        // aiming through a stopped horse even with the ordinary passing hint.
        // Only after sustained loss of progress, steer relative to the actual
        // body position. Keep the same side until the pair separates.
        bool Blocked(int id, float edge, float dt)
        {
            ref var a = ref pack[id];
            float gap = 2.8f;
            int blocker = -1;
            for (int j = 0; j < pack.Length; j++)
            {
                var b = pack[j];
                if (j == id || b.retired || b.fallen) continue;
                float ahead = b.s - a.s;
                if (ahead < 0f || ahead > gap || Mathf.Abs(b.x - a.x) > 1.7f) continue;
                blocker = j;
                gap = ahead;
            }
            if (blocker < 0 || blocker != a.blocker || a.s > a.blockedStation + .7f)
            {
                a.blocker = blocker;
                a.blockedStation = a.s;
                a.blockedTime = a.bypass = 0f;
                return false;
            }
            a.blockedTime += dt;
            if (a.blockedTime < 2.25f) return false;
            if (a.bypass != 0f) return true;
            float side = ChooseSide(id, blocker, edge);
            if (side == 0f) return false;
            float shift = Mathf.Max(PassShift, side * (a.x - a.home) + 1.5f);
            a.bypass = Mathf.Clamp(a.home + side * shift, -edge, edge) - a.home;
            return a.bypass != 0f;
        }

        // Compute the first time both the lateral and longitudinal envelopes overlap.
        // A steady neighbour, a receding runner or a horse well behind is not a threat.
        int Threat(int id)
        {
            var a = pack[id];
            int best = -1;
            float soonest = Horizon;
            for (int j = 0; j < pack.Length; j++)
            {
                if (j == id || pack[j].retired || pack[j].fallen) continue;
                var b = pack[j];
                float gap = b.s - a.s;
                if (gap < -.25f || gap > 9f) continue;
                float side = b.x - a.x, closing = a.speed - b.speed, drift = b.drift - a.drift;
                bool cuttingIn = side * drift < 0f && Mathf.Abs(drift) > .32f;
                if (closing <= .3f && !cuttingIn) continue;
                float length = b.standing ? 2.25f : 2.6f;
                float width = b.standing ? 1.15f : 1.55f;
                if (gap > length && closing <= .3f) continue;
                float frontTime = gap <= length ? 0f : (gap - length) / closing;
                if (Mathf.Abs(side) > width && !cuttingIn) continue;
                float sideTime = Mathf.Abs(side) <= width ? 0f : (Mathf.Abs(side)-width) / Mathf.Abs(drift);
                float t = Mathf.Max(frontTime,sideTime);
                if (t >= soonest || Mathf.Abs(side + t * drift) > width+.001f || Mathf.Abs(gap - t * closing) > length+.001f) continue;
                soonest = t;
                best = j;
            }
            return best;
        }

        float ChooseSide(int id, int obstacle, float edge)
        {
            var a = pack[id];
            var b = pack[obstacle];
            float otherX = b.x + .45f*b.drift;
            float FreeSpace(float direction)
            {
                float space = Mathf.Min(2f,edge-direction*a.x);
                for (int j=0; j<pack.Length; j++)
                {
                    if (j == id || j == obstacle || pack[j].retired || pack[j].fallen) continue;
                    var c = pack[j];
                    if (Mathf.Abs(c.s - a.s + .6f*(c.speed-a.speed)) > 3f) continue;
                    float gap = direction * (c.x + .6f*c.drift - a.x);
                    if (gap > 0f) space = Mathf.Min(space,gap-.95f);
                }
                return space;
            }
            float left = FreeSpace(-1f), right = FreeSpace(1f);
            if (Mathf.Max(left,right) < .45f) return 0f;
            float preferred = Mathf.Clamp(a.x - otherX, -1f, 1f) + .35f * Mathf.Clamp(a.home - b.home, -1f, 1f);
            if (Mathf.Abs(preferred) < .01f) preferred = id < obstacle ? -.1f : .1f;
            if (Mathf.Abs(a.x - otherX) > .4f)
            {
                // Don't cross through the occupied line to reach a roomier side.
                float direction = Mathf.Sign(a.x - otherX);
                if ((direction < 0 ? left : right) < .45f) return 0f;
                return direction;
            }
            return right - left + preferred > 0f ? 1f : -1f;
        }
    }
}
