using UnityEngine;
namespace QHop
{
    // Forward kinematics uses the actual ConfigurableJoint anchors/rest frames,
    // including the different front/hind flexion signs. No assumed vertical bones.
    public sealed class HorseLegKinematics
    {
        struct Link
        {
            public Vector3 anchor,connectedAnchor,axis;
            public Quaternion rest;
            public float sign,minimum,maximum;
        }
        readonly Link[,] links=new Link[4,4];
        readonly float[][] angles={new float[3],new float[3],new float[3],new float[3]};
        readonly Vector3[] rest=new Vector3[4];
        readonly Vector3[] sideAxis=new Vector3[4];
        readonly float[] sideLimit=new float[4];
        readonly Vector3[] cachedHip=new Vector3[4],cachedFirst=new Vector3[4],cachedSecond=new Vector3[4],cachedLast=new Vector3[4];
        readonly Vector3[] jacobian=new Vector3[3];
        readonly float[] ccdTrial=new float[3];
        static readonly float[][] CcdSeeds={new[]{-20f,5f,40f},new[]{0f,35f,20f},new[]{20f,15f,5f}};
        static readonly float[][] FlexedSeeds={new[]{40f,20f,25f},new[]{-30f,40f,45f},new[]{35f,55f,70f},new[]{-15f,45f,50f}};
        public HorseLegKinematics(HorseActor horse)
        {
            // Joint anchors/rest frames are immutable after rig construction.
            // Cache native properties once: iterative IK otherwise crosses the
            // managed/native boundary hundreds of times per horse decision.
            for(int leg=0;leg<4;leg++)for(int part=0;part<4;part++)
            {
                var descriptor=horse.LegJoints[leg*4+part];
                links[leg,part]=new Link{anchor=descriptor.Joint.anchor,connectedAnchor=descriptor.Joint.connectedAnchor,
                    axis=descriptor.AxisInParent,rest=descriptor.Rest,sign=descriptor.BodySign,
                    minimum=part==0?descriptor.SoftMin:0f,maximum=descriptor.SoftMax};
            }
            var zero=new float[3];
            for(int i=0;i<4;i++)
            {
                sideAxis[i]=horse.LegJoints[i*4].SideInParent;
                sideLimit[i]=horse.LegJoints[i*4].Side*.85f;
                rest[i]=Forward(i,zero);angles[i][1]=8f;angles[i][2]=5f;
                Hinge(i,zero,0,out Vector3 hip,out Vector3 axis0);Hinge(i,zero,1,out Vector3 knee,out Vector3 axis1);Hinge(i,zero,2,out Vector3 hock,out Vector3 axis2);
                cachedHip[i]=hip;cachedFirst[i]=knee-hip;cachedSecond[i]=hock-knee;cachedLast[i]=rest[i]-hock;
            }
        }
        public Vector3 Rest(int leg)=>rest[leg];
        public Vector3 Hip(int leg)=>links[leg,0].connectedAnchor;
        public Vector3 ForwardSide(int leg,float[] values,float sideDegrees)=>
            Hip(leg)+Quaternion.AngleAxis(sideDegrees,sideAxis[leg])*(Forward(leg,values)-Hip(leg));

        internal Pose ForwardLinkSide(int leg, int part, float[] values, float sideDegrees)
        {
            var pose = ForwardLink(leg, part, values);
            var rotation = Quaternion.AngleAxis(sideDegrees, sideAxis[leg]);
            return new Pose(Hip(leg) + rotation * (pose.position - Hip(leg)), rotation * pose.rotation);
        }
        public float[] SolveContinuousSide(int leg,Vector3 target,out float sideDegrees,bool initialize=false,float continuityWeight=.01f)
        {
            Vector3 sagittal=SideTarget(leg,target,out sideDegrees);
            return SolveContinuous(leg,sagittal,initialize,continuityWeight);
        }

