using UnityEngine;
using System.Collections.Generic;

namespace QHop.Sky
{
    // A camera-independent XZ distance field. Only the narrow strip around each
    // sampled route segment needs updating. The saturated border also covers
    // points beyond either end of the generated course.
    internal sealed class SkyRouteHaze : MonoBehaviour
    {
        const float Cell=3f, Reach=132f;
        Texture2D field;
        Vector4 uv;
        Transform course;
        string routeHash;

        internal void SetRoute(HorseRoute route,Transform root,IReadOnlyList<Vector3> mountains){
            if(field && course==root && routeHash==route.Hash)return;
            course=root;
            int count=Mathf.CeilToInt(route.Length/6f);
            var path=new Vector2[count+1];
            for(int i=0;i<=count;i++){
                var p=route.Sample(route.Length*i/count).position;
                path[i]=new Vector2(p.x,p.z);
            }
            var min=path[0];var max=min;
            foreach(var p in path){min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            min-=Vector2.one*(Reach+Cell);max+=Vector2.one*(Reach+Cell);
            foreach(var m in mountains){
                var center=new Vector2(m.x,m.y);var margin=Vector2.one*(2.25f*m.z+Cell);
                min=Vector2.Min(min,center-margin);max=Vector2.Max(max,center+margin);
            }
            int width=Mathf.CeilToInt((max.x-min.x)/Cell),height=Mathf.CeilToInt((max.y-min.y)/Cell);
            var squared=new float[width*height];System.Array.Fill(squared,Reach*Reach);
            for(int i=1;i<path.Length;i++){
                var a=path[i-1];var b=path[i];var d=b-a;
                float invLengthSq=1f/Mathf.Max(d.sqrMagnitude,1e-8f);
                var lo=(Vector2.Min(a,b)-min-Vector2.one*Reach)/Cell;
                var hi=(Vector2.Max(a,b)-min+Vector2.one*Reach)/Cell;
                int x0=Mathf.Max(0,Mathf.FloorToInt(lo.x)),x1=Mathf.Min(width-1,Mathf.CeilToInt(hi.x));
                int z0=Mathf.Max(0,Mathf.FloorToInt(lo.y)),z1=Mathf.Min(height-1,Mathf.CeilToInt(hi.y));
                for(int z=z0;z<=z1;z++){
                    float dz=min.y+(z+.5f)*Cell-a.y;
                    for(int x=x0;x<=x1;x++){
                        float dx=min.x+(x+.5f)*Cell-a.x;
                        float t=Mathf.Clamp01((dx*d.x+dz*d.y)*invLengthSq);
                        float ex=dx-t*d.x,ez=dz-t*d.y;
                        int k=z*width+x;
                        squared[k]=Mathf.Min(squared[k],ex*ex+ez*ez);
                    }
                }
            }
            var pixels=new byte[squared.Length*2];
            for(int i=0;i<squared.Length;i++)pixels[2*i]=(byte)Mathf.RoundToInt(255*Mathf.Sqrt(squared[i])/Reach);
            foreach(var m in mountains){
                float extent=2.25f*m.z;
                int left=Mathf.Max(0,Mathf.FloorToInt((m.x-extent-min.x)/Cell));
                int bottom=Mathf.Max(0,Mathf.FloorToInt((m.y-extent-min.y)/Cell));
                int right=Mathf.Min(width,Mathf.CeilToInt((m.x+extent-min.x)/Cell));
                int top=Mathf.Min(height,Mathf.CeilToInt((m.y+extent-min.y)/Cell));
                for(int z=bottom;z<top;z++)for(int x=left;x<right;x++){
                    var offset=new Vector2(min.x+(x+.5f)*Cell-m.x,min.y+(z+.5f)*Cell-m.y);
                    float mask=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f*m.z,extent,offset.magnitude));
                    int k=2*(z*width+x)+1;
                    pixels[k]=(byte)Mathf.Max(pixels[k],Mathf.RoundToInt(mask*255));
                }
            }
            Release();
            field=new Texture2D(width,height,TextureFormat.RG16,false,true){
                name="Course lateral distance",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            field.SetPixelData(pixels,0);field.Apply(false,true);
            uv=new Vector4(min.x,min.y,1f/(width*Cell),1f/(height*Cell));
            routeHash=route.Hash;
        }

        internal bool Bind(Material material){
            if(!course || !field)return false;
            material.SetTexture("_RouteDistance",field);
            material.SetVector("_RouteUV",uv);
            material.SetMatrix("_WorldToRoute",course.worldToLocalMatrix);
            material.SetVector("_HazeRange",new Vector4(32f/Reach,1,.68f,0));
            return true;
        }
        void Release(){if(field){if(Application.isPlaying)Destroy(field);else DestroyImmediate(field);field=null;}}
        void OnDestroy()=>Release();
    }
}
