using UnityEngine;

namespace QHop.Sky
{
    internal static partial class CulturalLandmark
    {
        // The front faces local -Z, towards the bridge. One opaque mesh, including the clock.
        static class Tsutenkaku
        {
            public const float Height=47.79f;
            static readonly Color enamel=Ink("f7f1dc"), silver=Ink("b8d0cf"), frame=Ink("74969f"),
                shadow=Ink("3d5f73"), midnight=Ink("23394d"), brass=Ink("f4b458"), pane=Ink("408797");

            public static void Build(SkyMesh m)
            {
                Foot(m);
                Shaft(m);
                Outriggers(m);
                Clock(m);
                Crown(m);
            }

            // The street runs through the piers and under a low entrance gallery.
            static void Foot(SkyMesh m)
            {
                for(int i=0;i<4;i++){
                    var turn=Quaternion.Euler(0,i*90,0);
                    var foot=turn*V(7.25f,0,7.25f);
                    Box(m,foot-up*.22f,2.65f,1.25f,2.65f,stone);
                    Box(m,foot+up*1.03f,2.21f,.51f,2.21f,shadow);
                    m.Beam(foot+up*1.4f,turn*V(5.94f,7.75f,5.94f),.84f,silver);
                    for(int j=-1;j<=1;j+=2)
                        m.Beam(turn*V(6.68f*j,4,6.68f),turn*V(3.46f*j,7.67f,5.95f),.41f,frame);
                }
                Box(m,up*7.4f,16.6f,.73f,16.6f,shadow,true);
                Box(m,up*8.13f,17,.46f,17,enamel,true);
                Box(m,up*8.59f,16,2.42f,16,glass);
                for(int i=0;i<4;i++){
                    var turn=Quaternion.Euler(0,i*90,0);
                    for(int j=-3;j<=3;j++)
                        m.Beam(turn*V(j*2.53f,8.52f,8),turn*V(j*2.53f,11,8),.14f,silver);
                }
                Box(m,up*11,16.75f,.34f,16.75f,brass,true);
                Box(m,up*11.34f,17.1f,.52f,17.1f,enamel,true);
                Box(m,up*11.86f,12.5f,.52f,12.5f,frame);
            }

            // The legs taper towards the clock. Recess the lift behind the open steel bays.
            static void Shaft(SkyMesh m)
            {
                Box(m,up*12,2.9f,20,2.9f,shadow);
                for(int i=0;i<4;i++){
                    var turn=Quaternion.Euler(0,i*90,0);
                    Vector3 Corner(int level,int sign){
                        float r=5.46f-.55f*level;
                        return turn*V(sign*r,12.2f+level*3.62f,r);
                    }
                    m.Beam(turn*V(1.42f,12,1.42f),turn*V(1.42f,32,1.42f),.19f,silver);
                    m.Beam(Corner(0,-1),Corner(5,-1),.39f,silver);
                    for(int j=0;j<5;j++){
                        var a=Corner(j,-1);var b=Corner(j,1);
                        var c=Corner(j+1,-1);var d=Corner(j+1,1);
                        var node=(c+d)*.5f;
                        m.Beam(a,b,.15f,frame);
                        m.Beam(a,node,.18f,frame);
                        m.Beam(b,node,.18f,frame);
                        m.Beam(node,(a+b)*.5f,.125f,shadow);
                    }
                    // Meet the underside of the octagon at the centre of its diagonal facet.
                    m.Beam(Corner(5,-1),turn*V(-3.74f,35.33f,3.74f),.36f,silver);
                    m.Beam(turn*V(-2.2f,27.94f,2.2f),turn*V(-2.2f,30.28f,2.2f),.22f,silver);
                }
                Box(m,up*29.46f,6.54f,.44f,6.54f,shadow,true);
                Box(m,up*29.9f,6.86f,.27f,6.86f,brass,true);
                Box(m,up*30.17f,5.52f,4.45f,5.52f,midnight);
                for(int i=-1;i<=1;i++){
                    var turn=Quaternion.Euler(0,i*90,0);
                    for(int j=0;j<3;j++){
                        float y=30.96f+1.32f*j;
                        m.Beam(turn*V(-2.8f,y,2.82f),turn*V(2.8f,y,2.82f),.12f,brass);
                    }
                }
            }

            // Two open, diamond-shaped cantilevers give the neck its distinctive silhouette.
            static void Outriggers(SkyMesh m)
            {
                Box(m,up*27.25f,7.4f,.55f,7.4f,shadow,true);
                Box(m,up*27.8f,7.8f,.33f,7.8f,silver,true);
                for(int sign=-1;sign<=1;sign+=2){
                    var tip=right*(8.92f*sign)+up*27.78f;
                    m.Beam(V(3.44f*sign,25.46f,-3.45f),V(3.44f*sign,25.46f,3.45f),.13f,frame);
                    for(int side=-1;side<=1;side+=2){
                        Vector3 Point(float x,float y,float z)=>V(x*sign,y,z*side);
                        var baseLine=Point(3.21f,27.78f,1.73f);
                        var high=Point(2.65f,30.18f,1.73f);
                        var low=Point(3.42f,25.46f,1.73f);
                        m.Beam(high,tip,.148f,shadow);
                        m.Beam(low,tip,.148f,shadow);
                        m.Beam(baseLine,tip,.155f,frame);
                        var joint=Vector3.Lerp(baseLine,tip,.43f);
                        m.Beam(joint,Vector3.Lerp(high,tip,.24f),.09f,frame);
                        m.Beam(joint,Vector3.Lerp(low,tip,.24f),.09f,frame);
                    }
                    m.Beam(tip,tip+right*(.59f*sign),.13f,brass);
                }
            }

