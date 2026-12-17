using UnityEngine;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        static void EndGrain(SkyMesh m,Vector3 point,Vector3 dir,float radius){
            for(int i=0;i<5;i++){
                float r=radius*(.87f-i*.17f);
                var next=point+dir*.009f;
                Spar(m,point,next,r,r,bronze,i%2==0?Ink("e7ad69"):Ink("b87540"),12);
                point=next;
            }
        }

        internal static void TimberPile(SkyMesh m){
            const float radius=.43f;
            var centers=new[]{V(0,radius,-radius),V(0,radius,radius),V(0,radius*(1+Mathf.Sqrt(3)),0)};
            for(int i=0;i<3;i++){
                var a=centers[i]-right*(2.05f+.06f*i);
                var b=centers[i]+right*(2.91f-.09f*i);
                Spar(m,a,b,radius,radius,i==2?wood:bark,bronze,12);
                EndGrain(m,b,right,radius);
                EndGrain(m,a,-right,radius);
                for(int j=0;j<9;j++){
                    float t=j*2.4f;
                    var edge=V(0,Mathf.Cos(t),Mathf.Sin(t))*.421f;
                    m.Beam(Vector3.Lerp(a,b,.05f+.04f*(j%3))+edge,Vector3.Lerp(a,b,.84f+.04f*(j%4))+edge,
                        .014f,j%3==0?bronze:cedar);
                }
            }
            // A rope follows the convex hull, with tangent runs between the logs.
            foreach(float x in new[]{-1.38f,-1.26f,1.89f,2.01f}){
                Vector3 Loop(int j){
                    float t=(j+.5f)*Mathf.PI/12;
                    var n=V(0,Mathf.Cos(t),Mathf.Sin(t));
                    var best=centers[0];
                    foreach(var c in centers)if(Vector3.Dot(n,c)>Vector3.Dot(n,best))best=c;
                    return best+right*x+n*.459f;
                }
                for(int j=0;j<24;j++)Spar(m,Loop(j),Loop(j+1),.061f,.061f,rope,bronze,6);
            }
        }

        static void Toadstool(SkyMesh m,Vector3 basePoint,float r,bool scarlet){
            var cream=Ink("fff2d9");
            var cap=scarlet?Ink("d93420"):Ink("a76232");
            var top=basePoint+up*r*1.36f;
            Spar(m,basePoint,top,.32f*r,.19f*r,cream,cream);
            Drum(m,top-up*.08f*r,.68f*r,r,.12f*r,cream,10);
            Drum(m,top+up*.04f*r,r,.62f*r,.52f*r,cap,10);
            Drum(m,top+up*.56f*r,.62f*r,.23f*r,.17f*r,cap,10);
            if(!scarlet)return;
            Drum(m,top+up*.71f*r,.18f*r,.16f*r,.047f*r,cream,6);
            for(int j=0;j<5;j++){
                float t=(j*2+.5f)*Mathf.PI/5;
                var n=V(Mathf.Cos(t),0,Mathf.Sin(t));
                var spot=top+(up*.34f+n*.77f)*r;
                var normal=(n+up*.73f).normalized;
                Spar(m,spot-normal*.045f*r,spot+normal*.048f*r,r*.132f,r*.127f,cream,cream,6);
            }
        }

        internal static void FallenTree(SkyMesh m){
            var a=V(-4.36f,.7f,-.36f);var b=V(2.76f,.53f,.3f);
            // The trunk has sunk into the verge. Use an uneven break with a
            // darker hollow instead of the sawn growth rings of the timber pile.
            Vector3 Heart(float t)=>Vector3.Lerp(a,b,t)+V(0,-.13f*Mathf.Sin(t*3.14f),-.26f*Mathf.Sin(t*4.7f));
            Vector3 Rim(int i,int j){
                float t=i*.25f;
                float angle=j*Mathf.PI/6+.12f*t;
                float radius=(.87f-.31f*t)*(1+.076f*Mathf.Sin(j*3.7f+i));
                float split=i==4?.22f*Mathf.Sin(j*5)+.13f*Mathf.Cos(j*4):0;
                return Heart(t)+V(split,Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius);
            }
            var heart=Heart(1);
            for(int j=0;j<12;j++){
                int next=(j+1)%12;
                for(int i=0;i<4;i++){
                    var p=Rim(i,j);var q=Rim(i,next);var r=Rim(i+1,next);var s=Rim(i+1,j);
                    var hue=j==0||j==11?Ink("68752f"):j%3==1?Ink("744632"):Ink("583329");
                    m.Quad(p,q,r,s,hue);
                    m.Beam(p,s,.032f,j%2==0?cedar:bark);
                    if(j==0 || j==11){
                        var tuft=Vector3.Lerp((p+q)*.5f,(r+s)*.5f,.4f);
                        Boulder(m,tuft-up*.12f,.54f,.24f,.26f,moss,Ink("899b37"));
                    }
                }
                var e=Rim(4,j);var f=Rim(4,next);
                var g=Vector3.Lerp(e,heart,.46f)-right*.16f;
                var h=Vector3.Lerp(f,heart,.46f)-right*.16f;
                m.Quad(e,f,h,g,j%2==0?bronze:Ink("c68a51"));
                m.Tri(g,h,heart-right*.34f,Ink("452a25"));
                m.Tri(Rim(0,j),Rim(0,next),a,bark);
            }
            foreach(float t in new[]{.18f,.58f}){
                var p=Heart(t);
                var joint=p+V(.43f,.93f,.64f);
                Spar(m,p,joint,.34f,.21f,bark,wood,7);
                Spar(m,joint,joint+V(.19f,.46f,-.12f),.21f,.13f,cedar,bronze,7);
            }
            void Cluster(float t,float lateral,float radius,bool spotted){
                float r=.83f-.30f*t;
                var foot=Heart(t)+V(0,Mathf.Sqrt(r*r-lateral*lateral)-.09f,lateral);
                Toadstool(m,foot,radius,spotted);
            }
            Cluster(.25f,-.28f,.38f,true);
            Cluster(.32f,-.36f,.23f,true);
            Cluster(.33f,.12f,.28f,false);
            Cluster(.50f,-.29f,.41f,false);
            Cluster(.56f,-.42f,.23f,false);
            Cluster(.77f,.14f,.32f,true);
            Cluster(.85f,-.22f,.44f,true);
            Cluster(.92f,-.32f,.21f,false);
            Toadstool(m,V(1.95f,-.025f,-.55f),.29f,false);
            Toadstool(m,V(2.34f,-.025f,-.74f),.19f,true);
        }

        // Concentric chestnut bands with a light growing rim on a fan-shaped bracket.
        internal static void Brackets(SkyMesh m,Vector3 knee,float girth,Vector3 bearing){
            var cream=Ink("ffd69a");var rust=Ink("bd5927");
            for(int j=0;j<3;j++){
                float scale=Mathf.Clamp(girth*2.15f,.63f,1.84f)*(1-.19f*j);
                var n=Quaternion.AngleAxis(j*82-80,up)*bearing;
                var root=knee+n*girth*.84f+up*(j-.5f)*scale*.49f;
                // The horizontal fan spans 32–48% of the local trunk diameter.
                float reach=girth*(.50f-.08f*j);
                Vector3 Rim(int k,float radius,float y)=>root+Quaternion.AngleAxis(-73+k*18.25f,up)*n*(radius*reach)+up*y*scale;
                for(int i=0;i<8;i++){
                    int next=i+1;
                    m.Tri(root+up*scale*.17f,Rim(i,.65f,.11f),Rim(next,.65f,.11f),bark);
                    m.Quad(Rim(i,.65f,.11f),Rim(i,.91f,.052f),Rim(next,.91f,.052f),Rim(next,.65f,.11f),rust);
                    m.Quad(Rim(i,.91f,.052f),Rim(i,1,-.04f),Rim(next,1,-.04f),Rim(next,.91f,.052f),cream);
                    m.Tri(root-up*scale*.17f,Rim(next,1,-.04f),Rim(i,1,-.04f),cream);
                }
            }
        }
    }
}
