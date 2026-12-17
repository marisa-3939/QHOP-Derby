using System;
using UnityEngine;

namespace QHop
{
    // The same stateful action composer is used by ML-Agents and exported policies.
    // It only sets joint drives: it never translates/rotates a body or adds thrust.
    public sealed class HorseLegacyGaitController
    {
        public const string Contract="phase-residual-v1:28;measured-joints;rate-limited;physics-only;phase-sincos";
        public const int StateSize=12;
        public float Phase {get;private set;}
        public float Style=.6f;
        public float DesiredSpeed=2f;
        public float DesiredYaw;
        public int Task=-2;
        public string Profile="default";
        public float TrackingError {get;private set;}
        public float ReferenceError {get;private set;}
        public int Saturated {get;private set;}
        public readonly Vector3[] RequestedFeet=new Vector3[4],SolvedFeet=new Vector3[4];
        public bool Enabled;
        public static bool IsProfile(string value)=>value=="default"||value=="gentle"||value=="grounded"||value=="paired"||value=="levelled"||value=="ccd"||value=="compact"||value=="reachable"||value=="compliant"||value=="timed"||value=="coupled"||value=="planted";
        public bool CompliantReference=>Task>=0&&(Profile=="compliant"||Profile=="timed"||Profile=="coupled"||Profile=="planted");
        readonly float[] previous=new float[HorseAction.Size];
        readonly float[] reference=new float[HorseAction.Size];
        readonly float[] phaseCorrection={0f,0f,.10f,.10f};
        readonly float[] seenLanding={-10f,-10f,-10f,-10f},acceptedLanding={-10f,-10f,-10f,-10f},landingDelay=new float[4];
        readonly int[] landingCount=new int[4];
        readonly Vector3[] anchors=new Vector3[4],swingFrom=new Vector3[4],swingTo=new Vector3[4];
        readonly bool[] anchored=new bool[4],wasStance=new bool[4],hasSwing=new bool[4];
        readonly float[] soleOffset=new float[4];
        readonly RaycastHit[] groundHits=new RaycastHit[32];
        bool initialized;
        HorseLegKinematics kinematics;
        public float Frequency => ((Profile=="reachable"||Profile=="planted")&&Task>=0?(Task==0?1.7f:Task==1?1.85f:2.1f):(Task==0?1.55f:Task==1?1.65f:Task==2?1.85f:1.1f))*(Profile=="grounded"?.85f:1f);
        public void Reset()
        {
            Phase=0f;initialized=false;kinematics=null;TrackingError=ReferenceError=0f;Saturated=0;
            Array.Clear(previous,0,previous.Length);Array.Clear(RequestedFeet,0,4);Array.Clear(SolvedFeet,0,4);
            for(int leg=0;leg<4;leg++){phaseCorrection[leg]=leg>=2?.10f:0f;seenLanding[leg]=acceptedLanding[leg]=-10f;landingDelay[leg]=0f;landingCount[leg]=0;}
            Array.Clear(anchored,0,4);Array.Clear(wasStance,0,4);Array.Clear(hasSwing,0,4);
            Array.Clear(anchors,0,4);Array.Clear(swingFrom,0,4);Array.Clear(swingTo,0,4);Array.Clear(soleOffset,0,4);
        }
        public void Step(float dt){if(Enabled)Phase=Mathf.Repeat(Phase+Frequency*dt,1f);}
        public void SeedPhase(float phase){Phase=Mathf.Repeat(phase,1f);}
        static float SignedCycle(float value)=>Mathf.Repeat(value+.5f,1f)-.5f;
        public float AppliedPhaseCorrection(int leg)=>Task>=0&&leg>=2?((Profile=="coupled"||Profile=="planted")?phaseCorrection[leg]:Profile=="timed"?.16f:(Profile=="paired"||Profile=="levelled")?.09f:0f):0f;
        public bool HasStanceAnchor(int leg)=>Profile=="planted"&&Task>=0&&anchored[leg];
        public Vector3 StanceAnchor(int leg)=>anchors[leg];
        void CoupleContacts(HorseActor horse,float[] offsets)
        {
            for(int leg=0;leg<4;leg++)
            {
                float detected=horse.Gait.ValidLandingTime(leg);
                if(detected<=seenLanding[leg]+.00001f)continue;
                seenLanding[leg]=detected;float when=horse.Gait.RawLandingTime(leg);
                if(horse.ControlAge<2f||horse.RouteSpeed<.2f||when-acceptedLanding[leg]<.45f/Frequency)continue;
                float delay=SignedCycle(Phase-(horse.Gait.Clock-when)*Frequency-offsets[leg]);
                acceptedLanding[leg]=when;landingCount[leg]++;
                if(leg<2)
                {
                    landingDelay[leg]=landingCount[leg]==1?delay:SignedCycle(landingDelay[leg]+.25f*SignedCycle(delay-landingDelay[leg]));
                    continue;
                }
                if(landingCount[0]<2||landingCount[1]<2||horse.Gait.Clock-Mathf.Min(acceptedLanding[0],acceptedLanding[1])>2f/Frequency)continue;
                float x=Mathf.Cos(landingDelay[0]*2f*Mathf.PI)+Mathf.Cos(landingDelay[1]*2f*Mathf.PI);
                float y=Mathf.Sin(landingDelay[0]*2f*Mathf.PI)+Mathf.Sin(landingDelay[1]*2f*Mathf.PI);
                float referenceDelay=Mathf.Atan2(y,x)/(2f*Mathf.PI);
                phaseCorrection[leg]=Mathf.Clamp(phaseCorrection[leg]+Mathf.Clamp(.20f*SignedCycle(delay-referenceDelay),-.025f,.025f),-.10f,.25f);
            }
        }
        float GroundAt(HorseActor horse,Vector3 point)
        {
            int count=horse.gameObject.scene.GetPhysicsScene().Raycast(point+Vector3.up*3f,Vector3.down,groundHits,8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float distance=float.PositiveInfinity,ground=horse.GroundHeight;
            for(int i=0;i<count;i++)if(groundHits[i].collider.GetComponentInParent<HorseGroundSurface>()!=null&&groundHits[i].distance<distance)
            {distance=groundHits[i].distance;ground=groundHits[i].point.y;}
            return ground;
        }
        Vector3 PlantedTarget(HorseActor horse,int leg,bool stance,float t,float duty,float lift,float blend,float length,Vector3 fallback)
        {
            Vector3 actual=horse.Hooves[leg].position;
            if(!initialized)soleOffset[leg]=Mathf.Max(.02f,actual.y-horse.GroundHeight-horse.HoofClearance(leg));
            Vector3 forward=Vector3.ProjectOnPlane(horse.Torso.rotation*Vector3.forward,Vector3.up).normalized;
            float speed=Vector3.Dot(horse.Torso.linearVelocity,forward);
            if(!stance&&(wasStance[leg]||!hasSwing[leg]))
            {
                swingFrom[leg]=actual;float duration=(1f-duty)/Frequency;
                Vector3 future=horse.Torso.position+Vector3.ProjectOnPlane(horse.Torso.linearVelocity,Vector3.up)*duration;
                Quaternion heading=Quaternion.AngleAxis(Mathf.Clamp(DesiredYaw*.5f*duration,-.12f,.12f)*Mathf.Rad2Deg,Vector3.up)*horse.Torso.rotation;
                float ahead=Mathf.Clamp(speed*duty/(2f*Frequency)+.05f*(speed-DesiredSpeed),-.25f*length,.42f*length);
                float support=kinematics.SupportY+length*(Task==0?.075f:Task==1?.105f:.12f);
                swingTo[leg]=future+heading*new Vector3(kinematics.Rest(leg).x,support,kinematics.Hip(leg).z+ahead);
                swingTo[leg].y=GroundAt(horse,swingTo[leg])+soleOffset[leg];hasSwing[leg]=true;
            }
            if(!stance)anchored[leg]=false;
            else if(!wasStance[leg])anchored[leg]=false;
            if(stance&&!anchored[leg]&&horse.HoofContact[leg]){anchors[leg]=actual;anchored[leg]=true;}
            Vector3 world=stance?(anchored[leg]?anchors[leg]:hasSwing[leg]?swingTo[leg]:horse.Torso.position+horse.Torso.rotation*fallback):
                Vector3.Lerp(swingFrom[leg],swingTo[leg],t*t*(3f-2f*t))+Vector3.up*lift;
            Vector3 lead=Vector3.zero;
            if(stance&&anchored[leg])
            {
                // Only the joint target uses this virtual pose. Physical body
                // motion and ground traction are produced by the driven limbs.
                lead=forward*Mathf.Clamp((DesiredSpeed-speed)*.006f,-.012f*length,.012f*length);
                float wanted=horse.RestTorsoClearance-length*(Task==0?.075f:Task==1?.105f:.12f);
                lead.y=Mathf.Clamp((wanted-horse.TorsoClearance)*.35f-horse.Torso.linearVelocity.y*.02f,-.04f*length,.04f*length);
            }
            wasStance[leg]=stance;
            Vector3 target=Quaternion.Inverse(horse.Torso.rotation)*(Vector3.Lerp(actual,world,blend)-horse.Torso.position-lead*blend);
            target.x=kinematics.Rest(leg).x;return target;
        }
        public void Commands(HorseActor horse,HorseRoute route,HorseRouteSample projection)
        {
            float curvature=Mathf.Max(Mathf.Abs(projection.curvature),Mathf.Abs(route.Sample(projection.s+6f).curvature));
            float nominal=Task==0?2.5f:Task==1?4f:Task==2?6f:.85f;
            if(Profile=="planted"&&Task>=0)nominal=Task==0?2f:Task==1?2.8f:3.6f;
            DesiredSpeed=Mathf.Min(nominal,Mathf.Sqrt(2f/Mathf.Max(.025f,curvature)));
            Vector3 target=route.Sample(projection.s+Mathf.Clamp(DesiredSpeed,2f,8f)).position-horse.Torso.position;
            Vector3 heading=Vector3.ProjectOnPlane(horse.Torso.rotation*Vector3.forward,Vector3.up).normalized;
            DesiredYaw=Mathf.Clamp(Vector3.SignedAngle(heading,target,Vector3.up)*Mathf.Deg2Rad*1.2f,-1f,1f);
        }
        public HorseAction Compose(HorseActor horse,HorseAction residual,float dt)
        {
            var output=new HorseAction();
            float[] offsets=Task==0?new[]{0f,.5f,.5f,0f}:Task==1?new[]{.66f,.33f,.33f,0f}:
                Task==2?new[]{.64f,.44f,.20f,0f}:new[]{.25f,.75f,0f,.5f};
            if((Profile=="coupled"||Profile=="planted")&&Task>=0)CoupleContacts(horse,offsets);
            float duty=Task<0?.75f:Task==0?.53f:Task==1?.48f:.43f;
            if(Profile=="grounded")duty+=.08f;
            float startBlend=Mathf.Clamp01(horse.ControlAge/1f);
            float profileScale=Profile=="gentle"?.7f:Profile=="grounded"?.8f:1f;
            float roll=Vector3.Dot(horse.Torso.rotation*Vector3.right,Vector3.up);
            float pitch=Vector3.Dot(horse.Torso.rotation*Vector3.forward,Vector3.up);
            float lateral=Vector3.Dot(horse.Torso.linearVelocity,horse.Torso.rotation*Vector3.right);
            if(kinematics==null)kinematics=new HorseLegKinematics(horse);
            bool reachable=(Profile=="reachable"||Profile=="planted")&&Task>=0;
            float commonLength=Mathf.Min(Mathf.Min(horse.LegLength(0),horse.LegLength(1)),Mathf.Min(horse.LegLength(2),horse.LegLength(3)));
            int angle=0,strength=HorseAction.AngleCount;ReferenceError=0f;Saturated=0;
            for(int leg=0;leg<4;leg++)
            {
                bool back=leg>=2,left=leg%2==0;
                // Experimental fixed or measured-contact phase compensation.
                float compensation=AppliedPhaseCorrection(leg);
                float local=Mathf.Repeat(Phase-offsets[leg]+compensation,1f);
                bool stance=local<duty;
                float t=stance?local/duty:(local-duty)/(1f-duty);
                float swing=stance?0f:Mathf.Sin(Mathf.PI*t);
                float steering=1f+(left?1:-1)*DesiredYaw*.18f;
                float stride=horse.LegLength(leg)*(Task<0?.48f:Task==0?.62f:.8f)*(1f+Style*.2f)*profileScale;
                if(reachable)stride=commonLength*(Task==0?.60f:Task==1?.68f:.72f)*(1f+Style*.12f);
                float z=stance?Mathf.Lerp(stride*.5f,-stride*.5f,t):Mathf.Lerp(-stride*.5f,stride*.5f,t*t*(3-2*t));
                float lift=horse.LegLength(leg)*(Task<0?.10f:.16f)*(1f+Style*.4f)*swing*swing;
                if(reachable)lift=horse.LegLength(leg)*(back?(Task==0?.05f:.03f):.12f)*(1f+Style*.4f)*swing*swing;
                // A fast stance needs room to sweep without straightening the
                // complete chain past its reachable length. This experimental
                // profile lowers the physical support posture, not the body.
                float compression=Profile=="compact"&&Task>=0?(Task==0?.14f:.20f):.035f;
                var foot=kinematics.Rest(leg)+new Vector3(0f,(horse.LegLength(leg)*compression+lift)*startBlend,z*startBlend*steering);
                if(reachable)
                {
                    // Equal stance sweep speed avoids the fore/hind legs
                    // fighting each other. Centre each path below its own hip;
                    // a lower hind lift stays inside the measured joint workspace.
                    var rest=kinematics.Rest(leg);
                    float support=kinematics.SupportY+commonLength*(Task==0?.075f:Task==1?.105f:.12f);
                    foot=new Vector3(rest.x,Mathf.Lerp(rest.y,support,startBlend)+lift*startBlend,
                        Mathf.Lerp(rest.z,kinematics.Hip(leg).z,startBlend)+z*startBlend*steering);
                }
                if(Profile=="levelled" && Task>=0)
                {
                    // Keep the reference's vertical offset in the gravity frame.
                    // Body pitch/roll otherwise changes touchdown height by many
                    // centimetres at the long fore/hind lever arms. The fixed
                    // rest height still provides support; body translation is
                    // never prescribed and flight remains entirely physical.
                    float vertical=(horse.Torso.rotation*foot).y;
                    float up=Mathf.Max(.6f,Vector3.Dot(horse.Torso.rotation*Vector3.up,Vector3.up));
                    foot.y+=Mathf.Clamp((foot.y-vertical)/up,-horse.LegLength(leg)*.12f,horse.LegLength(leg)*.12f);
                }
                if(Profile=="planted"&&Task>=0)foot=PlantedTarget(horse,leg,stance,t,duty,lift,startBlend,commonLength,foot);
                float[] targets=reachable?kinematics.SolveCcd(leg,foot,true):(Profile=="ccd"||Profile=="compact"||Profile=="compliant"||Profile=="timed"||Profile=="coupled")&&Task>=0?kinematics.SolveCcd(leg,foot):kinematics.Solve(leg,foot);
                RequestedFeet[leg]=foot;SolvedFeet[leg]=kinematics.Forward(leg,targets);
                for(int part=0;part<3;part++)
                {
                    var descriptor=horse.LegJoints[leg*4+part];
                    float target=targets[part]+(part==0?Mathf.Clamp(pitch*8f,-4f,4f):0f);
                    float residualLimit=part==0?12f:15f;
                    if(Profile=="gentle")residualLimit*=.6f;
                    float requested=target+residual.values[angle]*residualLimit;
                    float limited=Mathf.Clamp(requested,descriptor.SoftMin,descriptor.SoftMax);
                    if(Mathf.Abs(requested-limited)>.01f)Saturated++;
                    float normalized=limited/(limited>=0f?descriptor.Max:-descriptor.Min);
                    reference[angle]=target;
                    output.values[angle]=normalized;
                    ReferenceError+=Mathf.Abs(descriptor.Measured-target)/12f;
                    angle++;
                    if(part==0)
                    {
                        float side=Mathf.Clamp(-roll*2f-lateral*.08f+(back?-1:1)*DesiredYaw*.20f,-.65f,.65f);
                        output.values[angle]=Mathf.Clamp(side+residual.values[angle]*.25f,-.9f,.9f);angle++;
                    }
                    float basePower=stance?.88f:.68f;
                    bool compliant=CompliantReference;
                    if(compliant)basePower=stance?.65f:.45f;
                    output.values[strength]=Mathf.Clamp(basePower+residual.values[strength]*(compliant?.30f:.16f),compliant?.2f:.45f,1f)*2f-1f;
                    strength++;
                }
            }
            for(int i=0;i<output.values.Length;i++)
            {
                if(initialized)output.values[i]=Mathf.MoveTowards(previous[i],output.values[i],dt*(i<16?5f:4f));
                previous[i]=output.values[i];
            }
            initialized=true;return output;
        }
        public void MeasureTracking(HorseActor horse)
        {
            TrackingError=0f;
            for(int leg=0;leg<4;leg++)for(int part=0;part<3;part++)
            {
                var descriptor=horse.LegJoints[leg*4+part];
                TrackingError+=Mathf.Abs(descriptor.Measured-descriptor.Target)/12f;
            }
        }
        public float[] Observation()=>new[]{Mathf.Sin(Phase*2*Mathf.PI),Mathf.Cos(Phase*2*Mathf.PI),
            Frequency/3f,DesiredSpeed/15f,DesiredYaw,Style,Task<0?1f:0f,Task==0?1f:0f,
            Task==1?1f:0f,Task==2?1f:0f,Mathf.Clamp01(TrackingError/90f),Mathf.Clamp01(ReferenceError/90f)};
    }
}
