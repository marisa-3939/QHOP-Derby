using System;
using UnityEngine;
namespace QHop
{
    // Samples are accumulated only by real collision callbacks, then consumed
    // once after PhysicsScene.Simulate. Never infer support from a raycast.
    public sealed class HorseContactMeasurement
    {
        public const string Contract="contact-point-v2:relative-point-velocity;mean-impulse-weighted;p95-loaded-hoof>=.05mg;100hz;raw-proxy-retained";
        public const string SlipAgeHistogramContract="contact-slip-by-hoof-and-stance-age-v1:LF-RF-LH-RH;1-2to4-5to9-10plus;401-bins";
        public readonly float[] NormalImpulse=new float[4],Load=new float[4],PointSlip=new float[4],CentreSlip=new float[4];
        public readonly float[] DynamicFriction=new float[4];
        readonly float[] pendingFriction={float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity};
        public readonly Vector3[] Point=new Vector3[4],Normal=new Vector3[4],RelativeVelocity=new Vector3[4];
        public readonly Vector3[] SurfacePointVelocity = new Vector3[4];
        public bool CaptureImpulseVector { get; set; }
        public readonly Vector3[] GroundImpulseVector = new Vector3[4];
        public readonly Vector3[] GroundPairImpulseVector = new Vector3[4];
        readonly Vector3[] pendingImpulseVector = new Vector3[4];
        readonly Vector3[] pendingPairImpulseVector = new Vector3[4];
        readonly Vector3[] pendingSurfaceVelocity = new Vector3[4];
        readonly float[] pendingImpulse=new float[4],pendingSlip=new float[4],pendingCentre=new float[4];
        readonly Vector3[] pendingPoint=new Vector3[4],pendingNormal=new Vector3[4],pendingVelocity=new Vector3[4];
        public double ImpulseSum,SlipImpulseSum,CentreImpulseSum;
        public readonly long[] SlipHistogram=new long[401];
        public readonly long[] RawSlipHistogram=new long[401];
        readonly long[,] pendingHistogram=new long[4,401];
        readonly int[] loadedStanceAge=new int[4];
        public long[] SlipAgeHistogram { get; private set; }
        readonly float[] lastLoaded={-10f,-10f,-10f,-10f};
        float clock;
        public int MovingTicks,FourLegLoadTicks;
        public float LoadParticipation=>MovingTicks>0?(float)FourLegLoadTicks/MovingTicks:0f;
        public int Samples;
        public float SlipMean=>ImpulseSum>1e-9?(float)(SlipImpulseSum/ImpulseSum):0f;
        public float CentreMean=>ImpulseSum>1e-9?(float)(CentreImpulseSum/ImpulseSum):0f;
        public float LoadedSlipTailFraction {get;private set;}
        public float LoadedRightSlipTailFraction {get;private set;}
        public float TimeSinceLoaded(int leg)=>clock-lastLoaded[leg];
        public void CaptureSlipAgeHistogram() => SlipAgeHistogram = new long[4 * 4 * SlipHistogram.Length];
        public float SlipP95
        {
            get {long total=0,seen=0;foreach(long n in SlipHistogram)total+=n;if(total==0)return 0f;
                for(int i=0;i<SlipHistogram.Length;i++){seen+=SlipHistogram[i];if(seen>=total*.95)return i*.025f;}return 10f;}
        }
        public static Vector3 TangentVelocity(Vector3 pointVelocity,Vector3 surfaceVelocity,Vector3 normal)
            =>Vector3.ProjectOnPlane(pointVelocity-surfaceVelocity,normal.normalized);
        public static float CombineFriction(float a,PhysicsMaterialCombine am,float b,PhysicsMaterialCombine bm)
        {
            // Unity's priority order is not the numeric enum order.
            int Priority(PhysicsMaterialCombine mode)=>mode==PhysicsMaterialCombine.Maximum?3:mode==PhysicsMaterialCombine.Multiply?2:mode==PhysicsMaterialCombine.Minimum?1:0;
            var selected=Priority(am)>=Priority(bm)?am:bm;
            return selected==PhysicsMaterialCombine.Maximum?Mathf.Max(a,b):selected==PhysicsMaterialCombine.Minimum?Mathf.Min(a,b):selected==PhysicsMaterialCombine.Multiply?a*b:(a+b)*.5f;
        }
        public void Add(int leg,Collision collision,Rigidbody hoof)
        {
            Rigidbody ground=collision.collider.attachedRigidbody;
            if (CaptureImpulseVector)
            {
                Vector3 pair = collision.impulse;
                pendingPairImpulseVector[leg] += pair.y >= 0f ? pair : -pair;
            }
            for(int i=0;i<collision.contactCount;i++)
            {
                ContactPoint c=collision.GetContact(i);Vector3 normal=c.normal;
                if(Vector3.Dot(normal,Vector3.up)<0f)normal=-normal;
                float impulse=Mathf.Abs(Vector3.Dot(c.impulse,normal));
                if(impulse<=1e-8f)continue;
                if (CaptureImpulseVector)
                    pendingImpulseVector[leg] += Vector3.Dot(c.impulse, normal) >= 0f ? c.impulse : -c.impulse;
                var selfMaterial=c.thisCollider!=null?c.thisCollider.sharedMaterial:null;
                var otherMaterial=collision.collider.sharedMaterial;
                float friction=CombineFriction(selfMaterial!=null?selfMaterial.dynamicFriction:.6f,selfMaterial!=null?selfMaterial.frictionCombine:PhysicsMaterialCombine.Average,
                    otherMaterial!=null?otherMaterial.dynamicFriction:.6f,otherMaterial!=null?otherMaterial.frictionCombine:PhysicsMaterialCombine.Average);
                pendingFriction[leg]=Mathf.Min(pendingFriction[leg],friction);
                Vector3 surface=ground!=null?ground.GetPointVelocity(c.point):Vector3.zero;
                Vector3 tangent=TangentVelocity(hoof.GetPointVelocity(c.point),surface,normal);
                float centre=TangentVelocity(hoof.linearVelocity,surface,normal).magnitude;
                pendingImpulse[leg]+=impulse;pendingSlip[leg]+=tangent.magnitude*impulse;pendingCentre[leg]+=centre*impulse;
                pendingPoint[leg]+=c.point*impulse;pendingNormal[leg]+=normal*impulse;pendingVelocity[leg]+=tangent*impulse;
                pendingSurfaceVelocity[leg] += surface * impulse;
                int bucket=Mathf.Clamp(Mathf.CeilToInt(tangent.magnitude/.025f),0,400);
                pendingHistogram[leg,bucket]++;RawSlipHistogram[bucket]++;
            }
        }
        public void Complete(float dt,float mass)
        {
            clock+=dt;
            long loadedSamples=0,tailSamples=0,rightTailSamples=0;
            for(int i=0;i<4;i++)
            {
                float j=pendingImpulse[i];NormalImpulse[i]=j;Load[i]=j/Mathf.Max(.0001f,dt*mass*Physics.gravity.magnitude);
                if (CaptureImpulseVector)
                {
                    GroundImpulseVector[i] = pendingImpulseVector[i];
                    pendingImpulseVector[i] = Vector3.zero;
                    GroundPairImpulseVector[i] = pendingPairImpulseVector[i];
                    pendingPairImpulseVector[i] = Vector3.zero;
                }
                DynamicFriction[i]=float.IsPositiveInfinity(pendingFriction[i])?0f:pendingFriction[i];pendingFriction[i]=float.PositiveInfinity;
                PointSlip[i]=j>0?pendingSlip[i]/j:0f;CentreSlip[i]=j>0?pendingCentre[i]/j:0f;
                Point[i]=j>0?pendingPoint[i]/j:Vector3.zero;Normal[i]=j>0?pendingNormal[i].normalized:Vector3.up;
                RelativeVelocity[i]=j>0?pendingVelocity[i]/j:Vector3.zero;
                SurfacePointVelocity[i] = j > 0 ? pendingSurfaceVelocity[i] / j : Vector3.zero;
                ImpulseSum+=j;SlipImpulseSum+=pendingSlip[i];CentreImpulseSum+=pendingCentre[i];
                if(Load[i]>=.05f)lastLoaded[i]=clock;
                int ageOffset = 0;
                if (SlipAgeHistogram != null)
                {
                    int age = loadedStanceAge[i] = Load[i] >= .05f ? loadedStanceAge[i] + 1 : 0;
                    int group = age <= 1 ? 0 : age <= 4 ? 1 : age <= 9 ? 2 : 3;
                    ageOffset = (i * 4 + group) * SlipHistogram.Length;
                }
                for(int bucket=0;bucket<401;bucket++)
                {
                    long count=pendingHistogram[i,bucket];
                    if(Load[i]>=.05f && count>0)
                    {
                        SlipHistogram[bucket]+=count;
                        if (SlipAgeHistogram != null) SlipAgeHistogram[ageOffset + bucket] += count;
                        loadedSamples+=count;
                        if(bucket>30) // 30 buckets of 0.025 m/s reach 0.75 m/s.
                        {
                            tailSamples+=count;
                            if(i%2==1)rightTailSamples+=count;
                        }
                    }
                    pendingHistogram[i,bucket]=0;
                }
                pendingImpulse[i]=pendingSlip[i]=pendingCentre[i]=0f;
                pendingPoint[i]=pendingNormal[i]=pendingVelocity[i]=Vector3.zero;
                pendingSurfaceVelocity[i] = Vector3.zero;
            }
            LoadedSlipTailFraction=loadedSamples>0?(float)tailSamples/loadedSamples:0f;
            LoadedRightSlipTailFraction=loadedSamples>0?(float)rightTailSamples/loadedSamples:0f;
            Samples++;
        }
        public void TrackMoving(float speed,float frequency,bool active)
        {
            if(!active||speed<=.2f)return;MovingTicks++;
            float window=1.5f/Mathf.Max(.5f,frequency);bool all=true;
            for(int i=0;i<4;i++)all&=clock-lastLoaded[i]<=window;
            if(all)FourLegLoadTicks++;
        }
        public void Reset(bool preserveTotals=false)
        {
            foreach(var a in new[]{NormalImpulse,Load,PointSlip,CentreSlip,pendingImpulse,pendingSlip,pendingCentre})Array.Clear(a,0,a.Length);
            foreach(var a in new[]{Point,Normal,RelativeVelocity,pendingPoint,pendingNormal,pendingVelocity})Array.Clear(a,0,a.Length);
            Array.Clear(SurfacePointVelocity, 0, 4); Array.Clear(pendingSurfaceVelocity, 0, 4);
            Array.Clear(GroundImpulseVector, 0, 4); Array.Clear(pendingImpulseVector, 0, 4);
            Array.Clear(GroundPairImpulseVector, 0, 4); Array.Clear(pendingPairImpulseVector, 0, 4);
            Array.Clear(pendingHistogram,0,pendingHistogram.Length);
            Array.Clear(loadedStanceAge, 0, loadedStanceAge.Length);
            LoadedSlipTailFraction=0f;
            LoadedRightSlipTailFraction=0f;
            for(int i=0;i<4;i++)lastLoaded[i]=-10f;
            Array.Clear(DynamicFriction,0,4);for(int i=0;i<4;i++)pendingFriction[i]=float.PositiveInfinity;
            clock=0;
            if(preserveTotals)return;
            Array.Clear(SlipHistogram,0,SlipHistogram.Length);
            Array.Clear(RawSlipHistogram,0,RawSlipHistogram.Length);
            if (SlipAgeHistogram != null) Array.Clear(SlipAgeHistogram, 0, SlipAgeHistogram.Length);
            ImpulseSum=SlipImpulseSum=CentreImpulseSum=0;Samples=MovingTicks=FourLegLoadTicks=0;
        }
    }
}
