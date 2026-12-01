using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    internal static class SnowMountain
    {
        internal static void Build(Transform root,MeadowIslands.Plan island,Vector3[] rim){
            var rng=new Random(island.seed);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            float height=island.size.x*R(.91f,1.12f),phase=R(0,6.28f);
            var summit=new Vector2(R(.02f,.21f),R(-.15f,.13f));
            var west=summit+new Vector2(-.52f,R(-.28f,.06f));
            var east=summit+new Vector2(.37f,R(.05f,.31f));
            float westHeight=R(.71f,.83f),eastHeight=R(.53f,.67f);
            var stone=SkyMesh.Paint("647080");var warmStone=SkyMesh.Paint("988c83");
            var snow=SkyMesh.Paint("e5f3fb");var blueSnow=SkyMesh.Paint("cbdfea");
            var terrain=new SkyMesh();
            var trees=new List<Vector3>();
            var ledges=new List<Vector3>();
            var treeRng=new Random(island.seed^39741);
            float TreeRange(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)treeRng.NextDouble());
            int hillsideTrees=0;
            void Plant(Vector3 foot){
                if(trees.Exists(q=>new Vector2(q.x-foot.x,q.z-foot.z).sqrMagnitude<6.25f))return;
                float h=Mathf.Clamp01(foot.y/height);
                float scale=TreeRange(.65f,1.10f)*Mathf.Lerp(1,.62f,h/.68f);
                MeadowTree.Plant(root,foot-Vector3.up*.14f,scale,TreeRange(0,360),TreeHabit.Fir,treeRng.Next(),island.biome.Rock);
                trees.Add(foot);
                if(h>=.28f)hillsideTrees++;
            }

            float Ridge(Vector2 q,Vector2 peak,float top,float width){
                var d=q-peak;
                float a=Mathf.Atan2(d.y,d.x);
                float valley=1+.14f*Mathf.Sin(3*a+phase)+.09f*Mathf.Cos(5*a-phase);
                return top-new Vector2(d.x,d.y*1.24f).magnitude*valley/width;
            }
            float SnowCover(Vector3 v){
                float x=v.x/island.size.x,z=v.z/island.size.y;
                float drift=.5f+.5f*Mathf.Sin(13*x+6*z+phase)*Mathf.Cos(8*z-phase);
                float h=v.y/height;
                return Mathf.Max(.11f+.16f*drift-h,h-(.52f+.25f*drift));
            }
            void Face(Vector3 a,Vector3 b,Vector3 c){
                float u=SnowCover(a),v=SnowCover(b),w=SnowCover(c);
                var rock=Color.Lerp(stone,warmStone,R(.05f,.57f))*R(.87f,1.05f);
                var ice=Color.Lerp(snow,blueSnow,R(.08f,.62f))*R(.97f,1.03f);
                bool sa=u>=0,sb=v>=0,sc=w>=0;
                if(sa==sb && sb==sc)terrain.Tri(a,b,c,sa?ice:rock);
                else{
                    // Rotate the lone vertex to A; split the actual facet at its snowline.
                    if(sa==sb){(a,b,c)=(c,a,b);(u,v,w)=(w,u,v);}
                    else if(sa==sc){(a,b,c)=(b,c,a);(u,v,w)=(v,w,u);}
                    var ab=Vector3.Lerp(a,b,u/(u-v));var ac=Vector3.Lerp(a,c,u/(u-w));
                    terrain.Tri(a,ab,ac,u>=0?ice:rock);
                    terrain.Quad(ab,b,c,ac,u>=0?rock:ice);
                }
                // Uniform candidates per horizontal square metre, then thin by
                // actual altitude and reject steep faces and crowded neighbours.
                var normal=Vector3.Cross(b-a,c-a);
                float trials=Mathf.Abs(normal.y)*.5f/17f;
                if(Mathf.Abs(normal.normalized.y)<.37f)return;
                var center=(a+b+c)/3;
                if(center.y>height*.28f && center.y<height*.49f && SnowCover(center)<0)ledges.Add(center);
                for(int i=0;i<Mathf.CeilToInt(trials);i++){
                    if(TreeRange(0,1)>trials-i)continue;
                    float s=TreeRange(0,1),t=TreeRange(0,1);if(s+t>1){s=1-s;t=1-t;}
                    var foot=a+(b-a)*s+(c-a)*t;
                    float h=Mathf.Clamp01(foot.y/height);
                    float chance=.80f*Mathf.Pow(Mathf.Clamp01(1-h/.68f),1.22f);
                    if(TreeRange(0,1)<chance && MeadowPlanting.EdgeClearance(foot,rim)>=1.6f)Plant(foot);
                }
            }
            var peak=new Vector3(summit.x*island.size.x,height,summit.y*island.size.y);
            var outer=rim;
            for(int row=1;row<=7;row++){
                var inner=new Vector3[rim.Length];
                for(int i=0;i<inner.Length;i++){
                    float t=(row+R(-.16f,.16f))/8f;
                    var edge=Vector3.Lerp(rim[i],rim[(i+1)%rim.Length],row%2==0?.08f:.50f);
                    var pt=Vector3.Lerp(edge,peak,t);
                    var q=new Vector2(pt.x/island.size.x,pt.z/island.size.y);
                    float ridge=Mathf.Max(Ridge(q,summit,1,.81f),Mathf.Max(Ridge(q,west,westHeight,.57f),Ridge(q,east,eastHeight,.52f)));
                    pt.y=height*(Mathf.Max(.105f*t,ridge)+R(-.025f,.025f))*Mathf.SmoothStep(0,1,t/.32f);
                    inner[i]=pt;
                }
                for(int i=0;i<inner.Length;i++){
                    int j=(i+1)%inner.Length;
                    if(row%2==1){Face(outer[i],inner[i],outer[j]);Face(outer[j],inner[i],inner[j]);}
                    else{Face(outer[i],inner[j],outer[j]);Face(outer[i],inner[i],inner[j]);}
                }
                outer=inner;
            }
            for(int i=0;i<outer.Length;i++)Face(outer[i],peak,outer[(i+1)%outer.Length]);
            while(hillsideTrees<3 && ledges.Count>0){
                int i=treeRng.Next(ledges.Count);
                Plant(ledges[i]);ledges.RemoveAt(i);
            }
            terrain.Build("Alpine snow and exposed rock",root,island.biome.Rock);
        }
    }
}
