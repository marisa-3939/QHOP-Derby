using System;
using System.IO;
using UnityEngine;
namespace QHop
{
    [Serializable] public sealed class HorseGaitCommand
    {
        public float at;
        public string gait="trot",lead="left";
        public float speed=1.2f;
        public int Task=>gait=="walk"?-2:gait=="trot"?0:gait=="canter"?1:2;
    }
    [Serializable] public sealed class HorseGaitPlan
    {
        public const string Contract="gait-command-v2:per-horse;ordered-arc-metres;explicit-gait-speed-lead;initial-command-state;no-root-force;continuous-driver-state";
        public const string RacingSprintContract="racing-sprint-v1:metres-per-second;single-gallop;speed-scale-15;physical-evidence";
        public const int RacingSprintVersion=3;
        public int version=1;
        public HorseGaitCommand[] steps;
        public bool RacingSprint=>version==RacingSprintVersion;

        public void Validate()
        {
            if((version!=1&&version!=2&&!RacingSprint)||steps==null||steps.Length==0||steps[0]==null||steps[0].at!=0f)
                throw new ArgumentException("Gait plan must start at zero");
            if(RacingSprint&&(steps.Length!=1||steps[0].gait!="gallop"))
                throw new ArgumentException("Racing sprint requires a single gallop command");
            float previous=-1f;
            foreach(var step in steps)
            {
                if(step==null||!float.IsFinite(step.at)||step.at<=previous||
                    !float.IsFinite(step.speed)||step.speed<(RacingSprint?4f:float.Epsilon)||step.speed>(RacingSprint?16f:6f)||
                    (step.gait!="walk"&&step.gait!="trot"&&step.gait!="canter"&&step.gait!="gallop")||
                    (step.lead!="left"&&step.lead!="right"))
                    throw new ArgumentException("Invalid ordered gait command");
                previous=step.at;
            }
        }
        public HorseGaitPlan Copy()
        {
            var result=JsonUtility.FromJson<HorseGaitPlan>(JsonUtility.ToJson(this));
            result.Validate();return result;
        }
        public const string TrainingLeadContract="training-leads-v2:explicit-single-high-gait;area-block4-checkerboard;per-horse-copy;reset-stable;eval-preview-game-fixed";
        public HorseGaitPlan ForTrainingArea(bool balanced,int area,int horse)
        {
            if(!balanced)return this;
            Validate();
            if(steps.Length!=1||steps[0].Task<1)
                throw new ArgumentException("Balanced training leads require one explicit canter or gallop command");
            var result=Copy();
            result.steps[0].lead=(((long)(area/4)+area%4+horse)&1L)==0?"left":"right";
            return result;
        }
        public float ExpectedSeconds(float distance)
        {
            if(version==2)
                return Mathf.Max(steps[steps.Length-1].at+10f,distance/steps[0].speed+10f);
            float seconds=10f+5f*(steps.Length-1);
            for(int i=0;i<steps.Length;i++)
            {
                float end=i+1<steps.Length?Mathf.Min(distance,steps[i+1].at):distance;
                seconds+=Mathf.Max(0f,end-steps[i].at)/steps[i].speed;
            }
            return seconds;
        }
        public static HorseGaitPlan FromSettings()
        {
            string path=HorseExperimentSettings.Text("gait-plan");
            string gait=HorseExperimentSettings.Text("gait","auto");
            if(path!=""&&gait!="auto")throw new ArgumentException("Choose a gait plan or a single gait");
            if(path!="")
            {
                var plan=JsonUtility.FromJson<HorseGaitPlan>(File.ReadAllText(path));
                plan.Validate();return plan;
            }
            if(gait=="auto")return null;
            float speed=gait=="walk"?HorseGaitCommands.Config.walk:gait=="trot"?HorseGaitCommands.Config.trot[0]:
                gait=="canter"?HorseGaitCommands.Config.canter:HorseGaitCommands.Config.gallop;
            string value=HorseExperimentSettings.Text("speed");
            if(value!=""&&!float.TryParse(value,System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out speed))throw new ArgumentException("Invalid gait speed");
            var single=new HorseGaitPlan{steps=new[]{new HorseGaitCommand{gait=gait,speed=speed,
                lead=HorseExperimentSettings.Text("lead","left")}}};
            single.Validate();return single;
        }
    }
    [Serializable] public sealed class HorseGaitCommandConfig
    {
        public int version=2;
        public float walk=.7f,turn=1.2f,canter=3f,gallop=4f;
        public float[] trot={1.2f,1.6f,2f};
        public float speedTolerance=.2f,angleFilterSeconds=.04f,strengthFilterSeconds=.1f;
    }
    public static class HorseGaitCommands
    {
        public static float BoundedSetting(string key,float fallback,float minimum,float maximum)
        {
            string text=HorseExperimentSettings.Text(key,fallback.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if(!float.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float value)||!float.IsFinite(value)||value<minimum||value>maximum)
                throw new ArgumentException("Invalid gait setting: "+key);
            return value;
        }
        static HorseGaitCommandConfig config;
        public static HorseGaitCommandConfig Config
        {
            get
            {
                if(config==null)
                {
                    var asset=Resources.Load<TextAsset>("QHopGaitCommands");
                    if(asset==null)throw new InvalidOperationException("Shared gait command configuration missing");
                    config=JsonUtility.FromJson<HorseGaitCommandConfig>(asset.text);
                    if(config.version!=2||config.trot==null||config.trot.Length!=3||!float.IsFinite(config.turn)||config.turn<=0)
                        throw new InvalidOperationException("Gait command contract mismatch");
                }
                return config;
            }
        }
        public static float Speed(int stage,int task)
        {
            float selected=stage==1?Config.walk:stage==2?Config.trot[Mathf.Clamp(task,0,2)]:stage==3?Config.turn:Config.canter;
            string text=HorseExperimentSettings.Text("speed");
            if(text!="")
            {
                if(!float.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out selected)||!float.IsFinite(selected)||selected<=0f||selected>6f)throw new ArgumentException("Speed must be positive and <=6m/s");
            }
            return selected;
        }
    }
}
