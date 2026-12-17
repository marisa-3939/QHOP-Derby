using UnityEngine;
using Climate=QHop.Sky.SkyBiome.Climate;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        static readonly Color straw=Ink("f5bc4c"), wheat=Ink("ffe085"), bark=Ink("6b3728"),
            cane=Ink("589557"), bambooKnot=Ink("bcce65"), rope=Ink("e2ac5e"), frost=Ink("def6ff"),
            deepIce=Ink("488cbb"), ice=Ink("78cfef"), moss=Ink("789649"), bronze=Ink("ae7244");

        // A capped, faceted spar with a separate end-grain colour. Also used for
        // the tyres, hoops and lashings, so a whole model is one vertex-colour mesh.
        static void Spar(SkyMesh m,Vector3 a,Vector3 b,float r,float end,Color c,Color cap,int sides=8)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?forward:up).normalized;
            var v=Vector3.Cross(axis,u);
            Vector3 Rim(int k){
                float t=(k+.5f)*Mathf.PI*2/sides;
                return u*Mathf.Cos(t)+v*Mathf.Sin(t);
            }
            for(int i=0;i<sides;i++){
                var p=Rim(i);var q=Rim(i+1);
                m.Quad(a+p*r,a+q*r,b+q*end,b+p*end,c);
                m.Tri(a,a+q*r,a+p*r,cap);
                m.Tri(b,b+p*end,b+q*end,cap);
            }
        }

        // Chipped asymmetrical rocks with a crown of snow or moss.
        static void Boulder(SkyMesh m,Vector3 p,float x,float h,float z,Color rock,Color crown)
        {
            Vector3 Edge(int i){
                float a=(i+.23f)*Mathf.PI/4;
                return V(x*Mathf.Cos(a),0,z*Mathf.Sin(a))*(1+.09f*Mathf.Sin(a*3));
            }
            var top=p+V(.08f*x,h,-.1f*z);
            Vector3 Ridge(int i)=>Vector3.Lerp(p+Edge(i),top,.29f)+up*h*(.43f+.1f*Mathf.Sin(i%8*2.6f));
            for(int i=0;i<8;i++){
                var a=p+Edge(i);var b=p+Edge(i+1);
                var c=Ridge(i);var d=Ridge(i+1);
                m.Tri(a,b,c,rock*.73f);m.Tri(b,c,d,rock*(1f+.16f*Mathf.Sin(i*4)));
                m.Tri(top,c,d,crown);
                // The icefall exposes the foot of the rock while it is still on the bank.
                m.Tri(p+V(-.11f*x,-Mathf.Min(.45f,h*.17f),.16f*z),b,a,rock*(.72f+.13f*Mathf.Sin(i*1.7f)));
            }
        }

        static void Sprig(SkyMesh m,Vector3 basePoint,Vector3 tip,float width,Color color)
        {
            var mid=Vector3.Lerp(basePoint,tip,.42f)+up*width*.6f;
            var side=Vector3.Cross((tip-basePoint).normalized,up)*width;
            m.Tri(basePoint,mid+side,tip,color);m.Tri(basePoint,tip,mid-side,color*.78f);
        }

        internal static void BrokenRail(Climate climate,Vector3 start,Vector3 end,SkyMesh broken)
        {
            var timber=Fence(climate);
            for(int sign=-1;sign<=1;sign+=2){
                var post=sign<0?start:end;
                for(int n=0;n<2;n++){
                    var a=post+up*(.48f+n*.42f);
                    var b=a+V(.49f+.23f*n,-.29f-n*.37f,-sign*(1.1f+.21f*n));
                    broken.Beam(a,b,.08f,timber);
                    if(climate==Climate.Winter)broken.Beam(a+up*.085f,b+up*.09f,.071f,frost);
                    broken.Tri(b+up*.1f,b-up*.08f,b-forward*.36f*sign+right*.11f,rope);
                }
                if(climate!=Climate.Autumn)broken.Beam(post+V(.23f,.09f,-.5f*sign),post+V(1.63f,.08f,-1.45f*sign),.09f,timber);
            }
        }

        internal static void Obstacle(SkyObstacle h,SkyMesh m,SkyMesh ground,SkyMesh chips)
        {
            var rng=new System.Random(107+(int)h.climate*719+(h.High?3:0));
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            bool cold=h.climate==Climate.Winter;
            var debris=cold?frost:h.climate==Climate.Bamboo?bambooKnot:h.climate==Climate.Shrine?stone:rope;
            if(h.High){
                var timber=Fence(h.climate);
                for(int i=0;i<22;i++){
                    var p=V(R(-2.5f,2.85f),.055f,R(1.38f,2.07f)*(i%2==0?1:-1));
                    if(cold || h.climate==Climate.Shrine)ground.Shard(p,R(.09f,.33f),debris,rng);
                    else ground.Beam(p,p+V(R(.12f,.5f),.01f,R(-.24f,.24f)),R(.025f,.07f),i%2==0?timber:debris);
                }
                switch(h.climate){

                    case Climate.Winter: Icefall(m);break;
                    case Climate.Bamboo: BambooRaft(m);break;
                    case Climate.Shrine: ShrineStone(m);break;
                    case Climate.Osaka: FestivalCart(m);break;
                }
            }else Crossing(h.climate,m,ground);
            if(!h.Dynamic)return;
            for(int i=0;i<34;i++){
                float x=R(-1,1)*(h.High?2.9f:4.52f);
                float z=h.High?R(1.38f,2.04f)*(i%2==0?-1:1):SkyObstacle.Skew*x+R(-.65f,.65f);
                var p=V(x,R(.01f,h.High?.82f:.31f),z);
                if(h.High && i%4==0)chips.Beam(p,p+V(.24f,.3f,R(-.49f,.54f)),.057f,rope);
                else chips.Shard(p,R(.09f,h.High?.37f:.245f),i%3==0?paper:debris,rng);
            }
        }

        static void HayStack(SkyMesh m,bool near)
        {
            for(int layer=0;layer<2;layer++)
            for(int j=0;j<3;j++){
                // Step down on the track side of the foreground stack to clear the nearest rider.
                if(near && layer==1 && j==2)continue;
                var dir=V(1,j==2?-.05f:.02f,.08f*(j-1)).normalized;
                var center=V((layer==0?-1.44f:1.36f)+.12f*Mathf.Sin(j*2),j==2?1.94f:.7f,j==2?0:(j==0?-.77f:.77f));
                if(near && j==2)center.x=-1.67f;
                Spar(m,center-dir*1.39f,center+dir*1.39f,.81f,.79f,j==2?straw:Ink("df9734"),straw,12);
                for(int k=0;k<18;k++){
                    float a=k*Mathf.PI/9f;
                    var p=center+V(0,Mathf.Sin(a),Mathf.Cos(a))*.765f;
                    var d=dir*(1.38f+.15f*Mathf.Sin(k*1.74f));
                    m.Beam(p-d,p+d,.033f,k%3==0?wheat:straw);
                }
                foreach(float d in new[]{-.85f,.85f}){
                    var a=center+dir*d;
                    Spar(m,a-dir*.084f,a+dir*.084f,.847f,.847f,j==2?red:jade,straw,12);
                }
                for(int sign=-1;sign<=1;sign+=2){
                    var at=center+dir*(sign*1.409f);
                    var rim=Vector3.Cross(dir,up).normalized;
                    var high=Vector3.Cross(rim,dir);
                    Vector3 Turn(int k){
                        float a=k*Mathf.PI/7;
                        return at+(rim*Mathf.Cos(a)+high*Mathf.Sin(a))*(.035f+.015f*k);
                    }
                    for(int k=0;k<45;k++){
                        m.Beam(Turn(k),Turn(k+1),.026f,k%4==0?rope:Ink("b97032"));
                        if(k%3==0)m.Beam(Turn(k)+high*.077f,Turn(k+1)+high*.064f,.017f,wheat);
                    }
                }
            }
        }

        static void Icefall(SkyMesh m)
        {
            Boulder(m,V(-.45f,-.12f,0),3.04f,3.42f,1.89f,Ink("586786"),frost);
            Boulder(m,V(1.46f,-.14f,-.12f),1.66f,2.14f,1.54f,deepIce,frost);
            Boulder(m,V(-.38f,2.32f,0),2.13f,1.19f,1.38f,Ink("bdd8f5"),frost);
            for(int i=0;i<8;i++){
                float z=Mathf.Sin(i*4.2f)*1.17f;
                var a=V(-2.22f+.64f*i,.14f,z);
                var b=a+V(-.37f+.08f*i,1.32f+1.55f*Mathf.Abs(Mathf.Sin(i*5f)),z*.35f);
                float w=.31f+.17f*Mathf.Cos(i*2.13f);
                Spar(m,a,b,w+.17f,w,i%2==0?deepIce:ice,ice,5);
                Spar(m,b,b+V(.12f,.34f+.58f*w,z*.12f),w,.01f,i%2==0?ice:frost,frost,5);
            }
            for(int i=-2;i<=2;i++)
                Boulder(m,V(2.48f-.21f*Mathf.Abs(i),-.07f,i*.51f),.68f,.58f+.24f*Mathf.Cos(i*2.3f),.6f,ice,frost);
        }

        static void BambooStem(SkyMesh m,Vector3 a,Vector3 b,float r,int sections)
        {
            Spar(m,a,b,r,r*.88f,cane,bambooKnot,8);
            var d=(b-a).normalized;
            for(int i=0;i<=sections;i++){
                var p=Vector3.Lerp(a,b,(float)i/sections);
                float w=r*(1.12f-.12f*i/sections);
                Spar(m,p-d*r*.16f,p+d*r*.16f,w,w,bambooKnot,rope);
            }
            Spar(m,b,b+d*r*.22f,r*.61f,r*.61f,jade,Ink("274839"));
        }

        static void BambooRaft(SkyMesh m)
        {
            for(int j=0;j<4;j++){
                float z=(j-1.5f)*.67f;
                for(int i=0;i<4;i++){
                    if(i==3 && j==3)continue;
                    float y=.27f+i*.6f;
                    var a=V(-2.98f,y,z);
                    var b=V(2.75f+.31f*Mathf.Sin(j+i*2),y+i*.097f,z+.08f*Mathf.Sin(i*3+j));
                    if(i==3){a.z+=.33f;b.z+=.33f;}
                    BambooStem(m,a,b,.34f,5);
                }
            }
            foreach(float x in new[]{-1.83f,1.84f}){
                for(int k=-1;k<=1;k++){
                    var p=V(x+.114f*k,0,0);
                    var top=p+up*(x>0?2.68f:2.5f);
                    var tint=k==0?rope:wood;
                    m.Beam(top-forward*.96f,top+forward*.96f,.068f,tint);
                    for(int sign=-1;sign<=1;sign+=2){
                        var mid=top+forward*1.33f*sign-up*.65f;
                        m.Beam(p+forward*1.31f*sign,mid,.068f,tint);
                        m.Beam(mid,top+forward*.96f*sign,.068f,tint);
                    }
                }
            }
            for(int j=0;j<3;j++){
                var p=V(-2.42f+j*1.44f,1.62f,j-1);
                var tip=p+V(2.27f,2f-.21f*j,.17f);
                BambooStem(m,p,tip,.18f,3);
                for(int i=0;i<9;i++){
                    float a=i*2.4f;
                    Sprig(m,tip,tip+V(Mathf.Sin(a),.68f*Mathf.Sin(a*3),Mathf.Cos(a))*1.36f,.16f,i%2==0?cane:bambooKnot);
                }
            }
        }

        static void ShrineStone(SkyMesh m)
        {
            Boulder(m,V(-.33f,-.1f,0),3.15f,2.74f,1.89f,Ink("555668"),moss);
            Boulder(m,V(1.64f,-.12f,.02f),1.56f,2.19f,1.63f,granite,Ink("99ad50"));
            Boulder(m,V(1.12f,-.06f,-1.17f),1.04f,1.27f,.87f,Ink("595263"),moss);
            Boulder(m,V(2.34f,-.08f,.77f),.88f,.88f,.76f,Ink("6a666f"),moss);
            StoneLamp(m,V(-.8f,2.41f,-.13f),1.01f);
            for(int sign=-1;sign<=1;sign+=2){
                var p=V(1.69f,.06f,sign*1.61f);
                Box(m,p,.24f,2.91f,.24f,red);
                Drum(m,p+up*2.9f,.23f,.15f,.22f,gold);
                Drum(m,p,.28f,.22f,.38f,black);
                Drum(m,p+right*.15f+up*1.96f,.17f,.094f,.59f,lacquer);
            }
            Vector3 Swag(float t)=>V(1.76f+.94f*(1-t*t),2.24f+.63f*t*t,1.64f*t);
            for(int i=0;i<12;i++){
                var a=Swag(i/6f-1);var b=Swag((i+1)/6f-1);
                Spar(m,a,b,.156f,.153f,i%2==0?wheat:gold,wheat,6);
                m.Beam(a+V(.12f,-.105f,-.03f),b+V(.12f,.1f,.03f),.039f,paper);
                if(i%3!=1)continue;
                for(int k=0;k<3;k++){
                    var start=a+V(.09f+.08f*k,-.1f-.26f*k,k%2==0?0:.14f);
                    var end=start+V(.08f,-.27f,k%2==0?.14f:-.14f);
                    m.Quad(start,start+forward*.26f,end+forward*.26f,end,Ink("fff9ed"));
                }
            }
        }

        static void FestivalCart(SkyMesh m)
        {
            // A festival food stall swept through the rail. Its serving hatch faces the camera.
            Box(m,V(-.12f,.39f,0),5.52f,1.02f,2.79f,cedar,true);
            for(int i=0;i<8;i++)Box(m,V(2.66f,.51f,(i-3.5f)*.34f),.1f,.83f,.31f,i%2==0?red:lacquer);
            Box(m,V(.1f,1.34f,0),5.86f,.18f,3.19f,rope,true);
            for(int sign=-1;sign<=1;sign+=2){
                for(int j=-1;j<=1;j+=2){
                    Box(m,V(sign*2.44f,1.45f,j*1.28f),.15f,1.88f,.15f,cedar);
                    var hub=V(2.68f*sign,.49f,j*.89f);
                    Spar(m,hub,hub+right*.17f*sign,.51f,.51f,black,black,12);
                    Spar(m,hub,hub+right*.19f*sign,.37f,.37f,wood,bronze,12);
                    Spar(m,hub,hub+right*.23f*sign,.15f,.15f,black,gold);
                }
                Lantern(m,V(2.81f,2.62f,1.64f*sign),.91f,red);
            }
            Box(m,V(-.46f,1.52f,0),4.46f,1.61f,2.53f,wood);
            for(int sign=-1;sign<=1;sign+=2){
                for(int j=0;j<7;j++){
                    float x=-2.27f+j*.61f;
                    Box(m,V(x,1.57f,sign*1.28f),.56f,1.55f,.09f,j%2==0?cedar:wood);
                    Box(m,V(x,2.53f,sign*1.35f),.58f,.68f,.07f,tile);
                    Box(m,V(x,2.63f,sign*1.4f),.58f,.064f,.055f,rope);
                }
                m.Beam(V(2.87f,3.37f,0),V(2.87f,3.37f,sign*2.03f),.053f,cedar);
            }
            Box(m,V(2.22f,1.53f,0),.96f,.12f,1.83f,black);
            for(int i=0;i<6;i++){
                var snack=V(2.17f+.4f*(i%2),1.64f,(i/2-1)*.52f);
                Drum(m,snack,.22f,.19f,.21f,straw);
                Drum(m,snack+up*.21f,.19f,.12f,.08f,Ink("a14424"));
                m.Beam(snack+V(-.1f,.29f,.09f),snack+V(.11f,.29f,-.1f),.028f,paper);
                Box(m,V(2.68f,2.64f,(i-2.5f)*.46f),.08f,.63f,.415f,tile,true);
                Box(m,V(2.73f,2.71f,(i-2.5f)*.46f),.018f,.07f,.415f,paper);
            }
            for(int i=0;i<9;i++){
                float z=(i-4)*.42f;
                Color paint=i%2==0?red:paper;
                var apex=V(-.13f,4f,z);
                for(int sign=-1;sign<=1;sign+=2){
                    var end=V(3.1f*sign,3.3f,z);
                    var w=forward*.212f;
                    m.Quad(apex-w,apex+w,end+w,end-w,paint);
                    Box(m,end-up*.18f,.1f,.19f,.42f,paint,true);
                }
            }
            m.Beam(V(-.13f,4.03f,-2),V(-.13f,4.03f,2),.085f,black);
        }
    }
}
