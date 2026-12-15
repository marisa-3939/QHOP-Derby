using UnityEngine;

namespace QHop.Sky
{
    // Local -Z is the front of each building. All trim is opaque faceted geometry.
    internal static partial class CulturalLandmark
    {
        static Color Ink(string hex)=>SkyMesh.Paint(hex);
        static readonly Color red=Ink("e04525"), lacquer=Ink("992d22"), black=Ink("293041"),
            tile=Ink("374963"), wood=Ink("8e5137"), cedar=Ink("613630"), gold=Ink("f8b542"),
            paper=Ink("fff0cc"), granite=Ink("939399"), stone=Ink("bcb7aa"), jade=Ink("22837e"),
            steel=Ink("6693a0"), light=Ink("ecdfc4"), glass=Ink("32667b"),
            flame=new Color(2.4f,1.12f,.26f,1);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static readonly Vector3 up=Vector3.up, right=Vector3.right, forward=Vector3.forward;

        // Width and depth are full spans. Hidden undersides are omitted on foundations.
        static void Box(SkyMesh m,Vector3 p,float width,float height,float depth,Color color,bool bottom=false){
            var x=right*(width*.5f);var y=up*height;var z=forward*(depth*.5f);
            var a=p-x-z;var b=p+x-z;var c=p+x+z;var d=p-x+z;
            m.Quad(a,a+y,b+y,b,color);m.Quad(b,b+y,c+y,c,color);
            m.Quad(c,c+y,d+y,d,color);m.Quad(d,d+y,a+y,a,color);
            m.Quad(a+y,d+y,c+y,b+y,color);
            if(bottom)m.Quad(a,b,c,d,color);
        }
        static void Drum(SkyMesh m,Vector3 p,float lo,float hi,float h,Color color,int sides=8){
            Vector3 Rim(int j){
                float a=(j+.5f)*Mathf.PI*2/sides;
                return V(Mathf.Cos(a),0,Mathf.Sin(a));
            }
            var top=p+up*h;
            for(int i=0;i<sides;i++){
                var a=Rim(i);var b=Rim((i+1)%sides);
                m.Quad(p+a*lo,top+a*hi,top+b*hi,p+b*lo,color);
                if(hi>0)m.Tri(top,top+b*hi,top+a*hi,color);
            }
        }

        static void Lantern(SkyMesh m,Vector3 center,float s,Color shade){
            Vector3 At(float h)=>center+up*(h*s);
            Drum(m,At(-.65f),.31f*s,.31f*s,.14f*s,black);
            Drum(m,At(-.51f),.33f*s,.51f*s,.26f*s,shade);
            Drum(m,At(-.25f),.51f*s,.51f*s,.50f*s,shade);
            Drum(m,At(.25f),.51f*s,.33f*s,.26f*s,shade);
            Drum(m,At(.51f),.29f*s,.29f*s,.13f*s,black);
            Drum(m,At(-.91f),.09f*s,.046f*s,.26f*s,gold,5);
        }
        static void StoneLamp(SkyMesh m,Vector3 p,float s){
            Vector3 At(float y)=>p+up*(y*s);
            Drum(m,At(-.48f),.53f*s,.48f*s,.82f*s,granite,6);
            Drum(m,At(.34f),.27f*s,.18f*s,1.02f*s,stone);
            Drum(m,At(1.36f),.43f*s,.61f*s,.24f*s,granite,6);
            Box(m,At(1.60f),.64f*s,.61f*s,.64f*s,flame);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                Box(m,At(1.6f)+V(.32f*i,0,.32f*j)*s,.105f*s,.62f*s,.105f*s,black);
            Drum(m,At(2.21f),.90f*s,.43f*s,.24f*s,tile,6);
            Drum(m,At(2.45f),.43f*s,.14f*s,.30f*s,granite,6);
            Drum(m,At(2.75f),.19f*s,.05f*s,.27f*s,stone);
        }

