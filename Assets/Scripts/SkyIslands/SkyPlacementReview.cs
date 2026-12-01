using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace QHop.Sky
{
    // Player-only review of emitted geometry. Reconstruct rest positions even
    // when the camera has already lowered some of the small islands.
    internal static class SkyPlacementReview
    {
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
