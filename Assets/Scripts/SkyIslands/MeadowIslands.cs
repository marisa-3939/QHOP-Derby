using System;
using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    // Plateau tops have a thin sod lip. Staggered rock corners descend into a short
    // offset keel, giving each island a different profile from road and side views.
    internal sealed class MeadowIslands
    {
        readonly Transform world;
        readonly SkyLayout layout;
        readonly Random random;
        readonly Dictionary<GameObject,MeadowFootprint> prints=new Dictionary<GameObject,MeadowFootprint>();
        readonly Action<Transform,Vector3,float> rise;
        readonly MeadowShelf shelves;

        static Color Ink(string hex)=>SkyMesh.Paint(hex);
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        public MeadowIslands(SkyLayout layout,Transform world,int seed,Action<Transform,Vector3,float> rise,MeadowShelf shelves=null)
        {this.shelves=shelves??new MeadowShelf(seed,false);this.layout=layout;this.world=world;random=new Random(seed^736169);this.rise=rise;}
        GameObject Pick(GameObject[] choices)=>choices[random.Next(choices.Length)];
        static Transform Place(GameObject model,Transform parent,Vector3 position,Vector3 scale,float yaw)
        {
            var t=UnityEngine.Object.Instantiate(model,parent,false).transform;t.localPosition=position;
            t.localRotation=Quaternion.Euler(0,yaw,0)*model.transform.localRotation;t.localScale=Vector3.Scale(t.localScale,scale);return t;
        }
        // Planning is also used by the multi-seed audit, before any GameObjects exist.
        internal sealed class Plan
        {
            public int seed,spill=-1,relocatedTrees; public float station,depth,bias,radius; public Vector2 size;
            public Vector3 center,hub; public Quaternion heading; public SkyBiome biome; public MeadowKingdom kit=>biome.kingdom;
            public Vector3[] rim,shore,original,unpadded; public float waterLevel; public bool skyLake,forest,giant,satellite;
            public int stairDirection;
            public bool procession=>stairDirection!=0;
            public bool HasBuilding=>features.Exists(f=>biome.IsBuilding(f.model));
            public int farmShape=-1;public bool farm=>farmShape>=0;
            public readonly List<Feature> features=new List<Feature>();
        }
        internal struct Feature {
            public Vector3 position;public GameObject model;public Vector3[] footprint;public float radius,size,yaw;
            public int tree,seed;public bool stone,extraTree;public AutumnWheat wheat;public WinterCamp camp;
            public MeadowFootprint print;public MeadowUnderstory cover;
            // Sample from the edge of the placed, rotated foundation. Small fruit
            // trees can stand closer; a broad old crown needs more open ground.
            public bool WithinBuildingSetback(Vector3 site,TreeHabit habit,float treeSize){
                float gap=2f*treeSize;
                if(habit!=TreeHabit.Apple && habit!=TreeHabit.Pear){
                    gap+=Mathf.Clamp(2f+print.radius*.55f,3f,5.5f);
                    if(habit==TreeHabit.ElderOak || habit==TreeHabit.GiantMaple)gap+=3f*treeSize;
                }
                return print.Near(site-position,gap);
            }
        }
        internal const float TrackClearance=30f;
        public readonly List<Plan> plans=new List<Plan>();
        readonly List<Vector3> road=new List<Vector3>();
        static List<Vector3> ClipWedge(List<Vector3> polygon,Vector3 ray,float sign){
            var kept=new List<Vector3>();
            if(polygon.Count==0)return kept;
            var prev=polygon[polygon.Count-1];float a=sign*Cross(ray,prev);
            foreach(var point in polygon){
                float b=sign*Cross(ray,point);
                if((a<0)!=(b<0))kept.Add(Vector3.Lerp(prev,point,a/(a-b)));
                if(b>=0)kept.Add(point);
                prev=point;a=b;
            }
            return kept;
        }
        public void PlanCourse(){
            for(float s=0;s<layout.route.Length+3;s+=3)road.Add(layout.route.Sample(Mathf.Min(s,layout.route.Length)).position);
            var green=layout.zones.FindAll(z=>z.theme.Procedural);
            if(green.Count==0)return;
            // Claim the two flanking stairways first. With the short S bends a
            // centrepiece reserved first can force both stairs behind its rock.
            foreach(var zone in green)if(zone.theme.season==SkyBiome.Climate.Shrine)ReserveTorii(zone);
            foreach(var zone in green)if(zone.theme.Frozen || zone.theme.Cultural)ReserveLandmark(zone);
            int giantCount=plans.Count;
            var host=green[random.Next(green.Count)];
            // Reserve the landmark water surface before filling the neighboring airspace.
            for(int i=0;i<320 && plans.Count==giantCount;i++)TryIsland(host,true,false);
            if(plans.Count==giantCount)foreach(var zone in green)
                for(int i=0;i<256 && plans.Count==giantCount;i++)TryIsland(zone,true,false);
            if(plans.Count==giantCount)throw new System.InvalidOperationException("No visible sky lake site along the meadow");
            foreach(var climate in new[]{SkyBiome.Climate.Autumn,SkyBiome.Climate.Winter}){
                var zones=green.FindAll(z=>z.theme.season==climate);
                if(zones.Count==0 || plans.Exists(p=>p.biome.season==climate && p.skyLake))continue;
                int before=plans.Count;
                for(int i=0;i<320 && plans.Count==before;i++)TryIsland(zones[i%zones.Count],true,false);
            }
            foreach(var zone in green){
                if(!zone.theme.autumnMill)continue;
                int firstShape=random.Next(3),stride=random.Next(1,3);
                int farms=Mathf.Max(1,Mathf.RoundToInt((zone.end-zone.start)/290));
                for(int j=0;j<farms;j++){
                    float slotStart=Mathf.Lerp(zone.start,zone.end,j/(float)farms);
                    float slotEnd=Mathf.Lerp(zone.start,zone.end,(j+1f)/farms);
                    var water=plans.Find(q=>q.biome==zone.theme && q.shore!=null && q.station>=slotStart && q.station<slotEnd);
                    int before=plans.Count;
                    for(int attempt=0;attempt<80 && plans.Count==before;attempt++){
                        float s=Mathf.Lerp(zone.start,zone.end,(j+Range(.15f,.85f))/farms);
                        float offset=(random.Next(2)*2-1)*Range(56,82);
                        float radius=Range(13,18);
                        var neighbour=attempt<18?water:null;
                        if(neighbour!=null){
                            var f=layout.route.Sample(neighbour.station);
                            float separation=neighbour.radius+radius*Range(1.26f,1.50f)+Range(3,6);
                            s=neighbour.station+(attempt%2==0?1:-1)*separation;
                            if(s<zone.start+10 || s>zone.end-10)continue;
                            offset=Vector3.Dot(neighbour.center-f.position,f.right);
                            offset=Mathf.Sign(offset)*Mathf.Max(TrackClearance+radius*1.4f+2,Mathf.Abs(offset)+Range(-4,6));
                        }
                        PlaceIsland(zone,s,radius,offset,false,false,false,(firstShape+j*stride)%3,neighbour);
                    }
                }
            }
            for(int i=1;i<layout.zones.Count;i++){
                var before=layout.zones[i-1];var after=layout.zones[i];
                if(!before.theme.Procedural || !after.theme.Procedural || before.theme.season==after.theme.season)continue;
                PlaceAcrossBoundary(before,after,1);
                PlaceAcrossBoundary(after,before,-1);
            }
            // Reserve some canopy-sized sites between the water landmarks and farms.
            foreach(var zone in green){
                int bands=Mathf.Max(1,Mathf.RoundToInt((zone.end-zone.start)/185));
                for(int j=0;j<bands;j++){
                    int before=plans.Count;
                    for(int attempt=0;attempt<36 && plans.Count==before;attempt++){
                        float s=Mathf.Lerp(zone.start,zone.end,(j+Range(.10f,.90f))/bands);
                        float lateral=(random.Next(2)*2-1)*Range(54,89);
                        PlaceIsland(zone,s,Range(10,17),lateral,false,false,false,forest:true);
                    }
                }
            }
            foreach(var zone in green){
                int count=Mathf.Max(5,Mathf.RoundToInt((zone.end-zone.start)/12));
                for(int i=0;i<count*2;i++)TryIsland(zone,false,i==0);
            }
            // Fill gaps only after landmarks have claimed their footprints. Stagger
            // both sides and try several lateral positions within each station band.
            foreach(var zone in green){
                for(int side=-1;side<=1;side+=2){
                    for(float s=zone.start+Range(7,19);s<zone.end-5;s+=Range(16,25)){
                        float radius=Range(4.3f,7.5f);
                        float bestClearance=0,bestStation=0,bestOffset=0;
                        for(int attempt=0;attempt<5;attempt++){
                            float station=Mathf.Clamp(s+Range(-6,6),zone.start+4,zone.end-4);
                            var f=layout.route.Sample(station);
                            float offset=side*Range(TrackClearance+radius+2,91);
                            var site=f.position+f.right*offset;
                            float clearance=Mathf.Abs(offset)-TrackClearance;
                            foreach(var p in plans)
                                clearance=Mathf.Min(clearance,Flat(p.center-site)-p.radius-2);
                            if(clearance<=bestClearance)continue;
                            bestClearance=clearance;bestStation=station;bestOffset=offset;
                        }
                        if(bestClearance>radius)
                            PlaceIsland(zone,bestStation,radius,bestOffset,false,false,true);
                    }
                }
            }
            foreach(var zone in green)if(zone.theme.kingdom)PlantElders(zone);
            if(layout.MetresPerUnit>1)Skyline();
        }

        // Reserve a layered skyline specifically on the side visible in a race.
        // Use actual XZ clearance, including the bend and the islands already planned.
        void Skyline(){
            var rng=new Random(plans[0].seed ^ 31789);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            for(int row=0;row<3;row++){
                float step=row==0?20:row==1?37:31;
                for(float s=-65+R(0,step);s<layout.route.Length+72;s+=step*R(.84f,1.17f)){
                    for(int attempt=0;attempt<12;attempt++){
                        float at=s+R(-.48f,.48f)*step;
                        var f=layout.route.Sample(at);
                        var theme=layout.Theme(at,out _,out _);
                        float r=row==0?R(5.8f,10.8f):row==1?R(12,21):R(8,16);
                        float offset=row==0?R(43,77):row==1?R(96,149):R(158,224);
                        float y=row==0?R(-8,2):row==1?R(-9,3):R(-4,7);
                        var center=f.position-f.right*offset+Vector3.up*y;
                        if(row==0 && plans.Exists(q=>q.giant && Mathf.Abs(q.station-at)<r+24))continue;
                        if(road.Exists(v=>Flat(v-center)<TrackClearance+r+1) ||
                            plans.Exists(q=>Flat(q.center-center)<q.radius+r+2.5f))continue;
                        var ring=new Vector3[13];
                        for(int i=0;i<ring.Length;i++){
                            var dir=Dir(2*Mathf.PI*i/ring.Length);
                            ring[i]=new Vector3(dir.x*.82f,0,dir.z)*(r*R(.89f,1));
                        }
                        var heading=Quaternion.LookRotation(-f.tangent,Vector3.up);
                        plans.Add(new Plan{satellite=true,biome=theme,station=at,center=center,seed=rng.Next(),
                            size=new Vector2(.82f*r,r),radius=r,depth=r*R(.79f,1.29f),
                            heading=heading,rim=ring,original=ring,unpadded=ring});
                        break;
                    }
                }
            }
        }

        void ReserveTorii(SkyLayout.Zone zone){
            float middle=(zone.start+zone.end)*.5f;
            var axis=layout.route.Sample(middle);
            int pairs=Mathf.Clamp(Mathf.RoundToInt((zone.end-zone.start)/68),1,4);
            int groups=2*pairs;
            for(int j=0;j<groups;j++){
                float side=j%2==0?-1:1;
                float shift=side*(28f+((zone.end-zone.start)*.44f-28f)*(j/2)/Mathf.Max(1,pairs-1));
                float station=middle+shift;
                float radius=Range(9.25f,10.85f);
                var f=layout.route.Sample(station);
                for(int k=0;k<18;k++){
                    float offset=TrackClearance+radius+2+k*3;
                    var center=f.position-f.right*offset+Vector3.up*(2.1f-(j%2)*1.5f+(j/2%2)*2.5f);
                    // The pair beside the shrine frames the steps even on the
                    // inside of a turn, where adjacent surface normals converge.
                    if(j<2)center+=axis.tangent*(shift-Vector3.Dot(center-axis.position,axis.tangent));
                    if(road.Exists(v=>Flat(v-center)<TrackClearance+radius) ||
                       plans.Exists(q=>Flat(q.center-center)<q.radius+radius+2))continue;
                    var ring=new Vector3[14];
                    for(int i=0;i<ring.Length;i++){
                        var dir=Dir(2*Mathf.PI*i/ring.Length);
                        ring[i]=VignettePoint(dir,radius*Range(.92f,1));
                    }
                    plans.Add(new Plan{stairDirection=side<0?1:-1,biome=zone.theme,station=station,center=center,seed=random.Next(),
                        size=new Vector2(radius*.84f,radius),radius=radius,depth=radius*1.28f,
                        heading=Quaternion.LookRotation(j<2?-axis.tangent:-f.tangent,Vector3.up),rim=ring,original=ring,unpadded=ring});
                    break;
                }
            }
            Vector3 VignettePoint(Vector3 d,float r)=>new Vector3(d.x*.84f*r,0,d.z*r);
        }

        void ReserveLandmark(SkyLayout.Zone zone){
            float station=Mathf.Lerp(zone.start,zone.end,Range(.45f,.55f));
            var frame=layout.route.Sample(station);
            float radius=zone.theme.Cultural?Range(33,37):Range(36,42);
            random.Next(2); // preserve the legacy seed sequence after the old side draw
            const int side=-1;
            var p=new Plan{giant=true,seed=random.Next(),station=station,biome=zone.theme,
                heading=Quaternion.Euler(0,Range(0,360),0),size=new Vector2(radius,radius*Range(.77f,.91f)),depth=radius*Range(.59f,.77f)};
            var rim=new Vector3[28];float phase=Range(0,6.28f);
            for(int i=0;i<rim.Length;i++){
                float a=(i+Range(-.13f,.13f))*2*Mathf.PI/rim.Length;
                float shape=1+.09f*Mathf.Cos(3*a+phase)+.065f*Mathf.Sin(5*a-phase)+Range(-.035f,.035f);
                rim[i]=Vector3.Scale(Dir(a),new Vector3(p.size.x,0,p.size.y))*shape;
                p.radius=Mathf.Max(p.radius,Flat(rim[i]));
            }
            p.rim=p.original=p.unpadded=rim;
            float offset=zone.theme.Cultural?Range(71,76):Range(112,128);
            if(zone.theme.season==SkyBiome.Climate.Shrine)offset+=18;
            float gap=zone.theme.Cultural?TrackClearance+1:62;
            // Keep the skyline inside the upper third of the right-side camera.
            float drop=zone.theme.season==SkyBiome.Climate.Bamboo?12.8f:zone.theme.Cultural?9.6f:radius*.69f;
            if(zone.theme.season==SkyBiome.Climate.Osaka)drop=12.4f;
            for(;;offset+=6){
                p.center=frame.position+frame.right*(side*offset)+Vector3.down*drop;
                if(!road.Exists(v=>Flat(v-p.center)<p.radius+gap) &&
                   !plans.Exists(q=>Flat(q.center-p.center)<q.radius+p.radius+4))break;
            }
            if(p.biome.Cultural)p.heading=Quaternion.LookRotation(frame.tangent*side,Vector3.up);
            plans.Add(p);
        }

        void PlaceAcrossBoundary(SkyLayout.Zone source,SkyLayout.Zone host,int direction){
            float reach=Mathf.Min(45,(host.end-host.start)*.22f);
            float edge=direction>0?host.start:host.end;
            int count=plans.Count,target=count+random.Next(1,3);
            for(int attempt=0;attempt<40 && plans.Count<target;attempt++){
                float station=edge+direction*reach*Range(.22f,1);
                PlaceIsland(source,station,Range(4.8f,8),Range(43,83)*(random.Next(2)==0?-1:1),false,false,false);
            }
        }

        static float ElderScale(Feature f)=>Mathf.Lerp(.90f,1.04f,Mathf.InverseLerp(.66f,1.16f,f.size));
        void PlantElders(SkyLayout.Zone zone){
            // Promote a solitary tree on a dry island. Reuse the planned trunk
            // position so the route, lakes, landmarks and island outlines replay.
            float last=float.NegativeInfinity;
            for(float station=zone.start+Mathf.Min(48,(zone.end-zone.start)*.48f);station<zone.end;station+=142){
                Plan best=null;float bestScore=85;Vector3 bestFoot=default;
                foreach(var p in plans){
                    if(p.biome!=zone.theme || p.station<zone.start || p.station>=zone.end || p.station-last<90 || p.shore!=null ||
                       p.radius<3.4f || p.radius>16f)continue;
                    int first=p.features.FindIndex(f=>f.tree>=0);
                    if(first<0 || p.features.FindIndex(first+1,f=>f.tree>=0)>=0)continue;
                    float score=Mathf.Abs(p.station-station);
                    if(score>=bestScore)continue;
                    var chosen=p.features[first];var original=chosen.position;
                    var elderPrint=MeadowTree.GroundPrint(TreeHabit.ElderOak,chosen.seed,chosen.yaw,ElderScale(chosen));

                    float Cost(Vector3 v){
                        if(MeadowPlanting.EdgeClearance(v,p.original)<elderPrint.radius+.66f || Blocked(p.features,v,elderPrint,first,1.8f*ElderScale(chosen)))return float.PositiveInfinity;
                        foreach(var structure in p.features)
                            if(p.biome.IsBuilding(structure.model) && structure.WithinBuildingSetback(v,TreeHabit.ElderOak,ElderScale(chosen)))return float.PositiveInfinity;
                        return .18f*Flat(v);
                    }
                    if(!MeadowPlanting.Find(original,p.radius*2,Cost,out var foot))continue;
                    best=p;bestScore=score;bestFoot=foot;
                }
                if(best==null)continue;
                int index=best.features.FindIndex(f=>f.tree>=0);
                var tree=best.features[index];
                if(tree.position!=bestFoot)best.relocatedTrees++;
                tree.position=bestFoot;tree.tree=(int)TreeHabit.ElderOak;
                tree.size=ElderScale(tree);
                tree.print=MeadowTree.GroundPrint(TreeHabit.ElderOak,tree.seed,tree.yaw,tree.size);tree.radius=tree.print.radius;
                best.features[index]=tree;
                FinishOutline(best);
                last=best.station;
            }
        }
        void TryIsland(SkyLayout.Zone zone,bool sky,bool pond){
            float s=Range(zone.start+8,zone.end-8);
            float r=sky?Range(14,21):pond?Range(13,19):Mathf.Lerp(7,26,Mathf.Pow(Range(0,1),1.16f));
            float offset=(random.Next(2)*2-1)*(r*.6f+(sky?Range(34,50):Range(32,94)));
            PlaceIsland(zone,s,r,offset,sky,pond,false);
        }
        void PlaceIsland(SkyLayout.Zone zone,float s,float r,float offset,bool sky,bool pond,bool small,int farmShape=-1,Plan neighbour=null,bool forest=false){
            var f=layout.route.Sample(s);
            foreach(var site in plans){
                if(!site.giant || !site.biome.Cultural || Mathf.Abs(site.station-s)>32+r)continue;
                float side=Vector3.Dot(site.center-f.position,f.right);
                if(side*offset>0 && Mathf.Abs(offset)<Mathf.Abs(side))return;
            }
            var plan=new Plan{seed=random.Next(),station=s,biome=zone.theme,skyLake=sky,farmShape=farmShape,forest=forest,
                center=f.position+f.right*offset+Vector3.up*(sky?Range(-5,-1):small?Range(-11,2):Range(-12,11)),
                heading=Quaternion.Euler(0,Range(0,360),0),size=new Vector2(r,r*Range(.72f,1.18f)),
                depth=r*Range(.85f,1.48f),bias=Range(.06f,.98f)};
            if(sky && !RideView(zone,plan.center))return;
            if(offset>0)plan.center.y=Mathf.Min(plan.center.y,f.position.y-6);
            if(neighbour!=null)plan.center.y=neighbour.center.y+Range(-2,2);
            bool adjacentLake=neighbour!=null || plan.farm && plans.Exists(q=>q.shore!=null && Mathf.Abs(plan.center.y-q.center.y)<8 &&
                Flat(q.center-plan.center)<q.radius+r+16);
            Outline(plan,plan.farm?!adjacentLake:pond||sky||(r>7 && random.NextDouble()<.28));
            if(plan.rim==null || forest && plan.features.FindAll(x=>x.tree>=0).Count<6)return;
            if(plan.farm && (!plan.features.Exists(x=>x.wheat!=null) || (plan.shore==null && !LakeNextDoor(plan))))return;
            // The circumcircle of the finished, locally expanded polygon is a conservative clearance bound.
            foreach(var v in road)if(Flat(v-plan.center)<plan.radius+TrackClearance+.1f)return;
            foreach(var other in plans)if(Flat(other.center-plan.center)<other.radius+plan.radius+2)return;
            plans.Add(plan);
        }
        internal bool LakeNextDoor(Plan p){
            foreach(var q in plans){
                if(q==p || q.shore==null || Mathf.Abs(q.center.y-p.center.y)>8 || Flat(q.center-p.center)>p.radius+q.radius+18)continue;
                foreach(var v in p.rim){
                    var local=Quaternion.Inverse(q.heading)*(p.center+p.heading*v-q.center);
                    if(MeadowPlanting.EdgeClearance(local,q.rim)>=-18)return true;
                }
            }
            return false;
        }
        bool RideView(SkyLayout.Zone zone,Vector3 center){
            for(float s=zone.start;s<zone.end;s+=5){
                var f=layout.route.Sample(s);
                var target=f.position+Vector3.up*1.4f;
                var eye=target+f.right*14-f.tangent*21+Vector3.up*10.5f;
                var rotation=Quaternion.LookRotation(target+f.tangent*6-eye);
                var v=Quaternion.Inverse(rotation)*(center-eye);
                if(v.z>18 && v.z<115 && Mathf.Abs(v.x)<v.z*.61f && Mathf.Abs(v.y)<v.z*.30f && eye.y>center.y+4)return true;
            }
            return false;
        }
        static float Flat(Vector3 p)=>new Vector2(p.x,p.z).magnitude;
        static Vector3 Dir(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        static float Cross(Vector3 a,Vector3 b)=>a.x*b.z-a.z*b.x;
        static bool Blocked(List<Feature> accepted,Vector3 position,MeadowFootprint print,int skip=-1,float trunkClearance=0){
            for(int i=0;i<accepted.Count;i++){
                if(i==skip)continue;
                var other=accepted[i];
                if(print.Overlaps(position,other.print,other.position,.30f))return true;
                if(other.stone && trunkClearance>0 && other.print.Near(position-other.position,trunkClearance))return true;
            }
            return false;
        }
        MeadowFootprint ModelPrint(GameObject model){
            if(!prints.TryGetValue(model,out var print))prints[model]=print=MeadowFootprint.Measure(model);
            return print;
        }
        void Outline(Plan p,bool lake){
            var rng=new Random(p.seed);
            float R(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            int n=Mathf.Clamp(Mathf.RoundToInt(p.size.x*.66f)+7,10,22);
            var ring=new Vector3[n];float phase=R(0,6.28f);
            for(int i=0;i<n;i++){
                float a=phase+(i+R(-.14f,.14f))*2*Mathf.PI/n;
                float shape=1+p.bias*(.22f*Mathf.Cos(3*a-phase)+.17f*Mathf.Sin(2*a+phase)+R(-.1f,.1f));
                ring[i]=Vector3.Scale(Dir(a),new Vector3(p.size.x,0,p.size.y))*shape;
            }
            p.original=ring;
            float originalRadius=0;foreach(var v in ring)originalRadius=Mathf.Max(originalRadius,Flat(v));
            foreach(var v in road)if(Flat(v-p.center)<originalRadius+TrackClearance+.1f)return;
            foreach(var other in plans)if(Flat(other.center-p.center)<originalRadius+other.radius+2)return;
            var hub=lake&&!p.skyLake?Dir(R(0,6.28f))*p.size.x*R(.23f,.80f):Vector3.zero;
            for(int i=0;i<n;i++)while(Cross(ring[(i+1)%n]-ring[i],hub-ring[i])<.05f)hub*=.76f;
            p.hub=hub;
            float lakeRadius=p.skyLake?0:p.size.x*R(.21f,.36f);
            int count=p.skyLake?0:Mathf.Clamp(Mathf.RoundToInt(p.size.x*.54f),2,12);
            var requests=new List<Feature>();
            for(int i=0;i<count;i++){
                var feature=new Feature{position=Dir(R(0,6.28f))*Mathf.Min(p.size.x,p.size.y)*R(.12f,.86f),tree=-1,yaw=R(0,360),size=R(.66f,1.16f)};
                feature.seed=unchecked(p.seed^(i+1)*75869);
                if(i==0 && !p.biome.Cultural && !p.forest && (p.farm || p.size.x>8 && rng.NextDouble()<.73)){
                    var candidates=p.biome.LandmarkChoices();
                    foreach(var neighbor in plans){
                        if(Flat(neighbor.center-p.center)>85)continue;
                        foreach(var existing in neighbor.features)
                            if(candidates.Count>1)candidates.Remove(existing.model);
                    }
                    feature.model=p.biome.autumnMill && (p.farm || rng.Next(4)==0)?p.biome.autumnMill:candidates[rng.Next(candidates.Count)];
                    var basePrint=ModelPrint(feature.model);
                    feature.size=Mathf.Min(feature.size,Mathf.Min(p.size.x,p.size.y)*.46f/Mathf.Max(.1f,basePrint.radius));
                    var foundation=basePrint.Transform(feature.yaw,feature.size);
                    feature.footprint=new Vector3[foundation.outline.Length];
                    for(int j=0;j<feature.footprint.Length;j++){
                        var v=foundation.outline[j];
                        feature.footprint[j]=feature.position+v+v.normalized*.23f;
                    }
                }else if(i==1 && p.farm){
                    feature.wheat=new AutumnWheat(feature.seed,feature.yaw,p.farmShape);
                }else if(i==1 && p.biome.Frozen && !p.forest && !lake && p.size.x>=7 && (feature.seed & 3)==1){
                    feature.camp=new WinterCamp(feature.seed,feature.yaw,feature.size);
                }else if(rng.NextDouble()<.59){feature.tree=(int)p.biome.Tree(rng.Next(4),feature.seed);feature.radius=feature.size*1.15f;}
                else{
                    feature.stone=rng.Next(2)!=0;
                    if(p.kit)feature.model=feature.stone?p.kit.stones[rng.Next(p.kit.stones.Length)]:p.kit.daisies;
                    else{
                        if(!feature.stone && p.biome.decor.Length>0)feature.model=p.biome.decor[rng.Next(p.biome.decor.Length)];
                        feature.stone=!feature.model || feature.model==p.biome.rocks;
                        if(!feature.stone && p.biome.season==SkyBiome.Climate.Autumn && rng.Next(2)==0){
                            feature.model=null;feature.cover=new MeadowUnderstory(MeadowCover.DryShrub,feature.size,feature.seed);
                        }
                        if(p.biome.Frozen && (feature.seed & 3)==0){
                            feature.model=null;feature.stone=false;feature.cover=new MeadowUnderstory(MeadowCover.BareShrub,feature.size,feature.seed);
                        }
                        if(feature.stone)feature.cover=new MeadowUnderstory(MeadowCover.Stone,feature.size*1.8f,feature.seed,p.biome.Frozen);
                    }
                    feature.radius=feature.size;

                }
                if(feature.wheat!=null)feature.print=feature.wheat.footprint;
                else if(feature.camp!=null)feature.print=feature.camp.footprint;
                else if(feature.tree>=0){
                    feature.print=MeadowTree.GroundPrint((TreeHabit)feature.tree,feature.seed,feature.yaw,feature.size);
                }else if(feature.footprint!=null){
                    var corners=new List<Vector3>();
                    foreach(var corner in feature.footprint)corners.Add(corner-feature.position);
                    feature.print=new MeadowFootprint(corners);
                }else if(feature.cover!=null)feature.print=feature.cover.footprint;
                else if(p.kit && !feature.stone && new Random(feature.seed).Next(4)!=0){
                    var kind=(feature.seed&1)==0?MeadowCover.RoundShrub:MeadowCover.Lavender;
                    feature.cover=new MeadowUnderstory(kind,feature.size,feature.seed);
                    feature.print=feature.cover.footprint;
                }else feature.print=ModelPrint(feature.model).Transform(feature.yaw,feature.size);
                feature.radius=feature.print.radius;
                requests.Add(feature);
            }
            // Offer the same canopy density across dry ground; the local clearings
            // are known only after the buildings and crops have found their sites.
            if(!p.skyLake && (p.forest || p.size.x>=10)){
                var canopyRng=new Random(p.seed^734151);
                int extra=Mathf.Clamp(Mathf.RoundToInt(p.size.x*p.size.y/(p.forest?7f:14f)),5,p.forest?40:26);
                for(int i=0;i<extra;i++){
                    float a=(float)canopyRng.NextDouble()*2*Mathf.PI;
                    float r=Mathf.Sqrt((float)canopyRng.NextDouble())*.94f;
                    var pos=new Vector3(Mathf.Cos(a)*p.size.x,0,Mathf.Sin(a)*p.size.y)*r;
                    int variant=canopyRng.Next(4),treeSeed=canopyRng.Next();
                    var habit=p.biome.Tree(variant,treeSeed);
                    if(i==0 && p.forest && p.biome.season==SkyBiome.Climate.Autumn){
                        habit=TreeHabit.GiantMaple;pos*=.58f;
                    }
                    float size=Mathf.Lerp(.68f,1.18f,(float)canopyRng.NextDouble()),yaw=(float)canopyRng.NextDouble()*360;
                    var print=MeadowTree.GroundPrint(habit,treeSeed,yaw,size);
                    requests.Add(new Feature{tree=(int)habit,position=pos,seed=treeSeed,yaw=yaw,size=size,print=print,radius=print.radius,extraTree=true});
                }
            }
            var dirs=new Vector3[n];var radius=new float[n];var water=new float[n];var extension=new float[n];
            for(int i=0;i<n;i++){
                dirs[i]=(ring[i]-hub).normalized; radius[i]=Flat(ring[i]-hub);
                water[i]=p.skyLake?radius[i]*R(.915f,.958f):lakeRadius*R(.79f,1.13f);
                if(lake){
                    float wet= p.skyLake?.48f:.9f;
                    water[i]=Mathf.Min(water[i],radius[i]+Mathf.Clamp(p.size.x*.12f,.6f,1.7f)-wet);
                    extension[i]=water[i]+wet-radius[i];
                    radius[i]=Mathf.Max(radius[i],water[i]+wet);
                }
            }
            if(p.skyLake){ // An eroded lake lobe can claim new ground on one stretch of shore.
                int j=rng.Next(n);
                for(int t=0;t<2;t++){int i=(j+t)%n;water[i]+=p.size.x*.105f;radius[i]=water[i]+.52f;extension[i]=radius[i]-Flat(ring[i]-hub);}
            }
            var accepted=p.features;
            var wetRing=lake?new Vector3[n]:null;
            if(lake)for(int i=0;i<n;i++)wetRing[i]=hub+water[i]*dirs[i];
            // Reserve architecture, then rock, before planting. Every candidate
            // sees the same unexpanded dry polygon, regardless of placement order.
            int Priority(Feature f)=>f.footprint!=null?-2:(f.wheat!=null || f.camp!=null)?-1:f.stone?1:f.tree==(int)TreeHabit.GiantMaple?2:f.tree>=0?3:4;
            requests.Sort((a,b)=>{int k=Priority(a).CompareTo(Priority(b));return k!=0?k:a.seed.CompareTo(b.seed);});
            var buildings=new List<Feature>();
            foreach(var request in requests){
                var prop=request;
                bool InClearing(Vector3 v){
                    foreach(var building in buildings)
                        if(building.WithinBuildingSetback(v,(TreeHabit)prop.tree,prop.size))return true;
                    return false;
                }
                // Thin extra saplings where they were sampled instead of moving
                // the entire missing canopy into a dense ring around the clearing.
                if(prop.extraTree && InClearing(prop.position))continue;
                if(prop.wheat!=null && !accepted.Exists(x=>x.model==p.biome.autumnMill))continue;
                float Cost(Vector3 v){
                    if(prop.tree>=0 && (p.forest || p.size.x>=10 || buildings.Count!=0)){
                        if(InClearing(v))return float.PositiveInfinity;
                        foreach(var other in accepted){
                            if(other.tree>=0 && Flat(v-other.position)<1.72f*(prop.size+other.size)+(other.tree==(int)TreeHabit.GiantMaple?3.45f*other.size:0))return float.PositiveInfinity;
                            if(other.wheat!=null && other.print.Near(v-other.position,2f*prop.size))return float.PositiveInfinity;
                        }
                    }
                    if(Blocked(accepted,v,prop.print,-1,prop.tree>=0?.85f*prop.size:0) || !prop.print.Fits(v,ring))return float.PositiveInfinity;
                    if(lake && MeadowPlanting.EdgeClearance(v,wetRing)>-prop.radius-.96f)return float.PositiveInfinity;
                    return .18f*Flat(v);
                }
                if(!MeadowPlanting.Find(prop.position,Mathf.Min(24,p.size.magnitude),Cost,out var site))continue;
                if(prop.tree>=0 && site!=prop.position)p.relocatedTrees++;
                if(prop.footprint!=null)for(int i=0;i<prop.footprint.Length;i++)prop.footprint[i]+=site-prop.position;
                prop.position=site;accepted.Add(prop);
                if(p.biome.IsBuilding(prop.model))buildings.Add(prop);
            }
            float best=0;int outlet=-1;p.rim=new Vector3[n];p.shore=lake?new Vector3[n]:null;
            for(int i=0;i<n;i++){
                int k=(i+1)%n;
                float claim=Mathf.Min(extension[i],extension[k]);
                if(claim>best && radius[i]-water[i]<1.8f && radius[k]-water[k]<1.8f){outlet=i;best=claim;}
                p.rim[i]=hub+dirs[i]*radius[i];p.radius=Mathf.Max(p.radius,Flat(p.rim[i]));
                if(lake)p.shore[i]=hub+dirs[i]*water[i];
            }
            p.spill=outlet>=0 && rng.NextDouble()<.4?outlet:-1;p.waterLevel=-R(.32f,.66f);
            p.unpadded=p.rim;FinishOutline(p);
        }
        static void FinishOutline(Plan p){
            int n=p.unpadded.Length;var dirs=new Vector3[n];var radius=new float[n];p.rim=new Vector3[n];
            for(int i=0;i<n;i++){var v=p.unpadded[i]-p.hub;radius[i]=Flat(v);dirs[i]=v.normalized;}
            var basinRadius=(float[])radius.Clone();
            // Accumulate all margin requests against a fixed baseline. Expanding
            // one wedge never makes more room available to subsequent objects.
            foreach(var prop in p.features){
                if(MeadowPlanting.EdgeClearance(prop.position,p.original)>prop.radius+.65f)continue;
                var polygon=new List<Vector3>();
                foreach(var v in prop.print.outline)polygon.Add(prop.position+v-p.hub);
                for(int i=0;i<n;i++){
                    int k=(i+1)%n;
                    var clipped=ClipWedge(ClipWedge(polygon,dirs[i],1),dirs[k],-1);
                    if(clipped.Count==0)continue;
                    float d=0;foreach(var v in clipped)d=Mathf.Max(d,Flat(v));
                    float needed=(d+.45f)/Mathf.Max(.25f,Mathf.Cos(Vector3.Angle(dirs[i],dirs[k])*.5f*Mathf.Deg2Rad));
                    radius[i]=Mathf.Max(radius[i],Mathf.Min(basinRadius[i]+1.65f,needed));
                    radius[k]=Mathf.Max(radius[k],Mathf.Min(basinRadius[k]+1.65f,needed));
                }
            }
            p.radius=0;
            for(int i=0;i<n;i++){p.rim[i]=p.hub+dirs[i]*radius[i];p.radius=Mathf.Max(p.radius,Flat(p.rim[i]));}
            if(p.spill>=0){
                int j=p.spill,k=(j+1)%n;
                if(Flat(p.rim[j]-p.shore[j])>=1.8f || Flat(p.rim[k]-p.shore[k])>=1.8f)p.spill=-1;
            }
        }
        public bool Reserved(Vector2 site,float extent){
            return plans.Exists(p=>Vector2.Distance(site,new Vector2(p.center.x,p.center.z))<extent+p.radius+2);
        }
        public void Generate(){
            PlanCourse();
            foreach(var p in plans)Make(p);
            foreach(var zone in layout.zones){
                if(!zone.theme.kingdom)continue;
                for(float s=zone.start;s<zone.end;s+=Range(7,15)){
                    var f=layout.route.Sample(s);
                    Place(zone.theme.kingdom.cloud,world,f.position+f.right*Range(-170,170)+Vector3.down*Range(23,49),
                        new Vector3(Range(3,7),Range(1.8f,4),Range(3,6)),Range(0,360));
                }
            }
        }
        internal void Make(Plan p){
            var pos=p.center;float radius=p.radius,depth=p.depth;
            var root=new GameObject("Meadow island "+p.seed).transform;root.SetParent(world,false);
            root.localPosition=pos;root.localRotation=p.heading;
            var rim=(Vector3[])p.rim.Clone();int n=rim.Length,spill=p.spill;
            var lip=new Vector3[n];var joint=new Vector3[n];float phase=Range(0,6.28f);
            for(int j=0;j<n;j++){
                bool outlet=spill>=0&&(j==spill||j==(spill+1)%n);
                float wave=.5f+.5f*Mathf.Sin(j*1.46f+phase);
                float height=outlet?p.waterLevel:(p.skyLake?Range(-.12f,.16f):-Mathf.Min(2.25f,radius*(.055f+.105f*wave)));
                rim[j].y=height;
                lip[j]=rim[j]*Range(.94f,.98f)-Vector3.up*Range(.22f,.55f);
                joint[j]=Quaternion.Euler(0,Range(-6,6),0)*rim[j]*Range(.5f,.73f)-Vector3.up*depth*Range(.48f,.69f);
                if(outlet)joint[j]*=.83f;
            }
            var mesh=new SkyMesh();var turf=p.biome.Seasonal?p.biome.turf.linear:Ink("b6ce53");var basalt=Ink("777c8a");var sunrock=Ink("a69b97");
            var walls=new Vector3[n][];
            for(int j=0;j<n;j++)walls[j]=MeadowGeology.Section(lip[j],joint[j]);
            var heel=new Vector3(radius*.20f,-depth*.99f,-radius*.12f);
            var wallMesh=new SkyMesh();
            var clayRim=MeadowGeology.Wall(wallMesh,walls,true);
            wallMesh.Build("Meadow strata",root,p.biome.Rock);
            // Fewer stones fit around the narrower, off-center lower shoulder.
            var roughShoulder=new Vector3[n];
            for(int j=0;j<n;j++){
                var shoulder=Vector3.Lerp(joint[j],heel,.51f+.14f*Mathf.Sin(2.1f*j+phase));
                var outward=Vector3.ProjectOnPlane(joint[j]-heel,Vector3.up).normalized;
                roughShoulder[j]=shoulder+outward*radius*(.085f+.075f*Mathf.Sin(2.7f*j+phase));
                roughShoulder[j].y+=depth*.085f*Mathf.Sin(j*1.9f+phase);
            }
            var lower=MeadowFracture.Course(roughShoulder,depth*.35f,true,true);
            MeadowFracture.Join(mesh,joint,lower,true,basalt);
            for(int j=0;j<lower.Length;j++)
                mesh.Tri(lower[j],lower[(j+1)%lower.Length],heel,Color.Lerp(basalt,sunrock,.16f+.15f*Mathf.Sin(j+phase)));
            for(int j=0;j<n;j++){
                int k=(j+1)%n;
                mesh.Quad(rim[j],rim[k],lip[k],lip[j],p.biome.Seasonal?p.biome.verge.linear:Ink("8fab45"));
                var faceDirection=Vector3.ProjectOnPlane(lip[j]+lip[k],Vector3.up).normalized;
                if(radius>7 && j!=spill && j%4==1){
                    var ledge=(walls[j][MeadowGeology.ClayLedge]+walls[k][MeadowGeology.ClayLedge])*.5f;
                    float shelf=radius*Range(.15f,.23f);
                    Vector3 pocket=MeadowGeology.NearestLedge(ledge,clayRim,true)+faceDirection*shelf*.48f;
                    shelves.Grow(mesh,wallMesh,root,pocket,shelf,faceDirection,Quaternion.AngleAxis(90,Vector3.up)*faceDirection,random,p.biome);
                }
                if(radius>7 && j!=spill && j%3==0){
                    var stud=Vector3.Lerp(joint[j],joint[k],.44f)+faceDirection*radius*.045f;
                    MeadowGeology.Fragment(mesh,stud,radius*Range(.13f,.20f),random,4,faceDirection);
                }
            }
            mesh.Build("Cut stone and grass",root,p.biome.Rock);
            if(p.giant || p.procession || p.satellite){
                if(p.biome.Cultural || p.satellite)CulturalLandmark.Build(root,p,rim,wallMesh,mesh);
                else SnowMountain.Build(root,p,rim);
                return;
            }
            var grass=new SkyMesh();var ground=new MeadowGround(grass);
            var bank=new Vector3[n];var line=new Vector3[n];
            for(int i=0;i<n;i++){
                bool mouth=spill>=0&&(i==spill||i==(spill+1)%n);
                if(p.shore==null){bank[i]=p.hub+Vector3.up*Mathf.Min(1.7f,radius*.12f);continue;}
                line[i]=mouth?rim[i]:p.shore[i]+Vector3.up*p.waterLevel;
                bank[i]=mouth?rim[i]:Vector3.MoveTowards(p.shore[i],p.rim[i],p.skyLake?.36f:.65f);
                if(!mouth)bank[i].y=p.waterLevel+.39f+.075f*Mathf.Sin(i*1.23f+phase);
            }
            var inner=bank;
            // Each side slopes along its own spoke. The crest is narrower and
            // higher on a headland and fades away at the lip of an outlet.
            for(int step=1;step<=3;step++){
                float u=step/3f;var row=new Vector3[n];
                for(int i=0;i<n;i++){
                    row[i]=Vector3.Lerp(bank[i],rim[i],u);
                    float span=Flat(rim[i]-bank[i]);
                    float crest=Mathf.Min(1.75f,span*.18f)*(.74f+.26f*Mathf.Sin(i*.93f+phase));
                    row[i].y+=Mathf.Sin(u*Mathf.PI)*crest;
                }
                for(int j=0;j<n;j++){
                    if(j==spill)continue;
                    int k=(j+1)%n;
                    ground.Face(inner[j],inner[k],row[k],turf*Range(.93f,1.035f));
                    ground.Face(inner[j],row[k],row[j],turf*Range(.93f,1.035f));
                }
                inner=row;
            }
            if(p.shore!=null){
                Vector3 a=spill>=0?rim[spill]:Vector3.zero,b=spill>=0?rim[(spill+1)%n]:Vector3.zero;
                var shore=new LakeShore(new List<Vector3>(line),grass,ref a,ref b,spill>=0);
                var meadowCenter=p.hub+Vector3.up*(p.waterLevel+.39f);
                for(int i=0;i<n;i++)
                    shore.CutMeadow(meadowCenter,bank[i],bank[(i+1)%n],turf);
                shore.Build(p.skyLake?"Sky lake":"Island pond",root,p.biome.Water,p.biome.Rock,p.biome.Frozen,p.seed);
                if(spill>=0){
                    SkyWaterfall.Build(p.biome,root,a,b,Vector3.Cross(Vector3.up,b-a).normalized,depth,random,wallMesh,mesh,grass);
                }
            }
            foreach(var prop in p.features){
                var foot=prop.position;foot.y=ground.Height(foot);
                if(prop.footprint!=null)foot.y=ground.Foundation(prop.footprint,foot.y);
                if(prop.tree>=0){
                    var habit=(TreeHabit)prop.tree;
                    var site=(habit==TreeHabit.ElderOak || habit==TreeHabit.GiantMaple)?new MeadowTree.RootSite(foot,prop.yaw,prop.size,ground,rim,lip,depth,wallMesh):null;
                    MeadowTree.Plant(root,foot,prop.size,prop.yaw,habit,prop.seed,p.biome.Rock,site);
                }
                else if(prop.wheat!=null)prop.wheat.Plant(root,foot,ground,p.biome.Rock);
                else if(prop.camp!=null)prop.camp.Plant(root,foot,ground,p.biome.Rock);
                else if(prop.cover!=null)grass.Plant(prop.cover.mesh,foot-Vector3.up*.04f);
                else p.biome.PlaceProp(prop.model,root,foot,prop.size,prop.yaw);
            }
            grass.Build("Graded meadow and bank",root,p.biome.Rock);
            if(radius<6)rise(root,pos,radius);
        }
    }
}
