using System;
using System.Collections.Generic;
using UnityEngine;
using Climate = QHop.Sky.SkyBiome.Climate;

namespace QHop.Sky
{
    // Geometry uses metres in the physical course. Never feed scoreboard distances to physics.
    internal sealed class SkyCourseObstacles
    {
        internal readonly List<SkyObstacle> items = new List<SkyObstacle>();
        internal readonly float railStep;

        internal SkyCourseObstacles(SkyLayout layout, int seed, bool enabled)
        {
            float span = layout.route.Length + 14f;
            railStep = span / Mathf.CeilToInt(span / 3f);
            if (!enabled) return;
            var rng = new System.Random(seed ^ 0x27c48);
            int meadow=0,autumn=0;
            foreach (var zone in layout.zones)
            {
                float length = zone.end - zone.start;
                if (length < 36f) continue;
                // Repeat only in long single-theme districts. Leave the landmark reveal and both gates clear.
                int pairs = Mathf.Max(1, Mathf.RoundToInt(length / 135f));
                for (int j = 0; j < pairs; j++)
                {
                    float start = zone.start + length * j / pairs;
                    float end = zone.start + length * (j+1) / pairs;
                    bool first = start < .1f, last = end > layout.route.Length - .1f;
                    bool highFirst = last || (!first && rng.Next(2) == 0);
                    float early = first ? 15f : Mathf.Lerp(start, end, .23f + .07f*(float)rng.NextDouble());
                    float late = last ? end - 15f : Mathf.Lerp(start, end, .71f + .06f*(float)rng.NextDouble());
                    // The rail posts are on even rows. Span one bay (two mesh rows) between surviving posts.
                    int row = 1 + 2*Mathf.RoundToInt(((7f+(highFirst ? early : late))/railStep-1f)*.5f);
                    var climate = zone.theme.season;
                    // The taller silhouettes stay on the far bank of the side-on broadcast.
                    int side=-1;
                    MeadowKind kind=MeadowKind.None;
                    if(climate==Climate.Temperate){
                        kind=(MeadowKind)(1+((seed+1+meadow++)&3));
                    }else if(climate==Climate.Autumn){
                        kind=(MeadowKind)((int)MeadowKind.Logs+(((uint)seed/4+autumn++)%3));
                    }
                    var high = new SkyObstacle(climate, row*railStep-7f, side*(kind==MeadowKind.StoneArch?10.1f:SkyObstacle.Bank), row,kind,
                        climate==Climate.Autumn?(int)(((uint)seed+autumn-1)%3):(int)(((uint)seed/4+meadow)%3));
                    float x = -side * (.75f + (float)rng.NextDouble()*3.6f);
                    if(climate==Climate.Temperate)x=-6.25f;
                    if(climate==Climate.Autumn)x=-8.95f;
                    var low = new SkyObstacle(climate, highFirst ? late : early, x, 0);
                    items.Add(highFirst ? high : low);
                    items.Add(highFirst ? low : high);
                }
            }
        }

        internal SkyObstacle Breach(int endRow, int side)
        {
            foreach (var h in items)
                if (h.BreaksRail && h.Side == side && (endRow == h.row || endRow == h.row+1)) return h;
            return null;
        }

        internal SkyObstacle MeadowAt(float s,float extra=0){
            foreach(var h in items)
                if((h.climate==Climate.Temperate || h.climate==Climate.Autumn) && Mathf.Abs(h.station-s)<h.Reserve+extra)return h;
            return null;
        }

        internal float Inset(float s){
            foreach(var h in items){
                if(!h.Indented)continue;
                float t=Mathf.Abs(s-h.station)/(railStep*4);
                if(t<1)return 5.5f*(.5f+.5f*Mathf.Cos(t*Mathf.PI));
            }
            return 0;
        }

        internal bool LakeRow(int i,out int offset){
            foreach(var h in items)
                if(h.kind==MeadowKind.Lake && i>h.row-4 && i<=h.row+4){
                    offset=i-h.row;return true;
                }
            offset=0;return false;
        }

        internal bool AtBreach(float s, int side, float margin)
        {
            foreach (var h in items)
                if (h.High && h.Side == side && Mathf.Abs(h.station-s) < railStep+margin) return true;
            return false;
        }

