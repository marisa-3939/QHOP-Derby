using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    // Horizontal convex footprint in metres, relative to the planting point.
    internal sealed class MeadowFootprint
    {
        internal readonly Vector3[] outline;
        internal readonly float area,radius;
        static float Cross(Vector3 a,Vector3 b)=>a.x*b.z-a.z*b.x;

        internal MeadowFootprint(IEnumerable<Vector3> vertices)
        {
            var points=new HashSet<Vector3>();
            foreach(var v in vertices)points.Add(new Vector3(v.x,0,v.z));
            var sorted=new List<Vector3>(points);
            sorted.Sort((a,b)=>a.x==b.x?a.z.CompareTo(b.z):a.x.CompareTo(b.x));
            var hull=new List<Vector3>();
            void Push(Vector3 v,int start){
                while(hull.Count>=start+2 && Cross(hull[hull.Count-1]-hull[hull.Count-2],v-hull[hull.Count-1])<=0)
                    hull.RemoveAt(hull.Count-1);
                hull.Add(v);
            }
            foreach(var v in sorted)Push(v,0);
            int mid=hull.Count-1;
            for(int i=sorted.Count-2;i>=0;i--)Push(sorted[i],mid);
            if(hull.Count>1)hull.RemoveAt(hull.Count-1);
            outline=hull.ToArray();
            for(int i=0;i<outline.Length;i++){
                radius=Mathf.Max(radius,outline[i].magnitude);
                area+=Cross(outline[i],outline[(i+1)%outline.Length])*.5f;
            }
        }
        internal MeadowFootprint Transform(float yaw,float scale){
            var q=Quaternion.Euler(0,yaw,0);var v=new Vector3[outline.Length];
            for(int i=0;i<v.Length;i++)v[i]=q*outline[i]*scale;
            return new MeadowFootprint(v);
        }
        internal static MeadowFootprint Measure(GameObject model){
            var v=new List<Vector3>();
            foreach(var f in model.GetComponentsInChildren<MeshFilter>()){
                var m=f.sharedMesh;
                var toBase=Matrix4x4.TRS(Vector3.zero,model.transform.localRotation,model.transform.localScale)*
                           model.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                if(m.isReadable){foreach(var p in m.vertices)v.Add(toBase.MultiplyPoint3x4(p));}
                else{
                    var b=m.bounds;
                    for(int i=0;i<8;i++)v.Add(toBase.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,
                        new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                }
            }
            return new MeadowFootprint(v);
        }
        internal bool Fits(Vector3 p,Vector3[] ring){
            p.y=0;
            if(MeadowPlanting.EdgeClearance(p,ring)>radius+.02f)return true;
            for(int i=0;i<outline.Length;i++){
                var a=p+outline[i];var b=p+outline[(i+1)%outline.Length];
                if(MeadowPlanting.EdgeClearance(a,ring)<.015f)return false;
                for(int j=0;j<ring.Length;j++){
                    var c=ring[j];var d=ring[(j+1)%ring.Length];
                    if(Cross(b-a,c-a)*Cross(b-a,d-a)<0 && Cross(d-c,a-c)*Cross(d-c,b-c)<0)return false;
                }
            }
            return outline.Length>=3;
        }
        internal bool Near(Vector3 offset,float distance){
            offset.y=0;
            return offset.sqrMagnitude<(radius+distance)*(radius+distance) &&
                   MeadowPlanting.EdgeClearance(offset,outline)>-distance;
        }
        internal bool Overlaps(Vector3 p,MeadowFootprint other,Vector3 q,float gap){
            var delta=q-p;delta.y=0;
            if(delta.sqrMagnitude>(radius+other.radius+gap)*(radius+other.radius+gap))return false;
            bool Separated(Vector3[] axes){
                for(int i=0;i<axes.Length;i++){
                    var edge=axes[(i+1)%axes.Length]-axes[i];var n=new Vector3(-edge.z,0,edge.x).normalized;
                    float lo=float.PositiveInfinity,hi=float.NegativeInfinity,otherLo=lo,otherHi=hi;
                    foreach(var a in outline){float x=Vector3.Dot(n,a);lo=Mathf.Min(lo,x);hi=Mathf.Max(hi,x);}
                    float shift=Vector3.Dot(delta,n);
                    foreach(var b in other.outline){float x=shift+Vector3.Dot(n,b);otherLo=Mathf.Min(otherLo,x);otherHi=Mathf.Max(otherHi,x);}
                    if(hi+gap<=otherLo || otherHi+gap<=lo)return true;
                }
                return false;
            }
            return !Separated(outline) && !Separated(other.outline);
        }
    }
}
