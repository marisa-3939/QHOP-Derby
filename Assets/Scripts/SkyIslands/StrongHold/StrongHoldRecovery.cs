using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        readonly float[] blockedBack = new float[HorseCount], mostRecentMiss = new float[HorseCount];
        readonly float[] crowding = new float[HorseCount];
        readonly int[] waitingBits = new int[HorseCount];
        float Debt(int id, Vector3 p, out Vector3 direction)
        {
            var gate = route.Sample(race.NextGateFor(id));
            direction = Vector3.ProjectOnPlane(gate.tangent, Vector3.up).normalized;
            return Vector3.Dot(p - gate.position, direction);
        }

        Vector3 Reentry(int id, Vector3 p)
        {
            if (redirect[id])
                return trailPoint[id].anchor;
            float delta = Debt(id, p, out Vector3 direction);
            float retreat = setup.resetGate && delta >= -.025f ? delta + .35f : 0;
            return p - direction * (retreat + blockedBack[id]);
        }

        void Obstructed(int id, Collider hit)
        {
            // An upright rival always has priority. If both are already fallen,
            // wait one extra second before retreating along the same path.
            if (!setup.backFromBlock || horses[id].ConditionTimer < 3.30f)
                return;
            var other = hit.GetComponentInParent<HorseActor>();
            bool stale = other && other.PassiveFall && other.ConditionTimer >= 3f;
            bool breach = false;
            if (!other)
                foreach (var h in course.items)
                    if (h.High && h.Block == hit)
                    {
                        breach = true;
                        break;
                    }

            int bit = breach ? 1 : stale ? 2 : other ? 4 : 8;
            if ((waitingBits[id] & bit) == 0)
            {
                waitingBits[id] |= bit;
                Record(breach ? "WaitWall" : stale ? "WaitFallen" : other ? "WaitRival" : "WaitScenery", id, other ? other.Id + 1 : 0);
            }

            float prior = blockedBack[id];
            if (redirect[id])
            {
                if (breach || setup.breakTie && stale && horses[id].ConditionTimer >= 4f)
                    FallBack(id);
                return;
            }

            if (breach)
                blockedBack[id] = Min(6.6f, prior + .2f);
            if (setup.breakTie && stale && horses[id].ConditionTimer >= 4f)
            {
                blockedBack[id] = Min(6.6f, prior + .2f);
                crowding[id] += blockedBack[id] - prior;
            }
        }

        void AuditReturn(int id, Vector3 p)
        {
            Vector3 old = horses[id].FallPosition;
            float before = Debt(id, old, out Vector3 direction);
            float after = Debt(id, p, out _);
            float shift = Vector3.Dot(p - old, Vector3.Cross(Vector3.up, direction));
            var r = race.Results[id];
            returns?.WriteLine(FormattableString.Invariant($"{race.Elapsed:F3},{id + 1},{fallStarted[id]:F3},{r.routeS:F5},{r.lateralError:F5},{race.NextGateFor(id):F5},{before:F5},{after:F5},{before - after:F5},{shift:F5},{blockedBack[id]:F5}"));
            if (after > before + .001f || !redirect[id] && Abs(shift) > .001f)
                throw new InvalidDataException("Invalid return");
            ConfirmTrail(id, p, before - after, shift);
            if (before - after > .001f)
                Record("Backtrack", id, before - after);
            if (crowding[id] > .001f)
                Record("Separate", id, crowding[id]);
            if (Abs(turnAfterFall[id]) > .01f)
                Record("Facing", id, turnAfterFall[id]);
            waitingBits[id] = 0;
            blockedBack[id] = 0;
            crowding[id] = 0;
        }

        // Only invoked when the ordinary recovery ray found no course surface.
        // No state is restored. Select a real standing point on the prior path.
        const int HistorySize = 111;
        struct StandingPoint
        {
            public Vector3 anchor;
            public float at, s, x;
        }

        StandingPoint[,] trailBook;
        readonly StandingPoint[] trailPoint = new StandingPoint[HorseCount];
        readonly int[] trailHead = new int[HorseCount];
        readonly float[] lastReturn = new float[HorseCount];
        readonly bool[] redirect = new bool[HorseCount];
        StreamWriter trailWriter;
        void StartTrail()
        {
            if (!setup.trail)
                return;
            trailBook = new StandingPoint[HorseCount, HistorySize];
            if (setup.reserve)
                reserveBook = new StandingPoint[HorseCount, ReserveCount];
            if (checkFolder.Length == 0)
                return;
            trailWriter = new StreamWriter(Path.Combine(checkFolder, "trail.csv"));
            trailWriter.WriteLine("time,id,fall,wait,history,historyS,historyX,fallS,fallX,gate,back,side");
        }

        void MarkTrail()
        {
            if (trailBook == null || tick == 0)
                return;
            for (int i = 0; i < HorseCount; i++)
            {
                var a = horses[i];
                var r = race.Results[i];
                if (r.finished || r.dnf || a.Condition != HorseCondition.Standing || a.TorsoGrounded)
                    continue;
                RememberInside(i);
                if (Abs(r.lateralError) > route.HalfWidth - 1.25f)
                    continue;
                int k = trailHead[i]++ % HistorySize;
                trailBook[i, k] = new StandingPoint
                {
                    anchor = a.Torso.position,
                    at = race.Elapsed,
                    s = r.routeS,
                    x = r.lateralError
                };
            }
        }

        void FallBack(int id)
        {
            if (trailBook == null || horses[id].ConditionTimer < 3.5f)
                return;
            var r = race.Results[id];
            var horse = horses[id];
            // No change to ground/boundary eliminations in HorseRaceSession.
            // Still on the track, even if blocked? Continue to wait in place.
            if (Abs(r.lateralError) < route.HalfWidth - .05f || !horse.PassiveFall)
                return;
            if (fromReserve[id])
            {
                SearchReserve(id);
                return;
            }

            // If the surface is still missing after a longer wait, allow a
            // *larger* distance penalty for a fast horse that drifted slowly.
            // Do not accept a wider side step, any unseen point, or a forward move.
            float maxBack = setup.extended && horse.ConditionTimer >= 4.25f ? 21f : 12f;
            // A second fall within the 5.5 s history window can otherwise
            // invalidate the entire recent path while the first fall was waiting.
            // Count up to one compulsory three-second wait separately. All
            // spatial penalties, collision, terrain and checkpoint rules remain.
            float since = fallStarted[id] - lastReturn[id];
            bool repeated = setup.repeatFall && setup.extended && horse.ConditionTimer >= 4.25f && lastReturn[id] > 0 && since >= 0 && since <= 5.5f;
            float oldest = fallStarted[id] - (repeated ? 8.5f : 5.5f);
            float before = Debt(id, horse.FallPosition, out Vector3 direction);
            float last = redirect[id] ? trailPoint[id].at : fallStarted[id];
            for (int k = 0; k < Min(HistorySize, trailHead[id]); k++)
            {
                var pick = trailBook[id, (trailHead[id] - 1 - k) % HistorySize];
                if (pick.at >= last - .014f || pick.at < oldest)
                    continue;
                if (pick.s >= r.routeS - .15f || r.routeS - pick.s > maxBack)
                    continue;
                float d = Debt(id, pick.anchor, out _);
                if (d > -.15f || before - d < .15f || before - d > maxBack)
                    continue;
                if (Abs(Vector3.Dot(pick.anchor - horse.FallPosition, Vector3.Cross(Vector3.up, direction))) > 4.25f)
                    continue;
                if (!redirect[id])
                    Record("NoSurface", id, r.routeS);
                redirect[id] = true;
                trailPoint[id] = pick;
                return;
            }

            SearchReserve(id);
        }

        void ConfirmTrail(int id, Vector3 point, float back, float side)
        {
            lastReturn[id] = race.Elapsed;
            CloseReserve(id);
            if (!redirect[id])
                return;
            var q = trailPoint[id];
            var r = race.Results[id];
            if (back < .149f || Vector3.ProjectOnPlane(point - q.anchor, Vector3.up).magnitude > .0001f)
                throw new InvalidDataException("Unverified earlier standing point");
            trailWriter?.WriteLine(FormattableString.Invariant($"{race.Elapsed:F3},{id + 1},{fallStarted[id]:F3},{race.Elapsed - fallStarted[id]:F4},{q.at:F3},{q.s:F5},{q.x:F5},{r.routeS:F5},{r.lateralError:F5},{race.NextGateFor(id):F5},{back:F5},{side:F5}"));
            Record("Trail", id, q.s);
            redirect[id] = false;
        }

        // Never used for an ordinary fall or to avoid an official elimination.
        // Only reached through a failed ground/space check in the original recovery.
        const int ReserveCount = 181;
        StandingPoint[,] reserveBook;
        readonly int[] reserveHead = new int[HorseCount], reserveIndex = new int[HorseCount];
        readonly bool[] fromReserve = new bool[HorseCount], secondPass = new bool[HorseCount];
        void RememberInside(int id)
        {
            var r = race.Results[id];
            if (reserveBook == null || Abs(r.lateralError) > route.HalfWidth - .75f)
                return;
            int k = reserveHead[id]++ % ReserveCount;
            reserveBook[id, k] = new StandingPoint
            {
                anchor = horses[id].Torso.position,
                at = race.Elapsed,
                s = r.routeS,
                x = r.lateralError
            };
        }

        void SearchReserve(int id)
        {
            var h = horses[id];
            if (reserveBook == null || !h.PassiveFall || h.ConditionTimer < 6.25f)
                return;
            var r = race.Results[id];
            if (Abs(r.lateralError) < route.HalfWidth - .05f || r.dnf || r.finished)
                return;
            int count = Min(ReserveCount, reserveHead[id]);
            // If every first-pass option failed, allow a larger backwards penalty.
            // Keep the time window, edge margin, real position, gate and space checks.
            if (!secondPass[id] && h.ConditionTimer >= 8.25f && reserveIndex[id] >= count)
            {
                secondPass[id] = true;
                reserveIndex[id] = 0;
            }

            float limit = secondPass[id] ? route.HalfWidth * 4f : 21f;
            float before = Debt(id, h.FallPosition, out Vector3 direction);
            Vector3 lateral = Vector3.Cross(Vector3.up, direction);
            // Consume one candidate per real physics tick, in time order. Reentry
            // will still raycast and check the full box next frame. Do not revive
            // at any interpolated point or restore the previous physical state.
            while (reserveIndex[id] < Min(ReserveCount, reserveHead[id]))
            {
                int k = reserveIndex[id]++;
                var s = reserveBook[id, (reserveHead[id] - 1 - k) % ReserveCount];
                if (s.at >= fallStarted[id] - .014f || s.at < fallStarted[id] - 9f)
                    continue;
                float behind = r.routeS - s.s;
                if (behind < .15f || behind > limit)
                    continue;
                float after = Debt(id, s.anchor, out _);
                if (after > -.15f || before - after < .15f || before - after > limit)
                    continue;
                if (secondPass[id] && behind <= 21f && before - after <= 21f)
                    continue;
                float side = Abs(Vector3.Dot(s.anchor - h.FallPosition, lateral));
                if (side > 8.5f)
                    continue;
                if (!fromReserve[id])
                    Record("ReserveSearch", id, r.routeS);
                redirect[id] = fromReserve[id] = true;
                trailPoint[id] = s;
                return;
            }
        }

        void CloseReserve(int id)
        {
            if (secondPass[id] && fromReserve[id])
                Record("DeepReturn", id, trailPoint[id].at);
            if (fromReserve[id])
                Record("ReserveReturn", id, trailPoint[id].at);
            secondPass[id] = false;
            reserveIndex[id] = 0;
            fromReserve[id] = false;
        }

        [Serializable]
        internal sealed class Rejoin
        {
            public float trigger, automatic, initial, cruising, high, ramp, damping, inward, recompute;
            public float fade, edge, reset, bias, opposite, error, blend, cut, persist;
        }

        readonly float[] lastRecovery = new float[HorseCount], rejoinRate = new float[HorseCount], rejoinError = new float[HorseCount];
        readonly bool[] joining = new bool[HorseCount];
        // Limit the reference line itself. No pose or progress edits are made here.
        void BeginRejoin(int id)
        {
            var p = entrants[id].rejoin;
            if (p == null || p.ramp <= 0)
                return;
            var h = horses[id];
            var r = race.Results[id];
            float x = r.lateralError;
            bool repeated = recoveries[id] > 1 && r.routeS - lastRecovery[id] < p.automatic;
            lastRecovery[id] = r.routeS;
            joining[id] = repeated || Abs(x) >= p.trigger || (p.error > 0 && Abs(x - traffic.Home(id)) > p.error);
            if (!joining[id])
                return;
            aim[id] = 0;
            gateStation[id] = 0;
            cue[id] = 0;
            planSpeed[id] = 0;
            rejoinRate[id] = 0;
            rejoinError[id] = 0;
            h.GuidanceOffset = x;
        }

        float ReturnGain(int id)
        {
            var p = entrants[id].rejoin;
            if (p == null || !joining[id] || p.fade == 0)
                return 1;
            var h = horses[id];
            return Lerp(1 - p.fade, 1, SmoothStep(0, 1, Clamp01(h.ControlAge / p.ramp)));
        }

        void PlanRejoin(int id)
        {
            var p = entrants[id].rejoin;
            if (p == null || p.ramp <= 0)
                return;
            var h = horses[id];
            var r = race.Results[id];
            bool sprint = stamina[id].Sprinting;
            float t = h.ControlAge;
            if (!joining[id] && (p.persist <= 0 || tick == 0))
                return;
            if (joining[id] && p.cut > 0 && t > p.cut)
                joining[id] = false;
            if (!joining[id] && p.persist <= 0)
                return;
            float x = r.lateralError, dx = Vector3.Dot(h.Torso.linearVelocity, route.Sample(r.routeS).right);
            if (h.AwaitingRecoveryAction)
                dx = 0;
            rejoinRate[id] = Lerp(rejoinRate[id], dx, .22f);
            float age = joining[id] ? SmoothStep(0, 1, Clamp01(t / p.ramp)) : 1;
            float cap = Lerp(p.initial, sprint ? p.high : p.cruising, age);
            float goal = h.GuidanceOffset;
            bool urgent = aim[id] != 0 || gateStation[id] != 0;
            if (!urgent && p.recompute > 0)
            {
                float guide = Clamp(traffic.Home(id) + traffic.Offset(id), -p.edge, p.edge);
                goal = Lerp(goal, guide, p.recompute);
            }

            float err = goal - x;
            float prior = Max(0, Abs(x) - p.edge) * p.inward;
            if (prior > 0 && !urgent)
                err = Sign(x) * Min(Sign(x) * err, -prior);
            float lean = Clamp(err - rejoinRate[id] * p.damping, -cap, cap) - p.bias * age;
            if (p.blend > 0 && !h.AwaitingRecoveryAction)
                lean = MoveTowards(rejoinError[id], lean, p.blend);
            h.GuidanceOffset = x + lean;
            rejoinError[id] = lean;
        }
    }
}
