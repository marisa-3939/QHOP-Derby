#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace QHop.Sky
{
    public static class WaterForestReview
    {
        const string Output="Logs/WaterForest";
        public static void Run(){
            Directory.CreateDirectory(Output);
            foreach(string sceneName in new[]{"SeasonRelayTest","SkyIslandDerby"}){
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/"+sceneName+".unity");
                var game=scene.GetRootGameObjects().Select(o=>o.GetComponent<SkyDerby>()).First(g=>g);
                game.priority.AddRange(game.themes.Where(t=>t.Frozen || t.season==SkyBiome.Climate.Autumn));
                try{
                    game.OpenObservation();
                    var field=new MeadowIslands(game.Layout,null,game.scenerySeed,null);
                    field.PlanCourse();
                    foreach(var p in field.plans){
                        if(p.forest && (p.HasBuilding || TreeCount(p)<6))throw new Exception("Invalid forest");
                        CheckBuildingClearance(p);
                    }
                    foreach(var theme in game.Layout.zones.Select(z=>z.theme).Distinct())
                        if(!field.plans.Any(p=>p.biome==theme && p.forest))throw new Exception("No forest in "+theme.name);
                    var falls=game.GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="Spring and falling water" || m.name=="Frozen cascade").ToArray();
                    if(falls.Length==0)throw new Exception("Missing cascade");
                    foreach(var m in falls)InspectVolume(m);
                    var forest=field.plans.Where(p=>p.forest).ToArray();
                    var built=field.plans.Where(p=>p.HasBuilding).ToArray();
                    if(!built.Any(p=>p.size.x>=10 && p.features.Count(f=>f.tree>=0 && f.tree!=(int)TreeHabit.Pear && f.tree!=(int)TreeHabit.Apple)>=2))
                        throw new Exception("No tall grove outside a building clearing in "+sceneName);
                    Debug.Log($"FOREST_OK {sceneName} groves={forest.Length} trees={forest.Sum(TreeCount)} buildings={built.Length} treesOnBuilt={built.Sum(TreeCount)} falls={falls.Length} tris={falls.Min(m=>m.sharedMesh.vertexCount/3)}..{falls.Max(m=>m.sharedMesh.vertexCount/3)}");
                    SkyPreviewProbe.InspectShores(game);
                    if(sceneName=="SeasonRelayTest"){
                        var autumn=game.themes.First(t=>t.season==SkyBiome.Climate.Autumn);
                        CheckTerraces(autumn);
                        if(!Capture(game,field,falls,autumn))throw new Exception("No visible water cascade");
                        var winter=game.themes.First(t=>t.Frozen);
                        // A short winter district can legitimately roll no spillway.
                        // Use the same mixed course and vary only its dressing for the ice photo.
                        int originalSeed=game.scenerySeed;
                        try{
                            for(int attempt=0;!Capture(game,field,falls,winter);attempt++){
                                if(attempt==8)throw new Exception("No visible icefall in the sampled mixed layouts");
                                game.priority.Clear();game.priority.Add(winter);
                                game.scenerySeed=originalSeed+attempt+1;
                                game.OpenObservation();
                                field=new MeadowIslands(game.Layout,null,game.scenerySeed,null);field.PlanCourse();
                                falls=game.GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="Frozen cascade").ToArray();
                            }
                        }finally{game.scenerySeed=originalSeed;}
                    }
                }finally{game.CloseObservation();}
            }
        }

        static int TreeCount(MeadowIslands.Plan p)=>p.features.Count(f=>f.tree>=0);
        internal static void CheckBuildingClearance(MeadowIslands.Plan p){
            foreach(var building in p.features.Where(f=>p.biome.IsBuilding(f.model)))
                foreach(var tree in p.features.Where(f=>f.tree>=0)){
                    if(building.WithinBuildingSetback(tree.position,(TreeHabit)tree.tree,tree.size))
                        throw new Exception("Tree inside building clearing on island "+p.seed);
                }
        }
        static void InspectVolume(MeshFilter m){
            var mesh=m.sharedMesh;var v=mesh.vertices;
            var ids=new Dictionary<Vector3,int>();var edges=new Dictionary<(int,int),int>();
            int Id(Vector3 p){if(!ids.TryGetValue(p,out int id))ids.Add(p,id=ids.Count);return id;}
            var colors=mesh.colors;
            if(colors.Length!=v.Length)throw new Exception("Missing cascade vertex colors");
            foreach(int t in Enumerable.Range(0,v.Length/3)){
                if(colors[t*3]!=colors[t*3+1] || colors[t*3]!=colors[t*3+2])throw new Exception("Unexpected cascade vertex gradient");
                for(int j=0;j<3;j++){
                    int x=Id(v[t*3+j]),y=Id(v[t*3+(j+1)%3]);
                    var e=(Math.Min(x,y),Math.Max(x,y));edges.TryGetValue(e,out int count);edges[e]=count+1;
                }
            }
            if(edges.Any(e=>e.Key.Item1==e.Key.Item2 || e.Value!=2))throw new Exception("Open waterfall shell");
            if(mesh.uv.Length!=v.Length)throw new Exception("Missing longitudinal facet coordinates");
            var cloud=m.transform.Find("Waterfall cloud");
            if(!cloud || !cloud.GetComponentInChildren<Renderer>())throw new Exception("Missing toe cloud");
            CheckBedClearance(m,v,cloud);

        }

        // Independent vertical intersection test on the finished renderer
        // meshes. Include face centers so a ledge between streamlines is tested.
        static void CheckBedClearance(MeshFilter fall,Vector3[] stream,Transform cloud){
            var origin=stream[0];var side=(stream[1]-origin).normalized;
            var forward=Vector3.Cross(Vector3.up,side);
            if(Vector3.Dot(cloud.localPosition-origin,forward)<0)forward=-forward;
            var samples=new HashSet<Vector3>(stream);
            for(int i=0;i<stream.Length;i+=3)samples.Add((stream[i]+stream[i+1]+stream[i+2])/3f);
            samples.RemoveWhere(p=>Vector3.Dot(p-origin,forward)<.17f);
            var bounds=fall.sharedMesh.bounds;bounds.Expand(.1f);
            var terrain=new HashSet<string>{"Meadow strata","Cut stone and grass","Graded meadow and bank","Roadside meadow","Island shelf","Meadow rock outcrops"};
            foreach(Transform child in fall.transform.parent){
                if(!terrain.Contains(child.name))continue;
                var mesh=child.GetComponent<MeshFilter>().sharedMesh;
                if(!mesh.bounds.Intersects(bounds))continue;
                var verts=mesh.vertices;
                for(int t=0;t<verts.Length;t+=3){
                    var a=verts[t];var b=verts[t+1];var c=verts[t+2];
                    var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                    if(hi.x<bounds.min.x || lo.x>bounds.max.x || hi.z<bounds.min.z || lo.z>bounds.max.z || hi.y<bounds.min.y)continue;
                    b-=a;c-=a;float det=b.x*c.z-b.z*c.x;if(Mathf.Abs(det)<.00001f)continue;
                    foreach(var pt in samples){
                        if(pt.x<lo.x || pt.x>hi.x || pt.z<lo.z || pt.z>hi.z || pt.y>=hi.y)continue;
                        float x=pt.x-a.x,z=pt.z-a.z,u=(x*c.z-z*c.x)/det,w=(b.x*z-b.z*x)/det;
                        if(u>=0 && w>=0 && u+w<=1 && pt.y<a.y+u*b.y+w*c.y-.035f)
                            throw new Exception($"Cascade submerged in {child.name}, {pt}, outlet {origin}");
                    }
                }
            }
        }

        static void CheckTerraces(SkyBiome autumn){
            var bed=new SkyMesh();
            void Terrace(float left,float right,float end,float y){
                bed.Quad(new Vector3(left,y,-1),new Vector3(right,y,-1),new Vector3(right,y,end),new Vector3(left,y,end),Color.white);
            }
            Terrace(-2,2,.95f,0);Terrace(-2,0,3.58f,-1.70f);Terrace(0,2,5f,-1.70f);
            var root=new GameObject("Two terrace spill test");
            try{
                SkyWaterfall.Build(autumn,root.transform,new Vector3(-2,0,0),new Vector3(2,0,0),Vector3.forward,8,new System.Random(42),bed);
                var v=root.GetComponentInChildren<MeshFilter>().sharedMesh.vertices;
                float Bottom(float x,float z){
                    float min=float.PositiveInfinity;
                    for(int i=0;i<v.Length;i+=3){
                        var a=v[i];var b=v[i+1]-a;var c=v[i+2]-a;
                        float det=b.x*c.z-c.x*b.z;if(Mathf.Abs(det)<.000001f)continue;
                        float u=((x-a.x)*c.z-(z-a.z)*c.x)/det,w=((z-a.z)*b.x-(x-a.x)*b.z)/det;
                        if(u>=-.0001f && w>=-.0001f && u+w<=1.0001f)min=Mathf.Min(min,a.y+u*b.y+w*c.y);
                    }
                    if(!float.IsFinite(min))throw new Exception("Interrupted stream");return min;
                }
                for(float x=-1.85f;x<1.9f;x+=.23f){
                    for(float z=.35f;z<5.3f;z+=.09f){
                        float bedY=z<.95f?0:z<(x<0?3.58f:5f)?-1.7f:-100;
                        if(Bottom(x,z)<bedY-.075f)throw new Exception("Water cuts the two-terrace bed");
                    }
                }
                float airborne=Bottom(-1,1.65f),landed=Bottom(1,3.45f);
                if(airborne<-.85f || Mathf.Abs(landed+1.70f)>.12f || Bottom(-1,4.85f)>Bottom(1,4.85f)-.25f)
                    throw new Exception($"Expected two separate drops, got {airborne} {landed}");
                using(var file=new StreamWriter(Path.Combine(Output,"terrace-profile.csv"))){
                    file.WriteLine("distance,left,right");
                    for(int i=1;i<=118;i++){
                        float z=i*.05f;
                        file.WriteLine(FormattableString.Invariant($"{z},{Bottom(-1,z)},{Bottom(1,z)}"));
                    }
                }
                Debug.Log($"FOREST_OK stepped outlet airborne={airborne:F2} landed={landed:F2} split={Bottom(1,4.85f)-Bottom(-1,4.85f):F2}");
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        static bool Capture(SkyDerby game,MeadowIslands plan,MeshFilter[] falls,SkyBiome theme){
            if(theme.Frozen && !falls.Any(f=>f.name=="Frozen cascade"))return false;
            var cam=game.Observer.Spectator;
            var root=game.transform.Find("Generated sky course");
            // Use the course observer for both fixed-camera seasonal views.
            var rt=RenderTexture.GetTemporary(1920,1080,24);
            var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            var active=RenderTexture.active;
            void Frame(string file){
                cam.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(Output,file+".jpg"),image.EncodeToJPG(94));
            }
            void Lens(Vector3 target,Vector3 offset){
                cam.transform.SetPositionAndRotation(target+offset,Quaternion.LookRotation(-offset));
            }
            try{
                cam.targetTexture=rt;
                if(!theme.Frozen){
                    var forest=plan.plans.Where(p=>p.forest && p.biome==theme).OrderByDescending(TreeCount).First();
                    var island=root.Find("Meadow island "+forest.seed);
                    var heading=Vector3.ProjectOnPlane(game.Layout.route.Sample(forest.station).position-island.position,Vector3.up).normalized;
                    Lens(island.position+Vector3.up, (heading+Vector3.up*.80f)*forest.radius*2.05f);
                    Frame("forest");
                    var giants=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Meadow tree GiantMaple")
                        .OrderByDescending(r=>r.bounds.size.y).ToArray();
                    if(giants.Length==0)throw new Exception("Missing giant maple on autumn course");
                    Debug.Log($"FOREST_OK giant maples={giants.Length} tallest={giants[0].bounds.size.y:F1}m");
                    for(int i=0;i<Mathf.Min(4,giants.Length);i++){
                        var tree=giants[i];var t=tree.transform;
                        var dir=Vector3.ProjectOnPlane(t.position-t.parent.position,Vector3.up).normalized;
                        Lens(tree.bounds.center,(dir+Vector3.up*.13f)*tree.bounds.size.y*1.50f);
                        Frame("giant-maple-"+i);
                    }
                    var bushes=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("AutumnBerryBush"))
                        .OrderByDescending(r=>r.bounds.size.y).Take(4).ToArray();
                    if(bushes.Length==0 || !bushes[0].sharedMaterials.Any(m=>m.name=="PlumFruit"))throw new Exception("Missing autumn berry material");
                    for(int i=0;i<bushes.Length;i++){
                        var bush=bushes[i];
                        var dir=Vector3.ProjectOnPlane(bush.transform.position-bush.transform.parent.position,Vector3.up).normalized;
                        Lens(bush.bounds.center,(dir+Vector3.up*.39f)*bush.bounds.size.magnitude);
                        Frame("purple-berries-"+i);
                    }
                }
                // Rank actual views by the visible silhouette of this particular fall. Neighboring cliffs can
                // occlude a plausible geometric camera pose on the complete course.
                var thumb=RenderTexture.GetTemporary(320,180,24);
                var pixels=new Texture2D(320,180,TextureFormat.RGB24,false);
                var pose=new Pose();int best=0;
                Color32[] Sample(){
                    cam.Render();RenderTexture.active=thumb;
                    pixels.ReadPixels(new Rect(0,0,320,180),0,0);pixels.Apply();return pixels.GetPixels32();
                }
                try{
                    cam.targetTexture=thumb;
                    foreach(var fall in falls){
                        if((fall.name=="Frozen cascade")!=theme.Frozen)continue;
                        var cloud=fall.transform.Find("Waterfall cloud");var toe=cloud.position;
                        var top=fall.sharedMesh.bounds.max.y;
                        var lip=fall.sharedMesh.vertices.Where(p=>p.y>=top-.001f).ToArray();
                        var localRim=(lip.OrderBy(p=>Vector3.Dot(p,cloud.localRotation*Vector3.right)).First()
                            +lip.OrderBy(p=>Vector3.Dot(p,cloud.localRotation*Vector3.right)).Last())*.5f;
                        var rim=fall.transform.TransformPoint(localRim);
                        var dir=Vector3.ProjectOnPlane(toe-rim,Vector3.up).normalized;
                        var target=Vector3.Lerp(rim,toe,.49f);
                        foreach(float yaw in new[]{-34f,29f,47f,-52f}){
                            Lens(target,(Quaternion.AngleAxis(yaw,Vector3.up)*dir+Vector3.up*.25f)*(rim.y-toe.y)*1.26f);
                            var renderer=fall.GetComponent<MeshRenderer>();
                            var before=Sample();Color32[] after;
                            renderer.enabled=false;
                            try{after=Sample();}finally{renderer.enabled=true;}
                            int score=0,rows=0;
                            for(int y=18;y<163;y++){
                                int n=0;
                                for(int x=105;x<215;x++){
                                    int k=y*320+x;var a=before[k];var b=after[k];
                                    if(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>20)n++;
                                }
                                score+=n;if(n>=2)rows++;
                            }
                            if(rows>=65 && score>best){
                                best=score;pose=new Pose(cam.transform.position,cam.transform.rotation);
                            }
                        }
                    }
                }finally{
                    cam.targetTexture=rt;RenderTexture.active=active;
                    RenderTexture.ReleaseTemporary(thumb);UnityEngine.Object.DestroyImmediate(pixels);
                }
                if(best==0)return false;
                cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                Frame(theme.Frozen?"static-icefall":"static-waterfall");
                return true;
            }finally{
                cam.targetTexture=null;RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
#endif
