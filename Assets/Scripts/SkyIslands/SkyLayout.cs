using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace QHop.Sky
{
    public sealed class SkyLayout
    {
        public const int MinimumMetres=1000, MaximumMetres=1600;
        public const int OpeningMin=38, OpeningMax=47;
        // The derby scoreboard has its own distance scale. All geometry, physics,
        // audio, projections and gate checks stay in the same Unity coordinates.
        public readonly float MetresPerUnit=1f;
        internal readonly bool Physical400;
        public float CourseMetres=>route.Length*MetresPerUnit;
        public struct Zone { public SkyBiome theme; public float start,end; }
        // The landmark can drift five percent either way from mid-section.
        // Keep the projected approach to its entrance clear of tall scenery.
        internal bool InLandmarkView(float station,float margin){
            foreach(var z in zones){
                if(!z.theme.Cultural || station<z.start || station>z.end)continue;
                float sway=(z.end-z.start)*.05f;
                return Mathf.Abs(station-(z.start+z.end)*.5f)<sway+margin;
            }
            return false;
        }
        public readonly List<Zone> zones=new List<Zone>();
        public readonly HorseRoute route;
        public SkyLayout(int roadSeed,int scenerySeed,SkyBiome[] themes,float orderedSectionMetres=0, IList<SkyBiome> priority=null, float targetLength=0, bool physical400=false)
        {
            var random=new Random(roadSeed);
            bool mixed=orderedSectionMetres==0 && Array.Exists(themes,t=>t.Cultural);
            if(mixed && targetLength==0){
                int metres=random.Next(MinimumMetres,MaximumMetres+1);
                float lengthUnits=Mathf.Lerp(302,352,Mathf.InverseLerp(MinimumMetres,MaximumMetres,metres));
                // Preserve the generator's RNG sequence in both race formats.
                Physical400=physical400;
                if(Physical400) lengthUnits=400f;
                int sign=random.Next(2)==0?-1:1;
                // Ease two bends over most of the short course. Keep their radii
                // wider than the camera boom, even at the widest zoom.
                var points=new Vector3[97];
                float angle=sign*Mathf.Lerp(16,24,(float)random.NextDouble());
                float split=Mathf.Lerp(.44f,.56f,(float)random.NextDouble());
                for(int i=1;i<points.Length;i++){
                    float t=(i-.5f)/(points.Length-1);
                    float u=t<split?t/split:(1-t)/(1-split);
                    float yaw=Mathf.SmoothStep(0,angle,Mathf.InverseLerp(.12f,.96f,u));
                    points[i]=points[i-1]+Quaternion.Euler(0,yaw,0)*Vector3.forward*(lengthUnits/(points.Length-1));
                }
                route=new HorseRoute(new HorseRouteDefinition{name="SkyCourse",points=points,width=24});
                MetresPerUnit=Physical400?1f:metres/route.Length;
                BuildMixed(themes,priority,new Random(scenerySeed));
                return;
            }
            float length=orderedSectionMetres>0?orderedSectionMetres*themes.Length:random.Next(1000,2001);
            if(length<1000 || length>2000)throw new ArgumentOutOfRangeException(nameof(orderedSectionMetres),"Ordered courses must total 1000 to 2000 metres.");
            HorseRoute candidate=null;
            for(int attempt=0;attempt<64;attempt++)
            {
                int count=Mathf.Clamp(Mathf.RoundToInt(length/160)+random.Next(-2,3),4,12);
                int[] turns=new int[count];
                int yaw=0;
                for(int i=0;i<count;i++)
                {
                    int angle=20+10*random.Next(3);
                    int sign=random.Next(2)==0?-1:1;
                    if(Math.Abs(yaw+angle*sign)>80) sign=-Math.Sign(yaw);
                    yaw+=angle*sign; turns[i]=angle*sign;
                }
                try { candidate=HorseGentleRoute.BuildToLength("SkyCourse",turns,length); }
                catch(ArgumentException) {continue;}
                if(Clear(candidate)) break;
                candidate=null;
            }
            if(candidate==null) throw new InvalidOperationException("Unable to fit island corridor");
            var definition=candidate.Definition;
            definition.width=24;
            if(mixed){
                float target=targetLength;
                if(!float.IsFinite(target)||target<MinimumMetres||target>6000)throw new ArgumentOutOfRangeException(nameof(targetLength));
                float scale=target/candidate.Length;
                for(int i=0;i<definition.points.Length;i++)definition.points[i]*=scale;
                route=new HorseRoute(definition,6001f); // allow sub-metre spline resampling error at the limit
                BuildMixed(themes,priority,new Random(scenerySeed));
                return;
            }
            if(orderedSectionMetres>0){
                route=new HorseRoute(definition);
                for(int i=0;i<themes.Length;i++){
                    float end=i==themes.Length-1?route.Length:(i+1)*orderedSectionMetres;
                    Add(themes[i],i*orderedSectionMetres,end);
                }
                return;
            }
            if(themes.Length==1){
                route=new HorseRoute(definition);
                Add(themes[0],0,route.Length);
                return;
            }
            // A complete three-season tour retains the meadow at both gates. Plan
            // whole districts before sizing the centreline, so the last is never cut short.
            var autumn=Array.Find(themes,t=>t.season==SkyBiome.Climate.Autumn);
            var winter=Array.Find(themes,t=>t.Frozen);
            var meadow=Array.Find(themes,t=>!t.Seasonal) ?? themes[0].openingMeadow;
            if(!meadow || meadow.Seasonal)throw new ArgumentException("A temperate opening biome is required");
            if(themes.Length==3 && meadow.kingdom && autumn && winter && autumn.weight>0 && winter.weight>0){
                var districts=new[]{meadow,autumn,winter,meadow};
                var spans=new float[4];float total=0;
                for(int i=0;i<spans.Length;i++){
                    var range=districts[i].distance;
                    float left=2998-total;
                    for(int j=i+1;j<spans.Length;j++)left-=districts[j].distance.x;
                    if(left<range.x)throw new ArgumentException("Season intervals exceed the route length limit");
                    spans[i]=Mathf.Lerp(range.x,Mathf.Min(range.y,left),(float)random.NextDouble());
                    total+=spans[i];
                }
                float scale=total/candidate.Length;
                for(int i=0;i<definition.points.Length;i++)definition.points[i]*=scale;
                route=new HorseRoute(definition);
                if(new Random(scenerySeed).NextDouble()>=autumn.weight/(autumn.weight+winter.weight)){
                    (districts[1],districts[2])=(districts[2],districts[1]);
                    (spans[1],spans[2])=(spans[2],spans[1]);
                }
                float start=0;
                for(int i=0;i<districts.Length;i++){
                    float end=i==districts.Length-1?route.Length:start+spans[i];
                    Add(districts[i],start,end);start=end;
                }
                return;
            }
            route=new HorseRoute(definition);
            random=new Random(scenerySeed);
            float s=100;
            Add(meadow,0,s);
            var seen=new HashSet<SkyBiome>{meadow};
            SkyBiome previous=meadow;
            float limit=route.Length-100;
            while(s<limit)
            {
                double total=0;
                foreach(var theme in themes) total+=Weight(theme,previous,seen);
                if(total<=0) throw new ArgumentException("At least one biome needs a positive weight");
                double draw=random.NextDouble()*total;
                SkyBiome pick=themes[0];
                foreach(var theme in themes)
                {
                    draw-=Weight(theme,previous,seen);
                    if(draw<0){pick=theme;break;}
                }
                float end=Mathf.Min(limit,s+Mathf.Max(1,Mathf.Lerp(pick.distance.x,pick.distance.y,(float)random.NextDouble())));
                Add(pick,s,end); previous=pick;seen.Add(pick);s=end;
            }
            Add(themes[0],limit,route.Length);
        }
        void BuildMixed(SkyBiome[] themes,IList<SkyBiome> priority,Random rng){
            var meadow=Array.Find(themes,t=>!t.Seasonal);
            if(!meadow)throw new ArgumentException("Missing opening meadow");
            bool ranked=priority!=null && priority.Count>0;
            var choices=new List<SkyBiome>();
            foreach(var theme in ranked?priority:(IList<SkyBiome>)themes)
                if(theme && theme.Seasonal && Array.IndexOf(themes,theme)>=0 && !choices.Contains(theme))choices.Add(theme);
            if(choices.Count==0)throw new ArgumentException("Missing middle themes");
            int count=Math.Min(rng.Next(1,4),choices.Count);
            if(ranked)choices.RemoveRange(count,choices.Count-count);
            for(int i=0;i<count;i++){
                int j=rng.Next(i,choices.Count);
                (choices[i],choices[j])=(choices[j],choices[i]);
            }
            float start=rng.Next(OpeningMin,OpeningMax+1),finish=route.Length-rng.Next(OpeningMin,OpeningMax+1);
            Add(meadow,0,start);
            for(int i=0;i<count;i++){
                int left=count-i;
                float end=left==1?finish:start+(finish-start)/left*Mathf.Lerp(.88f,1.12f,(float)rng.NextDouble());
                Add(choices[i],start,end);start=end;
            }
            Add(meadow,finish,route.Length);
        }

        static double Weight(SkyBiome t,SkyBiome previous,HashSet<SkyBiome> seen) =>
            Math.Max(0,t.weight)*(t==previous?.03:1)*(seen.Contains(t)?.65:1);
        void Add(SkyBiome t,float start,float end)=>zones.Add(new Zone{theme=t,start=start,end=end});
        static bool Clear(HorseRoute r)
        {
            // Each island shoulder stays within 22 m of the centreline.
            var samples=new List<Vector3>();
            for(float s=0;s<=r.Length+4;s+=4)
            {
                var p=r.Sample(Mathf.Min(s,r.Length)).position;
                for(int j=0;j<samples.Count-15;j++)
                    if((samples[j]-p).sqrMagnitude<48*48)return false;
                samples.Add(p);
            }
            return true;
        }
        public SkyBiome Theme(float s,out SkyBiome from,out float blend)
        {
            int i=0;while(i<zones.Count-1 && s>=zones[i].end)i++;
            var z=zones[i];from=i==0?z.theme:zones[i-1].theme;
            float ramp=Mathf.Min(z.theme.transition/Mathf.Sqrt(MetresPerUnit),(z.end-z.start)*.3f);
            blend=ramp>0?Mathf.SmoothStep(0,1,(s-z.start)/ramp):1;
            return z.theme;
        }
    }
}
