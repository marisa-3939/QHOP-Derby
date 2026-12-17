using UnityEngine;
using UnityEngine.Rendering;

namespace QHop.Sky
{
    // One generated world can be viewed by two cameras in different districts.
    // Resolve the light for the active lens, including manual Camera.Render calls.
    [ExecuteAlways]
    internal sealed class SkyCourseLight : MonoBehaviour
    {
        internal SkyDerby game;
        struct Palette
        {
            public Color high, horizon, cloud, shade, sun;
            public Vector4 weather;
            public Palette(string high,string horizon,string cloud,string shade,string sun,float elevation,float bearing,float power,float mist){
                this.high=SkyMesh.Paint(high);
                this.horizon=SkyMesh.Paint(horizon);
                this.cloud=SkyMesh.Paint(cloud);
                this.shade=SkyMesh.Paint(shade);
                this.sun=SkyMesh.Paint(sun);
                weather=new Vector4(elevation,bearing,power,mist);
            }
            public static Palette Mix(Palette a,Palette b,float t)=>new Palette{
                high=Color.Lerp(a.high,b.high,t),horizon=Color.Lerp(a.horizon,b.horizon,t),
                cloud=Color.Lerp(a.cloud,b.cloud,t),shade=Color.Lerp(a.shade,b.shade,t),
                sun=Color.Lerp(a.sun,b.sun,t),weather=Vector4.Lerp(a.weather,b.weather,t)
            };
        }

        // In SkyBiome.Climate order. Light colours blend in linear space.
        static readonly Palette[] skies={
            new Palette("439fe4","c3edfb","fff9e8","a2b6cf","fff1d3",41,-48,1.35f,.60f),
            new Palette("679fcd","ffdb9a","fff2cf","b29bb7","ffcf91",24,-63,1.63f,.64f),
            new Palette("578fd2","cae5ff","fff6f2","93aee2","ffede1",29,-49,1.28f,.69f),
            new Palette("3aacc0","cbefdb","fffbd8","86b6b8","fff1bb",36,-30,1.43f,.68f),
            new Palette("737dba","ffb074","ffe6aa","968bb6","ffbb79",19,-55,1.72f,.59f),
            new Palette("8f96da","ffcccb","fff0db","a19dcd","ffdbb4",28,-42,1.51f,.56f)
        };
        static readonly int high=Shader.PropertyToID("_CourseZenith"),horizon=Shader.PropertyToID("_CourseHorizon"),
            cloud=Shader.PropertyToID("_CourseCloud"),shade=Shader.PropertyToID("_CourseShade"),
            key=Shader.PropertyToID("_CourseSun");
        Light sun;
        Quaternion savedRotation;
        Color savedColor;
        float savedIntensity;
        Camera activeLens;

        Palette Sample(float s){
            var zones=game.Layout.zones;
            var sky=skies[(int)zones[0].theme.season];
            for(int i=1;i<zones.Count;i++){
                var z=zones[i];
                float reach=Mathf.Min(40/game.Layout.MetresPerUnit,.38f*Mathf.Min(z.end-z.start,z.start-zones[i-1].start));
                if(s<z.start-reach)break;
                var next=skies[(int)z.theme.season];
                if(s<z.start+reach)return Palette.Mix(sky,next,Mathf.SmoothStep(0,1,Mathf.InverseLerp(z.start-reach,z.start+reach,s)));
                sky=next;
            }
            return sky;
        }
        void OnEnable(){
            RenderPipelineManager.beginCameraRendering+=Begin;
            RenderPipelineManager.endCameraRendering+=End;
        }
        void OnDisable(){
            RenderPipelineManager.beginCameraRendering-=Begin;
            RenderPipelineManager.endCameraRendering-=End;
            if(activeLens)Restore();
        }
        void Begin(ScriptableRenderContext context,Camera lens){
            if(!game || game.Layout==null || (lens!=game.view && lens!=game.Observer?.Spectator))return;
            var route=game.Layout.route;
            var eye=transform.InverseTransformPoint(lens.transform.position+lens.transform.forward*12);
            var frame=route.Project(eye,0,route.Length);
            var p=lens.orthographic?skies[0]:Sample(frame.s);
            var rotation=Quaternion.Euler(p.weather.x,p.weather.y,0);
            sun=RenderSettings.sun;
            if(sun){
                savedColor=sun.color;savedIntensity=sun.intensity;savedRotation=sun.transform.rotation;
                sun.transform.rotation=rotation;sun.color=p.sun.gamma;sun.intensity=p.weather.z;
            }
            activeLens=lens;
            Shader.SetGlobalVector(high,p.high);
            Shader.SetGlobalVector(horizon,p.horizon);
            Shader.SetGlobalVector(cloud,p.cloud);
            Shader.SetGlobalVector(shade,p.shade);
            Vector4 direction=rotation*Vector3.back;
            direction.w=p.weather.w;
            Shader.SetGlobalVector(key,direction);
        }
        void End(ScriptableRenderContext context,Camera lens){
            if(lens==activeLens)Restore();
        }
        void Restore(){
            if(sun){
                sun.transform.rotation=savedRotation;sun.color=savedColor;sun.intensity=savedIntensity;
            }
            Shader.SetGlobalVector(key,Vector4.zero);
            activeLens=null;
        }
    }
}
