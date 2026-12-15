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
    }
}
