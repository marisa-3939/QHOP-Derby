using System;
using System.Linq;
using System.Collections.Generic;
using QHop.Sky;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CulturalCourseLayoutReview
{
    static SkyDerby Open(string name){
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/"+name+".unity");
        return scene.GetRootGameObjects().Select(g=>g.GetComponent<SkyDerby>()).Single(g=>g);
    }
    struct SectionEdge{
        public float x,z,y,w;
        public float Height(float at)=>Mathf.Lerp(y,w,(at-x)/(z-x));
    }
    static void AuditShoulders(SkyDerby game){
        var route=game.Layout.route;
        var surfaces=game.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Island shelf"||f.name=="Roadside meadow")
            .Select(f=>(bounds:f.sharedMesh.bounds,points:f.sharedMesh.vertices)).ToArray();
        int rows=Mathf.CeilToInt((route.Length+14)/3),tested=0,bad=0,bestSide=0;float worst=0,bestStation=0;
        for(int i=1;i<rows;i++){
            float s=Mathf.Lerp(-7,route.Length+7,i/(float)rows);
            var frame=route.Sample(s);
            foreach(int side in new[]{-1,1}){
                var front=new List<SectionEdge>();var back=new List<SectionEdge>();
                var dir=side*frame.right;
                foreach(var surface in surfaces){
                    if(surface.bounds.SqrDistance(frame.position+dir*17)>100)continue;
                    var vs=surface.points;
                    for(int j=0;j<vs.Length;j+=3){
                        if((vs[j]-frame.position).sqrMagnitude>40*40 || Mathf.Max(vs[j].y,vs[j+1].y,vs[j+2].y)>frame.position.y+.04f)continue;
                        for(int k=0;k<3;k++){
                            var a=vs[j+k]-frame.position;var b=vs[j+(k+1)%3]-frame.position;var c=vs[j+(k+2)%3]-frame.position;
                            if(Mathf.Abs(Vector3.Dot(a,frame.tangent))>.0008f || Mathf.Abs(Vector3.Dot(b,frame.tangent))>.0008f)continue;
                            float ax=Vector3.Dot(a,dir),bx=Vector3.Dot(b,dir),along=Vector3.Dot(c,frame.tangent);
                            if(Mathf.Min(ax,bx)<11.999f || Mathf.Abs(ax-bx)<.005f || Mathf.Abs(along)<.001f)continue;
                            var edge=ax<bx?new SectionEdge{x=ax,y=a.y,z=bx,w=b.y}:new SectionEdge{x=bx,y=b.y,z=ax,w=a.y};
                            (along>0?front:back).Add(edge);
                        }
                    }
                }
                bool matched=false;float gap=0;
                foreach(var a in front)foreach(var b in back){
                    float lo=Mathf.Max(a.x,b.x),hi=Mathf.Min(a.z,b.z);
                    if(hi-lo<.005f)continue;
                    matched=true;
                    gap=Mathf.Max(gap,Mathf.Abs(a.Height(lo)-b.Height(lo)),Mathf.Abs(a.Height(hi)-b.Height(hi)));
                }
                if(!matched)throw new Exception($"No shoulder at {s} side {side}");
                tested++;if(gap>.002f)bad++;
                if(gap>worst){worst=gap;bestSide=side;bestStation=s;}
            }
        }
        Debug.Log($"SEAM_AUDIT seed={game.scenerySeed} edges={tested} over2mm={bad} maxMetres={worst:F6} s={bestStation:F2} side={bestSide}");
        if(bad!=0)throw new Exception("Shoulder seam exceeds 2 mm");
    }

    public static void Run(){
        var game=Open("SkyIslandDerby");
        var themes=game.themes;
        if(game.configurablePreview || themes.Length!=6)throw new Exception("Formal scene recipe");
        var preview=Open("SeasonRelayTest");
        if(!preview.configurablePreview || preview.orderedSectionMetres!=0 || !themes.SequenceEqual(preview.themes))
            throw new Exception("Preview scene recipe");
        var ranked=themes.Reverse().Where(t=>t.season!=SkyBiome.Climate.Temperate).ToArray();
        foreach(int seed in new[]{818,817,823}){
            var formal=new SkyLayout(3939,seed,themes);
            var replay=new SkyLayout(3939,seed,preview.themes);
            var custom=new SkyLayout(3939,seed,themes,0,ranked);
            int n=new System.Random(seed).Next(1,4);
            if(formal.zones.Count!=n+2 || formal.CourseMetres<SkyLayout.MinimumMetres-.1f || formal.CourseMetres>SkyLayout.MaximumMetres+.1f ||
                formal.route.Hash!=replay.route.Hash || formal.route.Hash!=custom.route.Hash ||
                !formal.zones.SequenceEqual(replay.zones) || custom.zones.Count!=n+2 ||
                !custom.zones.Skip(1).Take(n).All(z=>ranked.Take(n).Contains(z.theme)) ||
                custom.zones.Skip(1).Take(n).Select(z=>z.theme).Distinct().Count()!=n)
                throw new Exception("Seed or rank isolation: "+seed);
            Debug.Log($"MIX_LAYOUT seed={seed} count={n} metres={formal.CourseMetres:F2} physics={formal.route.Length:F2}");
        }
        SkyPlacementReview.CheckMixed(themes);
        preview.priority.Add(ranked[0]);
        for(int i=0;i<2;i++){
            preview.OpenObservation();var o=preview.Observer;
            if(preview.Layout.zones.Count!=3 || preview.Layout.zones[1].theme!=ranked[0])throw new Exception("Single ranked theme");
            for(int mode=0;mode<3;mode++){
                o.SetMode(mode);o.Seek(o.Length);o.Seek(0);
            }
            preview.CloseObservation();
            if(preview.transform.Find("Generated sky course"))throw new Exception("Preview leaked world");
        }
        preview.priority.Clear();
        preview.priority.AddRange(themes.Where(t=>t.season>=SkyBiome.Climate.Bamboo));
        preview.scenerySeed=823;
        try{preview.OpenObservation();AuditShoulders(preview);}
        finally{preview.CloseObservation();}
        Debug.Log("MIX_LAYOUT_REVIEW_OK");
    }
}