            static void Clock(SkyMesh m)
            {
                var centre=V(0,32.36f,-3.53f);
                Vector3 At(float hour,float radius,float depth){
                    float a=hour*Mathf.PI/6;
                    radius*=.865f;
                    return centre+V(Mathf.Sin(a)*radius,Mathf.Cos(a)*radius,-depth);
                }
                const int segments=24;
                for(int i=0;i<segments;i++){
                    float a=i*.5f,b=a+.5f;
                    m.Quad(At(a,2.21f,-.95f),At(b,2.21f,-.95f),At(b,2.21f,0),At(a,2.21f,0),shadow);
                    m.Quad(At(a,2.21f,0),At(b,2.21f,0),At(b,1.95f,.10f),At(a,1.95f,.10f),brass);
                    m.Tri(centre-forward*.10f,At(a,1.95f,.10f),At(b,1.95f,.10f),enamel);
                }
                for(int i=0;i<12;i++){
                    bool quarter=i%3==0;
                    float inner=quarter?1.29f:1.52f,w=quarter?.14f:.095f;
                    m.Quad(At(i-w,inner,.14f),At(i+w,inner,.14f),At(i+w,1.8f,.14f),At(i-w,1.8f,.14f),
                        quarter?lacquer:midnight);
                }
                m.Beam(At(10,0,.23f),At(10,1.22f,.23f),.16f,midnight);
                m.Beam(At(2,0,.27f),At(2,1.48f,.27f),.112f,midnight);
                for(int i=0;i<12;i++)m.Tri(centre-forward*.48f,At(i,.23f,.48f),At(i+1,.23f,.48f),red);
            }

            // Octagonal window bays lean outwards, with a recessed shadow under each sill.
            static void Gallery(SkyMesh m,float y,float lo,float hi,float height,Color tint)
            {
                Vector3 Rim(int i,float r,float h){
                    float a=(i+.5f)*Mathf.PI*.25f;
                    return V(Mathf.Cos(a)*r,h,Mathf.Sin(a)*r);
                }
                for(int i=0;i<8;i++){
                    var a=Rim(i,lo,y);var b=Rim(i+1,lo,y);
                    var c=Rim(i,hi,y+height);var d=Rim(i+1,hi,y+height);
                    for(int j=0;j<3;j++){
                        float u=j/3f,v=(j+1)/3f;
                        var bottom=Vector3.Lerp(a,b,u);var top=Vector3.Lerp(c,d,u);
                        var otherBottom=Vector3.Lerp(a,b,v);var otherTop=Vector3.Lerp(c,d,v);
                        var rail=Vector3.Lerp(bottom,top,.78f);var end=Vector3.Lerp(otherBottom,otherTop,.78f);
                        m.Quad(bottom,rail,end,otherBottom,j==1?tint:tint*.81f);
                        m.Quad(rail,top,otherTop,end,Color.Lerp(tint,midnight,.65f));
                        m.Beam(bottom,top,j==0?.14f:.068f,j==0?enamel:silver);
                    }
                    m.Beam(Vector3.Lerp(a,c,.78f),Vector3.Lerp(b,d,.78f),.052f,silver);
                }
            }

            static void Crown(SkyMesh m)
            {
                Drum(m,up*34.52f,4.12f,5.94f,.62f,shadow);
                Drum(m,up*35.14f,5.94f,6.04f,.36f,silver);
                Gallery(m,35.5f,5.83f,6.06f,1.99f,pane);
                Drum(m,up*37.49f,6.16f,6.38f,.32f,midnight);
                Drum(m,up*37.81f,6.38f,6.54f,.31f,brass);
                Drum(m,up*38.12f,6.54f,6.48f,.29f,enamel);
                Gallery(m,38.41f,6.04f,6.78f,2.06f,glass);
                Drum(m,up*40.47f,6.84f,6.94f,.48f,enamel);
                Drum(m,up*40.95f,6.94f,4.32f,.62f,silver);
                Drum(m,up*41.57f,3.84f,3.84f,.32f,midnight);
                Drum(m,up*41.89f,3.35f,3.26f,1.33f,pane);
                Drum(m,up*43.22f,3.43f,3.43f,.28f,enamel);
                Drum(m,up*43.5f,2.04f,2.04f,.77f,silver,12);
                Drum(m,up*44.27f,2.04f,1.63f,.64f,enamel,12);
                Drum(m,up*44.91f,1.63f,.58f,.31f,enamel,12);
                m.Beam(up*45.2f,up*47.55f,.14f,silver);
                Drum(m,up*(Height-.55f),.35f,.28f,.55f,red);
            }
        }
    }
}
