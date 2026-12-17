using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace QHop.Sky
{
    internal static class CulturalCourseReview
    {
        internal static IEnumerator Capture(SkyDerby game,string folder){
            var layout=game.Layout;var route=layout.route;
            bool mixed=game.themes.Any(t=>t.Cultural);
            string zones=string.Join(", ",layout.zones.Select(z=>$"{z.theme.title}@{z.start*layout.MetresPerUnit:F0}-{z.end*layout.MetresPerUnit:F0}"));
            Debug.Log($"SKY_MIX {zones}");
            if(mixed){
                var middle=layout.zones.Skip(1).Take(layout.zones.Count-2).ToArray();
                if(layout.zones[0].theme.Seasonal || layout.zones.Last().theme.Seasonal ||
                    middle.Length<1 || middle.Length>3 || middle.Select(z=>z.theme).Distinct().Count()!=middle.Length ||
                    layout.zones[0].end<SkyLayout.OpeningMin-.1f || layout.zones[0].end>SkyLayout.OpeningMax+.1f ||
                    route.Length-layout.zones.Last().start<SkyLayout.OpeningMin-.1f || route.Length-layout.zones.Last().start>SkyLayout.OpeningMax+.1f)
                    throw new InvalidOperationException("Mixed course layout: "+zones);
                if(game.priority.Count>0 && !middle.All(z=>game.priority.Take(middle.Length).Contains(z.theme)))
                    throw new InvalidOperationException("Theme priority: "+zones);
            }
            Physics.SyncTransforms();
            var collider=game.GetComponentsInChildren<MeshCollider>().Single(c=>c.name=="Equestrian running surface");
            for(float s=0;s<=route.Length;s+=2){
                var f=route.Sample(s);
                foreach(float x in new[]{-11.8f,0f,11.8f})
                    if(!collider.Raycast(new Ray(f.position+x*f.right+Vector3.up*2,Vector3.down),out _,4))
                        throw new InvalidOperationException("Running surface gap at "+s);
            }
            game.Seek(route.Length);game.Seek(0);
            var all=game.GetComponentsInChildren<MeshRenderer>();var cam=game.view;
            float defaultFov=cam.fieldOfView;
            bool art=Array.IndexOf(Environment.GetCommandLineArgs(),"-skyArtReview")>=0;
            bool obstacleReview=Array.IndexOf(Environment.GetCommandLineArgs(),"-skyObstacleReview")>=0;
            bool hd=art || obstacleReview;
            var rt=RenderTexture.GetTemporary(hd?1920:1280,hd?1080:720,24);
            var pixels=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            void Shot(string name){
                var active=RenderTexture.active;var prior=cam.targetTexture;
                try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();
                    File.WriteAllBytes(Path.Combine(folder,name+".jpg"),pixels.EncodeToJPG(90));}
                finally{cam.targetTexture=prior;RenderTexture.active=active;}
            }
            try{
                if(obstacleReview){
                    yield return SkyObstacleReview.Capture(game,Shot);
                    yield break;
                }
                if(art){
                    foreach(var z in layout.zones){
                        for(int i=0;i<9;i++){
                            float s=Mathf.Lerp(z.start,z.end,(i+1)/10f);
                            game.Seek(s);
                            cam.fieldOfView=SkyCourseObserver.SideFov;
                            var pose=SkyCourseObserver.SidePose(route,s,i%3==2?78:SkyCourseObserver.SideRange,towerTip:game.Landscape.towerTip);
                            cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                            game.Landscape.Reveal(cam,0,true);
                            Shot($"{z.theme.title}-{z.start:F0}-sample-{i}");
                        }
                        yield return null;
                    }
                }
                foreach(var z in layout.zones.Where(z=>z.theme.Cultural)){
                    string id=z.theme.title;
                    string mark=z.theme.season==SkyBiome.Climate.Osaka?"Tsutenkaku":
                        z.theme.season==SkyBiome.Climate.Shrine?"Inari forest shrine":"Jade ridge pavilion";
                    var landmark=all.Single(r=>r.name==mark);
                    var tower=landmark.transform.position;
                    float station=route.Project(tower,0,route.Length).s;
                    var f=route.Sample(station);
                    int facing=Vector3.Dot(tower-f.position,f.right)>0?1:2;
                    void Pose(float s,int mode){
                        game.Seek(s);var pose=SkyCourseObserver.Pose(route,s,mode,game.Landscape.towerTip);
                        cam.fieldOfView=mode==SkyCourseObserver.Trackside?SkyCourseObserver.SideFov:defaultFov;
                        cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                        game.Landscape.Reveal(cam,0,true);
                    }
                    for(int mode=0;mode<3;mode++){
                        float s=station;
                        if(mode==0){
                            if(z.theme.season==SkyBiome.Climate.Shrine)s=z.start;
                            else{
                                float best=float.MaxValue;
                                for(float approach=station-180;approach<station-30;approach+=3){
                                    var p=SkyCourseObserver.Pose(route,approach,0);
                                    cam.transform.SetPositionAndRotation(p.position,p.rotation);
                                    var uv=cam.WorldToViewportPoint(landmark.bounds.center);
                                    if(uv.z<=0)continue;
                                    float cost=Mathf.Abs(uv.x-.5f)+2*Mathf.Abs(uv.y-.62f)+uv.z*.0006f;
                                    if(cost<best){best=cost;s=approach;}
                                }
                            }
                        }
                        Pose(s,mode);Shot(id+"-"+SkyCourseObserver.Views[mode]);
                    }
                    int tourMode=facing;
                    if(art){
                        foreach(int range in new[]{53,78}){
                            game.Seek(station);
                            var side=SkyCourseObserver.SidePose(route,station,range,towerTip:game.Landscape.towerTip);
                            cam.transform.SetPositionAndRotation(side.position,side.rotation);
                            game.Landscape.Reveal(cam,0,true);
                            Shot($"{id}-bank-{range}");
                        }
                        // Each island's local -X axis faces the course.
                        game.Seek(station);
                        cam.fieldOfView=defaultFov;
                        var t=landmark.transform.parent.parent;
                        var eye=t.TransformPoint(new Vector3(-59,25,-31));
                        var aim=t.TransformPoint(new Vector3(0,z.theme.season==SkyBiome.Climate.Osaka?19:12,0));
                        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                        game.Landscape.Reveal(cam,0,true);
                        Shot(id+"-detail");
                        if(z.theme.season==SkyBiome.Climate.Osaka){
                            // Fixed district-space cameras keep the same framing across tower revisions.
                            var district=landmark.transform.parent;
                            var focus=district.TransformPoint(new Vector3(0,16.5f,8.3f));
                            cam.fieldOfView=42;
                            foreach(int angle in new[]{0,36}){
                                var origin=focus+district.TransformVector(Quaternion.Euler(0,angle,0)*new Vector3(0,2.5f,-42));
                                cam.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(focus-origin));
                                game.Landscape.Reveal(cam,0,true);
                                Shot($"{id}-tower-{angle}");
                            }
                            cam.fieldOfView=defaultFov;
                        }
                        continue;
                    }
                    float center=tourMode==0?(z.start+z.end)*.5f:station;
                    for(int i=0;i<48;i++){Pose(center-48+i*2,tourMode);Shot($"{id}-tour-{i:D3}");if(i%8==0)yield return null;}
                    game.Seek(0);game.Seek(station);
                    if(landmark.transform.position!=tower)throw new InvalidOperationException("Landmark moved");
                }
                cam.fieldOfView=defaultFov;
                game.overview=true;game.Seek(route.Length*.5f);Shot("overview");game.overview=false;
                QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
                var frames=new float[120];
                var clock=System.Diagnostics.Stopwatch.StartNew();
                cam.enabled=false;cam.targetTexture=rt;
                for(int i=-20;i<frames.Length;i++){
                    game.Seek(route.Length*(i+20)/(frames.Length+20));clock.Restart();yield return null;
                    cam.Render();RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,1,1),0,0,false);RenderTexture.active=null;
                    if(i>=0)frames[i]=(float)clock.Elapsed.TotalMilliseconds;
                }
                Array.Sort(frames);
                Debug.Log($"SKY_MIX_REVIEW_OK metres={layout.CourseMetres:F1} units={route.Length:F1} medianMs={frames[60]:F1} p95Ms={frames[113]:F1}");
            }finally{cam.enabled=true;cam.targetTexture=null;UnityEngine.Object.Destroy(pixels);RenderTexture.ReleaseTemporary(rt);}
        }
    }
}
