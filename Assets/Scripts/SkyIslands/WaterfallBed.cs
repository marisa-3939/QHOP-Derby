using UnityEngine;

namespace QHop.Sky
{
    // Maximum bed elevation under each small patch of the outlet. Clipping the
    // rendered triangles catches narrow ledges between the streamlines as well.
    internal sealed class WaterfallBed
    {
        internal const float Step=.16f;
        readonly float[,] heights;
        readonly float lane;
        readonly Vector3 lip,side,forward;
        readonly Vector3[] left=new Vector3[10],right=new Vector3[10];
        public WaterfallBed(Vector3 lip,Vector3 side,Vector3 forward,float width,int strips,float reach,params SkyMesh[] terrain){
            this.lip=lip;this.side=side;this.forward=forward;lane=width/strips;
            heights=new float[Mathf.CeilToInt(reach/Step),strips];
            for(int i=0;i<heights.GetLength(0);i++)
                for(int j=0;j<strips;j++)heights[i,j]=float.NegativeInfinity;
            foreach(var part in terrain){
                var verts=part.Points;
                for(int k=0;k<verts.Count;k+=3)Raster(Project(verts[k]),Project(verts[k+1]),Project(verts[k+2]));
            }
        }
        Vector3 Project(Vector3 p){
            var offset=p-lip;
            return new Vector3(Vector3.Dot(offset,forward),p.y,Vector3.Dot(offset,side));
        }
        // Clip a triangle in outlet coordinates, retaining interpolated elevation.
        static int Clip(Vector3[] src,int count,Vector3[] dst,int axis,float bound,float sign){
            if(count==0)return 0;
            int n=0;var a=src[count-1];float da=(a[axis]-bound)*sign;
            for(int i=0;i<count;i++){
                var b=src[i];float db=(b[axis]-bound)*sign;
                if((da<0)!=(db<0))dst[n++]=Vector3.LerpUnclamped(a,b,da/(da-db));
                if(db>=0)dst[n++]=b;
                a=b;da=db;
            }
            return n;
        }
        void Raster(Vector3 a,Vector3 b,Vector3 c){
            var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
            int rows=heights.GetLength(0),strips=heights.GetLength(1);
            if(hi.x<0 || lo.x>=rows*Step || hi.z<0 || lo.z>=lane*strips)return;
            int i0=Mathf.Max(0,Mathf.FloorToInt(lo.x/Step)),i1=Mathf.Min(rows-1,Mathf.FloorToInt(hi.x/Step));
            int j0=Mathf.Max(0,Mathf.FloorToInt(lo.z/lane)),j1=Mathf.Min(strips-1,Mathf.FloorToInt(hi.z/lane));
            for(int i=i0;i<=i1;i++)for(int j=j0;j<=j1;j++){
                left[0]=a;left[1]=b;left[2]=c;
                int n=Clip(left,3,right,0,i*Step,1);
                n=Clip(right,n,left,0,(i+1)*Step,-1);
                n=Clip(left,n,right,2,j*lane,1);
                n=Clip(right,n,left,2,(j+1)*lane,-1);
                for(int k=0;k<n;k++)heights[i,j]=Mathf.Max(heights[i,j],left[k].y);
            }
        }
        internal float Support(int row,int j,float forwardSkin){
            float high=float.NegativeInfinity;
            int end=Mathf.Min(heights.GetLength(0)-1,row+Mathf.CeilToInt(forwardSkin/Step));
            for(int i=Mathf.Max(0,row-1);i<=end;i++)
                for(int k=Mathf.Max(0,j-1);k<=Mathf.Min(heights.GetLength(1)-1,j);k++)
                    high=Mathf.Max(high,heights[i,k]);
            return high;
        }
    }
}
