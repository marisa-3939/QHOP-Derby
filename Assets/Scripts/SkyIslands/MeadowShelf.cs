using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal sealed class MeadowShelf
    {
        internal sealed class Sample
        {
            internal Transform owner;
            internal Vector3 head,outward;
            internal float width;
            internal int shrubs,lavender,stones,flowers;
            internal float shrubArea,lavenderArea;
        }
        internal readonly List<Sample> samples;
        readonly Random seeds;
        internal MeadowShelf(int seed,bool review){
            seeds=new Random(seed^635281);
            if(review)samples=new List<Sample>();
        }
        static float Cross(Vector3 a,Vector3 b)=>a.x*b.z-a.z*b.x;
        // Project the nearby wall triangles once into shelf-side / height space.
        // Querying their frontmost depth is equivalent to a horizontal ray cast.
        sealed class CliffFace{
            readonly List<(Vector3 a,Vector3 b,Vector3 c,float inv)> faces=new List<(Vector3,Vector3,Vector3,float)>();
            readonly Vector3 at,side,outward;
            Vector3 Project(Vector3 p){
                var d=p-at;return new Vector3(Vector3.Dot(d,side),Vector3.Dot(d,outward),d.y);
            }
            internal CliffFace(SkyMesh wall,Vector3 at,Vector3 outward,float width){
                this.at=at;this.outward=outward;side=Vector3.Cross(Vector3.up,outward);
                var v=wall.Points;
                for(int i=0;i<v.Count;i+=3){
                    var a=Project(v[i]);var b=Project(v[i+1]);var c=Project(v[i+2]);
                    if(Mathf.Max(a.x,b.x,c.x)<-2*width || Mathf.Min(a.x,b.x,c.x)>2*width ||
                       Mathf.Max(a.z,b.z,c.z)<-width || Mathf.Min(a.z,b.z,c.z)>3*width)continue;
                    b-=a;c-=a;float det=Cross(b,c);
                    if(Mathf.Abs(det)>.000001f)faces.Add((a,b,c,1/det));
                }
            }
            internal bool Blocks(Vector3 point){
                var p=Project(point);
                foreach(var f in faces){
                    var d=p-f.a;float u=Cross(d,f.c)*f.inv,v=Cross(f.b,d)*f.inv;
                    if(u>=0 && v>=0 && u+v<=1 && f.a.y+u*f.b.y+v*f.c.y>p.y)return true;
                }
                return false;
            }
        }
        static float Height(Vector3 p,Vector3 head,Vector3[] rim){
            for(int i=0;i<rim.Length;i++){
                var a=rim[i]-head;var b=rim[(i+1)%rim.Length]-head;
                float det=Cross(a,b),u=Cross(p-head,b)/det,v=Cross(a,p-head)/det;
                if(u>=-.0001f && v>=-.0001f && u+v<=1.0001f)return head.y+u*a.y+v*b.y;
            }
            throw new System.InvalidOperationException("Shelf planting outside turf fan");
        }
        internal void Grow(SkyMesh mesh,SkyMesh wall,Transform owner,Vector3 p,float width,Vector3 outward,Vector3 tangent,Random terrain,SkyBiome biome=null){
            var rng=new Random(seeds.Next());
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            outward=Vector3.ProjectOnPlane(outward,Vector3.up).normalized;
            MeadowGeology.Fragment(mesh,p,width,terrain,5,tangent,(head,rim)=>{
                var cliff=new CliffFace(wall,head,outward,width);
                var flat=new Vector3[rim.Length];
                for(int i=0;i<rim.Length;i++)flat[i]=new Vector3(rim[i].x,0,rim[i].z);
                float area=0;
                for(int i=0;i<rim.Length;i++)area+=Mathf.Abs(Cross(rim[i]-head,rim[(i+1)%rim.Length]-head))*.5f;
                float budget=area*R(.26f,.55f);
                float shrub=R(.05f,1),lavender=R(.05f,1),rock=R(.05f,1),flowers=R(.02f,.50f);
                var candidates=new List<(MeadowUnderstory item,Vector3 pos)>();
                for(int i=0;i<12 && budget>.12f;i++){
                    float roll=R(0,shrub+lavender+rock+flowers);
                    var kind=roll<shrub?MeadowCover.RoundShrub:roll<shrub+lavender?MeadowCover.Lavender:
                             roll<shrub+lavender+rock?MeadowCover.Stone:MeadowCover.Daisies;
                    if(biome && biome.Seasonal && !biome.Cultural)kind=roll<shrub?(biome.Frozen?MeadowCover.BareShrub:MeadowCover.DryShrub):MeadowCover.Stone;
                    float size=Mathf.Clamp(Mathf.Sqrt(budget)*R(.38f,.65f),.29f,kind==MeadowCover.Stone?1.12f:1.30f);
                    var item=new MeadowUnderstory(kind,size,rng.Next(),biome && biome.Frozen);
                    int k=rng.Next(rim.Length);
                    var site=Vector3.Lerp(head,Vector3.Lerp(rim[k],rim[(k+1)%rim.Length],R(0,1)),Mathf.Sqrt(R(.03f,.98f)));
                    site.y=0;candidates.Add((item,site));budget-=item.footprint.area;
                }
                var placed=new List<(MeadowUnderstory item,Vector3 pos)>();
                foreach(var c in candidates){
                    var fp=c.item.footprint;
                    float Cost(Vector3 site){
                        if(!fp.Fits(site,flat))return float.PositiveInfinity;
                        foreach(var other in placed)if(fp.Overlaps(site,other.item.footprint,other.pos,.09f))return float.PositiveInfinity;
                        float h=Height(site,head,rim);
                        // The uphill side of the complete silhouette must clear the
                        // visible rock face, including protrusions above the soil lip.
                        var back=site-outward*fp.radius;back.y=h+.06f;
                        if(cliff.Blocks(back) || cliff.Blocks(back+Vector3.up*fp.radius*.85f))return float.PositiveInfinity;
                        return .12f*Vector3.ProjectOnPlane(site-head,Vector3.up).magnitude;
                    }
                    if(MeadowPlanting.Find(c.pos,width*2.1f,Cost,out var foot))placed.Add((c.item,foot));
                }
                // Only an occupied stretch of the lip receives a narrow turf margin.
                // Decisions above always use the original polygon.
                for(int i=0;i<rim.Length;i++){
                    float pad=0;
                    foreach(var c in placed)foreach(var v in c.item.footprint.outline){
                        float d=Vector3.ProjectOnPlane(c.pos+v-rim[i],Vector3.up).magnitude;
                        pad=Mathf.Max(pad,Mathf.Clamp(width*.22f-d*.36f,0,width*.10f));
                    }
                    rim[i]+=Vector3.ProjectOnPlane(rim[i]-head,Vector3.up).normalized*pad;
                }
                var sample=samples==null?null:new Sample{owner=owner,head=head,outward=outward,width=width};
                foreach(var c in placed){
                    var foot=c.pos;foot.y=Height(foot,head,rim)-.025f;
                    mesh.Plant(c.item.mesh,foot);
                    if(sample==null)continue;
                    if(!c.item.footprint.Fits(foot,flat))throw new System.InvalidOperationException("Shelf decoration escaped original cap");
                    switch(c.item.kind){
                        case MeadowCover.BareShrub:
                        case MeadowCover.RoundShrub:sample.shrubs++;sample.shrubArea+=c.item.footprint.area;break;
                        case MeadowCover.Lavender:sample.lavender++;sample.lavenderArea+=c.item.footprint.area;break;
                        case MeadowCover.Stone:sample.stones++;break;
                        default:sample.flowers++;break;
                    }
                }
                if(sample!=null)samples.Add(sample);
            },biome && biome.Seasonal?(Color?)biome.turf.linear:null);
        }
    }
}
