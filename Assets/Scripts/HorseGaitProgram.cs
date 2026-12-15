using System;
using System.Collections.Generic;
using UnityEngine;

namespace QHop
{
    // The program owns commands only. Joint reference and physics retain all motion authority.
    public sealed class HorseGaitProgram
    {
        [Serializable] public sealed class Transition
        {
            public int index,task;
            public string gait,lead;
            public float at,actualS,time,speed,phase;
            public float[] loads;
            public bool[] contacts;
        }
        [Serializable] public sealed class State
        {
            public string contract=HorseGaitPlan.Contract;
            public string plan;
            public int index;
            public Transition[] transitions;
        }
        readonly HorseGaitPlan plan;
        readonly List<Transition> transitions=new List<Transition>();
        public int Index {get;private set;}=-1;
        public bool RacingSprint=>plan.RacingSprint;
        public HorseGaitCommand Current=>plan.steps[Mathf.Max(0,Index)];
        public HorseGaitCommand Previous=>plan.steps[Mathf.Max(0,Index-1)];
        public float RequestTime=>transitions.Count==0?0f:transitions[transitions.Count-1].time;
        public Transition[] Transitions=>transitions.ToArray();
        public HorseGaitPlan Plan=>plan.Copy();

        public HorseGaitProgram(HorseGaitPlan source){plan=source.Copy();}

        public void Apply(HorseActor horse,float s)
        {
            int next=Index;
            float clock=plan.version==2?horse.Gait.Clock:s;
            while(next+1<plan.steps.Length&&clock>=plan.steps[next+1].at)next++;
            if(next==Index)return;
            bool initial=Index<0;
            horse.Gait.FinishPending(true);
            for(int step=Index+1;step<=next;step++)
            {
                var command=plan.steps[step];
                var transition=new Transition{index=step,task=command.Task,gait=command.gait,lead=command.lead,
                    at=command.at,actualS=s,time=horse.Gait.Clock,speed=command.speed,phase=horse.Locomotion.Phase};
                if(horse.UnifiedGait!=null)
                {
                    int hoof=command.lead=="right"?1:0;
                    float landed=horse.Gait.ValidLandingTime(hoof);
                    float age=horse.Gait.Clock-landed;
                    transition.phase=landed<0f||age>1.5f*horse.Gait.Period?-1f:Mathf.Repeat(age/horse.Gait.Period,1f);
                    transition.loads=(float[])horse.Contacts.Load.Clone();
                    transition.contacts=(bool[])horse.HoofContact.Clone();
                }
                transitions.Add(transition);
            }
            Index=next;
            horse.GaitTask=Current.Task;horse.Locomotion.Task=Current.Task;
            horse.Locomotion.CommandSpeed=Current.speed;horse.Locomotion.RightLead=Current.lead=="right";
            if(initial)horse.Locomotion.DesiredSpeed=Current.speed;
        }
        public State Capture()=>new State{plan=JsonUtility.ToJson(plan),index=Index,transitions=Transitions};
        public void Restore(HorseActor horse,State state)
        {
            if(state==null||state.contract!=HorseGaitPlan.Contract||state.plan!=JsonUtility.ToJson(plan)||state.index< -1||state.index>=plan.steps.Length||
                state.transitions==null||state.transitions.Length!=state.index+1)
                throw new ArgumentException("Gait program state mismatch");
            Index=state.index;transitions.Clear();
            foreach(var row in state.transitions)
                transitions.Add(JsonUtility.FromJson<Transition>(JsonUtility.ToJson(row)));
            if(Index>=0)
            {
                horse.GaitTask=Current.Task;horse.Locomotion.Task=Current.Task;
                horse.Locomotion.CommandSpeed=Current.speed;horse.Locomotion.RightLead=Current.lead=="right";
            }
        }
    }
}