        // The corners curl more than the middle of the eave. The two slopes
        // meet at a shared break line, with a deep bargeboard below the tiles.
        static void Roof(SkyMesh m,Vector3 basePoint,float x,float z,float rise,Color tiles,float ridge=.12f){
            for(int side=0;side<4;side++){
                var axis=Quaternion.Euler(0,90*side,0);
                Vector3 At(int i,float across,float depth,float h,float curl){
                    float t=i/3f;
                    var point=axis*V(t*across,h+curl*t*t*t*t,-depth);
                    return basePoint+Vector3.Scale(point,V(x,rise,z));
                }
                Vector3 Eave(int i)=>At(i,1,1,0,.22f);
                Vector3 Bend(int i)=>At(i,.62f,.62f,.24f,.09f);
                Vector3 Top(int i)=>basePoint+V((side==0?i/3f:side==2?-i/3f:side==1?1:-1)*x*ridge,rise,0);
                for(int i=-3;i<3;i++){
                    var a=Eave(i);var b=Eave(i+1);var c=Bend(i);var d=Bend(i+1);
                    var trim=up*(rise*.105f);
                    m.Quad(a,b,d,c,tiles*(i%2==0?1:.945f));
                    m.Tri(c,d,Top(i+1),tiles*.88f);
                    if(side%2==0)m.Tri(c,Top(i+1),Top(i),tiles*.9f);
                    m.Quad(a,a-trim,b-trim,b,black);
                    m.Tri(a-trim,basePoint-up*rise*.16f,b-trim,cedar);
                    m.Beam(a-trim,b-trim,rise*.024f,gold);
                }
                m.Beam(Eave(-3),Bend(-3),rise*.05f,black);
                m.Beam(Bend(-3),Top(-3),rise*.05f,black);
            }
            var peak=basePoint+up*rise;
            m.Beam(peak-right*x*(ridge+.07f),peak+right*x*(ridge+.07f),rise*.075f,black);
        }

        static void Rail(SkyMesh m,Vector3 a,Vector3 b,float h,Color color){
            int count=Mathf.CeilToInt((a-b).magnitude/(h*1.95f));
            for(int i=0;i<=count;i++){
                var p=Vector3.Lerp(a,b,i/(float)count);
                m.Beam(p,p+up*h*1.13f,.078f*h,color);
                m.Beam(p+up*h*1.13f,p+up*h*1.28f,.087f*h,gold);
            }
            m.Beam(a+up*h,b+up*h,.088f*h,color);
            m.Beam(a+up*(h*.38f),b+up*(h*.38f),.055f*h,color);
        }

        static void Hall(SkyMesh m,Vector3 p,float s,bool shrine){
            Vector3 P(float x,float y,float z)=>p+V(x,y,z)*s;
            void Block(float x,float y,float z,float w,float h,float d,Color c)=>Box(m,P(x,y,z),w*s,h*s,d*s,c);
            var paint=shrine?red:cedar;
            Block(0,-.32f,0,8,.73f,6.6f,granite);
            Block(0,.41f,0,8.1f,.35f,6.7f,wood);
            Block(0,4.28f,0,7.65f,.44f,6.2f,paint);
            if(shrine){
                Block(0,.76f,.46f,5.9f,3.54f,4.2f,paper);
                Block(0,.76f,-1.71f,2.1f,3.48f,.22f,cedar);
                for(int j=-4;j<=4;j++)Block(j*.21f,1.78f,-1.86f,.062f,2,.10f,wood);
                for(int j=0;j<3;j++)Block(0,.02f+j*.24f,-4.27f+j*.37f,3.35f,.26f,2.3f-j*.66f,stone);
            }
            for(int i=-1;i<=1;i+=2){
                for(int j=-1;j<=1;j++){
                    Block(i*3.24f,.74f,j*2.5f,.4f,3.6f,.4f,paint);
                    Block(i*3.24f,3.85f,j*2.5f,.77f,.49f,.75f,gold);
                }
                Block(i*1.39f,.74f,-2.5f,.34f,3.6f,.34f,paint);
                Rail(m,P(i*3.78f,.76f,-3),P(i*3.78f,.76f,3),s,paint);
                Rail(m,P(i*3.62f,.76f,-3),P(i*1.57f,.76f,-3),s,paint);
                Lantern(m,P(i*2.26f,3.69f,-2.85f),s*.86f,shrine?flame:red);
            }
            Block(0,3.87f,-2.57f,1.56f,.75f,.28f,gold);
            Block(0,3.93f,-2.61f,1.39f,.62f,.29f,black);
            Roof(m,P(0,4.72f,0),5.32f*s,4.4f*s,2.72f*s,shrine?tile:jade,shrine?.47f:.11f);
            if(!shrine)Drum(m,P(0,7.44f,0),.32f*s,.04f*s,1.12f*s,gold);
        }

