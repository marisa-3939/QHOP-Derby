using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Debug=UnityEngine.Debug;

namespace QHop.Sky
{
    // Opt-in capture for a development Player. No work during an ordinary preview.
    public sealed class SkyPreviewProbe:MonoBehaviour
    {
        static List<Vector3> ShoreCorners(Mesh surface){
            var edges=new HashSet<(Vector3,Vector3)>();
            var points=surface.vertices;
            for(int i=0;i<points.Length;i+=3){
                if(Vector3.Cross(points[i+1]-points[i],points[i+2]-points[i]).y<=0)
                    throw new Exception("Inverted or empty lake facet");
                for(int j=0;j<3;j++){
                    var a=points[i+j];var b=points[i+(j+1)%3];
                    if(!edges.Remove((a,b)) && !edges.Add((b,a)))throw new Exception("Duplicate lake edge");
                }
            }
            var next=edges.ToDictionary(e=>e.Item1,e=>e.Item2);
            var ring=new List<Vector3>();
            var first=next.Keys.First();var p=first;
            do{
                ring.Add(p);var last=p;p=next[p];next.Remove(last);
            }while(!p.Equals(first));
            if(next.Count!=0)throw new Exception("Disconnected lake boundary");
            // The bank retains the original corners. Collinear ice samples on a
            // straight section are not separate shoreline turns or outlet edges.
            for(int i=ring.Count-1;i>=0 && ring.Count>3;i--){
                var a=ring[(i+ring.Count-1)%ring.Count];var b=ring[i];var c=ring[(i+1)%ring.Count];
                if(Vector3.Dot(b-a,c-b)>=0 && Mathf.Abs(Vector3.Cross(b-a,c-a).y)<.00016f*(c-a).magnitude)ring.RemoveAt(i);
            }
            return ring;
        }
        internal static void InspectShores(SkyDerby game)
        {
            int guardedLakes=0,guardedCorners=0;float minAngle=180,maxAngle=0;
            var meshes=game.GetComponentsInChildren<MeshFilter>();
            var vergeMaterial=meshes.First(f=>f.name=="Island shelf").GetComponent<Renderer>().sharedMaterial;
            if(meshes.Any(f=>f.name=="Roadside meadow" && f.GetComponent<Renderer>().sharedMaterial!=vergeMaterial))
                throw new Exception("Roadside pond grass uses a different material from the verge");
            var falls=meshes.Where(f=>f.name=="Spring and falling water" || f.name=="Frozen cascade").ToArray();
            void InspectLake(MeshFilter filter){
                var lake=filter.sharedMesh;
                var v=ShoreCorners(lake);
                int n=v.Count;
                if(n<3)throw new Exception("Empty lake");
                for(int i=0;i<n;i++){
                    var p=v[i];var a=v[(i+n-1)%n]-p;var b=v[(i+1)%n]-p;
                    float turn=a.z*b.x-a.x*b.z;
                    float angle=Vector3.Angle(a,b);
                    if(turn<0 || a.sqrMagnitude<1e-10f || angle<100 || angle>180)
                        throw new Exception($"Invalid rendered lake corner {lake.name}: {angle}, turn={turn}");
                    minAngle=Mathf.Min(minAngle,angle);maxAngle=Mathf.Max(maxAngle,angle);guardedCorners++;
                }
                // Each wet strip has two toes on the waterline. Check interval
                // coverage on every edge, permitting one open waterfall lip.
                var bank=filter.transform.Find("Wet bank").GetComponent<MeshFilter>().sharedMesh;
                var faces=bank.vertices;var colors=bank.colors;
                var runs=new List<(float start,float end)>[n];
                for(int j=0;j<n;j++)runs[j]=new List<(float,float)>();
                if(faces.Length==0||faces.Length%6!=0)throw new Exception("Missing wet bank");
                for(int j=0;j<faces.Length;j+=6){
                    for(int h=1;h<6;h++)if(colors[j+h]!=colors[j])throw new Exception("Blended bank facet");
                    Vector3 lo=faces[j+5],hi=faces[j+2],span=hi-lo;
                    if(filter.name=="Roadside pond" && (faces[j].y<lo.y-.003f || faces[j+1].y<hi.y-.003f))
                        throw new Exception($"Roadside water above bank, seed={game.scenerySeed} at {lo}");
                    if(span.magnitude<.0001f)continue;
                    int best=-1;float score=float.PositiveInfinity,t0=0,t1=0;
                    for(int e=0;e<n;e++){
                        var from=v[e];var dir=v[(e+1)%n]-from;
                        float a=Vector3.Dot(lo-from,dir)/dir.sqrMagnitude;
                        float b=Vector3.Dot(hi-from,dir)/dir.sqrMagnitude;
                        if(b<=a)continue;
                        float error=Mathf.Max((from+dir*Mathf.Clamp01(a)-lo).magnitude,
                                              (from+dir*Mathf.Clamp01(b)-hi).magnitude);
                        if(error<score){best=e;score=error;t0=a;t1=b;}
                    }
                    if(score>.002f)throw new Exception("Wet bank detached from "+lake.name);
                    runs[best].Add((t0,t1));
                }

                for(int e=0;e<n;e++){
                    if(runs[e].Count==0){
                        var a=v[e];var b=v[(e+1)%n];
                        bool outlet=falls.Where(f=>f.transform.parent==filter.transform.parent)
                            .Select(f=>f.sharedMesh.vertices).Any(verts=>verts.Any(p=>(p-a).sqrMagnitude<1e-6f)
                                && verts.Any(p=>(p-b).sqrMagnitude<1e-6f));
                        if(!outlet)throw new Exception($"Uncovered bank edge on {lake.name} at {a} to {b}");
                        continue;
                    }
                    float length=Vector3.Distance(v[e],v[(e+1)%n]),last=0;
                    runs[e].Sort((x,y)=>x.start.CompareTo(y.start));
                    foreach(var run in runs[e]){
                        if(Mathf.Abs(run.start-last)*length>.003f)throw new Exception("Gap or overlap on "+lake.name);
                        last=run.end;
                    }
                    if(Mathf.Abs(1-last)*length>.003f)throw new Exception("Incomplete wet bank on "+lake.name);
                }
                guardedLakes++;
            }
            foreach(var mesh in meshes)
                if(mesh.name=="Roadside pond"||mesh.name=="Sky lake"||mesh.name=="Island pond")InspectLake(mesh);
            Debug.Log($"SKY_SHORE seed={game.scenerySeed} lakes={guardedLakes} corners={guardedCorners} min={minAngle:F2} max={maxAngle:F2}");
        }
        static void ReviewElders(SkyDerby game,Action<string> frame){
            var trees=game.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("Meadow tree ")).ToArray();
            var elders=trees.Where(f=>f.name=="Meadow tree ElderOak").ToArray();
            if(elders.Length==0)throw new Exception("No elder oak in meadow preview");
            float Height(MeshFilter f)=>f.sharedMesh.bounds.max.y*f.transform.localScale.y;
            float Median(IEnumerable<float> values){
                var sorted=values.OrderBy(x=>x).ToArray();return sorted[sorted.Length/2];
            }
            float Canopy(MeshFilter f){
                var mesh=f.sharedMesh;var verts=mesh.vertices;var colors=mesh.colors;
                float lowest=verts.Where((v,i)=>colors[i].g>colors[i].r).Min(v=>v.y);
                return (mesh.bounds.max.y-lowest)/mesh.bounds.max.y;
            }
            var other=trees.Except(elders).ToArray();
            var cam=game.view;int mask=cam.cullingMask;
            var selected=elders.OrderBy(f=>f.sharedMesh.bounds.min.y).ToArray();
            var haze=cam.GetComponent<SkyRouteHaze>();
            bool wasHazy=haze.enabled;haze.enabled=false;
            for(int i=0;i<Mathf.Min(3,selected.Length);i++){
                var tree=selected[i];var island=tree.transform.parent;
                var verts=tree.sharedMesh.vertices;
                var tip=verts.OrderBy(v=>v.y).First();
                var direction=island.TransformDirection(Vector3.ProjectOnPlane(tree.transform.localRotation*tip,Vector3.up).normalized);
                var renderers=island.GetComponentsInChildren<Renderer>();
                var bounds=renderers[0].bounds;
                foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                var parts=island.GetComponentsInChildren<Transform>();var layers=parts.Select(t=>t.gameObject.layer).ToArray();
                foreach(var t in parts)t.gameObject.layer=30;
                cam.cullingMask=1<<30;cam.orthographic=true;cam.orthographicSize=Mathf.Max(bounds.size.y*.62f,bounds.size.magnitude*.38f);
                var eye=bounds.center+(direction+Vector3.up*.17f)*bounds.size.magnitude*1.3f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(bounds.center-eye));frame("elder-island-"+i);
                if(i==0){
                    var focus=Vector3.Lerp(tree.transform.position,tree.transform.TransformPoint(tip),.34f);
                    cam.orthographicSize=5f;
                    eye=focus+(direction+Vector3.up*.12f)*24;
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));frame("elder-roots");
                }
                for(int j=0;j<parts.Length;j++)parts[j].gameObject.layer=layers[j];
                cam.cullingMask=mask;cam.orthographic=false;
            }
            haze.enabled=wasHazy;
            var sample=new GameObject("Elder seed check");
            Mesh Grow(int seed)=>MeadowTree.Plant(sample.transform,Vector3.zero,1,0,TreeHabit.ElderOak,seed,
                elders[0].GetComponent<Renderer>().sharedMaterial).GetComponent<MeshFilter>().sharedMesh;
            var first=Grow(817);var replay=Grow(817);var alternate=Grow(818);
            if(!first.vertices.SequenceEqual(replay.vertices)||!first.colors.SequenceEqual(replay.colors)
                ||first.vertices.SequenceEqual(alternate.vertices))throw new Exception("Elder seed replay");
            sample.SetActive(false);Destroy(sample);
            Debug.Log($"MEADOW_ELDERS count={elders.Length} height={elders.Min(Height):F1}..{elders.Max(Height):F1} median={Median(elders.Select(Height)):F1} ordinaryMedian={Median(other.Select(Height)):F1} crownFraction={Median(elders.Select(Canopy)):F2} ordinaryCrown={Median(other.Select(Canopy)):F2} seeds=passed");
        }

        static void ReviewShelves(SkyDerby game,Action<string> frame){
            var shelves=game.Landscape.shelves.samples;
            var cam=game.view;
            var road=game.transform.Find("Generated sky course");
            var haze=cam.GetComponent<SkyRouteHaze>();bool hazy=haze.enabled;haze.enabled=false;
            var shots=new List<MeadowShelf.Sample>();
            void Pick(Func<MeadowShelf.Sample,bool> accepts){
                var site=shelves.Where(s=>!shots.Contains(s) && accepts(s))
                    .OrderBy(s=>Mathf.Abs(s.width-2.4f)).FirstOrDefault();
                if(site!=null)shots.Add(site);
            }
            Pick(s=>s.owner==road && s.shrubArea>1f && s.lavenderArea>.7f);
            Pick(s=>s.owner!=road && s.lavender>=2 && s.lavenderArea>1.3f);
            Pick(s=>s.stones>=2 && s.shrubs+s.lavender+s.flowers>0);
            Pick(s=>s.shrubArea>2.2f && s.stones==0);
            for(int i=0;i<shots.Count;i++){
                var s=shots[i];var outward=s.owner.TransformDirection(s.outward);
                var target=s.owner.TransformPoint(s.head)+Vector3.up*.35f;
                var eye=target+(outward+Vector3.up*.33f)*s.width*3.3f;
                cam.orthographic=false;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));frame("herb-ledge-"+i);
            }
            haze.enabled=hazy;
            Debug.Log($"MEADOW_LEDGES total={shelves.Count} occupied={shelves.Count(s=>s.stones+s.shrubs+s.lavender+s.flowers>0)} shrubs={shelves.Sum(s=>s.shrubs)} lavender={shelves.Sum(s=>s.lavender)} multiStone={shelves.Count(s=>s.stones>1)}");
        }
        static IEnumerator MeadowTour(SkyDerby game,Action<string> frame){
            var layout=game.Layout;var route=layout.route;
            if(layout.zones.Count!=1 || layout.zones[0].end!=route.Length || !layout.zones[0].theme.kingdom)
                throw new Exception("Meadow must cover the entire course");
            InspectShores(game);
            ReviewElders(game,frame);
            ReviewShelves(game,frame);
            var cam=game.view;
            game.overview=true;game.Seek(0);
            var start=route.Sample(0).position;var end=route.Sample(route.Length).position;
            var along=(end-start).normalized;var across=Vector3.Cross(Vector3.down,along);
            var bounds=new Bounds(Vector3.zero,Vector3.zero);
            foreach(var v in route.Definition.points){
                var delta=v-start;
                bounds.Encapsulate(new Vector3(Vector3.Dot(delta,along),Vector3.Dot(delta,across),0));
            }
            var center=start+along*bounds.center.x+across*bounds.center.y;
            cam.transform.SetPositionAndRotation(center+Vector3.up*200,Quaternion.LookRotation(Vector3.down,across));
            cam.orthographicSize=Mathf.Max(bounds.extents.y+160,(bounds.extents.x+160)/cam.aspect);
            frame("overview");
            var haze=cam.GetComponent<SkyRouteHaze>();
            haze.enabled=false;frame("overview-no-haze");haze.enabled=true;
            cam.transform.position+=Vector3.up*120;
            frame("overview-high");haze.enabled=false;frame("overview-high-no-haze");haze.enabled=true;
            Debug.Log($"MEADOW_MAP start={cam.WorldToViewportPoint(start):F4} finish={cam.WorldToViewportPoint(end):F4}");
            game.overview=false;
            for(int i=0;i<=10;i++){
                game.scenic=i!=0 && i!=10;game.Seek(route.Length*i/10f);
                yield return null;frame("station-"+i.ToString("D2"));
                if(i==2 || i==6 || i==8){
                    var sample=route.Sample(game.Distance);
                    foreach(int side in new[]{-1,1}){
                        var eye=sample.position+sample.right*(58*side)-sample.tangent*29+Vector3.up*8;
                        var target=sample.position+sample.tangent*9-Vector3.up*3;
                        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                        game.Landscape.Reveal(cam,0,true);
                        frame($"island-profile-{i}-{(side<0?"left":"right")}");
                    }
                }
            }
            int frames=0;
            game.Seek(0);game.speed=64;game.playing=true;
            Time.captureFramerate=24;
            do{
                float fraction=game.Distance/route.Length;
                game.scenic=fraction>.12f && fraction<.48f || fraction>.66f && fraction<.91f;
                yield return null;frame("tour-"+(frames++).ToString("D4"));
            }while(game.Distance<route.Length);
            var islands=game.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("Meadow island "));
            var field=new MeadowIslands(layout,null,game.scenerySeed,null);field.PlanCourse();
            var offsets=field.plans.Select(p=>(p.center-route.Project(p.center,route.Length*.5f,route.Length).position))
                .Select(v=>new Vector2(v.x,v.z).magnitude).OrderBy(d=>d).ToArray();
            Debug.Log($"MEADOW_LAYOUT small={field.plans.Count(p=>p.size.x<=4.7f)} medianOffset={offsets[offsets.Length/2]:F1} minOffset={offsets[0]:F1} maxOffset={offsets[offsets.Length-1]:F1}");
            Debug.Log($"MEADOW_TOUR_DONE length={route.Length:F1} width={route.HalfWidth*2} distance={game.Distance:F1} islands={islands} frames={frames}");
        }

        // Quick rider regression, including the default cultural course which
        // otherwise exits via CulturalCourseReview before the long riding tour.
        static IEnumerator CheckRider(SkyDerby game)
        {
            Time.captureFramerate=30;
            game.speed=5f;
            game.Seek(0f);
            game.playing=true;
            var rider=game.Riders[3];
            var seat=rider.SeatBody;
            var mount=seat.parent;
            var bones=mount.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            var chest=bones.First(b=>b && b.name=="Chest");
            var pelvis=bones.First(b=>b && b.name=="Pelvis");
            var legs=seat.Find("LowerBody");
            var shirt=seat.Find("Waist/UpperBody");
            bool valid=legs && shirt && !seat.GetComponentInChildren<Collider>() &&
                !seat.GetComponentInChildren<Rigidbody>() && seat.GetComponentsInChildren<GooglyEye>().Length==2 &&
                seat.GetComponentsInChildren<MeshFilter>().All(f=>f.sharedMesh);
            bool loose=false,restoring=false,regripped=false;
            float drift=0f,twist=0f,lean=0f;
            var legRest=legs ? legs.localRotation : Quaternion.identity;
            var shirtRest=shirt ? Quaternion.Inverse(mount.rotation)*shirt.rotation : Quaternion.identity;
            var endOfFrame=new WaitForEndOfFrame();
            for(int i=0;valid && i<180;i++){
                if(i==15)rider.ApplyImpact(mount.right*42f,0);
                if(i==165)game.Seek(game.Layout.route.Length*.65f);
                yield return endOfFrame;
                var center=(chest.position+pelvis.position)*.5f;
                drift=Mathf.Max(drift,(legs.position-center-mount.TransformVector(SkyRider.SeatOffset)).magnitude);
                twist=Mathf.Max(twist,Quaternion.Angle(mount.rotation*legRest,legs.rotation));
                lean=Mathf.Max(lean,Quaternion.Angle(mount.rotation*shirtRest,shirt.rotation));
                loose|=rider.Loose;
                restoring|=rider.Restoring;
                regripped|=restoring && !rider.Loose && i<165;
            }
            bool ok=valid && loose && restoring && regripped && drift<.001f && twist<.1f && lean>3f;
            Debug.Log($"SKY_RIDER_CHECK ok={ok} loose={loose} restoring={restoring} regripped={regripped} drift={drift:F6} twist={twist:F3} lean={lean:F2}");
            Application.Quit(ok?0:3);
        }

        IEnumerator Start()
        {
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-skyReview");
            if(Array.IndexOf(args,"-skyObstacleTourCheck")>=0 && index<0){
                yield return null;
                yield return SkyObstacleReview.CheckTour(GetComponent<SkyDerby>());
                yield break;
            }
            if(index<0||index+1>=args.Length)yield break;
            Application.runInBackground=true;
            var folder=Path.GetFullPath(args[index+1]);Directory.CreateDirectory(folder);
            var game=GetComponent<SkyDerby>();
            yield return null;
            game.playing=false;
            if(Array.IndexOf(args,"-skyRiderCheck")>=0){
                yield return CheckRider(game);
                yield break;
            }
            if(Array.IndexOf(args,"-skyPlacementAudit")>=0){
                int seed=game.scenerySeed;
                for(int i=0;i<8;i++){
                    if(i>0){game.scenerySeed=unchecked(seed+i);game.Rebuild();yield return null;}
                    SkyPlacementReview.Check(game);InspectShores(game);
                }
                Debug.Log("SKY_PLACEMENT_AUDIT_DONE");Application.Quit();yield break;
            }
            if(Array.IndexOf(args,"-skyShoreAudit")>=0){
                int startSeed=game.scenerySeed;
                for(int sample=0;sample<32;sample++){
                    if(sample>0){game.scenerySeed=unchecked(startSeed+sample);game.Rebuild();yield return null;}
                    InspectShores(game);
                }
                Debug.Log("SKY_SHORE_AUDIT_DONE");
                Application.Quit();yield break;
            }
            if(game.themes.Any(t=>t.Cultural) || Array.IndexOf(args,"-skyBaseline")>=0){
                yield return CulturalCourseReview.Capture(game,folder);
                Application.Quit();yield break;
            }
            SkyPlacementReview.Check(game);
            var layout=game.Layout;
            Debug.Log($"SKY seed={game.routeSeed}/{game.scenerySeed} length={layout.route.Length} riders={game.Riders.Length} zones="+string.Join(",",layout.zones.Select(z=>z.theme.title+"@"+z.start.ToString("0"))));
            bool validOpening=game.themes.Length==1?layout.zones[0].theme==game.themes[0]:!layout.zones[0].theme.Seasonal;
            if(game.Riders.Length!=8||!validOpening||layout.zones.Last().theme!=game.themes[0])throw new Exception("Invalid scene setup");
            var cam=game.view;bool meadowOnly=game.themes.Length==1 && game.themes[0].kingdom;
            var rt=new RenderTexture(1920,1080,24);var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            void Frame(string name){
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();RenderTexture.active=null;cam.targetTexture=null;
                File.WriteAllBytes(Path.Combine(folder,name+".jpg"),tex.EncodeToJPG(97));
            }
            if(game.themes.Length==1 && game.themes[0].Seasonal){
                if(layout.zones.Count!=1 || layout.zones[0].start!=0 || layout.zones[0].end!=layout.route.Length ||
                   game.GetComponentsInChildren<Transform>().Any(t=>t.name=="Summit island"))
                    throw new Exception("Invalid single-season panorama course");
                const int fps=30,frames=7*fps;
                Time.captureFramerate=fps;Time.fixedDeltaTime=1f/60;game.speed=18;
                var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if(pipeline)pipeline.renderScale=1;
                var endOfFrame=new WaitForEndOfFrame();
                float[] stations={.10f,.46f,.80f};
                for(int clip=0;clip<stations.Length;clip++){
                    game.playing=false;game.recordingSide=clip==1?-1:1;
                    game.recordingHeight=clip==0?9f:clip==1?12f:7.5f;
                    game.Seek(layout.route.Length*stations[clip]);
                    float start=game.Distance;
                    yield return endOfFrame;
                    for(int i=0;i<frames;i++){
                        Frame("side-"+clip+"-"+i.ToString("D4"));
                        if(i+1<frames){game.playing=true;yield return endOfFrame;}
                    }
                    Debug.Log($"SKY_SIDE_CLIP season={game.themes[0].title} clip={clip} start={start:F1} end={game.Distance:F1} frames={frames} fps={fps} resolution={rt.width}x{rt.height}");
                }
                game.playing=false;game.recordingSide=0;
                Application.Quit();yield break;
            }
            if(!meadowOnly){
                var lakes=game.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Sky lake" || f.name=="Island pond").ToArray();
                foreach(var season in game.themes.Where(t=>t.Seasonal)){
                    var lake=lakes.Where(f=>{
                        var projected=layout.route.Project(f.transform.parent.position,0,layout.route.Length);
                        return layout.Theme(projected.s,out _,out _)==season && f.GetComponent<Renderer>().sharedMaterial==season.Water;
                    }).OrderByDescending(f=>f.name=="Sky lake").FirstOrDefault();
                    if(!lake)continue;
                    var b=lake.GetComponent<Renderer>().bounds;
                    var toward=layout.route.Project(b.center,0,layout.route.Length).position-b.center;toward.y=0;
                    var eye=b.center+(toward.normalized+Vector3.up*.87f)*Mathf.Max(9,b.size.magnitude*.92f);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(b.center-eye));Frame(season.title+"-shore");
                }
                if(Array.IndexOf(args,"-skySeasonPhotos")>=0){Application.Quit();yield break;}
            }
            if(meadowOnly){
                yield return MeadowTour(game,Frame);
                Application.Quit();yield break;
            }
            for(int i=0;i<4;i++){
                var a=new SkyLayout(i,817,game.themes,game.orderedSectionMetres);var b=new SkyLayout(i,13,game.themes,game.orderedSectionMetres);
                if(a.route.Hash!=b.route.Hash||a.zones.Any(z=>z.end-z.start<499.98f || z.end-z.start>800.02f)||a.route.HalfWidth!=12)throw new Exception("Route seed isolation");
            }
            var repeat=new SkyLayout(game.routeSeed,game.scenerySeed,game.themes,game.orderedSectionMetres);
            if(!layout.zones.Select(z=>(z.theme,z.end)).SequenceEqual(repeat.zones.Select(z=>(z.theme,z.end))))throw new Exception("Biome replay");
            var tiny=Instantiate(game.themes[1]);tiny.distance=new Vector2(8,12);tiny.weight=1000;
            var egg=new SkyLayout(9,817,new[]{game.themes[0],tiny});
            if(!egg.zones.Any(z=>z.theme==tiny&&z.end-z.start>=7.99f&&z.end-z.start<=12.01f))throw new Exception("Short biome");
            Destroy(tiny);
            var planted=game.GetComponentsInChildren<MeshFilter>()
                .Where(f=>f.name.StartsWith("Meadow tree ",StringComparison.Ordinal)).ToArray();
            int CrownCount(MeshFilter f) => f.sharedMesh.colors.Count(c=>c.g>c.r)/240;
            foreach(TreeHabit habit in Enum.GetValues(typeof(TreeHabit))){
                var entries=planted.Where(f=>f.name=="Meadow tree "+habit).OrderBy(CrownCount).ToArray();
                if(entries.Length==0)continue;
                for(int j=0;j<2;j++){
                    var f=j==0?entries[0]:entries[entries.Length-1];
                    int layer=f.gameObject.layer,mask=cam.cullingMask;
                    f.gameObject.layer=30;cam.cullingMask=1<<30;
                    var bounds=f.sharedMesh.bounds;
                    var center=f.transform.TransformPoint(bounds.center);
                    var eye=f.transform.TransformDirection(new Vector3(.38f,.09f,-1).normalized);
                    cam.transform.SetPositionAndRotation(center+eye*18,Quaternion.LookRotation(-eye));
                    cam.orthographic=true;
                    cam.orthographicSize=Mathf.Max(bounds.extents.y,bounds.extents.magnitude/cam.aspect)*f.transform.lossyScale.y*1.18f;
                    Frame("Tree-"+habit+"-"+j);
                    cam.orthographic=false;cam.cullingMask=mask;f.gameObject.layer=layer;
                }
            }
            var checkRoot=new GameObject("Tree seed verification");
            var treeMat=game.themes.First(t=>t.kingdom).kingdom.rock;
            Mesh CheckTree(int seed)=>MeadowTree.Plant(checkRoot.transform,Vector3.zero,1,0,TreeHabit.Oak,seed,treeMat)
                .GetComponent<MeshFilter>().sharedMesh;
            var firstTree=CheckTree(817);var repeatedTree=CheckTree(817);var otherTree=CheckTree(818);
            if(!firstTree.vertices.SequenceEqual(repeatedTree.vertices)||!firstTree.colors.SequenceEqual(repeatedTree.colors)
                ||firstTree.vertices.SequenceEqual(otherTree.vertices))throw new Exception("Procedural tree seed replay");
            checkRoot.SetActive(false);Destroy(checkRoot);
            Debug.Log($"SKY_TREES planted={planted.Length} coast={planted.Count(f=>f.transform.parent==game.transform.Find("Generated sky course"))} crowns={planted.Min(CrownCount)}..{planted.Max(CrownCount)} replay=passed");
            if(game.GetComponentsInChildren<Transform>().Any(t=>t.name=="Summit island"))
                throw new Exception("Unexpected summit island");
            var green=layout.zones.Where(z=>z.theme.kingdom).ToArray();
            int auditCount=0;MeadowIslands.Plan fallExample=null,iceExample=null;
            for(int seed=0;seed<12;seed++){
                var auditLayout=new SkyLayout(game.routeSeed,seed,game.themes,game.orderedSectionMetres);
                var field=new MeadowIslands(auditLayout,null,seed,null);field.PlanCourse();
                var repeatField=new MeadowIslands(auditLayout,null,seed,null);repeatField.PlanCourse();
                if(!field.plans.Any(p=>p.skyLake) || !field.plans.Select(p=>p.seed).SequenceEqual(repeatField.plans.Select(p=>p.seed)))
                    throw new Exception("Missing sky lake or unstable plan "+seed);
                for(int k=0;k<field.plans.Count;k++){
                    var p=field.plans[k];var other=repeatField.plans[k];
                    if(!p.rim.SequenceEqual(other.rim)||p.center!=other.center)throw new Exception("Island replay");
                    for(int m=0;m<k;m++){
                        var q=field.plans[m];var delta=p.center-q.center;delta.y=0;
                        if(delta.magnitude<p.radius+q.radius+1.99f)throw new Exception("Island clearance");
                    }
                    for(float station=0;station<auditLayout.route.Length;station+=3){
                        var delta=p.center-auditLayout.route.Sample(station).position;delta.y=0;
                        if(delta.magnitude<p.radius+MeadowIslands.TrackClearance-.01f)throw new Exception("Course encroachment");
                    }
                    bool Inside(Vector3 pos,Vector3[] polygon){
                        bool hit=false;
                        for(int j=0;j<polygon.Length;j++){
                            var a=polygon[j];var b=polygon[(j+1)%polygon.Length];
                            if((a.z>pos.z)!=(b.z>pos.z) && pos.x<(b.x-a.x)*(pos.z-a.z)/(b.z-a.z)+a.x)hit=!hit;
                        }
                        return hit;
                    }
                    foreach(var feature in p.features){
                        if(!Inside(feature.position,p.rim) || (p.shore!=null&&Inside(feature.position,p.shore)))throw new Exception("Wet or unsupported planting");
                        if(feature.footprint!=null && feature.footprint.Any(c=>!Inside(c,p.rim)))throw new Exception("Unsupported foundation");
                    }
                    for(int j=0;j<p.rim.Length;j++){
                        var a=p.rim[j]-p.hub;var b=p.rim[(j+1)%p.rim.Length]-p.hub;
                        if(a.x*b.z-a.z*b.x<=0)throw new Exception("Folded contour");
                        if(p.shore!=null && (p.shore[j]-p.hub).sqrMagnitude>=a.sqrMagnitude)throw new Exception("Unbounded basin");
                    }
                    if(p.spill>=0){
                        if(p.shore==null)throw new Exception("Dry outlet");
                        if(iceExample==null && p.biome.Frozen)iceExample=p;
                        if(fallExample==null && !p.biome.Frozen)fallExample=p;
                    }
                }
                auditCount+=field.plans.Count;
            }
            Debug.Log($"SKY_FIELD_AUDIT seeds=12 islands={auditCount}");
            int shot=0;
            foreach(var z in green){
                for(int j=0;j<48;j++){
                    game.Seek(Mathf.Lerp(z.start+2,z.end-2,j/47f));game.scenic=false;
                    yield return null; Frame("meadow-tour-"+(shot++).ToString("D4"));
                    if(j==20){game.scenic=true;yield return null;Frame("District-"+shot);game.scenic=false;}
                }
            }
            if(!game.GetComponentsInChildren<MeshFilter>().Any(f=>f.name=="Spring and falling water") && fallExample!=null){
                var example=new GameObject("Alternate seed water detail");
                example.transform.position=new Vector3(3000,0,0);
                var field=new MeadowIslands(layout,example.transform,fallExample.seed,(t,p,r)=>{});
                field.Make(fallExample);
                var fall=example.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Spring and falling water");
                var bounds=fall.GetComponent<Renderer>().bounds;
                bounds.Encapsulate(fall.transform.parent.Find("Meadow strata").GetComponent<Renderer>().bounds);
                var normal=fall.transform.parent.TransformDirection((fallExample.rim[fallExample.spill]-fallExample.hub).normalized);
                var eye=bounds.center+(normal+Vector3.up*.65f)*bounds.size.magnitude*.93f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(bounds.center-eye));
                Frame("Alternate outlet");example.SetActive(false);Destroy(example);
            }
            InspectShores(game);
            var daylight=RenderSettings.sun;
            Debug.Log($"SKY_WATER ponds={game.GetComponentsInChildren<MeshFilter>().Count(f=>f.name.Contains("pond"))} skyLakes={game.GetComponentsInChildren<MeshFilter>().Count(f=>f.name=="Sky lake")} falls={game.GetComponentsInChildren<MeshFilter>().Count(f=>f.name=="Spring and falling water")}");

            var subjects=game.GetComponentsInChildren<MeshFilter>();
            foreach(var season in game.themes.Where(t=>t.Seasonal)){
                var treeName="Meadow tree "+season.Tree(0,0);
                var haze=cam.GetComponent<SkyRouteHaze>();bool hazy=haze.enabled;haze.enabled=false;
                var island=planted.Where(t=>t.name==treeName && t.transform.parent.name.StartsWith("Meadow island "))
                    .Select(t=>t.transform.parent).Distinct().OrderBy(t=>Mathf.Abs(t.Find("Meadow strata").GetComponent<Renderer>().bounds.size.x-19)).First();
                var bounds=island.Find("Meadow strata").GetComponent<Renderer>().bounds;
                var toward=layout.route.Project(bounds.center,0,layout.route.Length).position-bounds.center;
                toward.y=0;toward.Normalize();
                var eye=bounds.center+(toward+Vector3.up*.37f)*bounds.size.magnitude*1.25f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(bounds.center-eye));Frame(season.title+"-strata");haze.enabled=hazy;
            }
            var ice=subjects.FirstOrDefault(f=>f.name=="Frozen cascade");
            GameObject extraIce=null;
            if(!ice && iceExample!=null){
                extraIce=new GameObject("Alternate winter outlet");extraIce.transform.position=Vector3.right*3000;
                new MeadowIslands(layout,extraIce.transform,iceExample.seed,(t,p,r)=>{}).Make(iceExample);
                ice=extraIce.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Frozen cascade");
            }
            if(ice){
                var b=ice.GetComponent<Renderer>().bounds;
                var lip=ice.transform.TransformPoint(ice.sharedMesh.vertices[0]);
                var dir=Vector3.ProjectOnPlane(b.center-lip,Vector3.up).normalized;
                var target=Vector3.Lerp(b.center,lip,.5f);
                var eye=target+(dir+Vector3.up*.58f)*Mathf.Max(12,b.size.magnitude)*1.45f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                Frame(extraIce?"Alternate-icefall":"Frozen-cascade");
                Debug.Log("SKY_ICEFALL source="+(extraIce?"alternate":"course"));
            }
            if(extraIce){extraIce.SetActive(false);Destroy(extraIce);}
            foreach(string name in new[]{"Roadside pond","Sky lake","Island pond","Spring and falling water"}){
                var subject=subjects.FirstOrDefault(f=>f.name==name);if(!subject)continue;
                var bounds=subject.GetComponent<Renderer>().bounds;
                float span=Mathf.Max(9,Mathf.Max(bounds.size.x,bounds.size.z));
                if(name=="Spring and falling water"){
                    var adjacentCliff=subject.transform.parent.Find("Meadow strata");
                    if(adjacentCliff)bounds.Encapsulate(adjacentCliff.GetComponent<Renderer>().bounds);
                    span=Mathf.Max(bounds.size.y,Mathf.Max(bounds.size.x,bounds.size.z));
                }
                var eye=bounds.center+new Vector3(.25f,.97f,-.83f)*span*1.28f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(bounds.center-eye));Frame(name);
            }
            var tree=planted.First(f=>f.transform.parent==game.transform.Find("Generated sky course"));
            var focus=tree.GetComponent<Renderer>().bounds.center;
            var shadowEye=focus+new Vector3(11,9,7);
            cam.transform.SetPositionAndRotation(shadowEye,Quaternion.LookRotation(focus-shadowEye));
            Frame("Shadow-on");var shadows=daylight.shadows;daylight.shadows=LightShadows.None;
            Frame("Shadow-off");daylight.shadows=shadows;
            var building=subjects.FirstOrDefault(f=>f.name.Contains("MillOfAlder")||f.name.Contains("CrownGate"));
            if(building){
                var bounds=building.GetComponent<Renderer>().bounds;
                float distance=Mathf.Max(8,bounds.size.magnitude*.9f);
                var eye=bounds.center+new Vector3(1,.81f,.54f)*distance;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(bounds.center-eye));Frame("Building-shadow");
            }
            game.overview=true;game.Seek(0);yield return null;Frame("overview");game.overview=false;
            foreach(var biome in game.themes){
                var zone=layout.zones.Where(z=>z.theme==biome).OrderByDescending(z=>z.end-z.start).First();
                game.Seek((zone.start+zone.end)*.5f);yield return null;Frame(biome.title);game.scenic=true;yield return null;Frame(biome.title+"-island");game.scenic=false;
            }
            game.Seek(0);yield return null;Frame("StartingGate");
            var cliff=layout.route.Sample(45);
            cam.transform.position=cliff.position+cliff.right*22-Vector3.up*13-cliff.tangent*10;
            cam.transform.rotation=Quaternion.LookRotation(cliff.position+cliff.right*11-Vector3.up*12-cam.transform.position);
            Frame("Rockwork");
            cam.transform.position=cliff.position+cliff.right*34-Vector3.up*42-cliff.tangent*33;
            cam.transform.rotation=Quaternion.LookRotation(cliff.position-Vector3.up*16-cam.transform.position);
            Frame("Keel");
            game.playing=true;game.speed=24;
            var sw=Stopwatch.StartNew();var ms=new double[200];cam.targetTexture=rt;
            // Force actual rendering in a hidden Player and wait for the GPU via a
            // one-pixel readback. This diagnostic includes synchronization overhead.
            cam.enabled=false;
            for(int i=0;i<ms.Length;i++){
                sw.Restart();yield return null;cam.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,1,1),0,0,false);RenderTexture.active=null;
                ms[i]=sw.Elapsed.TotalMilliseconds;
            }
            cam.enabled=true;
            cam.targetTexture=null;Array.Sort(ms);Debug.Log($"SKY_PLAYER_FRAME_MS median={ms[100]:F2} p95={ms[189]:F2} resolution={Screen.width}x{Screen.height}");
            Time.captureFramerate=20;
            var transition=layout.zones.First(z=>z.theme!=game.themes[0]);
            game.Seek(Mathf.Max(0,transition.start-75));game.speed=14;
            for(int i=0;i<180;i++){yield return null;Frame("tour-"+i.ToString("D4"));}
            game.cameraMode=1;game.speed=5;game.Seek(game.Distance);game.selected=3;
            bool loose=false,restored=false,regripped=false;
            for(int i=0;i<160;i++){
                if(i==20)game.Riders[3].ApplyImpact(game.Riders[3].transform.right*42,0);
                yield return null;
                if(i>=20){var rider=game.Riders[3];loose|=rider.Loose;restored|=rider.Restoring;regripped|=restored&&!rider.Loose;}
                Frame("rider-"+i.ToString("D4"));
            }
            Debug.Log($"SKY_REVIEW_DONE loose={loose} restoring={restored} regripped={regripped}");
            Application.Quit(loose&&restored&&regripped?0:3);
        }
    }
}
