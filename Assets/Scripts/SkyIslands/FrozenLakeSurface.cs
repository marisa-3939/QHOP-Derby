using System;
using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    internal static class FrozenLakeSurface
    {
        static double Cross(Vector2 a,Vector2 b)=>(double)a.x*b.y-(double)a.y*b.x;
        static double InCircle(Vector2 a,Vector2 b,Vector2 c,Vector2 d){
            double ax=(double)a.x-d.x,ay=(double)a.y-d.y,bx=(double)b.x-d.x,by=(double)b.y-d.y;
            double cx=(double)c.x-d.x,cy=(double)c.y-d.y;
            return (ax*ax+ay*ay)*(bx*cy-by*cx)+(bx*bx+by*by)*(cx*ay-cy*ax)+(cx*cx+cy*cy)*(ax*by-ay*bx);
        }

        internal static void Build(SkyMesh mesh,List<Vector2> shore,Func<Vector2,Vector3> water,int seed){
            var rng=new System.Random(seed);
            float Jitter()=>(float)rng.NextDouble()-.5f;
            var center=Vector2.zero;var lo=shore[0];var hi=lo;
            foreach(var p in shore){center+=p;lo=Vector2.Min(lo,p);hi=Vector2.Max(hi,p);}
            center/=shore.Count;
            // Fit a few rows even in a narrow roadside pond; bound the facet
            // scale in metres so a larger sky lake gains more points.
            float inradius=float.PositiveInfinity;
            for(int i=0;i<shore.Count;i++){
                var edge=shore[(i+1)%shore.Count]-shore[i];
                inradius=Mathf.Min(inradius,(float)Cross(edge,center-shore[i])/edge.magnitude);
            }
            float spacing=Mathf.Clamp(inradius*1.005f,.78f,3.525f);
            var pts=new List<Vector2>();
            for(int i=0;i<shore.Count;i++){
                var a=shore[i];var b=shore[(i+1)%shore.Count];
                int pieces=Mathf.Max(1,Mathf.RoundToInt(Vector2.Distance(a,b)/spacing));
                for(int j=0;j<pieces;j++){
                    float along=j==0?0:(j+Jitter()*.46f)/pieces;
                    pts.Add(Vector2.Lerp(a,b,along));
                }
            }
            var faces=new List<(int a,int b,int c)>();
            int middle=pts.Count;pts.Add(center);
            for(int i=0;i<middle;i++)faces.Add((i,(i+1)%middle,middle));

            float rowGap=spacing*.8660254f;
            int rows=Mathf.CeilToInt((hi.y-lo.y)/rowGap),cols=Mathf.CeilToInt((hi.x-lo.x)/spacing);
            for(int row=0;row<=rows;row++)for(int col=0;col<=cols;col++){
                var p=lo+new Vector2((col+(row%2)*.5f+Jitter()*.80f)*spacing,(row+Jitter()*.80f)*rowGap);
                bool inside=true;
                for(int j=0;j<shore.Count && inside;j++){
                    var edge=shore[(j+1)%shore.Count]-shore[j];
                    inside=Cross(edge,p-shore[j])>=.57f*spacing*edge.magnitude;
                }
                if(!inside)continue;
                // Keep the larger offsets from producing nearly coincident sites.
                bool crowded=false;
                for(int j=middle;j<pts.Count && !crowded;j++)crowded=(p-pts[j]).sqrMagnitude<.23f*spacing*spacing;
                if(crowded)continue;
                // Split only a strictly containing facet. A candidate landing
                // exactly on an existing seam can be skipped without a T-junction.
                for(int k=0;k<faces.Count;k++){
                    var (a,b,c)=faces[k];
                    if(Cross(pts[b]-pts[a],p-pts[a])<=1e-9 || Cross(pts[c]-pts[b],p-pts[b])<=1e-9 ||
                       Cross(pts[a]-pts[c],p-pts[c])<=1e-9)continue;
                    int v=pts.Count;pts.Add(p);
                    faces[k]=(a,b,v);faces.Add((b,c,v));faces.Add((c,a,v));break;
                }
            }
            // Local Delaunay flips keep the shoreline fixed and replace long
            // diagonals with connections between neighbouring samples.
            var edges=new Dictionary<(int,int),(int face,int opposite)>();
            var changed=new bool[faces.Count];
            bool flipped;
            do{
                flipped=false;edges.Clear();Array.Clear(changed,0,changed.Length);
                for(int i=0;i<faces.Count;i++){
                    var (a,b,c)=faces[i];
                    Edge(a,b,c,i);if(changed[i])continue;
                    Edge(b,c,a,i);if(!changed[i])Edge(c,a,b,i);
                }
            }while(flipped);
            void Edge(int a,int b,int c,int i){
                if(!edges.TryGetValue((b,a),out var adjacent)){edges[(a,b)]=(i,c);return;}
                if(changed[adjacent.face])return;
                int d=adjacent.opposite;
                var x=pts[a]-pts[d];var y=pts[b]-pts[d];var z=pts[c]-pts[d];
                // D must lie inside ABC's circumcircle and the replacement
                // diagonal must be interior to this quadrilateral.
                if(InCircle(pts[a],pts[b],pts[c],pts[d])<=1e-7 ||
                   Cross(z,x)<=1e-9 || Cross(y,z)<=1e-9)return;
                faces[i]=(c,a,d);faces[adjacent.face]=(c,d,b);
                changed[i]=changed[adjacent.face]=true;flipped=true;
            }
            var deep=SkyMesh.Paint("96c6da");var pale=SkyMesh.Paint("cceaf2");
            foreach(var (a,b,c) in faces){
                var mid=(pts[a]+pts[b]+pts[c])/(3*spacing);
                float tone=.22f+.56f*Mathf.PerlinNoise(mid.x*.56f+13.4f,mid.y*.56f+21.7f)+Jitter()*.50f;
                mesh.Tri(water(pts[a]),water(pts[c]),water(pts[b]),Color.Lerp(deep,pale,tone));
            }
        }
    }
}
