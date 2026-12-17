using UnityEngine;
using Random=System.Random;
using Climate=QHop.Sky.SkyBiome.Climate;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        internal static Color Fence(Climate season){
            switch(season){
                case Climate.Shrine:return lacquer;
                case Climate.Osaka:return Ink("904451");
                case Climate.Bamboo:return Ink("756c37");
                case Climate.Winter:return Ink("684739");
                default:return wood;
            }
        }

        // Everything along the fence is batched into the corresponding shelf.
        internal static void Marker(SkyMesh m,Vector3 at,Vector3 tangent,Vector3 outwards,int i,bool near,Climate season){
            Color paint=Fence(season);
            if(season==Climate.Shrine || season==Climate.Osaka || season==Climate.Bamboo){
                Drum(m,at+up*1.08f,.18f,.165f,.15f,black);
                Drum(m,at+up*1.23f,.142f,.072f,.16f,gold);
            }
            if(near || i%6!=0)return;
            var p=at+outwards*(season==Climate.Osaka?2.35f:.57f);
            if(season==Climate.Shrine){
                StoneLamp(m,p+up*.02f,1.24f);
            }else if(season==Climate.Osaka){
                m.Beam(p-up*.6f,p+up*3.64f,.088f,cedar);
                var cap=p+up*3.37f;
                m.Beam(cap-tangent*1.25f,cap+tangent*1.25f,.089f,lacquer);
                for(int k=-1;k<=1;k+=2){
                    var hook=cap+tangent*k*.94f;
                    m.Beam(hook,hook-up*.29f,.036f,black);
                    Lantern(m,hook-up*.86f,.96f,k==1?flame:red);
                }
            }else if(season==Climate.Winter){
                m.Beam(p-up*.65f,p+up*2.31f,.14f,paint);
                Box(m,p+up*2.27f,.76f,.15f,.76f,black);
                Box(m,p+up*2.42f,.51f,.74f,.51f,flame);
                Drum(m,p+up*3.16f,.78f,.2f,.36f,black,6);
                Drum(m,p+up*3.26f,.69f,0,.42f,Ink("f4fcff"),6);
            }else if(season==Climate.Temperate){
                // Folded swallowtails in the meadow racing colours.
                m.Beam(p-up*.48f,p+up*3.62f,.073f,wood);
                Drum(m,p+up*3.62f,.16f,.04f,.29f,gold);
                var color=i%12==0?jade:Ink("da5543");
                var a=p+up*3.5f;var b=a+tangent*1.14f+outwards*.23f-up*.22f;
                var c=b+tangent*1.08f-outwards*.32f+up*.08f;
                m.Quad(a,b,b-up*.43f,a-up*.43f,color);
                m.Quad(a-up*.43f,b-up*.43f,b-up*.55f,a-up*.55f,paper);
                m.Quad(a-up*.55f,b-up*.55f,b-up*.96f,a-up*.99f,color);
                var notch=Vector3.Lerp(b,c,.45f)-up*.43f;
                m.Tri(b,c,notch,color);
                m.Tri(b,notch,b-up*.96f,color);
                m.Tri(b-up*.96f,notch,c-up*.96f,color);
            }else if(season==Climate.Bamboo){
                for(int j=0;j<3;j++){
                    float h=2.35f-j*.32f;
                    var foot=p+tangent*(j-1)*.25f;
                    Drum(m,foot-up*.6f,.15f,.14f,h+.6f,Ink("789448"),6);
                    Drum(m,foot+up*(h-.18f),.17f,.17f,.12f,Ink("d8c470"),6);
                }
                for(int j=0;j<2;j++)m.Beam(p-tangent*.6f+up*(.6f+j*.62f),p+tangent*.6f+up*(.6f+j*.62f),.089f,paint);
            }
        }

        // Root individual clumps in the actual shoulder triangles. Skip holes
        // that belong to ponds and building terraces.
        internal static void Verge(SkyMesh m,MeadowGround ground,SkyLayout layout,int seed,SkyCourseObstacles obstacles){
            var roots=new System.Collections.Generic.List<(Vector3 point,float radius)>();
            foreach(var h in obstacles.items){
                if(!h.Root)continue;
                var row=layout.route.Sample(h.station);
                roots.Add((row.position+row.right*h.x+Quaternion.LookRotation(row.tangent)*h.TreeBase,h.Apple?2.85f:4.35f));
            }
            var rng=new Random(seed^31719);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            for(int side=-1;side<=1;side+=2){
                for(float s=-114;s<layout.route.Length+114;s+=R(3.1f,6.2f)){
                    var theme=layout.Theme(s,out _,out _);
                    var kind=theme.season;
                    var f=layout.route.Sample(s);
                    var p=f.position+f.right*side*R(12.65f,15.8f);
                    for(int j=0;j<12;j++){
                        var foot=p+f.tangent*R(-2.3f,2.3f)+f.right*R(-.49f,.49f);
                        if(!ground.TryHeight(foot,out foot.y))continue;
                        float h=R(.29f,.91f)*(side>0?.89f:1.15f);
                        if(kind==Climate.Winter){
                            if(j<4)Drum(m,foot-up*.42f,h*.79f,h*.35f,.37f+h*.34f,Ink("e4f4ff"),6);
                            if(j==5)Drum(m,foot-up*.25f,.32f,.06f,1.73f*h,Ink("8acde9"),5);
                            continue;
                        }
                        // Still consume the normal placement draws so clearing a tree
                        // doesn't move grass or flowers further along the course.
                        bool clear=false;
                        if(side<0)foreach(var root in roots){
                            var offset=foot-root.point;
                            if(offset.x*offset.x+offset.z*offset.z<root.radius*root.radius){clear=true;break;}
                        }
                        bool harvest=kind==Climate.Autumn;
                        Color leaf=harvest?Ink("c88c39"):kind==Climate.Bamboo?Ink("32895b"):Ink("579341");
                        Color tip=harvest?Ink("ffe091"):kind==Climate.Bamboo?Ink("a1cc53"):Ink("aeca4e");
                        for(int k=0;k<6;k++){
                            var d=Quaternion.Euler(0,k*60+R(0,36),0)*forward;
                            var dx=Vector3.Cross(up,d)*h*.115f;
                            var end=foot+(up*R(.51f,1.22f)+d*R(.27f,.82f))*h;
                            if(clear)continue;
                            var stem=foot-up*.13f;
                            var mid=Vector3.Lerp(stem,end,.48f)+up*h*.14f;
                            m.Tri(stem,mid-dx,mid+dx,leaf,leaf,tip);
                            m.Tri(mid-dx,end,mid+dx,leaf,tip,tip);
                            if(harvest && k%2==0)m.Tri(end-dx*.67f,end+up*h*.46f+d*.19f,end+dx*.67f,tip);
                        }
                        if((kind==Climate.Temperate || kind==Climate.Osaka || kind==Climate.Shrine) && j%2==0){
                            Color petal=kind==Climate.Shrine?Ink("f05837"):kind==Climate.Osaka?Ink("fff0f0"):j%4==0?paper:Ink("9770df");
                            for(int k=0;k<3;k++){
                                var bud=foot+f.tangent*.22f*(k-1)+up*h*R(.78f,1.14f);
                                if(clear)continue;
                                m.Beam(foot-up*.12f,bud,.018f,leaf);
                                Drum(m,bud,.048f,.166f,.135f,petal,5);
                                Drum(m,bud+up*.136f,.077f,.038f,.065f,gold,5);
                            }
                        }
                    }
                }
            }
        }
    }
}
