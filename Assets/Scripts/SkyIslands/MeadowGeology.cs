using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal static class MeadowGeology
    {
        static float Between(Random r,float a,float b)=>Mathf.Lerp(a,b,(float)r.NextDouble());
        static Color C(string s)=>SkyMesh.Paint(s);
        // Six fracture profiles change footprint, taper, offset, face count and cap.
        public static void Fragment(SkyMesh mesh,Vector3 p,float size,Random r,int type,Vector3 axis,
                                    System.Action<Vector3,Vector3[]> dressCap=null,Color? turf=null)
        {
            if(type==3){
                Fragment(mesh,p,size*.80f,r,2,axis);
                Fragment(mesh,p+axis*size*.67f+Vector3.down*size*.17f,size*.69f,r,0,axis);return;
            }
            var forward=Vector3.Cross(Vector3.up,axis.normalized);axis=axis.normalized;
            float width=new[]{1.1f,1.7f,.68f,1,.83f,1.35f}[type]*size;
            float d=new[]{.85f,.62f,.70f,1,1.1f,.95f}[type]*size;
            float height=new[]{1.13f,.54f,1.82f,1,.85f,.92f}[type]*size;
            int n=type==1?r.Next(4,7):r.Next(5,9);
            var top=new Vector3[n];var waist=new Vector3[n];var cap=new Vector3[n];
            float twist=Between(r,-.31f,.32f);
            var heel=p+axis*Between(r,-.46f,.46f)*width-Vector3.up*height;
            for(int j=0;j<n;j++){
                float a=(j+Between(r,-.17f,.17f))*Mathf.PI*2/n;
                var radial=axis*Mathf.Cos(a)*width+forward*Mathf.Sin(a)*d;
                top[j]=p+radial*Between(r,.55f,.97f)+Vector3.up*height*Between(r,.06f,.28f);
                waist[j]=p+Quaternion.AngleAxis(twist*55,Vector3.up)*radial*Between(r,.61f,1.04f)-Vector3.up*height*Between(r,.19f,.55f);
                cap[j]=top[j]+Vector3.up*(type==5?.15f:.04f)*size;
            }
            var head=p+axis*width*.14f+Vector3.up*height*(type==5?.35f:.58f);
            dressCap?.Invoke(head,cap);
            var dark=C("787786");var warm=C("b9a08d");var quartz=C("cbbdaf");
            for(int j=0;j<n;j++){
                int k=(j+1)%n;
                mesh.Tri(head,cap[k],cap[j],type==5?(turf??C("abcc4e")):Color.Lerp(quartz,warm,Between(r,0,1)));
                mesh.Quad(cap[j],cap[k],top[k],top[j],type==5?(turf.HasValue?turf.Value*.77f:C("91b543")):quartz);
                mesh.Tri(top[j],top[k],waist[k],Color.Lerp(warm,quartz,Between(r,.10f,.92f)));
                mesh.Tri(top[j],waist[k],waist[j],Color.Lerp(warm,dark,Between(r,.15f,.75f)));
                mesh.Tri(waist[j],waist[k],heel,Color.Lerp(dark,warm,Between(r,.16f,.7f)));
            }
        }
        // A side section runs from the edge of the turf to the shoulder of the stone keel.
        // The two noses stand proud of their own recessed roots. Neighboring wall panels
        // connect the very same sections, including on the back of an island.
        static readonly Color[] beds = {
            C("bc946d"), C("a78562"), C("896d58"),
            C("b57b63"), C("a46f5d"), C("817979")
        };
        public const int ClayLedge = 4;

        public static Vector3[] Section(Vector3 sod, Vector3 rock)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(rock - sod, Vector3.up);
            float height = sod.y - rock.y;
            // Bed boundaries dip across the cliff at different angles. A projecting
            // buttress on one bed can sit over a deeply eroded pocket on the next.
            float upper = .67f*Mathf.Sin(.23f*sod.x+.14f*sod.z)+.33f*Mathf.Sin(.31f*sod.z-.07f*sod.x);
            float lower = .59f*Mathf.Sin(.16f*sod.x-.29f*sod.z+2.4f)+.41f*Mathf.Sin(.34f*sod.x+.12f*sod.z);
            float soilFoot = .41f+.16f*upper;
            float clayFoot = .79f+.12f*lower;
            var along = Vector3.Cross(Vector3.up,horizontal.normalized)*horizontal.magnitude;
            Vector3 Point(float inset, float drop,float slip) =>
                sod+horizontal*inset+along*slip-Vector3.up*(height*drop);
            return new[] {
                sod,
                Point(-.08f-.44f*upper,soilFoot*.59f, .10f*lower),
                Point(.23f-.31f*upper,soilFoot, .17f*lower),
                Point(.56f-.22f*upper,soilFoot+.035f, .13f*lower),
                Point(.30f-.45f*lower,Mathf.Lerp(soilFoot+.035f,clayFoot,.74f),-.17f*upper),
                Point(.65f-.31f*lower,clayFoot,-.12f*upper),
                rock
            };
        }

        public static Vector3[] Wall(SkyMesh mesh,Vector3[][] sections,bool closed)
        {
            int count=sections.Length;
            Vector3[] ledge=null;
            var top=new Vector3[count];
            for(int j=0;j<count;j++)top[j]=sections[j][0];
            for(int layer=0;layer<beds.Length;layer++){
                var line=new Vector3[count];
                float height=0;
                for(int j=0;j<count;j++){
                    line[j]=sections[j][layer+1];
                    height+=Vector3.Distance(line[j],sections[j][layer]);
                }
                // For an equilateral triangle its base is 2/sqrt(3) times its altitude.
                // Keep the thin shelf lips on the same broad visual scale.
                float depth=Vector3.Distance(sections[0][0],sections[0][beds.Length]);
                float spacing=Mathf.Clamp(1.155f*height/count,depth*.26f,depth*.58f);
                bool foot=layer==beds.Length-1;
                var bottom=foot?line:MeadowFracture.Course(line,spacing,closed,(layer&1)==0);
                if(!foot){
                    // Move existing corners only. Broad diagonal folds catch the key light
                    // across several triangles without adding tessellation to the band.
                    var folded=(Vector3[])bottom.Clone();
                    for(int k=closed?0:1;k<(closed?bottom.Length:bottom.Length-1);k++){
                        var before=bottom[(k+bottom.Length-1)%bottom.Length];
                        var after=bottom[(k+1)%bottom.Length];
                        var normal=Vector3.Cross(Vector3.up,after-before).normalized;
                        var p=bottom[k];
                        float seam=Mathf.Sin(.47f*p.x+.33f*p.z+.51f*p.y);
                        float corner=Mathf.Sin(1.19f*p.x-.73f*p.z+.38f*p.y);
                        folded[k]+=normal*(.24f*seam+.13f*corner)*spacing;
                        folded[k]+=Vector3.up*(.14f*seam-.07f*corner)*spacing;
                    }
                    bottom=folded;
                }
                MeadowFracture.Join(mesh,top,bottom,closed,beds[layer]);
                if(layer+1==ClayLedge)ledge=bottom;
                top=bottom;
            }
            return ledge;
        }

        public static Vector3 NearestLedge(Vector3 target,Vector3[] line,bool closed)
        {
            Vector3 best=line[0];
            for(int j=0;j<(closed?line.Length:line.Length-1);j++){
                var a=line[j];var edge=line[(j+1)%line.Length]-a;
                float u=Mathf.Clamp01(Vector3.Dot(target-a,edge)/Mathf.Max(.0001f,edge.sqrMagnitude));
                var p=a+u*edge;
                if((target-p).sqrMagnitude<(target-best).sqrMagnitude)best=p;
            }
            return best;
        }
    }
}
