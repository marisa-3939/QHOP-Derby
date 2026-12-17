using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace QHop
{
    [Serializable]
    public sealed class HorseRouteDefinition
    {
        public string name="straight";
        public bool closed;
        public int laps=1;
        public float width=12f;
        public Vector3[] points={Vector3.zero,new Vector3(0,0,100)};
        public string Hash
        {
            get { using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(
                Encoding.UTF8.GetBytes(JsonUtility.ToJson(this)))).Replace("-","").ToLowerInvariant(); }
        }
        public static HorseRouteDefinition Load(string path)
        {
            var value=JsonUtility.FromJson<HorseRouteDefinition>(File.ReadAllText(path));
            if(value==null)throw new ArgumentException("Invalid route JSON");
            return value;
        }
    }

    public struct HorseRouteSample
    {
        public float s,lateral,curvature;
        public Vector3 position,tangent,right;
    }

    // One geometry/progress contract for training, preview and the game. All s values
    // are metres, unwrapped across laps. Nearest-point queries are continuity bounded.
    public sealed class HorseRoute
    {
        public const int MaxOpenControlPoints = 512;
        public const string Contract="route-v2:catmull-rom;arc-metres;ordered-5m-gates;ordered-crossings-per-step;local-projection;open-closed;corridor";
        public const string CourseFinishContract="course-finish-v1:physical-station;assigned-line-projection";
        readonly Vector3[] vertices;
        readonly float[] arc;
        public readonly HorseRouteDefinition Definition;
        public float Length => arc[arc.Length-1];
        public float RaceLength => Length*(Definition.closed?Definition.laps:1);
        public float HalfWidth => Definition.width*.5f;
        public string Hash => Definition.Hash;
        public HorseRoute(HorseRouteDefinition definition) : this(definition,3000f) {}
        internal HorseRoute(HorseRouteDefinition definition,float maximumLength)
        {
            // Snapshot editable data: an inspector edit cannot silently mutate a race.
            Definition=JsonUtility.FromJson<HorseRouteDefinition>(JsonUtility.ToJson(definition));
            var p=Definition.points;
            if(p==null || p.Length<(Definition.closed?4:2) || p.Length>(Definition.closed ? 128 : MaxOpenControlPoints) || !float.IsFinite(Definition.width) ||
                Definition.width<4f || Definition.width>30f || Definition.laps<1 || Definition.laps>20)
                throw new ArgumentException("Route needs valid points, width 4..30m and laps 1..20");
            for(int i=0;i<p.Length;i++)
            {
                if(!float.IsFinite(p[i].x)||!float.IsFinite(p[i].y)||!float.IsFinite(p[i].z))
                    throw new ArgumentException("Non-finite route point");
                if(Mathf.Abs(p[i].y)>.001f)throw new ArgumentException("Route control points must lie in the XZ plane");
                if(i>0 && Vector3.Distance(p[i],p[i-1])<1f)throw new ArgumentException("Route points too close");
                for(int j=0;j<i;j++)if(Vector3.Distance(p[i],p[j])<.001f)throw new ArgumentException("Duplicate route point; closed routes must omit repeated endpoint");
            }
            var samples=new List<Vector3>();
            int segments=Definition.closed?p.Length:p.Length-1;
            for(int k=0;k<segments;k++)
            {
                Vector3 b=p[k],c=p[(k+1)%p.Length];
                Vector3 a=k>0?p[k-1]:Definition.closed?p[p.Length-1]:2*b-c;
                Vector3 d=k+2<p.Length?p[k+2]:Definition.closed?p[(k+2)%p.Length]:2*c-b;
                int steps=Mathf.Max(4,Mathf.CeilToInt(Vector3.Distance(b,c)*2f));
                if(steps>4000)throw new ArgumentException("Route segment too long");
                for(int j=0;j<steps;j++)
                {
                    float t=j/(float)steps;
                    samples.Add(.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t));
                }
            }
            samples.Add(Definition.closed?p[0]:p[p.Length-1]);
            vertices=samples.ToArray();arc=new float[vertices.Length];
            for(int i=1;i<arc.Length;i++)arc[i]=arc[i-1]+Vector3.Distance(vertices[i-1],vertices[i]);
            if(Length<2f || Length>maximumLength)throw new ArgumentException($"Route length must be 2..{maximumLength}m");
            ValidateIntersections();
        }

        void ValidateIntersections()
        {
            for(int i=0;i<vertices.Length-1;i++)for(int j=i+2;j<vertices.Length-1;j++)
            {
                if(Definition.closed && i==0 && j==vertices.Length-2)continue;
                Vector3 a=vertices[i],b=vertices[i+1],c=vertices[j],d=vertices[j+1];
                float Cross(Vector3 u,Vector3 v)=>u.x*v.z-u.z*v.x;
                Vector3 u=b-a,v=d-c;float denominator=Cross(u,v);
                if(Mathf.Abs(denominator)>1e-8f)
                {
                    float t=Cross(c-a,v)/denominator,q=Cross(c-a,u)/denominator;
                    if(t>=0f&&t<=1f&&q>=0f&&q<=1f)throw new ArgumentException("Self-intersecting route");
                }
                else if(Mathf.Abs(Cross(u,c-a))<1e-7f)
                {
                    float lo=Vector3.Dot(c-a,u)/u.sqrMagnitude,hi=Vector3.Dot(d-a,u)/u.sqrMagnitude;
                    if(Mathf.Min(1f,Mathf.Max(lo,hi))>=Mathf.Max(0f,Mathf.Min(lo,hi)))
                        throw new ArgumentException("Overlapping route segments");
                }
            }
        }

        public HorseRouteSample Sample(float distance)
        {
            float s=Definition.closed?Mathf.Repeat(distance,Length):Mathf.Clamp(distance,0,Length);
            int i=Array.BinarySearch(arc,s);if(i<0)i=~i-1;i=Mathf.Clamp(i,0,arc.Length-2);
            float t=(s-arc[i])/Mathf.Max(1e-6f,arc[i+1]-arc[i]);
            Vector3 forward=(vertices[i+1]-vertices[i]).normalized;
            Vector3 pos=Vector3.Lerp(vertices[i],vertices[i+1],t);
            if(!Definition.closed)pos+=forward*(distance-s);
            int a=Mathf.Max(0,i-2),b=Mathf.Min(vertices.Length-2,i+2);
            Vector3 before=(vertices[a+1]-vertices[a]).normalized,after=(vertices[b+1]-vertices[b]).normalized;
            float curvature=Vector3.SignedAngle(before,after,Vector3.up)*Mathf.Deg2Rad/Mathf.Max(.1f,arc[b+1]-arc[a]);
            return new HorseRouteSample{s=distance,position=pos,tangent=forward,right=Vector3.Cross(Vector3.up,forward),curvature=curvature};
        }

        public HorseRouteSample Project(Vector3 point,float previousS,float maxTravel)
        {
            float lo=Mathf.Max(0f,previousS-maxTravel),hi=Mathf.Min(RaceLength,previousS+maxTravel);
            float best=float.PositiveInfinity,bestS=previousS;
            int firstLap=Definition.closed?Mathf.Max(0,Mathf.FloorToInt(lo/Length)-1):0;
            int lastLap=Definition.closed?Mathf.Min(Definition.laps-1,Mathf.FloorToInt(hi/Length)):0;
            int firstSegment=0;
            if(!Definition.closed)
            {
                int index=Array.BinarySearch(arc,lo);
                firstSegment=Mathf.Max(0,(index<0?~index:index)-1);
            }
            for(int lap=firstLap;lap<=lastLap;lap++)for(int i=firstSegment;i<arc.Length-1;i++)
            {
                float start=lap*Length+arc[i],end=lap*Length+arc[i+1];
                if(start>hi)break;
                if(end<lo)continue;
                Vector3 delta=vertices[i+1]-vertices[i];
                float t=Mathf.Clamp01(Vector3.Dot(point-vertices[i],delta)/delta.sqrMagnitude);
                float s=Mathf.Clamp(Mathf.Lerp(start,end,t),lo,hi);
                Vector3 p=Vector3.Lerp(vertices[i],vertices[i+1],(s-start)/Mathf.Max(1e-6f,end-start));
                float error=(point-p).sqrMagnitude;
                if(error<best){best=error;bestS=s;}
            }
            var result=Sample(bestS);result.lateral=Vector3.Dot(point-result.position,result.right);return result;
        }

        public static HorseRoute Preset(string kind,float distance=100f,int seed=0)
        {
            if(!float.IsFinite(distance)||distance<2f||distance>3000f)throw new ArgumentException("Preset scale must be 2..3000m");
            if (HorseGentleRoute.TryBuild(kind, seed, out HorseRoute gentle)) return gentle;
            // Early coordination tasks are only 2m long. A curve override still
            // needs separated control points and a physically usable turn.
            if(kind!="straight")distance=Mathf.Max(20f,distance);
            var d=new HorseRouteDefinition{name=kind};
            float turn=kind=="right"?1f:-1f;
            if(kind=="oval" || kind=="heldout-oval")
            {
                d.closed=true;float radius=Mathf.Max(20f,distance/(2*Mathf.PI));
                d.points=new Vector3[12];
                float aspect=kind=="heldout-oval"?1.5f:1.25f;
                for(int i=0;i<12;i++){float a=i*2*Mathf.PI/12;d.points[i]=new Vector3(radius*(1-Mathf.Cos(a)),0,radius*Mathf.Sin(a)*aspect);}
            }
            else if(kind=="left" || kind=="right")
                d.points=new[]{Vector3.zero,new Vector3(0,0,distance*.3f),new Vector3(turn*distance*.15f,0,distance*.65f),new Vector3(turn*distance*.45f,0,distance*.9f)};
            else if(kind=="s" || kind=="heldout-s")
            {
                float scale=kind=="heldout-s"?.25f:.18f;
                d.points=new[]{Vector3.zero,new Vector3(0,0,distance*.2f),new Vector3(distance*scale,0,distance*.45f),new Vector3(-distance*scale,0,distance*.75f),new Vector3(0,0,distance)};
            }
            else if(kind=="random")return Preset(new[]{"left","right","s","oval"}[Math.Abs(seed%4)],distance,seed);
            else if(kind!="straight")throw new ArgumentException("Unknown route: "+kind);
            else d.points=new[]{Vector3.zero,new Vector3(0,0,distance)};
            if(seed!=0&&kind!="straight")
            {
                var random=new System.Random(seed);float sx=.85f+(float)random.NextDouble()*.3f,sz=.85f+(float)random.NextDouble()*.3f;
                var yaw=Quaternion.Euler(0f,(float)random.NextDouble()*360f,0f);
                for(int i=0;i<d.points.Length;i++)d.points[i]=yaw*new Vector3(d.points[i].x*sx,0,d.points[i].z*sz);
            }
            return new HorseRoute(d);
        }
    }

    // Persistent per-horse gate state, deliberately separate from reward high water.
    public sealed class HorseRouteProgress
    {
        const float GateSpacing = 5f;
        const float FinishGateTolerance = .001f;

        public static float GateAfter(HorseRoute route, float previousGate) =>
            Mathf.Min(route.RaceLength, previousGate + GateSpacing);

        public static bool IsFinishGate(HorseRoute route, float gate) =>
            gate >= route.RaceLength - FinishGateTolerance;

        public float S {get;private set;}
        public float HighWater {get;private set;}
        public float NextGate {get;private set;}
        public bool Finished {get;private set;}
        public float FinishFraction {get;private set;}=1f;
        Vector3 previous;
        readonly HorseRoute route;
        readonly HorseRoute gateRoute;
        readonly float[] lineGates;
        readonly HorseOrderedGateReward gateReward;
        readonly float finishStation;
        int gateIndex;
        float lastGate;
        public HorseRouteProgress(HorseRoute route,Vector3 position,HorseRoute gateRoute=null,float[] lineGates=null,
            HorseOrderedGateReward gateReward=null,float? finishStation=null)
        {
            this.route=route;this.gateRoute=gateRoute??route;this.lineGates=lineGates;this.gateReward=gateReward;
            this.finishStation=finishStation??this.gateRoute.RaceLength;
            if(!float.IsFinite(this.finishStation)||this.finishStation<=0f||this.finishStation>this.gateRoute.RaceLength)
                throw new ArgumentException("Finish station must be on the physical route",nameof(finishStation));
            previous=position;NextGate=Mathf.Min(this.finishStation,GateSpacing);
        }
        public float Step(Vector3 position,float speed,float dt,bool eligible)
        {
            var old=previous;previous=position;
            float travel=Vector3.Distance(old,position);
            var projected=route.Project(position,S,Mathf.Max(.15f,travel*2f));
            S=projected.s;
            gateReward?.BeginStep(dt);
            // Consume every gate crossed by this single plausible displacement,
            // in crossing-time order. The final remainder can be < one tick.
            bool plausible=travel<=Mathf.Max(.4f,Mathf.Abs(speed)*dt*2f+.15f);
            if(!Finished && eligible && plausible && speed>0f)
            {
                float previousFraction=-1f;
                int budget=Mathf.CeilToInt(finishStation/GateSpacing)+1;
                while(!Finished && budget-->0)
                {
                    var gate=gateRoute.Sample(NextGate);
                    float before=Vector3.Dot(old-gate.position,gate.tangent);
                    float after=Vector3.Dot(position-gate.position,gate.tangent);
                    if(before>0f || after<=0f)break;
                    float t=before/(before-after);
                    if(t<previousFraction)break;
                    Vector3 crossing=Vector3.Lerp(old,position,t);
                    if(Mathf.Abs(Vector3.Dot(crossing-gate.position,gate.right))>gateRoute.HalfWidth)break;
                    previousFraction=t;
                    bool finish=NextGate>=finishStation-FinishGateTolerance;
                    if(gateReward!=null)
                    {
                        var sample=route.Sample(lineGates[gateIndex]);
                        float lateral=Vector3.Dot(crossing-sample.position,sample.right);
                        gateReward.Cross(sample.s,lateral,NextGate-lastGate,gateReward.Clock-(1d-t)*dt,finish);
                    }
                    lastGate=NextGate;
                    if(finish){Finished=true;FinishFraction=t;}
                    else {NextGate=Mathf.Min(finishStation,NextGate+GateSpacing);gateIndex++;}
                }
            }
            float credited=Mathf.Min(S,lineGates==null?NextGate:lineGates[gateIndex]);
            if(gateReward!=null&&!Finished)gateReward.Observe(credited,projected.lateral,eligible&&plausible&&speed>0f);
            float delta=eligible && plausible && Mathf.Abs(projected.lateral)<=route.HalfWidth?
                Mathf.Max(0,credited-HighWater):0f;
            // Invalid movement consumes its high water too; returning cannot cash it in.
            HighWater=Mathf.Max(HighWater,credited);
            return delta;
        }
    }

    public static class HorseRouteTrack
    {
        public const string SurfaceContract = "surface-r17-v1:legacy-or-upward-only;same-vertices;discard-negative-faces;centerline-and-gates-preserved";
        public static GameObject Build(HorseRoute route,Transform parent,Material material=null,float rough=0f,int seed=0)
        {
            var root=new GameObject("Route Track "+route.Definition.name);
            // Child creation inherits the parent's isolated physics scene through parenting.
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,parent.gameObject.scene);
            root.transform.SetParent(parent,false);
            int count=Mathf.CeilToInt(route.Length/1f)+1;
            int rows=route.Definition.closed?count:count+2;
            var v=new Vector3[rows*2];var triangles=new int[(rows-1)*6];
            for(int i=0;i<rows;i++)
            {
                float s=route.Definition.closed?i*route.Length/(count-1):i==0?-6f:i==count+1?route.Length+6f:(i-1)*route.Length/(count-1);
                var p=route.Sample(s);float h=Height(s,rough,seed);
                v[i*2]=p.position-p.right*route.HalfWidth+Vector3.up*h;
                v[i*2+1]=p.position+p.right*route.HalfWidth+Vector3.up*h;
                if(i<rows-1){int k=i*6,a=i*2;triangles[k]=a;triangles[k+1]=a+2;triangles[k+2]=a+1;triangles[k+3]=a+1;triangles[k+4]=a+2;triangles[k+5]=a+3;}
            }
            if (HorseExperimentSettings.SurfaceProfile == "upward-only")
                triangles = UpwardTriangles(v, triangles);
            var mesh=new Mesh{name="Route surface"};mesh.vertices=v;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();
            var ground=new GameObject("Route Ground",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider),typeof(HorseGroundSurface));
            ground.transform.SetParent(root.transform,false);ground.GetComponent<MeshFilter>().sharedMesh=mesh;
            ground.GetComponent<MeshCollider>().sharedMesh=mesh;
            ground.GetComponent<MeshRenderer>().sharedMaterial=material;
            var grip=new PhysicsMaterial("Route Grip"){staticFriction=1f,dynamicFriction=1f,frictionCombine=PhysicsMaterialCombine.Multiply};
            ground.GetComponent<MeshCollider>().sharedMaterial=grip;
            ground.AddComponent<HorseRouteMeshOwner>().Initialize(mesh,grip);
            for(int i=0;i<Mathf.CeilToInt(route.Length/4f);i++)for(int side=-1;side<=1;side+=2)
            {
                float a=i*4f,b=Mathf.Min(route.Length,a+4f);var start=route.Sample(a);var end=route.Sample(b);
                Vector3 from=start.position+side*start.right*(route.HalfWidth+.7f),to=end.position+side*end.right*(route.HalfWidth+.7f);
                var rail=GameObject.CreatePrimitive(PrimitiveType.Cube);rail.name="Route Rail";rail.transform.SetParent(root.transform,false);
                rail.transform.position=(from+to)*.5f+Vector3.up*.5f;
                rail.transform.rotation=Quaternion.LookRotation(to-from);rail.transform.localScale=new Vector3(.12f,1f,Vector3.Distance(from,to)+.1f);
                rail.GetComponent<Renderer>().sharedMaterial=material;
            }
            return root;
        }
        public static int[] UpwardTriangles(Vector3[] vertices, int[] triangles)
        {
            var result = new List<int>(triangles.Length);
            for (int index = 0; index < triangles.Length; index += 3)
            {
                int a = triangles[index], b = triangles[index + 1], c = triangles[index + 2];
                if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).y <= 0f) continue;
                result.Add(a); result.Add(b); result.Add(c);
            }
            return result.ToArray();
        }
        public static float Height(float s,float rough,int seed)=>-.02f+rough*.08f*Mathf.Sin(s*.16f+seed%17);
    }

    public sealed class HorseRouteMeshOwner : MonoBehaviour
    {
        Mesh mesh;PhysicsMaterial grip;
        public void Initialize(Mesh value,PhysicsMaterial material){mesh=value;grip=material;}
        void OnDestroy(){if(mesh!=null)Destroy(mesh);if(grip!=null)Destroy(grip);}
    }
}
