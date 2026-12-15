using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.InferenceEngine;
using UnityEngine;

namespace QHop.Sky
{
    internal sealed class SkyPhysicalRace : IDisposable
    {
        const int HorseCount = 8;
        const float Command = 3f;
        const float ModelCourse = 300f;
        const string Checkpoint = "ac084878daf5c4a42d3a9b576ad9fa1e5566861a756fb096bcd95c8245133d41";
        readonly SkyDerby game;
        readonly HorseRoute route;
        readonly SkyRaceTraffic traffic = new SkyRaceTraffic(HorseCount);
        readonly int[] avoiding = new int[HorseCount];
        readonly List<HorseActor> horses = new List<HorseActor>(HorseCount);
        readonly HorseObservationHistory[] histories = new HorseObservationHistory[HorseCount];
        readonly SkyRacePolicy policy;
        readonly SkyRacePolicy sprintPolicy;
        readonly float[] leftSprintPath, rightSprintPath;
        readonly HorseSprintStamina[] stamina = new HorseSprintStamina[HorseCount];
        readonly bool[] requested = new bool[HorseCount];
        readonly float[] entrySpeed = new float[HorseCount];
        readonly bool[] decisions = new bool[HorseCount];
        readonly SkyRider[] riders = new SkyRider[HorseCount];
        readonly Transform[] carrots = new Transform[HorseCount];
        readonly Transform[] heads = new Transform[HorseCount];
        readonly int[] recoveries = new int[HorseCount];
        readonly int[] collisions = new int[HorseCount];
        readonly GameObject entries;
        readonly HorseRigDefinition rig;
        Mesh carrotMesh;
        readonly SkyRaceAudio audio;
        readonly HorseRaceSession race;
        readonly string checkFolder;
        readonly bool shortCheck;
        readonly bool winterCheck;
        readonly float courseStart;
        readonly float simulationRate;
        const float BroadcastRate = 2f;
        const float RaceLimitSeconds = 172f;
        readonly int originalFrameRate;
        readonly float originalFov;
        readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
        readonly string shotMode;
        readonly float priorCaptureDelta;
        FileStream film;
        Texture2D framePixels;
        RenderTexture frameTarget;
        StreamWriter events;
        int tick, selected = -1, angle = SkyCourseObserver.Trackside, frames, slowFrames;
        int checkedFrames, emptyFrames, leaderOutside;
        float cameraStation, cameraRange, cameraLateral;
        Vector2 resultsScroll;
        float renderSeconds, nextReport = 10f;
        bool started, paused, settled, cameraSnapped;
        bool stagedCollision, stagedFall;
        string failure;
        public bool Live => started && !paused && !settled;
        public float Distance { get; private set; }

