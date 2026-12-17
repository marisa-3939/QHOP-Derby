using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    internal sealed partial class MeadowTree
    {
        // Resolve roots against the same meadow triangles and sod lip as the
        // island mesh, in the coordinate system of this particular tree.
        internal sealed class RootSite
        {
            readonly Matrix4x4 toIsland, toTree;
            readonly MeadowGround ground;
            readonly SkyMesh cliff;
            readonly Vector3[] rim, lip;
            internal readonly float depth;

            // A verge has no cliff exits. Use the final verge triangles for all
            // exposed roots, with the running surface at y=0 inside the fence.
            internal RootSite(Vector3 foot,float yaw,float scale,MeadowGround ground)
                :this(foot,yaw,scale,ground,System.Array.Empty<Vector3>(),System.Array.Empty<Vector3>(),0,null){}

            internal RootSite(Vector3 foot, float yaw, float scale, MeadowGround ground,
                              Vector3[] islandRim, Vector3[] islandLip, float islandDepth, SkyMesh cliff)
            {
                toIsland = Matrix4x4.TRS(foot, Quaternion.Euler(0, yaw, 0), Vector3.one * scale);
                toTree = toIsland.inverse;
                this.ground = ground;
                this.cliff = cliff;
                depth = islandDepth / scale;
                rim = new Vector3[islandRim.Length];
                lip = new Vector3[rim.Length];
                for (int i = 0; i < rim.Length; i++)
                {
                    rim[i] = toTree.MultiplyPoint3x4(islandRim[i]);
                    lip[i] = toTree.MultiplyPoint3x4(islandLip[i]);
                }
            }

            internal Vector3 Surface(Vector3 offset)
            {
                var p = toIsland.MultiplyPoint3x4(offset);
                if(rim.Length==0)ground.TryHeight(p,out p.y);
                else p.y=ground.Height(p);
                return toTree.MultiplyPoint3x4(p);
            }

            internal bool SideExit(Vector3 dir, float height, out Vector3 exit)
            {
                var origin = toIsland.MultiplyPoint3x4(Vector3.up * height);
                bool found = cliff.OuterHit(origin,toIsland.MultiplyVector(dir).normalized,out var hit);
                exit = toTree.MultiplyPoint3x4(hit);
                return found;
            }

            static float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;

            internal float Trace(Vector3 direction, out Vector3 lipPoint)
            {
                float nearest = float.PositiveInfinity;
                lipPoint = Vector3.zero;
                for (int i = 0; i < rim.Length; i++)
                {
                    int j = (i + 1) % rim.Length;
                    var edge = rim[j] - rim[i];
                    float det = Cross(direction, edge);
                    if (Mathf.Abs(det) < 1e-6f) continue;
                    float distance = Cross(rim[i], edge) / det;
                    float u = Cross(rim[i], direction) / det;
                    if (u < 0 || u > 1 || distance <= 0 || distance >= nearest) continue;
                    nearest = distance;
                    lipPoint = Vector3.Lerp(lip[i], lip[j], u);
                }
                return nearest;
            }
        }

        void GrowElder(RootSite site,bool baseOnly=false)
        {
            float height = Range(15.6f, 19.5f);
            float girth = height * Range(.058f, .077f);
            var drift = Direction(Range(0, 2 * Mathf.PI)) * height * Range(.045f, .12f);
            var knee = Vector3.up * height * .18f + drift * .12f;
            var fork = Vector3.up * height * Range(.30f, .38f) + drift * .48f;
            var leader = Vector3.up * height * Range(.70f, .75f) + drift;
            Stem(new[] {Vector3.down * .18f, knee, fork, leader},
                 new[] {girth * 1.52f, girth, girth * .80f, girth * .24f}, 10);

            if(baseOnly)return;
            var green = Color.Lerp(canopy, sunleaf, Range(.08f, .48f));
            Crown(leader, new Vector3(.29f, .27f, .31f) * height, green);
            int arms = random.Next(5, 8);
            float phase = Range(0, 2 * Mathf.PI);
            for (int i = 0; i < arms; i++)
            {
                var dir = Direction(phase + (i + Range(-.24f, .24f)) * 2 * Mathf.PI / arms);
                var side = Vector3.Cross(Vector3.up, dir);
                var basePoint = Vector3.Lerp(knee, fork, Range(.18f, 1));
                var elbow = basePoint + (dir * Range(.12f, .19f) + Vector3.up * Range(.07f, .14f)) * height;
                var tip = drift + (dir * Range(.26f, .40f) + Vector3.up * Range(.46f, .69f)) * height;
                float arm = girth * Range(.49f, .72f);
                Stem(new[] {basePoint, elbow, tip}, new[] {arm, arm * .74f, arm * .17f}, 7);
                float width = height * Range(.21f, .30f);
                var lobe = new Vector3(width, height * Range(.18f, .24f), width * Range(.82f, 1.10f));
                Crown(tip, lobe, Color.Lerp(moss, green, Range(.55f, .98f)));
                var twig = Vector3.Lerp(elbow, tip, .6f) + side * width * Range(.55f, .88f) + Vector3.up * width * .34f;
                Stem(new[] {elbow, twig}, new[] {arm * .53f, arm * .11f}, 6);
                if (i % 2 == 0) Crown(twig, lobe * Range(.62f, .78f), Color.Lerp(moss, green, .70f));
            }

            if(bankRoots){
                RootFlare(site,girth*1.52f);
                return;
            }
            int roots = random.Next(6, 10);
            for (int i = 0; i < roots; i++)
            {
                var dir = Direction(phase + (i + Range(-.21f, .21f)) * 2 * Mathf.PI / roots);
                GrowRoot(site, dir, height * Range(.32f, .49f), girth * Range(.42f, .70f), knee);
            }
        }

        void GrowRoot(RootSite site, Vector3 dir, float reach, float radius, Vector3 knee)
        {
            Vector3 exit = Vector3.zero;
            float edge = site == null ? float.PositiveInfinity : site.Trace(dir, out exit);
            bool exposed = edge < reach;
            // Some roots dive at the trunk and only become visible at an actual
            // soil/clay facet. Their exits can sit well inboard of the sod lip.
            Vector3 buriedExit = default;
            bool buried = exposed && random.NextDouble() < .58 &&
                site.SideExit(dir,exit.y - Mathf.Min(site.depth * Range(.17f,.36f),2.8f),out buriedExit);
            float length = exposed ? edge : reach;
            var path = new List<Vector3> {buried ? Vector3.down * radius : knee * Range(.47f, .81f)};
            var widths = new List<float> {radius * 1.32f};
            int steps = Mathf.Max(3, Mathf.CeilToInt(length / .85f));
            float sweep = Range(-32f, 32f);
            var lateral = Vector3.Cross(Vector3.up, dir);
            Vector3 OnSlope(Vector3 bearing, float distance)
            {
                if (site == null) return bearing * distance;
                float limit = site.Trace(bearing, out _);
                return site.Surface(bearing * Mathf.Min(distance, limit * .975f));
            }
            if (buried)
            {
                var underground = Vector3.Lerp(path[0],buriedExit,.56f);
                underground.y = Mathf.Min(underground.y,site.Surface(underground).y-radius);
                path.Add(underground);
                widths.Add(radius * .75f);
            }
            for (int j = 1; !buried && j <= steps; j++)
            {
                float t = (float)j / steps;
                var bearing = Quaternion.AngleAxis(sweep * (1 - t), Vector3.up) * dir;
                var top = OnSlope(bearing, length * t * (exposed ? .96f : 1f));
                float width = radius * Mathf.Lerp(1, exposed ? .46f : .10f, t);
                float lift = Mathf.Lerp(.65f, exposed ? -.90f : -1.2f, t);
                path.Add(top + Vector3.up * (width*lift));
                widths.Add(width);
            }
            if (exposed)
            {
                // Pass under the sod, reappear through the side and fork in air.
                var side = lateral * (random.Next(2) == 0 ? -1 : 1);
                float swing = Range(.50f, 1.30f);
                var mouth = buried ? buriedExit + dir * .12f : exit + dir * .30f;
                float drop = Mathf.Min(site.depth * .72f, Range(2.2f, 4.6f));
                var bend = mouth + dir * Range(.35f, .70f) + side * swing - Vector3.up * drop * .41f;
                var curl = bend - Vector3.up * drop * .34f + side * swing * .46f + dir * .17f;
                var tip = curl - Vector3.up * drop * .25f - side * swing * .24f - dir * .33f;
                path.Add(mouth); widths.Add(radius * .52f);
                path.Add(bend); widths.Add(radius * .32f);
                path.Add(curl); widths.Add(radius * .14f);
                path.Add(tip); widths.Add(.025f);
                var offshoot = Vector3.Lerp(bend, tip, .48f) - side * .76f + dir * .21f;
                Stem(new[] {bend, offshoot, offshoot - Vector3.up * drop * .43f},
                     new[] {radius * .21f, radius * .12f, .018f}, 5);
            }
            Stem(path.ToArray(), widths.ToArray(), 7);
        }
    }
}
