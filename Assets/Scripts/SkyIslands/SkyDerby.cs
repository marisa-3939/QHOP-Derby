using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace QHop.Sky
{
    // Off-screen race capture in LateUpdate must follow the interpolated skin and eyes.
    [DefaultExecutionOrder(600)]
    public sealed class SkyDerby:MonoBehaviour
    {
        public int routeSeed=3939,scenerySeed=817;
        public SkyBiome[] themes;
        public bool configurablePreview;
        [NonSerialized] public List<SkyBiome> priority=new List<SkyBiome>();
        [NonSerialized] public float reviewLength;
        readonly List<SkyBiome> draftPriority=new List<SkyBiome>();
        bool showBuilder;
        bool obstacles=true;
        bool physical400;
        internal void ToggleRaceLength(){
            physical400=!physical400;
            QueuePhysicalRestart();
        }
        public bool ObstaclesEnabled=>obstacles;
        void Showcase(int seed,params SkyBiome.Climate[] climates){
            scenerySeed=seed;
            priority.Clear();
            foreach(var c in climates)priority.Add(Array.Find(themes,t=>t.season==c));
            draftPriority.Clear();draftPriority.AddRange(priority);
            if(physicalRace!=null){QueuePhysicalRestart();return;}
            Rebuild();
            var middle=Layout.zones[Layout.zones.Count/2];
            Seek((middle.start+middle.end)*.5f);
        }
        internal void ThemeShortcuts(){
            if(!themes.Any(t=>t.Cultural))return;
            if(GUILayout.Button("New trio"))Showcase(823,SkyBiome.Climate.Osaka,SkyBiome.Climate.Shrine,SkyBiome.Climate.Bamboo);
            if(GUILayout.Button("Autumn + snow"))Showcase(817,SkyBiome.Climate.Autumn,SkyBiome.Climate.Winter);
            if(physicalRace!=null && GUILayout.Button("Roll scenery"))Showcase(Guid.NewGuid().GetHashCode());
            if(GUILayout.Button(obstacles?"Obstacles ON":"Obstacles OFF"))ToggleObstacles();
        }
        public void ToggleObstacles(){
            obstacles=!obstacles;
            if(physicalRace!=null){QueuePhysicalRestart();return;}
            float old=Observer?.Distance??Distance;
            int mode=Observer?.Mode??SkyCourseObserver.Trackside;
            Rebuild();
            if(Observer!=null && mode!=Observer.Mode)Observer.SetMode(mode);
            Seek(old);
        }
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
                if(GUILayout.Button($"{z.theme.title}   {z.start*Layout.MetresPerUnit:0} – {z.end*Layout.MetresPerUnit:0} m"))jump((z.start+z.end)*.5f);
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
            previousFixedDelta=Time.fixedDeltaTime;
            priorFog=RenderSettings.fog;RenderSettings.fog=false;
            if(routeHaze)routeHaze.enabled=true;
            pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if(pipeline){priorShadowDistance=pipeline.shadowDistance;pipeline.shadowDistance=120;}
        }
        void OnDisable(){physicalRace?.Dispose();physicalRace=null;RenderSettings.fog=priorFog;if(routeHaze)routeHaze.enabled=false;Time.timeScale=previousTimeScale;Time.fixedDeltaTime=previousFixedDelta;if(pipeline)pipeline.shadowDistance=priorShadowDistance;}
        public SkyCourseObserver Observer {get;private set;}
        bool reviewRace,followObserver,editingSeed;
        SkyPhysicalRace physicalRace;
        bool restartPhysical;
        bool headless;
        float previousFixedDelta;
        bool OffersRace => !configurablePreview && orderedSectionMetres == 0 && themes.Any(t=>t && t.Cultural);
        Pose freePose;
        float originalFov;
        void Start(){
            if(DerbyFeed.Enabled)DerbyFeed.Install(view);
            physical400=HorseExperimentSettings.Text("physical400","1")=="1";
            originalFov=view.fieldOfView;
            headless=SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null;
            obstacles=HorseExperimentSettings.Text("sky-obstacles")!="0";
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-skyReviewSeed");
            if(Array.IndexOf(args,"-skyReview")>=0 && index>=0 && index+1<args.Length && int.TryParse(args[index+1],out int seed))scenerySeed=seed;
            reviewRace=Array.IndexOf(args,"-skyReview")>=0;
            int road=Array.IndexOf(args,"-skyRoadSeed"),scenery=Array.IndexOf(args,"-skyScenerySeed");
            if(road>=0 && road+1<args.Length && int.TryParse(args[road+1],out int r))routeSeed=r;
            if(scenery>=0 && scenery+1<args.Length && int.TryParse(args[scenery+1],out int s))scenerySeed=s;
            int ranked=Array.IndexOf(args,"-skyPriority");
            if(ranked>=0 && ranked+1<args.Length)
                foreach(var title in args[ranked+1].Split(',')){
                    var theme=Array.Find(themes,t=>string.Equals(t.title,title.Trim(),StringComparison.OrdinalIgnoreCase));
                    if(theme && theme.Seasonal && !priority.Contains(theme))priority.Add(theme);
                }
            draftPriority.AddRange(priority);
            if(reviewRace){
                if(Array.IndexOf(args,"-skyLongReview")>=0)reviewLength=6000;
                if(Array.IndexOf(args,"-skyBaseline")>=0)themes=themes.Where(t=>!t.Cultural).ToArray();
            }
            if (!reviewRace && OffersRace && (!Application.isEditor || HorseExperimentSettings.Text("sky-race-output") != ""))
                OpenPhysicalRace();
            else Rebuild();
        }
        void GenerateTerrain(bool racing=false){
            var clock=System.Diagnostics.Stopwatch.StartNew();
            world=new GameObject("Generated sky course").transform;world.SetParent(transform,false);
            Layout=new SkyLayout(routeSeed,scenerySeed,themes,orderedSectionMetres,priority,reviewLength,
                physical400:racing && physical400 && HorseExperimentSettings.Text("sky-race-short")!="1" &&
                    HorseExperimentSettings.Text("sky-race-winter-check")!="1");
            if(!headless)world.gameObject.AddComponent<SkyCourseLight>().game=this;
            bool addObstacles=obstacles && HorseExperimentSettings.Text("sky-race-short")!="1" &&
                HorseExperimentSettings.Text("sky-race-winter-check")!="1";
            landscape=new SkyLandscape(Layout,world,facets,scenerySeed,lodge,addObstacles);Clouds();
            windmills=world.GetComponentsInChildren<SkyWindmill>(true);
            Debug.Log($"SKY_GENERATED metres={Layout.CourseMetres:F1} units={Layout.route.Length:F1} ms={clock.ElapsedMilliseconds}");
        }
        public void CloseObservation(){
            if(originalFov>0)view.fieldOfView=originalFov;
            physicalRace?.Dispose();
            physicalRace=null;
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
        void OpenPhysicalRace()
        {
            CloseObservation();
            Time.timeScale=1f;
            if (HorseExperimentSettings.Text("sky-race-winter-check") == "1")
            {
                var winter = Array.Find(themes,t=>t && t.Frozen);
                if (!winter) throw new InvalidOperationException("The winter audio check needs a snowy biome.");
                priority.Clear();
                priority.Add(winter);
            }
            GenerateTerrain(racing:true);
            if (!routeHaze && !view.TryGetComponent(out routeHaze)) routeHaze=view.gameObject.AddComponent<SkyRouteHaze>();
            routeHaze.SetRoute(Layout.route,world,landscape.mountainHazeAreas);
            Shader.SetGlobalFloat("_SkyMapView",0f);
            physicalRace = new SkyPhysicalRace(this,world);
            if (!headless)
            {
                physicalRace.Draw();
                landscape.Reveal(view,0f,true);
            }
        }
        internal void QueuePhysicalRestart() => restartPhysical = true;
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
            routeHaze.SetRoute(Layout.route,world,landscape.mountainHazeAreas);playing=false;followObserver=configurablePreview || OffersRace;Distance=0;
            var p=Layout.route.Sample(0);
            view.transform.SetPositionAndRotation(p.position+p.right*42-p.tangent*23+Vector3.up*22,
                Quaternion.LookRotation(-p.right*42+p.tangent*35-Vector3.up*20));
            freePose=new Pose(view.transform.position,view.transform.rotation);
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
                GooglyEye.AttachHorse(bones["Head"], visual.localScale, 1f);
                var torsoCenter=m.InverseTransformPoint((bones["Chest"].position+bones["Pelvis"].position)*.5f);
                Riders[i]=SkyRider.Setup(m,torsoCenter,this,i);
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
            landscape.Obstacles.Scrub(Distance);
            for(int i=0;i<8;i++){
                float stagger=(i%3)*1.25f*Mathf.Clamp01(Distance/18)*Mathf.Clamp01((route.Length-Distance)/18);
                var p=route.Sample(Distance-stagger);
                var pos=p.position+p.right*landscape.Obstacles.Guide(Distance-stagger,(i-3.5f)*2.75f);
                var rot=Quaternion.LookRotation(p.tangent);
                mounts[i].SetPositionAndRotation(pos,rot);
                if(snap)Riders[i].ResetPose();
                else Riders[i].Tick(Time.fixedDeltaTime,speed);
            }
        }
        void FixedUpdate()
        {
            if (physicalRace != null) { physicalRace.Step(); return; }
            if(Layout==null||!playing||Observer!=null)return;
            Distance=Mathf.Min(Layout.route.Length,Distance+speed*Time.fixedDeltaTime);PositionPack(false);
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
            else {view.fieldOfView=originalFov;view.transform.SetPositionAndRotation(freePose.position,freePose.rotation);}
            followObserver=!followObserver;
        }
        internal void NextObstacle(bool previous=false){
            if(Observer==null || Observer.ObstacleCount==0)return;
            playing=false;followObserver=true;
            Observer.VisitObstacle(previous);
            Distance=Observer.Distance;
        }
        void ObserveInput(){
            if(editingSeed)return;
            if(Input.GetKeyDown(KeyCode.F))ToggleObserver();
            if(Input.GetKeyDown(KeyCode.C))Observer.SetMode((Observer.Mode+1)%3);
            if(Input.GetKeyDown(KeyCode.N))NextObstacle(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));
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
        void LateUpdate(){if(Layout==null||headless)return;
            SetSceneryTime(Time.timeAsDouble);
            if (physicalRace != null)
            {
                physicalRace.Draw();
                landscape.Reveal(view,physicalRace.Live?Time.deltaTime:0f,false);
                physicalRace.CaptureFrame();
                return;
            }
            if(Observer!=null){
                Observer.SetAspect(view.aspect);
                if(playing){Seek(Distance+speed*Time.unscaledDeltaTime/Layout.MetresPerUnit);if(Distance>=Observer.Length)playing=false;}
                else Observer.TickObstacle(Time.unscaledDeltaTime);
                if(followObserver){
                    view.fieldOfView=Observer.Spectator.fieldOfView;
                    view.transform.SetPositionAndRotation(Observer.Spectator.transform.position,Observer.Spectator.transform.rotation);
                }
                return;
            }
            CameraPose();landscape.Reveal(view,playing?Time.deltaTime:0,false);}
        void Update()
        {
            if (restartPhysical) { restartPhysical=false; OpenPhysicalRace(); return; }
            if (physicalRace != null)
            {
                if(DerbyFeed.Enabled){physicalRace.Update();return;}
                if (Input.GetKeyDown(KeyCode.H)) hideHud=!hideHud;
                if (!physicalRace.Recording && Input.GetKeyDown(KeyCode.R)) { OpenPhysicalRace(); return; }
                physicalRace.Update();
                return;
            }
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
            if(DerbyFeed.Enabled||hideHud||Layout==null)return;
            if (physicalRace != null) { physicalRace.GUI(); return; }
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
                if(OffersRace && GUILayout.Button("Race")) restartPhysical=true;
                if(GUILayout.Button(followObserver?"Return to free view":"Look through spectator"))ToggleObserver();
                if(GUILayout.Button(SkyCourseObserver.Views[Observer.Mode]))Observer.SetMode((Observer.Mode+1)%3);
            }
            if(GUILayout.Button(speed.ToString("0")+" m/s"))speed=speed==8?24:speed==24?64:8;
            GUILayout.Label($"{Distance*Layout.MetresPerUnit:0} / {Layout.CourseMetres:0} m");GUILayout.EndHorizontal();
            if(configurablePreview && Observer!=null){
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("Theme priority / Generated sections"))showBuilder=!showBuilder;
                ThemeShortcuts();
                GUILayout.EndHorizontal();
                if(showBuilder)DrawPreviewSettings(false,()=>{
                    if(int.TryParse(roadInput,out int a)&&int.TryParse(sceneryInput,out int b)){
                        routeSeed=a;scenerySeed=b;Rebuild();
                    }
                },Seek,int.TryParse(roadInput,out _) && int.TryParse(sceneryInput,out _));
            }
            GUILayout.BeginHorizontal();
            float next=GUILayout.HorizontalSlider(Distance,0,Layout.route.Length);
            if(Mathf.Abs(next-Distance)>.1f)Seek(next);
            if(Observer!=null && Observer.ObstacleCount>0){
                if(GUILayout.Button("Next obstacle  [N]",GUILayout.Width(128)))NextObstacle();
                bool prior=GUI.enabled;
                GUI.enabled=prior && Observer.CanReplay;
                if(GUILayout.Button("Replay",GUILayout.Width(62)))Observer.ReplayObstacle();
                GUI.enabled=prior;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(Observer!=null?"WASD move   Q/E height   RMB look   Shift boost   F free   C angle   N next obstacle":
                Layout.Theme(Distance,out _,out _).title+"   |   C  camera     1-8  rider     H  hide");editingSeed=GUI.GetNameOfFocusedControl()=="CourseSeed" || GUI.GetNameOfFocusedControl()=="ScenerySeed";GUILayout.EndArea();
        }
    }
}
