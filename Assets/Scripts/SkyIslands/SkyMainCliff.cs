using System.Collections.Generic;
using UnityEngine;
using Random=System.Random;

namespace QHop.Sky
{
    // Share the exact turf boundary; each rock bay has independent, staggered
    // break lines across its width, joined to the preceding bay's final section.
    internal sealed class SkyMainCliff
    {
        readonly List<Vector3> left=new List<Vector3>(),right=new List<Vector3>();
        readonly Color sandstone=SkyMesh.Paint("ad9984"),basalt=SkyMesh.Paint("676a7c"),granite=SkyMesh.Paint("918990");
        readonly Random r;
        readonly MeadowShelf shelves;
        readonly Transform root;
        Vector3[] start;
        int steps;
        bool previousMeadow;
        public SkyMainCliff(int seed,MeadowShelf shelves,Transform root){this.shelves=shelves;this.root=root;r=new Random(seed^409673);steps=r.Next(3,7);}
        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)r.NextDouble());
        Vector3[] Section(Vector3 l,Vector3 h,Vector3 tangent,bool cap)
        {
            float[] stops={0,.07f,.22f,.40f,.61f,.79f,.93f,1};
            var nodes=new Vector3[stops.Length];
            for(int i=0;i<stops.Length;i++){
                bool edge=i==0||i==stops.Length-1;
                float u=stops[i]+(edge?0:Range(-.032f,.032f));
                float core=1-Mathf.Abs(2*u-1);
                float drop=edge?0:3+core*Range(12,23)+Range(0,3);
                nodes[i]=Vector3.Lerp(l,h,u)-Vector3.up*drop+(edge||cap?Vector3.zero:tangent*Range(-2,2));
            }
            return nodes;
        }
        public void Row(SkyMesh mesh,Vector3 l,Vector3 h,Vector3 tangent,Color grass,bool last,SkyBiome biome)
        {
            bool meadow=biome.Procedural;
            // A shallow root layer follows every road sample. The larger mineral
            // faces below it use a different rhythm from the turf triangulation.
            var leftLip=l-Vector3.up*Range(.45f,.95f);
            var rightLip=h-Vector3.up*Range(.45f,.95f);
            if(meadow){
                var inward=(h-l).normalized*.64f;
                leftLip+=inward;rightLip-=inward;
            }
            if(left.Count>0){
                mesh.Quad(lastLeft,l,leftLip,left[left.Count-1],grass*.67f);
                mesh.Quad(lastRight,h,rightLip,right[right.Count-1],grass*.67f);
            }
            lastLeft=l;lastRight=h;left.Add(leftLip);right.Add(rightLip);
            if(start==null){
                start=Section(leftLip,rightLip,tangent,true);Cap(mesh,start,l,h);
                if(meadow)CloseMeadowEdges(mesh,start);
                previousMeadow=meadow;return;
            }
            if(left.Count<=steps&&!last && meadow==previousMeadow)return;
            if(meadow!=previousMeadow)CloseMeadowEdges(mesh,start);
            previousMeadow=meadow;
            var end=Section(leftLip,rightLip,tangent,last);
            for(int j=0;j<start.Length-1;j++){
                var a=start[j];var b=start[j+1];var c=end[j+1];var d=end[j];
                if(meadow){
                    if(j==1 || j==start.Length-3)continue;
                    if(j==0 || j==start.Length-2){
                        bool onLeft=j==0;
                        var rim=onLeft?left:right;
                        int seat=onLeft?2:start.Length-3;
                        var sections=new Vector3[rim.Count][];
                        sections[0]=MeadowGeology.Section(rim[0],start[seat]);
                        for(int k=1;k<rim.Count;k++){
                            float u=k/(float)(rim.Count-1);
                            var next=MeadowGeology.Section(rim[k],Vector3.Lerp(start[seat],end[seat],u));
                            sections[k]=next;
                        }
                        var wall=new SkyMesh();
                        var ledge=MeadowGeology.Wall(wall,sections,false);
                        mesh.Append(wall);
                        if(r.Next(3)!=0){
                            var outward=(h-l).normalized*(onLeft?-1:1);
                            float width=Range(1.45f,2.7f);
                            var shelf=MeadowGeology.NearestLedge(sections[rim.Count/2][MeadowGeology.ClayLedge],ledge,false)+outward*width*.48f;
                            shelves.Grow(mesh,wall,root,shelf,width,outward,tangent,r,biome);
                        }
                    }else{
                        var keel=(a+b+c+d)*.25f-Vector3.up*Range(1,4);
                        mesh.Tri(a,b,keel,granite);mesh.Tri(b,c,keel,basalt);
                        mesh.Tri(c,d,keel,sandstone);mesh.Tri(d,a,keel,Color.Lerp(granite,basalt,.4f));
                    }
                    continue;
                }
                float core=1-Mathf.Abs(2*(j+.5f)/(start.Length-1)-1);
                var center=Vector3.Lerp(Vector3.Lerp(a,b,Range(.28f,.72f)),Vector3.Lerp(d,c,Range(.28f,.72f)),Range(.26f,.74f));
                var tip=center-Vector3.up*Range(3.2f+core*3,7+core*11);
                if(j==0||j==start.Length-2){
                    var rim=j==0?left:right;
                    var outwards=(h-l).normalized*(j==0?-1:1);
                    tip+=outwards*Range(.8f,3);
                    for(int k=1;k<rim.Count;k++)mesh.Tri(rim[k-1],rim[k],tip,Color.Lerp(sandstone,granite,Range(.18f,.65f)));
                    if(j==0)mesh.Tri(b,c,tip,granite);else mesh.Tri(d,a,tip,granite);
                } else {
                    mesh.Tri(d,a,tip,Color.Lerp(granite,basalt,Range(.25f,.9f)));
                    mesh.Tri(b,c,tip,Color.Lerp(sandstone,granite,Range(.25f,.88f)));
                }
                mesh.Tri(a,b,tip,Color.Lerp(granite,sandstone,Range(.12f,.73f)));
                mesh.Tri(c,d,tip,Color.Lerp(granite,basalt,Range(.28f,.88f)));
            }
            if(last){Cap(mesh,end,l,h);if(meadow)CloseMeadowEdges(mesh,end);}
            left.Clear();right.Clear();left.Add(leftLip);right.Add(rightLip);start=end;steps=r.Next(3,7);
        }
        void CloseMeadowEdges(SkyMesh mesh,Vector3[] row)
        {
            for(int side=0;side<2;side++){
                int edge=side==0?0:row.Length-1, step=side==0?1:-1;
                var section=MeadowGeology.Section(row[edge],row[edge+2*step]);
                for(int k=1;k<section.Length;k++)mesh.Tri(section[k-1],section[k],row[edge+step],granite);
            }
        }
        Vector3 lastLeft,lastRight;
        void Cap(SkyMesh mesh,Vector3[] nodes,Vector3 l,Vector3 h)
        {
            var hub=(l+h)*.5f-Vector3.up*3;
            for(int i=1;i<nodes.Length;i++)mesh.Tri(nodes[i-1],nodes[i],hub,granite);
            mesh.Tri(nodes[0],l,hub,sandstone);mesh.Tri(l,h,hub,sandstone);mesh.Tri(h,nodes[nodes.Length-1],hub,sandstone);
        }
    }
}
