using System;
using UnityEngine;

namespace QHop.Sky
{
    internal static class MeadowPlanting
    {
        // The score is the additional cost of a valid site (extra turf and distance
        // from the island centre). Reject a site with positive infinity.
        internal static bool Find(Vector3 origin, float maxMove, Func<Vector3,float> penalty, out Vector3 site)
        {
            site = origin;
            if (float.IsFinite(penalty(origin))) return true;
            float best = float.PositiveInfinity;
            for (float d = .38f; d <= maxMove && d < best; d += Mathf.Max(.42f,d*.18f))
            {
                int samples = Mathf.Clamp(Mathf.CeilToInt(d * 7), 12, 40);
                for (int i = 0; i < samples; i++)
                {
                    float angle = 2 * Mathf.PI * (i + d * .31f) / samples;
                    var candidate = origin + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * d;
                    float cost = d + penalty(candidate);
                    if (cost >= best) continue;
                    best = cost;
                    site = candidate;
                }
            }
            if(!float.IsFinite(best))return false;
            for(float step=.24f;step>.07f;step*=.5f){
                var center=site;
                for(int i=0;i<8;i++){
                    float a=i*Mathf.PI*.25f;
                    var candidate=center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*step;
                    float move=Vector3.Distance(origin,candidate);
                    if(move>maxMove)continue;
                    float cost=move+penalty(candidate);
                    if(cost<best){best=cost;site=candidate;}
                }
            }
            return true;
        }

        internal static bool Overlaps(Bounds footprint, Vector3 point, float radius)
        {
            point.y = footprint.center.y;
            return footprint.SqrDistance(point) < radius * radius;
        }

        // Positive inside. A disk with this much clearance needs no extra turf.
        internal static float EdgeClearance(Vector3 point, Vector3[] ring)
        {
            bool inside = false;
            float closest = float.PositiveInfinity;
            for (int i = 0, j = ring.Length-1; i < ring.Length; j = i++)
            {
                var a = ring[j]; var b = ring[i]; a.y=b.y=point.y; var edge = b-a;
                float u = Mathf.Clamp01(Vector3.Dot(point-a,edge) / Mathf.Max(.00001f,edge.sqrMagnitude));
                closest = Mathf.Min(closest,(point-a-u*edge).sqrMagnitude);
                if ((a.z > point.z) != (b.z > point.z) && point.x < a.x + edge.x*(point.z-a.z)/edge.z)
                    inside = !inside;
            }
            return (inside ? 1 : -1) * Mathf.Sqrt(closest);
        }
    }
}