        static void Gate(SkyMesh m,Vector3 p,Vector3 across,float half,float h,bool festival){
            Vector3 P(float x,float y)=>p+across*x+up*y;
            float r=h*.041f;
            for(int sign=-1;sign<=1;sign+=2){
                var post=m;
                var a=P(sign*half,-1.55f);
                var b=P(sign*half*.97f,h);
                post.Beam(a,b,r,red);
                post.Beam(a,P(sign*half*.994f,h*.135f),r*1.16f,black);
                post.Beam(P(sign*half*.994f,h*.13f),P(sign*half*.994f,h*.155f),r*1.14f,gold);
                m.Beam(b-up*r*.8f,b+up*r*.4f,r*1.46f,black);
                var e=P(sign*half,h);var tip=P(sign*half*1.22f,h*1.048f);
                m.Beam(e,tip,r*1.23f,red);
                m.Beam(e+up*r*1.55f,tip+up*r*1.55f,r*.86f,black);
                if(festival){
                    var hook=P(sign*half*.85f,h*.77f);
                    m.Beam(hook,hook-up*h*.074f,r*.12f,black);
                    Lantern(m,hook-up*h*.12f,h*.095f,flame);
                }
            }
            m.Beam(P(-half*1.13f,h*.79f),P(half*1.13f,h*.79f),r*.82f,red);
            m.Beam(P(0,h*.79f),P(0,h),r*1.03f,red);
            m.Beam(P(-half,h),P(half,h),r*1.27f,red);
            m.Beam(P(-half,h+r*1.55f),P(half,h+r*1.55f),r*.86f,black);
            if(!festival)return;
            // A braided rope and folded paper streamers mark the opening and closing gates.
            Vector3 Cord(int j)=>P(half*j*.164f,h*(.655f+.0029f*j*j));
            for(int j=-6;j<6;j++){
                m.Beam(Cord(j),Cord(j+1),r*.16f,gold);
                if(j%2!=0)continue;
                var a=Cord(j);var dx=across*h*.022f;
                for(int k=0;k<3;k++){
                    var b=a+dx*.42f-up*h*.025f;
                    m.Quad(a-dx*.5f,a+dx,b+dx,b-dx*.5f,paper);
                    a=b-dx*.71f;
                }
            }
        }

        // A diagonally climbing procession remains legible from the side.
        static void Procession(SkyMesh m,int handed){
            var along=V(.83f*handed,0,.56f).normalized;
            var across=Vector3.Cross(up,along);
            for(int j=0;j<7;j++){
                var p=along*((j-3)*2.22f)+up*(.21f+j*.34f);
                var a=p-along*1.13f;var b=p+along*1.13f;
                var x=across*2.19f;
                var down=up*(p.y+.46f);
                m.Quad(a-x,a+x,b+x,b-x,stone);
                m.Quad(a-x,a+x,a+x-down,a-x-down,granite);
                m.Quad(b-x,b+x,b+x-down,b-x-down,granite);
                for(int sign=-1;sign<=1;sign+=2)
                    m.Quad(a+x*sign,b+x*sign,b+x*sign-down,a+x*sign-down,granite);
                Gate(m,p,across,1.84f,j==0 || j==6?4.45f:4.02f,j==0);
            }
            StoneLamp(m,V(-2.9f*handed,0,3.8f),.78f);
            StoneLamp(m,V(2.9f*handed,0,-3.8f),.78f);
        }