        internal void Build(SkyLayout layout, Transform parent, Material material,MeadowGround ground)
        {
            foreach (var item in items) item.Build(layout, parent, material, railStep,ground);
        }

        // A smooth lane fan keeps the pack ordered. Traffic and gait control retain authority
        // over the actual motion. In particular this never moves a rigidbody or changes its speed.
        internal float Guide(float station, float lane, float? lateral=null)
        {
            // Compose from the closest breach outwards. When approaches overlap, the first
            // opening takes priority until the horse's hindquarters have left it.
            float remaining=1f, target=0f;
            foreach (var h in items)
            {
                if (!h.High) continue;
                float ahead=h.station-station;
                if (ahead > 40f) break;
                if (ahead < -21f) continue;
                float entry=Mathf.SmoothStep(0,1,Mathf.InverseLerp(40f,16f,ahead));
                float exit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-21f,-4f,ahead));
                float weight=remaining*entry*exit;
                const float edge=9.85f;
                float inside=Mathf.Abs(h.x)-h.Radius;
                float laneIndex=Mathf.InverseLerp(-edge,edge,h.Side*lane);
                float safe=Mathf.Lerp(-edge,inside-2.45f-(h.kind==MeadowKind.Aqueduct?1.15f:0),laneIndex);
                if (lateral.HasValue)
                {
                    // A horse still drifting into the blocked lane needs an earlier, stronger
                    // turn than one already in the gap. This only changes its steering target.
                    float urgency=Mathf.SmoothStep(0,1,Mathf.InverseLerp(20f,8f,ahead));
                    float excess=h.Side*lateral.Value-(inside-1.55f);
                    safe=Mathf.Max(-edge,safe-Mathf.Clamp(excess*1.1f,0f,2.6f)*urgency);
                }
                target+=weight*h.Side*safe;
                remaining-=weight;
                if (remaining <= 0f) break;
            }
            return target+remaining*lane;
        }

        internal void Scrub(float station)
        {
            foreach (var h in items)
                if (h.Dynamic) h.Sample((station - h.station + (h.High ? SkyObstacle.Approach : -1.8f)) / 2.5f);
        }
    }

    internal enum MeadowKind { None, Aqueduct, Lake, Hay, Boulder, Logs, FallenTree, StoneArch }

    internal sealed class SkyObstacle
    {
        // Local +X is across the track, +Z along it. The high models face the open lanes.
        internal const float Bank = 9.55f, HighRadius = 3.05f, HighDepth = 1.42f;
        internal const float LowRadius = 4.7f, LowDepth = .65f, Skew = .15f;
        internal const float Approach = 15.5f, Warning = .75f, Rise = .55f, Drop = 1.25f;
        internal static float RootZ(float x)=>Skew*x+.37f*Mathf.Sin(1.07f*x)+.13f*Mathf.Sin(2.31f*x);
        internal readonly Climate climate;
        internal readonly float station, x;
        internal readonly int row;
        internal bool High => row != 0;
        internal float MeshTop { get; private set; }
        internal int Side => x > 0f ? 1 : -1;
        internal readonly MeadowKind kind;
        internal readonly int impact;
        internal bool Indented=>kind==MeadowKind.Lake || kind==MeadowKind.Boulder;
        internal bool Baked=>kind==MeadowKind.Aqueduct || kind==MeadowKind.StoneArch;
        internal bool BreaksRail=>High && (kind==MeadowKind.None || Baked || kind==MeadowKind.FallenTree);
        internal bool Apple=>!High && climate==Climate.Autumn;
        internal float CrossingRadius=>Apple?2.45f:LowRadius;
        internal float CrossingDepth=>Apple?.34f:LowDepth;
        internal float CrossingZ(float u)=>Apple?.12f*u+.18f*Mathf.Sin(1.25f*u):Root?RootZ(u):Skew*u;
        internal float TreeScale=>Apple?3.05f:.92f;
        internal TreeHabit Habit=>Apple?TreeHabit.Apple:TreeHabit.ElderOak;
        internal Vector3 TreeBase=>new Vector3(-15.4f-x,0,-1.34f);
        internal const int TreeSeed=7391;
        internal const float TreeYaw=31f;
        internal bool Root=>!High && (climate==Climate.Temperate || climate==Climate.Autumn);
        internal float Radius=>kind==MeadowKind.StoneArch?1.96f:HighRadius;
        internal float Reserve=>Indented?12f:High?4f:9f;
        MeadowRuin ruin;
        internal bool Dynamic => High ? Baked || climate == Climate.Winter || climate == Climate.Bamboo :
            climate == Climate.Winter || climate == Climate.Shrine || climate == Climate.Osaka;
        internal string Name => climate==Climate.Temperate?(High?kind.ToString():"Oak roots"):climate==Climate.Autumn?(High?kind.ToString():"Apple roots"):climate + (High ? " breach" : " crossing");
        internal BoxCollider Block { get; private set; }
        internal Transform Frame { get; private set; }
        internal readonly SkyMesh railSpan, snowSpan;
        Transform body, chips;
        GameObject unbroken, snapped, debris;
        Vector3[] viewVertices;
        float lastTime = float.NaN;

        internal SkyObstacle(Climate climate, float station, float x, int row, MeadowKind kind=MeadowKind.None,int impact=0)
        {
            this.kind=kind;this.impact=impact;
            this.climate = climate;
            this.station = station;
            this.x = x;
            this.row = row;
            if (High && Dynamic)
            {
                railSpan = new SkyMesh();
                if (climate == Climate.Winter) snowSpan = new SkyMesh();
            }
        }

        internal void Build(SkyLayout layout, Transform parent, Material material, float step,MeadowGround ground)
        {
            var route=layout.route;
            var p = route.Sample(station);
            Frame = new GameObject(Name).transform;
            Frame.SetParent(parent,false);
            Frame.localPosition = p.position + p.right*x;
            Frame.localRotation = Quaternion.LookRotation(High && Side > 0 ? -p.tangent : p.tangent);
            var model = new SkyMesh();
            var foot = new SkyMesh();
            var fragments = new SkyMesh();
            if (BreaksRail && !Baked)
            {
                // Use the two actual end posts on bends, not an estimate from the tangent.
                Vector3 Post(float localZ)
                {
                    var f = route.Sample(station-Side*localZ);
                    return Quaternion.Inverse(Frame.localRotation) *
                        (f.position+f.right*(route.HalfWidth*Side)-Frame.localPosition);
                }
                var breakage = new SkyMesh();
                CulturalLandmark.BrokenRail(climate,Post(-step),Post(step),breakage);
                if (Dynamic)
                {
                    snapped = breakage.Build(Name+" split rails",Frame,material);
                    // These vertices are already in course space, including the centre row on a bend.
                    unbroken = railSpan.Build(Name+" timber span",parent,material);
                    snowSpan?.Build("Fence snow",unbroken.transform,material);
                    unbroken.transform.SetParent(Frame,true);
                }
                else foot.Append(breakage);
            }
            if(Baked)ruin=new MeadowRuin(Frame,material,impact,step,kind==MeadowKind.StoneArch);
            if(Root || climate==Climate.Temperate){
                if(Root){
                    var treeBase=TreeBase;
                    var seat=Frame.localPosition+Frame.localRotation*treeBase;
                    seat.y=ground.Height(seat)-(Apple?.055f:.16f);
                    treeBase.y=seat.y-Frame.localPosition.y;
                    float yaw=Frame.localEulerAngles.y+TreeYaw;
                    var site=new MeadowTree.RootSite(seat,yaw,TreeScale,ground);
                    MeadowTree.Plant(Frame,treeBase,TreeScale,TreeYaw,Habit,TreeSeed,material,site,bank:true).name=Apple?"Obstacle apple":"Obstacle elder oak";
                    MeadowTree.CrossingRoot(model,treeBase,this,ground);
                }
                if(!Root)CulturalLandmark.MeadowObstacle(this,model,foot);
            }else if(climate==Climate.Autumn){
                if(kind==MeadowKind.Logs)CulturalLandmark.TimberPile(model);
                if(kind==MeadowKind.FallenTree)CulturalLandmark.FallenTree(model);
            }else CulturalLandmark.Obstacle(this, model, foot, fragments);
            body = model.Build(Name+" model",Frame,material).transform;
            MeshTop = body.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
            // Ignore the buttress outside the course when reporting hoof clearance.
            if(Root)MeshTop=Apple?.21f:.43f;
            if(kind==MeadowKind.StoneArch)MeshTop=1.2f;
            if(kind==MeadowKind.Hay){
                body.localScale=new Vector3(.86f,1,1);
                body.localPosition=Vector3.right*.39f;
            }
            if(foot.Points.Count>0)debris = foot.Build(Name+" ground",Frame,material);
            if (High)
            {
                Block = Frame.gameObject.AddComponent<BoxCollider>();
                Block.size = new Vector3(2*Radius,3.2f,Indented?4.6f:kind==MeadowKind.StoneArch?3.5f:2*HighDepth);
                Block.center = new Vector3(0,1.45f,ruin?.CenterZ ?? 0);
            }
            if (Dynamic)
            {
                if(ruin==null)chips = fragments.Build(Name+" fragments",Frame,material).transform;
                Sample(-1f);
            }
        }

        // Optional capture audit. Test the actual facets only after a cheap bounds
        // rejection. The collision box alone overestimates the height of a log pile.
        internal bool Covers(Vector3 eye,Vector3 point)
        {
            if (!High || Side < 0) return false;
            var ray = eye-point;
            if (!Block.bounds.IntersectRay(new Ray(point,ray))) return false;
            viewVertices ??= body.GetComponent<MeshFilter>().sharedMesh.vertices;
            var start = body.InverseTransformPoint(point);
            var localRay = body.InverseTransformPoint(eye)-start;
            return SkyMesh.OuterHit(viewVertices,start,localRay,out var hit) &&
                (hit-start).sqrMagnitude < localRay.sqrMagnitude;
        }

        // Both the deterministic preview scrubber and the race use this same animation clock.
        internal void Sample(float seconds)
        {
            if(ruin!=null){
                ruin.Sample(seconds);
                Block.enabled=seconds>=Warning+Drop;
                ruin.SetSolid(Block.enabled);
                return;
            }
            float travel = High ? Drop : Rise;
            float t = Mathf.Clamp(seconds,0f,Warning+travel+1f);
            if (lastTime == t) return;
            lastTime = t;
            float warning = Mathf.Clamp01(t/Warning);
            float move = Mathf.Clamp01((t-Warning)/travel);
            float shake = .062f*Mathf.Sin(t*29f)*Mathf.Sin(warning*Mathf.PI);
            float after = Mathf.Max(0f,t-Warning-travel);
            if (High)
            {
                // Drop about a hinge at the broken fence, then settle with a short rebound.
                float bounce = Mathf.Sin(Mathf.PI*Mathf.Clamp01(after/.36f));
                var pivot = new Vector3(-2.45f,0,0);
                float lean = 1f-move*move;
                var rotation = Quaternion.AngleAxis(54f*lean+shake*29f+3.5f*bounce,Vector3.forward);
                body.localRotation = rotation;
                body.localPosition = pivot-rotation*pivot+Vector3.up*(bounce*.12f)-Vector3.right*(1.35f*lean);
                bool hit = move >= .45f;
                if (snapped.activeSelf != hit) snapped.SetActive(hit);
                if (unbroken.activeSelf == hit) unbroken.SetActive(!hit);
                if (debris.activeSelf != (move>=.94f)) debris.SetActive(move>=.94f);
                Block.enabled = move >= 1f;
            }
            else
            {
                float height = Mathf.SmoothStep(0f,1f,move);
                // The lid stays flush with the road until the mechanism pushes it out.
                float recess = climate == Climate.Winter ? .385f : .30f;
                body.localPosition = Vector3.up*(Mathf.Abs(shake) + .095f*Mathf.Sin(Mathf.PI*move) - recess*(1f-height));
            }
            float burst = Mathf.Clamp01((t-Warning-travel*(High ? .94f : .25f))/.94f);
            bool flying = burst > 0f && burst < 1f;
            if (chips.gameObject.activeSelf != flying) chips.gameObject.SetActive(flying);
            if (!flying) return;
            chips.localPosition = Vector3.up*((High ? 6f : 3f)*burst*(1f-burst));
            chips.localScale = new Vector3(.81f+.48f*burst,1f-burst,.73f+1.36f*burst);
        }
    }
}
