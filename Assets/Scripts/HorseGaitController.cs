using System;
using UnityEngine;
namespace QHop
{
    // 20Hz causal residual input, 100Hz reference and physical joint execution.
    public sealed class HorseGaitController
    {
        public enum FootState { Swing,Touchdown,Support,Liftoff }
        public const string Contract="phase-residual-v27:r19-canter-planar-rate15-and-yaw2;terminal-trace-flush;28;100hz-reference;20hz-causal-residual;velocity-target;contact-point;internal-torque-only;state80;versioned-walk-duty;local-planar-stance-v1;local-walk-contact-v1;ik-continuity-v2;local-planar-landing-v1;local-trot-contact-v1;task0-target-rate-v1;command-rate-schedule-v1;late-swing-clearance-v1;low-speed-yaw-reference-scale-v1;command-rate-window16-v1;speed-conditioned-trot-duty-v1;gait-events-v2;high2-contact-phase-v1:signed-causal,events=.005,total=.08,tau=.12,C2-zero-through1.6;high2-damper-v1:.75-C2-zero-through1.6;spring-force-preserved";
        public const int StateSize=80;
        bool enabled;
        public bool Enabled
        {
            get=>enabled;
            set{if(value&&!enabled){initialized=false;referenceAge=0f;}enabled=value;}
        }
        public float Style=.35f,DesiredSpeed=.7f,DesiredYaw,CommandSpeed=.7f;
        public float GallopCadence=2.1f,CanterCadenceOverride;
        public int Task=-2;
        public bool RightLead;
        public float DutyOverride=-1f;
        public float HighGaitSupportFraction=.10f,HighTrotBlendSeconds=1.5f;
        public string Profile="velocity";
        public float Phase {get;private set;}
        public float TrackingError {get;private set;}
        public float ReferenceError {get;private set;}
        public int Saturated {get;private set;}
        public float RateLimitedFraction {get;private set;}
        public float WorkspaceProjection {get;private set;}
        public bool StrideLimited {get;private set;}
        public bool WorkspaceLimited {get;private set;}
        public bool CommandFeasible {get;private set;}=true;
        public readonly Vector3[] RequestedFeet=new Vector3[4],SolvedFeet=new Vector3[4],AcceptedFeet=new Vector3[4];
        public readonly float[] TargetVelocity=new float[16],ReferenceAngles=new float[16],LimitedAngles=new float[16];
        public readonly float[] LegPhase=new float[4],PlannedSupport=new float[4],PhaseCorrection=new float[4],SwingProgress=new float[4];
        readonly float[] phaseCorrectionTarget=new float[4];
        public readonly Vector3[] FeedforwardTorque=new Vector3[12];
        public readonly Vector3[] FeedforwardForce=new Vector3[4];
        public readonly FootState[] FootStates=new FootState[4];
        public readonly float[] FootStateAge=new float[4];
        readonly bool[] previousContact=new bool[4];
        readonly HorseAction submitted=new HorseAction(),filtered=new HorseAction();
        readonly HorseLegacyGaitController legacy=new HorseLegacyGaitController();
        readonly float[] previous=new float[28],lastDegrees=new float[16],lastLanding={-10f,-10f,-10f,-10f};
        readonly float[] offsetsWalk={.25f,.75f,0f,.5f},offsetsTrot={0f,.5f,.5f,0f},offsetsCanter={.66f,.33f,.33f,0f},offsetsGallop={.64f,.44f,.20f,0f};
        readonly float[] offsetsCanterRight={.33f,.66f,0f,.33f},offsetsGallopRight={.44f,.64f,0f,.20f};
        public float ReferenceOffset(int leg)=>PhaseOffsets[leg];
        float[] PhaseOffsets=>Task<0?offsetsWalk:Task==0?offsetsTrot:Task==1?
            (RightLead?offsetsCanterRight:offsetsCanter):(RightLead?offsetsGallopRight:offsetsGallop);
        HorseLegKinematics kinematics;
        bool initialized;
        float referenceAge;
        int referenceTick;
        public bool HasReferenceOutput=>initialized;
        public bool Legacy20=>Profile=="legacy20";
        public bool LegacyGeometry=>Legacy20||Profile=="sampled100";
        public bool VelocityEnabled=>Profile!="continuous"&&!LegacyGeometry;
        public bool ContactFeedback=>Profile=="phase"||Profile=="phase-slow"||Profile=="contact"||Profile=="signal"||HighTrotPhaseProfile;
        public bool SupportFeedback=>Profile=="support"||Profile=="velocity-support"||Profile=="velocity-support-strong"||Profile=="contact"||Profile=="signal";
        public bool CompliantReference=>!LegacyGeometry;
        // This mechanism is calibrated for the low-speed trot task. Walking
        // and later canter/gallop keep their separately validated reference.
        static bool IsLandingProfile(string value)=>value=="r17-landing70"||value=="r17-landing80";
        static bool IsTrotContactProfile(string value)=>value=="r17-trot-contact-half"||value=="r17-trot-contact";
        static bool IsYawReferenceProfile(string value)=>value=="r17-yaw-reference15"||value=="r17-yaw-reference20";
        public float ReferenceYawScale=>Task==1&&(Profile=="r19-canter-phase-knee-planar-yaw2"||Profile=="r19-canter-phase-knee-planar-yaw2-rate15")?2f:Task!=0?1f:Profile=="r17-yaw-reference15"
            ?1f+.5f*(1f-SpeedBlend(DesiredSpeed,1.2f,1.6f)):Profile=="r17-yaw-reference20"
            ?1f+(1f-SpeedBlend(DesiredSpeed,1.2f,1.6f)):1f;
        static bool IsHighTrotPhaseProfile(string value)=>value=="r18-high2-phase0"||value=="r18-high2-phase025"||value=="r18-high2-phase05"||value=="r18-high2-phase10";
        public bool HighTrotPhaseProfile=>IsHighTrotPhaseProfile(Profile);
        public float HighTrotPhaseGain=>Profile=="r18-high2-phase025"?.025f:Profile=="r18-high2-phase05"?.05f:Profile=="r18-high2-phase10"?.10f:0f;
        static bool IsHighGaitReferenceProfile(string value)=>value=="r19-high-ik10"||value=="r19-high-ik10-rate10";
        static bool IsCanterPlanarProfile(string value)=>value=="r19-canter-phase-knee-planar"||value=="r19-canter-phase-knee-planar-yaw2"||value=="r19-canter-phase-knee-planar-rate15"||value=="r19-canter-phase-knee-planar-yaw2-rate15";
        static bool IsHighCadenceProfile(string value)=>value=="r19-high-cadence2-rate10"||value=="r19-phase-knee-cadence2-rate10"||IsCanterPlanarProfile(value);
        public bool HighGaitPlanarReference=>Task==1&&IsCanterPlanarProfile(Profile);
        public bool PhaseKneeReference=>Task>0&&(Profile=="r19-phase-knee-cadence2-rate10"||IsCanterPlanarProfile(Profile));
        static bool IsTrotDutyProfile(string value)=>value=="r17-trot-duty55"||value=="r17-trot-duty50"||IsHighTrotPhaseProfile(value)||value=="r18-high2-damper075"||IsHighGaitReferenceProfile(value)||value=="r19-high-rate10"||IsHighCadenceProfile(value);
        public float TrotDutyReduction=>Profile=="r17-trot-duty55"?.05f:(Profile=="r17-trot-duty50"||HighTrotPhaseProfile||Profile=="r18-high2-damper075"||IsHighGaitReferenceProfile(Profile)||Profile=="r19-high-rate10"||IsHighCadenceProfile(Profile))?.10f:0f;
        public float DriveDamperScale=>Enabled&&Task==0&&Profile=="r18-high2-damper075"?1f-.25f*SpeedBlend(DesiredSpeed,1.6f,2f):1f;
        static bool IsLateClearanceProfile(string value)=>value=="r17-late-clearance02"||value=="r17-late-clearance04";
        public float LateSwingPeakFraction=>Profile=="r17-late-clearance02"?.02f:Profile=="r17-late-clearance04"?.04f:0f;
        // N changes only late forehoof height above1.6m/s. Historical profiles,
        // support, hindlegs and the complete calibrated low-speed branch are exact no-ops.
        public float LateClearanceFraction(int leg,float localPhase)
        {
            if(Task!=0||leg>=2||DesiredSpeed<=1.6f||LateSwingPeakFraction==0f||localPhase<Duty)return 0f;
            float swing=(localPhase-Duty)/(1f-Duty);
            if(swing<=.55f||swing>=1f)return 0f;
            return LateSwingPeakFraction*SpeedBlend(DesiredSpeed,1.6f,2f)*Lift((swing-.55f)/.45f);
        }
        static bool IsRateProfile(string value)=>value=="r17-rate8"||value=="r17-rate10"||value=="r17-rate-schedule13"||value=="r17-rate-schedule15"||IsLateClearanceProfile(value)||value=="r17-rate-window16"||IsTrotDutyProfile(value);
        public bool TrotContactReference=>Task==0&&IsTrotContactProfile(Profile);
        public bool LandingReference=>Task==0&&IsLandingProfile(Profile);
        public float SwingAdvanceFraction=>Profile=="r17-landing70"?.7f:Profile=="r17-landing80"?.8f:1f;
        public bool CombinedReference=>Profile=="r17-planar-contact-ik10"||Profile=="r17-planar-contact-all-ik10"||IsLandingProfile(Profile)||IsTrotContactProfile(Profile)||IsRateProfile(Profile)||IsYawReferenceProfile(Profile);
        public bool PlanarReference=>((Profile=="r17-planar"||Profile=="r17-planar-contact"||CombinedReference)&&Task==0)||HighGaitPlanarReference;
        public bool WalkingContactReference=>Task<0&&(Profile=="r17-walk-contact"||Profile=="r17-walk-contact-half"||Profile=="r17-planar-contact"||Profile=="r17-walk-contact-ik1"||Profile=="r17-walk-contact-ik10"||CombinedReference);
        public float IKContinuityWeight=>Task<0?(Profile=="r17-walk-contact-ik1"?1f:Profile=="r17-walk-contact-ik10"||CombinedReference?10f:.01f):Task>0?IsHighGaitReferenceProfile(Profile)?10f:.01f:Task==0&&(Profile=="r17-planar-contact-all-ik10"||IsLandingProfile(Profile)||IsTrotContactProfile(Profile)||IsRateProfile(Profile)||IsYawReferenceProfile(Profile))?10f:.01f;
        // Only the final angle slew budget changes. M preserves the exact
        // calibrated low-speed branch and uses C2 speed-command joins.
        // Strength filtering, reference/IK and historical profiles keep their
        // previous values. The gait command is available in each snapshot.
        static float SpeedBlend(float speed,float lower,float upper)
        {
            if(speed<=lower)return 0f;if(speed>=upper)return 1f;
            float t=(speed-lower)/(upper-lower);
            return Mathf.Clamp01(t*t*t*(10f+t*(-15f+6f*t)));
        }
        public float NormalizedAngleRate
        {
            get
            {
                if(Task==1&&(Profile=="r19-canter-phase-knee-planar-rate15"||Profile=="r19-canter-phase-knee-planar-yaw2-rate15"))return 15f;
                if(Task>0)return Profile=="r19-high-ik10-rate10"||Profile=="r19-high-rate10"||IsHighCadenceProfile(Profile)?10f:5f;
                if(Task<0)return 5f;
                if(Profile=="r17-rate-window16")return 5f+3f*SpeedBlend(DesiredSpeed,1.2f,1.6f)*(1f-SpeedBlend(DesiredSpeed,1.6f,2f));
                if(Profile=="r17-rate8")return 8f;
                if(Profile=="r17-rate10")return 10f;
                if(Profile=="r17-rate-schedule13"||Profile=="r17-rate-schedule15"||IsLateClearanceProfile(Profile)||IsTrotDutyProfile(Profile))
                    return 5f+(Profile=="r17-rate-schedule15"?5f:3f)*SpeedBlend(DesiredSpeed,1.2f,1.6f)
                        +5f*SpeedBlend(DesiredSpeed,1.6f,2f);
                return 5f;
            }
        }
        float CanterCadence=>CanterCadenceOverride>0f?CanterCadenceOverride:IsHighCadenceProfile(Profile)?2f:1.8f;
        public float Frequency=>LegacyGeometry?legacy.Frequency:Task<0?1.1f:Task==0?Mathf.Clamp(1.1f+.3f*DesiredSpeed,1.3f,2f):Task==1?CanterCadence:GallopCadence;
        public float Duty=>Task<0?(Profile=="r17-walk-duty70"?.70f:Profile=="r17-walk-duty65"?.65f:.75f):Task==0?.60f-TrotDutyReduction*SpeedBlend(DesiredSpeed,1.6f,2f):DutyOverride>0f?DutyOverride:IsHighCadenceProfile(Profile)?(Task==1?.45f:.31f):Task==1?.50f:.44f;
        public float ReferenceKnee(int leg,float local,float dutyOverride=-1f)
        {
            float duty=dutyOverride>0f?dutyOverride:Duty;
            float t=local<duty?0f:(local-duty)/(1f-duty);
            float support=Task==1?10f:leg<2?5f:0f;
            float peak=leg<2?(Task==1?15f:5f):45f;
            return support+(peak-support)*Lift(t);
        }
        public static bool IsProfile(string value)=>value=="legacy20"||value=="sampled100"||value=="continuous"||value=="velocity"||value=="phase"||value=="phase-slow"||value=="support"||value=="velocity-support-strong"||value=="velocity-support"||value=="contact"||value=="signal"||value=="default"||value=="r17-walk-duty70"||value=="r17-walk-duty65"||value=="r17-planar"||value=="r17-walk-contact"||value=="r17-walk-contact-half"||value=="r17-planar-contact"||value=="r17-walk-contact-ik1"||value=="r17-walk-contact-ik10"||value=="r17-planar-contact-ik10"||value=="r17-planar-contact-all-ik10"||IsLandingProfile(value)||IsTrotContactProfile(value)||IsRateProfile(value)||IsYawReferenceProfile(value);
        public void Reset()
        {
            Phase=0;TrackingError=ReferenceError=RateLimitedFraction=WorkspaceProjection=0;Saturated=0;initialized=false;referenceTick=0;referenceAge=0;kinematics=null;CommandFeasible=true;legacy.Reset();
            foreach(var a in new[]{submitted.values,filtered.values,previous,lastDegrees,TargetVelocity,ReferenceAngles,LimitedAngles,LegPhase,PlannedSupport,PhaseCorrection,phaseCorrectionTarget,SwingProgress})Array.Clear(a,0,a.Length);
            foreach(var a in new[]{RequestedFeet,SolvedFeet,AcceptedFeet,FeedforwardTorque,FeedforwardForce})Array.Clear(a,0,a.Length);
            Array.Clear(FootStates,0,4);Array.Clear(FootStateAge,0,4);Array.Clear(previousContact,0,4);
            for(int i=0;i<4;i++)lastLanding[i]=-10f;
        }
        public void SeedPhase(float phase){Phase=Mathf.Repeat(phase,1f);legacy.SeedPhase(phase);}
        public void Step(float dt){if(Enabled){Phase=Mathf.Repeat(Phase+Frequency*dt,1f);legacy.Enabled=true;legacy.Step(dt);}}
        public void Submit(HorseAction residual){Array.Copy(residual.values,submitted.values,28);}
        public void SyncDemonstrationTargets(HorseActor horse)
        {
            for(int i=0;i<previous.Length;i++)previous[i]=horse.LastActionValues[i];
            for(int leg=0;leg<4;leg++)
            {
                int index=leg*4;
                var root=horse.LegJoints[index];
                lastDegrees[index]=root.ActionAngle(previous[index]);
                lastDegrees[index+1]=previous[index+1]*root.Side;
                lastDegrees[index+2]=horse.LegJoints[index+1].ActionAngle(previous[index+2]);
                lastDegrees[index+3]=horse.LegJoints[index+2].ActionAngle(previous[index+3]);
            }
        }
        public float AppliedPhaseCorrection(int leg)=>PhaseCorrection[leg]*(HighTrotPhaseProfile?(Task==0?SpeedBlend(DesiredSpeed,1.6f,2f):0f):1f);

