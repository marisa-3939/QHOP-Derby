using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal sealed class WinterCamp
    {
        internal readonly MeadowFootprint footprint;
        readonly int seed;
        readonly float size,phase;
        static Vector3 Ray(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        static Color Ink(string hex)=>SkyMesh.Paint(hex);

        internal WinterCamp(int seed,float yaw,float size){
            this.seed=seed;
            this.size=size;
            phase=yaw*Mathf.Deg2Rad;
            var random=new Random(seed);
            var rim=new Vector3[13];
            for(int i=0;i<rim.Length;i++){
                float a=phase+i*2*Mathf.PI/rim.Length;
                float r=size*(2.6f+.16f*Mathf.Sin(3*a)+.15f*(float)random.NextDouble());
                rim[i]=Ray(a)*r;
            }
            footprint=new MeadowFootprint(rim);
        }

        internal void Plant(Transform island,Vector3 site,MeadowGround ground,Material mat){
            var mesh=new SkyMesh();
            var rng=new Random(seed);
            float R(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            Vector3 Floor(Vector3 p){p.y=ground.Height(p);return p;}
            // Clip wedges to the existing snow facets. The wet fringe widens
            // unevenly around the fire and joins the surrounding snow in colour.
            var snow=Ink("e2eff6");var earth=Ink("927b65");var ash=Ink("61504a");
            var rim=footprint.outline;
            var wet=new Vector3[rim.Length];
            for(int i=0;i<rim.Length;i++)wet[i]=site+rim[i]*R(.68f,.86f);
            for(int i=0;i<rim.Length;i++){
                int j=(i+1)%rim.Length;
                var a=site+rim[i];var b=site+rim[j];
                var inward=Vector3.Cross(b-a,Vector3.up).normalized;
                float Depth(Vector3 p)=>Vector3.Dot(p-a,inward);
                float innerDepth=Depth(wet[j]);
                ground.Patch(mesh,new[]{a,b,wet[j]},earth,.025f,
                    v=>Color.Lerp(snow,earth,Mathf.Clamp01(Depth(v)/innerDepth)));
                // Interpolate distance to the inner edge on the other triangle.
                var normal=Vector3.Cross(wet[j]-wet[i],Vector3.up).normalized;
                float span=Vector3.Dot(a-wet[i],normal);
                ground.Patch(mesh,new[]{a,wet[j],wet[i]},earth,.025f,
                    v=>Color.Lerp(earth,snow,Mathf.Clamp01(Vector3.Dot(v-wet[i],normal)/span)));
                var innerA=site+rim[i]*.28f;var innerB=site+rim[j]*.28f;
                ground.Patch(mesh,new[]{wet[i],wet[j],innerB,innerA},earth,.025f,
                    v=>Color.Lerp(ash,earth,Mathf.InverseLerp(.72f*size,1.55f*size,Vector3.ProjectOnPlane(v-site,Vector3.up).magnitude)));
                ground.Patch(mesh,new[]{site,innerA,innerB},ash,.025f);
            }

            var bark=Ink("624939");var cut=Ink("d0a16d");
            int seats=rng.Next(3,5);
            for(int i=0;i<seats;i++){
                var dir=Ray(phase+(i+R(-.12f,.12f))*2*Mathf.PI/seats);
                var p=Floor(site+dir*size*R(1.57f,1.82f));
                const int sides=9;
                float radius=R(.28f,.38f)*size;
                var baseRing=new Vector3[sides];var cap=new Vector3[sides];
                float top=p.y+size*R(.40f,.52f);
                for(int k=0;k<sides;k++){
                    var arm=Ray(phase+2*Mathf.PI*k/sides)*radius*R(.92f,1.07f);
                    baseRing[k]=Floor(p+arm*1.12f)-Vector3.up*.018f;
                    cap[k]=p+arm;cap[k].y=top;
                }
                var center=new Vector3(p.x,top,p.z);
                for(int k=0;k<sides;k++){
                    int j=(k+1)%sides;
                    mesh.Quad(baseRing[k],cap[k],cap[j],baseRing[j],bark*R(.81f,1.20f));
                    var a=Vector3.Lerp(center,cap[k],.86f);var b=Vector3.Lerp(center,cap[j],.86f);
                    mesh.Quad(cap[k],a,b,cap[j],bark);
                    var u=Vector3.Lerp(center,a,.62f);var v=Vector3.Lerp(center,b,.62f);
                    mesh.Quad(a,u,v,b,cut);
                    mesh.Quad(u,Vector3.Lerp(center,u,.88f),Vector3.Lerp(center,v,.88f),v,cut*.73f);
                    mesh.Tri(center,Vector3.Lerp(center,v,.88f),Vector3.Lerp(center,u,.88f),cut);
                }
            }
            for(int i=0;i<9;i++){
                var ray=Ray(phase+i*2*Mathf.PI/9);
                var p=Floor(site+ray*size*.94f);
                var cross=Vector3.Cross(Vector3.up,ray);
                var stone=Ink("867e78")*R(.82f,1.2f);
                var tip=p+(ray*.035f+Vector3.up*R(.20f,.34f))*size;
                for(int j=0;j<6;j++){
                    Vector3 Toe(int k){
                        float a=k*Mathf.PI/3;
                        return p+(cross*Mathf.Cos(a)*.33f+ray*Mathf.Sin(a)*.17f)*size;
                    }
                    var a=Toe(j);var b=Toe(j+1);
                    mesh.Tri(Floor(a),tip,Floor(b),stone);
                }
            }
            var charcoal=Ink("393231");var ember=Ink("eb6029");var cinder=Ink("8e352b");
            // Coals sit in the ash below the inward-facing, partly burned ends.
            for(int i=0;i<12;i++){
                var dir=Ray(phase+i*2.4f);
                var p=Floor(site+dir*size*Mathf.Sqrt(i/12f)*.36f)+Vector3.up*.05f*size;
                float r=size*R(.065f,.13f);
                var crown=p+Vector3.up*r*.68f;
                for(int j=0;j<6;j++){
                    var a=Ray(i+j*Mathf.PI/3)*r;var b=Ray(i+(j+1)*Mathf.PI/3)*r;
                    mesh.Tri(p+a,crown,p+b,j%3==0?ember:cinder,charcoal,cinder);
                }
            }
            int logs=rng.Next(5,8);
            for(int i=0;i<logs;i++){
                var dir=Ray(phase+(i+R(-.16f,.16f))*2*Mathf.PI/logs);
                float radius=R(.105f,.15f)*size;
                var outer=Floor(site+dir*size*R(.76f,.88f))+Vector3.up*(radius+.04f*size);
                var inner=Floor(site+dir*size*R(.10f,.22f))+Vector3.up*(radius+R(.08f,.14f)*size);
                SmolderingLog(mesh,outer,inner,radius,R(0,1),charcoal,ember);
            }
            mesh.Build("Winter campfire",island,mat);
        }

        static void SmolderingLog(SkyMesh mesh,Vector3 outer,Vector3 inner,float radius,float twist,Color charcoal,Color ember){
            var axis=(inner-outer).normalized;
            var side=Vector3.Cross(axis,Vector3.up).normalized;
            var up=Vector3.Cross(side,axis);
            var bark=Ink("795840");var endGrain=Ink("b38a64");var ash=Ink("827973");var core=Ink("993b24");
            const int sides=7;
            Vector3 Radial(int j){
                float a=j*2*Mathf.PI/sides+twist;
                return (up*Mathf.Cos(a)-side*Mathf.Sin(a))*radius;
            }
            for(int j=0;j<sides;j++){
                var a=Radial(j);var b=Radial(j+1);
                var p=Vector3.Lerp(outer,inner,.52f+.10f*Mathf.Sin(j*2+twist))+a;
                var q=Vector3.Lerp(outer,inner,.52f+.10f*Mathf.Sin(((j+1)%sides)*2+twist))+b;
                mesh.Tri(outer,outer+a,outer+b,endGrain);
                mesh.Quad(outer+a,p,q,outer+b,bark*(j%2==0?1.1f:.84f));
                var tipA=inner+a*.80f;var tipB=inner+b*.80f;
                mesh.Quad(p,tipA,tipB,q,charcoal*(j%2==0?1.22f:.81f));
                // A narrow incandescent split lies flush in the blackened bark.
                var lift=(a+b)*.008f;
                var split=Vector3.Lerp(tipA,tipB,.36f)+lift;
                mesh.Tri(Vector3.Lerp(Vector3.Lerp(p,q,.45f),split,.22f)+lift,
                    split,split+(tipB-tipA)*.12f,ember);
                var rimA=inner+a*.59f;var rimB=inner+b*.59f;
                mesh.Quad(tipA,rimA,rimB,tipB,j%3==0?ash:charcoal);
                mesh.Tri(inner,rimB,rimA,core,ember,j%3==0?ash:ember);
            }
        }
    }
}