        public SkyPhysicalRace(SkyDerby game, Transform world)
        {
            this.game = game;
            originalFrameRate = Application.targetFrameRate;
            originalFov = game.view.fieldOfView;
            checkFolder = HorseExperimentSettings.Text("sky-race-output");
            shotMode=checkFolder.Length==0?"":HorseExperimentSettings.Text("sky-race-shots");
            priorCaptureDelta=Time.captureDeltaTime;
            winterCheck = checkFolder.Length != 0 && HorseExperimentSettings.Text("sky-race-winter-check") == "1";
            shortCheck = winterCheck || HorseExperimentSettings.Text("sky-race-short") == "1";
            if (winterCheck)
            {
                var zone = game.Layout.zones.First(x => x.theme.Frozen);
                courseStart = (zone.start+zone.end)*.5f-45f;
                route = new HorseRoute(new HorseRouteDefinition {
                    name = "Winter audio check",
                    width = game.Layout.route.HalfWidth*2f,
                    points = Enumerable.Range(0,10).Select(i => game.Layout.route.Sample(courseStart+i*10f).position).ToArray()
                });
                selected = HorseCount-1;
            }
            else route = game.Layout.route;
            simulationRate = HorseExperimentSettings.Text("sky-race-fast") == "1" ? 12f :
                shortCheck ? 1f : BroadcastRate;
            entries = new GameObject("Eight-horse race");
            entries.transform.SetParent(world, false);
            try
            {
                var model = Resources.Load<ModelAsset>("SkyCruise");
                var manifest = Resources.Load<TextAsset>("SkyCruise");
                if (!model || !manifest || !manifest.text.Contains(Checkpoint) ||
                    JsonUtility.FromJson<ModelManifest>(manifest.text).batch_size != HorseCount)
                    throw new InvalidOperationException("The S-bend cruise model or its export manifest is missing.");
                rig = ScriptableObject.CreateInstance<HorseRigDefinition>();
                audio = new SkyRaceAudio(entries.transform, game.view.transform, HorseCount);
                audio.Observed = RecordAudio;

                var ground = world.GetComponentInChildren<HorseGroundSurface>();
                var grip = new PhysicsMaterial("Sky race grip")
                    { staticFriction = 1f, dynamicFriction = 1f, frictionCombine = PhysicsMaterialCombine.Multiply };
                var trackCollider = ground.GetComponent<MeshCollider>();
                trackCollider.sharedMaterial = grip;
                entries.AddComponent<HorseRouteMeshOwner>().Initialize(null, grip);
                policy = new SkyRacePolicy(model,HorseCount);
                var sprint = Resources.Load<ModelAsset>("SkySprint");
                var receipt = Resources.Load<TextAsset>("SkySprint");
                if (sprint && receipt)
                {
                    var proof = JsonUtility.FromJson<SprintManifest>(receipt.text);
                    if (proof != null && HorseSprintStamina.ValidCadencePath(proof.leftCadencePath) &&
                        HorseSprintStamina.ValidCadencePath(proof.rightCadencePath) &&
                        proof.batch_size == HorseCount && proof.shortest >= 8 && proof.center >= 8 &&
                        proof.minimum >= 8 && proof.startsPerRoute == 10 && proof.checkpoint_sha256?.Length == 64)
                    {
                        leftSprintPath = proof.leftCadencePath;
                        rightSprintPath = proof.rightCadencePath;
                        sprintPolicy = new SkyRacePolicy(sprint,HorseCount);
                    }
                }
                ConfigureHorses();

                race = new HorseRaceSession(horses, route.RaceLength, shortCheck ? 36f : RaceLimitSeconds*BroadcastRate,
                    route: route, finishStation: shortCheck ? 60f : null);
                foreach (var horse in horses)
                {
                    horse.Locomotion.Commands(horse, route, route.Sample(0));
                    histories[horse.Id].Reset(Frame(horse));
                }
                if (checkFolder.Length != 0)
                {
                    Directory.CreateDirectory(checkFolder);
                    CheckSurfaces(trackCollider,ground);
                    events = new StreamWriter(Path.Combine(checkFolder,"events.csv"), false);
                    events.WriteLine("seconds,horse,event,value");
                    if(shotMode=="film" && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null){
                        // A movie frame samples exactly eight 100 Hz physics ticks
                        // at the normal 2x broadcast speed. No encoder in the game.
                        Time.captureFramerate=25;
                        film=File.Create(Path.Combine(checkFolder,"trackside.mjpeg"));
                    }
                    Start();
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        [Serializable] sealed class ModelManifest { public int batch_size; }
        float Metres(float units)=>shortCheck?units:units*game.Layout.MetresPerUnit;
        float RaceSeconds(float simulated)=>shortCheck?simulated:simulated/BroadcastRate;
        [Serializable] sealed class SprintManifest
        {
            public int batch_size, shortest, center, minimum, startsPerRoute;
            public string checkpoint_sha256;
            public float[] leftCadencePath, rightCadencePath;
        }

        void CheckSurfaces(Collider track, HorseGroundSurface ground)
        {
            using var writer = new StreamWriter(Path.Combine(checkFolder,"surfaces.csv"),false);
            writer.WriteLine("zone,metres,center,left,right,physicsStation");
            foreach (var zone in game.Layout.zones)
            {
                float station = (zone.start+zone.end)*.5f;
                var sample = game.Layout.route.Sample(station);
                string Surface(float offset)
                {
                    var ray = new Ray(sample.position+Vector3.up*2f+sample.right*offset,Vector3.down);
                    return track.Raycast(ray,out var hit,4f) ? ground.ResolveHoofSound(hit.point,station) : "no ground";
                }
                writer.WriteLine(FormattableString.Invariant($"{zone.theme.title},{station*game.Layout.MetresPerUnit:F2},{Surface(0)},{Surface(-11.7f)},{Surface(11.7f)},{station:F2}"));
            }
        }

        void ConfigureHorses()
        {
            bool graphics = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            for (int i = 0; i < HorseCount; i++)
            {
                var root = new GameObject("Horse " + (i+1));
                root.transform.SetParent(entries.transform, false);
                var horse = root.AddComponent<HorseActor>();
                horses.Add(horse);
                stamina[i] = new HorseSprintStamina();
                horse.Initialize(i,new HorseConfig(),game.horse,rig,game.coats[i],true, !graphics);
                horse.EnableOneWayFalls();
                horse.ExternalActionMode = true;
                horse.SynchronizeRecoveryAction = true;
                horse.Locomotion.Enabled = true;
                horse.Locomotion.Profile = "default";
                horse.ConfigureStyle(.6f);
                horse.GuidanceOffset = (i-3.5f)*2.7f;
                if (winterCheck && (i==0 || i==HorseCount-1)) horse.GuidanceOffset = i==0 ? -11.2f : 11.2f;
                horse.UnifiedGait = new HorseUnifiedGait(0f);
                horse.SetGaitPlan(new HorseGaitPlan { steps = new[] {
                    new HorseGaitCommand { gait = "canter", speed = Command, lead = i%2==0 ? "left" : "right" }
                } });
                traffic.Register(horse);
                horse.PlaceOnRoute(route, 0f, horse.GuidanceOffset, 0f);
                if (graphics)
                {
                    var body = root.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
                    body.color = game.coats[i].color;
                    riders[i] = SkyRider.Setup(horse.Torso.transform, Vector3.zero, game, i);
                    heads[i] = horse.bodies.First(b => b.name == "Head").transform;
                    carrots[i] = MakeCarrots();
                }
                horse.EventRaised += OnHorseEvent;
                horse.HorseImpact += audio.Impact;
                histories[i] = new HorseObservationHistory();
                foreach (var body in horse.bodies) body.isKinematic = true;
            }
        }

        float ObservationStation(float distance)
            => shortCheck ? distance : Mathf.Max(Mathf.Min(distance,ModelCourse*.5f),ModelCourse-(route.RaceLength-distance));

        float[] Frame(HorseActor horse)
        {
            var result = race.Results[horse.Id];
            float station = ObservationStation(result.routeS);
            return HorseRaceObservation.Frame(horse,result,(ModelCourse-station)/2.35f,
                ModelCourse,0,Mathf.Min(recoveries[horse.Id],10),station);
        }

        bool Ready(int id)
        {
            var horse = horses[id];
            return Live && sprintPolicy != null && !race.Results[id].finished && !race.Results[id].dnf &&
                horse.Condition == HorseCondition.Standing && horse.RouteSpeed >= 2.4f &&
                !stamina[id].Sprinting && stamina[id].RemainingSeconds >= HorseSprintStamina.MaxSprintSeconds;
        }

        void ReturnToCruise(int id)
        {
            var horse = horses[id];
            requested[id] = false;
            if (!horse.Locomotion.RacingSprint) return;
            horse.Locomotion.RacingSprint = false;
            horse.MeasureRacingStride = false;
            horse.SetGaitPlan(new HorseGaitPlan { steps = new[] {
                new HorseGaitCommand { gait = "canter", speed = Command, lead = horse.GaitProgram.Current.lead }
            } });
            Record("Cruise",id,race.Results[id].routeS);
        }

        void UpdateSprint(int id)
        {
            var horse = horses[id];
            var budget = stamina[id];
            if (race.Results[id].finished || race.Results[id].dnf) return;
            bool cruising = horse.Condition == HorseCondition.Standing && horse.RouteSpeed > 0.1f &&
                horse.GaitProgram.Current.gait == "canter";
            if (tick > 0 && budget.Advance(Time.fixedDeltaTime,cruising))
                ReturnToCruise(id);
            bool left = horse.GaitProgram.Current.lead == "left";
            if (tick%5 == 0 && requested[id])
            {
                requested[id] = false;
                if (Ready(id) && budget.TryRequest(cruising))
                {
                    entrySpeed[id] = horse.RouteSpeed;
                    float desired = horse.Locomotion.DesiredSpeed;
                    horse.SetGaitPlan(new HorseGaitPlan { version = HorseGaitPlan.RacingSprintVersion,
                        steps = new[] { new HorseGaitCommand { gait = "gallop", speed = left ? 5.48f : 6.32f,
                            lead = left ? "left" : "right" } } });
                    horse.Locomotion.DesiredSpeed = desired;
                    horse.Locomotion.RacingSprint = true;
                    horse.MeasureRacingStride = true;
                    Record("Sprint",id,race.Results[id].routeS);
                }
            }
            if (!budget.Sprinting) return;
            horse.Locomotion.CommandSpeed = horse.GaitProgram.Current.speed = Mathf.Lerp(entrySpeed[id],16f,budget.ShiftBlend);
            horse.Locomotion.GallopCadence = budget.SprintCadence(left, left ? leftSprintPath : rightSprintPath);
        }

        void Decide()
        {
            traffic.Update(horses, race, 5f * Time.fixedDeltaTime);
            bool any = false;
            for (int id = 0; id < HorseCount; id++)
            {
                var horse = horses[id];
                var result = race.Results[id];
                int target = traffic.Target(id) + 1;
                if (target != 0 && target != avoiding[id]) Record("Avoid", id, target);
                avoiding[id] = target;
                decisions[id] = !result.finished && !result.dnf && (horse.IsPolicyActive || horse.AwaitingRecoveryAction);
                if (!decisions[id]) continue;
                any = true;
                var gait = horse.UnifiedGait.Observation(horse);
                if (horse.GaitProgram.RacingSprint)
                    HorseRaceObservation.AdaptC250SprintGait(gait, 0);
                var observation = histories[id].Build(Frame(horse),HorseRaceObservation.TerrainGrid(horse),
                    traffic.Features(horse,horses,race),
                    gait,horse.Lidar.Data,
                    HorseRaceObservation.RouteData(horse,result,ObservationStation(result.routeS),ModelCourse));
                if (horse.AwaitingRecoveryAction)
                    HorseRaceObservation.SetCourseYaw(observation,horse.Locomotion.RecoveryYawAtCurrentPose(horse));
                policy.Queue(id,observation);
                sprintPolicy?.Queue(id,observation);
            }
            if (!any) return;
            policy.Decide();
            sprintPolicy?.Decide();
            for (int id = 0; id < HorseCount; id++)
            {
                if (!decisions[id]) continue;
                var active = stamina[id].Sprinting ? sprintPolicy : policy;
                if (!horses[id].SetExternalAction(active.Action(id)))
                    throw new InvalidOperationException("Invalid action for horse " + (id+1));
            }
        }

        void Start()
        {
            if (started) return;
            Time.fixedDeltaTime = .01f;
            Time.timeScale = simulationRate;
            if(!shortCheck && simulationRate==BroadcastRate && originalFrameRate<0)
                Application.targetFrameRate=60;
            Application.runInBackground = true;
            foreach (var actor in horses)
                foreach (var body in actor.bodies) body.isKinematic = false;
            Physics.SyncTransforms();
            started = true;
            elapsed.Restart();
            Record("Start", -1, route.RaceLength);
        }

        void OnHorseEvent(HorseEvent value)
        {
            int id = value.horseId;
            if (value.type == HorseEventType.Fall)
            {
                stamina[id].OnFall();
                ReturnToCruise(id);
                audio.Dazed(id,value.point);
            }
            if (value.type != HorseEventType.Recovery) return;
            recoveries[id]++;
            policy.Reset(id);
            sprintPolicy?.Reset(id);
            histories[id].Reset(Frame(horses[id]));
            if (riders[id]) riders[id].ResetPose();
            Record("Recovery",id,race.Results[id].routeS);
        }

        public void Step()
        {
            if (!Live) return;
            try
            {
                if (tick != 0) race.Step(Time.fixedDeltaTime);
                if (race.Complete) { Finish(); return; }
                if (shortCheck) StageShortCheck();
                if (sprintPolicy != null)
                    for (int id = 0; id < HorseCount; id++) UpdateSprint(id);
                if (tick%5==0) Decide();
                for (int i = 0; i < horses.Count; i++)
                {
                    var horse = horses[i];
                    if (race.Results[i].finished || race.Results[i].dnf) continue;
                    horse.FixedStep(horses,true);
                    audio.Hooves(horse,courseStart);
                    if (riders[i]) riders[i].Tick(Time.fixedDeltaTime, horse.RouteSpeed);
                }
                audio.PlayImpacts(race.Elapsed);
                tick++;
                if (checkFolder.Length != 0 && race.Elapsed >= nextReport)
                {
                    nextReport += 30f;
                    events.Flush();
                    Debug.Log("SKY_RACE_PROGRESS " + race.Elapsed.ToString("F1",CultureInfo.InvariantCulture) + " " +
                        string.Join(" ", race.Results.Select(r => $"{r.highWater:F1}/{r.routeS:F1}/{r.falls}/{r.reason}")));
                }
            }
            catch (Exception error)
            {
                failure = error.Message;
                settled = true;
                Time.timeScale = 0;
                Debug.LogException(error);
                if (HorseExperimentSettings.Text("sky-race-quit") == "1") Application.Quit(1);
            }
        }

        void StageShortCheck()
        {
            if (!stagedCollision && race.Elapsed >= 2f)
            {
                stagedCollision = true;
                var a = horses[3];
                var b = horses[4];
                var direction = Vector3.ProjectOnPlane(b.Torso.position-a.Torso.position,Vector3.up).normalized;
                a.Push(direction,1.45f);
                b.Push(-direction,1.45f);
            }
            if (!stagedFall && race.Elapsed >= 8f)
            {
                stagedFall = true;
                if (horses[2].IsPolicyActive) horses[2].EnterFall();
            }
        }

        void Finish()
        {
            elapsed.Stop();
            CloseCapture();
            settled = true;
            audio.PlayImpacts(race.Elapsed);
            Record("Settlement",-1,race.Results.Count(r => r.finished));
            events?.Dispose();
            events = null;
            var report = new Receipt {
                model = Checkpoint, route = route.Hash, courseSeed = game.routeSeed, scenerySeed = game.scenerySeed,
                length = Metres(race.Distance), duration = RaceSeconds(race.Elapsed), wallSeconds=(float)elapsed.Elapsed.TotalSeconds, scale=simulationRate,
                physicsLength=race.Distance,simulationSeconds=race.Elapsed,
                finished = race.Results.Count(r => r.finished),
                checkedFrames=checkedFrames, emptyFrames=emptyFrames, leaderOutside=leaderOutside,
                renderedFps = elapsed.ElapsedMilliseconds>0 ? frames*1000f/elapsed.ElapsedMilliseconds : 0f, framesOver33ms = slowFrames,
                horses = race.Results.Select((r,i) => new Entrant { number = i+1, rank = r.rank,
                    metres = Metres(r.finished ? race.Distance : r.highWater), time = RaceSeconds(r.finished ? r.finishTime : r.settledTime),
                    falls = r.falls,recoveries = recoveries[i],collisions = collisions[i], outcome = r.finished ? "finished" : r.reason }).ToArray()
            };
            if (checkFolder.Length != 0) File.WriteAllText(Path.Combine(checkFolder,"race.json"),JsonUtility.ToJson(report,true));
            Debug.Log("SKY_RACE_RESULT " + JsonUtility.ToJson(report));
            if (HorseExperimentSettings.Text("sky-race-quit") == "1") Application.Quit(report.finished > 0 ? 0 : 2);
        }

        [Serializable] sealed class Receipt
        {
            public string model,route;
            public int courseSeed,scenerySeed,finished,framesOver33ms,checkedFrames,emptyFrames,leaderOutside;
            public float length,duration,renderedFps,wallSeconds,scale,physicsLength,simulationSeconds;
            public Entrant[] horses;
        }

        [Serializable] sealed class Entrant
        {
            public int number,rank,falls,recoveries,collisions;
            public float metres,time;
            public string outcome;
        }

        void RecordAudio(string type, int id, float value)
        {
            if (type == "Impact" || type == "Contact") collisions[id]++;
            Record(type,id,value);
        }

        void Record(string type, int id, float value)
        {
            if (events == null) return;
            events.WriteLine(FormattableString.Invariant($"{race.Elapsed:F3},{id+1},{type},{value:F3}"));
        }

        int Leader()
        {
            int index = 0;
            float best = float.NegativeInfinity;
            for (int i = 0; i < HorseCount; i++)
            {
                var r = race.Results[i];
                float order = r.finished ? (settled ? 200000f : -1000f)-r.rank : r.dnf ? -2000f+r.highWater/100f : r.highWater;
                if (order > best) { best = order; index = i; }
            }
            return index;
        }

        public void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space)) TogglePause();
            if (Input.GetKeyDown(KeyCode.C)) { angle = (angle+1)%3; cameraSnapped = false; }
            if (Input.GetKeyDown(KeyCode.Alpha0)) { selected = -1; cameraSnapped = false; }
            for (int i = 0; i < HorseCount; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1+i)) { selected = i; cameraSnapped = false; }
            if (Live && renderSeconds < 21600f)
            {
                frames++;
                renderSeconds += Time.unscaledDeltaTime;
                if (Time.unscaledDeltaTime > 1f/30f) slowFrames++;
            }
        }

