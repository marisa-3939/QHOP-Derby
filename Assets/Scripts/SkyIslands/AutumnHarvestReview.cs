#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace QHop.Sky
{
    public static class AutumnHarvestReview
    {
        public static void Run(){
            int farms=0,neighbours=0,ponds=0;
            foreach(string sceneName in new[]{"SeasonRelayTest","SkyIslandDerby"}){
                var scene=EditorSceneManager.OpenScene("Assets/Scenes/"+sceneName+".unity");
                var game=scene.GetRootGameObjects().Select(t=>t.GetComponent<SkyDerby>()).First(g=>g);
                game.priority.Add(game.themes.First(t=>t.season==SkyBiome.Climate.Autumn));
                for(int i=0;i<8;i++){
                    int seed=817+i;
                    var layout=new SkyLayout(game.routeSeed+i,seed,game.themes,game.orderedSectionMetres,game.priority);
                    if(!layout.zones.Any(z=>z.theme.season==SkyBiome.Climate.Autumn))throw new Exception("Missing ranked autumn district");
                    var field=new MeadowIslands(layout,null,seed,null);field.PlanCourse();
                    int found=0;
                    foreach(var island in field.plans){
                        foreach(var site in island.features.Where(f=>f.wheat!=null)){
                            if(!island.biome.autumnMill || !island.features.Any(f=>f.model==island.biome.autumnMill) ||
                               !site.print.Fits(site.position,island.original))throw new Exception("Unpaired wheat");
                            if(island.shore!=null)ponds++;else if(field.LakeNextDoor(island))neighbours++;else throw new Exception("Dry farm");
                            found++;
                        }
                    }
                    if(found==0)throw new Exception("Missing fields for seed "+seed);
                    farms+=found;
                    if(i==0)Debug.Log("HARVEST_COURSE "+sceneName+" "+string.Join(", ",layout.zones.Select(z=>z.theme.title+" "+(z.end-z.start).ToString("F1"))));
                }
                try{
                    game.OpenObservation();
                    if(sceneName=="SeasonRelayTest")Capture(game);
                    else if(!game.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name.StartsWith("Wheat ")))throw new Exception("Mixed course has no wheat geometry");
                }
                finally{game.CloseObservation();}
            }
            Debug.Log($"HARVEST_OK layouts=16 fields={farms} ownPonds={ponds} nearbyLakes={neighbours}");
        }
        static void Capture(SkyDerby game){
            var camera=game.Observer.Spectator;
            var haze=camera.GetComponent<SkyRouteHaze>();haze.enabled=false;
            var rt=RenderTexture.GetTemporary(1920,1080,24);
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var active=RenderTexture.active;
            Directory.CreateDirectory("Logs/Harvest");
            void Shot(string name,Vector3 target,Vector3 offset){
                camera.transform.SetPositionAndRotation(target+offset,Quaternion.LookRotation(-offset));
                camera.Render();camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
                File.WriteAllBytes("Logs/Harvest/"+name+".jpg",tex.EncodeToJPG(95));
            }
            try{
                camera.targetTexture=rt;
                var plan=new MeadowIslands(game.Layout,null,game.scenerySeed,null);plan.PlanCourse();
                var parent=game.transform.Find("Generated sky course");
                var plots=parent.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.StartsWith("Wheat ")).ToArray();
                Debug.Log("HARVEST_PLOTS "+string.Join(", ",plots.Select(w=>w.name)));
                int id=0;
                foreach(var plot in plots){
                    var root=plot.transform.parent;var mill=root.GetComponentsInChildren<Transform>().First(t=>t.name.StartsWith("MillOfAlder"));
                    var bounds=plot.bounds;foreach(var r in mill.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);
                    var toward=Vector3.ProjectOnPlane(plot.bounds.center-mill.position,Vector3.up).normalized;
                    if(id<6){
                        Shot("farm-"+id,bounds.center,(Quaternion.Euler(0,27,0)*toward+Vector3.up*.65f)*Mathf.Max(8,bounds.size.magnitude*.82f));
                        Shot("grain-"+id,plot.bounds.center,(toward+Vector3.up*.72f)*plot.bounds.size.magnitude*.86f);
                    }
                    id++;
                }
                var apples=parent.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name=="Meadow tree Apple" && r.transform.parent!=parent)
                    .OrderByDescending(r=>r.transform.localPosition.magnitude).Take(4).ToArray();
                for(int i=0;i<apples.Length;i++){
                    var apple=apples[i];
                    var outwards=Vector3.ProjectOnPlane(apple.transform.position-apple.transform.parent.position,Vector3.up).normalized;
                    Shot("apple-"+i,apple.bounds.center,(outwards+Vector3.up*.12f)*apple.bounds.size.magnitude*.86f);
                }
                var bushes=plan.plans.SelectMany(p=>p.features.Where(f=>f.cover?.kind==MeadowCover.DryShrub).Select(f=>(p,f)))
                           .Where(x=>x.p.size.x>6 && x.p.shore==null).OrderByDescending(x=>x.f.position.magnitude/x.p.radius);
                var bush=bushes.First();var island=parent.Find("Meadow island "+bush.p.seed);
                var turf=island.Find("Graded meadow and bank").GetComponent<MeshFilter>().sharedMesh;
                var pts=turf.vertices;
                // Planted vertices are appended, translated, without changing orientation.
                var recipe=bush.f.cover.mesh.Points;
                Vector3 foot=default;bool located=false;
                for(int i=0;i<pts.Length-2;i+=3){
                    var delta=pts[i]-recipe[0];
                    if(Mathf.Abs(delta.x-bush.f.position.x)>.001f || Mathf.Abs(delta.z-bush.f.position.z)>.001f ||
                       (pts[i+1]-delta-recipe[1]).sqrMagnitude>.00001f)continue;
                    foot=delta;located=true;break;
                }
                if(!located)throw new Exception("Dry shrub missing from mesh");
                var aim=island.TransformPoint(foot+Vector3.up*.55f);
                var side=island.TransformDirection(bush.f.position.normalized);
                Shot("brush",aim,(side+Vector3.up*.32f)*3.9f);
                var sample=new SkyMesh();
                sample.Plant(new MeadowUnderstory(MeadowCover.RoundShrub,1,817).mesh,new Vector3(-1.65f,0,0));
                sample.Plant(new MeadowUnderstory(MeadowCover.DryShrub,1,817).mesh,new Vector3(1.65f,0,0));
                var panel=SkyMesh.Paint("bcac87");sample.Quad(new Vector3(-12,-.035f,-12),new Vector3(-12,-.035f,12),
                    new Vector3(12,-.035f,12),new Vector3(12,-.035f,-12),panel);
                var swatch=sample.Build("Shrub specimens",parent,game.themes[0].Rock);
                swatch.transform.position=Vector3.up*230;
                Shot("shrub-specimens",swatch.transform.position+Vector3.up*.63f,new Vector3(.05f,1.5f,-4.5f));
            }finally{camera.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
#endif
