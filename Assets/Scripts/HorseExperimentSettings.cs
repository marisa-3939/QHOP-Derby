using System;
using System.IO;
using UnityEngine;
namespace QHop
{
    public static class HorseExperimentSettings
    {
        public static string Text(string key,string fallback="")
        {
            string prefix="--qhop-"+key+"=";
            foreach(var argument in Environment.GetCommandLineArgs())if(argument.StartsWith(prefix,StringComparison.Ordinal))return argument.Substring(prefix.Length);
            return fallback;
        }
        public static float Style
        {
            get {if(!float.TryParse(Text("style","0.6"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float v)||!float.IsFinite(v)||v<0||v>1)throw new ArgumentException("Style must be 0..1");return v;}
        }
        public static string Profile
        {
            get
            {
                string value=Text("control-profile","default");
                if(!HorseGaitController.IsProfile(value))
                    throw new ArgumentException("Unknown control profile: "+value);
                return value;
            }
        }
        public static string RewardProfile
        {
            get {string value=Text("reward-profile","standard");if(value!="standard"&&value!="signal"&&value!="command")throw new ArgumentException("Unknown reward profile");return value;}
        }
        public static string SurfaceProfile
        {
            get
            {
                string value = Text("surface-profile", "upward-only");
                if (value != "legacy" && value != "upward-only")
                    throw new ArgumentException("Unknown route surface profile: " + value);
                return value;
            }
        }
        public static HorseRoute Route(int stage,float distance,int seed)
            => ResolveRoute(Text("route","auto"), stage, distance, seed);

        public static HorseRoute ResolveRoute(string choice,int stage,float distance,int seed)
        {
            if(File.Exists(choice))return new HorseRoute(HorseRouteDefinition.Load(choice));
            if(choice=="auto")choice=stage<3?"straight":stage==3?new[]{"left","right","s"}[Math.Abs(seed%3)]:"random";
            return HorseRoute.Preset(choice,distance,seed);
        }
    }
}