        // Positive local phase error means touchdown was late in the oscillator.
        // Subtract it to move the next reference touchdown toward the measured clock.
        public static float HighTrotPhaseTarget(float previous,float error,float gain)
        {
            return Mathf.Clamp(previous-Mathf.Clamp(gain*error,-.005f,.005f),-.08f,.08f);
        }
        public bool HasStanceAnchor(int leg)=>false;
        public Vector3 StanceAnchor(int leg)=>Vector3.zero;
        public void Commands(HorseActor horse,HorseRoute route,HorseRouteSample projection)
        {
            if(LegacyGeometry){legacy.Task=Task;legacy.Style=Style;legacy.Profile="reachable";legacy.Commands(horse,route,projection);DesiredSpeed=legacy.DesiredSpeed;DesiredYaw=legacy.DesiredYaw;return;}
            DesiredSpeed=CurveCommandSpeed(route,projection);
            DesiredYaw=CourseYaw(horse,route,projection,DesiredSpeed);
            horse.Gait.SpeedMin=DesiredSpeed*.8f;horse.Gait.SpeedMax=DesiredSpeed*1.2f;
        }
        float CurveCommandSpeed(HorseRoute route,HorseRouteSample projection)
        {
            float curvature=Mathf.Max(Mathf.Abs(projection.curvature),Mathf.Abs(route.Sample(projection.s+6f).curvature));
            if (RacingSprint)
                return curvature>0f?Mathf.Min(CommandSpeed,Mathf.Sqrt(1.5f/curvature)):CommandSpeed;
            return Mathf.Min(CommandSpeed,Mathf.Sqrt(1.5f/Mathf.Max(.025f,curvature)));
        }
        internal bool RacingSprint {get;set;}
        static float CourseYaw(HorseActor horse,HorseRoute route,HorseRouteSample projection,float speed)
        {
            var ahead=route.Sample(projection.s+Mathf.Clamp(speed*1.5f,2f,6f));
            Vector3 target=Vector3.ProjectOnPlane(ahead.position+ahead.right*horse.GuidanceOffset-horse.Torso.position,Vector3.up);
            Vector3 heading=Vector3.ProjectOnPlane(horse.Torso.rotation*Vector3.forward,Vector3.up).normalized;
            return target.sqrMagnitude<1e-8f?0f:Mathf.Clamp(Vector3.SignedAngle(heading,target,Vector3.up)*Mathf.Deg2Rad*1.2f,-.65f,.65f);
        }
        public float RecoveryYawAtCurrentPose(HorseActor horse)
        {
            if(horse.Route==null || LegacyGeometry || !horse.AwaitingRecoveryAction)
                throw new InvalidOperationException("Fresh recovery yaw requires the stationary native route pose");
            var route=horse.Route;
            var projection=route.Sample(horse.RouteS);
            return CourseYaw(horse,route,projection,CurveCommandSpeed(route,projection));
        }
        public static float SwingZ(float t,float stride,float stanceSpeed,float swingSeconds)
        {
            float v=-stanceSpeed*swingSeconds;
            return -.5f*stride+v*t+(10f*stride-10f*v)*t*t*t+(-15f*stride+15f*v)*t*t*t*t+(6f*stride-6f*v)*t*t*t*t*t;
        }
        public static float Lift(float t)=>64f*t*t*t*(1f-t)*(1f-t)*(1f-t);
        public HorseAction Compose(HorseActor horse,HorseAction residual,float dt)
        {
            Submit(residual);return PhysicsAction(horse,dt);
        }
        void UpdateContactPhase(HorseActor horse,float[] offsets,float dt)
        {
            if(!ContactFeedback)return;
            if(HighTrotPhaseProfile&&(Task!=0||DesiredSpeed<=1.6f))return;
            for(int i=0;i<4;i++)
            {
                float when=horse.Gait.ValidLandingTime(i);
                if(when<=lastLanding[i])continue;lastLanding[i]=when;
                if(horse.ControlAge<2f||horse.RouteSpeed<.2f)continue;
                if(FootStates[i]!=FootState.Touchdown&&FootStates[i]!=FootState.Support)continue;
                // Native valid landings are detected after contact debounce.
                // Correct the measured touchdown clock, rather than the later
                // detection frame; slew the requested correction causally.
                float rawAge=horse.Gait.Clock-horse.Gait.RawLandingTime(i);
                if(HighTrotPhaseProfile&&rawAge>.1f)continue;
                float age=Mathf.Clamp(rawAge,0,.1f);
                float correction=HighTrotPhaseProfile?AppliedPhaseCorrection(i):0f;
                float error=Mathf.Repeat(Phase-Frequency*age-offsets[i]+correction+.5f,1f)-.5f;
                if(HighTrotPhaseProfile)
                {
                    phaseCorrectionTarget[i]=HighTrotPhaseTarget(phaseCorrectionTarget[i],error,HighTrotPhaseGain);
                    continue;
                }
                float gain=Profile=="phase-slow"?.025f:.10f,limit=Profile=="phase-slow"?.0025f:.01f;
                phaseCorrectionTarget[i]=Mathf.Clamp(phaseCorrectionTarget[i]+Mathf.Clamp(gain*error,-limit,limit),-.08f,.08f);
            }
            float alpha=1f-Mathf.Exp(-dt/(HighTrotPhaseProfile?.12f:Profile=="phase-slow"?.20f:.08f));
            for(int i=0;i<4;i++)PhaseCorrection[i]+=alpha*(phaseCorrectionTarget[i]-PhaseCorrection[i]);
        }
        public HorseAction PhysicsAction(HorseActor horse,float dt)
        {
            if(!float.IsFinite(dt)||dt<=0f||dt>.1f)throw new ArgumentException("Controller step must be 0<dt<=.1");
            if(LegacyGeometry)
            {
                legacy.Task=Task;legacy.Style=Style;legacy.Profile="reachable";legacy.Enabled=true;
                var old=legacy.Compose(horse,submitted,dt);Array.Copy(legacy.RequestedFeet,RequestedFeet,4);Array.Copy(legacy.SolvedFeet,SolvedFeet,4);
                ReferenceError=legacy.ReferenceError;Saturated=legacy.Saturated;return old;
            }
            if(kinematics==null)kinematics=new HorseLegKinematics(horse);
            referenceAge+=dt;
            bool seedFromMeasurement=!initialized;
            if(!initialized)
            {
                for(int leg=0;leg<4;leg++)for(int part=0;part<3;part++)
                {
                    int channel=leg*4+(part==0?0:part+1);var d=horse.LegJoints[leg*4+part];
                    lastDegrees[channel]=Mathf.Clamp(d.Measured,d.SoftMin,d.SoftMax);
                    previous[channel]=lastDegrees[channel]/(lastDegrees[channel]>=0?d.Max:-d.Min);
                    if(part==0)
                    {
                        lastDegrees[channel+1]=Mathf.Clamp(d.MeasuredSide,-d.Side,d.Side);
                        previous[channel+1]=lastDegrees[channel+1]/Mathf.Max(.01f,d.Side);
                    }
                }
                for(int i=16;i<28;i++)previous[i]=Mathf.Clamp(horse.LastActionValues[i],-1f,1f);
            }
            float angleAlpha=1f-Mathf.Exp(-dt/HorseGaitCommands.Config.angleFilterSeconds),powerAlpha=1f-Mathf.Exp(-dt/HorseGaitCommands.Config.strengthFilterSeconds);
            for(int i=0;i<28;i++)filtered.values[i]+=((i<16?angleAlpha:powerAlpha)*(submitted.values[i]-filtered.values[i]));
            var output=new HorseAction();float[] offsets=PhaseOffsets;
            for(int leg=0;leg<4;leg++)
            {
                float offset=offsets[leg];
                float duty=Duty;
                float local=Mathf.Repeat(Phase-offset+AppliedPhaseCorrection(leg),1f);
                bool stance=local<duty,contact=horse.HoofContact[leg];FootState next;
                if(contact&&!previousContact[leg])next=FootState.Touchdown;
                else if(contact&&!stance&&local-duty<.04f)next=FootState.Liftoff;
                else if(contact)next=FootState.Support;
                else if(previousContact[leg])next=FootState.Liftoff;
                else next=stance?FootState.Touchdown:FootState.Swing;
                FootStateAge[leg]=next==FootStates[leg]?FootStateAge[leg]+dt:0f;
                FootStates[leg]=next;previousContact[leg]=contact;
            }
            UpdateContactPhase(horse,offsets,dt);
            float length=Mathf.Min(Mathf.Min(horse.LegLength(0),horse.LegLength(1)),Mathf.Min(horse.LegLength(2),horse.LegLength(3)));
            float blendSeconds=Task==0?1.5f+(HighTrotBlendSeconds-1.5f)*SpeedBlend(DesiredSpeed,1.6f,2f):1.5f;
            float blend=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(referenceAge/blendSeconds));
            float roll=Vector3.Dot(horse.Torso.rotation*Vector3.right,Vector3.up),pitch=Vector3.Dot(horse.Torso.rotation*Vector3.forward,Vector3.up);
            float lateral=Vector3.Dot(horse.Torso.linearVelocity,horse.Torso.rotation*Vector3.right);
            float forwardSweep=DesiredSpeed;
            float nominalYawRate=DesiredYaw*.6f*ReferenceYawScale;
            float yawRate=nominalYawRate;
            Saturated=0;ReferenceError=0f;RateLimitedFraction=0;WorkspaceProjection=0;CommandFeasible=true;
            StrideLimited=WorkspaceLimited=false;
            for(int leg=0;leg<4;leg++)
            {
                float offset=offsets[leg];
                float duty=Duty;
                float local=Mathf.Repeat(Phase-offset+AppliedPhaseCorrection(leg),1f);
                LegPhase[leg]=local;
                bool stance=local<duty;PlannedSupport[leg]=stance?1f:0f;
                float t=stance?local/duty:(local-duty)/(1f-duty);SwingProgress[leg]=stance?0f:t;
                float sweep=forwardSweep-yawRate*kinematics.Rest(leg).x;
                float requestedStride=sweep*duty/Frequency;
                float stride=Mathf.Min(requestedStride,length*(Task<0?.52f:.72f));
                if(stride<requestedStride-.001f){CommandFeasible=false;StrideLimited=true;}
                float actualSweep=stride*Frequency/duty;
                float z=stance?stride*(.5f-t):SwingZ(t,stride,actualSweep,(1f-duty)/Frequency);
                float lift=stance?0f:horse.LegLength(leg)*(Task<0?.10f:leg>=2?.065f:.10f)*(1f+Style*.25f)*Lift(t);
                if(IsLateClearanceProfile(Profile)&&Task==0&&leg<2)lift+=horse.LegLength(leg)*LateClearanceFraction(leg,local);
                var rest=kinematics.Rest(leg);
                float support=kinematics.SupportY+length*(Task<0?.035f:Task==0?.075f:HighGaitSupportFraction);
                var foot=new Vector3(rest.x,Mathf.Lerp(rest.y,support,blend)+lift*blend,
                    Mathf.Lerp(rest.z,Task<0?rest.z:kinematics.Hip(leg).z,blend)+z*blend);
                if(WalkingContactReference)
                {
                    if(Mathf.Abs(DesiredSpeed-HorseWalkingContactReference.Config.commandSpeed)>.001f)CommandFeasible=false;
                    float gain=Profile=="r17-walk-contact-half"?.5f:1f;
                    foot.z+=gain*blend*HorseWalkingContactReference.Position(leg,local,horse.LegLength(leg));
                }
                float referenceSide=0;
                bool planar=PlanarReference;
                if(planar)
                {
                    var middle=new Vector3(rest.x,foot.y,Task<0?rest.z:kinematics.Hip(leg).z);
                    float planarSpeed=forwardSweep;
                    var position=LandingReference
                        ?HorsePlanarGaitReference.PositionWithLandingBuffer(middle,planarSpeed,yawRate,local,duty,Frequency,SwingAdvanceFraction)
                        :HorsePlanarGaitReference.Position(middle,planarSpeed,yawRate,local,duty,Frequency);
                    foot.x=Mathf.Lerp(rest.x,position.x,blend);
                    foot.z=Mathf.Lerp(rest.z,position.z,blend);
                }
                if(TrotContactReference)
                {
                    if(DesiredSpeed>HorseTrotContactReference.Config.maximumSpeed+.001f)CommandFeasible=false;
                    float gain=Profile=="r17-trot-contact-half"?.5f:1f;
                    foot.z+=gain*blend*HorseTrotContactReference.Position(leg,local,horse.LegLength(leg),DesiredSpeed);
                }
                float knee=ReferenceKnee(leg,local,duty);
                float kneeAdaptation=0f;
                var targets=PhaseKneeReference?(planar?
                    kinematics.SolveKneeReferenceSide(leg,foot,knee,out referenceSide,kneeAdaptation):kinematics.SolveKneeReference(leg,foot,knee,kneeAdaptation)):
                    planar?kinematics.SolveContinuousSide(leg,foot,out referenceSide,referenceTick==0,IKContinuityWeight)
                    :kinematics.SolveContinuous(leg,foot,referenceTick==0,IKContinuityWeight);
                RequestedFeet[leg]=foot;SolvedFeet[leg]=planar?kinematics.ForwardSide(leg,targets,referenceSide):kinematics.Forward(leg,targets);AcceptedFeet[leg]=SolvedFeet[leg];
                float projection=(foot-SolvedFeet[leg]).magnitude;WorkspaceProjection=Mathf.Max(WorkspaceProjection,projection);
                if(projection>horse.LegLength(leg)*.02f){CommandFeasible=false;WorkspaceLimited=true;}
                for(int part=0;part<3;part++)
                {
                    int index=leg*4+(part==0?0:part+1);var d=horse.LegJoints[leg*4+part];
                    float target=targets[part]+(part==0?Mathf.Clamp(pitch*8f,-4f,4f):0f);ReferenceAngles[index]=target;
                    float request=target+filtered.values[index]*(part==0?12f:15f);
                    float limited=Mathf.Clamp(request,d.SoftMin,d.SoftMax);if(Mathf.Abs(limited-request)>.01f)Saturated++;
                    float normalized=limited/(limited>=0?d.Max:-d.Min);
                    float rate=seedFromMeasurement?previous[index]:Mathf.MoveTowards(previous[index],normalized,NormalizedAngleRate*dt);if(Mathf.Abs(rate-normalized)>.001f)RateLimitedFraction+=1f/16f;
                    output.values[index]=rate;float degrees=d.ActionAngle(rate);LimitedAngles[index]=degrees;
                    TargetVelocity[index]=initialized?(degrees-lastDegrees[index])/dt:0f;lastDegrees[index]=degrees;
                    ReferenceError+=Mathf.Abs(d.Measured-target)/12f;
                    if(part==0)
                    {
                        ReferenceAngles[index+1]=referenceSide;
                        float side=Mathf.Clamp(referenceSide/d.Side-roll*2f-lateral*.08f+(HighGaitPlanarReference?0f:(leg>=2?-1:1)*DesiredYaw*.20f)+filtered.values[index+1]*.25f,-.9f,.9f);
                        output.values[index+1]=seedFromMeasurement?previous[index+1]:Mathf.MoveTowards(previous[index+1],side,NormalizedAngleRate*dt);
                        float sideDegrees=output.values[index+1]*d.Side;TargetVelocity[index+1]=initialized?(sideDegrees-lastDegrees[index+1])/dt:0f;lastDegrees[index+1]=sideDegrees;
                    }
                    float power=(stance?.75f:.55f)+filtered.values[16+leg*3+part]*.20f;
                    output.values[16+leg*3+part]=seedFromMeasurement?previous[16+leg*3+part]:Mathf.MoveTowards(previous[16+leg*3+part],Mathf.Clamp(power,.3f,1f)*2f-1f,4f*dt);
                }
            }
            Array.Copy(output.values,previous,28);initialized=true;referenceTick++;return output;
        }
        public void ApplySupport(HorseActor horse,float dt,bool apply=true)
        {
            bool velocityOnly=Profile=="velocity-support"||Profile=="velocity-support-strong";
            Array.Clear(FeedforwardTorque,0,12);
            if(!SupportFeedback||horse.ControlAge<1.5f||horse.Condition==HorseCondition.Fallen){Array.Clear(FeedforwardForce,0,4);return;}
            bool Bearing(int i)=>PlannedSupport[i]>0&&horse.HoofContact[i]&&horse.Contacts.Load[i]>=.05f&&(FootStates[i]==FootState.Support||FootStates[i]==FootState.Touchdown);
            float total=0;for(int i=0;i<4;i++)if(Bearing(i))total+=Mathf.Clamp(horse.Contacts.Load[i],.05f,.8f);
            if(total<=0){Array.Clear(FeedforwardForce,0,4);return;}
            var forward=Vector3.ProjectOnPlane(horse.Torso.rotation*Vector3.forward,Vector3.up).normalized;
            Vector3 horizontal=Vector3.ClampMagnitude((forward*DesiredSpeed-Vector3.ProjectOnPlane(horse.Torso.linearVelocity,Vector3.up))*(velocityOnly?(Profile=="velocity-support-strong"?12f:4f):1.5f),1.5f);
            float wanted=horse.RestTorsoClearance-Mathf.Min(horse.LegLength(0),horse.LegLength(2))*.075f;
            float vertical=Mathf.Clamp(12f*(wanted-horse.TorsoClearance)-3f*horse.Torso.linearVelocity.y,-4f,4f);
            Vector3 force=horse.Config.massKg*(horizontal+(velocityOnly?Vector3.zero:Vector3.up*(Physics.gravity.magnitude+vertical)));
            Vector3 up=horse.Torso.rotation*Vector3.up;
            Vector3 attitude=velocityOnly?Vector3.zero:horse.Config.massKg*(15f*Vector3.Cross(up,Vector3.up)-3f*Vector3.ProjectOnPlane(horse.Torso.angularVelocity,Vector3.up));
            Vector3 right=horse.Torso.rotation*Vector3.right;
            float pitchTorque=Vector3.Dot(attitude,right),rollTorque=Vector3.Dot(attitude,forward),pitchLever=0,rollLever=0;
            for(int i=0;i<4;i++)if(Bearing(i))
            {var r=horse.Hooves[i].position-horse.Torso.worldCenterOfMass;float w=Mathf.Clamp(horse.Contacts.Load[i],.05f,.8f)/total;pitchLever+=w*Mathf.Pow(Vector3.Dot(r,forward),2f);rollLever+=w*Mathf.Pow(Vector3.Dot(r,right),2f);}
            for(int leg=0;leg<4;leg++)
            {
                if(!Bearing(leg)){FeedforwardForce[leg]=Vector3.zero;continue;}
                float weight=Mathf.Clamp(horse.Contacts.Load[leg],.05f,.8f)/total;
                Vector3 f=force*weight;float mu=horse.Contacts.DynamicFriction[leg];
                Vector3 lever=horse.Hooves[leg].position-horse.Torso.worldCenterOfMass;
                f.y+=weight*(-pitchTorque*Vector3.Dot(lever,forward)/Mathf.Max(.05f,pitchLever)+rollTorque*Vector3.Dot(lever,right)/Mathf.Max(.05f,rollLever));
                Vector3 normal=horse.Contacts.Normal[leg].sqrMagnitude>.5f?horse.Contacts.Normal[leg]:Vector3.up;
                float normalForce=velocityOnly?horse.Contacts.Load[leg]*horse.Config.massKg*Physics.gravity.magnitude:Mathf.Max(0,Vector3.Dot(f,normal));
                Vector3 tangent=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(f,normal),mu*normalForce);
                if(velocityOnly)
                {
                    f=Vector3.MoveTowards(FeedforwardForce[leg],tangent,horse.Config.massKg*weight*20f*dt);
                    f=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(f,normal),mu*normalForce);
                }
                else f=normal*normalForce+tangent;
                FeedforwardForce[leg]=f;
                for(int part=0;part<3;part++)
                {
                    var d=horse.LegJoints[leg*4+part];Vector3 axis=d.Joint.connectedBody.rotation*d.AxisInParent;
                    Vector3 anchor=d.Joint.connectedBody.position+d.Joint.connectedBody.rotation*d.Joint.connectedAnchor;
                    float torque=-Vector3.Dot(axis,Vector3.Cross(horse.Hooves[leg].position-anchor,f));
                    float cap=d.Joint.slerpDrive.maximumForce*.25f;Vector3 applied=axis*Mathf.Clamp(torque,-cap,cap);
                    if(apply){d.Body.AddTorque(applied,ForceMode.Force);d.Joint.connectedBody.AddTorque(-applied,ForceMode.Force);}
                    FeedforwardTorque[leg*3+part]=applied;
                }
            }
        }
        public void MeasureTracking(HorseActor horse)
        {
            TrackingError=0;for(int leg=0;leg<4;leg++)for(int part=0;part<3;part++){var d=horse.LegJoints[leg*4+part];TrackingError+=Mathf.Abs(d.Measured-d.Target)/12f;}
        }
        [Serializable] public sealed class Snapshot
        {
            public int version=6;
            public string contract=Contract,profile;
            public bool initialized,kinematicReady,commandFeasible,enabled;
            public bool rightLead;
            public float highGaitSupportFraction,highTrotBlendSeconds;
            public float dutyOverride,gallopCadence;
            public int task,referenceTick,saturated;
            public float phase,style,desiredSpeed,desiredYaw,commandSpeed,age,tracking,referenceError,rateLimited,workspace;
            public float[] submitted,filtered,previous,degrees,targetVelocity,referenceAngles,limitedAngles,legPhase,support,phaseCorrection,phaseCorrectionTarget,swing,lastLanding,ik;
            public Vector3[] requested,solved,accepted,torque,force;
            public FootState[] footStates;
            public float[] footStateAge;
            public bool[] previousContact;
        }
        public Snapshot Capture()
        {
            if(LegacyGeometry)throw new InvalidOperationException("Legacy ablation state is not an R16 controller checkpoint");
            return new Snapshot{profile=Profile,enabled=Enabled,initialized=initialized,kinematicReady=kinematics!=null,commandFeasible=CommandFeasible,
                task=Task,rightLead=RightLead,highGaitSupportFraction=HighGaitSupportFraction,highTrotBlendSeconds=HighTrotBlendSeconds,dutyOverride=DutyOverride,referenceTick=referenceTick,saturated=Saturated,phase=Phase,style=Style,desiredSpeed=DesiredSpeed,desiredYaw=DesiredYaw,commandSpeed=CommandSpeed,age=referenceAge,
                gallopCadence=GallopCadence,tracking=TrackingError,referenceError=ReferenceError,rateLimited=RateLimitedFraction,workspace=WorkspaceProjection,
                submitted=(float[])submitted.values.Clone(),filtered=(float[])filtered.values.Clone(),previous=(float[])previous.Clone(),degrees=(float[])lastDegrees.Clone(),targetVelocity=(float[])TargetVelocity.Clone(),
                referenceAngles=(float[])ReferenceAngles.Clone(),limitedAngles=(float[])LimitedAngles.Clone(),legPhase=(float[])LegPhase.Clone(),support=(float[])PlannedSupport.Clone(),phaseCorrection=(float[])PhaseCorrection.Clone(),phaseCorrectionTarget=(float[])phaseCorrectionTarget.Clone(),swing=(float[])SwingProgress.Clone(),lastLanding=(float[])lastLanding.Clone(),ik=kinematics?.Capture(),
                requested=(Vector3[])RequestedFeet.Clone(),solved=(Vector3[])SolvedFeet.Clone(),accepted=(Vector3[])AcceptedFeet.Clone(),torque=(Vector3[])FeedforwardTorque.Clone(),force=(Vector3[])FeedforwardForce.Clone(),
                footStates=(FootState[])FootStates.Clone(),footStateAge=(float[])FootStateAge.Clone(),previousContact=(bool[])previousContact.Clone()};
        }
        public void Restore(HorseActor horse,Snapshot state)
        {
            if(state==null||state.version!=6||state.contract!=Contract||!IsProfile(state.profile)||state.profile=="legacy20"||state.profile=="sampled100"||!float.IsFinite(state.dutyOverride)||
                !float.IsFinite(state.highGaitSupportFraction)||state.highGaitSupportFraction<0f||state.highGaitSupportFraction>.15f||
                !float.IsFinite(state.highTrotBlendSeconds)||state.highTrotBlendSeconds<.25f||state.highTrotBlendSeconds>3f||
                (state.gallopCadence!=0f&&(!float.IsFinite(state.gallopCadence)||state.gallopCadence<1.8f||state.gallopCadence>3.2f))||
                (state.dutyOverride!=-1f&&(state.dutyOverride<.2f||state.dutyOverride>.65f)))throw new ArgumentException("Controller snapshot contract mismatch");
            void Copy<T>(T[] source,T[] target){if(source==null||source.Length!=target.Length)throw new ArgumentException("Controller snapshot dimensions mismatch");Array.Copy(source,target,target.Length);}
            Reset();Profile=state.profile;Enabled=state.enabled;initialized=state.initialized;CommandFeasible=state.commandFeasible;Task=state.task;referenceTick=state.referenceTick;Saturated=state.saturated;
            Phase=state.phase;Style=state.style;DesiredSpeed=state.desiredSpeed;DesiredYaw=state.desiredYaw;CommandSpeed=state.commandSpeed;referenceAge=state.age;RightLead=state.rightLead;DutyOverride=state.dutyOverride;HighGaitSupportFraction=state.highGaitSupportFraction;HighTrotBlendSeconds=state.highTrotBlendSeconds;
            TrackingError=state.tracking;ReferenceError=state.referenceError;RateLimitedFraction=state.rateLimited;WorkspaceProjection=state.workspace;
            if(state.gallopCadence!=0f)GallopCadence=state.gallopCadence;
            Copy(state.submitted,submitted.values);Copy(state.filtered,filtered.values);Copy(state.previous,previous);Copy(state.degrees,lastDegrees);Copy(state.targetVelocity,TargetVelocity);
            Copy(state.referenceAngles,ReferenceAngles);Copy(state.limitedAngles,LimitedAngles);Copy(state.legPhase,LegPhase);Copy(state.support,PlannedSupport);Copy(state.phaseCorrection,PhaseCorrection);Copy(state.swing,SwingProgress);Copy(state.lastLanding,lastLanding);
            Copy(state.phaseCorrectionTarget,phaseCorrectionTarget);
            Copy(state.requested,RequestedFeet);Copy(state.solved,SolvedFeet);Copy(state.accepted,AcceptedFeet);Copy(state.torque,FeedforwardTorque);
            Copy(state.force,FeedforwardForce);
            Copy(state.footStates,FootStates);Copy(state.footStateAge,FootStateAge);Copy(state.previousContact,previousContact);
            if(state.kinematicReady){kinematics=new HorseLegKinematics(horse);kinematics.Restore(state.ik);}
        }
        public float[] Observation(HorseActor horse=null)
        {
            var a=new float[StateSize];int n=0;
            foreach(float v in new[]{Mathf.Sin(Phase*2*Mathf.PI),Mathf.Cos(Phase*2*Mathf.PI),Frequency/3f,DesiredSpeed/15f,DesiredYaw,Style,Task<0?1f:0f,Task==0?1f:0f,Task==1?1f:0f,Task==2?1f:0f,Mathf.Clamp01(TrackingError/90f),Mathf.Clamp01(ReferenceError/90f)})a[n++]=v;
            foreach(float v in filtered.values)a[n++]=v;foreach(float v in TargetVelocity)a[n++]=v/500f;
            for(int i=0;i<4;i++){a[n++]=Mathf.Sin(LegPhase[i]*2*Mathf.PI);a[n++]=Mathf.Cos(LegPhase[i]*2*Mathf.PI);}
            foreach(float v in PlannedSupport)a[n++]=v;
            for(int i=0;i<4;i++)a[n++]=horse==null?0f:Mathf.Clamp(horse.Contacts.Load[i],0,2);
            foreach(float v in PhaseCorrection)a[n++]=v/.08f;foreach(float v in SwingProgress)a[n++]=v;
            if(n!=StateSize)throw new InvalidOperationException("Controller state size mismatch: "+n);return a;
        }
    }
}