        static void Satellite(Transform root,SkyMesh m,MeadowIslands.Plan island,System.Random rng){
            var biome=island.biome;
            float radius=island.radius;
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            int pick=rng.Next(6);
            bool building=radius>9.5f && pick<4;
            if(biome.season==SkyBiome.Climate.Bamboo){
                if(pick%2==0 || radius<=9f){
                    int stalks=Mathf.Clamp((int)radius,5,12);
                    for(int j=0;j<stalks;j++){
                        float t=j/(float)(stalks-1);
                        var p=V((t-.5f)*1.14f,0,R(-.29f,.32f))*radius;
                        MeadowTree.Plant(root,p,R(.92f,1.4f)*(.74f+.46f*Mathf.Sin(Mathf.PI*t)),rng.Next(360),TreeHabit.Bamboo,rng.Next(),biome.Rock);
                    }
                    for(int j=-2;j<=2;j++)m.Shard(V(j*.22f,0,-.33f)*radius,R(.6f,1.4f),Ink("738982"),rng);
                    return;
                }
                if(radius>8){
                    float h=radius*R(.61f,1.02f);
                    var origin=V(.11f*radius,0,0);
                    Crag(m,origin,.60f*radius,h,rng);
                    if(pick==1 && radius>13)Hall(m,origin+up*h,radius*.03f,false);
                    else Pine(m,origin+up*h,1.38f,1,rng);
                    var ledge=V(-radius*.38f,0,-radius*.12f);
                    Crag(m,ledge,.31f*radius,h*.62f,rng);
                    Pine(m,ledge+up*h*.62f,.88f,-1,rng);
                    return;
                }
                Pine(m,Vector3.zero,1.37f,1,rng);
            }else if(building && biome.season==SkyBiome.Climate.Shrine){
                if(pick==0)Pagoda(m,Vector3.zero,3,.76f);
                else Hall(m,Vector3.zero,.74f,true);
            }else if(building && biome.season==SkyBiome.Climate.Osaka){
                int count=radius<13?1:2;
                for(int j=0;j<count;j++)Shop(m,V((j-(count-1)*.5f)*5,0,0),R(.69f,.85f),rng.Next(12));
            }else if(building){
                var choices=biome.LandmarkChoices();
                var model=choices[rng.Next(choices.Count)];
                if(model){
                    var footprint=MeadowFootprint.Measure(model);
                    float size=Mathf.Min(1.5f,.38f*radius/Mathf.Max(.1f,footprint.radius));
                    biome.PlaceProp(model,root,Vector3.zero,size,R(-28,28));
                }
            }
            int trees=building?2:Mathf.Clamp(Mathf.RoundToInt(radius*.53f),3,9);
            float phase=R(0,6.28f);
            for(int i=0;i<trees;i++){
                float a=phase+i*2.4f;
                var pos=building?V(i==0?-.53f:.53f,0,.15f)*radius:
                    V(Mathf.Cos(a),0,Mathf.Sin(a)*.8f)*R(.17f,.55f)*radius;
                var tree=biome.Tree(i,rng.Next());
                MeadowTree.Plant(root,pos,R(.76f,1.27f),rng.Next(360),tree,rng.Next(),biome.Rock);
            }
        }

        static float DistrictScale(MeadowIslands.Plan island)=>Mathf.Min(1,island.size.x/37f,island.size.y/31f);

        internal static void Build(Transform root,MeadowIslands.Plan island,Vector3[] rim,SkyMesh walls,SkyMesh rock){
            var terrain=new SkyMesh();var decor=new SkyMesh();var biome=island.biome;
            for(int i=0;i<rim.Length;i++){
                var a=rim[i];var b=rim[(i+1)%rim.Length];
                var innerA=V(a.x*.91f,0,a.z*.91f);var innerB=V(b.x*.91f,0,b.z*.91f);
                var grass=biome.turf.linear;
                terrain.Quad(a,innerA,innerB,b,grass*(.93f+.055f*Mathf.Sin(i*1.31f)));
                terrain.Tri(Vector3.zero,innerB,innerA,grass);
            }
            terrain.Build("Landmark terrace",root,biome.Rock);
            var district=new GameObject("Terrace garden").transform;
            district.SetParent(root,false);
            district.localRotation=Quaternion.Euler(0,90,0);
            district.localScale=Vector3.one*DistrictScale(island);
            var random=new System.Random(island.seed);
            string name;
            if(island.satellite){
                district.localScale=Vector3.one;
                Satellite(district,decor,island,random);
                name="Island skyline";
            }else if(island.procession){
                district.localScale=Vector3.one*(island.size.y/12f);
                Procession(decor,island.stairDirection);
                Pine(decor,V(-4.4f*island.stairDirection,0,4.95f),.95f,-island.stairDirection,random);
                for(int i=0;i<5;i++)
                    decor.Shard(V((i+2)*island.stairDirection,0,-4.9f+.6f*i),.65f+(float)random.NextDouble(),granite,random);
                name="Torii stair island";
            }else if(biome.season==SkyBiome.Climate.Osaka){
                Canal(district,decor,biome,random);name="Tsutenkaku";
            }else if(biome.season==SkyBiome.Climate.Shrine){
                Sanctuary(district,decor,biome,random);name="Inari forest shrine";
            }else{
                Peaks(district,decor,biome,random);name="Jade ridge pavilion";
                RidgeStream(root,island,rim,terrain,walls,rock,random);
            }
            if(decor.Points.Count>0)decor.Build(name,district,biome.Rock);
        }
    }
}
