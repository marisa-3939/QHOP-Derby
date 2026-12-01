using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace QHop.Sky
{
    internal static class SkyWaterfall
    {
        public static void Build(SkyBiome biome,Transform parent,Vector3 a,Vector3 b,Vector3 outward,float depth,Random rng,params SkyMesh[] terrain)
        {
            var side=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            var crossStream=Vector3.Cross(Vector3.up,side);
            outward=crossStream*Mathf.Sign(Vector3.Dot(outward,crossStream));
            float width=Vector3.Distance(a,b),thickness=Mathf.Clamp(width*.26f,.46f,1.55f);
            int strips=Mathf.Clamp(Mathf.CeilToInt(width/.92f),4,8);
            float toeY=Mathf.Min(a.y,b.y)-depth-Mathf.Lerp(5,12,(float)rng.NextDouble());
            var bed=new WaterfallBed(a,side,outward,width,strips,Mathf.Max(32,depth+16),terrain);
            var paths=new List<Vector3[]>();
            var velocity=new float[strips+1];
            var lip=new Vector3[strips+1];
            for(int j=0;j<=strips;j++)lip[j]=Vector3.Lerp(a,b,j/(float)strips);
            paths.Add(lip);
            float speed=Mathf.Lerp(2.25f,3.05f,(float)rng.NextDouble()),dt=WaterfallBed.Step/speed;
            var finish=new int[strips+1];int active=strips+1;
            for(int row=1;active>0;row++){
                var prev=paths[row-1];var next=new Vector3[strips+1];
                float d=row*WaterfallBed.Step;
                for(int j=0;j<=strips;j++){
                    if(finish[j]>0){next[j]=prev[j];continue;}
                    velocity[j]-=9.81f*dt;
                    float free=prev[j].y+velocity[j]*dt;
                    float support=bed.Support(row,j,thickness)+.035f;
                    next[j]=lip[j]+outward*d;next[j].y=Mathf.Max(free,support);
                    velocity[j]=Mathf.Min(0,(next[j].y-prev[j].y)/dt);
                    if(next[j].y<=toeY){
                        float u=Mathf.InverseLerp(prev[j].y,next[j].y,toeY);
                        next[j]=Vector3.Lerp(prev[j],next[j],u);
                        finish[j]=row;active--;
                    }
                }
                paths.Add(next);
            }
            int last=paths.Count-1;
            // Keep the terrain samples for clearance, but emit only the bends that
            // affect the silhouette. Each lane ends exactly at its own cloud contact.
            var rings=new SortedSet<int>{0,1,last};
            foreach(int row in finish)rings.Add(row);
            void Fit(int start,int end){
                if(end-start<=1)return;
                int split=-1;float worst=1f;
                for(int j=0;j<=strips;j++){
                    var line=paths[end][j]-paths[start][j];
                    float horizontal=Vector3.Dot(line,outward);
                    if(horizontal<.001f)continue;
                    for(int r=start+1;r<end;r++){
                        var delta=paths[r][j]-paths[start][j];
                        float u=Vector3.Dot(delta,outward)/horizontal;
                        float y=paths[start][j].y+u*line.y;
                        float deviation=Mathf.Abs(delta.y-u*line.y)*horizontal/line.magnitude;
                        float score=deviation/.085f;
                        if(y<bed.Support(r,j,thickness)+.009f)score=Mathf.Max(score,1.01f+paths[r][j].y-y);
                        if(score>worst){worst=score;split=r;}
                    }
                }
                if(split<0)return;
                rings.Add(split);Fit(start,split);Fit(split,end);
            }
            var boundaries=new List<int>(rings);
            for(int i=1;i<boundaries.Count;i++)Fit(boundaries[i-1],boundaries[i]);
            var rows=new List<int>(rings);
            var front=new Vector3[rows.Count,strips+1];var back=new Vector3[rows.Count,strips+1];
            var water=new SkyMesh();
            for(int i=0;i<rows.Count;i++){
                int row=rows[i];float open=Mathf.Clamp01(row*WaterfallBed.Step/.85f);
                for(int j=0;j<=strips;j++){
                    int at=Mathf.Min(row,finish[j]);
                    var tangent=(paths[Mathf.Min(finish[j],at+1)][j]-paths[Mathf.Max(0,at-1)][j]).normalized;
                    var normal=(Vector3.up*Vector3.Dot(tangent,outward)+outward*Mathf.Max(0,-tangent.y)).normalized;
                    float ridge=(j==0||j==strips)?.76f:(j%2==0?1f:.86f);
                    var point=paths[row][j];
                    back[i,j]=row==0?point-Vector3.up*.06f:point;
                    front[i,j]=point+normal*(thickness*ridge*open);
                }
            }
            float FallFraction(Vector3 p)=>Mathf.Clamp01((a.y-p.y)/(a.y-toeY));
            var uv=new List<Vector2>();
            void Panel(Vector3 p,Vector3 q,Vector3 r,Vector3 s,Color color,bool diagonal=false,bool reverse=false){
                // A front facet spans the full height, including any bends required by the bed.
                Vector2 Facet(Vector3 vertex,bool right)=>diagonal?
                    new Vector2((right^reverse)?1f:0f,FallFraction(vertex)):Vector2.zero;
                var pu=Facet(p,false);var qu=Facet(q,true);var ru=Facet(r,true);var su=Facet(s,false);
                if(!q.Equals(r)){water.Tri(p,q,r,color);uv.Add(pu);uv.Add(qu);uv.Add(ru);}
                if(!p.Equals(s)){water.Tri(p,r,s,color);uv.Add(pu);uv.Add(ru);uv.Add(su);}
            }
            var bright=SkyMesh.Paint(biome.Frozen?"d9f6ff":"78d9ff");
            var deep=SkyMesh.Paint(biome.Frozen?"84b6d5":"299cd9");
            int endRow=rows.Count-1;
            for(int j=0;j<strips;j++){
                float shade=(j%2==0?.62f:.28f)+.18f*(float)rng.NextDouble();
                var face=Color.Lerp(deep,bright,shade);
                for(int i=0;i<endRow;i++){
                    Panel(front[i,j],front[i,j+1],front[i+1,j+1],front[i+1,j],face,true,j%3==0);
                    Panel(back[i,j+1],back[i,j],back[i+1,j],back[i+1,j+1],Color.Lerp(face,deep,.62f));
                }
                Panel(back[0,j],back[0,j+1],front[0,j+1],front[0,j],bright);
                Panel(front[endRow,j],front[endRow,j+1],back[endRow,j+1],back[endRow,j],deep);
            }
            for(int i=0;i<endRow;i++){
                Panel(back[i,0],front[i,0],front[i+1,0],back[i+1,0],deep);
                Panel(front[i,strips],back[i,strips],back[i+1,strips],front[i+1,strips],Color.Lerp(deep,bright,.42f));
            }
            var material=biome.kingdom?biome.kingdom.water:biome.waterMaterial;
            var go=water.Build(biome.Frozen?"Frozen cascade":"Spring and falling water",parent,material);
            go.GetComponent<MeshFilter>().sharedMesh.SetUVs(0,uv);
            var cloud=biome.kingdom?biome.kingdom.cloud:biome.outletCloud;
            if(cloud){
                // Oblique ledges give neighboring toes different downstream offsets.
                var axis=(back[endRow,strips]-back[endRow,0]).normalized;
                var across=Vector3.Cross(axis,Vector3.up);
                var ends=new Bounds(Vector3.zero,Vector3.zero);
                for(int j=0;j<=strips;j++){
                    var toe=back[endRow,j]-back[endRow,0];
                    ends.Encapsulate(new Vector3(Vector3.Dot(toe,axis),0,Vector3.Dot(toe,across)));
                }
                var center=back[endRow,0]+axis*ends.center.x+across*ends.center.z+outward*thickness*.32f;
                PlaceCloud(cloud,go.transform,center,axis,ends.size.x,thickness+ends.size.z*.64f);
            }
        }

        static void PlaceCloud(GameObject prefab,Transform fall,Vector3 toe,Vector3 side,float width,float thickness){
            var holder=new GameObject("Waterfall cloud").transform;
            holder.SetParent(fall,false);
            var cloud=Object.Instantiate(prefab,holder,false).transform;
            // Imported meshes can carry a rotated or offset origin. Fit in the
            // cloud's own frame before aligning its long axis with the outlet.
            var bounds=new Bounds();bool first=true;
            foreach(var filter in cloud.GetComponentsInChildren<MeshFilter>()){
                var local=filter.sharedMesh.bounds;
                var matrix=holder.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++){
                    var point=matrix.MultiplyPoint3x4(local.center+Vector3.Scale(local.extents,
                        new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                    if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);
                }
            }
            cloud.localPosition-=bounds.center;
            holder.localRotation=Quaternion.LookRotation(Vector3.Cross(side,Vector3.up),Vector3.up);
            holder.localPosition=toe;
            holder.localScale=new Vector3((width*1.75f+1.4f)/bounds.size.x,
                (1.25f+width*.43f)/bounds.size.y,(1.25f+thickness*3.0f)/bounds.size.z);
        }
    }
}
