using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    // Roadside features are planned in route coordinates so the inner edge of
    // every terrace stays welded to the 24 m course even on a bend.
    internal sealed class MeadowBasin
    {
        internal struct PondRow
        {
            public Vector3 inside,rim;
            public Vector3 nearWater,farWater;
        }
        internal sealed class Bay
        {
            public float station,length,width,lateral,scale;
            public int side,seed;
            public bool pond,outlet;
            public float spillA,spillB;public Vector3 lipA,lipB;
            public SkyBiome biome;
            public GameObject building;
            public float seat,yaw;
            public readonly List<PondRow> rows=new List<PondRow>();
            public readonly List<Color> stripColors=new List<Color>();
        }
        readonly List<Bay> bays=new List<Bay>();
        readonly SkyLayout layout;
        public static Color WaterColor {get{var c=SkyMesh.Paint("4698b2");c.a=.25f;return c;}}
        public MeadowBasin(SkyLayout layout,int seed,System.Func<float,int,float> baseRim,SkyCourseObstacles obstacles){
            this.layout=layout;
            var rng=new Random(seed^170993);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            int ponds=0;GameObject previousBuilding=null;
            foreach(var z in layout.zones){
                if(!z.theme.Procedural)continue;
                for(float s=z.start+R(24,34);s<z.end-19;s+=R(38,55)){
                    var bay=new Bay{station=s,side=rng.Next(2)*2-1,seed=rng.Next(),biome=z.theme,
                        lateral=R(17.7f,20.2f),width=R(2.25f,3.65f),length=R(4.9f,7.4f),scale=R(.76f,1.04f)};
                    bay.seat=-.65f-.25f*Mathf.Sin(s*.33f);
                    bay.pond=ponds<2||rng.NextDouble()<.36;
                    if(bay.pond)ponds++;
                    else if(!z.theme.Cultural && rng.NextDouble()<.43){
                        var buildings=z.theme.LandmarkChoices();
                        if(buildings.Count>1)buildings.Remove(previousBuilding);
                        bay.building=buildings[rng.Next(buildings.Count)];previousBuilding=bay.building;
                        var footprint=MeadowFootprint.Measure(bay.building);
                        var turn=Quaternion.Euler(0,bay.seed%360,0);
                        float across=0,along=0;
                        foreach(var v in footprint.outline){
                            var corner=turn*v;
                            across=Mathf.Max(across,Mathf.Abs(corner.x));along=Mathf.Max(along,Mathf.Abs(corner.z));
                        }
                        bay.scale=Mathf.Min(bay.scale,4.2f/Mathf.Max(.1f,across),6.3f/Mathf.Max(.1f,along));
                        bay.width=across*bay.scale+.45f;bay.length=along*bay.scale+.8f;
                    }
                    if(!bay.pond && !bay.building){bay.width=1.15f;bay.length=2.1f;}
                    if(bay.building)bay.side=-1;
                    if(bay.side<0 && obstacles.MeadowAt(s,bay.length+4)!=null)continue;
                    float original=baseRim(s,bay.side);
                    float maxHalf=Mathf.Max(1.3f,(original+1.8f-13.2f-.9f)*.5f);
                    if(bay.width>maxHalf){
                        if(bay.building)bay.scale*=maxHalf/bay.width;
                        bay.width=maxHalf;
                    }
                    bay.lateral=Mathf.Clamp(bay.lateral,13.2f+bay.width,original+1.8f-bay.width-.9f);
                    float step=(layout.route.Length+14)/Mathf.CeilToInt((layout.route.Length+14)/3);
                    bay.spillA=Mathf.Floor((s+7)/step)*step-7;bay.spillB=bay.spillA+step;
                    bay.outlet=bay.pond && bay.lateral+bay.width>baseRim(s,bay.side) && new Random(bay.seed).NextDouble()<.4;
                    bays.Add(bay);
                }
            }
        }
        internal IReadOnlyList<Bay> Bays=>bays;
        internal void Remove(Bay bay)=>bays.Remove(bay);
        readonly List<(float station,int side,float width,bool roots)> margins=new List<(float,int,float,bool)>();
        internal void Margin(float station,int side,float width,bool roots=false)=>margins.Add((station,side,width,roots));
        public Bay Find(float s,int side){
            foreach(var b in bays)if(b.side==side && Mathf.Abs(b.station-s)<b.length+4.5f)return b;
            return null;
        }
        public float Extra(float s,int side,float original){
            float margin=0;
            foreach(var m in margins){
                if(m.side!=side)continue;
                float distance=Mathf.Abs(m.station-s);
                float falloff=m.roots?Mathf.InverseLerp(2,8,distance):distance/3.5f;
                float extra=Mathf.Min(m.width-original,m.roots?6f:2.1f);
                margin=Mathf.Max(margin,extra*(1-Mathf.SmoothStep(0,1,falloff)));
            }
            var b=Find(s,side);if(b==null)return margin;
            float weight=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(b.length,b.length+4.5f,Mathf.Abs(s-b.station)));
            return Mathf.Max(margin,Mathf.Clamp(b.lateral+b.width+.9f-original,0,2.1f)*weight);
        }
        public float Drop(float s,int side,float original){
            var b=Find(s,side);if(b==null)return original;
            if(b.outlet && s>=b.spillA-.02f && s<=b.spillB+.02f)return .48f-b.seat;
            if(b.pond){
                // The terminal mesh row can be one 3 m sample past the pool.
                // Keep even the cliff side of the slope above the water there.
                float blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(b.length+3,b.length+4.5f,Mathf.Abs(s-b.station)));
                return Mathf.Lerp(original,Mathf.Min(original,.22f-b.seat),blend);
            }
            float influence=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(b.length,b.length+4.5f,Mathf.Abs(s-b.station)));
            return Mathf.Lerp(original,1.95f+.48f*Mathf.Sin(s*.38f+b.side),influence);
        }
        public bool Cut(SkyMesh ground,Color turf,Vector3 insideA,Vector3 rimA,Vector3 insideB,Vector3 rimB,float a,float b,int side){
            var bay=Find((a+b)*.5f,side);
            if(bay==null)return false;
            float Influence(float station)=>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(bay.length,bay.length+2.7f,Mathf.Abs(station-bay.station)));
            if(bay.pond){
                PondRow Pond(float station,Vector3 inside,Vector3 rim){
                    var across=Vector3.ProjectOnPlane(rim-inside,Vector3.up);
                    var dir=across.normalized;
                    float u=Mathf.Clamp((station-bay.station)/bay.length,-1,1);
                    float span=Mathf.Sqrt(Mathf.Max(0,1-u*u));
                    float width=bay.width*span*(.93f+.09f*Mathf.Sin(u*4+bay.seed%11));
                    float x=Mathf.Clamp(bay.lateral-12+1.1f*Mathf.Sin(u*2.1f),width+.45f,across.magnitude-width-.35f);
                    var center=inside+dir*x;center.y=inside.y+bay.seat-.48f;
                    bool lip=bay.outlet && station>=bay.spillA-.02f && station<=bay.spillB+.02f;
                    if(lip){if(Mathf.Abs(station-bay.spillA)<.02f)bay.lipA=rim;else bay.lipB=rim;}

                    var halfWater=dir*(width*.85f);
                    return new PondRow{inside=inside,rim=rim,
                        nearWater=center-halfWater,farWater=lip?rim:center+halfWater};
                }
                var start=Pond(a,insideA,rimA);var end=Pond(b,insideB,rimB);
                if((start.farWater-start.nearWater).sqrMagnitude>.000001f || (end.farWater-end.nearWater).sqrMagnitude>.000001f){
                    if(bay.rows.Count==0)bay.rows.Add(start);
                    bay.rows.Add(end);bay.stripColors.Add(turf);
                }else{
                    ground.Quad(start.inside,start.rim,end.rim,end.inside,turf);
                }
                return true;
            }

            Vector3[] Pad(float station,float adjacentMidpoint,Vector3 inside,Vector3 rim){
                float weight=Influence(station);
                // At either end, use the neighbour's exact undivided edge.
                if(weight<=0 || Find(adjacentMidpoint,side)!=bay)return new[]{inside,rim};
                var across=Vector3.ProjectOnPlane(rim-inside,Vector3.up);
                float width=across.magnitude;
                float x=Mathf.Clamp(bay.lateral-layout.route.HalfWidth,0,width);
                var pad=Vector3.Lerp(inside,rim,x/width);
                pad.y=Mathf.Lerp(pad.y,inside.y+bay.seat,weight);
                var half=across.normalized*Mathf.Min(bay.width*weight,x,width-x);
                return new[]{inside,pad-half,pad,pad+half,rim};
            }
            float halfStep=(b-a)*.5f;
            var first=Pad(a,a-halfStep,insideA,rimA);var last=Pad(b,b+halfStep,insideB,rimB);
            if(first.Length==last.Length){
                for(int k=0;k<first.Length-1;k++)
                    ground.Quad(first[k],first[k+1],last[k+1],last[k],turf);
            }else{
                bool widening=first.Length==2;
                var edge=widening?first:last;var terrace=widening?last:first;
                void Face(Vector3 p,Vector3 q,Vector3 r)=>ground.Tri(p,widening?q:r,widening?r:q,turf);
                Face(edge[0],terrace[1],terrace[0]);Face(edge[0],terrace[2],terrace[1]);
                Face(edge[0],edge[1],terrace[2]);
                Face(edge[1],terrace[3],terrace[2]);Face(edge[1],terrace[4],terrace[3]);
            }
            return true;
        }
        public void Dress(Transform root,Material vergeMaterial,SkyMesh cliff){
            foreach(var b in bays){
                var f=layout.route.Sample(b.station);var p=f.position+f.right*b.side*b.lateral+Vector3.up*b.seat;
                if(b.pond){
                    var perimeter=new List<Vector3>();
                    foreach(var row in b.rows)perimeter.Add(row.nearWater);
                    for(int j=b.rows.Count-1;j>=0;j--)perimeter.Add(b.rows[j].farWater);
                    var earth=new SkyMesh();
                    var lake=new LakeShore(perimeter,earth,ref b.lipA,ref b.lipB,b.outlet);
                    for(int j=1;j<b.rows.Count;j++){
                        var a=b.rows[j-1];var z=b.rows[j];
                        var turf=b.stripColors[j-1];
                        // Cut the final crest directly into the full-width verge facets.
                        lake.CutMeadow(a.inside,a.rim,z.rim,turf);
                        lake.CutMeadow(a.inside,z.rim,z.inside,turf);
                    }
                    earth.Build("Roadside meadow",root,vergeMaterial);
                    lake.Build("Roadside pond",root,b.biome.Water,b.biome.Rock,b.biome.Frozen,b.seed);
                    if(b.outlet)SkyWaterfall.Build(b.biome,root,b.lipA,b.lipB,f.right*b.side,19,new Random(b.seed),cliff,earth);
                }
                else if(b.building){
                    b.biome.PlaceProp(b.building,root,p,b.scale,b.yaw);
                }else MeadowTree.Plant(root,p,b.scale,b.seed%360,b.biome.Tree(b.seed%4,b.seed),b.seed,b.biome.Rock);
            }
        }
    }
}