        void TogglePause()
        {
            if (!started) { Start(); return; }
            if (settled) return;
            paused = !paused;
            if(paused)elapsed.Stop();else elapsed.Start();
            Time.timeScale = paused ? 0 : simulationRate;
            AudioListener.pause = paused;
        }

        void TrackPack(int focusId)
        {
            float head=Distance,tail=Distance,second=float.NegativeInfinity;
            bool finishing=false;
            if(selected<0 && !settled){
                for(int i=0;i<HorseCount;i++){
                    var result=race.Results[i];
                    finishing|=result.finished;
                    if(result.finished || result.dnf)continue;
                    if(i!=focusId)second=Mathf.Max(second,result.routeS);
                    head=Mathf.Max(head,result.routeS);
                    tail=Mathf.Min(tail,result.routeS);
                }
            }
            // Keep the leaders legible if a runner is stranded far behind.
            float tan=Mathf.Tan(.5f*game.view.fieldOfView*Mathf.Deg2Rad)*game.view.aspect;
            float coverage=2*67*tan*.78f;
            // When the leaders finish, keep the line on screen as the others
            // close in. Dropping each finisher used to jerk the camera backwards.
            if(finishing){
                // If a breakaway has finished beyond sight of the next group,
                // switch directly to that group without panning over empty track.
                if(cameraStation-head>(cameraRange-11)*tan*.88f)cameraSnapped=false;
                head=Mathf.Max(head,Mathf.Min(route.RaceLength,tail+coverage));
            }
            float span=Mathf.Min(head-tail,coverage);
            if(!finishing && span>0){
                float isolation=Mathf.InverseLerp(coverage*.92f,coverage*1.35f,head-second);
                span*=1-Mathf.SmoothStep(0,1,isolation);
            }
            float station=head-.5f*span;
            float lateral=selected<0?0:Mathf.Clamp(Vector3.Dot(horses[selected].Torso.position-route.Sample(station).position,route.Sample(station).right),-10,10);
            float range=selected<0?Mathf.Clamp(12f+(.5f*span+3)/(tan*.78f),SkyCourseObserver.SideRange,87):33;
            float dt=Time.unscaledDeltaTime;
            float pan=cameraSnapped ? 1-Mathf.Exp(-7*dt) : 1;
            float zoom=cameraSnapped ? 1-Mathf.Exp(-(range>cameraRange?5:1.5f)*dt) : 1;
            float next=Mathf.Lerp(cameraStation,station,pan);
            cameraStation=cameraSnapped ? Mathf.MoveTowards(cameraStation,next,dt*15) : next;
            cameraRange=Mathf.Lerp(cameraRange,range,zoom);
            cameraLateral=Mathf.Lerp(cameraLateral,lateral,pan);
            var pose=SkyCourseObserver.SidePose(route,cameraStation,cameraRange,cameraLateral,game.Landscape.towerTip);
            game.view.transform.SetPositionAndRotation(pose.position,pose.rotation);
            if(Live && selected<0 && checkFolder.Length>0){
                bool any=false;
                for(int i=0;i<HorseCount;i++){
                    if(race.Results[i].finished || race.Results[i].dnf)continue;
                    var p=game.view.WorldToViewportPoint(horses[i].Torso.position);
                    bool inside=p.z>0 && p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1;
                    if(!inside && i==focusId)leaderOutside++;
                    any|=inside;
                }
                checkedFrames++;
                if(!any)emptyFrames++;
            }
        }

