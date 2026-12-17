using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        readonly Dictionary<float, float> stepHeights = new();
        SkyCourseObstacles course;
        float[] starts;
        void SetupObstacles()
        {
            course = game.Landscape.Obstacles;
            StartTrail();
            starts = new float[course.items.Count];
            for (int j = 0; j < starts.Length; j++)
            {
                starts[j] = float.PositiveInfinity;
                var h = course.items[j];
                if (h.High)
                    continue;
                // Read the dimensions of the deployed obstacle. The official trip test is untouched.
                stepHeights[h.station] = Clamp(h.MeshTop, .045f, .48f);
            }

            foreach (var horse in horses)
            {
                int id = horse.Id;
                horse.ReentryPoint = p => Reentry(id, p);
                horse.ReentryBlocked = hit => Obstructed(id, hit);
                horse.ReentryDirection = (p, rotation) => FaceGap(id, p, rotation);
                horse.ReentryNoSurface = () => FallBack(id);
            }

            RefreshGeometry();
        }

        void RefreshGeometry()
        {
            roots.Clear();
            for (int j = 0; j < course.items.Count; j++)
            {
                var h = course.items[j];
                if (!h.High && setup.observeRise && h.Dynamic && race.Elapsed + setup.anticipate < starts[j] + SkyObstacle.Warning + SkyObstacle.Rise)
                    continue;
                roots.Add((h.station, h.x, 2 * (h.High ? h.Radius : h.CrossingRadius), h.High));
            }
        }

        void ObserveEvent(string type, float z)
        {
            if (type != "Topple" && type != "Lift")
                return;
            for (int j = 0; j < course.items.Count; j++)
                if (Abs(course.items[j].station - z) < .001f)
                {
                    starts[j] = race.Elapsed;
                    return;
                }

            throw new InvalidOperationException("Unknown mechanism");
        }

        void UpdateGuidance(int id)
        {
            SelectPath(id);
            Steer(id);
            AdjustLine(id);
            PlanPass(id);
            PlanRejoin(id);
            StartLine(id);
            CheckDrift(id);
            FollowThrough(id);
            WatchBreach(id);
            FollowRail(id);
        }

        // Preserve the order of the coupled motor corrections from the selected controller.
        HorseAction RaceAction(int id, HorseAction cruise)
        {
            var initial = stamina[id].Sprinting ? dual[id].Apply(sprintPolicy.Output, id, cruise) : cruise;
            var cmd = Compute(id, initial);
            Accelerate(id, cmd);
            bool leaving = freeing[id] && entrants[id].departure.separate;
            if (!leaving)
                ApplySteps(id, cmd);
            Balance(id, cmd);
            FollowPass(id, cmd);
            Impulse(id, cmd);
            if (!leaving)
                CrossingAction(id, cmd, entrants[id].crest);
            Unhook(id, cmd);
            FirstSteps(id, cmd);
            ResistDrift(id, cmd);
            ReactRail(id, cmd);
            WatchAction(id, cmd);
            return cmd;
        }
    }
}
