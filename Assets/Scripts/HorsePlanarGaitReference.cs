using UnityEngine;

namespace QHop
{
    // Body-local constant-twist stance; motion is produced only by driven
    // physical joints and contact. No world foot lock or root pose assignment.
    public static class HorsePlanarGaitReference
    {
        public const string Contract = "r17-planar-reference-v1:local-constant-twist;C2-swing;bounded-hip-side-IK;no-world-anchor";
        public const string LandingContract = "r17-planar-landing-v1:C2-advance;local-twist-buffer;unchanged-stance-and-lift";

        public static Vector3 Stance(Vector3 middle, float speed, float yawRate, float seconds)
        {
            float theta = yawRate * seconds;
            float sinc, cosc;
            if (Mathf.Abs(theta) < .01f)
            {
                float square = theta * theta;
                sinc = 1f - square / 6f + square * square / 120f;
                cosc = theta * (.5f - square / 24f + square * square / 720f);
            }
            else
            {
                sinc = Mathf.Sin(theta) / theta;
                cosc = (1f - Mathf.Cos(theta)) / theta;
            }
            float cosine = Mathf.Cos(theta), sine = Mathf.Sin(theta);
            return new Vector3(middle.x * cosine - middle.z * sine + speed * seconds * cosc,
                middle.y, middle.x * sine + middle.z * cosine - speed * seconds * sinc);
        }

        public static Vector3 Velocity(Vector3 point, float speed, float yawRate) =>
            new Vector3(-yawRate * point.z, 0, -speed + yawRate * point.x);

        static Vector3 Acceleration(Vector3 velocity, float yawRate) =>
            new Vector3(-yawRate * velocity.z, 0, yawRate * velocity.x);

        public static Vector3 Quintic(float t, Vector3 start, Vector3 end,
            Vector3 startVelocity, Vector3 endVelocity, Vector3 startAcceleration, Vector3 endAcceleration, float seconds)
        {
            Vector3 delta = end - start, a = startAcceleration * seconds * seconds,
                b = endAcceleration * seconds * seconds, u = startVelocity * seconds, v = endVelocity * seconds;
            return start + u * t + .5f * a * t * t
                + (10f * delta - 6f * u - 4f * v - 1.5f * a + .5f * b) * (t * t * t)
                + (-15f * delta + 8f * u + 7f * v + 1.5f * a - b) * (t * t * t * t)
                + (6f * delta - 3f * u - 3f * v - .5f * a + .5f * b) * (t * t * t * t * t);
        }

        public static Vector3 Position(Vector3 middle, float speed, float yawRate, float localPhase, float duty, float frequency)
        {
            float supportSeconds = duty / frequency;
            if (localPhase < duty)
                return Stance(middle, speed, yawRate, (localPhase / duty - .5f) * supportSeconds);
            float swingSeconds = (1f - duty) / frequency;
            Vector3 start = Stance(middle, speed, yawRate, .5f * supportSeconds),
                end = Stance(middle, speed, yawRate, -.5f * supportSeconds);
            Vector3 u = Velocity(start, speed, yawRate), v = Velocity(end, speed, yawRate);
            return Quintic((localPhase - duty) / (1f - duty), start, end, u, v,
                Acceleration(u, yawRate), Acceleration(v, yawRate), swingSeconds);
        }

        public static Vector3 PositionWithLandingBuffer(Vector3 middle, float speed, float yawRate,
            float localPhase, float duty, float frequency, float advanceFraction)
        {
            if (!float.IsFinite(advanceFraction) || advanceFraction < .5f || advanceFraction > 1f)
                throw new System.ArgumentException("Swing advance fraction must be .5..1");
            if (advanceFraction >= 1f || localPhase < duty)
                return Position(middle, speed, yawRate, localPhase, duty, frequency);
            float supportSeconds = duty / frequency, swingSeconds = (1f - duty) / frequency;
            float progress = (localPhase - duty) / (1f - duty);
            if (progress >= advanceFraction)
                return Stance(middle, speed, yawRate, -.5f * supportSeconds + (progress - 1f) * swingSeconds);
            Vector3 start = Stance(middle, speed, yawRate, .5f * supportSeconds);
            Vector3 end = Stance(middle, speed, yawRate,
                -.5f * supportSeconds - (1f - advanceFraction) * swingSeconds);
            Vector3 u = Velocity(start, speed, yawRate), v = Velocity(end, speed, yawRate);
            float t = progress / advanceFraction, seconds = advanceFraction * swingSeconds;
            // Evaluate from the nearer endpoint to avoid quintic cancellation
            // in the measured landing velocity; this is a causal phase recipe.
            return t <= .5f
                ? Quintic(t, start, end, u, v, Acceleration(u, yawRate), Acceleration(v, yawRate), seconds)
                : Quintic(1f - t, end, start, -v, -u, Acceleration(v, yawRate), Acceleration(u, yawRate), seconds);
        }
    }
}
