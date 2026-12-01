using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    // Plant on the rendered triangles, including the slopes added outside the original outline.
    internal sealed class MeadowGround
    {
        readonly SkyMesh mesh;
        readonly List<(Vector3 a,Vector3 b,Vector3 c)> faces=new List<(Vector3,Vector3,Vector3)>();
        public MeadowGround(SkyMesh mesh){this.mesh=mesh;}
        static float Cross(Vector3 a,Vector3 b)=>a.x*b.z-a.z*b.x;
        public void Face(Vector3 a,Vector3 b,Vector3 c,Color pigment){
            if(Mathf.Abs(Cross(b-a,c-a))<.00001f)return;
            faces.Add((a,b,c));mesh?.Tri(a,b,c,pigment);
        }
        public bool TryHeight(Vector3 p,out float height){
            foreach(var f in faces){
                var x=f.b-f.a;var z=f.c-f.a;var v=p-f.a;
                float det=Cross(x,z),u=Cross(v,z)/det,w=Cross(x,v)/det;
                if(u>=-.001f&&w>=-.001f&&u+w<=1.001f){height=f.a.y+x.y*u+z.y*w;return true;}
            }
            height=0;return false;
        }
        public float Height(Vector3 p){
            if(TryHeight(p,out float height))return height;
            throw new System.InvalidOperationException("Planting point falls outside meadow surface: "+p);
        }
        // Clip the tilled surface to the existing terrain triangles so square
        // fields follow the grade without cutting through a ridge or floating.
        internal void Patch(SkyMesh target,Vector3[] polygon,Color pigment,float offset=.026f,System.Func<Vector3,Color> shade=null){
            foreach(var face in faces){
                var points=new List<Vector3>{face.a,face.b,face.c};
                for(int edge=0;edge<polygon.Length && points.Count>0;edge++){
                    var a=polygon[edge];var d=polygon[(edge+1)%polygon.Length]-a;
                    var kept=new List<Vector3>();var prev=points[points.Count-1];float u=Cross(d,prev-a);
                    foreach(var p in points){
                        float v=Cross(d,p-a);
                        if((v>=0)!=(u>=0))kept.Add(Vector3.Lerp(prev,p,u/(u-v)));
                        if(v>=0)kept.Add(p);
                        prev=p;u=v;
                    }
                    points=kept;
                }
                var lift=Vector3.up*offset;
                for(int i=2;i<points.Count;i++){
                    var a=points[0];var b=points[i-1];var c=points[i];
                    if(shade==null)target.Tri(a+lift,b+lift,c+lift,pigment);
                    else target.Tri(a+lift,b+lift,c+lift,shade(a),shade(b),shade(c));
                }
            }
        }
        public float Foundation(Vector3[] corners,float center){
            // A small stone footing follows the slope under just the building.
            var baseRing=new Vector3[corners.Length*2];float top=center;
            for(int i=0;i<baseRing.Length;i++){
                var p=Vector3.Lerp(corners[i/2],corners[(i/2+1)%corners.Length],i%2*.5f);
                p.y=Height(p);baseRing[i]=p;top=Mathf.Max(top,p.y);
            }
            top+=.035f;var cap=SkyMesh.Paint("baac98");var wall=SkyMesh.Paint("9b9487");
            var middle=Vector3.zero;foreach(var corner in corners)middle+=corner;middle/=corners.Length;middle.y=top;
            for(int i=0;i<baseRing.Length;i++){
                int k=(i+1)%baseRing.Length;var a=baseRing[i];var b=baseRing[k];a.y=top;b.y=top;
                mesh.Tri(middle,b,a,cap);mesh.Quad(a,b,baseRing[k]-Vector3.up*.3f,baseRing[i]-Vector3.up*.3f,wall);
            }
            return top;
        }
    }
}