        int nextShot;
        void CloseCapture(){
            if(film!=null){
                Time.captureDeltaTime=priorCaptureDelta;
                film.Dispose();film=null;
            }
            if(frameTarget)RenderTexture.ReleaseTemporary(frameTarget);
            if(framePixels)UnityEngine.Object.Destroy(framePixels);
            frameTarget=null;framePixels=null;
        }
        void CaptureCheck(){
            if(frames==0 || settled || (film==null && (shotMode!="1" || renderSeconds<nextShot)))return;
            var cam=game.view;
            var previous=cam.targetTexture;var active=RenderTexture.active;
            if(!frameTarget){
                frameTarget=RenderTexture.GetTemporary(1600,900,24);
                framePixels=new Texture2D(frameTarget.width,frameTarget.height,TextureFormat.RGB24,false);
            }
            try{
                cam.targetTexture=frameTarget;cam.Render();RenderTexture.active=frameTarget;
                framePixels.ReadPixels(new Rect(0,0,frameTarget.width,frameTarget.height),0,0,false);
                var bytes=framePixels.EncodeToJPG(92);
                if(film!=null)film.Write(bytes,0,bytes.Length);
                else{
                    File.WriteAllBytes(Path.Combine(checkFolder,$"pack-{nextShot:D3}.jpg"),bytes);
                    nextShot+=10;
                }
            }finally{
                cam.targetTexture=previous;RenderTexture.active=active;
            }
        }

