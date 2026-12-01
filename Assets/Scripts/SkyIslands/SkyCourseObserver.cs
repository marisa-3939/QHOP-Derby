using UnityEngine;

namespace QHop.Sky
{
    public sealed class SkyCourseObserver
    {
        public static readonly string[] Views={"Following","Left side","Right side"};
        public Camera Spectator {get;}
        public float Distance {get;private set;}
        public int Mode {get;private set;}
        public float Length=>layout.route.Length;
        readonly SkyLayout layout;
        readonly SkyLandscape landscape;
        public SkyCourseObserver(SkyLayout layout,SkyLandscape landscape,Transform parent,Camera source){
            this.layout=layout;this.landscape=landscape;
            var lens=new GameObject("Spectator camera");lens.transform.SetParent(parent,false);
            Spectator=lens.AddComponent<Camera>();Spectator.enabled=false;
            Spectator.fieldOfView=source.fieldOfView;Spectator.aspect=16f/9;
            Spectator.nearClipPlane=.15f;Spectator.farClipPlane=source.farClipPlane;
            Spectator.clearFlags=source.clearFlags;Spectator.backgroundColor=source.backgroundColor;
            SetMode(0);
        }
        internal static Pose Pose(HorseRoute route,float metres,int mode){
            var f=route.Sample(metres);var side=mode==1?-1:1;
            var eye=mode==0?f.position-f.tangent*20+f.right*6+Vector3.up*7:
                f.position+f.right*(28*side)-f.tangent*8+Vector3.up*9;
            var aim=mode==0?f.position+f.tangent*13+Vector3.up*2:f.position-f.right*(11*side)+Vector3.up*3;
            return new Pose(eye,Quaternion.LookRotation(aim-eye));
        }
        internal void SetAspect(float aspect){
            if(Mathf.Abs(Spectator.aspect-aspect)<.001f || aspect<=0)return;
            Spectator.aspect=aspect;SetMode(Mode);
        }
        public void SetMode(int mode){
            Mode=Mathf.Clamp(mode,0,Views.Length-1);
            landscape.IndexSightlines(Mode,Spectator.fieldOfView,Spectator.aspect);
            Seek(Distance);
        }
        public void Seek(float s){
            Distance=Mathf.Clamp(s,0,Length);
            var pose=Pose(layout.route,Distance,Mode);
            Spectator.transform.SetPositionAndRotation(pose.position,pose.rotation);
            landscape.ScrubIslands(Distance);
        }
    }
}
