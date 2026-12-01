using System;
using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    public class SkyLandscape
    {
        readonly SkyLayout layout;
        readonly Transform root;
        readonly Material mat;
        readonly Random rand;
        class Lift {public Transform body;public Vector3 top;public float extent,t;public float firstView;public Vector3 previousViewport;}
        readonly List<Lift> lifts=new List<Lift>();
        internal readonly List<Vector3> mountainHazeAreas=new List<Vector3>(); // local X, Z, footprint radius
        readonly Color sand=SkyMesh.Paint("bd9369"),wood=SkyMesh.Paint("92653e");
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rand.NextDouble());
        internal readonly MeadowShelf shelves;
        public SkyLandscape(SkyLayout layout,Transform root,Material mat,int seed,GameObject lodge)
        {
            this.layout=layout;this.root=root;this.mat=mat;rand=new Random(seed^152113);
            var r=layout.route;
            var strip=new SkyMesh();
            shelves=new MeadowShelf(seed,Array.IndexOf(Environment.GetCommandLineArgs(),"-skyReview")>=0);
            var railSnow=new SkyMesh();
            var cliff=new SkyMainCliff(seed,shelves,root);
            var meadowShelf=new SkyMesh();
            Vector3[] previous=null;
            float previousStation=0;

            float phase=Range(0,15);
            float MeadowVerge(float s,int side){
                float broad=Mathf.Sin(s*.117f+side*phase)+.55f*Mathf.Sin(s*.231f-side*phase);
                return 1.45f+1.45f*broad;
            }
            float InitialRim(float s,int side)=>MeadowVerge(s,side)+
                (side<0?16+5*Mathf.PerlinNoise(phase,s*.036f):16+6*Mathf.PerlinNoise(phase+7,s*.032f));
            var basins=new MeadowBasin(layout,seed,InitialRim);
            float VergeDrop(float s,int side,bool green){
                return green?basins.Drop(s,side,1.38f+.71f*Mathf.Sin(s*.129f+side*phase)+.37f*Mathf.Sin(s*.264f-side*phase)):1.15f;
            }
            float Original(float s,int side)=>InitialRim(s,side)-(layout.Theme(s,out _,out _).Procedural?0:MeadowVerge(s,side));
            var verge=new MeadowVergePlacement(layout,basins,Original);
            var coverSeeds=new Random(seed^415763);
            for(float s=12;s<r.Length;s+=Range(9,21)){
                var theme=layout.Theme(s,out _,out _);int side=rand.Next(2)*2-1;
                if(basins.Find(s,side)!=null)continue;
                int groupSize=theme.Procedural?rand.Next(3,7):1;
                for(int j=0;j<groupSize;j++){
                    float station=j==0?s:s+Range(-3.6f,3.6f);
                    if(layout.Theme(station,out _,out _)!=theme)continue;
                    float lateral=Range(13.8f,Original(station,side)-.62f);
                    int geometrySeed=coverSeeds.Next();float size=Range(.59f,1.19f);
                    TreeHabit? tree=null;GameObject model=null;MeadowUnderstory cover=null;
                    if(theme.kingdom){
                        var kit=theme.kingdom;
                        int pick=rand.Next(j==0?10:8);
                        if(pick>=8)tree=(TreeHabit)rand.Next(4);
                        else if(pick<=1)model=kit.stones[rand.Next(kit.stones.Length)];
                        else if(pick==2)model=kit.daisies;
                        else cover=new MeadowUnderstory(pick<6?MeadowCover.Lavender:MeadowCover.RoundShrub,size,geometrySeed);
                    }else if(theme.Cultural){
                        // Stagger groves and breathing spaces along a long single-theme district.
                        float density=.50f+.30f*Mathf.Sin(station*.032f+side);
                        if(coverSeeds.NextDouble()<density)tree=theme.Tree(j,geometrySeed);
                        else cover=new MeadowUnderstory(MeadowCover.Stone,size,geometrySeed);
                    }else{
                        model=rand.Next(3)==0?theme.tree:theme.detail;
                        if(theme.decor.Length>0 && rand.Next(3)==0)model=theme.decor[rand.Next(theme.decor.Length)];
                        if(theme.Seasonal && model==theme.tree){tree=theme.Tree(geometrySeed%4,geometrySeed);model=null;}
                        else if(theme.Frozen && geometrySeed%3==0){cover=new MeadowUnderstory(MeadowCover.BareShrub,size,geometrySeed);model=null;}
                        else if(theme.season==SkyBiome.Climate.Autumn && geometrySeed%4==0){cover=new MeadowUnderstory(MeadowCover.DryShrub,size,geometrySeed);model=null;}
                        else if(theme.Seasonal && model==theme.rocks){cover=new MeadowUnderstory(MeadowCover.Stone,size*1.6f,geometrySeed,theme.Frozen);model=null;}
                    }
                    verge.Add(station,side,lateral,size,Range(0,360),geometrySeed,theme,model,tree,cover);
                }
            }
            verge.Solve();
            var vergeGround=new MeadowGround(null);
            // Start and finish aprons support the full length of the horse.
            int count=Mathf.CeilToInt((r.Length+14)/3);
            for(int i=0;i<=count;i++)
            {
                float s=Mathf.Lerp(-7,r.Length+7,(float)i/count);
                var p=r.Sample(s);
                var theme=layout.Theme(s,out var from,out float t);
                var grass=Color.Lerp(from.turf.linear,theme.turf.linear,t);
                var edge=Color.Lerp(from.verge.linear,theme.verge.linear,t);
                float l=16+5*Mathf.PerlinNoise(phase,s*.036f),h=16+6*Mathf.PerlinNoise(phase+7,s*.032f);
                if(theme.Procedural){l+=MeadowVerge(s,-1);h+=MeadowVerge(s,1);l+=basins.Extra(s,-1,l);h+=basins.Extra(s,1,h);}
                Vector3 Point(float x,float y)=>p.position+p.right*x+Vector3.up*y;
                var row=new[]{Point(-l,-VergeDrop(s,-1,theme.Procedural)),Point(-12,0),Point(-10.1f-.8f*Mathf.Sin(s*.37f),0),Point(10.1f+.85f*Mathf.Sin(s*.29f),0),Point(12,0),Point(h,-VergeDrop(s,1,theme.Procedural))};
                Color[] palette={grass,edge,sand,edge,grass};palette[2].a=.5f;
                cliff.Row(theme.Procedural?meadowShelf:strip,row[0],row[5],p.tangent,grass,i==count,theme);
                if(i==0||i==count)strip.Quad(row[0],row[1],row[4],row[5],grass*.75f);
                if(previous!=null)
                {
                    for(int k=0;k<palette.Length;k++){
                        int side=k==0?-1:1;
                        if(theme.Procedural&&(k==0||k==4)){
                            int inner=k==0?1:4,outer=k==0?0:5;
                            if(basins.Cut(strip,palette[k],previous[inner],previous[outer],row[inner],row[outer],previousStation,s,side))continue;
                        }
                        if(k==0 || k==4){
                            vergeGround.Face(previous[k],previous[k+1],row[k+1],palette[k]);
                            vergeGround.Face(previous[k],row[k+1],row[k],palette[k]);
                        }
                        strip.Quad(previous[k],previous[k+1],row[k+1],row[k],palette[k]);
                    }
                    for(int k=1;k<=4;k+=3)
                    {
                        var a=previous[k];var b=row[k];
                        if(i%2==0)strip.Beam(b,b+Vector3.up*1.12f,.09f,wood);
                        float step=(r.Length+14)/count;
                        if(layout.Theme(s-step*.5f,out _,out _).Frozen){
                            var before=(previous[4]-previous[1]).normalized;var after=(row[4]-row[1]).normalized;
                            bool capStart=i==1 || !layout.Theme(s-step*1.5f,out _,out _).Frozen;
                            bool capEnd=i==count || !layout.Theme(s+step*.5f,out _,out _).Frozen;
                            foreach(float y in new[]{.48f,.90f})
                                SnowRail(strip,railSnow,a,b,before,after,i,k,y,capStart,capEnd);
                            if(i%2==0)SnowPost(railSnow,b+Vector3.up*1.12f,after);
                        }else foreach(float y in new[]{.48f,.90f})strip.Beam(a+Vector3.up*y,b+Vector3.up*y,.062f,wood);
                    }
                }

                if(theme.scatterLeaves){
                    for(int j=0;j<12;j++){
                        var leaf=Point((j%2==0?-1:1)*Range(9.7f,12),.02f)+p.tangent*Range(-1.5f,1.5f);
                        float size=Range(.055f,.17f);
                        strip.Tri(leaf,leaf+p.right*size,leaf+p.tangent*size*2,j%3==0?SkyMesh.Paint("db913b"):SkyMesh.Paint("a65630"));
                    }
                }
                previous=row;
                previousStation=s;
                if((i+1)%60==0||i==count){strip.Build("Island shelf",root,mat);strip=new SkyMesh();}
            }
            if(railSnow.Points.Count>0)railSnow.Build("Fence snow",root,mat);
            var meadow=Array.Find(layout.zones.ToArray(),z=>z.theme.Procedural).theme;
            verge.Dress(root,vergeGround,meadowShelf);
            if(meadow && meadow.Rock)meadowShelf.Build("Meadow rock outcrops",root,meadow.Rock);
            basins.Dress(root,mat,meadowShelf);
            void LiftIsland(Transform body,Vector3 top,float extent){lifts.Add(new Lift{body=body,top=top,extent=extent});}
            var islands=new MeadowIslands(layout,root,seed,LiftIsland,shelves);
            islands.Generate();
            foreach(var island in islands.plans)
                if(island.giant)mountainHazeAreas.Add(new Vector3(island.center.x,island.center.z,island.radius));
            if(layout.zones.Exists(z=>!z.theme.Procedural))new SkyIslandField(layout,seed).Generate(root,mat,SpawnProp,LiftIsland,islands.Reserved);
            if(shelves.samples!=null){
                int shrubs=0,lavender=0,sites=0;
                foreach(var bank in islands.plans){
                    for(int j=0;j<bank.features.Count;j++){
                        var obj=bank.features[j];sites++;
                        if(bank.biome.Seasonal && (obj.cover!=null && obj.cover.kind!=MeadowCover.Stone && obj.cover.kind!=(bank.biome.Frozen?MeadowCover.BareShrub:MeadowCover.DryShrub) ||
                           obj.tree>=0 && obj.tree!=(int)bank.biome.Tree(0,obj.seed) && obj.tree!=(int)bank.biome.Tree(1,obj.seed) && !(bank.biome.season==SkyBiome.Climate.Autumn && obj.tree==(int)TreeHabit.GiantMaple) ||
                           obj.model && !bank.biome.IsBuilding(obj.model) && obj.model!=bank.biome.landmark && Array.IndexOf(bank.biome.decor,obj.model)<0))
                            throw new InvalidOperationException("Foreign decoration in "+bank.biome.title);
                        if(obj.print.area<=0 || !obj.print.Fits(obj.position,bank.original))throw new InvalidOperationException("Object outside original meadow");
                        for(int k=0;k<j;k++){
                            var other=bank.features[k];
                            if(obj.print.Overlaps(obj.position,other.print,other.position,0))throw new InvalidOperationException("Overlapping meadow footprints");
                        }
                        if(obj.cover?.kind==MeadowCover.RoundShrub)shrubs++;
                        if(obj.cover?.kind==MeadowCover.Lavender)lavender++;
                    }
                }
                Debug.Log($"MEADOW_PLANTING originalSites={sites} shoulderShrubs={verge.shrubs} shoulderLavender={verge.lavender} islandShrubs={shrubs} islandLavender={lavender}");
            }
            foreach(var zone in layout.zones)if(zone.theme.season==SkyBiome.Climate.Shrine)
                CulturalLandmark.RaceGates(root,layout.route,zone,mat);
            BuildRunningSurface(r);
            Gate(0,lodge);Gate(r.Length,lodge);
            int shiftedIslandTrees=0;
            foreach(var plan in islands.plans)shiftedIslandTrees+=plan.relocatedTrees;
            Debug.Log($"SKY_TREE_SITES shiftedShoulder={verge.shiftedTrees} shiftedIslands={shiftedIslandTrees}");
        }
        void BuildRunningSurface(HorseRoute route)
        {
            int steps=Mathf.CeilToInt((route.Length+14)/2);
            var vertices=new Vector3[(steps+1)*2];
            var indices=new int[steps*6];
            for(int i=0;i<=steps;i++){
                var sample=route.Sample(Mathf.Lerp(-7,route.Length+7,i/(float)steps));
                int k=i*2;
                vertices[k]=sample.position-sample.right*route.HalfWidth;
                vertices[k+1]=sample.position+sample.right*route.HalfWidth;
                if(i==steps)break;
                int t=i*6;indices[t]=k;indices[t+1]=k+2;indices[t+2]=k+1;
                indices[t+3]=k+1;indices[t+4]=k+2;indices[t+5]=k+3;
            }
            var go=new GameObject("Equestrian running surface");go.transform.SetParent(root,false);
            var mesh=new Mesh{name="24 m course collider",vertices=vertices,triangles=indices};
            go.AddComponent<MeshCollider>().sharedMesh=mesh;go.AddComponent<HorseGroundSurface>();go.AddComponent<SkyMeshLifetime>().mesh=mesh;
        }
        void Prop(GameObject prefab,Transform parent,Vector3 pos,float scale)
            =>SpawnProp(prefab,parent,pos,scale);
        Transform SpawnProp(GameObject prefab,Transform parent,Vector3 pos,float scale)
        {
            if(!prefab)return null;
            var t=UnityEngine.Object.Instantiate(prefab,parent).transform;t.localPosition=pos;t.localRotation=Quaternion.Euler(0,Range(0,360),0)*prefab.transform.localRotation;t.localScale*=scale;return t;
        }
        void Gate(float s,GameObject lodge)
        {
            var p=layout.route.Sample(s);var g=new SkyMesh();
            var theme=layout.Theme(s,out _,out _);
            Color accent=s==0?SkyMesh.Paint("348782"):SkyMesh.Paint("ce6a40");
            for(int side=-1;side<=1;side+=2)
            {
                var foot=p.position+p.right*side*12.6f;g.Beam(foot,foot+Vector3.up*5,.25f,wood);
                if(s>0 && !theme.Frozen)Prop(lodge,root,foot+p.right*side*3-Vector3.up*.58f,1);
            }
            var a=p.position-p.right*12.8f+Vector3.up*4.9f;var b=a+p.right*25.6f;
            g.Beam(a,b,.17f,wood);
            for(int i=0;i<18;i++){var x=Vector3.Lerp(a,b,i/18f);g.Tri(x,x+p.right*1.35f,x+p.right*.68f-Vector3.up*.85f,i%2==0?accent:Color.white);}
            for(int i=0;i<24;i++) for(int j=0;j<2;j++){var x=p.position+p.right*(i-12)+p.tangent*j*.6f+Vector3.up*.018f;g.Quad(x,x+p.right,x+p.right+p.tangent*.6f,x+p.tangent*.6f,(i+j)%2==0?Color.white:accent);}
            g.Build(s==0?"Start":"Finish",root,mat);
        }
        static readonly Color snowTop=SkyMesh.Paint("f1f8ff"),snowEdge=SkyMesh.Paint("cadde9");
        // The timber sides and the snow share their seam. There is no buried
        // timber lid to pierce the snow on a bend or where the drift thins out.
        void SnowRail(SkyMesh timber,SkyMesh snow,Vector3 a,Vector3 b,Vector3 rightA,Vector3 rightB,
                      int row,int side,float y,bool capStart,bool capEnd){
            Vector3[] Section(Vector3 point,Vector3 right,int i){
                float wave=Mathf.Sin(i*.79f+side+y*7);
                const float halfWidth=.062f;
                float brim=.091f+.008f*wave;
                Vector3 At(float across,float height)=>point+right*across+Vector3.up*(y+height);
                return new[]{At(-halfWidth,-halfWidth),At(halfWidth,-halfWidth),
                    At(halfWidth,.040f),At(brim,.035f),At(brim,.084f+.007f*wave),
                    At(.009f*wave,.133f+.015f*Mathf.Sin(i*1.18f+side+y)),
                    At(-brim,.084f-.007f*wave),At(-brim,.035f),At(-halfWidth,.040f)};
            }
            var first=Section(a,rightA,row-1);var last=Section(b,rightB,row);
            for(int i=0;i<first.Length;i++){
                int j=(i+1)%first.Length;
                bool wooden=i<2 || j==0;
                var mesh=wooden?timber:snow;
                mesh.Quad(first[i],last[i],last[j],first[j],wooden?wood:i==4 || i==5?snowTop:snowEdge);
            }
            void Cap(Vector3[] v){
                timber.Quad(v[0],v[1],v[2],v[8],wood);
                var center=(v[4]+v[6])*.5f;
                for(int i=2;i<8;i++)snow.Tri(center,v[i],v[i+1],snowEdge);
                snow.Tri(center,v[8],v[2],snowEdge);
            }
            if(capStart)Cap(first);
            if(capEnd)Cap(last);
        }
        static void SnowPost(SkyMesh mesh,Vector3 basePoint,Vector3 right){
            var forward=Vector3.Cross(right,Vector3.up);
            var ring=new Vector3[6];
            for(int i=0;i<6;i++){
                float a=i*Mathf.PI/3;
                ring[i]=basePoint+(right*Mathf.Cos(a)+forward*Mathf.Sin(a))*.16f+Vector3.up*.035f;
            }
            for(int i=0;i<6;i++){
                var a=ring[i];var b=ring[(i+1)%6];
                mesh.Tri(a,b,basePoint+right*.018f+Vector3.up*.121f,snowTop);
                mesh.Quad(a,b,b-Vector3.up*.047f,a-Vector3.up*.047f,snowEdge);
            }
        }

        // Record the first route station at which the resting island enters this
        // lens. The same station then yields the same pose in either scrub direction.
        internal void IndexSightlines(int mode,float fov,float aspect){
            foreach(var island in lifts)island.firstView=float.PositiveInfinity;
            float tan=Mathf.Tan(fov*Mathf.Deg2Rad*.5f);
            for(float s=0;s<layout.route.Length+2;s+=2){
                var pose=SkyCourseObserver.Pose(layout.route,Mathf.Min(s,layout.route.Length),mode);
                var inv=Quaternion.Inverse(pose.rotation);
                foreach(var island in lifts){
                    if(!float.IsPositiveInfinity(island.firstView))continue;
                    var v=inv*(root.TransformPoint(island.top)-pose.position);
                    if(v.z<=0 || v.z>155+island.extent)continue;
                    if(Mathf.Abs(v.x)<=tan*v.z*aspect+island.extent && Mathf.Abs(v.y)<=tan*v.z+island.extent)
                        island.firstView=s;
                }
            }
        }
        internal void ScrubIslands(float station){
            foreach(var island in lifts){
                float t=float.IsPositiveInfinity(island.firstView)?0:Mathf.InverseLerp(island.firstView-11,island.firstView+8,station);
                island.body.localPosition=island.top-Vector3.up*((1-Mathf.SmoothStep(0,1,t))*Mathf.Max(10,island.extent*2));
            }
        }
        public void Reveal(Camera cam,float dt,bool jump)
        {
            foreach(var item in lifts)
            {
                var v=cam.WorldToViewportPoint(item.top);
                float halfHeight=Mathf.Max(1,v.z)*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
                float pad=item.extent/(2*halfHeight);
                bool InView(Vector3 uv)=>uv.z>0 && uv.z<cam.farClipPlane+item.extent &&
                    uv.x>-pad/cam.aspect && uv.x<1+pad/cam.aspect && uv.y>-pad && uv.y<1+pad;
                bool visible=InView(v);
                if(jump)item.t=visible?1:0;
                else if(dt>0)
                {
                    Vector3 ahead=v+(v-item.previousViewport)*(.65f/dt);
                    if(visible && item.t==0)item.t=.52f;
                    if(item.t>0||InView(ahead))item.t=Mathf.Min(1,item.t+dt/1.1f);
                }
                item.previousViewport=v;
                item.body.localPosition=item.top+Vector3.down*(1-Mathf.SmoothStep(0,1,item.t))*Mathf.Max(10,item.extent*2);
            }
        }
    }
}
