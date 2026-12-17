using UnityEngine;

namespace QHop.Sky
{
    public sealed class SkyCourseObserver
    {
        public const int Trackside=2;
        public const float SideFov=34f, SideRange=53f;
        readonly float originalFov;
        public static readonly string[] Views={"Following","Left side","Trackside"};
        public Camera Spectator {get;}
        public float Distance {get;private set;}
        public int Mode {get;private set;}
        public float Length=>layout.route.Length;
        readonly SkyLayout layout;
        readonly SkyLandscape landscape;
        SkyObstacle selectedObstacle;
        float actionTime;
        public int ObstacleCount=>landscape.Obstacles.items.Count;
        public bool CanReplay=>selectedObstacle!=null && selectedObstacle.Dynamic;
        public SkyCourseObserver(SkyLayout layout,SkyLandscape landscape,Transform parent,Camera source){
            this.layout=layout;this.landscape=landscape;
            var lens=new GameObject("Spectator camera");lens.transform.SetParent(parent,false);
            Spectator=lens.AddComponent<Camera>();Spectator.enabled=false;
            originalFov=source.fieldOfView;Spectator.aspect=16f/9;
            Spectator.nearClipPlane=.15f;Spectator.farClipPlane=source.farClipPlane;
            Spectator.clearFlags=source.clearFlags;Spectator.backgroundColor=source.backgroundColor;
            SetMode(Trackside);
        }
        // The broadcast axis is perpendicular to the track even on bends.
        // Average the tangent over a few metres to avoid stepping between spline samples.
        internal static Pose SidePose(HorseRoute route,float metres,float range=SideRange,float lateral=0,Vector3? towerTip=null){
            float margin=Mathf.Min(12,range*.21f,route.Length*.18f);
            metres=Mathf.Clamp(metres,margin,route.Length-margin);
            var f=route.Sample(metres);
            var along=(route.Sample(metres+4).position-route.Sample(metres-4).position).normalized;
            var side=Vector3.Cross(Vector3.up,along).normalized;
            float pitch=18.5f*Mathf.Deg2Rad;
            var boom=side*Mathf.Cos(pitch)+Vector3.up*Mathf.Sin(pitch);
            var aim=f.position+side*lateral+Vector3.up*3.4f;
            var eye=aim+boom*range;
            // Translate the rig vertically without changing pitch or pack zoom.
            // Aim for 4.5% sky over the centred tower, then ease out near the edges.
            if(towerTip.HasValue && range>=SideRange){
                var delta=towerTip.Value-eye;
                float depth=-Vector3.Dot(delta,side);
                if(depth>0){
                    float offset=Mathf.Abs(Vector3.Dot(delta,along))/depth;
                    float blend=Mathf.SmoothStep(1,0,Mathf.InverseLerp(.38f,.74f,offset));
                    float slope=Mathf.Tan(pitch-Mathf.Atan(.91f*Mathf.Tan(SideFov*.5f*Mathf.Deg2Rad)));
                    eye.y+=blend*Mathf.Clamp(delta.y+depth*slope,0,4.8f);
                }
            }
            return new Pose(eye,Quaternion.LookRotation(-boom));
        }
        internal static Pose Pose(HorseRoute route,float metres,int mode,Vector3? towerTip=null){
            if(mode==Trackside)return SidePose(route,metres,towerTip:towerTip);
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
            Spectator.fieldOfView=Mode==Trackside?SideFov:originalFov;
            landscape.IndexSightlines(Mode,Spectator.fieldOfView,Spectator.aspect);
            PlaceCamera();
        }
        void PlaceCamera(){
            var pose=Pose(layout.route,Distance,Mode,landscape.towerTip);
            Spectator.transform.SetPositionAndRotation(pose.position,pose.rotation);
            landscape.ScrubIslands(Distance);
        }
        public void Seek(float s){
            selectedObstacle=null;
            Distance=Mathf.Clamp(s,0,Length);
            PlaceCamera();
            landscape.Obstacles.Scrub(Distance);
        }

        // Both the editor and the preview player tour the same stops. Keep
        // the lens still during a demonstration, even when changing angles.
        public void VisitObstacle(bool previous=false){
            var list=landscape.Obstacles.items;
            if(list.Count==0)return;
            float Stop(SkyObstacle h)=>h.station+(h.Dynamic && !h.High?5.5f:0f);
            var selected=previous
                ? list.FindLast(h=>Stop(h)<Distance-.1f) ?? list[list.Count-1]
                : list.Find(h=>Stop(h)>Distance+.1f) ?? list[0];
            Seek(Stop(selected));
            selectedObstacle=selected;
            ReplayObstacle();
        }
        public void ReplayObstacle(){
            if(!CanReplay)return;
            actionTime=-.45f;
            selectedObstacle.Sample(actionTime);
        }
        public bool TickObstacle(float dt){
            if(!CanReplay)return false;
            float end=selectedObstacle.Baked?3.35f:SkyObstacle.Warning+(selectedObstacle.High?SkyObstacle.Drop:SkyObstacle.Rise)+1f;
            if(actionTime>=end)return false;
            actionTime+=dt;
            selectedObstacle.Sample(actionTime);
            return true;
        }
    }
}
