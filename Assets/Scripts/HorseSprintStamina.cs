using System;

namespace QHop
{
    // Per-horse race state. The race owns the physical fall and recovery sequence.
    public sealed class HorseSprintStamina
    {
        public const double MaxSprintSeconds = 60d;
        public const double FullChargeSeconds = 15d;
        public double Capacity { get; }
        readonly double rechargeSeconds;
        public double RemainingSeconds { get; private set; }
        public bool Sprinting { get; private set; }
        public bool Ready => !Sprinting && RemainingSeconds >= Capacity;

        public HorseSprintStamina() : this(MaxSprintSeconds, FullChargeSeconds) { }

        public HorseSprintStamina(double capacity, double rechargeSeconds)
        {
            if (!(capacity > 0 && capacity <= MaxSprintSeconds))
                throw new ArgumentOutOfRangeException(nameof(capacity));
            if (!(rechargeSeconds > 0 && rechargeSeconds < double.PositiveInfinity))
                throw new ArgumentOutOfRangeException(nameof(rechargeSeconds));
            Capacity = RemainingSeconds = capacity;
            this.rechargeSeconds = rechargeSeconds;
        }

        // Use simulation time from the request, including the initial acceleration.
        public float SprintAge => (float)(Capacity - RemainingSeconds);
        public float ShiftBlend => Smooth(SprintAge / 5f);

        // Triples are seconds since this horse's request, transition duration, target Hz.
        public static bool ValidCadencePath(float[] path)
        {
            if (path == null) return true;
            if (path.Length % 3 != 0) return false;
            float previous = -1f;
            for (int i = 0; i < path.Length; i += 3)
            {
                if (!(path[i] >= 0f && path[i] > previous && path[i] < MaxSprintSeconds &&
                    path[i + 1] > 0f && path[i + 1] < float.PositiveInfinity &&
                    path[i + 2] >= 1.8f && path[i + 2] <= 3.2f)) return false;
                previous = path[i];
            }
            return true;
        }

        public float SprintCadence(bool left, float[] path = null)
        {
            float first = 2.45f + ((left ? 2.746354f : 2.6215897f) - 2.45f) * ShiftBlend;
            if (path == null || path.Length == 0)
                return first + (2.85f - first) * Smooth((SprintAge - 5f) / 6f);
            float cadence = first;
            for (int i = 0; i < path.Length && path[i] <= SprintAge; i += 3)
                cadence += (path[i + 2] - cadence) * Smooth((SprintAge - path[i]) / path[i + 1]);
            return cadence;
        }

        static float Smooth(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }

        public bool TryRequest(bool runningAtCruise)
        {
            if (!runningAtCruise || !Ready)
                return false;
            Sprinting = true;
            return true;
        }

        public void OnFall() => Sprinting = false;

        // Returns true on the exact tick on which control must return to cruise.
        public bool Advance(double simulationSeconds, bool movingAtCruise)
        {
            if (double.IsNaN(simulationSeconds) || double.IsInfinity(simulationSeconds) || simulationSeconds < 0d)
                throw new ArgumentOutOfRangeException(nameof(simulationSeconds));
            if (Sprinting)
            {
                RemainingSeconds = Math.Max(0d, RemainingSeconds - simulationSeconds);
                if (RemainingSeconds > 0.00001d) return false;
                RemainingSeconds = 0d;
                Sprinting = false;
                return true;
            }
            if (movingAtCruise)
            {
                RemainingSeconds += simulationSeconds * Capacity / rechargeSeconds;
                if (RemainingSeconds >= Capacity - 0.00001d) RemainingSeconds = Capacity;
            }
            return false;
        }
    }
}
