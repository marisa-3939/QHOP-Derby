using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QHop
{
    public static class HorseRaceObservation
    {
        public const int Version=7;
        public const string ModelArchitecture="grouped-mlp-route-phase-lidar-gru-r16";
        // Bump together with training/schema.py after changing control/physics semantics.
        public const string PhysicsFingerprint="qh-100hz-reference-20hz-residual-19rb-route-contact-r19-command-v27";
        public const int ProprioFrame=243;
        public const int History=4;
        public const int Terrain=70;
        public const int Opponent=12;
        public const int Opponents=3;
        public const int GaitState=28;
        public const int RouteState=104;
        public const int BaseSize=ProprioFrame*History+Terrain+Opponent*Opponents+GaitState+RouteState;
        public const int Size=BaseSize+HorseLidar.Size;
        const int RouteReferencePhase = BaseSize - RouteState + 24;

        // The C250 actor inherited speed/4 gait inputs. RacingSprint emits
        // speed/15. Route features and physical telemetry stay in their own units.
        public static void AdaptC250SprintGait(float[] data, int offset)
        {
            data[offset + 8] *= 15f / 4f;
            data[offset + 9] *= 15f / 4f;
            data[offset + 13] *= 15f / 4f;
        }

        public static void SetCourseYaw(float[] observation,float yaw)
        {
            const int routeOffset=BaseSize-RouteState;
            observation[routeOffset-GaitState+24]=yaw;
            observation[routeOffset+10]=yaw;
        }

        public static void ShiftRouteReferencePhase(float[] observation, float cycles)
        {
            float angle = 2f * Mathf.PI * cycles;
            float sine = observation[RouteReferencePhase], cosine = observation[RouteReferencePhase + 1];
            float shiftSine = Mathf.Sin(angle), shiftCosine = Mathf.Cos(angle);
            observation[RouteReferencePhase] = sine * shiftCosine + cosine * shiftSine;
            observation[RouteReferencePhase + 1] = cosine * shiftCosine - sine * shiftSine;
        }

        public static float[] Frame(HorseActor horse, HorseRaceResult race, float remainingTime,
            float courseLength,int disturbanceCount=0,int recoveredCount=0,float? modelStation=null)
        {
            var data=new List<float>(ProprioFrame);
            var torso=horse.Torso;
            Add(data,horse.LocalDirection(torso.linearVelocity)/15f);
            Add(data,horse.LocalDirection(torso.angularVelocity)/15f);
            Add(data,horse.LocalDirection(Vector3.down));
            Vector3 forward=horse.Route==null?Vector3.forward:horse.Route.Sample(horse.RouteS).tangent;
            Add(data,horse.LocalDirection(forward));
            foreach(var joint in horse.allJoints)
            {
                Quaternion relative=Quaternion.Inverse(joint.connectedBody.rotation)*joint.GetComponent<Rigidbody>().rotation;
                Add(data,relative*Vector3.right);
                Add(data,relative*Vector3.up);
                Add(data,horse.LocalDirection(
                    joint.GetComponent<Rigidbody>().angularVelocity-joint.connectedBody.angularVelocity)/15f);
            }
            // Hoof order follows the four leg chains in HorseRigDefinition.
            for(int i=0;i<4;i++)
            {
                data.Add(horse.HoofContact[i]?1f:0f);
                var hoof=horse.bodies[3+i*4+3];
                Add(data,horse.LocalDirection(hoof.linearVelocity)/15f);
            }
            var c=horse.Config;
            data.Add(c.bulk);data.Add(c.frontLength);data.Add(c.backLength);data.Add(c.bodyLength);
            data.Add(c.frontStrength);data.Add(c.backStrength);data.Add(c.massKg/750f);data.Add(c.hoofSmoothness);
            float halfWidth=horse.Route==null?6f:horse.Route.HalfWidth;
            data.Add((modelStation??race.routeS)/100f);data.Add((race.lateralError-horse.GuidanceOffset)/halfWidth);
            data.Add((race.lateralError+halfWidth)/(halfWidth*2f));data.Add((halfWidth-race.lateralError)/(halfWidth*2f));
            data.Add(horse.TorsoClearance/Mathf.Max(.1f,horse.RestTorsoClearance));
            data.Add(remainingTime/90f);data.Add(horse.FallWaitRemaining/3f);
            data.Add(horse.Condition==HorseCondition.Unstable?1f:0f);
            data.Add(horse.Condition==HorseCondition.Fallen?1f:0f);
            data.Add(horse.Condition==HorseCondition.Recovering&&!horse.AwaitingRecoveryAction?1f:0f);
            data.Add(horse.TorsoGrounded?1f:0f);
            data.Add(horse.ConditionTimer/3f);
            data.Add(race.finished?1f:0f);
            data.Add(race.dnf?1f:0f);
            data.Add(race.falls/10f);
            data.Add(disturbanceCount/10f);
            data.Add(recoveredCount/10f);
            foreach(float action in horse.LastActionValues)data.Add(action);
            if(data.Count!=ProprioFrame)throw new InvalidOperationException("Proprio observation mismatch: "+data.Count);
            return data.ToArray();
        }

        public static float[] TerrainGrid(HorseActor horse)
        {
            var data=new float[Terrain];
            var hits=new RaycastHit[32];
            var center=horse.Torso.position;
            Vector3 forward=Vector3.ProjectOnPlane((horse.Torso.rotation*Vector3.forward),Vector3.up).normalized;
            if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            int index=0;
            for(int row=0;row<7;row++)for(int col=0;col<5;col++)
            {
                Vector3 point=center+forward*new[]{0f,.5f,1f,2f,3f,4f,6f}[row]+right*((col-2)*2f);
                int count=horse.gameObject.scene.GetPhysicsScene().Raycast(
                    point+Vector3.up*3f,Vector3.down,hits,8f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool valid=false;float height=0f;float closest=float.MaxValue;
                for(int h=0;h<count;h++)
                {
                    if(hits[h].collider.GetComponentInParent<HorseGroundSurface>()==null)continue;
                    if(hits[h].distance>=closest)continue;
                    closest=hits[h].distance;
                    height=hits[h].point.y;
                    valid=true;
                }
                data[index++]=valid?Mathf.Clamp((height-center.y)/3f,-1f,1f):0f;
                data[index++]=valid?1f:0f;
            }
            return data;
        }

        public static float[] RouteData(HorseActor horse,HorseRaceResult result,float? modelStation=null,float? modelLength=null)
        {
            var data=new float[RouteState];var route=horse.Route;
            if(route==null)return data;
            var p=route.Sample(result.routeS);var local=horse.LocalDirection(p.tangent);
            float station=modelStation??result.routeS;
            float length=modelLength??route.RaceLength;
            data[0]=local.x;data[1]=local.z;data[2]=(result.lateralError-horse.GuidanceOffset)/route.HalfWidth;
            data[3]=result.headingError/Mathf.PI;data[4]=station/length;
            data[5]=(length-station)/100f;data[6]=route.HalfWidth/6f;data[7]=p.curvature*10f;
            data[8]=result.routeSpeed/15f;data[9]=horse.Locomotion.DesiredSpeed/15f;data[10]=horse.Locomotion.DesiredYaw;data[11]=route.Definition.closed?1f:0f;
            float[] look={2f,5f,10f,20f};
            for(int i=0;i<look.Length;i++)
            {
                var ahead=route.Sample(result.routeS+look[i]);
                Write(data,12+i*3,horse.LocalDirection(ahead.position+ahead.right*horse.GuidanceOffset-horse.Torso.position)/25f);
            }
            // Unified policies see the causal clock and command context. The
            // teacher's private reference angles and residual history stay out.
            int stateSize=horse.UnifiedGait==null?HorseGaitController.StateSize:10;
            Array.Copy(horse.Locomotion.Observation(horse),0,data,24,stateSize);
            if(horse.ObserveSprintFlightSupport)
                data[34]=horse.GaitEvidence?.RecentQualifiedFlightSupport??0f;
            if(horse.ObserveRacingStride)
            {
                data[35]=Mathf.Min(3,horse.GaitEvidence?.RacingStreak??0);
                for(int hoof=0;hoof<4;hoof++)
                    data[36+hoof]=Mathf.Clamp01(horse.Gait.Clock-horse.Gait.ValidLandingTime(hoof));
            }
            return data;
        }

        public static float[] OpponentData(HorseActor horse,IReadOnlyList<HorseActor> horses,
            IReadOnlyList<HorseRaceResult> results)
        {
            var data=new float[Opponent*Opponents];int slot=0;
            foreach(var other in horses)
            {
                if(other==horse || slot>=Opponents)continue;
                int start=slot++*Opponent;
                if(results!=null && (results[other.Id].finished || results[other.Id].dnf))continue;
                Vector3 delta=other.Torso.position-horse.Torso.position;
                Vector3 velocity=other.Torso.linearVelocity-horse.Torso.linearVelocity;
                Vector3 heading=other.Torso.rotation*Vector3.forward;
                Write(data,start,horse.LocalDirection(delta)/20f);
                Write(data,start+3,horse.LocalDirection(velocity)/15f);
                Write(data,start+6,horse.LocalDirection(heading));
                data[start+9]=other.Condition==HorseCondition.Fallen?1f:0f;
                data[start+10]=other.Condition==HorseCondition.Recovering?1f:0f;
                data[start+11]=1f;
            }
            return data;
        }

        static void Add(List<float> values,Vector3 value)
        {values.Add(value.x);values.Add(value.y);values.Add(value.z);}
        static void Write(float[] values,int index,Vector3 value)
        {values[index]=value.x;values[index+1]=value.y;values[index+2]=value.z;}
    }

    public sealed class HorseObservationHistory
    {
        readonly Queue<float[]> frames=new Queue<float[]>();
        public void Reset(float[] frame)
        {
            frames.Clear();
            for(int i=0;i<HorseRaceObservation.History;i++)frames.Enqueue((float[])frame.Clone());
        }
        public float[] Build(float[] frame,float[] terrain,float[] opponents,float[] gait=null,float[] lidar=null,float[] route=null)
        {
            if(frames.Count==0)Reset(frame);
            else {frames.Dequeue();frames.Enqueue((float[])frame.Clone());}
            var result=new float[HorseRaceObservation.Size];int offset=0;
            foreach(var old in frames){Array.Copy(old,0,result,offset,old.Length);offset+=old.Length;}
            Array.Copy(terrain,0,result,offset,terrain.Length);offset+=terrain.Length;
            Array.Copy(opponents,0,result,offset,opponents.Length);offset+=opponents.Length;
            if(gait!=null)Array.Copy(gait,0,result,offset,HorseRaceObservation.GaitState);
            offset+=HorseRaceObservation.GaitState;
            if(route!=null)Array.Copy(route,0,result,offset,HorseRaceObservation.RouteState);
            if(lidar!=null)Array.Copy(lidar,0,result,HorseRaceObservation.BaseSize,HorseLidar.Size);
            return result;
        }
        public float[] CaptureFrames()
        {
            var result=new float[frames.Count*HorseRaceObservation.ProprioFrame];int offset=0;
            foreach(var frame in frames){Array.Copy(frame,0,result,offset,frame.Length);offset+=frame.Length;}
            return result;
        }
        public static void ValidateFrames(float[] values)
        {
            if(values==null||(values.Length!=0&&values.Length!=HorseRaceObservation.ProprioFrame*HorseRaceObservation.History))
                throw new ArgumentException("Policy observation history size mismatch");
            foreach(float value in values)if(!float.IsFinite(value))throw new ArgumentException("Non-finite policy observation history");
        }
        public void RestoreFrames(float[] values)
        {
            ValidateFrames(values);frames.Clear();
            for(int offset=0;offset<values.Length;offset+=HorseRaceObservation.ProprioFrame)
            {var frame=new float[HorseRaceObservation.ProprioFrame];Array.Copy(values,offset,frame,0,frame.Length);frames.Enqueue(frame);}
        }

    }
}
