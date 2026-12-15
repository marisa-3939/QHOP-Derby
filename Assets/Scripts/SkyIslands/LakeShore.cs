using System;
using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    // Work in metres in the horizontal plane. The convex core stays inside the
    // excavated basin, and chamfering its corners leaves the spill edge in place.
    internal sealed class LakeShore
    {
        readonly List<Vector2> crest;
        readonly List<Vector2> boundary=new List<Vector2>();
        readonly List<(Vector3 a,Vector3 b,Vector3 c)> terrain=new List<(Vector3,Vector3,Vector3)>();
        readonly int spillEdge=-1;
        readonly Vector3 origin;
        readonly float level;
        readonly SkyMesh shore;
        static readonly Color mud=SkyMesh.Paint("916e51");
        const float Epsilon=.00008f;

        static double Cross(Vector2 a,Vector2 b)=>(double)a.x*b.y-(double)a.y*b.x;
        static float Side(Vector2 a,Vector2 b,Vector2 p)=>(float)(Cross(b-a,p-a)/Math.Max((b-a).magnitude,.000001));
        Vector2 Flat(Vector3 p)=>new Vector2(p.x-origin.x,p.z-origin.z);
        Vector3 Water(Vector2 p)=>new Vector3(origin.x+p.x,level,origin.z+p.y);

        static List<Vector2> Hull(List<Vector2> input){
            var points=new List<Vector2>(input);
            points.Sort((a,b)=>a.x!=b.x?a.x.CompareTo(b.x):a.y.CompareTo(b.y));
            var hull=new List<Vector2>();
            void Half(bool reverse){
                int start=hull.Count;
                for(int j=0;j<points.Count;j++){
                    var p=points[reverse?points.Count-1-j:j];
                    while(hull.Count>=start+2 && Side(hull[hull.Count-2],hull[hull.Count-1],p)<=Epsilon)
                        hull.RemoveAt(hull.Count-1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count-1);
            }
            Half(false);Half(true);return hull;
        }
        static bool Inside(Vector2 p,List<Vector2> ring){
            bool inside=false;
            for(int i=0;i<ring.Count;i++){
                var a=ring[i];var b=ring[(i+1)%ring.Count];var e=b-a;
                float t= Mathf.Clamp01(Vector2.Dot(p-a,e)/Mathf.Max(e.sqrMagnitude,1e-10f));
                if((p-a-t*e).sqrMagnitude<Epsilon*Epsilon)return true;
                if((a.y>p.y)!=(b.y>p.y) && p.x<a.x+(b.x-a.x)*(p.y-a.y)/(b.y-a.y))inside=!inside;
            }
            return inside;
        }
        static bool Chord(Vector2 a,Vector2 b,List<Vector2> ring){
            var cuts=new List<float>{0,1};var edge=b-a;
            for(int i=0;i<ring.Count;i++){
                var c=ring[i];var d=ring[(i+1)%ring.Count];var cd=d-c;
                double det=Cross(edge,cd);
                if(Math.Abs(det)<1e-9)continue;
                double u=Cross(c-a,edge)/det,t=Cross(c-a,cd)/det;
                if(u>=-.00001 && u<=1.00001 && t>0 && t<1)cuts.Add((float)t);
            }
            cuts.Sort();
            for(int i=1;i<cuts.Count;i++)
                if(!Inside(Vector2.Lerp(a,b,(cuts[i-1]+cuts[i])*.5f),ring))return false;
            return true;
        }
        public LakeShore(List<Vector3> perimeter,SkyMesh shore,ref Vector3 outletA,ref Vector3 outletB,bool spills){
            this.shore=shore;origin=perimeter[0];level=origin.y;
            var ring=new List<Vector2>();
            foreach(var v in perimeter){
                var p=Flat(v);
                if(ring.Count==0||(p-ring[ring.Count-1]).sqrMagnitude>.000001f)ring.Add(p);
            }
            if((ring[0]-ring[ring.Count-1]).sqrMagnitude<.000001f)ring.RemoveAt(ring.Count-1);
            // Road cross-sections before and after the pool have zero width.
            // They are excluded by the caller, keeping the outline a simple loop.
            Vector2 a=Flat(outletA),b=Flat(outletB);
            var core=new List<Vector2>();
            if(spills){core.Add(a);core.Add(b);}
            else core.Add(ring[0]);
            var center=Vector2.zero;foreach(var v in ring)center+=v;center/=ring.Count;
            var candidates=new List<Vector2>(ring);
            for(int i=0;i<ring.Count;i++){
                var mid=(ring[i]+ring[(i+1)%ring.Count])*.5f;
                candidates.Add(mid);candidates.Add(Vector2.Lerp(mid,center,.23f));
            }
            foreach(var v in candidates){
                if(core.Contains(v)||!Inside(v,ring))continue;
                if(spills && Cross(b-a,v-a)*Cross(b-a,center-a)<-Epsilon)continue;
                var trial=new List<Vector2>(core){v};trial=Hull(trial);
                bool fits=true;
                for(int i=0;i<trial.Count&&fits;i++)fits=Chord(trial[i],trial[(i+1)%trial.Count],ring);
                if(fits)core=trial;
            }
            if(core.Count<3)throw new InvalidOperationException("Degenerate lake basin");
            // Equal setbacks bisect the exterior turn. Two passes suffice even
            // for a needle tip. A broad first bevel also rounds blunt corners.
            for(int pass=0;pass<2;pass++){
                var next=new List<Vector2>();
                for(int i=0;i<core.Count;i++){
                    var p=core[i];var l=core[(i+core.Count-1)%core.Count]-p;var r=core[(i+1)%core.Count]-p;
                    float angle=Vector2.Angle(l,r);
                    if(angle<(pass==0?145f:102f)){
                        float cut=Mathf.Min(l.magnitude,r.magnitude)*(pass==0?.29f:.23f);
                        next.Add(p+l.normalized*cut);next.Add(p+r.normalized*cut);
                    }else next.Add(p);
                }
                core=next;
            }
            crest=core;
            // Similar polygons keep every bevel angle at both the grass lip and
            // the waterline. Contract toward the outlet when the lip drains.
            var pivot=Vector2.zero;
            foreach(var vertex in crest)pivot+=vertex;
            pivot/=crest.Count;
            Vector2 start=a,end=b;
            if(spills){
                float best=0;
                for(int i=0;i<core.Count;i++){
                    var u=core[i];var v=core[(i+1)%core.Count];
                    if(Mathf.Abs(Side(a,b,u))>.001f||Mathf.Abs(Side(a,b,v))>.001f)continue;
                    float span=(u-v).magnitude;if(span<=best)continue;
                    best=span;start=u;end=v;spillEdge=i;
                }
                if(best<=0)throw new InvalidOperationException("Lake lost its spill edge");
                if(Vector2.Dot(end-start,b-a)<0){var swap=start;start=end;end=swap;}
                pivot=(start+end)*.5f;
            }
            float reach=0;
            foreach(var point in crest)reach=Mathf.Max(reach,(point-pivot).magnitude);
            float inset=Mathf.Min(.13f,.62f/reach);
            Vector2 Inset(Vector2 point)=>Vector2.Lerp(point,pivot,inset);
            foreach(var point in crest)boundary.Add(Inset(point));
            if(spills){
                outletA=Water(Inset(start));outletB=Water(Inset(end));
            }
        }
        // Follow the existing convex waterline. Identical points on adjacent
        // facets keep each inlet watertight, including the open waterfall lip.
        void Shallows(SkyMesh surface,SkyMesh reeds,int seed){
            var center=Vector2.zero;
            foreach(var p in boundary)center+=p;
            center/=boundary.Count;
            var deep=MeadowBasin.WaterColor;
            var edge=SkyMesh.Paint("8dd7c0");edge.a=deep.a;
            var rng=new System.Random(seed^5989);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            var inner=new Vector3[boundary.Count];
            var outer=new Vector3[boundary.Count];
            for(int i=0;i<boundary.Count;i++){
                inner[i]=Water(Vector2.Lerp(center,boundary[i],R(.62f,.73f)));
                outer[i]=Water(Vector2.Lerp(center,boundary[i],R(.86f,.93f)));
            }
            var leaf=SkyMesh.Paint("729348");var stem=SkyMesh.Paint("d4c76a");
            for(int i=0;i<boundary.Count;i++){
                int j=(i+1)%boundary.Count;
                var a=Water(boundary[i]);var b=Water(boundary[j]);
                var paint=Color.Lerp(deep,edge,R(.26f,.39f));
                surface.Tri(Water(center),inner[j],inner[i],deep*R(.955f,1.045f));
                surface.Tri(inner[i],inner[j],outer[j],paint);
                surface.Tri(inner[i],outer[j],outer[i],paint*R(.96f,1.07f));
                surface.Quad(outer[i],outer[j],b,a,Color.Lerp(paint,edge,R(.56f,.9f)));
                if(i==spillEdge || Vector3.Distance(a,b)<1.7f || R(0,1)>.27f)continue;
                var basePoint=Vector3.Lerp(a,b,R(.28f,.72f));
                var toward=Water(center)-basePoint;
                if(toward.magnitude<3f)continue;
                var dir=(b-a).normalized;
                for(int k=-3;k<=3;k++){
                    var foot=basePoint+toward.normalized*R(.13f,.61f)+dir*k*.23f;
                    reeds.Shard(foot,R(.36f,.82f),k%2==0?leaf:stem,rng);
                    float height=R(.71f,1.61f);
                    var blade=foot+Vector3.up*height+dir*R(-.47f,.47f);
                    reeds.Tri(foot-dir*.11f,foot+dir*.11f,blade,leaf);
                    reeds.Tri(foot-Vector3.right*.09f,foot+Vector3.right*.09f,blade,stem);
                }
            }
        }
        public void Build(string name,Transform parent,Material waterMaterial,Material bankMaterial,bool frozen,int seed){
            var surface=new SkyMesh();
            if(frozen)FrozenLakeSurface.Build(surface,boundary,Water,seed);
            else{
                var reeds=new SkyMesh();
                Shallows(surface,reeds,seed);
                if(reeds.Points.Count>0)reeds.Build("Lakeside reeds",parent,bankMaterial);
            }
            var lake=surface.Build(name,parent,waterMaterial);
            var wetBank=new SkyMesh();
            for(int i=0;i<crest.Count;i++)
                if(i!=spillEdge)BuildBankFace(wetBank,i,(i+1)%crest.Count,frozen);
            wetBank.Build("Wet bank",lake.transform,bankMaterial);
        }

        Vector3 TerrainVertex(Vector3 local)=>new Vector3(origin.x+local.x,local.z,origin.z+local.y);

        // Excavate a single crest from the meadow. Clipped triangles keep the
        // height of their parent facet, including where the cliff meets the spill.
        public void CutMeadow(Vector3 a,Vector3 b,Vector3 c,Color turf){
            Vector3 Local(Vector3 v)=>new Vector3(v.x-origin.x,v.z-origin.z,v.y);
            a=Local(a);b=Local(b);c=Local(c);
            double area=Cross(b-a,c-a);
            if(Math.Abs(area)<1e-8)return;
            if(area<0){var swap=b;b=c;c=swap;}
            terrain.Add((a,b,c));
            var inside=new List<Vector3>{a,b,c};
            for(int i=0;i<crest.Count && inside.Count>=3;i++){
                var l=crest[i];var r=crest[(i+1)%crest.Count];
                var next=new List<Vector3>();var grass=new List<Vector3>();
                var previous=inside[inside.Count-1];float from=Side(l,r,previous);
                foreach(var point in inside){
                    float to=Side(l,r,point);
                    if((from<0)!=(to<0)){
                        var cut=Vector3.Lerp(previous,point,from/(from-to));
                        next.Add(cut);grass.Add(cut);
                    }
                    (to<0?grass:next).Add(point);
                    previous=point;from=to;
                }
                for(int j=2;j<grass.Count;j++)
                    shore.Tri(TerrainVertex(grass[0]),TerrainVertex(grass[j]),TerrainVertex(grass[j-1]),turf);
                inside=next;
            }
        }

        // One strip per crest edge, split wherever the meadow changes slope.
        // Its upper vertices use the same terrain plane as the adjoining grass.
        void BuildBankFace(SkyMesh mesh,int i,int k,bool frozen){
            Vector2 start=crest[i],edge=crest[k]-start;
            var cuts=new List<float>{0,1};
            void Intersect(Vector2 a,Vector2 b){
                var side=b-a;
                double det=Cross(edge,side);
                if(Math.Abs(det)<1e-10)return;
                double t=Cross(a-start,side)/det,u=Cross(a-start,edge)/det;
                if(t>0&&t<1 && u>=0&&u<=1)cuts.Add((float)t);
            }
            foreach(var face in terrain){
                Intersect(face.a,face.b);Intersect(face.b,face.c);Intersect(face.c,face.a);
            }
            cuts.Sort();
            var upper=GrassVertex(start);var lower=Water(boundary[i]);
            float last=0;
            // A folded bank face picks up a small, flat change of soil tone.
            float shade=.985f+.045f*edge.normalized.y;
            var pigment=(frozen?SkyMesh.Paint("a9bdc8"):mud)*shade; pigment.a=1;
            foreach(float t in cuts){
                if(t<=last || (1-t)*edge.magnitude<.0001f && t!=1)continue;
                if(t!=1 && (t-last)*edge.magnitude<.0001f)continue;
                var nextUpper=GrassVertex(Vector2.Lerp(start,crest[k],t));
                var nextLower=Water(Vector2.Lerp(boundary[i],boundary[k],t));
                mesh.Quad(upper,nextUpper,nextLower,lower,pigment);
                upper=nextUpper;lower=nextLower;last=t;
            }
        }

        Vector3 GrassVertex(Vector2 point){
            float height=level,bestDistance=float.PositiveInfinity;
            foreach(var face in terrain){
                Vector2 a=face.a,b=face.b,c=face.c;
                double area=Cross(b-a,c-a);
                double u=Cross(point-a,c-a)/area,w=Cross(b-a,point-a)/area;
                if(u>=0 && w>=0 && u+w<=1){
                    height=(float)(face.a.z+(face.b.z-face.a.z)*u+(face.c.z-face.a.z)*w);
                    break;
                }
                // At a shared edge, rounding can put a sample just outside
                // both faces. Use the height of the nearest point on the seam.
                void Nearest(Vector3 from,Vector3 to){
                    Vector2 d=(Vector2)to-(Vector2)from;
                    float t=Mathf.Clamp01(Vector2.Dot(point-(Vector2)from,d)/Mathf.Max(1e-12f,d.sqrMagnitude));
                    float distance=(point-((Vector2)from+t*d)).sqrMagnitude;
                    if(distance>=bestDistance)return;
                    bestDistance=distance;height=Mathf.Lerp(from.z,to.z,t);
                }
                Nearest(face.a,face.b);Nearest(face.b,face.c);Nearest(face.c,face.a);
            }
            return new Vector3(origin.x+point.x,height,origin.z+point.y);
        }
    }
}