        public void Draw()
        {
            int id = selected < 0 ? Leader() : selected;
            var targetHorse = horses[id];
            audio.Focus = id;
            Distance = race.Results[id].routeS;
            game.view.orthographic = false;
            game.view.fieldOfView=angle==SkyCourseObserver.Trackside?SkyCourseObserver.SideFov:originalFov;
            game.view.farClipPlane = route.Length+230f;
            if(angle==SkyCourseObserver.Trackside)TrackPack(id);
            else{
                var p = route.Sample(Distance);
                var target = targetHorse.Torso.transform.position;
                var eye = angle == 0 ? target+p.right*5.2f-p.tangent*10.8f+Vector3.up*5f :
                    target+p.right*2.8f-p.tangent*4.6f+Vector3.up*2.3f;
                float blend = cameraSnapped && Vector3.Distance(game.view.transform.position,eye)<35f
                    ? 1f-Mathf.Exp(-8f*Time.unscaledDeltaTime) : 1f;
                var position = Vector3.Lerp(game.view.transform.position,eye,blend);
                var look = Quaternion.LookRotation(target+p.tangent*(angle==0?3.5f:1f)-position);
                game.view.transform.SetPositionAndRotation(position,Quaternion.Slerp(game.view.transform.rotation,look,blend));
            }
            cameraSnapped = true;
            DrawCarrots();
            CaptureCheck();
        }

