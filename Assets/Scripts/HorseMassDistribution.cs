using System;
using UnityEngine;

namespace QHop
{
    public static class HorseMassDistribution
    {
        public const string Contract="mass-profile-v1:total-preserved;legacy=.60,.08,.04,4x.07;light-legs=.74,.08,.04,4x.035;within-leg=.4,.25,.2,.15";
        public static bool IsProfile(string value)=>value=="legacy"||value=="light-legs";
        public static string Selected
        {
            get
            {
                string explicitValue=HorseExperimentSettings.Text("mass-profile");
                if(explicitValue!="")
                {
                    if(!IsProfile(explicitValue))throw new ArgumentException("Unknown mass profile");
                    return explicitValue;
                }
                return "legacy";
            }
        }
        public static float LegFraction(string profile)=>profile=="light-legs"?.035f:.07f;
        public static float TorsoFraction(string profile)=>profile=="light-legs"?.74f:.60f;
    }
}
