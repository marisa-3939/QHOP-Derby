using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QHop.Sky
{
    // Triangles own their colours so turf, strata and road edges share one draw.
    public sealed class SkyMesh
    {
        readonly List<Vector3> v=new List<Vector3>();
        readonly List<Color> colors=new List<Color>();
        readonly List<int> indices=new List<int>();
        internal IReadOnlyList<Vector3> Points=>v;
        internal void Plant(SkyMesh part,Vector3 foot){
            int offset=v.Count;
            foreach(var p in part.v)v.Add(p+foot);
            colors.AddRange(part.colors);
            foreach(int i in part.indices)indices.Add(offset+i);
        }
        internal void Append(SkyMesh part){
            int offset=v.Count;
            v.AddRange(part.v);colors.AddRange(part.colors);
            foreach(int i in part.indices)indices.Add(offset+i);
        }
        // Cast through the emitted cliff facets, including the staggered bed folds.
        internal bool OuterHit(Vector3 origin,Vector3 direction,out Vector3 hit)
            =>OuterHit(v,origin,direction,out hit);
        internal static bool OuterHit(IReadOnlyList<Vector3> v,Vector3 origin,Vector3 direction,out Vector3 hit)
        {
            float farthest=-1;
            for(int i=0;i<v.Count;i+=3){
                var a=v[i];var e1=v[i+1]-a;var e2=v[i+2]-a;
                var h=Vector3.Cross(direction,e2);float det=Vector3.Dot(e1,h);
                if(Mathf.Abs(det)<.000001f)continue;
                var rel=origin-a;float u=Vector3.Dot(rel,h)/det;
                if(u<0 || u>1)continue;
                var q=Vector3.Cross(rel,e1);float w=Vector3.Dot(direction,q)/det;
                if(w<0 || u+w>1)continue;
                farthest=Mathf.Max(farthest,Vector3.Dot(e2,q)/det);
            }
            hit=origin+direction*farthest;return farthest>0;
        }
        public static Color Paint(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c.linear;}
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color tint) => Tri(a,b,c,tint,tint,tint);
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc)
        {
            int n=v.Count;v.Add(a);v.Add(b);v.Add(c);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            colors.Add(ca);colors.Add(cb);colors.Add(cc);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint)
        {Tri(a,b,c,tint);Tri(a,c,d,tint);}
        public void Beam(Vector3 a,Vector3 b,float radius,Color color)
        {
            Vector3 dir=(b-a).normalized;
            Vector3 x=Vector3.Cross(dir,Mathf.Abs(dir.y)>.9f?Vector3.forward:Vector3.up).normalized*radius;
            Vector3 y=Vector3.Cross(dir,x);
            Vector3[] corners={x+y,-x+y,-x-y,x-y};
            for(int i=0;i<4;i++){var u=corners[i];var w=corners[(i+1)%4];Quad(a+u,b+u,b+w,a+w,color);}
            Quad(b+corners[0],b+corners[1],b+corners[2],b+corners[3],color);
        }
        public GameObject Build(string name,Transform parent,Material mat)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(v);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
            go.AddComponent<SkyMeshLifetime>().mesh=mesh;return go;
        }
        public void Shard(Vector3 center,float size,Color stone,System.Random rng)
        {
            Vector3 top=center+Vector3.up*size*.67f,tip=center+new Vector3(.16f,-1.3f,-.15f)*size;
            var rim=new Vector3[5];
            for(int i=0;i<5;i++){
                float a=i*Mathf.PI*2/5,r=size*(.65f+.35f*(float)rng.NextDouble());
                rim[i]=center+new Vector3(r*Mathf.Cos(a),r*.17f*(float)rng.NextDouble(),r*Mathf.Sin(a)*.79f);
            }
            for(int i=0;i<5;i++){var a=rim[i];var b=rim[(i+1)%5];Tri(top,a,b,stone*(.9f+.08f*i));Tri(tip,b,a,stone*(.66f+.045f*i));}
        }
    }
    internal sealed class SkyMeshLifetime:MonoBehaviour
    {
        public Mesh mesh;
        internal void Release(){
            if(!mesh)return;
            if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);
            mesh=null;
        }
        void OnDestroy()=>Release();
    }
}
