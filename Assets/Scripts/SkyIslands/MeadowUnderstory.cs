using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal enum MeadowCover { RoundShrub, Lavender, Stone, Daisies, DryShrub, BareShrub }

    internal sealed class MeadowUnderstory
    {
        internal readonly SkyMesh mesh=new SkyMesh();
        internal readonly MeadowFootprint footprint;
        internal readonly MeadowCover kind;
        readonly Random rng;readonly bool snow;
        static Color Ink(string s)=>SkyMesh.Paint(s);
        static readonly Color Deep=Ink("407047"),Leaf=Ink("75a64b"),Bud=Ink("a0bc58"),
            Sage=Ink("688d72"),Silver=Ink("97b596"),Violet=Ink("7854a5"),Lilac=Ink("bd96e0"),
            Bark=Ink("795a41"),Stone=Ink("a49b99"),Chalk=Ink("d2c4ab"),Pollen=Ink("edbb48");
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        static Vector3 Dir(float angle)=>new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
        public MeadowUnderstory(MeadowCover kind,float size,int seed,bool snow=false){
            this.kind=kind;this.snow=snow;rng=new Random(seed);
            switch(kind){
                case MeadowCover.RoundShrub: Shrub(size,false);break;
                case MeadowCover.DryShrub: Shrub(size,true);break;
                case MeadowCover.BareShrub: BareShrub(size);break;
                case MeadowCover.Lavender: LavenderClump(size);break;
                case MeadowCover.Daisies: Flowers(size);break;
                case MeadowCover.Stone:
                    Knob(Vector3.up*size*.23f,new Vector3(size*R(.74f,1.08f),size*R(.54f,.91f),size*R(.50f,.79f)),rng.Next(5,8),Color.Lerp(Stone,Chalk,R(0,.6f)));
                    break;
            }
            footprint=new MeadowFootprint(mesh.Points);
        }
        // Each dome shares its ring corners. A staggered shoulder and a slanted
        // top produce broad lit planes rather than a regular stack of polygons.
        void Knob(Vector3 c,Vector3 axes,int n,Color color){
            float phase=R(0,6.28f),yaw=R(0,360);
            var turn=Quaternion.Euler(0,yaw,0);
            Vector3 P(float a,float y,float w)=>c+turn*Vector3.Scale(Dir(a)*w+Vector3.up*y,axes);
            var low=new Vector3[n];var high=new Vector3[n];
            for(int i=0;i<n;i++){
                float a=phase+6.283f*(i+R(-.12f,.12f))/n;
                low[i]=P(a,R(-.40f,-.14f),R(.90f,1.06f));
                high[i]=P(a+.29f,R(.39f,.70f),R(.66f,.94f));
            }
            var crown=P(phase,R(.90f,1.07f),.15f);var basePoint=P(phase+2.6f,-.9f,.13f);
            for(int i=0;i<n;i++){
                int j=(i+1)%n;
                mesh.Tri(basePoint,low[i],low[j],color*.73f);
                mesh.Tri(low[i],high[i],high[j],color*R(.85f,1.02f));
                mesh.Tri(low[i],high[j],low[j],color*R(.81f,.97f));
                mesh.Tri(high[i],crown,high[j],(snow?Ink("e2eef2"):color)*R(.98f,1.10f));
            }
        }
        void Shrub(float s,bool dry){
            var deep=dry?Ink("916037"):Deep;var bud=dry?Ink("e2b350"):Bud;
            var green=dry?Color.Lerp(Ink("b08745"),bud,R(.18f,.78f)):Color.Lerp(Leaf,Bud,R(.05f,.60f));
            float h=s*R(.75f,1.12f),phase=R(0,6.28f);
            var core=Vector3.up*h*(dry?1.04f:.66f);
            mesh.Beam(Vector3.down*.03f,core,s*.105f,Bark);
            Knob(core,new Vector3(s*.75f,h*.72f,s*.70f),8,green);
            int lobes=rng.Next(2,4);
            for(int i=0;i<lobes;i++){
                var dir=Dir(phase+6.28f*(i+R(-.28f,.28f))/lobes);
                var c=dir*s*R(.64f,.90f)+Vector3.up*h*(R(.32f,.67f)+(dry?.37f:0));
                float l=s*R(.37f,.62f);
                var fork=Vector3.up*h*(dry?.38f:.12f);
                mesh.Beam(fork,c,l*(dry?.17f:.12f),Bark);
                Knob(c,new Vector3(l,l*R(.76f,1.08f),l*.88f),rng.Next(6,9),Color.Lerp(deep,green,R(.48f,.95f)));
                if(i%2==0){
                    var sprig=c+dir*l*.46f+Vector3.up*l*.62f;
                    var side=Vector3.Cross(Vector3.up,dir);
                    Blade(sprig,sprig+(dir*.40f+side*.19f+Vector3.up*.18f)*l,l*.12f,bud);
                    Blade(sprig,sprig+(dir*.16f-side*.37f+Vector3.up*.31f)*l,l*.13f,Color.Lerp(bud,green,.35f));
                }
            }
        }
        void BareShrub(float size){
            int stems=rng.Next(4,8);
            float phase=R(0,6.28f),height=size*R(.82f,1.32f);
            var lean=Dir(R(0,6.28f))*size*R(.05f,.28f);
            var bark=Color.Lerp(Ink("634a46"),Ink("81604a"),R(0,1));
            var twig=Color.Lerp(bark,Ink("b89479"),.62f);
            for(int i=0;i<stems;i++){
                var dir=Dir(phase+6.28f*(i+R(-.3f,.3f))/stems);
                var across=Vector3.Cross(Vector3.up,dir);
                var root=dir*size*R(.04f,.18f)-Vector3.up*.055f;
                var knee=root+dir*size*R(.12f,.39f)+Vector3.up*height*R(.24f,.43f);
                var fork=knee+dir*size*R(.13f,.39f)+lean+Vector3.up*height*R(.22f,.38f);
                float girth=size*R(.048f,.076f);
                Twig(root,knee,girth,girth*.72f,bark);
                Twig(knee,fork,girth*.76f,girth*.43f,bark);
                for(int side=-1;side<=1;side+=2){
                    var bend=fork+across*(side*size*R(.10f,.29f))+dir*size*R(.05f,.19f)+Vector3.up*height*R(.09f,.23f);
                    var tip=bend+lean*.4f+across*(side*size*R(.035f,.19f))+Vector3.up*height*R(.10f,.34f);
                    Twig(fork,bend,girth*.47f,girth*.26f,twig);
                    Twig(bend,tip,girth*.28f,0,twig);
                }
                var spur=knee-across*size*R(.12f,.32f)+dir*size*.23f+Vector3.up*height*R(.13f,.33f);
                Twig(knee,spur,girth*.41f,0,bark);
            }
        }
        void Twig(Vector3 a,Vector3 b,float baseRadius,float tipRadius,Color tint){
            var direction=(b-a).normalized;
            var x=Vector3.Cross(direction,Mathf.Abs(direction.y)>.9f?Vector3.forward:Vector3.up).normalized;
            var y=Vector3.Cross(direction,x);
            for(int i=0;i<5;i++){
                float t=i*Mathf.PI*2/5,u=(i+1)*Mathf.PI*2/5;
                var n=x*Mathf.Cos(t)+y*Mathf.Sin(t);
                var m=x*Mathf.Cos(u)+y*Mathf.Sin(u);
                var p=a+n*baseRadius;var q=a+m*baseRadius;
                if(tipRadius==0)mesh.Tri(p,q,b,tint);
                else mesh.Quad(p,q,b+m*tipRadius,b+n*tipRadius,tint);
            }
        }
        void Blade(Vector3 p,Vector3 tip,float width,Color tint){
            var mid=Vector3.Lerp(p,tip,.48f);var side=Vector3.Cross(Vector3.up,tip-p).normalized*width;
            var spine=mid+Vector3.up*width*.58f;
            mesh.Tri(p,mid-side,spine,tint*.81f);mesh.Tri(p,spine,mid+side,tint);
            mesh.Tri(mid-side,tip,spine,tint*.88f);mesh.Tri(spine,tip,mid+side,tint);
        }
        void LavenderClump(float s){
            int stalks=rng.Next(7,13);float phase=R(0,6.28f),height=R(1.0f,1.48f)*s;
            for(int i=0;i<stalks;i++){
                var d=Dir(phase+2.40f*i+R(-.27f,.27f));
                float spread=Mathf.Sqrt((i+.3f)/stalks);
                var root=d*(s*spread*.13f)-Vector3.up*.025f;
                var joint=root+d*s*spread*.31f+Vector3.up*height*.26f;
                var tip=d*s*(spread*R(.55f,.83f))+Vector3.up*height*(1.04f-.36f*spread+R(-.10f,.15f));
                var tint=Color.Lerp(Sage,Silver,R(0,.82f));
                mesh.Beam(root,joint,.024f*s,tint);mesh.Beam(joint,tip,.018f*s,tint);
                for(int j=0;j<3;j++){
                    var leafDir=Quaternion.Euler(0,(j-1)*51,0)*d;
                    var basePoint=Vector3.Lerp(root,joint,j*.23f);
                    Blade(basePoint,basePoint+(leafDir*R(.26f,.54f)+Vector3.up*R(.16f,.37f))*s,s*.058f,tint);
                }
                var flower=Color.Lerp(Violet,Lilac,R(.08f,.77f));
                int whorls=rng.Next(3,5);
                var stalk=(tip-joint).normalized;
                mesh.Beam(tip-stalk*.19f*s,tip+stalk*.13f*s,.022f*s,Color.Lerp(Sage,flower,.65f));
                for(int j=0;j<whorls;j++){
                    float u=j/(float)(whorls-1),w=s*Mathf.Lerp(.109f,.063f,u);
                    var c=tip+stalk*(u*.30f-.18f)*s;
                    Knob(c,new Vector3(w,w*1.07f,w*.86f),5,Color.Lerp(flower,Lilac,u*.5f));
                    var petal=Quaternion.Euler(0,j*104,0)*d;
                    Blade(c,c+(petal*1.18f+Vector3.up*.80f)*w,w*.42f,Color.Lerp(flower,Lilac,.62f));
                }
            }
        }
        void Flowers(float s){
            int count=rng.Next(4,8);float phase=R(0,6.28f);
            for(int i=0;i<count;i++){
                var d=Dir(phase+i*2.4f);var p=d*s*R(.05f,.50f)+Vector3.up*s*R(.32f,.71f);
                mesh.Beam(d*s*.05f-Vector3.up*.02f,p,s*.022f,Leaf);
                Blade(p*.27f,p*.27f+(d*.33f+Vector3.up*.17f)*s,s*.07f,Leaf);
                for(int j=0;j<6;j++){var ray=Dir(phase+j*1.047f);Blade(p,p+ray*s*.22f+Vector3.up*s*.04f,s*.069f,Chalk*1.21f);}
                Knob(p,new Vector3(.075f,.055f,.075f)*s,5,Pollen);
            }
        }
    }
}
