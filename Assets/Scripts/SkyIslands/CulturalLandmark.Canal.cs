using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        static readonly Color[] blinds={Ink("cf3c37"),Ink("158689"),Ink("364978"),Ink("f48443")};
        static void Shop(SkyMesh m,Vector3 p,float s,int style){
            Vector3 P(float x,float y,float z)=>p+V(x,y,z)*s;
            void Block(float x,float y,float z,float w,float h,float d,Color c)=>Box(m,P(x,y,z),w*s,h*s,d*s,c);
            var dye=blinds[style%blinds.Length];
            float h=style%3==0?4.45f:5.6f;
            Block(0,-.19f,0,5.65f,h+.19f,4.4f,style%2==0?paper:Ink("e1ae82"));
            Block(0,.1f,-2.25f,5.65f,2.6f,.21f,cedar);
            Block(0,.2f,-2.38f,4.8f,1.85f,.1f,Ink("ffb155"));
            Block(0,2.49f,-2.5f,6,.22f,1.63f,black);
            Block(0,2.96f,-2.22f,4.86f,h-3.28f,.17f,black);
            for(int j=-2;j<=2;j++){
                Block(j*1.05f,.15f,-2.46f,.16f,2.34f,.14f,wood);
                Block(j*.94f,3.08f,-2.34f,.71f,h-3.53f,.1f,style%2==0?gold:glass);
                Block(j*1.06f,1.81f,-3.18f,.99f,.72f,.08f,dye);
                Block(j*1.06f,1.93f,-3.23f,.16f,.43f,.04f,paper);
            }
            for(int sign=-1;sign<=1;sign+=2){
                Block(2.65f*sign,0,-2.28f,.24f,h,.24f,wood);
                Lantern(m,P(2.64f*sign,1.82f,-3.14f),s*.87f,style%2==0?red:flame);
            }
            Roof(m,P(0,h,0),3.32f*s,3.08f*s,1.65f*s,style%2==0?tile:glass,.72f);
        }

        // A solid arch with a bowed parapet. The span can also join cliff ledges.
        static void Bridge(SkyMesh m,Vector3 p,float span,float width,float lift,Color paint){
            const int steps=14;
            Vector3 At(int i,float side,float drop=0){
                float t=i*2f/steps-1;
                return p+V(span*.5f*t,(1-t*t)*lift-drop,width*.5f*side);
            }
            for(int i=0;i<steps;i++){
                m.Quad(At(i,-1),At(i,1),At(i+1,1),At(i+1,-1),wood*(i%2==0?1:.89f));
                for(int sign=-1;sign<=1;sign+=2){
                    float a=.61f+.49f*Mathf.Pow((i-7)/7f,2);
                    float b=.61f+.49f*Mathf.Pow((i-6)/7f,2);
                    m.Quad(At(i,sign),At(i+1,sign),At(i+1,sign,b),At(i,sign,a),paint);
                    if(sign==1)m.Quad(At(i,-1,a),At(i+1,-1,b),At(i+1,1,b),At(i,1,a),cedar);
                    foreach(float h in new[]{.41f,1.11f})
                        m.Beam(At(i,sign,-h),At(i+1,sign,-h),.098f,paint);
                    if(i%2==0 || i==steps-1){
                        int k=i==steps-1?steps:i;
                        m.Beam(At(k,sign),At(k,sign,-1.35f),.13f,paint);
                        Drum(m,At(k,sign,-1.35f),.25f,.15f,.21f,gold);
                    }
                }
            }
        }

        static readonly Vector3 towerScale=V(.69f,.64f,.69f);
        const float TowerSetback=8.3f;
        internal static Vector3 TowerTip(MeadowIslands.Plan island){
            // The district is rotated 90 degrees around Y relative to the island.
            var offset=right*TowerSetback+up*(Tsutenkaku.Height*towerScale.y);
            return island.center+island.heading*offset*DistrictScale(island);
        }

        static void Canal(Transform root,SkyMesh m,SkyBiome biome,Random rng){
            var tower=new SkyMesh();Tsutenkaku.Build(tower);
            var t=tower.Build("Observation decks",root,biome.Rock).transform;
            t.localScale=towerScale;t.localPosition=V(0,0,TowerSetback);
            t.localRotation=Quaternion.Euler(0,6,0);
            var water=new SkyMesh();
            Box(water,V(0,.01f,-9),31,.13f,9,Ink("3eb9c6"));
            Box(water,V(0,.02f,-16),8,.13f,8,Ink("2caaba"));
            for(int i=0;i<45;i++){
                var p=V((float)rng.NextDouble()*28-14,.17f,(float)rng.NextDouble()*8-13);
                water.Tri(p,p+V(.4f,0,.21f),p+right*(float)rng.NextDouble()*2,Ink("bcece5"));
            }
            water.Build("Canal",root,biome.Water);
            Box(m,V(0,-.21f,-2.1f),32,1.22f,5.6f,granite);
            Box(m,V(0,1.01f,-2.1f),32,.22f,5.8f,stone);
            // A short lane leads from the raised quay through the tower's open base.
            Box(m,V(0,-.06f,6.75f),2.52f,.16f,9.8f,stone);
            for(int i=0;i<4;i++)
                Box(m,V(0,0,.96f+i*.32f),2.52f,1.004f-i*.226f,.32f,i%2==0?stone:granite);
            for(int sign=-1;sign<=1;sign+=2){
                Box(m,V(10*sign,-.22f,-15.9f),12,1.47f,5.45f,granite);
                Box(m,V(10*sign,1.25f,-15.9f),12.2f,.22f,5.7f,stone);
                for(int j=0;j<3;j++){
                    Shop(m,V(sign*(3.7f+5.34f*j),1.23f,-1.3f),.80f+.08f*(j%2),rng.Next(12));
                    Box(m,V(sign*(6+4*j),.12f,-5.14f),.52f,1.53f,.55f,wood);
                }
                Rail(m,V(sign*5,1.48f,-13.3f),V(sign*15,1.48f,-13.3f),1.1f,red);
                StoneLamp(m,V(sign*6.1f,1.48f,-16.8f),1.05f);
                for(int i=0;i<6;i++){
                    var foot=V(sign*(17.6f+(float)rng.NextDouble()*2),0,-13+i*4.8f);
                    MeadowTree.Plant(root,foot,1.08f+(float)rng.NextDouble()*.52f,rng.Next(360),TreeHabit.Cherry,rng.Next(),biome.Rock);
                }
                for(int i=0;i<3;i++)
                    MeadowTree.Plant(root,V(sign*(9+3*i),0,10+i*2),1.15f,rng.Next(360),TreeHabit.Cherry,rng.Next(),biome.Rock);
            }
            Bridge(m,V(0,1.49f,-15.8f),10.5f,3.65f,2.17f,red);
            // A small covered passenger boat sits between the two quays.
            Box(m,V(7,.14f,-9),6.4f,.53f,1.65f,cedar);
            Box(m,V(7,.67f,-9),3.8f,1.01f,1.44f,paper);
            Box(m,V(7,1.68f,-9),4.24f,.25f,1.93f,tile);
            for(int j=0;j<4;j++)Box(m,V(5.65f+j*.91f,.75f,-9.75f),.68f,.68f,.12f,glass);
        }
    }
}
