using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    // All recipe geometry is available before Solve. Only after every anchor
    // has been corrected do we submit margin claims to the shoulder mesher.
    internal sealed class MeadowVergePlacement
    {
        sealed class Item {
            internal float station,lateral,scale,yaw;internal int side,seed;
            internal GameObject model;internal TreeHabit? tree;internal MeadowUnderstory cover;
            internal SkyBiome theme;internal MeadowFootprint print;internal MeadowBasin.Bay bay;
            internal Vector3 foot;internal int priority,order;
        }
        readonly SkyLayout layout;readonly MeadowBasin basins;
        readonly SkyCourseObstacles obstacles;
        readonly System.Func<float,int,float> original;
        readonly List<Item> requests=new List<Item>(),placed=new List<Item>();
        readonly Dictionary<GameObject,MeadowFootprint> prints=new Dictionary<GameObject,MeadowFootprint>();
        readonly Dictionary<(int,int,int),Vector3[]> originalStrips=new Dictionary<(int,int,int),Vector3[]>();
        internal int shiftedTrees,shrubs,lavender;
        internal MeadowVergePlacement(SkyLayout layout,MeadowBasin basins,System.Func<float,int,float> original,SkyCourseObstacles obstacles){
            this.layout=layout;this.basins=basins;this.original=original;this.obstacles=obstacles;
        }
        Vector3[] OriginalStrip(float station,int side,float radius){
            // Use the same row stations and straight mesh edges as the course.
            // Store only the local strip around a candidate, including both sides
            // of bends, so every projected vertex is tested against actual turf.
            var route=layout.route;
            int count=Mathf.CeilToInt((route.Length+14)/3);
            float step=(route.Length+14)/count;
            int row=Mathf.FloorToInt((station+7)/step),pad=Mathf.CeilToInt(radius/step)+3;
            int first=Mathf.Max(-SkyLandscape.ExtraRows,row-pad),last=Mathf.Min(count+SkyLandscape.ExtraRows,row+pad+1);
            var key=(side,first,last);
            if(originalStrips.TryGetValue(key,out var ring))return ring;
            int n=last-first+1;ring=new Vector3[n*2];
            for(int i=0;i<n;i++){
                float s=(first+i)*step-7;var f=route.Sample(s);
                ring[i]=f.position+f.right*(side*(route.HalfWidth+.35f));
                ring[2*n-1-i]=f.position+f.right*(side*(original(s,side)-.08f));
            }
            return originalStrips[key]=ring;
        }
        internal void Add(float s,int side,float offset,float scale,float yaw,int seed,SkyBiome theme,
                          GameObject model,TreeHabit? tree,MeadowUnderstory cover,MeadowBasin.Bay bay=null){
            // The near verge frames the horses from below. Reserve full-height
            // silhouettes for the far verge and islands.
            if(side>0 && tree.HasValue){
                scale*=tree==TreeHabit.Bamboo?.255f:tree==TreeHabit.Cedar?.41f:.49f;
                if(bay!=null)bay.scale=scale;
            }
            MeadowFootprint print;
            if(cover!=null)print=cover.footprint;
            else if(tree.HasValue)print=MeadowTree.GroundPrint(tree.Value,seed,yaw,scale);
            else{
                if(!model)return;
                if(!prints.TryGetValue(model,out var shape))prints[model]=shape=MeadowFootprint.Measure(model);
                print=shape.Transform(yaw,scale);
            }
            bool stone=cover?.kind==MeadowCover.Stone || model && (model==theme.rocks || theme.kingdom && System.Array.IndexOf(theme.kingdom.stones,model)>=0);
            requests.Add(new Item{station=s,side=side,lateral=offset,scale=scale,yaw=yaw,seed=seed,theme=theme,model=model,
                tree=tree,cover=cover,bay=bay,print=print,order=requests.Count,priority=bay!=null && bay.building?0:stone?1:tree.HasValue?2:3});
        }
        internal void Solve(){
            foreach(var bay in basins.Bays){
                if(bay.pond)continue;
                var theme=layout.Theme(bay.station,out _,out _);
                float yaw=bay.seed%360;
                if(bay.building)yaw+=Quaternion.LookRotation(layout.route.Sample(bay.station).tangent).eulerAngles.y;
                Add(bay.station,bay.side,bay.lateral,bay.scale,yaw,bay.seed,theme,bay.building,
                    bay.building?(TreeHabit?)null:theme.Tree(bay.seed%4,bay.seed),null,bay);
            }
            requests.Sort((a,b)=>a.priority==b.priority?a.order.CompareTo(b.order):a.priority.CompareTo(b.priority));
            foreach(var item in requests){
                float Cost(Vector3 v){
                    if(v.x< -115 || v.x>layout.route.Length+115 || Mathf.Abs(v.x)<6 || Mathf.Abs(v.x-layout.route.Length)<6 || layout.Theme(v.x,out _,out _)!=item.theme)return float.PositiveInfinity;
                    if(item.side<0 && obstacles.MeadowAt(v.x,item.print.radius)!=null)return float.PositiveInfinity;
                    if(v.z-item.print.radius<14.5f && obstacles.AtBreach(v.x,item.side,item.print.radius))return float.PositiveInfinity;
                    if(item.side<0 && item.tree.HasValue && item.theme.Cultural && layout.InLandmarkView(v.x,5.2f))
                        return float.PositiveInfinity;
                    var f=layout.route.Sample(v.x);var foot=f.position+f.right*(item.side*v.z);
                    if(!item.print.Fits(foot,OriginalStrip(v.x,item.side,item.print.radius)))return float.PositiveInfinity;
                    foreach(var edge in item.print.outline){
                        float s=v.x+Vector3.Dot(edge,f.tangent);
                        var bay=basins.Find(s,item.side);
                        if(bay!=null && bay!=item.bay)return float.PositiveInfinity;
                    }
                    foreach(var other in placed){
                        if(Mathf.Abs(other.station-v.x)>item.print.radius+other.print.radius+2)continue;
                        if(item.print.Overlaps(foot,other.print,other.foot,.29f) ||
                           item.tree.HasValue && other.priority==1 && other.print.Near(foot-other.foot,.85f*item.scale))return float.PositiveInfinity;
                    }
                    return .20f*(v.z-layout.route.HalfWidth);
                }
                var start=new Vector3(item.station,0,item.lateral);
                if(!MeadowPlanting.Find(start,19,Cost,out var site)){
                    if(item.bay!=null)basins.Remove(item.bay);
                    continue;
                }
                if(item.tree.HasValue && site!=start)shiftedTrees++;
                var f=layout.route.Sample(site.x);
                item.station=site.x;item.lateral=site.z;item.foot=f.position+f.right*(item.side*site.z);
                if(item.bay!=null){
                    item.bay.station=site.x;item.bay.lateral=site.z;item.bay.yaw=item.yaw;
                    float across=0,along=0;
                    foreach(var v in item.print.outline){
                        across=Mathf.Max(across,Mathf.Abs(Vector3.Dot(v,f.right)));
                        along=Mathf.Max(along,Mathf.Abs(Vector3.Dot(v,f.tangent)));
                    }
                    item.bay.width=across+.24f;item.bay.length=along+.54f;
                    item.bay.seat=-.65f-.25f*Mathf.Sin(site.x*.33f);
                }
                placed.Add(item);
            }
            // Include fixed obstacle trees in the same post-placement surface pass.
            // Sample the perimeter, not just the trunk or the tips of long roots.
            foreach(var h in obstacles.items){
                if(!h.Root)continue;
                var f=layout.route.Sample(h.station);
                var rotation=Quaternion.LookRotation(f.tangent);
                var center=f.position+f.right*h.x+rotation*h.TreeBase;
                var print=MeadowTree.GroundPrint(h.Habit,SkyObstacle.TreeSeed,
                    rotation.eulerAngles.y+SkyObstacle.TreeYaw,h.TreeScale,true);
                for(int j=0;j<print.outline.Length;j++){
                    var a=print.outline[j];var b=print.outline[(j+1)%print.outline.Length];
                    int steps=Mathf.Max(1,Mathf.CeilToInt((b-a).magnitude));
                    for(int k=0;k<steps;k++){
                        var point=center+Vector3.Lerp(a,b,(float)k/steps);
                        var location=layout.route.Project(point,h.station,14);
                        float width=-Vector3.Dot(point-location.position,location.right)+.78f;
                        basins.Margin(location.s,-1,width,true);
                    }
                }
            }
            foreach(var item in placed){
                if(!item.theme.Procedural || item.bay!=null)continue;
                var f=layout.route.Sample(item.station);
                foreach(var edge in item.print.outline){
                    float s=item.station+Vector3.Dot(edge,f.tangent),x=item.lateral+item.side*Vector3.Dot(edge,f.right);
                    if(x+.45f>original(s,item.side))basins.Margin(s,item.side,x+.45f);
                }
            }
        }
        internal void Dress(Transform root,MeadowGround ground,SkyMesh green){
            foreach(var item in placed){
                if(item.bay!=null)continue;
                var p=item.foot;if(!ground.TryHeight(p,out p.y))continue;
                if(item.cover!=null){
                    green.Plant(item.cover.mesh,p-Vector3.up*.035f);
                    if(item.cover.kind==MeadowCover.RoundShrub || item.cover.kind==MeadowCover.BareShrub)shrubs++;else if(item.cover.kind==MeadowCover.Lavender)lavender++;
                    continue;
                }
                if(item.tree.HasValue){MeadowTree.Plant(root,p,item.scale,item.yaw,item.tree.Value,item.seed,item.theme.Rock);continue;}
                item.theme.PlaceProp(item.model,root,p,item.scale,item.yaw);
            }
        }
    }
}
