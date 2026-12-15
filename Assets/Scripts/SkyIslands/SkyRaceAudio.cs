using System;
using System.Collections.Generic;
using UnityEngine;

namespace QHop.Sky
{
    internal sealed class SkyRaceAudio
    {
        const float AudibleRange = 140f;
        const int HoofVoices = 12;
        internal int Focus { get; set; }
        double nextLead, nextPack, nextHit, nextDazed, duckUntil;
        readonly int[] previous;
        readonly AudioSource[] voices;
        readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        readonly System.Random random = new System.Random(4817);
        readonly Transform listener;
        readonly int[,] airborne;
        readonly bool[,] planted;
        readonly float[,] impactTimes;
        readonly (Vector3 point, float force)[,] impacts;
        internal Action<string, int, float> Observed;

        public SkyRaceAudio(Transform parent, Transform listener, int horses)
        {
            this.listener = listener;
            previous = new int[horses];
            airborne = new int[horses, 4];
            planted = new bool[horses, 4];
            impacts = new (Vector3, float)[horses, horses];
            impactTimes = new float[horses, horses];
            var groups = new Dictionary<string, List<AudioClip>>();
            foreach (var clip in Resources.LoadAll<AudioClip>("SkyRaceAudio"))
            {
                clip.LoadAudioData();
                string key = clip.name.Split('-')[0];
                if (!groups.TryGetValue(key, out var group)) groups[key] = group = new List<AudioClip>();
                group.Add(clip);
            }
            foreach (var group in groups) clips.Add(group.Key, group.Value.ToArray());
            foreach (string key in new[] { "Sand", "Grass", "Snow", "Impact", "Dazed" })
                if (!clips.ContainsKey(key)) throw new InvalidOperationException("Missing Sky Derby audio: " + key);
            voices = new AudioSource[HoofVoices + 8];
            for (int i = 0; i < voices.Length; i++)
            {
                var voice = new GameObject("Race audio voice").AddComponent<AudioSource>();
                voice.transform.SetParent(parent, false);
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.dopplerLevel = 0f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.priority = i < HoofVoices ? 128 : 48;
                voice.minDistance = 32f;
                voice.maxDistance = AudibleRange;
                voices[i] = voice;
            }
        }

        void Play(string key, Vector3 point, float gain, float pitch, int horse = -1)
        {
            if ((listener.position - point).sqrMagnitude > AudibleRange*AudibleRange) return;
            bool cue = horse < 0;
            AudioSource voice = null;
            int first = cue ? HoofVoices : 0;
            int last = cue ? voices.Length : HoofVoices;
            for (int i = first; i < last; i++)
                if (!voices[i].isPlaying) { voice = voices[i]; break; }
            if (!voice) return;
            if (!clips.TryGetValue(key, out var variants)) variants = clips["Sand"];
            voice.transform.position = point;
            voice.pitch = pitch;
            voice.volume = gain;
            int index = random.Next(variants.Length);
            if (!cue && variants.Length > 1)
            {
                if (previous[horse] == index + 1)
                    index = (index + random.Next(1, variants.Length)) % variants.Length;
                previous[horse] = index + 1;
            }
            voice.clip = variants[index];
            voice.Play();
        }

        public void Hooves(HorseActor horse, float courseStart)
        {
            int id = horse.Id;
            for (int leg = 0; leg < 4; leg++)
            {
                if (!horse.IsPolicyActive || !horse.HoofContact[leg])
                {
                    if (++airborne[id, leg] >= 3) planted[id, leg] = false;
                    continue;
                }
                airborne[id, leg] = 0;
                float load = horse.Contacts.Load[leg];
                if (planted[id, leg] || load < .055f) continue;
                planted[id, leg] = true;
                var point = horse.Contacts.Point[leg];
                var surface = horse.HoofSurfaces[leg];
                if (!surface) continue;
                string key = surface.ResolveHoofSound(point, courseStart+horse.RouteS);
                float speed = Vector3.ProjectOnPlane(horse.Torso.linearVelocity, Vector3.up).magnitude;
                float weight = Mathf.Clamp01(.58f * Mathf.Sqrt(Mathf.Clamp01(load)) + speed*.096f);
                Observed?.Invoke(key, id, weight);
                // Several physics steps may land in one mixer buffer, especially at 2x.
                // Keep a separate pulse for the camera subject and the surrounding pack.
                bool lead = id == Focus;
                double now = AudioSettings.dspTime;
                if (now < (lead ? nextLead : nextPack)) continue;
                if ((listener.position - point).sqrMagnitude > AudibleRange*AudibleRange) continue;
                if (lead) nextLead = now + .045;
                else nextPack = now + .034;
                float gain = Mathf.Lerp(.14f, .54f, weight) * (lead ? 1f : .34f);
                if (now < duckUntil) gain *= .48f;
                float pitch = (leg < 2 ? 1.025f : .93f) + .012f * (id - 3.5f);
                Play(key, point, gain, pitch + (float)random.NextDouble()*.07f-.035f, id);
            }
        }

        public void Impact(HorseActor a, HorseActor b, Vector3 point, float impulse)
        {
            int first = Mathf.Min(a.Id,b.Id);
            int last = Mathf.Max(a.Id,b.Id);
            float force = impulse / Mathf.Min(a.Config.massKg,b.Config.massKg);
            if (force > impacts[first,last].force) impacts[first,last] = (point, force);
        }

        public void PlayImpacts(float elapsed)
        {
            for (int a = 0; a < impacts.GetLength(0); a++)
                for (int b = a+1; b < impacts.GetLength(1); b++)
                {
                    var hit = impacts[a,b];
                    impacts[a,b] = default;
                    if (hit.force < .075f || (impactTimes[a,b] > 0f && elapsed-impactTimes[a,b] < .23f)) continue;
                    impactTimes[a,b] = elapsed;
                    float strength = Mathf.Sqrt(Mathf.InverseLerp(.075f, .48f, hit.force));
                    Observed?.Invoke("Impact", a, strength);
                    Observed?.Invoke("Contact", b, strength);
                    double now = AudioSettings.dspTime;
                    if (now < nextHit || (listener.position-hit.point).sqrMagnitude > AudibleRange*AudibleRange) continue;
                    nextHit = now + .09;
                    duckUntil = Math.Max(duckUntil, now + .15);
                    Play("Impact", hit.point, Mathf.Lerp(.54f,.86f,strength), Mathf.Lerp(1.10f,.84f,strength));
                }
        }

        public void Dazed(int id, Vector3 point)
        {
            Observed?.Invoke("Dazed", id, 1f);
            double now = AudioSettings.dspTime;
            if (now < nextDazed || (listener.position-point).sqrMagnitude > AudibleRange*AudibleRange) return;
            nextDazed = now + .42;
            duckUntil = now + .32;
            Play("Dazed", point, .66f, 1f);
        }
    }
}
