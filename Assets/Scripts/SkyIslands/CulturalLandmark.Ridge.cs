using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        // Stepped rock ribs share their corners. The green top of each rib
        // leaves a lip for a wind-shaped pine or a pavilion foundation.
        static void Crag(SkyMesh m,Vector3 p,float radius,float h,Random rng){
            const int n=9;
            var ring=new Vector3[n];
            float R()=> (float)rng.NextDouble();
            float phase=R()*6;
            var rock=Ink("487876");var pale=Ink("77978a");var turf=Ink("8eb64c");
            for(int j=0;j<n;j++){
                float angle=phase+j*(2*Mathf.PI/n);
                ring[j]=V(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.91f+.17f*R())*radius;
            }
            Vector3[] previous=null;
            for(int k=0;k<6;k++){
                float span=k==0?1:k==1?.84f:k==2?.74f:k==3?.55f:k==4?.52f:.46f;
                float level=k==0?-.07f:k==1?.24f:k==2?.52f:k==3?.57f:k==4?.96f:1;
                var row=new Vector3[n];
                for(int j=0;j<n;j++){
                    float offset=k==0 || k==5?0:(R()-.5f)*(k==1?.32f:.054f);
                    row[j]=p+ring[j]*(span+.092f*(R()-.5f))+V(-.12f*radius*(1-level),(level+offset)*h,0);
                }
                for(int j=0;j<n;j++){
                    int next=(j+1)%n;
                    var c=Color.Lerp(rock,pale,R()*.83f);
                    if(k==5 || k==3)c=Color.Lerp(c,turf,.4f+.57f*R());
                    if(k!=0){
                        m.Tri(previous[j],row[j],row[next],c);
                        m.Tri(previous[j],row[next],previous[next],c*(.79f+.24f*R()));
                    }
                    if(k==5)m.Tri(p+up*h,row[next],row[j],turf);
                }
                previous=row;
            }
        }

        static void Pine(SkyMesh m,Vector3 p,float s,int sign,Random rng){
            var bend=V(.22f*sign,1.72f,.1f)*s+p;
            var tip=bend+V(1.2f*sign,1.1f,0)*s;
            m.Beam(p-up*.2f,bend,s*.14f,cedar);
            m.Beam(bend,tip,s*.11f,cedar);
            for(int j=0;j<4;j++){
                var a=Vector3.Lerp(bend,tip,j/3f);
                var b=a+V(j==3?.12f:(j%2==0?-1:1)*sign*1.36f,.31f,(float)rng.NextDouble()-.5f)*s;
                m.Beam(a,b,.081f*s,wood);
                Drum(m,b-up*.21f*s,.96f*s,1.38f*s,.37f*s,Ink("256350"),7);
                Drum(m,b+up*.16f*s,1.38f*s,.46f*s,.49f*s,j%2==0?Ink("589644"):Ink("77aa43"),7);
            }
        }

        static void Peaks(Transform root,SkyMesh m,SkyBiome biome,Random rng){
            Crag(m,V(7,0,3),11.6f,15.3f,rng);
            Crag(m,V(-10,0,3),8.7f,15.3f,rng);
            Crag(m,V(-6,0,11),7.7f,20,rng);
            Crag(m,V(15,0,9),6.8f,11,rng);
            Crag(m,V(-16,0,-3),6.2f,7.4f,rng);
            Crag(m,V(13,0,-6),5.4f,5.9f,rng);
            Hall(m,V(7,15.3f,3),1.02f,false);
            Bridge(m,V(-2,15.35f,2),11.2f,2.4f,1.45f,lacquer);
            Pine(m,V(-10,15.3f,3),1.55f,-1,rng);
            Pine(m,V(-6,20,11),.93f,1,rng);
            Pine(m,V(15,11,9),1.18f,1,rng);
            Pine(m,V(-16,7.4f,-3),1.06f,-1,rng);
            Pine(m,V(13,5.9f,-6),.91f,1,rng);
            var pool=new SkyMesh();
            var blue=Ink("35b9c4");var foam=Ink("d9fff5");
            var source=V(5.6f,15.36f,-.6f);
            var rim=new Vector3[16];
            for(int j=0;j<rim.Length;j++){
                float a=j*Mathf.PI/8;
                rim[j]=V(Mathf.Cos(a)*10,.14f,-12+Mathf.Sin(a)*6.6f)*(.91f+.18f*(float)rng.NextDouble());
            }
            for(int j=0;j<rim.Length;j++)pool.Tri(V(0,.11f,-12),rim[j],rim[(j+1)%rim.Length],blue*(j%2==0?1:.92f));
            Vector3[] stream={source,source+V(0,0,-2.1f),V(5.1f,12,-4.9f),V(4.5f,9.3f,-5.9f),V(4.3f,8.6f,-7.2f),V(4,.14f,-10)};
            for(int j=1;j<stream.Length;j++){
                for(int k=-3;k<3;k++){
                    var a=stream[j-1];var b=stream[j];
                    var dx=right*(.35f+j*.048f);
                    var prev=right*(.35f+(j-1)*.048f);
                    pool.Quad(a+prev*k,a+prev*(k+1),b+dx*(k+1),b+dx*k,k==-3 || k==2?foam:blue*(1.28f+.23f*k));
                }
            }
            for(int j=0;j<11;j++){
                var p=V(1.6f+j*.49f,.19f,-10-(float)rng.NextDouble()*1.1f);
                pool.Shard(p,.42f+(float)rng.NextDouble()*.67f,foam,rng);
            }
            pool.Build("Jade falls",root,biome.Water);
            for(int sign=-1;sign<=1;sign+=2)for(int i=0;i<11;i++){
                float z=-15+i*2.8f;
                var foot=V(sign*(17.9f+(float)rng.NextDouble()*2.1f),0,z);
                MeadowTree.Plant(root,foot,.84f+(float)rng.NextDouble()*.84f,rng.Next(360),TreeHabit.Bamboo,rng.Next(),biome.Rock);
            }
            for(int i=0;i<17;i++){
                float a=i*Mathf.PI/16;
                m.Shard(V(Mathf.Cos(a)*11,0,-12-Mathf.Sin(a)*6.74f),.74f+(float)rng.NextDouble()*1.52f,Ink("749384"),rng);
            }
        }

        // The upper waterfall drains into a pool. Carry it across the terrace
        // to the actual front ledge, then trace the same rock bed as a lake spill.
        static void RidgeStream(Transform root,MeadowIslands.Plan island,Vector3[] rim,SkyMesh terrace,SkyMesh walls,SkyMesh rocks,Random rng){
            float edge=0;
            foreach(var point in rim)if(Mathf.Abs(point.z)<11)edge=Mathf.Min(edge,point.x);
            if(edge>=-16)return;
            var stream=new SkyMesh();var bank=new SkyMesh();
            Vector3[] knots={V(-12,.19f,0),V(-18,.16f,-2.7f),V(edge*.72f,.16f,-1.4f),V(edge*.89f,.14f,1)};
            var cyan=Ink("42bfca");var froth=Ink("bcf3ea");
            var width=Vector3.forward*.89f;
            for(int j=1;j<knots.Length;j++){
                var a=knots[j-1];var b=knots[j];
                for(int i=-3;i<3;i++)
                    stream.Quad(a+width*i,a+width*(i+1),b+width*(i+1),b+width*i,
                        i==-3 || i==2?froth:cyan*(1.16f+.11f*i));
                for(int side=-1;side<=1;side+=2){
                    for(int i=1;i<=4;i++){
                        var at=Vector3.Lerp(a,b,i*.25f)+width*side*(3.15f+(float)rng.NextDouble());
                        bank.Shard(at,.8f+(float)rng.NextDouble()*1.37f,i%2==1?Ink("739179"):Ink("628980"),rng);
                    }
                }
            }
            stream.Build("Jade outflow",root,island.biome.Water);
            bank.Build("River stones",root,island.biome.Rock);
            var lip=knots[knots.Length-1];
            SkyWaterfall.Build(island.biome,root,lip-width*3,lip+width*3,Vector3.left,island.depth,rng,terrace,walls,rocks);
        }

        static void Pagoda(SkyMesh m,Vector3 p,int floors,float scale){
            for(int i=0;i<floors;i++){
                float s=scale*(1-.067f*i);
                Box(m,p,4.48f*s,2.97f*s,4.48f*s,paper);
                for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++){
                    if(a==0 && b==0)continue;
                    Box(m,p+V(a*2.23f,0,b*2.23f)*s,.37f*s,2.94f*s,.37f*s,red);
                }
                Box(m,p+up*2.16f*s,5.35f*s,.62f*s,5.35f*s,lacquer,true);
                Roof(m,p+up*2.85f*s,4.7f*s,4.7f*s,2.22f*s,tile,.045f);
                p+=up*s*(i==floors-1?5.07f:3.95f);
            }
            m.Beam(p,p+up*3.25f*scale,.116f*scale,gold);
            for(int j=0;j<5;j++)Drum(m,p+up*j*.51f*scale,(.58f-j*.072f)*scale,.17f*scale,.34f*scale,gold);
        }

        static void Sanctuary(Transform root,SkyMesh m,SkyBiome biome,Random rng){
            Box(m,V(-2,-.42f,7),24,5.39f,12.7f,granite);
            Box(m,V(-2,4.97f,7),24.6f,.48f,13.1f,stone);
            Hall(m,V(-2,5.45f,7),1.74f,true);
            Pagoda(m,V(13,0,1),5,1.04f);
            for(int i=0;i<24;i++){
                float y=5.45f*(i+1)/24;
                var step=V(-2,y,-20.1f+i*.91f);
                Box(m,step-up*(y+.27f),8.2f,y+.27f,.92f,i%2==0?light:stone);
                if(i==0)Gate(m,step,right,3.65f,7.15f,true);
                if(i%4==1)for(int k=-1;k<=1;k+=2){
                    Box(m,step+right*k*4.65f-up*(y+.2f),1.3f,y+.2f,1.51f,granite);
                    StoneLamp(m,step+right*k*4.65f,.86f);
                }
            }
            for(int sign=-1;sign<=1;sign+=2){
                Rail(m,V(-2+sign*4.21f,5.46f,.61f),V(-2+sign*12,5.46f,.61f),1.47f,red);
                for(int i=0;i<15;i++){
                    float z=-15.5f+i*2.3f;
                    var foot=V(sign*(17.6f+3*(float)rng.NextDouble()),0,z);
                    MeadowTree.Plant(root,foot,.8f+.92f*(float)rng.NextDouble(),rng.Next(360),
                        i%6==2?TreeHabit.Maple:TreeHabit.Cedar,rng.Next(),biome.Rock);
                }
                for(int i=0;i<5;i++){
                    var pos=V(-2+sign*(8.3f+i*.45f),0,-16+i*3.12f);
                    MeadowTree.Plant(root,pos,.84f+.38f*(float)rng.NextDouble(),rng.Next(360),
                        i%3==1?TreeHabit.Maple:TreeHabit.Cedar,rng.Next(),biome.Rock);
                }
            }
            for(int j=-4;j<=4;j++)MeadowTree.Plant(root,V(j*3.6f,0,17),1.4f+.46f*(float)rng.NextDouble(),
                rng.Next(360),TreeHabit.Cedar,rng.Next(),biome.Rock);
            // Lead the eye up the steps from a small stone forecourt. Keep the
            // plantings below the lowest lintel even from the far camera.
            for(int j=0;j<6;j++){
                var at=V(-2,-.15f,-21.04f-j*1.035f);
                Box(m,at,6.6f,.24f,1.01f,j%2==0?stone:light);
            }
            for(int side=-1;side<=1;side+=2){
                StoneLamp(m,V(-2+side*4.33f,0,-24.9f),1.19f);
                for(int j=0;j<14;j++){
                    float x=6.65f+j*.7f;
                    var foot=V(-2+side*x,0,-23f+j*.32f+(float)rng.NextDouble()*2.1f);
                    var moss=j%4==0?Ink("8d4034"):j%3==0?Ink("739734"):Ink("456837");
                    m.Shard(foot,.82f+(float)rng.NextDouble()*1.91f,moss,rng);
                    if(j%3==0)m.Shard(foot+V(.1f,0,-1.26f),.93f,granite,rng);
                }
            }
        }
    }
}
