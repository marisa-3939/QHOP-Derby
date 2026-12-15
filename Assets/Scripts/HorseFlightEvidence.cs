using System;
using System.Collections.Generic;

namespace QHop
{
    // Diagnostic proof only. This class never applies a force or changes a gait decision.
    public sealed class HorseFlightEvidence
    {
        [Serializable] public sealed class Window
        {
            public int cycleIndex,physicalSteps;
            public float startTime,endTime,startS,endS,supportBeforeTime=-1f,supportAfterTime=-1f;
            public bool qualified;
        }
        readonly List<Window> windows=new List<Window>();
        Window airborne,pending;
        float lastSupportTime=-1f,lastEndTime=-1f;
        float lastQualifiedSupportTime=-1f;
        int cycleIndex,qualifiedInCycle,consecutive;
        public int MaximumConsecutiveCycles {get;private set;}
        public int ConsecutiveCycles=>consecutive;
        public bool QualifiedInCurrentCycle=>qualifiedInCycle>0;
        public int LongestAirborneSteps {get;private set;}
        public Window[] Windows=>windows.ToArray();

        public void Step(float endTime,float dt,float routeS,bool fourHoovesClear,
            bool torsoClear,bool uprightAndAdvancing,bool hoofLoaded)
        {
            if(!float.IsFinite(endTime)||!float.IsFinite(dt)||dt<=0f||dt>.1f||lastEndTime>=endTime)
                throw new ArgumentException("Flight evidence requires a finite physical step");
            bool flight=fourHoovesClear&&torsoClear&&uprightAndAdvancing;
            // A stale impulse value cannot stand in for actual hoof-ground contact.
            bool supported=hoofLoaded&&!fourHoovesClear;
            if(flight)
            {
                if(airborne==null)airborne=new Window{cycleIndex=cycleIndex,startTime=lastEndTime>=0f?lastEndTime:endTime-dt,
                    startS=routeS,supportBeforeTime=lastSupportTime};
                airborne.physicalSteps++;airborne.endTime=endTime;airborne.endS=routeS;
                LongestAirborneSteps=Math.Max(LongestAirborneSteps,airborne.physicalSteps);
            }
            else if(airborne!=null)
            {
                pending=airborne;windows.Add(pending);airborne=null;
            }
            if(supported)
            {
                lastSupportTime=endTime;
                if(pending!=null)
                {
                    pending.supportAfterTime=endTime;
                    pending.qualified=pending.physicalSteps>=2&&pending.supportBeforeTime>=0f&&
                        pending.supportBeforeTime<=pending.startTime&&pending.supportAfterTime>=pending.endTime;
                    if(pending.qualified)
                    {
                        lastQualifiedSupportTime=endTime;
                        if(pending.cycleIndex==cycleIndex)qualifiedInCycle++;
                    }
                    pending=null;
                }
            }
            lastEndTime=endTime;
        }
        public void CloseCycle(bool correctSameLeadGallop)
        {
            consecutive=correctSameLeadGallop&&qualifiedInCycle>0?consecutive+1:0;
            MaximumConsecutiveCycles=Math.Max(MaximumConsecutiveCycles,consecutive);
            qualifiedInCycle=0;cycleIndex++;
        }

        public void Interrupt()
        {
            airborne=pending=null;
            lastSupportTime=-1f;
            lastQualifiedSupportTime=-1f;
            consecutive=qualifiedInCycle=0;
        }

        public float RecentQualifiedSupport(float time)
        {
            if(lastQualifiedSupportTime<0f||time<lastQualifiedSupportTime)return 0f;
            return Math.Max(0f,1f-2f*(time-lastQualifiedSupportTime));
        }
    }
}
