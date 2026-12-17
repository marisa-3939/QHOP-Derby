using System;
using UnityEngine;

namespace QHop
{
    // Race gates belong to the physical track. Their distances along the
    // assigned line can vary even though the track gates are 5 m apart.
    public sealed class HorseOrderedGateReward
    {
        public const string Contract = "ordered-gate-reward-v1:5m-physical;4-gates;line-arc-time;first-forward-distance";
        const float TargetSpeed = 3f;
        const float PreviousSpeedRewardPerSecond = 1f;
        float gateStart, sectionStart, high, lastS, lastLateral, absoluteIntegral;
        float streak;
        int badRuns, sectionGates;
        double sectionClock;

        public double Clock { get; private set; }
        public float TimingDelta { get; private set; }
        public float TrackingDelta { get; private set; }
        public float TotalTiming { get; private set; }
        public float TotalTracking { get; private set; }
        public int Gates { get; private set; }
        public int Sections { get; private set; }

        public HorseOrderedGateReward(float initialLateral) => lastLateral = initialLateral;

        public void BeginStep(float dt)
        {
            TimingDelta = TrackingDelta = 0f;
            Clock += dt;
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        public static float PaceQuality(float relativeError)
        {
            float error = Mathf.Abs(relativeError);
            return error <= .05f ? 1f - Smooth(error / .05f) : -Smooth((error - .10f) / .10f);
        }

        public static float LineQuality(float meanDeviation) => 1f - Smooth(meanDeviation - 1f);

        public void Observe(float station, float lateral, bool eligible)
        {
            if (station > high && station > lastS)
            {
                float start = Mathf.Max(high, lastS);
                float from = Mathf.Lerp(lastLateral, lateral, (start - lastS) / (station - lastS));
                float a = Mathf.Abs(from), b = Mathf.Abs(lateral);
                float average = from * lateral < 0f ? (a * a + b * b) / (2f * (a + b)) : (a + b) * .5f;
                absoluteIntegral += (station - start) * (eligible ? average : Mathf.Max(2.01f, average));
                high = station;
            }
            lastS = station;
            lastLateral = lateral;
        }

        public void Cross(float lineStation, float lateral, float nominalLength, double crossingTime, bool finish)
        {
            if (lineStation <= gateStart)
                throw new InvalidOperationException("Reward gates must advance along the assigned line");
            Observe(lineStation, lateral, true);
            float deviation = absoluteIntegral / (lineStation - gateStart);
            float rate = streak >= 40f ? .20f : streak >= 20f ? .15f : .10f;
            float tracking = rate * LineQuality(deviation) * (nominalLength / 5f);
            TrackingDelta += tracking;
            TotalTracking += tracking;
            if (deviation > 2f)
            {
                if (++badRuns >= 2) streak = 0f;
            }
            else
            {
                badRuns = 0;
                if (deviation < 2f) streak = Mathf.Min(40f, streak + nominalLength);
            }
            gateStart = high = lineStation;
            absoluteIntegral = 0f;
            Gates++;
            if (++sectionGates == 4 || finish)
            {
                float expected = (lineStation - sectionStart) / TargetSpeed;
                float timing = expected * PreviousSpeedRewardPerSecond *
                    PaceQuality((float)((crossingTime - sectionClock) / expected - 1d));
                TimingDelta += timing;
                TotalTiming += timing;
                Sections++;
                sectionGates = 0;
                sectionStart = lineStation;
                sectionClock = crossingTime;
            }
        }
    }

    public static class HorseCourseLine
    {
        public static float[] GateStations(HorseRoute track, HorseRoute line, float? finishStation = null)
        {
            if (track.Definition.closed || line.Definition.closed || track.HalfWidth != line.HalfWidth ||
                Vector3.Distance(track.Sample(0f).position, line.Sample(0f).position) > .01f ||
                Vector3.Distance(track.Sample(track.Length).position, line.Sample(line.Length).position) > .01f)
                throw new ArgumentException("Assigned line must share the physical course endpoints and width");
            float finish = finishStation ?? track.Length;
            if (!float.IsFinite(finish) || finish <= .001f || finish > track.Length)
                throw new ArgumentException("Finish station must be on the physical course", nameof(finishStation));
            int count = Mathf.CeilToInt((finish - .001f) / 5f);
            var stations = new float[count];
            float last = 0f;
            bool sharedFinish = finish == track.Length;
            for (int i = 0; i < (sharedFinish ? count - 1 : count); i++)
            {
                var plane = track.Sample(i == count - 1 ? finish : (i + 1) * 5f);
                float Signed(float s) => Vector3.Dot(line.Sample(s).position - plane.position, plane.tangent);
                float low = last;
                float high = Mathf.Min(line.Length, low + 2f);
                while (high < line.Length && Signed(high) < 0f)
                {
                    low = high;
                    high = Mathf.Min(line.Length, high + 2f);
                }
                if (Signed(high) < 0f || Signed(last) > .01f)
                    throw new ArgumentException("Assigned line misses an ordered physical gate");
                for (int iteration = 0; iteration < 15; iteration++)
                {
                    float mid = (low + high) * .5f;
                    if (Signed(mid) < 0f) low = mid;
                    else high = mid;
                }
                float station = (low + high) * .5f;
                if (station <= last || Mathf.Abs(Vector3.Dot(line.Sample(station).position - plane.position, plane.right)) > track.HalfWidth)
                    throw new ArgumentException("Assigned line crosses a physical gate out of order or outside the corridor");
                stations[i] = last = station;
            }
            if (sharedFinish) stations[count - 1] = line.Length;
            return stations;
        }
    }
}
