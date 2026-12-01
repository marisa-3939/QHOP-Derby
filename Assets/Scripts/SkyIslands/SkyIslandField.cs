using System;
using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    // Voronoi lots fill the surrounding ground while retaining individual island silhouettes.
    internal sealed class SkyIslandField
    {
        const float Grid=34, Inner=25, Outer=285;
        readonly SkyLayout layout;
        readonly List<Vector2> line=new List<Vector2>();
        readonly int seed;
        readonly Dictionary<Vector2Int,Vector2> sites=new Dictionary<Vector2Int,Vector2>();
        readonly Dictionary<Vector2Int,bool> active=new Dictionary<Vector2Int,bool>();
        struct Vertex {public Vector3 p;public float distance;}
        readonly Color soil=SkyMesh.Paint("987653"),shale=SkyMesh.Paint("64717d"),granite=SkyMesh.Paint("898889"),seam=SkyMesh.Paint("ac9d88");
        float noiseOffset;
        static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        static Vector2Int Cell(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/Grid),Mathf.FloorToInt(p.y/Grid));
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        static float Next(Random r,float lo,float hi)=>Mathf.Lerp(lo,hi,(float)r.NextDouble());
        public SkyIslandField(SkyLayout layout,int seed)
        {
            this.layout=layout;this.seed=seed;noiseOffset=new Random(seed).Next(8,900);
            for(float s=0;s<layout.route.Length;s+=8)line.Add(XZ(layout.route.Sample(s).position));
            line.Add(XZ(layout.route.Sample(layout.route.Length).position));
        }
        Random Generator(int x,int z)=>new Random(unchecked(seed^x*73856093^z*19349663));
        Vector2 Site(int x,int z)
        {
            var key=new Vector2Int(x,z);
            if(!sites.TryGetValue(key,out var p)){
                var r=Generator(x,z);
                p=new Vector2(x+Next(r,.12f,.88f),z+Next(r,.12f,.88f))*Grid;sites[key]=p;
            }
            return p;
        }
        bool HasSite(int x,int z)
        {
            var key=new Vector2Int(x,z);
            if(active.TryGetValue(key,out bool value))return value;
            // Low islets occupy the inner belt. A single site owns a much wider
            // footprint in the mountain belts, including its entire summit.
            float d=Nearest(Site(x,z),out _);
            int spacing=d<65?1:d<137?2:3;
            int bx=Mathf.FloorToInt(x/(float)spacing),bz=Mathf.FloorToInt(z/(float)spacing);
            var r=Generator(bx+4081,bz-5081);
            value=x==bx*spacing+r.Next(spacing) && z==bz*spacing+r.Next(spacing);
            active[key]=value;return value;
        }
        List<Vector2> Polygon(int x,int z,Vector2 center)
        {
            float r=6*Grid;
            var poly=new List<Vector2>{center+new Vector2(-r,-r),center+new Vector2(r,-r),center+new Vector2(r,r),center+new Vector2(-r,r)};
            for(int dx=-6;dx<=6;dx++)for(int dz=-6;dz<=6;dz++){
                if((dx==0&&dz==0)||!HasSite(x+dx,z+dz))continue;
                var other=Site(x+dx,z+dz);var mid=(center+other)*.5f;var axis=other-center;
                var cut=new List<Vector2>();var a=poly[poly.Count-1];float da=Vector2.Dot(a-mid,axis);
                foreach(var b in poly){float db=Vector2.Dot(b-mid,axis);if((da<=0)!=(db<=0))cut.Add(Vector2.Lerp(a,b,da/(da-db)));if(db<=0)cut.Add(b);a=b;da=db;}
                poly=cut;
            }
            return poly;
        }
        float Nearest(Vector2 p,out float s)
        {
            float best=float.MaxValue;s=0;
            for(int i=0;i<line.Count-1;i++){
                var a=line[i];var ab=line[i+1]-a;float u=Mathf.Clamp01(Vector2.Dot(p-a,ab)/Mathf.Max(.00001f,ab.sqrMagnitude));
                float d=(p-a-ab*u).sqrMagnitude;if(d<best){best=d;s=Mathf.Min(layout.route.Length,8*i+ab.magnitude*u);}
            }
            return Mathf.Sqrt(best);
        }
        float Noise(Vector2 p,float scale)=>Mathf.PerlinNoise(noiseOffset+p.x*scale,noiseOffset*.71f+p.y*scale);
        Vertex Surface(Vector2 p)
        {
            float d=Nearest(p,out _);
            float h=(Noise(p,.048f)-.5f)*2.2f;
            return new Vertex{p=new Vector3(p.x,h,p.y),distance=d};
        }
        static Vertex Cut(Vertex a,Vertex b){
            float t=(Inner-a.distance)/(b.distance-a.distance);
            return new Vertex{p=Vector3.Lerp(a.p,b.p,t),distance=Inner};
        }
        static List<Vertex> Trim(params Vertex[] triangle)
        {
            var result=new List<Vertex>(4);var a=triangle[2];
            foreach(var b in triangle){
                if((a.distance>=Inner)!=(b.distance>=Inner))result.Add(Cut(a,b));
                if(b.distance>=Inner)result.Add(b);a=b;
            }
            return result;
        }
        public void Generate(Transform parent,Material mat,Func<GameObject,Transform,Vector3,float,Transform> place,Action<Transform,Vector3,float> rise,Func<Vector2,float,bool> reserved)
        {
            Vector2 min=line[0],max=min;foreach(var p in line){min=Vector2.Min(p,min);max=Vector2.Max(p,max);}
            var lo=Cell(min-Vector2.one*(Outer+Grid));var hi=Cell(max+Vector2.one*(Outer+Grid));
            for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
                if(!HasSite(x,z))continue;
                var site=Site(x,z);float dist=Nearest(site,out float s);if(dist<5||dist>Outer)continue;
                var r=Generator(x,z);
                var b=layout.Theme(s,out var previous,out var blend);
                if(b.Procedural)continue;
                var points=Polygon(x,z,site);
                var turf=Color.Lerp(previous.turf.linear,b.turf.linear,blend)*Next(r,.86f,1.09f);
                var pivot=new Vector3(site.x,0,site.y);
                // Round each footprint inwards so neighbours have distinct footlines.
                var outline=new List<Vector2>(points.Count*2);
                for(int k=0;k<points.Count;k++){
                    var a=points[k];var e=points[(k+1)%points.Count];
                    outline.Add(Vector2.Lerp(a,e,.14f));outline.Add(Vector2.Lerp(a,e,.84f));
                }
                float radius=0;foreach(var point in outline)radius+=Vector2.Distance(site,point);radius/=outline.Count;
                float extent=0;foreach(var point in outline)extent=Mathf.Max(extent,Vector2.Distance(site,point));
                if(reserved(site,extent))continue;
                bool mountain=dist>66 && radius>22;
                float datum=Next(r,-3,2),crown=mountain?radius*Next(r,.65f,1.32f):Next(r,3.6f,9);
                Vector2 centroid=Vector2.Lerp(site,outline[r.Next(outline.Count)],Next(r,.16f,.40f));
                var center=Surface(centroid);center.p.y+=datum+crown;
                var mesh=new SkyMesh();var ground=new MeadowGround(mesh);var hazards=new List<Bounds>();var props=new List<(GameObject obj,Vector3 pos,float scale)>();
                float shrink=Next(r,.92f,.968f),depth=radius*Next(r,.72f,1.19f);
                var rim=new Vertex[outline.Count];var knuckle=new Vertex[rim.Length];var upper=new Vertex[rim.Length];
                Vector2 spine=(outline[r.Next(outline.Count)]-centroid).normalized;
                float capHeight=Next(r,.68f,.90f);
                float ledgeScore=-1;Vector3 buildingPad=Vector3.zero;
                for(int k=0;k<rim.Length;k++){
                    var edge=Vector2.Lerp(site,outline[k],shrink);
                    rim[k]=Surface(edge);rim[k].p.y+=datum-Next(r,.2f,2.2f);
                    float ridge=Mathf.Pow(Mathf.Abs(Vector2.Dot((edge-centroid).normalized,spine)),2);
                    knuckle[k]=Surface(Vector2.Lerp(centroid,edge,Next(r,.56f,.69f)));
                    knuckle[k].p.y+=datum+crown*(.15f+.24f*ridge+Next(r,-.055f,.075f));
                    upper[k]=Surface(Vector2.Lerp(centroid,edge,(.15f+.30f*ridge+Next(r,-.035f,.035f))));
                    upper[k].p.y+=datum+crown*(capHeight+.13f*ridge+Next(r,-.10f,.06f));
                }
                bool any=false;
                void Panel(Vertex peak,Vertex a,Vertex e,bool perimeter)
                {
                    var clipped=Trim(peak,a,e);
                    if(clipped.Count<3)return;any=true;
                    for(int j=1;j<clipped.Count-1;j++){
                        Vector3 A=clipped[0].p,B=clipped[j].p,C=clipped[j+1].p;
                        float slope=Mathf.Abs(Vector3.Cross(B-A,C-A).normalized.y);
                        float elevation=((A.y+B.y+C.y)/3-datum)/crown;
                        Color surface=Color.Lerp(turf,granite,Mathf.InverseLerp(.81f,.45f,slope)*.76f);
                        if(mountain)surface=Color.Lerp(surface,Color.Lerp(b.verge.linear,granite,.65f),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.88f,elevation)));
                        if(mountain && b.title=="Snowfield")surface=Color.Lerp(surface,b.turf.linear,Mathf.InverseLerp(.7f,.95f,elevation));
                        ground.Face(A-pivot,B-pivot,C-pivot,surface*Next(r,.96f,1.025f));
                        Vector3 faceCenter=(A+B+C)/3-pivot;
                        if(elevation<.48f && slope>ledgeScore){ledgeScore=slope;buildingPad=faceCenter;}
                        if(mountain && elevation>.25f && elevation<.82f && r.Next(3)==0){
                            // Exposed beds emerge through the slope and break up its silhouette.
                            for(int n=0;n<3;n++){
                                Vector3 slab=Vector3.Lerp(faceCenter,Vector3.Lerp(A,B,Next(r,.1f,.85f))-pivot,Next(r,.05f,.55f));
                                float width=Next(r,1.1f,3.6f);
                                hazards.Add(new Bounds(slab,Vector3.one*(2*width)));
                                mesh.Shard(slab,width,Color.Lerp(shale,seam,Next(r,.18f,.75f)),r);
                            }
                        }
                        if(elevation<.65f&&slope>.55f&&r.NextDouble()<(dist>170?.14:.28)){
                            float u=Next(r,.14f,.66f),v=Next(r,.1f,1-u);
                            Vector3 pos=A+(B-A)*u+(C-A)*v;
                            GameObject obj=r.Next(4)==0?b.detail:b.tree;
                            if(b.decor.Length>0&&r.Next(5)==0)obj=b.decor[r.Next(b.decor.Length)];
                            props.Add((obj,pos-pivot,Next(r,.72f,1.65f)));
                            if(mountain && obj==b.tree){
                                props.Add((obj,Vector3.Lerp(pos,A,.23f)-pivot,Next(r,.60f,1.18f)));
                                props.Add((b.rocks,Vector3.Lerp(pos,B,.30f)-pivot,Next(r,.75f,1.8f)));
                            }
                        }
                    }
                    for(int j=0;j<clipped.Count;j++){
                        var u=clipped[j];var v=clipped[(j+1)%clipped.Count];
                        bool cut=u.distance==Inner&&v.distance==Inner;
                        bool outer=(u.p==a.p||u.p==e.p||u.distance==Inner)&&(v.p==a.p||v.p==e.p||v.distance==Inner);
                        if(!(perimeter&&outer)&&!cut)continue;
                        var A=u.p-pivot;var B=v.p-pivot;
                        Vector3 Ring(Vector3 t,float f,float drop)=>new Vector3(t.x*f,t.y-drop,t.z*f);
                        var a1=Ring(A,.98f,1.45f);var b1=Ring(B,.98f,1.45f);var a2=Ring(A,.89f,4);var b2=Ring(B,.89f,4);
                        var a3=Ring(A,.64f,depth*.57f);var b3=Ring(B,.64f,depth*.57f);var bottom=new Vector3(radius*.14f,datum-depth,-radius*.10f);
                        mesh.Quad(A,B,b1,a1,turf*.77f);mesh.Quad(a1,b1,b2,a2,soil*Next(r,.85f,1.08f));
                        mesh.Tri(a2,b2,b3,granite);mesh.Tri(a2,b3,a3,Color.Lerp(granite,seam,Next(r,.15f,.65f)));mesh.Tri(a3,b3,bottom,shale*Next(r,.76f,1.08f));
                    }
                }
                for(int k=0;k<rim.Length;k++){
                    int j=(k+1)%rim.Length;
                    Panel(center,upper[k],upper[j],false);
                    Panel(upper[k],knuckle[k],knuckle[j],false);
                    Panel(upper[k],knuckle[j],upper[j],false);
                    Panel(knuckle[k],rim[k],rim[j],true);
                    Panel(knuckle[k],rim[j],knuckle[j],false);
                }
                if(!any)continue;
                var island=mesh.Build(mountain?"Summit island":"Meadow islet",parent,mat).transform;island.localPosition=pivot;
                void PlaceSolid(GameObject model,Vector3 anchor,float scale){
                    var placed=place(model,island,anchor,scale);
                    if(!placed)return;
                    foreach(var render in placed.GetComponentsInChildren<MeshRenderer>()){
                        var bounds=render.bounds;bounds.center-=island.position;hazards.Add(bounds);
                    }
                }
                if(dist>30 && dist<155 && b.rocks){
                    int rockSite=r.Next(rim.Length);
                    if(knuckle[rockSite].distance>Inner+1)
                        PlaceSolid(b.rocks,knuckle[rockSite].p-pivot,Next(r,1,2.6f));
                }
                foreach(var prop in props)if(prop.obj!=b.tree)PlaceSolid(prop.obj,prop.pos,prop.scale);
                if(dist>33&&dist<170&&b.landmark&&r.Next(5)==0 && ledgeScore>.8f)
                    PlaceSolid(b.landmark,buildingPad,Next(r,.85f,1.35f));
                foreach(var prop in props){
                    if(prop.obj!=b.tree)continue;
                    float trunk=prop.scale*.80f;
                    float Cost(Vector3 v){
                        foreach(var bound in hazards)if(MeadowPlanting.Overlaps(bound,v,trunk))return float.PositiveInfinity;
                        if(!ground.TryHeight(v,out _))return float.PositiveInfinity;
                        return .18f*XZ(v).magnitude;
                    }
                    if(!MeadowPlanting.Find(prop.pos,14,Cost,out var foot))continue;
                    foot.y=ground.Height(foot);place(b.tree,island,foot,prop.scale);
                    hazards.Add(new Bounds(foot,Vector3.one*2*trunk));
                }
                if(dist<65||mountain){
                    mesh=new SkyMesh();
                    if(mountain){
                        for(int k=0;k<rim.Length;k+=2){
                            var socket=(rim[k].p-pivot)*.68f;
                            socket.y=datum-depth*Next(r,.41f,.62f);
                            mesh.Shard(socket,Next(r,2.8f,5.4f),Color.Lerp(shale,granite,Next(r,.2f,.7f)),r);
                        }
                    }
                    if(mountain)mesh.Build("Embedded crags",island,mat);
                    if(dist>30&&dist<52&&r.Next(3)!=0)rise(island,pivot,12);
                }
            }
        }
    }
}
