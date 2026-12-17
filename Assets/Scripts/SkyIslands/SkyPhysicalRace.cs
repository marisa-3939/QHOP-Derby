using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.InferenceEngine;
using UnityEngine;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace : IDisposable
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
        readonly float[] speedClock, lineClock;
        readonly HorseSprintStamina[] stamina = new HorseSprintStamina[HorseCount];
        readonly float[] entrySpeed = new float[HorseCount];
        readonly bool[] decisions = new bool[HorseCount];
        readonly SkyRider[] riders = new SkyRider[HorseCount];
        readonly Transform[] carrots = new Transform[HorseCount];
        readonly Transform[] heads = new Transform[HorseCount];
        readonly float[] fallStarted = new float[HorseCount];
        readonly int[] recoveries = new int[HorseCount];
        readonly int[] collisions = new int[HorseCount];
        readonly GameObject entries;
        readonly HorseRigDefinition rig;
        Mesh carrotMesh;
        readonly SkyRaceAudio audio;
        readonly SkyRaceMusic music;
        readonly HorseRaceSession race;
        readonly SkyObstacleRace obstacles;
        readonly string checkFolder;
        readonly bool shortCheck;
        readonly bool muted, originalAudioPause;
        readonly float originalVolume;
        bool Physical400 => game.Layout.Physical400;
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
        StreamWriter filmFrames;
        int filmIndex, gridFrames, filmRate;
        SimulationMode? gridSimulation;
        bool television;
        float groupStation, groupLateral;
        bool CapturingGrid => film!=null && !started;
        Texture2D framePixels;
        RenderTexture frameTarget;
        StreamWriter events;
        int tick, selected = -1, angle = SkyCourseObserver.Trackside, frames, slowFrames;
        int checkedFrames, emptyFrames, leaderOutside, obstacleOcclusions;
        float cameraStation, cameraRange, cameraLateral;
        Vector2 resultsScroll;
        float renderSeconds, nextReport = 10f;
        bool started, paused, settled, cameraSnapped;
        bool stagedCollision, stagedFall;
        string failure;
        public bool Recording => film!=null;
        public bool Live => started && !paused && !settled;
        public float Distance { get; private set; }

        public SkyPhysicalRace(SkyDerby game, Transform world)
        {
            this.game = game;
            originalFrameRate = Application.targetFrameRate;
            originalFov = game.view.fieldOfView;
            checkFolder = HorseExperimentSettings.Text("sky-race-output");
            shotMode=checkFolder.Length==0?"":HorseExperimentSettings.Text("sky-race-shots");
            if(DerbyFeed.Enabled) DerbyFeed.One.current=this;
            television=DerbyFeed.Enabled || HorseExperimentSettings.Text("sky-race-tv")=="1";
            priorCaptureDelta=Time.captureDeltaTime;
            originalAudioPause=AudioListener.pause;
            originalVolume=AudioListener.volume;
            muted=shotMode=="film" || HorseExperimentSettings.Text("sky-race-muted")=="1";
            if(muted)
            {
                AudioListener.volume=0f;
                AudioListener.pause=true;
                Debug.Log("SKY_RACE_MUTED "+SystemInfo.graphicsDeviceType+" audio="+AudioListener.volume);
            }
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
            simulationRate = shotMode!="film" && HorseExperimentSettings.Text("sky-race-fast") == "1" ? 12f :
                shortCheck || Physical400 ? 1f : BroadcastRate;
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
                if (!muted && HorseExperimentSettings.Text("sky-music","1")!="0")
                    music = SkyRaceMusic.Load(entries.transform);

                var ground = world.GetComponentInChildren<HorseGroundSurface>();
                var grip = new PhysicsMaterial("Sky race grip")
                    { staticFriction = 1f, dynamicFriction = 1f, frictionCombine = PhysicsMaterialCombine.Multiply };
                var trackCollider = ground.GetComponent<MeshCollider>();
                trackCollider.sharedMaterial = grip;
                entries.AddComponent<HorseRouteMeshOwner>().Initialize(null, grip);
                policy = new SkyRacePolicy(model,HorseCount);
                // Short audio checks retain their original cruise model and lanes.
                if (!shortCheck) sprintPolicy = LoadStrongHold(out speedClock,out lineClock);
                ConfigureHorses();

                race = new HorseRaceSession(horses, route.RaceLength, shortCheck ? 36f : Physical400 ? 540f : RaceLimitSeconds*BroadcastRate,
                    route: route, finishStation: shortCheck ? 60f : null);
                obstacles = new SkyObstacleRace(game.Landscape.Obstacles,HorseCount,Record);
                foreach (var horse in horses)
                {
                    horse.Locomotion.Commands(horse, route, route.Sample(0));
                    histories[horse.Id].Reset(Frame(horse));
                }
                if (checkFolder.Length != 0) Directory.CreateDirectory(checkFolder);
                if (!shortCheck) SetupObstacles();
                if (checkFolder.Length != 0)
                {
                    if (!shortCheck) OpenTelemetry();
                    CheckSurfaces(trackCollider,ground);
                    events = new StreamWriter(Path.Combine(checkFolder,"events.csv"), false);
                    events.WriteLine("seconds,horse,event,value");
                    if (shotMode=="film" && SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        // Synchronise the film with the 100 Hz race clock. Hold the
                        // horses at the grid while rendering the opening shot.
                        filmRate = Physical400 ? 50 : 25;
                        gridFrames = Physical400 ? 75 : 0;
                        film = new FileStream(Path.Combine(checkFolder,"trackside.mjpeg"),FileMode.Create,FileAccess.Write,FileShare.Read);
                        filmFrames = new StreamWriter(Path.Combine(checkFolder,"frames.csv"),false);
                        filmFrames.WriteLine("frame,tick,time,id,leader,s,speed,stamina,sprinting,holding,state,rank,x,y,depth");
                        Time.captureFramerate = filmRate;
                        Debug.Log($"SKY_FILM fps={filmRate} grid={gridFrames}");
                    }
                }
                // Complete the kinematic-to-dynamic handoff before the first
                // rendered frame, whether the start is manual or automatic.
                Time.fixedDeltaTime = .01f;
                foreach (var actor in horses)
                    foreach (var body in actor.bodies) body.isKinematic = false;
                Physics.SyncTransforms();
                if (gridFrames==0 && (checkFolder.Length!=0 || HorseExperimentSettings.Text("sky-race-autostart")=="1"))
                    Start();
                else
                {
                    // The first rendered frame can already have a fixed step
                    // queued. Keep even that step off the starting grid.
                    gridSimulation = Physics.simulationMode;
                    Physics.simulationMode = SimulationMode.Script;
                    Time.timeScale = 0f;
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
        float RaceSeconds(float simulated)=>shortCheck||Physical400?simulated:simulated/BroadcastRate;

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
                var entry = DerbyFeed.Enabled ? DerbyFeed.One.roster.Horses[i] : null;
                var root = new GameObject(entry?.name ?? ("Horse " + (i+1)));
                root.transform.SetParent(entries.transform, false);
                var horse = root.AddComponent<HorseActor>();
                horses.Add(horse);
                stamina[i] = entry == null ? new HorseSprintStamina() :
                    new HorseSprintStamina(entry.SprintSeconds, entry.RechargeSeconds);
                horse.Initialize(i,entry?.body ?? new HorseConfig(),game.horse,rig,game.coats[DerbyFeed.Colour(i)],true, !graphics,
                    massProfile: shortCheck ? null : StrongHoldRig);
                horse.EnableOneWayFalls();
                horse.ExternalActionMode = true;
                horse.SynchronizeRecoveryAction = true;
                horse.Locomotion.Enabled = true;
                horse.Locomotion.Profile = shortCheck ? "default" : "r19-canter-phase-knee-planar-yaw2-rate15";
                horse.ConfigureStyle(shortCheck ? .6f : .35f);
                horse.GuidanceOffset = shortCheck ? (i-3.5f)*2.7f : StartingLane(DerbyFeed.Enabled?DerbyFeed.One.gates[i]:i);
                if (winterCheck && (i==0 || i==HorseCount-1)) horse.GuidanceOffset = i==0 ? -11.2f : 11.2f;
                horse.UnifiedGait = new HorseUnifiedGait(0f);
                horse.SetGaitPlan(new HorseGaitPlan { steps = new[] {
                    new HorseGaitCommand { gait = "canter", speed = Command, lead = shortCheck && i%2==1 ? "right" : "left" }
                } });
                traffic.Register(horse);
                horse.PlaceOnRoute(route, 0f, horse.GuidanceOffset, 0f);
                if (graphics)
                {
                    // Emphasize the silhouette on both the coat and its ink outline.
                    // The locomotion rig uses the smaller physical measurements.
                    if (entry != null)
                        foreach (var mesh in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            int shape = mesh.sharedMesh.GetBlendShapeIndex(entry.coatBulk >= 1f ? "BulkFat" : "BulkThin");
                            if (shape >= 0) mesh.SetBlendShapeWeight(shape, Mathf.Abs(entry.coatBulk - 1f) / .15f * 100f);
                        }
                    var body = root.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
                    body.color = game.coats[DerbyFeed.Colour(i)].color;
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
            var frame = HorseRaceObservation.Frame(horse,result,(ModelCourse-station)/2.35f,
                ModelCourse,0,Mathf.Min(recoveries[horse.Id],10),station);
            if (!shortCheck)
            {
                // Restore the training normalization for lateral position. At the
                // grid the observation has no lane error or previous fall history.
                if (tick==0) frame[199]=0;
                frame[200]=.5f+frame[199]*.5f;
                frame[201]=1f-frame[200];
                if (entrants[horse.Id].forget) frame[212]=frame[214]=0;
            }
            return frame;
        }

        void ReturnToCruise(int id)
        {
            var horse = horses[id];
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
            if (tick%5 == 0) SpeedSample(id);
            if (tick > 0 && budget.Advance(Time.fixedDeltaTime,cruising))
                ReturnToCruise(id);
            bool left = horse.GaitProgram.Current.lead == "left";
            if (budget.Sprinting && horse.Condition == HorseCondition.Unstable)
            {
                budget.OnFall();
                ReturnToCruise(id);
            }
            if (tick%5 == 0 && tick>=launchTick && Eligible(id) && budget.TryRequest(cruising))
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
                Record("Acceleration",id,0);
            }
            if (!budget.Sprinting) return;
            horse.Locomotion.CommandSpeed = horse.GaitProgram.Current.speed = RequestedPace(id,entrySpeed[id],16f);
            var path = SpeedPriority(id) ? speedClock : lineClock;
            horse.Locomotion.GallopCadence = Mathf.Clamp(
                budget.SprintCadence(left,path) + CadenceDelta(id) + InitialCadence(id), 1.8f, 3.2f);
        }

        void Decide()
        {
            traffic.Update(horses, race, 5f * Time.fixedDeltaTime);
            bool any = false;
            for (int id = 0; id < HorseCount; id++)
            {
                var horse = horses[id];
                var result = race.Results[id];
                decisions[id] = !result.finished && !result.dnf && (horse.IsPolicyActive || horse.AwaitingRecoveryAction);
                if (!decisions[id]) continue;
                if (shortCheck)
                    horse.GuidanceOffset = game.Landscape.Obstacles.Guide(result.routeS,traffic.Lane(id),result.lateralError);
                else UpdateGuidance(id);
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
                if (shortCheck) policy.Queue(id,observation);
                else
                {
                    if (tick==0) observation[1108]=0;
                    var input = dual[id].Prepare(observation,stamina[id].Sprinting);
                    policy.Queue(id,dual[id].Anchor());
                    sprintPolicy.Queue(id,input);
                }
            }
            if (!any) return;
            policy.Decide();
            sprintPolicy?.Decide();
            for (int id = 0; id < HorseCount; id++)
            {
                if (!decisions[id]) continue;
                var cruise = policy.Action(id);
                var action = shortCheck ? cruise : RaceAction(id,cruise);
                if (!horses[id].SetExternalAction(action))
                    throw new InvalidOperationException("Invalid action for horse " + (id+1));
            }
        }

        void ReleaseGrid()
        {
            if (!gridSimulation.HasValue) return;
            Physics.simulationMode = gridSimulation.Value;
            gridSimulation = null;
        }

        void Start()
        {
            if (started) return;
            ReleaseGrid();
            Time.timeScale = simulationRate;
            if(!shortCheck && simulationRate<=BroadcastRate && originalFrameRate<0)
                Application.targetFrameRate=60;
            Application.runInBackground = true;
            started = true;
            music?.Play();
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
                fallStarted[id] = race.Elapsed;
                audio.Dazed(id,value.point);
            }
            if (value.type != HorseEventType.Recovery) return;
            if (!shortCheck) AuditReturn(id,value.point);
            recoveries[id]++;
            if (!shortCheck)
            {
                BeginRejoin(id);
                OnRootRestart(id);
            }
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
                else
                {
                    obstacles.Step(horses,race);
                    if (tick%5==0) RefreshGeometry();
                }
                if (sprintPolicy != null)
                    for (int id = 0; id < HorseCount; id++) UpdateSprint(id);
                if (tick%5==0)
                {
                    Decide();
                    if (!shortCheck)
                    {
                        MarkTrail();
                        LogMovement();
                    }
                }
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
            if (!shortCheck) ReportSustain();
            CloseTelemetry();
            if (film==null) CloseCapture();
            settled = true;
            audio.PlayImpacts(race.Elapsed);
            Record("Settlement",-1,race.Results.Count(r => r.finished));
            events?.Dispose();
            events = null;
            var report = new Receipt {
                controller = shortCheck ? "SkyCruise" : "strongHold", profile = shortCheck ? "" : StrongHoldId,
                model = Checkpoint, route = route.Hash, courseSeed = game.routeSeed, scenerySeed = game.scenerySeed,
                length = Metres(race.Distance), duration = RaceSeconds(race.Elapsed), wallSeconds=(float)elapsed.Elapsed.TotalSeconds, scale=simulationRate,
                physicsLength=race.Distance,simulationSeconds=race.Elapsed,
                obstacleCount=game.Landscape.Obstacles.items.Count,tripSeed=obstacles.seed,
                highPasses=obstacles.highPasses,blockedCrossings=obstacles.blockedCrossings,
                lowContacts=obstacles.attempts,trips=obstacles.trips,activations=obstacles.activations,
                finished = race.Results.Count(r => r.finished),
                checkedFrames=checkedFrames, emptyFrames=emptyFrames, leaderOutside=leaderOutside,
                obstacleOcclusions=obstacleOcclusions,
                renderedFps = elapsed.ElapsedMilliseconds>0 ? frames*1000f/elapsed.ElapsedMilliseconds : 0f, framesOver33ms = slowFrames,
                horses = race.Results.Select((r,i) => new Entrant { number = i+1, rank = r.rank,
                    metres = Metres(r.finished ? race.Distance : r.highWater), time = RaceSeconds(r.finished ? r.finishTime : r.settledTime),
                    actualTime=r.finished ? r.finishTime : r.settledTime, physicalMetres=r.finished ? race.Distance : r.highWater,
                    family=shortCheck?"Cruise":Family(i), holdCalls=heldCalls[i],
                    falls = r.falls,recoveries = recoveries[i],collisions = collisions[i], outcome = r.finished ? "finished" : r.reason }).ToArray()
            };
            if (checkFolder.Length != 0) File.WriteAllText(Path.Combine(checkFolder,"race.json"),JsonUtility.ToJson(report,true));
            Debug.Log("SKY_RACE_RESULT " + JsonUtility.ToJson(report));
            if (film==null && HorseExperimentSettings.Text("sky-race-quit") == "1")
                Application.Quit(report.finished > 0 ? 0 : 2);
        }

        [Serializable] sealed class Receipt
        {
            public string controller,profile,model,route;
            public int courseSeed,scenerySeed,finished,framesOver33ms,checkedFrames,emptyFrames,leaderOutside;
            public int obstacleCount,tripSeed,highPasses,blockedCrossings,lowContacts,trips,activations,obstacleOcclusions;
            public float length,duration,renderedFps,wallSeconds,scale,physicsLength,simulationSeconds;
            public Entrant[] horses;
        }

        [Serializable] sealed class Entrant
        {
            public int number,rank,falls,recoveries,collisions;
            public float metres,time,actualTime,physicalMetres;
            public string family;
            public int holdCalls;
            public string outcome;
        }

        void RecordAudio(string type, int id, float value)
        {
            if (type == "Impact" || type == "Contact") collisions[id]++;
            Record(type,id,value);
        }

        void Record(string type, int id, float value)
        {
            // These events affect steering even when no diagnostics were requested.
            if (!shortCheck)
            {
                ObserveEvent(type,value);
                if (type=="Impact" || type=="Contact") shakenAt[id]=race.Elapsed;
            }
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
            if (music != null && started && !paused)
                music.Update(race, game.Layout, courseStart + Distance, settled);
            if(DerbyFeed.Enabled){ShowUpdate();return;}
            if (film!=null) { CountFrame(); return; }
            if (Input.GetKeyDown(KeyCode.Space)) TogglePause();
            if (Input.GetKeyDown(KeyCode.B))
            {
                television=!television;
                selected=-1;
                angle=SkyCourseObserver.Trackside;
                cameraSnapped=false;
            }
            if (Input.GetKeyDown(KeyCode.C)) { angle = (angle+1)%3; cameraSnapped = false; }
            if (Input.GetKeyDown(KeyCode.Alpha0)) { selected = -1; cameraSnapped = false; }
            for (int i = 0; i < HorseCount; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1+i)) { selected = i; cameraSnapped = false; }
            CountFrame();
        }

        void CountFrame()
        {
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
            AudioListener.pause = muted || paused;
        }

        // Optional TV lens. Use the same race camera and clock and keep the
        // regular pack pose for the finish. Framing never feeds back into the AI.
        Pose TelevisionPose(Pose wide, float head, bool finishing, float dt)
        {
            if (finishing || settled) return wide;
            float progress=Mathf.Clamp01(head/route.RaceLength);
            static float Ease(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float Window(float a,float b,float c,float d) => Ease(progress,a,b)*(1f-Ease(progress,c,d));
            float grid=1f-Ease(progress,.045f,.115f);
            float first=Window(.125f,.19f,.245f,.34f);
            float middle=Window(.382f,.445f,.50f,.583f);
            float last=Window(.606f,.69f,.792f,.877f);
            float blend=grid+first+middle+last;

            // Average the leading cluster, so a change of leader never whips
            // the lens across the track. Do not chase individual hoof motion.
            float sum=0f, weighted=0f;
            for(int i=0;i<HorseCount;i++)
            {
                var r=race.Results[i];
                if (r.dnf || r.finished) continue;
                float weight=Mathf.Clamp01(1f-(head-r.routeS)/9f);
                sum+=weight;
                weighted+=weight*r.lateralError;
            }
            float center=Mathf.Clamp(weighted/Mathf.Max(sum,.01f),-7f,7f);
            float pan=cameraSnapped ? 1f-Mathf.Exp(-6f*dt) : 1f;
            groupStation=Mathf.Lerp(groupStation,head,pan);
            groupLateral=Mathf.Lerp(groupLateral,center,cameraSnapped?1f-Mathf.Exp(-2f*dt):1f);
            if (blend<=0f) return wide;

            float station=groupStation+grid*3.1f;
            var f=route.Sample(station);
            var along=(route.Sample(station+3).position-route.Sample(station-3).position).normalized;
            var side=Vector3.Cross(Vector3.up,along).normalized;
            var target=f.position+side*groupLateral+Vector3.up*1.8f;
            float yaw=grid*25f-first*13f+middle*18f-last*6f;
            float pitch=Mathf.Lerp(18.5f,14f,first+middle+last)*Mathf.Deg2Rad;
            var boom=(Quaternion.AngleAxis(-yaw,Vector3.up)*side)*Mathf.Cos(pitch)+Vector3.up*Mathf.Sin(pitch);
            // Keep the camera outside the play surface even at the tightest zoom.
            var close=new Pose(target+boom*48f,Quaternion.LookRotation(-boom));
            game.view.fieldOfView=20.5f*grid+15.8f*first+17f*middle+13.8f*last+
                SkyCourseObserver.SideFov*(1f-blend);
            return new Pose(Vector3.Lerp(wide.position,close.position,blend),
                Quaternion.Slerp(wide.rotation,close.rotation,blend));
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
            if (television && selected<0) pose=TelevisionPose(pose,head,finishing,dt);
            game.view.transform.SetPositionAndRotation(pose.position,pose.rotation);
            if(Live && selected<0 && checkFolder.Length>0){
                bool any=false;
                for(int i=0;i<HorseCount;i++){
                    if(race.Results[i].finished || race.Results[i].dnf)continue;
                    var p=game.view.WorldToViewportPoint(horses[i].Torso.position);
                    bool inside=p.z>0 && p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1;
                    if(!inside && i==focusId)leaderOutside++;
                    if(inside && horses[i].Condition==HorseCondition.Standing){
                        foreach(var h in game.Landscape.Obstacles.items){
                            if(Mathf.Abs(h.station-race.Results[i].routeS)>9f ||
                               !h.Covers(pose.position,horses[i].Torso.position))continue;
                            obstacleOcclusions++;
                            Record("Occluded",i,h.station);
                            break;
                        }
                    }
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
                filmFrames?.Dispose();filmFrames=null;
                Debug.Log($"SKY_FILM_SAVED frames={filmIndex} fps={filmRate}");
            }
            if(frameTarget)RenderTexture.ReleaseTemporary(frameTarget);
            if(framePixels)UnityEngine.Object.Destroy(framePixels);
            frameTarget=null;framePixels=null;
        }
        void SaveFilmStats(Camera cam)
        {
            int focus=Leader();
            for (int i=0; i<HorseCount; i++)
            {
                var result=race.Results[i];
                var h=horses[i];
                var position=cam.WorldToViewportPoint(h.Torso.transform.position);
                var s=stamina[i];
                bool holding=s.Sprinting && heldCalls[i]!=0 && tick-lastHold[i]<=5;
                filmFrames.WriteLine(FormattableString.Invariant($"{filmIndex},{tick},{race.Elapsed:F3},{i+1},{focus+1},{result.routeS:F4},{rate[i]:F4},{s.RemainingSeconds:F3},{(s.Sprinting?1:0)},{(holding?1:0)},{h.Condition},{result.rank},{position.x:F5},{position.y:F5},{position.z:F3}"));
            }
            filmIndex++;
            if (filmIndex%250==0) filmFrames.Flush();
        }

        void CaptureCheck(){
            if(film==null && (frames==0 || settled || shotMode!="1" || renderSeconds<nextShot))return;
            var cam=game.view;
            var previous=cam.targetTexture;var active=RenderTexture.active;
            if(!frameTarget){
                bool hd = film!=null && Physical400;
                frameTarget=RenderTexture.GetTemporary(hd?1920:1600,hd?1080:900,24);
                framePixels=new Texture2D(frameTarget.width,frameTarget.height,TextureFormat.RGB24,false);
            }
            try{
                cam.targetTexture=frameTarget;cam.Render();RenderTexture.active=frameTarget;
                framePixels.ReadPixels(new Rect(0,0,frameTarget.width,frameTarget.height),0,0,false);
                var bytes=framePixels.EncodeToJPG(92);
                if(film!=null){
                    film.Write(bytes,0,bytes.Length);
                    SaveFilmStats(cam);
                }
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
            // Finish can fire between two film frames. Keep the last camera pose
            // through settlement instead of cutting back to the winner.
            if(DerbyFeed.Enabled && (settled || paused))return;
            if (settled && film!=null)
            {
                DrawCarrots();
                CaptureCheck();
                CloseCapture();
                if (HorseExperimentSettings.Text("sky-race-quit")=="1")
                    Application.Quit(failure!=null ? 1 : race.Results.Any(r=>r.finished) ? 0 : 2);
                return;
            }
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
        }

        // LateUpdate calls this after the course has applied its visibility pass.
        public void CaptureFrame()
        {
            if (settled) return;
            CaptureCheck();
            if (CapturingGrid && filmIndex>=gridFrames) Start();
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
                float elapsed = race.Elapsed-fallStarted[i];
                for (int j = 0; j < ring.childCount; j++)
                {
                    float phase = elapsed*4.2f+j*2f*Mathf.PI/3f;
                    float x = Mathf.Cos(phase), z = Mathf.Sin(phase);
                    var carrot = ring.GetChild(j);
                    float bob = .045f*Mathf.Sin(elapsed*6.4f+j*2f*Mathf.PI/3f);
                    carrot.localPosition = new Vector3(.55f*x, .302f*z+bob, .42f*z);
                    // Spin around the root-to-leaf axis before tilting into the orbit.
                    var tilt = Quaternion.Euler(8f*x, 0f, -22f*x+12f*z);
                    carrot.localRotation = tilt*Quaternion.AngleAxis(elapsed*180f+j*120f, Vector3.up);
                    carrot.localScale = Vector3.one*(1f-.10f*z);
                }
            }
        }

        public void GUI()
        {
            if (film!=null) return;
            float height = Mathf.Min(settled ? 374f : sprintPolicy != null ? 222f : 152f, Screen.height-32f);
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
                if (!shortCheck && GUILayout.Button(Physical400 ? "Switch to tour distance" : "Switch to 400 m"))
                    game.ToggleRaceLength();
            }
            string cameraName=selected>=0?$"Horse {selected+1}":television && angle==SkyCourseObserver.Trackside?"TV":"Auto";
            GUILayout.Label(cameraName+"     0 Auto    1–8 Follow    C Camera    B TV    H Hide");
            GUILayout.Label($"{race.Results.Count(r=>r.finished)} finished  ·  {race.Results.Count(r=>r.dnf)} retired");
            if (sprintPolicy != null && !settled)
            {
                int id = selected < 0 ? Leader() : selected;
                string mode = horses[id].Condition != HorseCondition.Standing ? "Recovering" :
                    !started ? "Ready" : stamina[id].Sprinting ? "Sprint" : "Cruise";
                GUILayout.Label($"#{id+1}  {Family(id)}  ·  {mode}  ·  {Mathf.Max(0f,rate[id]):F1} m/s  ·  {stamina[id].RemainingSeconds:0.0} s left");
                if (!started) GUILayout.Label("strongHold    1–4  Speed    5–8  Line    ·    Auto sprint");
            }
            if (failure != null) GUILayout.Label(failure);
            else if (settled)
            {
                resultsScroll = GUILayout.BeginScrollView(resultsScroll);
                foreach (var r in race.Results.Select((result,i)=>(result,i)).OrderBy(r=>r.result.rank==0?99:r.result.rank))
                    GUILayout.Label($"#{r.i+1}   {Family(r.i)}   {(r.result.finished?$"Place {r.result.rank}   {RaceSeconds(r.result.finishTime):F2}s":$"DNF   {r.result.reason}   {Metres(r.result.highWater):F0} m")}");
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
            ReleaseGrid();
            CloseCapture();
            Application.targetFrameRate=originalFrameRate;
            events?.Dispose();
            CloseTelemetry();
            policy?.Dispose();
            sprintPolicy?.Dispose();
            if (entries) { entries.SetActive(false); UnityEngine.Object.Destroy(entries); }
            if (rig) UnityEngine.Object.Destroy(rig);
            AudioListener.pause = originalAudioPause;
            if (muted) AudioListener.volume = originalVolume;
        }
    }
}
