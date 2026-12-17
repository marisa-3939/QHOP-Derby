using System;
using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    // Per-run state, separate from the seeded map and its preview. Time is simulation
    // time, so changing the spectator, pausing or recording cannot activate a hazard.
    internal sealed class SkyObstacleRace
    {
        const int FreePasses = 2;
        internal const float TripChance = .22f;

        sealed class State
        {
            internal int passed, attempted, count;
            internal float started = float.PositiveInfinity;
            internal float[] rolls;
        }

        readonly SkyCourseObstacles course;
        readonly State[] states;
        readonly Action<string,int,float> record;
        internal readonly int seed;
        internal int highPasses, blockedCrossings, attempts, trips, activations;

        internal SkyObstacleRace(SkyCourseObstacles course,int horseCount,Action<string,int,float> record)
        {
            this.course = course;
            this.record = record;
            seed = int.TryParse(HorseExperimentSettings.Text("sky-trip-seed"),out int value) ?
                value : Guid.NewGuid().GetHashCode();
            var random = new System.Random(seed);
            states = new State[course.items.Count];
            for (int i=0; i<states.Length; i++)
            {
                // Pre-draw by entrant, independent of iteration order and the number of contact ticks.
                var state = states[i] = new State { rolls = new float[horseCount] };
                for (int j=0; j<horseCount; j++) state.rolls[j] = (float)random.NextDouble();
            }
        }

        internal void Step(IReadOnlyList<HorseActor> horses,HorseRaceSession race)
        {
            for (int k=0; k<states.Length; k++)
            {
                var h = course.items[k];
                var state = states[k];
                if (h.Dynamic && state.started <= race.Elapsed) h.Sample(race.Elapsed-state.started);
                for (int id=0; id<horses.Count; id++)
                {
                    int bit = 1 << id;
                    var r = race.Results[id];
                    if (r.finished || r.dnf || (state.passed & bit) != 0) continue;
                    float delta = r.routeS - h.station;
                    // Leave the whole silhouette in the broadcast framing. A fast sprint
                    // needs an extra lead so the obstacle is solid before the horse arrives.
                    float lead = h.High && h.Dynamic ?
                        Mathf.Max(SkyObstacle.Approach, 5f+r.routeSpeed*(SkyObstacle.Warning+SkyObstacle.Drop)) : 3f;
                    if (delta < -lead) continue;
                    var horse = horses[id];
                    if (h.High)
                    {
                        if (h.Dynamic && float.IsPositiveInfinity(state.started))
                            Trigger(state,h,id,race.Elapsed);
                        if (delta < 0f) continue;
                        state.passed |= bit;
                        highPasses++;
                        // Log the signed clearance of the torso at the centre plane.
                        float clearance = Mathf.Abs(h.x-r.lateralError)-h.Radius;
                        if (clearance < -.05f) blockedCrossings++;
                        record("Bypass",id,clearance);
                        continue;
                    }

                    if (horse.Condition != HorseCondition.Standing) continue;
                    if (delta > 2f)
                    {
                        state.passed |= bit;
                        if (++state.count == FreePasses && h.Dynamic)
                            Trigger(state,h,id,race.Elapsed);
                        continue;
                    }

                    // A low feature is passable. Keep the continuous hoof surface underneath it.
                    // Only a hoof in its shallow, diagonal footprint can roll a trip.
                    if ((state.attempted & bit) != 0 ||
                        (h.Dynamic && race.Elapsed-state.started < SkyObstacle.Warning+SkyObstacle.Rise) ||
                        !Touches(h,horse)) continue;
                    state.attempted |= bit;
                    attempts++;
                    if (state.rolls[id] < TripChance)
                    {
                        trips++;
                        record("Trip",id,h.station);
                        horse.EnterFall();
                    }
                    else record("StepOver",id,h.station);
                }
            }
        }

        void Trigger(State state,SkyObstacle h,int id,float now)
        {
            state.started = now;
            activations++;
            record(h.High ? "Topple" : "Lift",id,h.station);
        }

        static bool Touches(SkyObstacle h,HorseActor horse)
        {
            for (int i=0; i<horse.Hooves.Length; i++)
            {
                var p = h.Frame.InverseTransformPoint(horse.Hooves[i].position);
                if (Mathf.Abs(p.x) <= h.CrossingRadius && p.y < (h.Apple?.24f:.48f) &&
                    Mathf.Abs(p.z - h.CrossingZ(p.x)) <= h.CrossingDepth) return true;
            }
            return false;
        }
    }
}
