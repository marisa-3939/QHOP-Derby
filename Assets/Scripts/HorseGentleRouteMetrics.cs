using System;
using UnityEngine;

namespace QHop
{
    // Read-only race telemetry for the versioned gentle-course panels.
    [Serializable]
    public sealed class HorseGentleRouteMetrics
    {
        [Serializable]
        public sealed class SpeedWindow
        {
            public float start, end, speedSum;
            public int samples;
            public bool reachedEnd;

            internal void Observe(float s, float speed)
            {
                if (s >= end) reachedEnd = true;
                if (s < start || s >= end) return;
                speedSum += speed;
                samples++;
            }
        }

        [Serializable]
        public sealed class Bend
        {
            public float start, end, direction, maxOutward;
            public SpeedWindow entry, apex, exit;
        }

        public Bend[] bends;
        public float maxAbsoluteLateral, maxArc, terminalGate;
        public bool outside;

        public HorseGentleRouteMetrics(HorseGentleRoute.Bend[] geometry)
        {
            bends = new Bend[geometry.Length];
            for (int i = 0; i < bends.Length; i++)
            {
                var bend = geometry[i];
                bends[i] = new Bend
                {
                    start = bend.start, end = bend.end, direction = Mathf.Sign(bend.targetDegrees),
                    entry = new SpeedWindow { start = bend.start, end = bend.start + bend.transition },
                    apex = new SpeedWindow { start = bend.apex - 2f, end = bend.apex + 2f },
                    exit = new SpeedWindow { start = bend.end - bend.transition, end = bend.end },
                };
            }
        }

        public void Observe(float s, float lateral, float speed, float halfWidth, float gate)
        {
            maxArc = Mathf.Max(maxArc, s);
            maxAbsoluteLateral = Mathf.Max(maxAbsoluteLateral, Mathf.Abs(lateral));
            outside |= Mathf.Abs(lateral) > halfWidth;
            terminalGate = gate;
            foreach (Bend bend in bends)
            {
                if (s >= bend.start && s <= bend.end)
                    bend.maxOutward = Mathf.Max(bend.maxOutward, -bend.direction * lateral);
                bend.entry.Observe(s, speed);
                bend.apex.Observe(s, speed);
                bend.exit.Observe(s, speed);
            }
        }
    }
}