        void DrawCarrots()
        {
            var camera = game.view.transform;
            for (int i = 0; i < HorseCount; i++)
            {
                var ring = carrots[i];
                if (!ring) continue;
                var horse = horses[i];
                bool fallen = horse.Condition == HorseCondition.Fallen && !race.Results[i].dnf;
                if (ring.gameObject.activeSelf != fallen) ring.gameObject.SetActive(fallen);
                if (!fallen) continue;

                // Keep the ellipse legible when switching from chase to trackside.
                Vector3 head = heads[i].position;
                float depth = Vector3.Dot(head-camera.position, camera.forward);
                float height = 2f*depth*Mathf.Tan(game.view.fieldOfView*.5f*Mathf.Deg2Rad);
                float scale = Mathf.Clamp(height*.064f, .96f, 3.1f);
                head.y = Mathf.Max(head.y, horse.Torso.position.y);
                ring.SetPositionAndRotation(head+Vector3.up*(.55f+.50f*scale), camera.rotation);
                ring.localScale = Vector3.one*scale;
                float elapsed = 3f-horse.FallWaitRemaining;
                for (int j = 0; j < ring.childCount; j++)
                {
                    float phase = elapsed*4.2f+j*2f*Mathf.PI/3f;
                    float x = Mathf.Cos(phase), z = Mathf.Sin(phase);
                    var carrot = ring.GetChild(j);
                    carrot.localPosition = new Vector3(.55f*x, .302f*z, .42f*z);
                    carrot.localRotation = Quaternion.Euler(8f*x, 28f*z, -22f*x+12f*z);
                    carrot.localScale = Vector3.one*(1f-.10f*z);
                }
            }
        }

