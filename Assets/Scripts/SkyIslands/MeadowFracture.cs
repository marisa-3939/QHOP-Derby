using UnityEngine;

namespace QHop.Sky
{
    // Sample each bedding course along its length. Stagger consecutive courses
    // by half a face, then join them across the shorter diagonal in world space.
    internal static class MeadowFracture
    {
        public static Vector3[] Course(Vector3[] line, float spacing, bool closed, bool stagger)
        {
            int segments=closed?line.Length:line.Length-1;
            var ends=new float[segments+1];
            for(int i=0;i<segments;i++)
                ends[i+1]=ends[i]+Vector3.Distance(line[i],line[(i+1)%line.Length]);
            float length=ends[segments];
            int count=Mathf.Max(closed?5:1,Mathf.RoundToInt(length/spacing));
            int extra=stagger&&!closed?1:0;
            var ring=new Vector3[count+(closed?0:1)+extra];
            int segment=0;
            for(int i=0;i<ring.Length;i++){
                float offset=stagger?(closed?.5f:-.5f):0;
                float distance=Mathf.Clamp01((i+offset)/count)*length;
                while(segment<segments-1 && ends[segment+1]<distance)segment++;
                float t=Mathf.InverseLerp(ends[segment],ends[segment+1],distance);
                ring[i]=Vector3.Lerp(line[segment],line[(segment+1)%line.Length],t);
            }
            return ring;
        }

        public static void Join(SkyMesh mesh,Vector3[] top,Vector3[] bottom,bool closed,Color pigment)
        {
            int m=closed?top.Length:top.Length-1, n=closed?bottom.Length:bottom.Length-1;
            int i=0,j=0;
            // Start a closed zipper at neighboring vertices, including when the
            // lower course has fewer corners or straddles the angular seam.
            int start=0;
            if(closed){
                for(int k=1;k<n;k++)
                    if((top[0]-bottom[k]).sqrMagnitude<(top[0]-bottom[start]).sqrMagnitude)start=k;
            }
            while(i<m || j<n){
                var a=top[i%top.Length];var b=bottom[(start+j)%bottom.Length];
                var c=top[(i+1)%top.Length];var d=bottom[(start+j+1)%bottom.Length];
                bool advanceTop=j==n || (i<m && (c-b).sqrMagnitude<(a-d).sqrMagnitude);
                var corner=advanceTop?c:d;
                var center=(a+b+corner)/3f;
                float tint=1f+.12f*Mathf.Sin(.73f*center.x+.53f*center.z+.41f*center.y);
                if(advanceTop){mesh.Tri(a,c,b,pigment*tint);i++;}
                else{mesh.Tri(a,d,b,pigment*tint);j++;}
            }
        }
    }
}
