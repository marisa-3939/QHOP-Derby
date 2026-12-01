#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace QHop.Sky
{
    public static class SnowMountainReview
    {
        const string Folder="Logs/SnowMountain";
        public static void Run(){
            Directory.CreateDirectory(Folder);
            foreach(var name in new[]{"SeasonRelayTest","SkyIslandDerby"}){
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/"+name+".unity");
                var game=scene.GetRootGameObjects().Select(g=>g.GetComponent<SkyDerby>()).First(g=>g);
                game.priority.Add(game.themes.First(t=>t.Frozen));
                try{
                    game.OpenObservation();
                    for(int i=0;i<4;i++){
                        int seed=game.scenerySeed+i;
                        var field=new MeadowIslands(game.Layout,null,seed,null);
                        field.PlanCourse();
                        int count=game.Layout.zones.Count(z=>z.theme.Frozen || z.theme.Cultural);
                        if(field.plans.Count(p=>p.giant)!=count || field.plans.Take(count).Any(p=>!p.giant))
                            throw new Exception("Giant count or reservation order");
                        foreach(var zone in game.Layout.zones.Where(z=>z.theme.Frozen)){
                            var p=field.plans.Single(x=>x.giant && x.biome==zone.theme && x.station>=zone.start && x.station<zone.end);
                            float t=(p.station-zone.start)/(zone.end-zone.start);
                            if(t<.449f || t>.551f || Mathf.Abs(game.Layout.route.Project(p.center,0,game.Layout.route.Length).lateral)<p.radius+60)
                                throw new Exception("Mountain outside middle or too close to course");
                            if(field.plans.Any(q=>q!=p && Vector2.Distance(new Vector2(q.center.x,q.center.z),new Vector2(p.center.x,p.center.z))<p.radius+q.radius+1.98f))
                                throw new Exception("Mountain overlaps another island");
                            if(i==0){
                                var root=game.transform.Find("Generated sky course/Meadow island "+p.seed);
                                var mesh=root.Find("Alpine snow and exposed rock").GetComponent<MeshFilter>().sharedMesh;
                                float h=mesh.bounds.max.y;
                                var trees=root.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Meadow tree Fir").ToArray();
                                int baseTrees=trees.Count(f=>f.transform.localPosition.y<h*.20f);
                                int midTrees=trees.Count(f=>f.transform.localPosition.y>=h*.20f);
                                if(midTrees==0 || baseTrees<=midTrees || trees.Max(f=>f.transform.localPosition.y)>h*.68f)
                                    throw new Exception("Tree altitude distribution");
                                Debug.Log($"SNOW_MOUNTAIN {name} station={p.station:F0} offset={Vector3.Distance(game.Layout.route.Sample(p.station).position,p.center):F0} radius={p.radius:F0} peak={h:F1} baseTrees={baseTrees} midTrees={midTrees}");
                                CheckHaze(game,p);
                                if(name=="SeasonRelayTest")Photos(game,p,root,h);
                            }
                        }
                        for(int j=1;j<game.Layout.zones.Count;j++){
                            var left=game.Layout.zones[j-1];var right=game.Layout.zones[j];
                            if(left.theme.season==right.theme.season)continue;
                            int l=field.plans.Count(p=>p.station>=right.start-45 && p.station<right.start && p.biome==right.theme);
                            int r=field.plans.Count(p=>p.station>=right.start && p.station<=right.start+45 && p.biome==left.theme);
                            if(l<1 || l>2 || r<1 || r>2)throw new Exception($"Transition at {right.start} has {l}/{r}");
                            Debug.Log($"SNOW_BLEND {name} seed={seed} boundary={right.start:F0} incoming={l}/{r}");
                        }
                    }
                }finally{game.CloseObservation();}
            }
        }
        static void CheckHaze(SkyDerby game,MeadowIslands.Plan p){
            var material=new Material(Shader.Find("QHop/Route Haze"));
            try{
                if(!game.Observer.Spectator.GetComponent<SkyRouteHaze>().Bind(material))throw new Exception("Missing spectator haze");
                var tex=(Texture2D)material.GetTexture("_RouteDistance");var uv=material.GetVector("_RouteUV");
                var read=UnityEngine.Rendering.AsyncGPUReadback.Request(tex,0);read.WaitForCompletion();
                if(read.hasError)throw new Exception("Cannot sample the haze mask");
                var bytes=read.GetData<byte>();
                int Mask(Vector3 pos){
                    int x=Mathf.Clamp((int)((pos.x-uv.x)*uv.z*tex.width),0,tex.width-1);
                    int z=Mathf.Clamp((int)((pos.z-uv.y)*uv.w*tex.height),0,tex.height-1);
                    return bytes[(z*tex.width+x)*2+1];
                }
                var road=game.Layout.route.Sample(p.station).position;
                var near=p.center+(road-p.center).normalized*p.radius*1.5f;
                if(Mask(p.center)!=255 || Mask(near)<=0 || Mask(near)>=255 || Mask(2*road-p.center)!=0)
                    throw new Exception("Haze does not fade locally on the mountain side");
                Debug.Log($"SNOW_HAZE mask peak={Mask(p.center)} approach={Mask(near)} opposite={Mask(2*road-p.center)}");
            }finally{UnityEngine.Object.DestroyImmediate(material);}
        }
        static void Photos(SkyDerby game,MeadowIslands.Plan p,Transform island,float h){
            var cam=game.Observer.Spectator;
            var rt=RenderTexture.GetTemporary(1920,1080,24);var old=RenderTexture.active;
            var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            void Frame(string label,Vector3 eye,Vector3 aim){
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));cam.Render();cam.Render();
                RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
                File.WriteAllBytes(Folder+"/"+label+".jpg",tex.EncodeToJPG(95));
            }
            try{
                cam.targetTexture=rt;game.Observer.Seek(p.station);
                var road=game.Layout.route.Sample(p.station);
                var side=Vector3.ProjectOnPlane(road.position-island.position,Vector3.up).normalized;
                var aim=island.position+Vector3.up*h*.23f;
                Frame("track",road.position+side*13+Vector3.up*9-road.tangent*16,aim);
                Frame("mountain",aim+Quaternion.Euler(0,35,0)*side*p.radius*2.65f+Vector3.up*p.radius*.72f,aim);
                for(int i=1;i<game.Layout.zones.Count;i++){
                    var z=game.Layout.zones[i];game.Observer.Seek(z.start);
                    var f=game.Layout.route.Sample(z.start);
                    Frame("boundary-"+i,f.position-f.tangent*46+f.right*25+Vector3.up*30,f.position+f.tangent*12);
                }
            }finally{cam.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
#endif
