using System;
using UnityEngine;

namespace QHop
{
    // These designs use metres of arc, never independent X/Z preset scaling.
    public static class HorseGentleRoute
    {
        public const string Version = "gentle-v1";
        const double Radius = 45.0;
        const double Transition = 10.0;
        const double Connector = 10.0;
        public const float Width = 12f;

        [Serializable]
        public struct Bend
        {
            public float start, apex, end, transition, targetDegrees;
        }

        public static bool TryDescribe(string name, out Bend[] bends, out float nominalLength)
        {
            bends = null;
            nominalLength = 0f;
            if (name == null || !name.StartsWith(Version + "-", StringComparison.Ordinal))
                return false;
            string[] parts = name.Split('-');
            if (parts.Length != 4 || (parts[3] != "left" && parts[3] != "right"))
                throw new ArgumentException("Unknown gentle route: " + name);
            bool pair = parts[2] == "s";
            int degrees = 30;
            if (!pair && (!int.TryParse(parts[2], out degrees) || (degrees != 20 && degrees != 30 && degrees != 40) ||
                         parts[2] != degrees.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                throw new ArgumentException("Unknown gentle route: " + name);
            nominalLength = pair ? 120f : 100f;
            int direction = parts[3] == "left" ? -1 : 1;
            double length = Radius * degrees * Math.PI / 180.0 + Transition;
            double start = (nominalLength - (pair ? 2 * length + Connector : length)) * .5;
            bends = new Bend[pair ? 2 : 1];
            for (int i = 0; i < bends.Length; i++)
            {
                bends[i] = new Bend
                {
                    start = (float)start, apex = (float)(start + length * .5), end = (float)(start + length),
                    transition = (float)Transition, targetDegrees = direction * degrees,
                };
                direction = -direction;
                start += length + Connector;
            }
            return true;
        }

        // Angles follow Unity yaw: positive turns right from +Z.
        public static HorseRoute BuildOpenCourse(string name, int[] angles, float entry, float connector, float exit)
        {
            return BuildOpenCourse(name, angles, entry, connector, exit, 1.0);
        }

        static HorseRoute BuildOpenCourse(string name, int[] angles, float entry, float connector, float exit, double bendScale)
        {
            if (angles == null || angles.Length == 0 || angles.Length > 12)
                throw new ArgumentException("Choose 1 to 12 bends.");
            foreach (float straight in new[] { entry, connector, exit })
                if (!float.IsFinite(straight) || straight < 0 || straight > 2500)
                    throw new ArgumentException("Straight lengths must be 0 to 2500 metres.");

            var bends = new Bend[angles.Length];
            double distance = entry;
            for (int i = 0; i < angles.Length; i++)
            {
                int angle = angles[i];
                if (angle != -40 && angle != -30 && angle != -20 && angle != 20 && angle != 30 && angle != 40)
                    throw new ArgumentException("Use signed angles of 20, 30 or 40 degrees.");
                bends[i] = new Bend { start = (float)distance, targetDegrees = angle };
                distance += bendScale * BendLength(angle);
                if (i + 1 < angles.Length) distance += connector;
            }
            float length = (float)(distance + exit);
            if (length > 2500f) throw new ArgumentException("Course length must be at most 2500 metres.");
            // Retain the original short-course spacing. On longer courses keep each
            // control interval within 5 m, including through the 10 m curvature ramps.
            int segments = Math.Max(Mathf.CeilToInt(length / 5f), Math.Min(127, Mathf.FloorToInt(length / 1.25f)));
            return Build(name, 0, bends, length, segments, bendScale);
        }

        public static HorseRoute BuildToLength(string name, int[] angles, float length)
        {
            if (!float.IsFinite(length) || length < 1000f || length > 2000f)
                throw new ArgumentException("Choose a target length between 1000 and 2000 metres.");
            if (angles == null || angles.Length == 0)
                throw new ArgumentException("Enter at least one bend.");
            double bendsLength = 0.0;
            foreach (int angle in angles)
                bendsLength += BendLength(angle);
            // Spread each turn over up to four times its training arc. Reserve
            // at least 15% of the course for the start, connectors and finish.
            double bendScale = Math.Min(4.0, 0.85 * length / bendsLength);
            float straight = (float)((length - bendScale * bendsLength) / (angles.Length + 1));
            return BuildOpenCourse(name, angles, straight, straight, straight, bendScale);
        }

        static double BendLength(double degrees) => Radius * Math.Abs(degrees) * Math.PI / 180.0 + Transition;

        static double Heading(double distance, Bend[] bends, double bendScale)
        {
            double heading = 0.0;
            foreach (Bend bend in bends)
            {
                double end = BendLength(bend.targetDegrees);
                double s = Math.Max(0.0, Math.Min(end, (distance - bend.start) / bendScale));
                double integral;
                if (s < Transition)
                    integral = s * s / (2.0 * Transition);
                else if (s < end - Transition)
                    integral = s - Transition * .5;
                else
                {
                    double remaining = end - s;
                    integral = end - Transition - remaining * remaining / (2.0 * Transition);
                }
                heading += Math.Sign(bend.targetDegrees) * integral / Radius;
            }
            return heading;
        }

        public static bool TryBuild(string name, int seed, out HorseRoute route)
        {
            route = null;
            if (!TryDescribe(name, out Bend[] bends, out float length))
                return false;

            // Uniform 1.25 m control-point spacing limits spline overshoot at changes in curvature.
            int segments = (int)(length / 1.25f);
            route = Build(name, seed, bends, length, segments);
            return true;
        }

        static HorseRoute Build(string name, int seed, Bend[] bends, float length, int segments, double bendScale = 1.0)
        {
            const int subdivisions = 50;
            double step = (double)length / (segments * subdivisions);
            var points = new Vector3[segments + 1];
            Quaternion rotation = seed == 0 ? Quaternion.identity
                : Quaternion.Euler(0f, (float)(new System.Random(seed).NextDouble() * 360.0), 0f);
            double x = 0.0, z = 0.0;
            for (int i = 1; i <= segments; i++)
            {
                for (int j = 0; j < subdivisions; j++)
                {
                    double heading = Heading(((i - 1) * subdivisions + j + .5) * step, bends, bendScale);
                    x += Math.Sin(heading) * step;
                    z += Math.Cos(heading) * step;
                }
                points[i] = rotation * new Vector3((float)x, 0f, (float)z);
            }
            return new HorseRoute(new HorseRouteDefinition { name = name, width = Width, points = points });
        }
    }
}
