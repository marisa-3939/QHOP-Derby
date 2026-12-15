using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace QHop.Sky
{
    public static class SkyPlacementReview
    {
#if UNITY_EDITOR
        // Run without emitting meshes so the matrix can exercise both bend
        // directions, the distance limits and several tight three-theme layouts.
        public static void CheckMixed(SkyBiome[] themes)
        {
            var shrine=themes.Single(t=>t.season==SkyBiome.Climate.Shrine);
            var bamboo=themes.Single(t=>t.season==SkyBiome.Climate.Bamboo);
            var osaka=themes.Single(t=>t.season==SkyBiome.Climate.Osaka);
            var snow=themes.Single(t=>t.Frozen);
            int Limit(int length)=>Enumerable.Range(0,100000).First(i=>
                new System.Random(i).Next(SkyLayout.MinimumMetres,SkyLayout.MaximumMetres+1)==length);
            int cases=0,seen=0,towerViews=0;
            float minGap=float.PositiveInfinity,headroom=1,footroom=1;
            foreach(int road in new[]{3939,Limit(SkyLayout.MinimumMetres),Limit(SkyLayout.MaximumMetres),127,333,-199}){
                foreach(int scenery in new[]{818,817,823,831}){
                    var order=scenery==817?new[]{shrine,snow}:scenery==823?new[]{osaka,shrine,bamboo}:
                        scenery==831?new[]{shrine,bamboo,osaka}:new[]{shrine};
                    var layout=new SkyLayout(road,scenery,themes,0,order);
                    var route=layout.route;
                    var field=new MeadowIslands(layout,null,scenery,null);field.PlanCourse();
                    var plans=field.plans;
                    var district=plans.Find(p=>p.giant && p.biome==osaka);
                    Vector3? tip=district==null?(Vector3?)null:CulturalLandmark.TowerTip(district);
                    int torii=plans.Count(p=>p.procession),extra=plans.Count(p=>p.satellite);
                    string note=$"road={road} seed={scenery} length={layout.CourseMetres:F0} count={plans.Count} extra={extra} stairs={torii}";
                    if(!plans.Any(p=>p.skyLake) || extra<12 || torii<2)throw new Exception("Missing islands "+note);
                    if(tip.HasValue){
                        float tan=Mathf.Tan(SkyCourseObserver.SideFov*.5f*Mathf.Deg2Rad);
                        foreach(float reach in new[]{SkyCourseObserver.SideRange,63,78,87}){
                            for(float s=12;s<route.Length-12;s+=2){
                                var pose=SkyCourseObserver.SidePose(route,s,reach,towerTip:tip);
                                var inv=Quaternion.Inverse(pose.rotation);
                                var top=inv*(tip.Value-pose.position);
                                if(top.z<=0 || Mathf.Abs(top.x)>tan*top.z*16/9)continue;
                                var f=route.Sample(s);
                                var lane=inv*(f.position+f.right*route.HalfWidth-pose.position);
                                float above=.5f-top.y/(2*top.z*tan),below=.5f+lane.y/(2*lane.z*tan);
                                headroom=Mathf.Min(headroom,above);footroom=Mathf.Min(footroom,below);
                                if(above<.01f || below<.05f)
                                    throw new Exception($"Tower framing s={s:F0} range={reach} top={above:F3} track={below:F3} "+note);
                                towerViews++;
                            }
                        }
                    }
                    for(int i=0;i<plans.Count;i++){
                        var p=plans[i];
                        var f=route.Sample(p.station);
                        if((p.giant || p.satellite || p.procession) && Vector3.Dot(p.center-f.position,f.right)>0)
                            throw new Exception("Wrong camera bank "+note);
                        var near=route.Project(p.center,0,route.Length);
                        float Flat(Vector3 v)=>new Vector2(v.x,v.z).magnitude;
                        if(Flat(near.position-p.center)<MeadowIslands.TrackClearance+p.radius-.1f)
                            throw new Exception("Island approaches track "+note);
                        for(int j=0;j<i;j++){
                            float gap=Flat(plans[j].center-p.center)-p.radius-plans[j].radius;
                            if(gap<1.99f)throw new Exception("Island overlap "+note);
                            minGap=Mathf.Min(minGap,gap);
                        }
                        if(!p.procession)continue;
                        foreach(float reach in new[]{SkyCourseObserver.SideRange,87}){
                            var pose=SkyCourseObserver.SidePose(route,p.station,reach,towerTip:tip);
                            var v=Quaternion.Inverse(pose.rotation)*(p.center+Vector3.up*2-pose.position);
                            float y=.5f+v.y/(2*v.z*Mathf.Tan(SkyCourseObserver.SideFov*.5f*Mathf.Deg2Rad));
                            if(v.z<0 || y<.56f || y>.96f || Mathf.Abs(v.x)>.45f*v.z)
                                throw new Exception($"Stairway out of frame y={y:F2} "+note);
                        }
                        seen++;
                    }
                    Debug.Log("MIX_ISLANDS "+note);
                    cases++;
                }
            }
            Debug.Log($"ISLAND_AUDIT cases={cases} torii={seen} minGap={minGap:F3}");
            if(towerViews==0)throw new Exception("Missing Osaka tower coverage");
            Debug.Log($"TOWER_AUDIT views={towerViews} minSky={headroom:P2} minTrack={footroom:P2}");
        }
#endif
        // Player-only review of emitted geometry. Reconstruct rest positions even
        // when the camera has already lowered some of the small islands.
        internal static void Check(SkyDerby game)
        {
            var world=game.transform.Find("Generated sky course");
            var meshes=world.GetComponentsInChildren<MeshFilter>();
            var stones=new HashSet<string>(game.Layout.zones.Where(z=>z.theme.kingdom).SelectMany(z=>z.theme.kingdom.stones).Select(m=>m.name+"(Clone)"));
            Transform Owner(Transform t){
                while(t.parent!=world)t=t.parent;
                return t.name.StartsWith("Meadow island ") || t.name=="Meadow islet" || t.name=="Summit island"?t:world;
            }
            var rocks=meshes.Where(f=>stones.Contains(f.name)).ToArray();
            if(meshes.Any(f=>f.name=="Fallen rock fragments"))throw new Exception("Unexpected detached rock geometry");
            int trees=0;
            foreach(var tree in meshes.Where(f=>f.name.StartsWith("Meadow tree "))){
                trees++;
                var owner=Owner(tree.transform);var foot=tree.transform.position;
                float trunk=(tree.name.EndsWith("ElderOak")?1.7f:.74f)*tree.transform.localScale.x;
                if(owner==world){
                    var route=game.Layout.route;
                    if(Mathf.Abs(route.Project(world.InverseTransformPoint(foot),0,route.Length).lateral)<route.HalfWidth+trunk-.02f)
                        throw new Exception("Trunk on course at "+foot);
                }
                foreach(var rock in rocks){
                    if(Owner(rock.transform)!=owner)continue;
                    var bounds=rock.GetComponent<Renderer>().bounds;
                    if(bounds.max.y<foot.y-.08f || bounds.min.y>foot.y+1.5f || !MeadowPlanting.Overlaps(bounds,foot,trunk))continue;
                    // Test the trunk disk against the actual projected rock triangles.
                    var v=rock.sharedMesh.vertices;var tri=rock.sharedMesh.triangles;
                    for(int j=0;j<v.Length;j++)v[j]=rock.transform.TransformPoint(v[j])-foot;
                    for(int j=0;j<tri.Length;j+=3){
                        var a=v[tri[j]];var b=v[tri[j+1]];var c=v[tri[j+2]];
                        if(Mathf.Max(a.y,b.y,c.y)<-.08f || Mathf.Min(a.y,b.y,c.y)>1.5f)continue;
                        a.y=b.y=c.y=0;
                        if(MeadowPlanting.EdgeClearance(Vector3.zero,new[]{a,b,c}) > -trunk+.015f)
                            throw new Exception("Tree grows through "+rock.name+" at "+foot);
                    }
                }
            }
            if(trees==0)throw new Exception("Empty placement review");
            Debug.Log($"SKY_PLACEMENT seed={game.scenerySeed} fragmentTriangles=0 meadowTrees={trees} overlaps=0");
        }
    }
}
