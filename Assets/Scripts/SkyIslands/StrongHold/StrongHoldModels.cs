using System;
using System.IO;
using Unity.InferenceEngine;
using UnityEngine;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        const string StrongHoldId = "cbd33a8fa42f1c489da584927d6410e65501608c929c9b357d5504a8b8d8654b";
        const string StrongHoldRig = "light-legs";
        // Field names match the JSON exported with the selected controller.
        [Serializable]
        sealed class StrongHoldManifest
        {
            public string controller, checkpoint, mass;
            public float[] weights;
            public Options speed, line;
            public FormalOptions options;
        }

        [Serializable]
        sealed class Options
        {
            public bool native, forget;
            public float gateLow, post, hz0, hz1, slowGate, nearTime, velocityHz, safetyHz;
            public float[] u, step, mix;
            public BalanceSettings balance;
            public PilotSettings pilot;
            public Rejoin rejoin;
            public ImpulseOptions impulse;
            public Departure departure;
            public ReturnFromEdge rim;
            public Crossing crest;
            public SprintTiming sustained, lineTiming;
        }

        [Serializable]
        sealed class FormalOptions
        {
            public bool pilot, inside, observeRise, resetGate, backFromBlock, breakTie;
            public float guide, skew, anticipate;
            public float[] watch;
            public float yawLimit, yawLead, yawAim, watchLimit, watchSpan, watchOff, watchFull, watchKnee;
            public float edgeAngle, edgeAt;
            public float watchSteer, watchCut, watchSharp, watchEase, watchVel, watchRamp, watchRelease;
            public float watchPower, watchLoad, watchSplit, watchToe;
            public RailResponse rail;
            public bool trail, extended, repeatFall, reserve;
            public Maintain maintain;
            public float launchAt;
            public RiseDrive rise;
            public Chase chase;
            public Acceleration burst;
        }

        // Numbering is stable across restarts. Interleave the two families across the track.
        static readonly int[] StartOrder =
        {
            0,
            3,
            5,
            6,
            7,
            4,
            2,
            1
        };
        static float StartingLane(int id) => (StartOrder[id] - 3.5f) * 2.7f;
        static bool SpeedPriority(int id) => id < HorseCount / 2;
        static string Family(int id) => SpeedPriority(id) ? "Speed" : "Line";
        readonly Options[] entrants = new Options[HorseCount];
        readonly StrongHoldRunner[] dual = new StrongHoldRunner[HorseCount];
        FormalOptions setup;
        float[] weights;
        int launchTick;
        static TextAsset StrongHoldAsset(string name)
        {
            var asset = Resources.Load<TextAsset>("SkyStrongHold/" + name);
            if (!asset)
                throw new InvalidDataException("Missing strongHold asset: " + name);
            return asset;
        }

        SkyRacePolicy LoadStrongHold(out float[] speedClock, out float[] lineClock)
        {
            var preset = JsonUtility.FromJson<StrongHoldManifest>(StrongHoldAsset("StrongHold").text);
            var data = JsonUtility.FromJson<StrongHoldData>(StrongHoldAsset("DualData").text);
            if (preset?.controller != "strongHold" || preset.checkpoint != StrongHoldId || preset.mass != StrongHoldRig || preset.weights?.Length != 18 ||
                preset.speed == null || preset.line == null ||
                preset.options == null || data?.plan?.Length != 26422 || data.sClock?.Length != 33 || data.lClock?.Length != 33 || data.pulse?.Length != 19328 ||
                !HorseSprintStamina.ValidCadencePath(data.sClock) ||
                !HorseSprintStamina.ValidCadencePath(data.lClock))
                throw new InvalidDataException("Missing or mismatched strongHold race profile.");
            weights = preset.weights;
            setup = preset.options;
            if (setup.watch?.Length != 31 || setup.burst?.gains?.Length != 12 || setup.rise?.taps?.Length != 14)
                throw new InvalidDataException("Invalid strongHold steering or launch weights.");
            launchTick = Mathf.RoundToInt(setup.launchAt * 100);
            PrepareSustain();
            for (int id = 0; id < HorseCount; id++)
            {
                bool speed = SpeedPriority(id);
                var profile = entrants[id] = speed ? preset.speed : preset.line;
                if (!profile.native || profile.impulse?.matrix?.Length != HorseAction.Size * Columns ||
                    profile.step?.Length != 12 || profile.mix?.Length != 9 || profile.u?.Length != 21 ||
                    profile.rim?.matrix?.Length != 112 || profile.balance?.profile?.Length != 90)
                    throw new InvalidDataException("Invalid strongHold motor profile for " + Family(id));
                dual[id] = new StrongHoldRunner(data, speed, profile.mix, speed ? profile.sustained : profile.lineTiming);
            }

            speedClock = data.sClock;
            lineClock = data.lClock;
            using var stream = new MemoryStream(StrongHoldAsset("DualNet").bytes, false);
            var model = ModelLoader.Load(stream);
            Debug.Log($"SKY_POLICY strongHold {StrongHoldId} speed=4 line=4 rig={StrongHoldRig}");
            return new SkyRacePolicy(model, HorseCount, HorseRaceObservation.Size + 2, HorseAction.Size * 2);
        }
    }
}
