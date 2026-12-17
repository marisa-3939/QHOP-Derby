using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace QHop
{
    // Native segment accounting and optional event evidence. Neither participates in the reward.
    public sealed class HorseGaitEvidence : IDisposable
    {
        public const string Contract="r19-gait-evidence-v5:post-physics;full-command-speed-band-plus-legacy-post2;explicit-applied-reference-validity;flight-physical-clock-boundaries-and-load-before-after;unchanged-events-v2";
        [Serializable] public sealed class Segment
        {
            public int index,task,ticks,stableTicks,speedTicks,fullSpeedTicks,activeTicks,participationTicks;
            public int withinOneMetreTicks;
            public int cycles,correctCycles,matchingLeadCycles,synchronyCycles,missingCycles;
            public int maximumConsecutiveFlightCycles;
            public int longestAirborneSteps;
            public int lowSpeedTicksFirst4;
            public float recoverySeconds=-1f,lastThreeSpeed=-1f;
            public ShiftWindow[] shiftWindows;
            public HorseFlightEvidence.Window[] flightWindows;
            public RacingEvidence racingSprint;
            public string gait,lead;
            public float startTime,endTime,startS,endS,commandSpeed,lateralErrorMean,insideFraction;
            public float contactPointSlipMean,contactPointSlipP95;
            public double impulseSum,slipImpulseSum;
            // Exact commanded speed accounting includes startup and every shift.
            // Preserve the old post-2s numerator/denominator for historical comparison.
            public void CountSpeedTick(float speed,float clockEnd)
            {
                ticks++;
                bool inBand=speed>=commandSpeed*.8f&&speed<=commandSpeed*1.2f;
                if(inBand)fullSpeedTicks++;
                if(clockEnd>2f){stableTicks++;if(inBand)speedTicks++;}
            }
        }
        [Serializable] public sealed class RacingCycle
        {
            public float startTime,endTime,startS,endS,speed;
            public bool qualified,inBend;
        }
        [Serializable] public sealed class RacingEvidence
        {
            public int ticks,windowTicks,windowSpeedTicks,infeasibleTicks,maximumSaturatedAxes;
            public int strideLimitedTicks,workspaceLimitedTicks,rateLimitedTicks;
            public float maximumProjection,maximumRateLimitedFraction,maximumSpeed,first12Time=-1f;
            public RacingCycle[] cycles;
        }
        [Serializable] public sealed class ShiftWindow
        {
            public int matching,cycles;
            public double load,weightedSlip;
            public double[] slipHistogram=new double[401];
        }
        [Serializable] sealed class Event
        {
            public string contract=Contract;
            public bool mechanicalCaptureEnabled,appliedReferenceInitialized;
            public int area,episode,horse,segment;
            public float s,speed,phase,commandSpeed;
            public string commandGait,commandLead,condition;
            public HorseGaitTracker.Measurement measurement;
            public bool[] contacts;
            public float[] load,pointSlip,appliedTargets,measured,appliedTargetVelocity,plannedSupport;
            public float[] appliedLegPhase;
        }
        readonly HorseActor horse;
        readonly List<Segment> segments=new List<Segment>();
        readonly int area,episode;
        readonly bool traceSprintCycles = Environment.GetEnvironmentVariable("QHOP_TRACE_SPRINT_CYCLES") == "1";
        readonly StreamWriter stream;
        readonly long[] histogramStart=new long[401];
        Segment current;
        float lateralIntegral;
        int insideTicks;
        HorseFlightEvidence flightEvidence;
        HorseGaitProgram observedProgram;
        double impulseStart,slipStart;
        readonly Queue<(float clock,float speed)> recentSpeed = new Queue<(float,float)>();
        readonly Queue<(float duration,float speed)> recentCycles = new Queue<(float,float)>();
        int consecutive;
        float recoveryStart;
        readonly List<RacingCycle> racingCycles=new List<RacingCycle>();
        float previousRacingS,leadCycleStartS;
        bool racingPositionValid,racingCycleStartValid,loadedFore,loadedHind;
        public const string StrideContract="racing-stride-v1:causal-landing-ages;qualified-cycle-reward";
        int racingStreak, targetRacingStreak;
        public int RacingStreak => horse.Gait.Clock-racingCycleEnd<=.75f?racingStreak:0;
        internal bool RecentRacingCyclesAtSpeed(int count, float speed)
        {
            if (count < 1 || RacingStreak < count || racingCycles.Count < count) return false;
            for (int i = racingCycles.Count - count; i < racingCycles.Count; i++)
                if (!racingCycles[i].qualified || racingCycles[i].speed < speed) return false;
            return true;
        }
        float racingCycleEnd=-10f, pendingRacingReward;
        public float TakeRacingReward()
        {
            float value=pendingRacingReward;
            pendingRacingReward=0f;
            return value;
        }
        public bool GallopingAtCommand => consecutive>=3 && (flightEvidence?.ConsecutiveCycles??0)>=3;
        internal int ConsecutiveQualifiedFlightCycles => flightEvidence?.ConsecutiveCycles ?? 0;
        public float RecentQualifiedFlightSupport => flightEvidence?.RecentQualifiedSupport(horse.Gait.Clock) ?? 0f;

        public void Interrupt()
        {
            flightEvidence?.Interrupt();
            recentCycles.Clear();
            recentSpeed.Clear();
            consecutive=0;
            racingStreak=targetRacingStreak=0;
            racingCycleEnd=-10f;
            pendingRacingReward=0f;
            racingPositionValid=racingCycleStartValid=loadedFore=loadedHind=false;
        }

        public HorseGaitEvidence(HorseActor horse,string directory,int area,int episode)
        {
            this.horse=horse;this.area=area;this.episode=episode;
            if(directory!="")
            {
                horse.CaptureMechanicalTargets=true;
                Directory.CreateDirectory(directory);
                string path=Path.Combine(directory,"area-"+area+"-episode-"+episode+"-horse-"+horse.Id+".jsonl");
                stream=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read));
            }
            horse.Gait.Measured=OnMeasurement;
        }
        public void Observe(float dt)
        {
            int index=horse.GaitProgram==null?0:horse.GaitProgram.Index;
            if(current==null||current.index!=index||observedProgram!=horse.GaitProgram)
            {
                FinishCurrent();
                if (observedProgram != horse.GaitProgram) Interrupt();
                observedProgram=horse.GaitProgram;
                var command=horse.GaitProgram?.Current;
                current=new Segment{index=index,task=horse.GaitTask,startTime=horse.Gait.Clock,startS=horse.RouteS,
                    commandSpeed=horse.Locomotion.CommandSpeed,lead=command?.lead??(horse.Locomotion.RightLead?"right":"left"),
                    gait=command?.gait??(horse.GaitTask<0?"walk":horse.GaitTask==0?"trot":horse.GaitTask==1?"canter":"gallop")};
                segments.Add(current);lateralIntegral=0f;insideTicks=0;flightEvidence=new HorseFlightEvidence();
                if(horse.GaitProgram?.RacingSprint==true)current.racingSprint=new RacingEvidence();
                if(horse.UnifiedGait!=null)
                {
                    current.shiftWindows=new[]{new ShiftWindow(),new ShiftWindow(),new ShiftWindow(),new ShiftWindow()};
                    recentSpeed.Clear();recentCycles.Clear();consecutive=0;
                }
                impulseStart=horse.Contacts.ImpulseSum;slipStart=horse.Contacts.SlipImpulseSum;
                Array.Copy(horse.Contacts.SlipHistogram,histogramStart,401);
            }
            current.CountSpeedTick(horse.RouteSpeed,horse.Gait.Clock+dt);
            current.endTime=horse.Gait.Clock+dt;current.endS=horse.RouteS;
            if(current.shiftWindows!=null)ObserveShiftTick(dt);
            if(horse.RouteSpeed>.2f)
            {
                current.activeTicks++;
                if(horse.Gait.Participation>=1f)current.participationTicks++;
            }
            if(horse.Route!=null)
            {
                var sample=horse.Route.Sample(horse.RouteS);
                float error=Mathf.Abs(Vector3.Dot(horse.Torso.position-sample.position,sample.right));
                lateralIntegral+=error;
                if(error<=1f)current.withinOneMetreTicks++;
                if(error<=horse.Route.HalfWidth)insideTicks++;
            }
            bool contact=false,loaded=false;
            for(int foot=0;foot<4;foot++){contact|=horse.HoofContact[foot];loaded|=horse.Contacts.Load[foot]>=.05f;}
            flightEvidence.Step(horse.Gait.Clock+dt,dt,horse.RouteS,!contact,!horse.TorsoGrounded,
                horse.RouteSpeed>.2f&&Vector3.Dot(horse.Torso.rotation*Vector3.up,Vector3.up)>.55f,loaded);
            if(current.racingSprint!=null)ObserveRacingTick(dt);
        }

        void ObserveRacingTick(float dt)
        {
            var result=current.racingSprint;
            float s=horse.RouteS;
            result.ticks++;
            if(!horse.Locomotion.CommandFeasible)result.infeasibleTicks++;
            if(horse.Locomotion.StrideLimited)result.strideLimitedTicks++;
            if(horse.Locomotion.WorkspaceLimited)result.workspaceLimitedTicks++;
            if(horse.Locomotion.RateLimitedFraction>0f)result.rateLimitedTicks++;
            result.maximumSaturatedAxes=Mathf.Max(result.maximumSaturatedAxes,horse.Locomotion.Saturated);
            result.maximumProjection=Mathf.Max(result.maximumProjection,horse.Locomotion.WorkspaceProjection);
            result.maximumRateLimitedFraction=Mathf.Max(result.maximumRateLimitedFraction,horse.Locomotion.RateLimitedFraction);
            if(racingPositionValid)
            {
                float speed=(s-previousRacingS)/dt;
                result.maximumSpeed=Mathf.Max(result.maximumSpeed,speed);
                if(speed>=12f&&result.first12Time<0f)result.first12Time=horse.Gait.Clock+dt;
                if(s>=60f&&s<=180f)
                {
                    result.windowTicks++;
                    if(speed>=12f&&speed<=15f)result.windowSpeedTicks++;
                }
            }
            previousRacingS=s;
            racingPositionValid=true;
            for(int foot=0;foot<4;foot++)
            {
                if(!horse.HoofContact[foot]||horse.Contacts.Load[foot]<.05f)continue;
                if(foot<2)loadedFore=true;
                else loadedHind=true;
            }
        }

        void ObserveRacingCycle(HorseGaitTracker.Measurement value,bool correctLead)
        {
            float endS=horse.RouteS;
            if(racingCycleStartValid&&value.duration>0f)
            {
                var cycle=new RacingCycle{
                    startTime=value.eventTime-value.duration,endTime=value.eventTime,
                    startS=leadCycleStartS,endS=endS,speed=(endS-leadCycleStartS)/value.duration,
                    qualified=correctLead&&value.gait=="gallop"&&loadedFore&&loadedHind&&flightEvidence.QualifiedInCurrentCycle,
                    inBend=horse.Route!=null&&Mathf.Abs(horse.Route.Sample((leadCycleStartS+endS)*.5f).curvature)>=.005f
                };
                racingCycles.Add(cycle);
                if (traceSprintCycles && stream != null && value.gait == "gallop")
                    Debug.Log(FormattableString.Invariant(
                        $"QHOP_CYCLE_PROOF {area} {episode} {horse.Id} {cycle.endTime:R} {correctLead} {loadedFore} {loadedHind} {flightEvidence.QualifiedInCurrentCycle} {Mathf.Abs(cycle.startTime-racingCycleEnd)<=.025f}"));
                if (horse.MeasureRacingStride)
                {
                    // The distance anchor must be the same landing that starts this cycle.
                    bool adjacent=Mathf.Abs(cycle.startTime-racingCycleEnd)<=.025f;
                    cycle.qualified &= adjacent;
                    if(cycle.qualified)
                    {
                        racingStreak++;
                        float target=current.commandSpeed;
                        bool near=cycle.speed>=.9f*target && cycle.speed<=1.1f*target;
                        if(cycle.inBend) near=cycle.speed>=.5f*target && cycle.speed<=1.1f*target;
                        targetRacingStreak=near?targetRacingStreak+1:0;
                        if(near && horse.UseRacingCycleReward)
                            pendingRacingReward+=.35f+.08f*Mathf.Min(targetRacingStreak-1,4);
                    }
                    else racingStreak=targetRacingStreak=0;
                }
            }
            racingCycleEnd=value.eventTime;
            leadCycleStartS=endS;
            racingCycleStartValid=true;
            loadedFore=loadedHind=false;
        }
        int Window(float elapsed) => elapsed<=2f?0:elapsed<=4f?1:elapsed<=8f?2:3;

        void ObserveShiftTick(float dt)
        {
            float elapsed=current.endTime-current.startTime;
            recentSpeed.Enqueue((current.endTime,horse.RouteSpeed));
            while(recentSpeed.Peek().clock<current.endTime-3f)recentSpeed.Dequeue();
            if(elapsed<=4f&&horse.RouteSpeed<.6f)current.lowSpeedTicksFirst4++;
            var window=current.shiftWindows[Window(elapsed)];
            for(int i=0;i<4;i++)
            {
                float load=horse.Contacts.Load[i], slip=horse.Contacts.PointSlip[i];
                if(!horse.HoofContact[i]||load<.05f)continue;
                window.load+=load;window.weightedSlip+=load*slip;
                window.slipHistogram[Mathf.Clamp(Mathf.CeilToInt(slip/.025f),0,400)]+=load;
            }
        }

        void ObserveShiftCycle(HorseGaitTracker.Measurement value,bool matching)
        {
            var window=current.shiftWindows[Window(value.eventTime-current.startTime)];
            window.cycles++;
            if(matching)window.matching++;
            float start=value.eventTime-value.duration, sum=0f;
            int count=0;
            foreach(var item in recentSpeed)
                if(item.clock>start && item.clock<=value.eventTime+.0001f){sum+=item.speed;count++;}
            if(count==0 || value.duration<=0f){consecutive=0;recentCycles.Clear();current.lastThreeSpeed=-1f;return;}
            float speed=sum/count;
            recentCycles.Enqueue((value.duration,speed));
            if(recentCycles.Count>3)recentCycles.Dequeue();
            if(recentCycles.Count==3)
            {
                float time=0f, distance=0f;
                foreach(var item in recentCycles){time+=item.duration;distance+=item.duration*item.speed;}
                current.lastThreeSpeed=distance/time;
            }
            if(!matching||speed<current.commandSpeed*.8f||speed>current.commandSpeed*1.2f)
            {consecutive=0;return;}
            if(consecutive++==0)recoveryStart=Mathf.Max(0f,start-current.startTime);
            if(consecutive==3&&current.recoverySeconds<0f)current.recoverySeconds=recoveryStart;
        }
        void OnMeasurement(HorseGaitTracker.Measurement value)
        {
            if(current!=null&&value.kind=="cycle")
            {
                current.cycles++;if(value.valid)current.correctCycles++;
                bool correctLead=value.valid&&(current.task<1||value.lead==current.lead);
                if(correctLead)current.matchingLeadCycles++;
                if(current.shiftWindows!=null)ObserveShiftCycle(value,correctLead);
                if(value.synchrony)current.synchronyCycles++;if(value.missing)current.missingCycles++;
                if(current.racingSprint!=null)ObserveRacingCycle(value,correctLead);
                flightEvidence.CloseCycle(correctLead&&value.gait=="gallop");
                current.maximumConsecutiveFlightCycles=flightEvidence.MaximumConsecutiveCycles;
            }
            if(stream==null)return;
            var row=new Event{area=area,episode=episode,horse=horse.Id,segment=current==null?0:current.index,
                s=horse.RouteS,speed=horse.RouteSpeed,phase=horse.Locomotion.Phase,commandSpeed=horse.Locomotion.CommandSpeed,
                commandGait=current?.gait,commandLead=current?.lead,condition=horse.Condition.ToString(),measurement=value,
                contacts=horse.HoofContact,load=horse.Contacts.Load,pointSlip=horse.Contacts.PointSlip,
                appliedTargets=horse.AppliedTargetsForMeasurement,appliedTargetVelocity=horse.AppliedVelocitiesForMeasurement,
                measured=horse.LegJoints.ConvertAll(x=>x.Measured).ToArray(),
                mechanicalCaptureEnabled=horse.CaptureMechanicalTargets,
                appliedReferenceInitialized=horse.CaptureMechanicalTargets&&horse.AppliedReferenceInitialized,
                plannedSupport=horse.CaptureMechanicalTargets&&horse.AppliedReferenceInitialized?horse.AppliedPlannedSupport:null,
                appliedLegPhase=horse.CaptureMechanicalTargets&&horse.AppliedReferenceInitialized?horse.AppliedLegPhase:null};
            stream.WriteLine(JsonUtility.ToJson(row));
            if(value.kind=="cycle")stream.Flush();
        }
        void FinishCurrent()
        {
            if(current==null)return;
            current.flightWindows=flightEvidence.Windows;current.longestAirborneSteps=flightEvidence.LongestAirborneSteps;
            if(current.racingSprint!=null)current.racingSprint.cycles=racingCycles.ToArray();
            current.lateralErrorMean=lateralIntegral/Mathf.Max(1,current.ticks);
            current.insideFraction=(float)insideTicks/Mathf.Max(1,current.ticks);
            current.impulseSum=horse.Contacts.ImpulseSum-impulseStart;
            current.slipImpulseSum=horse.Contacts.SlipImpulseSum-slipStart;
            current.contactPointSlipMean=current.impulseSum>0?(float)(current.slipImpulseSum/current.impulseSum):0f;
            long total=0,seen=0;
            for(int bucket=0;bucket<401;bucket++)total+=horse.Contacts.SlipHistogram[bucket]-histogramStart[bucket];
            current.contactPointSlipP95=0f;
            for(int bucket=0;bucket<401&&total>0;bucket++)
            {seen+=horse.Contacts.SlipHistogram[bucket]-histogramStart[bucket];if(seen>=total*.95){current.contactPointSlipP95=bucket*.025f;break;}}
        }
        public Segment[] Report(){FinishCurrent();stream?.Flush();return segments.ToArray();}
        public void Dispose(){stream?.Dispose();}
    }
}
