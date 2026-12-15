using System;
using System.IO;
using System.Linq;
using QHop.Sky;
using UnityEditor.SceneManagement;
using UnityEngine;

// Edit-mode smoke test for the actual course observer, without a Player build.
public static class SkyCourseObservationReview
{
    static void InspectSnowRoof(SkyDerby game,Transform snow){
        var route=game.Layout.route;
        var roof=snow.gameObject.AddComponent<MeshCollider>();
        bool backfaces=Physics.queriesHitBackfaces;
        try{
            roof.sharedMesh=snow.GetComponent<MeshFilter>().sharedMesh;
            Physics.queriesHitBackfaces=true;Physics.SyncTransforms();
            int count=Mathf.CeilToInt((route.Length+14)/3),samples=0;
            float minimum=float.PositiveInfinity;
            for(int i=1;i<=count;i++){
                float s0=Mathf.Lerp(-7,route.Length+7,(i-1f)/count);
                float s1=Mathf.Lerp(-7,route.Length+7,i/(float)count);
                if(game.Layout.Theme((s0+s1)*.5f,out _,out _).season!=SkyBiome.Climate.Winter)continue;
                var a=route.Sample(s0);var b=route.Sample(s1);
                foreach(int side in new[]{-1,1})foreach(float y in new[]{.48f,.90f})
                foreach(float x in new[]{-.062f,0,.062f})foreach(float t in new[]{.12f,.5f,.88f}){
                    var p=Vector3.Lerp(a.position+a.right*(side*12+x),b.position+b.right*(side*12+x),t)+Vector3.up*y;
                    var ray=new Ray(p+Vector3.up*.21f,Vector3.down);
                    if(!roof.Raycast(ray,out var hit,.23f) || hit.point.y-p.y<=.072f)
                        throw new Exception($"Fence snow gap at station {s0}, side {side}, height {y}, across {x}");
                    minimum=Mathf.Min(minimum,hit.point.y-p.y);samples++;
                }
            }
            Debug.Log($"FENCE_ROOF_OK samples={samples} minAboveRailCenter={minimum:F3}m");
        }finally{Physics.queriesHitBackfaces=backfaces;UnityEngine.Object.DestroyImmediate(roof);}
    }
    public static void Run(){
        foreach(string name in new[]{"SeasonRelayTest","SkyIslandDerby"}){
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/"+name+".unity");
            var game=scene.GetRootGameObjects().Select(g=>g.GetComponent<SkyDerby>()).First(g=>g);
            try{
                game.OpenObservation();
                var o=game.Observer;
                if(game.GetComponentsInChildren<SkyRider>().Length!=0 || o.Mode!=SkyCourseObserver.Trackside ||
                    game.Layout.CourseMetres<SkyLayout.MinimumMetres-.1f || game.Layout.CourseMetres>SkyLayout.MaximumMetres+.1f ||
                    Mathf.Abs(o.Length*game.Layout.MetresPerUnit-game.Layout.CourseMetres)>.01f)
                    throw new Exception("Invalid observation world");
                var snow=game.transform.Find("Generated sky course/Fence snow");
                if((snow!=null)!=game.Layout.zones.Any(z=>z.theme.season==SkyBiome.Climate.Winter))throw new Exception("Snow escaped winter fence");
                if(snow)InspectSnowRoof(game,snow);
                var islands=game.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Meadow island ")).ToArray();
                var originalView=game.view.transform.position;
                for(int mode=0;mode<3;mode++){
                    o.SetMode(mode);o.Seek(0);
                    var previous=islands.Select(t=>t.localPosition).ToArray();bool changed=false;
                    for(float s=4;s<=o.Length;s+=4){
                        o.Seek(s);
                        for(int i=0;i<islands.Length;i++){
                            var pos=islands[i].localPosition;
                            if(pos.y-previous[i].y>.05f){
                                changed=true;o.Seek(s-4);
                                if((islands[i].localPosition-previous[i]).sqrMagnitude>.00001f)throw new Exception("Rewind diverged");
                                o.Seek(s);if((islands[i].localPosition-pos).sqrMagnitude>.00001f)throw new Exception("Replay diverged");
                                break;
                            }
                        }
                        if(changed)break;
                        for(int i=0;i<islands.Length;i++)previous[i]=islands[i].localPosition;
                    }
                    if(!changed || game.view.transform.position!=originalView)throw new Exception("Observer or free view failed");
                }
                if(name=="SeasonRelayTest" && snow){
                    var winter=game.Layout.zones.First(z=>z.theme.season==SkyBiome.Climate.Winter);
                    o.Seek((winter.start+winter.end)*.5f);var f=game.Layout.route.Sample(o.Distance);
                    var rail=f.position+f.right*12;var eye=rail+f.right*2.2f-f.tangent*4+Vector3.up*2.0f;
                    var cam=o.Spectator;cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(rail+Vector3.up*.85f+f.tangent*2-eye));
                    var rt=RenderTexture.GetTemporary(1920,1080,24);var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
                    var active=RenderTexture.active;
                    try{
                        cam.targetTexture=rt;
                        var marks=snow.GetComponent<MeshFilter>().sharedMesh.vertices;
                        var near=marks.OrderBy(v=>(v-rail).sqrMagnitude).First();
                        Debug.Log($"FENCE_CHECK eye={cam.transform.position} target={rail} vertex={near} viewport={cam.WorldToViewportPoint(near)} bounds={snow.GetComponent<Renderer>().bounds} fov={cam.fieldOfView}");
                        cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();
                        Directory.CreateDirectory("Logs/Observation");File.WriteAllBytes("Logs/Observation/fence.jpg",tex.EncodeToJPG(97));
                        for(int j=0;j<2;j++){
                            var anchor=near;
                            var alt=anchor-f.right*(j==0?3:15)-f.tangent*(j==0?2:10)+Vector3.up*(j==0?1.6f:8);
                            cam.transform.SetPositionAndRotation(alt,Quaternion.LookRotation(anchor-alt));cam.Render();RenderTexture.active=rt;
                            tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();File.WriteAllBytes("Logs/Observation/fence-"+j+".jpg",tex.EncodeToJPG(95));
                        }
                    }finally{cam.targetTexture=null;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);}
                }
                Debug.Log($"COURSE_OBSERVATION_OK {name} metres={game.Layout.CourseMetres:F1} units={o.Length:F1} islands={islands.Length} snow={(snow!=null)} layouts=3 rewind=verified");
            }finally{game.CloseObservation();}
            if(game.transform.Find("Generated sky course"))throw new Exception("Generated objects survived closing");
        }
    }
}