        public void GUI()
        {
            float height = Mathf.Min(settled ? 325f : sprintPolicy != null ? 190f : 152f, Screen.height-32f);
            GUILayout.BeginArea(new Rect(16,16,420,height),UnityEngine.GUI.skin.box);
            GUILayout.Label($"SKY ISLAND DERBY     {Metres(Distance):0} / {Metres(race.Distance):0} m     {TimeSpan.FromSeconds(RaceSeconds(race.Elapsed)):mm\\:ss}");
            GUILayout.BeginHorizontal();
            if (!settled && GUILayout.Button(!started?"Start race":paused?"Resume":"Pause")) TogglePause();
            if (GUILayout.Button("Restart")) game.QueuePhysicalRestart();
            if (GUILayout.Button("Camera")) { angle=(angle+1)%3; cameraSnapped=false; }
            GUILayout.EndHorizontal();
            if(!started || settled){
                GUILayout.BeginHorizontal();
                game.ThemeShortcuts();
                GUILayout.EndHorizontal();
            }
            GUILayout.Label((selected<0?"Auto camera":$"Horse {selected+1}")+"   0 Auto   1–8 Follow   C Camera   H Hide");
            GUILayout.Label($"{race.Results.Count(r=>r.finished)} finished  ·  {race.Results.Count(r=>r.dnf)} retired");
            if (sprintPolicy != null && !settled)
            {
                int id = selected < 0 ? Leader() : selected;
                bool enabled = UnityEngine.GUI.enabled;
                UnityEngine.GUI.enabled = enabled && Ready(id);
                string mode = stamina[id].Sprinting ? "Sprinting" : "Sprint";
                if (GUILayout.Button($"#{id+1}   {mode}   {stamina[id].RemainingSeconds:0.0} / {HorseSprintStamina.MaxSprintSeconds:0} s"))
                    requested[id] = true;
                UnityEngine.GUI.enabled = enabled;
            }
            if (failure != null) GUILayout.Label(failure);
            else if (settled)
            {
                resultsScroll = GUILayout.BeginScrollView(resultsScroll);
                foreach (var r in race.Results.Select((result,i)=>(result,i)).OrderBy(r=>r.result.rank==0?99:r.result.rank))
                    GUILayout.Label($"#{r.i+1}   {(r.result.finished?$"Place {r.result.rank}   {RaceSeconds(r.result.finishTime):F2}s":$"DNF   {r.result.reason}   {Metres(r.result.highWater):F0} m")}");
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }

        Transform MakeCarrots()
        {
            var ring = new GameObject("Dazed carrots").transform;
            ring.SetParent(entries.transform,false);
            for (int j = 0; j < 3; j++)
            {
                GameObject carrot;
                if (!carrotMesh)
                {
                    // SkyMeshLifetime on the first instance owns the shared mesh.
                    carrot = CarrotGeometry().Build("Carrot",ring,game.facets);
                    carrotMesh = carrot.GetComponent<MeshFilter>().sharedMesh;
                }
                else
                {
                    carrot = new GameObject("Carrot",typeof(MeshFilter),typeof(MeshRenderer));
                    carrot.transform.SetParent(ring,false);
                    carrot.GetComponent<MeshFilter>().sharedMesh = carrotMesh;
                    carrot.GetComponent<MeshRenderer>().sharedMaterial = game.facets;
                }
                carrot.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ring.gameObject.SetActive(false);
            return ring;
        }

        static SkyMesh CarrotGeometry()
        {
            var mesh = new SkyMesh();
            var tip = new Vector3(.018f,-.246f,0);
            var crown = new Vector3(0,.092f,0);
            Vector3 Rim(int i, float y, float radius)
            {
                float a = i*Mathf.PI/4f;
                return new Vector3(Mathf.Cos(a)*radius,y,Mathf.Sin(a)*radius);
            }
            var orange = SkyMesh.Paint("ff7416");
            var gold = SkyMesh.Paint("ff9b22");
            var shade = SkyMesh.Paint("ed510b");
            for (int i = 0; i < 8; i++)
            {
                Vector3 a = Rim(i,-.115f,.056f), b = Rim(i+1,-.115f,.056f);
                Vector3 c = Rim(i,.046f,.098f), d = Rim(i+1,.046f,.098f);
                Vector3 e = Rim(i,.084f,.068f), f = Rim(i+1,.084f,.068f);
                mesh.Tri(tip,b,a,orange);
                mesh.Quad(a,b,d,c,i%3==0 ? shade : orange);
                mesh.Quad(c,d,f,e,gold);
                mesh.Tri(e,f,crown,orange);
            }
            // Fold each leaf along a raised spine.
            void Leaf(Vector3 end, float width, string lit, string dark)
            {
                Vector3 stem = new Vector3(0,.078f,0);
                var middle = Vector3.Lerp(stem,end,.62f);
                var side = Vector3.Cross(end-stem,Vector3.forward).normalized*width;
                var ridge = middle-Vector3.forward*.027f;
                var left = SkyMesh.Paint(lit);
                var right = SkyMesh.Paint(dark);
                mesh.Tri(stem,middle-side,ridge,left);
                mesh.Tri(ridge,middle-side,end,left);
                mesh.Tri(stem,ridge,middle+side,right);
                mesh.Tri(ridge,end,middle+side,right);
            }
            Leaf(new Vector3(-.13f,.211f,.014f),.044f,"a4e142","55af24");
            Leaf(new Vector3(.123f,.205f,.026f),.046f,"81cc27","379327");
            Leaf(new Vector3(.012f,.267f,-.024f),.046f,"b5ed42","58bd27");
            return mesh;
        }

        public void Dispose()
        {
            CloseCapture();
            Application.targetFrameRate=originalFrameRate;
            events?.Dispose();
            policy?.Dispose();
            sprintPolicy?.Dispose();
            if (entries) { entries.SetActive(false); UnityEngine.Object.Destroy(entries); }
            if (rig) UnityEngine.Object.Destroy(rig);
            AudioListener.pause = false;
        }
    }
}