        internal bool PrioritizeSwingHeight(int leg,Vector3 target,Vector3 solved,Vector3 localUp,float length,
                                            float continuityWeight,ref float sideDegrees)
        {
            var state = angles[leg];
            var original = new Vector3(state[0],state[1],state[2]);
            var chosen = original;
            float chosenSide = sideDegrees;
            float requestedHeight = Vector3.Dot(localUp,target);
            float originalError = Mathf.Abs(requestedHeight-Vector3.Dot(localUp,solved));
            float bestError = originalError;
            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward,localUp).normalized;
            for (int reach = 1; reach <= 2 && bestError > .008f; reach++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    state[0] = original.x; state[1] = original.y; state[2] = original.z;
                    Vector3 candidate = target + forward*(sign*reach*.08f*length);
                    SolveContinuousSide(leg,candidate,out float side,false,continuityWeight);
                    float error = Mathf.Abs(requestedHeight-Vector3.Dot(localUp,ForwardSide(leg,state,side)));
                    if (error >= bestError) continue;
                    bestError = error;
                    chosen = new Vector3(state[0],state[1],state[2]);
                    chosenSide = side;
                }
            }
            bool improved = originalError-bestError >= .012f;
            var accepted = improved ? chosen : original;
            state[0] = accepted.x; state[1] = accepted.y; state[2] = accepted.z;
            if (improved) sideDegrees = chosenSide;
            return improved;
        }
        Vector3 SideTarget(int leg,Vector3 target,out float sideDegrees)
        {
            Vector3 relative=target-Hip(leg);
            float desiredX=rest[leg].x-Hip(leg).x;
            float radians=0,limit=sideLimit[leg]*Mathf.Deg2Rad;
            for(int iteration=0;iteration<8;iteration++)
            {
                Vector3 projected=Quaternion.AngleAxis(-radians*Mathf.Rad2Deg,sideAxis[leg])*relative;
                float error=projected.x-desiredX;
                float derivative=-Vector3.Cross(sideAxis[leg],projected).x;
                if(Mathf.Abs(error)<1e-6f||Mathf.Abs(derivative)<1e-6f)break;
                radians=Mathf.Clamp(radians-error/derivative,-limit,limit);
            }
            sideDegrees=radians*Mathf.Rad2Deg;
            return Hip(leg)+Quaternion.AngleAxis(-sideDegrees,sideAxis[leg])*relative;
        }
        public float[] SolveKneeReferenceSide(int leg,Vector3 target,float middle,out float sideDegrees,float adaptation=0f)=>
            SolveKneeReference(leg,SideTarget(leg,target,out sideDegrees),middle,adaptation);
        public float SupportY=>(rest[0].y+rest[1].y+rest[2].y+rest[3].y)*.25f;
        public Vector3 Forward(int leg,float[] values) => ForwardLink(leg, 3, values).position;

        Pose ForwardLink(int leg, int through, float[] values)
        {
            Vector3 position=Vector3.zero;Quaternion rotation=Quaternion.identity;
            for(int part=0;part<=through;part++)
            {
                var d=links[leg,part];
                Quaternion relative=Quaternion.AngleAxis(d.sign*(part<3?values[part]:0f),d.axis)*d.rest;
                Quaternion child=rotation*relative;
                position=position+rotation*d.connectedAnchor-child*d.anchor;rotation=child;
            }
            return new Pose(position, rotation);
        }
        public float[] Solve(int leg,Vector3 target)
        {
            var a=angles[leg];
            for(int iteration=0;iteration<24;iteration++)
            {
                Vector3 p=Forward(leg,a),error=target-p;
                if(error.y*error.y+error.z*error.z<.000004f)break;
                float yy=.000001f,zz=.000001f,yz=0f;
                for(int k=0;k<3;k++)
                {
                    a[k]+=1f;jacobian[k]=Forward(leg,a)-p;a[k]-=1f;
                    yy+=jacobian[k].y*jacobian[k].y;zz+=jacobian[k].z*jacobian[k].z;yz+=jacobian[k].y*jacobian[k].z;
                }
                float determinant=yy*zz-yz*yz;
                float y=(zz*error.y-yz*error.z)/determinant,z=(yy*error.z-yz*error.y)/determinant;
                for(int k=0;k<3;k++)
                {
                    var d=links[leg,k];
                    a[k]=Mathf.Clamp(a[k]+Mathf.Clamp(jacobian[k].y*y+jacobian[k].z*z,-7f,7f),d.minimum,d.maximum);
                }
            }
            return a;
        }
        void Hinge(int leg,float[] values,int joint,out Vector3 anchor,out Vector3 axis)
        {
            Vector3 position=Vector3.zero;Quaternion rotation=Quaternion.identity;
            for(int part=0;;part++)
            {
                var d=links[leg,part];
                if(part==joint){anchor=position+rotation*d.connectedAnchor;axis=rotation*d.axis;return;}
                Quaternion child=rotation*(Quaternion.AngleAxis(d.sign*values[part],d.axis)*d.rest);
                position=position+rotation*d.connectedAnchor-child*d.anchor;rotation=child;
            }
        }
        float Ccd(int leg,Vector3 target,float[] values)
        {
            float error=(Forward(leg,values)-target).sqrMagnitude;
            for(int iteration=0;iteration<32&&error>.000004f;iteration++)
            {
                float before=error;
                for(int joint=2;joint>=0;joint--)
                {
                    Hinge(leg,values,joint,out Vector3 anchor,out Vector3 axis);
                    Vector3 from=Vector3.ProjectOnPlane(Forward(leg,values)-anchor,axis);
                    Vector3 to=Vector3.ProjectOnPlane(target-anchor,axis);
                    if(from.sqrMagnitude<1e-10f||to.sqrMagnitude<1e-10f)continue;
                    var d=links[leg,joint];float saved=values[joint];
                    values[joint]=Mathf.Clamp(saved+Vector3.SignedAngle(from,to,axis)*d.sign,d.minimum,d.maximum);
                    float proposed=(Forward(leg,values)-target).sqrMagnitude;
                    // Joint limits make the unconstrained least-squares update
                    // non-monotone. Each CCD coordinate must improve the pose.
                    if(proposed<error)error=proposed;else values[joint]=saved;
                }
                if(before-error<1e-10f)break;
            }
            return error;
        }
        public float[] SolveCcd(int leg,Vector3 target,bool flexedSeeds=false)
        {
            var a=angles[leg];float best=Ccd(leg,target,a);
            // Keep the previous branch whenever it tracks. Only try alternate
            // flexed poses for a substantial remaining Cartesian error.
            if(best>.000225f)foreach(var seed in CcdSeeds)
            {
                for(int joint=0;joint<3;joint++)ccdTrial[joint]=Mathf.Clamp(seed[joint],links[leg,joint].minimum,links[leg,joint].maximum);
                float proposed=Ccd(leg,target,ccdTrial);
                if(proposed+1e-8f<best){best=proposed;System.Array.Copy(ccdTrial,a,3);}
            }
            if(flexedSeeds&&best>.000225f)foreach(var seed in FlexedSeeds)
            {
                for(int joint=0;joint<3;joint++)ccdTrial[joint]=Mathf.Clamp(seed[joint],links[leg,joint].minimum,links[leg,joint].maximum);
                float proposed=Ccd(leg,target,ccdTrial);
                if(proposed+1e-8f<best){best=proposed;System.Array.Copy(ccdTrial,a,3);}
            }
            return a;
        }
        public float[] SolveContinuous(int leg,Vector3 target,bool initialize=false,float continuityWeight=.01f)
        {
            var a=angles[leg];
            Vector3 hip=cachedHip[leg],v0=cachedFirst[leg],v1=cachedSecond[leg],v2=cachedLast[leg],destination=target-hip;
            float radius2=destination.y*destination.y+destination.z*destination.z;
            float best=float.PositiveInfinity,bestError=float.PositiveInfinity,bestMiddle=0;
            var candidate=new float[3];var selected=new float[3];
            void TryMiddle(float middle)
            {
                Vector3 first=v0+Quaternion.AngleAxis(links[leg,1].sign*middle,Vector3.right)*v1;
                Vector3 second=Quaternion.AngleAxis(links[leg,1].sign*middle,Vector3.right)*v2;
                float la=Mathf.Sqrt(first.y*first.y+first.z*first.z),lb=Mathf.Sqrt(second.y*second.y+second.z*second.z);
                float alpha=Mathf.Atan2(first.z,first.y),beta=Mathf.Atan2(second.z,second.y);
                float cosine=(radius2-la*la-lb*lb)/Mathf.Max(1e-8f,2f*la*lb);
                float triangle=Mathf.Acos(Mathf.Clamp(cosine,-1f,1f));
                for(int branch=-1;branch<=1;branch+=2)
                {
                    float lower=Mathf.DeltaAngle(0f,(branch*triangle-beta+alpha)*Mathf.Rad2Deg)/links[leg,2].sign;
                    lower=Mathf.Clamp(lower,links[leg,2].minimum,links[leg,2].maximum);
                    Vector3 combined=first+Quaternion.AngleAxis(links[leg,2].sign*lower,Vector3.right)*second;
                    float root=Mathf.DeltaAngle(0f,(Mathf.Atan2(destination.z,destination.y)-Mathf.Atan2(combined.z,combined.y))*Mathf.Rad2Deg)/links[leg,0].sign;
                    root=Mathf.Clamp(root,links[leg,0].minimum,links[leg,0].maximum);
                    candidate[0]=root;candidate[1]=middle;candidate[2]=lower;
                    Vector3 predicted=hip+Quaternion.AngleAxis(links[leg,0].sign*root,Vector3.right)*combined;
                    float error=(predicted-target).sqrMagnitude;
                    float continuity=0;for(int k=0;k<3;k++)continuity+=(candidate[k]-a[k])*(candidate[k]-a[k]);
                    float pose=(middle-(leg>=2?15f:20f))*(middle-(leg>=2?15f:20f))+(lower-(leg>=2?35f:25f))*(lower-(leg>=2?35f:25f));
                    float score=error*1e8f+continuity*(initialize?.001f:continuityWeight)+pose*.0005f;
                    if(score<best){best=score;bestError=error;bestMiddle=middle;System.Array.Copy(candidate,selected,3);}
                }
            }
            // Analytic two-link solve for a sampled redundant knee angle. The
            // full rig FK validates every candidate. Selection preserves the
            // closest previous pose instead of a local CCD limit branch.
            TryMiddle(Mathf.Clamp(a[1],links[leg,1].minimum,links[leg,1].maximum));
            for(float middle=links[leg,1].minimum;middle<=links[leg,1].maximum+.001f;middle+=2f)TryMiddle(middle);
            float centre=bestMiddle;
            for(float middle=Mathf.Max(links[leg,1].minimum,centre-2f);middle<=Mathf.Min(links[leg,1].maximum,centre+2f)+.001f;middle+=.25f)TryMiddle(middle);
            if(float.IsFinite(best)&&(Forward(leg,selected)-target).sqrMagnitude<.0009f){System.Array.Copy(selected,a,3);return a;}
            // Unreachable or non-planar targets retain a constrained local
            // projection. Their original distance is reported, never hidden.
            Ccd(leg,target,a);return a;
        }
        // A phase-prescribed redundant knee avoids switching between distant
        // equally reachable knee/hock poses. This optional path still solves
        // the original Cartesian request and reports any residual projection.
        public float[] SolveKneeReference(int leg,Vector3 target,float middle,float adaptation=0f)
        {
            var previous=angles[leg];
            middle=Mathf.Clamp(middle,links[leg,1].minimum,links[leg,1].maximum);
            Vector3 hip=cachedHip[leg],destination=target-hip;
            float best=float.PositiveInfinity;var selected=new float[3];
            void TryKnee(float candidateMiddle)
            {
                candidateMiddle=Mathf.Clamp(candidateMiddle,links[leg,1].minimum,links[leg,1].maximum);
                Vector3 first=cachedFirst[leg]+Quaternion.AngleAxis(links[leg,1].sign*candidateMiddle,Vector3.right)*cachedSecond[leg];
                Vector3 second=Quaternion.AngleAxis(links[leg,1].sign*candidateMiddle,Vector3.right)*cachedLast[leg];
                float la=Mathf.Sqrt(first.y*first.y+first.z*first.z),lb=Mathf.Sqrt(second.y*second.y+second.z*second.z);
                float cosine=(destination.y*destination.y+destination.z*destination.z-la*la-lb*lb)/Mathf.Max(1e-8f,2f*la*lb);
                float triangle=Mathf.Acos(Mathf.Clamp(cosine,-1f,1f));
                float alpha=Mathf.Atan2(first.z,first.y),beta=Mathf.Atan2(second.z,second.y);
                for(int branch=-1;branch<=1;branch+=2)
                {
                    float lower=Mathf.DeltaAngle(0f,(branch*triangle-beta+alpha)*Mathf.Rad2Deg)/links[leg,2].sign;
                    lower=Mathf.Clamp(lower,links[leg,2].minimum,links[leg,2].maximum);
                    Vector3 combined=first+Quaternion.AngleAxis(links[leg,2].sign*lower,Vector3.right)*second;
                    float upper=Mathf.DeltaAngle(0f,(Mathf.Atan2(destination.z,destination.y)-Mathf.Atan2(combined.z,combined.y))*Mathf.Rad2Deg)/links[leg,0].sign;
                    upper=Mathf.Clamp(upper,links[leg,0].minimum,links[leg,0].maximum);
                    var candidate=new[]{upper,candidateMiddle,lower};float continuity=0;
                    for(int k=0;k<3;k++)continuity+=(candidate[k]-previous[k])*(candidate[k]-previous[k]);
                    float difference=candidateMiddle-middle;
                    float score=(Forward(leg,candidate)-target).sqrMagnitude+continuity*1e-10f+difference*difference*5e-6f;
                    if(score<best){best=score;System.Array.Copy(candidate,selected,3);}
                }
            }
            TryKnee(middle);
            if(adaptation>0f && best>.000225f)
            {
                TryKnee(middle-.5f*adaptation);
                TryKnee(middle+.5f*adaptation);
                TryKnee(middle-adaptation);
                TryKnee(middle+adaptation);
            }
            System.Array.Copy(selected,previous,3);return previous;
        }
        public float[] Capture()
        {var state=new float[12];for(int leg=0;leg<4;leg++)System.Array.Copy(angles[leg],0,state,leg*3,3);return state;}
        public void Restore(float[] state)
        {if(state==null||state.Length!=12)throw new System.ArgumentException("IK state mismatch");for(int leg=0;leg<4;leg++)System.Array.Copy(state,leg*3,angles[leg],0,3);}
    }
}
