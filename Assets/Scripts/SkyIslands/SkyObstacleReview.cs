using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace QHop.Sky
{
    // Opt-in checks and native screenshots in the development preview player.
    internal static class SkyObstacleReview
    {
        // Exercise the regular, rider-free observer and the same commands as the HUD.
        internal static IEnumerator CheckTour(SkyDerby game)
        {
            bool ok=false;
            try{
                if(game.Observer==null)throw new Exception("Use the course preview for the obstacle tour");
                var list=game.Landscape.Obstacles.items;
                var route=game.Layout.route.Hash;
                bool dropped=false,raised=false;
                foreach(var h in list){
                    game.NextObstacle();
                    if(game.playing || Mathf.Abs(h.station-game.Distance)>6f)throw new Exception("Skipped "+h.Name);
                    if(h.Dynamic!=game.Observer.CanReplay)throw new Exception("Wrong replay availability at "+h.Name);
                    if(!h.Dynamic || (h.High?dropped:raised))continue;
                    var mesh=h.Frame.Find(h.Name+" model");
                    if(h.High?h.Block.enabled:mesh.localPosition.y>-.2f)throw new Exception("Missing wind-up "+h.Name);
                    yield return new WaitForSecondsRealtime(3.75f);
                    if(h.High?!h.Block.enabled:Mathf.Abs(mesh.localPosition.y)>.01f)throw new Exception("Unfinished "+h.Name);
                    float at=game.Distance;
                    game.Observer.ReplayObstacle();
                    if(h.High?h.Block.enabled:mesh.localPosition.y>-.2f)throw new Exception("Replay failed to rewind "+h.Name);
                    if(!game.Observer.TickObstacle(4f) || game.Observer.TickObstacle(.01f) || game.Distance!=at)
                        throw new Exception("Replay moved or did not stop at "+h.Name);
                    if(h.High)dropped=true;else raised=true;
                }
                game.NextObstacle();
                if(Mathf.Abs(game.Distance-list[0].station)>6f)throw new Exception("The tour did not wrap");
                for(int i=list.Count-1;i>=0;i--){
                    game.NextObstacle(true);
                    if(Mathf.Abs(game.Distance-list[i].station)>6f)throw new Exception("Reverse tour skipped "+list[i].Name);
                }
                game.Observer.SetMode(1);
                float saved=game.Distance;
                for(int i=0;i<2;i++){
                    game.ToggleObstacles();
                    yield return null;
                    if(route!=game.Layout.route.Hash || game.Distance!=saved || game.Observer.Mode!=1 ||
                       game.Landscape.Obstacles.items.Count!=(i==0?0:list.Count))
                        throw new Exception("Obstacle switch changed the course or station");
                }
                Debug.Log($"SKY_OBSTACLE_TOUR_OK stops={list.Count} topple={dropped} lift={raised} toggle=verified reverse=verified replay=verified");
                ok=true;
            }finally{Application.Quit(ok?0:2);}
        }

        static void Validate(SkyLayout layout,SkyCourseObstacles course)
        {
            foreach(var zone in layout.zones){
                var section=course.items.Where(h=>h.station>=zone.start && h.station<zone.end).ToArray();
                if(!section.Any(h=>h.High) || !section.Any(h=>!h.High) ||
                    section.Any(h=>h.climate!=zone.theme.season))
                    throw new Exception("Missing themed pair in "+zone.theme.title);
            }
            float previous=0;
            foreach(var h in course.items){
                if(h.station<previous+8f || layout.route.Length-h.station<12f)
                    throw new Exception($"Insufficient separation at {h.station} after {previous}");
                previous=h.station;
                if(!h.High){
                    if(Mathf.Abs(h.x)+h.CrossingRadius>layout.route.HalfWidth-.5f)
                        throw new Exception("Low obstacle crosses the rail");
                    continue;
                }
                if(!h.BreaksRail){
                    if(course.Breach(h.row,h.Side)!=null)throw new Exception("Missing intact fence");
                }else if(course.Breach(h.row,h.Side)!=h || course.Breach(h.row+1,h.Side)!=h ||
                    course.Breach(h.row,-h.Side)!=null || course.Breach(h.row-1,h.Side)!=null ||
                    course.Breach(h.row+2,h.Side)!=null)
                    throw new Exception("Wrong fence gap");
                for(float offset=-3;offset<=3;offset+=.5f){
                    float prev=-20;
                    for(int i=0;i<8;i++){
                        float lane=course.Guide(h.station+offset,(i-3.5f)*2.7f);
                        if(Mathf.Abs(h.x-lane)-h.Radius<1f || lane-prev<1.25f ||
                            Mathf.Abs(lane)>layout.route.HalfWidth-1f)
                            throw new Exception($"Unsafe lanes at {h.station}+{offset} on {h.climate}: {prev} -> {lane}");
                        prev=lane;
                    }
                    // Even a runner pushed all the way across the track must not
                    // get a recovery target outside the opposite rail.
                    float recovery=course.Guide(h.station+offset,-h.Side*9.85f,h.Side*11.5f);
                    if(Mathf.Abs(recovery)>layout.route.HalfWidth-1f)
                        throw new Exception("Bypass outside the track at "+h.station);
                }
            }
        }

        internal static IEnumerator Capture(SkyDerby game,Action<string> shot)
        {
            var layout=game.Layout;
            var course=game.Landscape.Obstacles;
            Validate(layout,course);
            int total=0;
            for(int i=0;i<128;i++){
                int seed=817+i;
                var map=new SkyLayout(3939+i,seed,game.themes);
                var plan=new SkyCourseObstacles(map,seed,true);
                Validate(map,plan);
                total+=plan.items.Count;
            }
            Debug.Log($"SKY_OBSTACLE_LAYOUT_OK courses=128 obstacles={total}");
            var cam=game.view;
            cam.fieldOfView=SkyCourseObserver.SideFov;
            foreach(float s in new[]{0f,layout.route.Length}){
                game.Seek(s);
                var pose=SkyCourseObserver.SidePose(layout.route,s,87f);
                cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                game.Landscape.Reveal(cam,0,true);
                shot(s==0?"gate-start":"gate-finish");
            }
            var props=game.GetComponentsInChildren<MeshFilter>();
            foreach(bool bridge in new[]{true,false}){
                var sites=props.Where(p=>bridge?p.name=="OldAqueduct":p.name.EndsWith(" brackets")).ToArray();
                Debug.Log($"SKY_PROP_AUDIT bridge={bridge} count={sites.Length}");
                int take=0;
                foreach(var prop in sites.Take(3)){
                    var tr=prop.transform;
                    var size=prop.sharedMesh.bounds.size.y;
                    var target=tr.TransformPoint(Vector3.up*size*(bridge?.4f:.21f));
                    var offset=tr.TransformVector(new Vector3(.49f,.31f,-1)*size*(bridge?2.8f:1.1f));
                    if(!bridge){
                        // Look across the coloured edge of the actual fan, below the canopy.
                        var colors=prop.sharedMesh.colors;var vertices=prop.sharedMesh.vertices;
                        var tint=SkyMesh.Paint("ffd69a");
                        var fan=Enumerable.Range(0,colors.Length).Where(i=>colors[i]==tint).Take(72).ToArray();
                        if(fan.Length==0)continue;
                        var anchor=fan.Aggregate(Vector3.zero,(sum,i)=>sum+vertices[i])/fan.Length;
                        var radial=Vector3.ProjectOnPlane(anchor,Vector3.up).normalized;
                        target=tr.TransformPoint(anchor);
                        offset=tr.TransformVector((radial+Vector3.up*.15f)*Mathf.Clamp(size*.70f,3.6f,9f));
                    }
                    cam.transform.SetPositionAndRotation(target+offset,Quaternion.LookRotation(-offset));
                    shot((bridge?"bridge-":"brackets-")+(++take));
                }
            }
            int n=0;
            foreach(var h in course.items){
                string id=h.climate+"-"+(h.High?"high":"low")+"-"+(++n);
                float at=h.station+(h.Dynamic && !h.High?6.5f:-6.5f);
                game.Seek(at);
                var pose=SkyCourseObserver.SidePose(layout.route,at,towerTip:game.Landscape.towerTip);
                cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                game.Landscape.Reveal(cam,0,true);
                shot(id+"-track");
                if(h.High && h.Side>0){
                    game.Seek(h.station);
                    var side=SkyCourseObserver.SidePose(layout.route,h.station,towerTip:game.Landscape.towerTip);
                    cam.transform.SetPositionAndRotation(side.position,side.rotation);
                    game.Landscape.Reveal(cam,0,true);
                    shot(id+"-passage");
                    int blocked=0;
                    var centre=layout.route.Sample(h.station);
                    foreach(float range in new[]{53f,70f,87f}){
                        var eyePoint=SkyCourseObserver.SidePose(layout.route,h.station,range).position;
                        for(float lateral=3f;lateral<=5.5f;lateral+=.25f)
                            if(h.Covers(eyePoint,centre.position+centre.right*lateral+Vector3.up*1.32f))blocked++;
                    }
                    Debug.Log($"SKY_NEAR_VIEW {id} obscured={blocked}/33");
                    if(blocked>0)throw new Exception("Near obstacle blocks the racing line: "+id);
                }
                game.Seek(h.station-14f);
                if(h.Dynamic)h.Sample(5);
                Physics.SyncTransforms();
                var f=layout.route.Sample(h.station);
                if(h.High){
                    bool Hit(float x)=>h.Block.Raycast(new Ray(f.position+f.right*x+Vector3.up*1.2f-f.tangent*6,f.tangent),out _,12);
                    if(!Hit(h.x) || !Hit(h.Side*(h.kind==MeadowKind.StoneArch?8.5f:7f)) || !Hit(h.Side*11.8f) || Hit(h.Side*(h.kind==MeadowKind.StoneArch?7.6f:5.8f)) || Hit(0))
                        throw new Exception("High collision does not match the breach at "+id);
                }else if(h.Frame.GetComponentInChildren<Collider>()!=null)throw new Exception("Impassable crossing "+id);
                float aim=h.kind==MeadowKind.Aqueduct?4.5f:h.kind==MeadowKind.Boulder?2.6f:h.High?(h.Dynamic?2.87f:h.climate==SkyBiome.Climate.Shrine?2.34f:1.62f):.24f;
                var target=h.Frame.position+Vector3.up*aim;
                var eye=target+f.right*(h.High?(h.Dynamic?13f:10.7f):7.5f)-f.tangent*(h.High?5.4f:9.7f)+Vector3.up*(h.High?5.3f:8.2f);
                if(h.Root || h.climate==SkyBiome.Climate.Temperate && h.kind!=MeadowKind.Hay){
                    target=h.Frame.position-f.right*3f+Vector3.up*aim;
                    eye=target+f.right*18-f.tangent*12+Vector3.up*(h.kind==MeadowKind.Lake?19:9);
                }
                void DetailPose(){
                    cam.fieldOfView=SkyCourseObserver.SideFov;
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    game.Landscape.Reveal(cam,0,true);
                }
                DetailPose();
                shot(id+"-detail");
                if(h.Root){
                    var basePoint=h.Frame.TransformPoint(h.TreeBase);
                    cam.transform.SetPositionAndRotation(basePoint+f.right*8-f.tangent*8+Vector3.up*2.1f,
                        Quaternion.LookRotation(-f.right*8+f.tangent*8-Vector3.up*1.25f));
                    shot(id+"-base");
                    var collar=basePoint+f.right*.65f;
                    var offset=f.right*3.4f-f.tangent*4.9f+Vector3.up*3.1f;
                    offset*=h.Apple?1.16f:1.72f;
                    cam.transform.SetPositionAndRotation(collar+offset,Quaternion.LookRotation(-offset));
                    shot(id+"-collar");
                    var close=f.right*2.3f-f.tangent*4.2f+Vector3.up*3.6f;
                    cam.transform.SetPositionAndRotation(h.Frame.position+close,Quaternion.LookRotation(-close));
                    shot(id+"-crossing");
                }
                if(h.Dynamic){
                    h.Sample(-1);
                    if(h.High && h.Block.enabled)throw new Exception("Breach failed to rewind");
                    shot(id+"-before");
                    if(h.kind==MeadowKind.StoneArch){
                        var crown=h.Frame.position-f.right*3.19f+Vector3.up*3.18f;
                        var offset=f.right*6.7f-f.tangent*1.6f+Vector3.up*.47f;
                        cam.transform.SetPositionAndRotation(crown+offset,Quaternion.LookRotation(-offset));
                        shot(id+"-joints");
                        DetailPose();
                    }
                    if(h.High){
                        h.Sample(SkyObstacle.Warning+SkyObstacle.Drop*.44f);
                        shot(id+"-contact");
                    }
                    h.Sample(SkyObstacle.Warning+(h.High?SkyObstacle.Drop*.73f:SkyObstacle.Rise*.68f));
                    shot(id+"-moving");
                    h.Sample(SkyObstacle.Warning+(h.High?SkyObstacle.Drop:SkyObstacle.Rise)+.24f);
                    shot(id+"-impact");
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-skyObstacleMotion")>=0 ||
                       (h.Baked && Array.IndexOf(Environment.GetCommandLineArgs(),"-skyArchMotion")>=0)){
                        int frames=h.Baked?115:h.High?108:87;
                        for(int i=0;i<frames;i++){
                            h.Sample(i/30f-.42f);
                            game.SetSceneryTime(i/30f);
                            shot($"{id}-frame-{i:D3}");
                            if(i%8==7){
                                // The regular camera controller also runs while the
                                // preview is paused. Restore the close-up after each yield.
                                yield return null;
                                DetailPose();
                            }
                        }
                    }
                    h.Sample(4f);
                }
                Debug.Log($"SKY_OBSTACLE {id} type={h.Name} clip={h.impact} s={h.station:F2} lateral={h.x:F2} dynamic={h.Dynamic}");
                yield return null;
            }
            Debug.Log($"SKY_OBSTACLE_REVIEW_OK items={n}");
        }
    }
}
