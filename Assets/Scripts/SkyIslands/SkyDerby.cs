using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace QHop.Sky
{
    public sealed class SkyDerby:MonoBehaviour
    {
        public int routeSeed=3939,scenerySeed=817;
        public SkyBiome[] themes;
        public bool configurablePreview;
        [NonSerialized] public List<SkyBiome> priority=new List<SkyBiome>();
        [NonSerialized] public float reviewLength;
        readonly List<SkyBiome> draftPriority=new List<SkyBiome>();
        bool showBuilder;
        public void DrawPreviewSettings(bool chinese,Action rebuild,Action<float> jump,bool validSeeds=true){
            if(!configurablePreview)return;
            GUILayout.BeginHorizontal();
            foreach(var t in themes){
                if(!t.Seasonal || draftPriority.Contains(t))continue;
                if(GUILayout.Button("+ "+t.title))draftPriority.Add(t);
            }
            GUILayout.EndHorizontal();
            for(int i=0;i<draftPriority.Count;i++){
                GUILayout.BeginHorizontal();
                GUILayout.Label((i+1)+". "+draftPriority[i].title);
                int target=i;
                if(i>0 && GUILayout.Button("▲",GUILayout.Width(36)))target=i-1;
                if(i+1<draftPriority.Count && GUILayout.Button("▼",GUILayout.Width(36)))target=i+1;
                bool remove=GUILayout.Button("×",GUILayout.Width(36));
                GUILayout.EndHorizontal();
                if(remove){draftPriority.RemoveAt(i);break;}
                if(target!=i){(draftPriority[i],draftPriority[target])=(draftPriority[target],draftPriority[i]);break;}
            }
            var enabled=GUI.enabled;GUI.enabled=enabled && validSeeds;
            if(GUILayout.Button(chinese?"应用种子与优先级 · 重新生成":"Apply seeds and priority")){
                priority=new List<SkyBiome>(draftPriority);rebuild();
            }
            GUI.enabled=enabled;
            if(Layout==null)return;
            foreach(var z in Layout.zones)
                if(GUILayout.Button($"{z.theme.title}   {z.start:0} – {z.end:0} m"))jump((z.start+z.end)*.5f);
        }
        [Min(0), Tooltip("Positive values use the listed themes in order, with this many metres per theme. Zero uses the seeded seasonal layout.")]
        public float orderedSectionMetres;
        public GameObject lodge,jockey,horse;
        public Material facets,skin;
        public Material[] silks,coats;
        public Camera view;
        public SkyLayout Layout{get;private set;}
        public float Distance{get;private set;}
        public float speed=8;
        public bool playing=true;
        public int cameraMode,selected=3;
        public SkyRider[] Riders{get;private set;}
        SkyLandscape landscape;
        SkyWindmill[] windmills=Array.Empty<SkyWindmill>();
        public bool HasWindmills=>windmills.Length>0;
        public void SetSceneryTime(double seconds){
            foreach(var mill in windmills)mill.Sample(seconds);
        }
        internal SkyLandscape Landscape=>landscape;
        Transform world;
        Transform[] mounts;
        string roadInput,sceneryInput;
        bool hideHud;
        internal int recordingSide;
        internal float recordingHeight;
        public bool overview;
        public bool scenic;
        int nextMeadowView;
        float previousTimeScale;
        UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline;
        float priorShadowDistance;
        bool priorFog;
        SkyRouteHaze routeHaze;
        void OnEnable(){
            previousTimeScale=Time.timeScale;
            priorFog=RenderSettings.fog;RenderSettings.fog=false;
            if(routeHaze)routeHaze.enabled=true;
            pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if(pipeline){priorShadowDistance=pipeline.shadowDistance;pipeline.shadowDistance=120;}
        }
        void OnDisable(){RenderSettings.fog=priorFog;if(routeHaze)routeHaze.enabled=false;Time.timeScale=previousTimeScale;if(pipeline)pipeline.shadowDistance=priorShadowDistance;}
        public SkyCourseObserver Observer {get;private set;}
        bool reviewRace,followObserver,editingSeed;
        Pose freePose;
        void Start(){
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-skyReviewSeed");
            if(Array.IndexOf(args,"-skyReview")>=0 && index>=0 && index+1<args.Length && int.TryParse(args[index+1],out int seed))scenerySeed=seed;
            reviewRace=Array.IndexOf(args,"-skyReview")>=0;
            if(reviewRace){
                int ranked=Array.IndexOf(args,"-skyPriority");
                if(ranked>=0 && ranked+1<args.Length)
                    foreach(var title in args[ranked+1].Split(',')){
                        var theme=Array.Find(themes,t=>string.Equals(t.title,title,StringComparison.OrdinalIgnoreCase));
                        if(theme && theme.Seasonal && !priority.Contains(theme))priority.Add(theme);
                    }
                if(Array.IndexOf(args,"-skyLongReview")>=0)reviewLength=6000;
                if(Array.IndexOf(args,"-skyBaseline")>=0)themes=themes.Where(t=>!t.Cultural).ToArray();
            }
            Rebuild();
        }
        void GenerateTerrain(){
            var clock=System.Diagnostics.Stopwatch.StartNew();
            world=new GameObject("Generated sky course").transform;world.SetParent(transform,false);
            Layout=new SkyLayout(routeSeed,scenerySeed,themes,orderedSectionMetres,priority,reviewLength);
            landscape=new SkyLandscape(Layout,world,facets,scenerySeed,lodge);Clouds();
            windmills=world.GetComponentsInChildren<SkyWindmill>(true);
            Debug.Log($"SKY_GENERATED metres={Layout.route.Length:F1} ms={clock.ElapsedMilliseconds}");
        }
        public void CloseObservation(){
            Observer=null;
            windmills=Array.Empty<SkyWindmill>();
            if(!world)return;
            if(Application.isPlaying){world.gameObject.SetActive(false);Destroy(world.gameObject);}
            else{
                foreach(var part in world.GetComponentsInChildren<SkyMeshLifetime>(true))part.Release();
                DestroyImmediate(world.gameObject);
            }
            world=null;
        }
        public void OpenObservation(){
            CloseObservation();
            GenerateTerrain();
            Observer=new SkyCourseObserver(Layout,landscape,world,view);
            Observer.Spectator.gameObject.AddComponent<SkyRouteHaze>().SetRoute(Layout.route,world,landscape.mountainHazeAreas);
            if(!Application.isPlaying){
                foreach(var t in world.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags|=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
                world.gameObject.hideFlags|=HideFlags.HideInHierarchy;
                return;
            }
            if(!view.TryGetComponent(out routeHaze))routeHaze=view.gameObject.AddComponent<SkyRouteHaze>();
            routeHaze.SetRoute(Layout.route,world,landscape.mountainHazeAreas);playing=false;followObserver=false;Distance=0;
            var p=Layout.route.Sample(0);
            view.transform.SetPositionAndRotation(p.position+p.right*42-p.tangent*23+Vector3.up*22,
                Quaternion.LookRotation(-p.right*42+p.tangent*35-Vector3.up*20));
            roadInput=routeSeed.ToString();sceneryInput=scenerySeed.ToString();
        }
        public void Rebuild()
        {
            if(!reviewRace){OpenObservation();return;}
            CloseObservation();GenerateTerrain();
            if(!routeHaze && !view.TryGetComponent(out routeHaze))routeHaze=view.gameObject.AddComponent<SkyRouteHaze>();
            routeHaze.SetRoute(Layout.route,world,landscape.mountainHazeAreas);
            Riders=new SkyRider[8];mounts=new Transform[8];
            nextMeadowView=0;Distance=0;
            for(int i=0;i<8;i++)
            {
                var m=new GameObject("Entrant "+(i+1)).transform;m.SetParent(world,false);mounts[i]=m;
                var shadow=new SkyMesh();
                for(int j=0;j<20;j++){
                    Vector3 At(int k)=>new Vector3(.46f*Mathf.Cos(k*Mathf.PI/10),.022f,1.05f*Mathf.Sin(k*Mathf.PI/10));
                    shadow.Tri(Vector3.up*.022f,At(j),At(j+1),SkyMesh.Paint("9b7957"));
                }
                shadow.Build("Contact shadow",m,facets);
                var visual=Instantiate(horse,m).transform;
                var sk=visual.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones=sk.bones.Where(b=>b).GroupBy(b=>b.name).ToDictionary(g=>g.Key,g=>g.First());
                float scale=1.5f/Mathf.Max(.01f,bones["ForeThigh.L"].position.y-sk.bounds.min.y);
                visual.localScale=Vector3.one*scale;
                if(bones["ForeThigh.L"].position.z<bones["BackThigh.L"].position.z)visual.localRotation=Quaternion.Euler(0,180,0);
                visual.position+=Vector3.up*(.02f-sk.bounds.min.y);
                Vector3 center=(bones["Chest"].position+bones["Pelvis"].position)*.5f;
                visual.position-=Vector3.forward*center.z;
                var mats=sk.sharedMaterials;mats[0]=coats[i];sk.sharedMaterials=mats;
                var seat=(bones["Chest"].position+bones["Pelvis"].position)*.5f+Vector3.up*.30f;
                Riders[i]=m.gameObject.AddComponent<SkyRider>();Riders[i].Setup(m,seat,jockey,silks[i],skin,scenerySeed+i*391);
                var num=new GameObject("Silk number").AddComponent<TextMesh>();num.transform.SetParent(Riders[i].SeatBody,false);
                num.text=(i+1).ToString();num.anchor=TextAnchor.MiddleCenter;num.alignment=TextAlignment.Center;num.characterSize=.115f;num.fontSize=48;num.transform.localPosition=new Vector3(0,.36f,-.16f);
            }
            roadInput=routeSeed.ToString();sceneryInput=scenerySeed.ToString();
            Seek(0);
        }
        void Clouds()
        {
            var random=new System.Random(scenerySeed^91873);
            var mesh=new SkyMesh();
            for(int i=0;i<Layout.route.Length/8;i++)
            {
                float station=(float)random.NextDouble()*Layout.route.Length;
                var p=Layout.route.Sample(station);
                float x=(float)random.NextDouble()*560-280;
                var pos=p.position+p.right*x+Vector3.down*(32+(float)random.NextDouble()*28);
                if(Layout.Theme(station,out _,out _).kingdom)continue;
                for(int j=0;j<3;j++){
                    float rad=9+(float)random.NextDouble()*18;
                    Vector3 c=pos+p.right*j*10;
                    var color=SkyMesh.Paint(j%2==0?"e8f2f6":"d5e6f1");
                    for(int k=0;k<9;k++){
                        Vector3 Rim(int n,float r)=>c+new Vector3(Mathf.Cos(n*2*Mathf.PI/9)*rad*r,0,Mathf.Sin(n*2*Mathf.PI/9)*rad*r*.76f);
                        var top=c+Vector3.up*rad*.34f;
                        mesh.Tri(top,Rim(k,.7f)+Vector3.up*rad*.23f,Rim(k+1,.7f)+Vector3.up*rad*.23f,color);
                        mesh.Quad(Rim(k,.7f)+Vector3.up*rad*.23f,Rim(k+1,.7f)+Vector3.up*rad*.23f,Rim(k+1,1),Rim(k,1),color*.94f);
                        mesh.Tri(Rim(k,1),Rim(k+1,1),c-Vector3.up*rad*.22f,color*.82f);
                    }
                }
            }
            mesh.Build("Cloud banks",world,facets);
        }
        public void Seek(float metres)
        {
            Distance=Mathf.Clamp(metres,0,Layout.route.Length);
            if(Observer!=null){Observer.Seek(Distance);return;}
            PositionPack(true);CameraPose();landscape.Reveal(view,0,true);
        }
        void PositionPack(bool snap)
        {
            var route=Layout.route;
            for(int i=0;i<8;i++){
                float stagger=(i%3)*1.25f*Mathf.Clamp01(Distance/18)*Mathf.Clamp01((route.Length-Distance)/18);
                var p=route.Sample(Distance-stagger);var pos=p.position+p.right*((i-3.5f)*2.75f);
                var rot=Quaternion.LookRotation(p.tangent);
                var rb=mounts[i].GetComponent<Rigidbody>();
                if(snap){rb.position=pos;rb.rotation=rot;mounts[i].SetPositionAndRotation(pos,rot);Riders[i].ResetPose();}
                else{rb.MovePosition(pos);rb.MoveRotation(rot);}
            }
        }
        void FixedUpdate()
        {
            if(Layout==null||!playing||Observer!=null)return;
            Distance=Mathf.Min(Layout.route.Length,Distance+speed*Time.fixedDeltaTime);PositionPack(false);
            foreach(var rider in Riders)rider.Tick(Time.fixedDeltaTime);
            if(Distance>=Layout.route.Length)playing=false;
        }
        void CameraPose()
        {
            var p=Layout.route.Sample(Distance);
            Shader.SetGlobalFloat("_SkyMapView",overview?1:0);
            view.orthographic=overview;
            if(overview){
                var pts=Layout.route.Definition.points;var b=new Bounds(pts[0],Vector3.zero);foreach(var v in pts)b.Encapsulate(v);
                view.orthographicSize=Mathf.Max(b.size.z*.55f+60,(b.size.x+160)/(2*view.aspect));view.farClipPlane=Mathf.Max(3000,b.size.magnitude+1800);
                view.transform.SetPositionAndRotation(b.center+Vector3.up*1700,Quaternion.Euler(90,0,0));return;
            }
            view.farClipPlane=Layout.route.Length+230;
            Vector3 target=p.position+Vector3.up*1.4f;
            if(cameraMode==1)target+=p.right*((selected-3.5f)*2.75f);
            Vector3 eye=cameraMode==1?target+p.right*3.4f-p.tangent*2.8f+Vector3.up*1.35f:
                target+p.right*14-p.tangent*21+Vector3.up*10.5f;
            if(cameraMode==1){
                target=Riders[selected].SeatBody.position;
                eye=target+p.right*.85f-p.tangent*3.4f+Vector3.up*1.25f;
            }
            if(scenic||cameraMode==2){eye=p.position+p.right*51-p.tangent*27+Vector3.up*14;target=p.position+Vector3.up*1.8f;}
            if((scenic||cameraMode==2)&&Layout.Theme(Distance,out _,out _).kingdom){
                eye=p.position+p.right*26-p.tangent*31+Vector3.up*18;
                target=p.position-p.right*15+p.tangent*8+Vector3.up*2;
            }
            if(recordingSide!=0){
                eye=p.position+p.right*(28*recordingSide)-p.tangent*8+Vector3.up*recordingHeight;
                target=p.position-p.right*(11*recordingSide)+Vector3.up*3.5f;
            }
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target+p.tangent*(cameraMode==1?.1f:6)-eye));
        }
        void ToggleObserver(){
            if(!followObserver)freePose=new Pose(view.transform.position,view.transform.rotation);
            else view.transform.SetPositionAndRotation(freePose.position,freePose.rotation);
            followObserver=!followObserver;
        }
        void ObserveInput(){
            if(editingSeed)return;
            if(Input.GetKeyDown(KeyCode.F))ToggleObserver();
            if(Input.GetKeyDown(KeyCode.C))Observer.SetMode((Observer.Mode+1)%3);
            if(Input.GetKeyDown(KeyCode.Space))playing=!playing;
            if(followObserver || GUIUtility.hotControl!=0)return;
            var eye=view.transform;
            if(Input.GetMouseButton(1)){
                float pitch=Mathf.DeltaAngle(0,eye.eulerAngles.x)-Input.GetAxisRaw("Mouse Y")*2;
                eye.rotation=Quaternion.Euler(Mathf.Clamp(pitch,-88,88),eye.eulerAngles.y+Input.GetAxisRaw("Mouse X")*2,0);
            }
            float Key(KeyCode k)=>Input.GetKey(k)?1:0;
            var motion=eye.forward*(Key(KeyCode.W)-Key(KeyCode.S))+eye.right*(Key(KeyCode.D)-Key(KeyCode.A))+
                Vector3.up*(Key(KeyCode.E)-Key(KeyCode.Q));
            eye.position+=motion.normalized*(Input.GetKey(KeyCode.LeftShift)?96:25)*Time.unscaledDeltaTime;
        }
        void LateUpdate(){if(Layout==null)return;
            SetSceneryTime(Time.timeAsDouble);
            if(Observer!=null){
                Observer.SetAspect(view.aspect);
                if(playing){Seek(Distance+speed*Time.unscaledDeltaTime);if(Distance>=Observer.Length)playing=false;}
                if(followObserver)view.transform.SetPositionAndRotation(Observer.Spectator.transform.position,Observer.Spectator.transform.rotation);
                return;
            }
            CameraPose();landscape.Reveal(view,playing?Time.deltaTime:0,false);}
        void Update()
        {
            if(Observer!=null){
                if(Input.GetKeyDown(KeyCode.H))hideHud=!hideHud;
                ObserveInput();return;
            }
            Time.timeScale=playing?1:0;
            if(Input.GetKeyDown(KeyCode.H))hideHud=!hideHud;
            if(GUIUtility.keyboardControl!=0||Layout==null)return;
            if(Input.GetKeyDown(KeyCode.G)){
                var meadows=Layout.zones.Where(z=>z.theme.kingdom).ToArray();
                var zone=meadows.Length>0?meadows[nextMeadowView++%meadows.Length]:Layout.zones[0];
                cameraMode=2;Seek(Mathf.Lerp(zone.start,zone.end,.44f));
            }
            if(Input.GetKeyDown(KeyCode.Space))playing=!playing;
            if(Input.GetKeyDown(KeyCode.C)) SwitchView();
            if(Input.GetKeyDown(KeyCode.R))Seek(0);
            for(int i=0;i<8;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i)){selected=i;cameraMode=1;CameraPose();landscape.Reveal(view,0,true);}
        }
        void SwitchView(){cameraMode=(cameraMode+1)%3;CameraPose();landscape.Reveal(view,0,true);}
        void OnGUI()
        {
            if(hideHud||Layout==null)return;
            GUILayout.BeginArea(new Rect(14,14,550,showBuilder?545:Observer!=null?174:116),GUI.skin.box);
            GUILayout.BeginHorizontal();GUILayout.Label("Course");GUI.SetNextControlName("CourseSeed");roadInput=GUILayout.TextField(roadInput,12,GUILayout.Width(72));
            if(GUILayout.Button("Roll")){routeSeed=Guid.NewGuid().GetHashCode();Rebuild();}
            GUILayout.Label("Scenery");GUI.SetNextControlName("ScenerySeed");sceneryInput=GUILayout.TextField(sceneryInput,12,GUILayout.Width(72));
            if(GUILayout.Button("Roll")){scenerySeed=Guid.NewGuid().GetHashCode();Rebuild();}
            if(GUILayout.Button("Apply")&&int.TryParse(roadInput,out int a)&&int.TryParse(sceneryInput,out int b)){routeSeed=a;scenerySeed=b;Rebuild();}
            GUILayout.EndHorizontal();GUILayout.BeginHorizontal();
            if(GUILayout.Button(playing?"Pause":"Play")){if(Distance>=Layout.route.Length)Seek(0);playing=!playing;}
            if(GUILayout.Button("Restart"))Seek(0);
            if(Observer==null){if(GUILayout.Button("Camera"))SwitchView();}
            else{
                if(GUILayout.Button(followObserver?"Return to free view":"Look through spectator"))ToggleObserver();
                if(GUILayout.Button(SkyCourseObserver.Views[Observer.Mode]))Observer.SetMode((Observer.Mode+1)%3);
            }
            if(GUILayout.Button(speed.ToString("0")+" m/s"))speed=speed==8?24:speed==24?64:8;
            GUILayout.Label($"{Distance:0} / {Layout.route.Length:0} m");GUILayout.EndHorizontal();
            if(configurablePreview && Observer!=null){
                if(GUILayout.Button("Theme priority / Generated sections"))showBuilder=!showBuilder;
                if(showBuilder)DrawPreviewSettings(false,()=>{
                    if(int.TryParse(roadInput,out int a)&&int.TryParse(sceneryInput,out int b)){
                        routeSeed=a;scenerySeed=b;Rebuild();
                    }
                },Seek,int.TryParse(roadInput,out _) && int.TryParse(sceneryInput,out _));
            }
            float next=GUILayout.HorizontalSlider(Distance,0,Layout.route.Length);
            if(Mathf.Abs(next-Distance)>.1f)Seek(next);
            GUILayout.Label(Observer!=null?"WASD move   Q/E height   RMB look   Shift boost   F free/spectator   C angle":
                Layout.Theme(Distance,out _,out _).title+"   |   C  camera     1-8  rider     H  hide");editingSeed=GUI.GetNameOfFocusedControl()=="CourseSeed" || GUI.GetNameOfFocusedControl()=="ScenerySeed";GUILayout.EndArea();
        }
    }
}
