using UnityEngine;

namespace QHop.Sky
{
    internal sealed partial class MeadowTree
    {
        // A continuous ridge with a broad buried skirt. Sections use the same
        // transverse axis through bends, so adjacent faces share both endpoints.
        static void Ridge(SkyMesh target,Vector3 across,int steps,
                          System.Func<int,(Vector3 floor,float width,float height)> section)
        {
            const int sides=8;
            var last=new Vector3[sides];
            var ring=new Vector3[sides];
            var grain=new[]{1.05f,1.10f,.99f,.96f,1f,.98f,1.02f,1.08f};
            for(int i=0;i<=steps;i++){
                var (floor,width,height)=section(i);
                var center=floor+Vector3.up*((height-width)*.5f);
                for(int j=0;j<sides;j++){
                    float angle=j*(2*Mathf.PI/sides);
                    float y=Mathf.Cos(angle);
                    ring[j]=center+Vector3.up*(y*(height+width)*.5f)
                        +across*(width*Mathf.Sin(angle)*(1-.28f*y));
                }
                for(int j=0;j<sides;j++){
                    int k=(j+1)%sides;
                    if(i>0)target.Quad(last[j],last[k],ring[k],ring[j],bark*grain[j]);
                    if(i==0)target.Tri(center,ring[k],ring[j],bark);
                    if(i==steps)target.Tri(center,ring[j],ring[k],bark);
                }
                (last,ring)=(ring,last);
            }
        }

        // Both the pre-terrain footprint and the planted tree use the same fan.
        // Leave room for the long crossing root in the direction of the rail.
        void RootFlare(RootSite site,float radius)
        {
            var toward=Quaternion.Euler(0,-SkyObstacle.TreeYaw,0)*Vector3.right;
            foreach(float angle in new[]{46f,96f,157f,204f,258f,310f}){
                var dir=Quaternion.AngleAxis(angle,Vector3.up)*toward;
                var side=Vector3.Cross(dir,Vector3.up);
                float length=radius*(2.88f+.45f*Mathf.Sin(angle));
                float strength=.94f+.16f*Mathf.Cos(angle*.4f);
                Ridge(mesh,side,12,i=>{
                    float t=i/12f;
                    var point=dir*Mathf.Lerp(.52f*radius,length,t)
                        +side*(radius*.22f*t*Mathf.Sin(angle+5*t));
                    if(site!=null)point=site.Surface(point);
                    float width=radius*strength*Mathf.Lerp(.37f,.035f,t);
                    float height=radius*strength*(.94f*Mathf.Pow(1-t,5)+.34f*(1-t)-.044f*t);
                    return (point,width,height);
                });
            }
        }

        internal static void CrossingRoot(SkyMesh target,Vector3 foot,SkyObstacle h,MeadowGround ground)
        {
            Vector3 Floor(Vector3 p){
                var world=h.Frame.localPosition+h.Frame.localRotation*p;
                p.y=ground.TryHeight(world,out float top)?top-h.Frame.localPosition.y:0;
                return p;
            }
            bool apple=h.Apple;
            float span=h.CrossingRadius;
            float start=foot.x+(apple?.48f:.78f);
            int steps=apple?34:54;
            Vector3 Path(int i){
                float x=Mathf.Lerp(start,span,i/(float)steps);
                float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,-span,x));
                return Floor(new Vector3(x,0,Mathf.Lerp(foot.z,h.CrossingZ(x),blend)));
            }
            float Width(int i){
                float t=i/(float)steps;
                return Mathf.Lerp(apple?.134f:.318f,apple?.014f:.03f,t)
                    +(apple?.20f:.31f)*Mathf.Pow(1-t,10);
            }
            Ridge(target,Vector3.forward,steps,i=>{
                var p=Path(i);
                float t=i/(float)steps;
                float width=Width(i);
                // A narrower ridge still needs the hoof clearance of the original obstacle.
                float crown=Mathf.InverseLerp(span,-span,p.x);
                float height=width*(1.38f+.16f*Mathf.Sin(p.x*2.7f))
                    +(apple?.09f:.067f)*crown*crown
                    +(apple?.65f:.97f)*Mathf.Pow(1-t,14);
                return (p,width,height);
            });
            // Start forks within the parent ridge and turn only their tips into soil.
            void Fork(int i,float sign,float length){
                var origin=Path(i);
                var dir=new Vector3(.78f,0,.63f*sign);
                var side=Vector3.Cross(dir,Vector3.up);
                float radius=Width(i)*.66f;
                Ridge(target,side,7,j=>{
                    float t=j/7f;
                    var p=Floor(origin+length*t*(dir-side*(sign*(.33f*t+.16f*Mathf.Sin(5*t)))));
                    return (p,radius*(1-.88f*t),radius*(1.33f-1.38f*t));
                });
            }
            if(apple){Fork(17,1,.82f);Fork(25,-1,.66f);}
            else{Fork(18,-1,1.68f);Fork(29,1,1.55f);Fork(40,-1,1.24f);}
        }
    }
}
