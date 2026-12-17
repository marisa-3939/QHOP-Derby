using UnityEngine;

namespace QHop.Sky
{
    // Lagoon Mail Dash. All stems share sample zero, 64 bars at 150 BPM.
    // The race owns the GameObject, including on restart and relay hand-off.
    internal sealed class SkyRaceMusic
    {
        const int Frames = 4915200;
        const float Beat = .4f;
        const float Gain = .30f;
        const float Enter = 5.35f, Leave = 4.55f;
        static readonly string[] Names = { "base", "drive", "meadow", "autumn", "winter", "bamboo", "shrine", "osaka" };
        readonly AudioSource[] voices = new AudioSource[Names.Length];
        readonly float[] colour = new float[Names.Length];
        readonly bool trace = HorseExperimentSettings.Text("sky-music-log")=="1";
        double start, previous;
        int beat = -1, scene = -1;
        float speed, drive, level;
        bool intense, stopped;

        public static SkyRaceMusic Load(Transform parent)
        {
            var clips = new AudioClip[Names.Length];
            for (int i=0; i<clips.Length; i++)
            {
                var clip = Resources.Load<AudioClip>("SkyRaceMusic/"+Names[i]);
                if (!clip || clip.frequency!=48000 || clip.samples!=Frames || !clip.LoadAudioData())
                {
                    Debug.LogWarning($"SKY_MUSIC unavailable: {Names[i]} samples={(clip ? clip.samples : 0)}");
                    return null;
                }
                clips[i] = clip;
            }
            return new SkyRaceMusic(parent,clips);
        }

        SkyRaceMusic(Transform parent,AudioClip[] clips)
        {
            var root = new GameObject("Lagoon Mail Dash");
            root.transform.SetParent(parent,false);
            for (int i=0; i<clips.Length; i++)
            {
                var source = root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0;
                source.dopplerLevel = 0;
                source.priority = 32;
                source.volume = 0;
                source.clip = clips[i];
                voices[i] = source;
            }
        }

        public void Play()
        {
            previous = start = AudioSettings.dspTime + .2;
            foreach (var voice in voices) voice.PlayScheduled(start);
            if (trace) Debug.Log($"SKY_MUSIC scheduled {voices.Length}x{Frames} dsp={start:F3}");
        }

        // Use unscaled audio time even in 2x broadcast mode. Listener pause
        // freezes this clock and every scheduled stem together.
        public void Update(HorseRaceSession race,SkyLayout layout,float station,bool settled)
        {
            double now = AudioSettings.dspTime;
            if (stopped || now<start) return;
            float dt = Mathf.Min(.25f,(float)(now-previous));
            previous = now;
            level = Mathf.MoveTowards(level,settled?0:1,dt/(settled?1.6f:.12f));
            if (settled && level<=0)
            {
                foreach (var voice in voices) voice.Stop();
                stopped = true;
                return;
            }

            int count=0;
            float total=0;
            for (int i=0; i<race.Results.Count; i++)
            {
                var r=race.Results[i];
                if (r.finished || r.dnf) continue;
                total+=Mathf.Clamp(r.routeSpeed,0,10);
                count++;
            }
            speed=Mathf.Lerp(speed,total/Mathf.Max(1,count),1-Mathf.Exp(-dt/.85f));
            int current=(int)((now-start)/Beat);
            var theme=layout.Theme(station,out var from,out float mix);
            int a=2+(int)from.season, b=2+(int)theme.season;
            if (current!=beat)
            {
                bool next=intense ? speed>Leave : speed>=Enter;
                if (trace && (beat<0 || next!=intense || scene!=b || current/16!=beat/16))
                    Debug.Log($"SKY_MUSIC beat={current} v={speed:F2} intense={next} scene={Names[b]} pos={voices[0].timeSamples}/{voices[1].timeSamples}/{voices[b].timeSamples} playing={voices[0].isPlaying}");
                intense=next;
                beat=current;
                scene=b;
            }
            drive=Mathf.MoveTowards(drive,intense?1:0,dt/(intense?2*Beat:4*Beat));
            float volume=level*Gain;
            voices[0].volume=volume*(1-.08f*drive);
            voices[1].volume=volume*drive;
            for (int i=2; i<voices.Length; i++)
            {
                // Smooth hard camera cuts as well as the layout's own terrain blend.
                float target=(i==a?1-mix:0)+(i==b?mix:0);
                colour[i]=Mathf.Lerp(colour[i],target,1-Mathf.Exp(-dt/.3f));
                voices[i].volume=volume*colour[i];
            }
        }
    }
}
