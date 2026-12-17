using System;
using System.Collections.Generic;
using UnityEngine;
namespace QHop
{
    public sealed class HorseRaceResult
    {
        public bool distanceReached,finished,dnf;
        public float finishTime, settledTime;
        public int rank;
        public string reason;
        public float highWater,progressDelta;
        public float filteredPosture,filteredGround,filteredInactive,filteredBoundary;
        public float activeTime,stationaryTime;
        public float routeS,lateralError,headingError,routeSpeed;
        public float[] lateralErrorArcIntegral = new float[10], routeArcTime = new float[10];
        public float lateralErrorIntegral,insideTime,routeTime,trackingIntegral,slipIntegral,hoofContactTime,commandInfeasibleTime;
        public int falls;
        public HorseGentleRouteMetrics gentleRoute;
        public HorseOrderedGateReward gateReward;
        internal HorseCondition previousCondition;
    }
    public sealed class HorseRaceSession
    {
        readonly IReadOnlyList<HorseActor> horses;
        readonly HorseRaceResult[] results;
        readonly HorseRouteProgress[] progress;
        readonly HorseRoute physicalTrack;
        readonly float[] physicalStations;
        readonly float timeout;
        readonly bool fixedWindow,fallTerminatesEpisode;
        readonly float? finishStation;
        int nextRank=1;
        public HorseRoute Route {get;private set;}
        public float Distance=>finishStation??Route.RaceLength;
        public float Timeout=>timeout;
        public float Elapsed {get;private set;}
        public IReadOnlyList<HorseRaceResult> Results=>results;
        public float NextGateFor(int horseId)=>progress[horseId].NextGate;
        public bool Complete {get;private set;}
        public HorseRaceSession(IReadOnlyList<HorseActor> horses,float distance,float timeout,bool fixedWindow=false,bool fallTerminatesEpisode=false,HorseRoute route=null,
            HorseRoute physicalTrack=null,float? finishStation=null)
        {
            this.horses=horses;this.timeout=timeout;this.fixedWindow=fixedWindow;this.fallTerminatesEpisode=fallTerminatesEpisode;
            Route=route??HorseRoute.Preset("straight",distance);
            this.physicalTrack=physicalTrack;
            this.finishStation=finishStation;
            float[] lineGates=physicalTrack==null?null:HorseCourseLine.GateStations(physicalTrack,Route,finishStation);
            physicalStations=physicalTrack==null||physicalTrack==Route?null:new float[horses.Count];
            HorseGentleRoute.TryDescribe(Route.Definition.name, out HorseGentleRoute.Bend[] gentleBends, out _);
            results=new HorseRaceResult[horses.Count];progress=new HorseRouteProgress[horses.Count];
            for(int i=0;i<horses.Count;i++)
            {
                horses[i].BindRoute(Route);
                results[i]=new HorseRaceResult{previousCondition=horses[i].Condition};
                if (gentleBends != null) results[i].gentleRoute = new HorseGentleRouteMetrics(gentleBends);
                if(physicalTrack!=null)
                {
                    var spawn=Route.Sample(0f);
                    results[i].gateReward=new HorseOrderedGateReward(Vector3.Dot(horses[i].Torso.position-spawn.position,spawn.right));
                }
                progress[i]=new HorseRouteProgress(Route,horses[i].Torso.position,physicalTrack,lineGates,results[i].gateReward,finishStation);
            }
        }
        public void Step(float dt)
        {
            if(Complete)return;
            float before=Elapsed;Elapsed+=dt;int remaining=0;bool changed=false;
            var finishes=new List<int>();
            for(int i=0;i<horses.Count;i++)
            {
                var horse=horses[i];var r=results[i];r.progressDelta=0f;
                if(r.finished||r.dnf)continue;
                var p=horse.Torso.position;var velocity=horse.Torso.linearVelocity;
                if(!Finite(p)||!Finite(velocity))throw new InvalidOperationException("Non-finite horse physics state: "+i);
                if(r.previousCondition!=HorseCondition.Fallen&&horse.Condition==HorseCondition.Fallen)r.falls++;
                r.previousCondition=horse.Condition;
                if(fallTerminatesEpisode&&horse.Condition==HorseCondition.Fallen)
                {r.gateReward?.BeginStep(0f);r.dnf=true;r.reason="fall";r.settledTime=Elapsed;horse.RetireFromRace();changed=true;continue;}
                // Score the original fall location even when the loose body slides
                // through a gate or is kicked off the track during the penalty.
                if (horse.PassiveFall) { p = horse.FallPosition; velocity = Vector3.zero; }
                var projection=Route.Project(p,progress[i].S,Mathf.Max(.2f,velocity.magnitude*dt*2f+.1f));
                float speed=Vector3.Dot(velocity,projection.tangent);
                bool active=horse.IsPolicyActive&&!horse.Torso.IsSleeping();
                bool upright=Vector3.Dot(horse.Torso.rotation*Vector3.up,Vector3.up)>.55f&&horse.TorsoClearance>horse.RestTorsoClearance*.65f;
                float boundaryLateral=projection.lateral;
                if(physicalStations!=null)
                {
                    var boundary=physicalTrack.Project(p,physicalStations[i],Mathf.Max(.2f,velocity.magnitude*dt*2f+.1f));
                    physicalStations[i]=boundary.s;
                    boundaryLateral=boundary.lateral;
                }
                bool within=Mathf.Abs(boundaryLateral)<=Route.HalfWidth;
                bool eligible=active&&upright&&!horse.TorsoGrounded&&within;
                r.routeTime+=dt;r.lateralErrorIntegral+=Mathf.Abs(projection.lateral)*dt;
                int arcBand = Mathf.Clamp((int)(projection.s / Route.RaceLength * 10f), 0, 9);
                r.lateralErrorArcIntegral[arcBand] += Mathf.Abs(projection.lateral) * dt;
                r.routeArcTime[arcBand] += dt;
                if(horse.Locomotion.Enabled&&!horse.Locomotion.CommandFeasible)r.commandInfeasibleTime+=dt;
                if(within)r.insideTime+=dt;
                r.trackingIntegral+=horse.Locomotion.TrackingError*dt;
                for(int leg=0;leg<4;leg++)if(horse.HoofContact[leg])
                {
                    r.slipIntegral+=Vector3.ProjectOnPlane(horse.Hooves[leg].linearVelocity,Vector3.up).magnitude*dt;
                    r.hoofContactTime+=dt;
                }
                if(active){r.activeTime+=dt;if(Vector3.ProjectOnPlane(velocity,Vector3.up).magnitude<.1f)r.stationaryTime+=dt;}
                float previousHigh=progress[i].HighWater;
                r.progressDelta=progress[i].Step(p,speed,dt,eligible);
                float consumed=Mathf.Max(0f,progress[i].HighWater-previousHigh);
                if(!within)r.filteredBoundary+=consumed;
                else if(!active)r.filteredInactive+=consumed;
                else if(horse.TorsoGrounded)r.filteredGround+=consumed;
                else if(!upright)r.filteredPosture+=consumed;
                r.highWater=progress[i].HighWater;r.routeS=progress[i].S;r.lateralError=projection.lateral;r.routeSpeed=speed;
                r.gentleRoute?.Observe(r.routeS, projection.lateral, speed, Route.HalfWidth, progress[i].NextGate);
                r.headingError=Vector3.SignedAngle(Vector3.ProjectOnPlane(horse.Torso.rotation*Vector3.forward,Vector3.up),Vector3.ProjectOnPlane(projection.tangent,Vector3.up),Vector3.up)*Mathf.Deg2Rad;
                horse.RouteS=r.routeS;
                if(!r.distanceReached&&progress[i].Finished&&eligible&&speed>0f)
                {
                    r.distanceReached=true;
                    float fraction=progress[i].FinishFraction;
                    r.finishTime=before+fraction*dt;
                    if(!fixedWindow){r.finished=true;finishes.Add(i);changed=true;horse.RetireFromRace();}
                }
                bool lostGround = !horse.PassiveFall && horse.TorsoClearance < -.5f;
                if(!r.finished&&(Mathf.Abs(boundaryLateral)>Route.HalfWidth+2f||lostGround||Elapsed>=timeout))
                {
                    if(fixedWindow&&Elapsed>=timeout&&within&&r.distanceReached){r.finished=true;finishes.Add(i);r.finishTime=Elapsed;}
                    else {r.dnf=true;r.reason=Mathf.Abs(boundaryLateral)>Route.HalfWidth+2f?"boundary":lostGround?"ground":"timeout";}
                    r.settledTime=Elapsed;changed=true;horse.RetireFromRace();
                }
                if(!r.finished&&!r.dnf)remaining++;
            }
            finishes.Sort((a,b)=>{int order=results[a].finishTime.CompareTo(results[b].finishTime);return order!=0?order:a.CompareTo(b);});
            foreach(int i in finishes)results[i].rank=nextRank++;
            if(changed)ValidateResults();Complete=remaining==0;
        }
        void ValidateResults()
        {
            var ranks=new HashSet<int>();
            for(int i=0;i<results.Length;i++)
            {
                var r=results[i];
                if(r.finished&&r.dnf||r.finished&&(r.rank<=0||!ranks.Add(r.rank))||!r.finished&&r.rank!=0)
                    throw new InvalidOperationException("Invalid race settlement");
                if(r.finished||r.dnf)foreach(var c in horses[i].GetComponentsInChildren<Collider>())
                    if(c.enabled&&c.attachedRigidbody!=null)throw new InvalidOperationException("Retired horse still blocks the track");
            }
        }
        static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
    }
}
