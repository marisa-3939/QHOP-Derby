using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace QHop.Sky
{
    internal sealed partial class SkyPhysicalRace
    {
        float W(int i) => weights[i];
        HorseAction Adapt(int id, HorseAction a)
        {
            var v = a.values;
            var h = horses[id];
            float sprint = stamina[id].Sprinting ? 1 : 0;
            for (int i = 0; i < 4; i++)
            {
                int j = 4 * i;
                v[j] = Mathf.Clamp(v[j] * (1 + W(1) + sprint * W(5)) + (i < 2 ? W(2) : W(3)), -1, 1);
                float error = race.Results[id].lateralError - h.GuidanceOffset;
                float drift = Vector3.Dot(h.Torso.linearVelocity, route.Sample(h.RouteS).right);
                v[j + 1] = Mathf.Clamp(v[j + 1] + Mathf.Clamp(error * .45f + drift, -1, 1) * W(12) * ReturnGain(id) * (i < 2 ? 1 : W(13)) * (h.HoofContact[i] ? .18f : 1), -1, 1);
                v[j + 2] = Mathf.Clamp(v[j + 2] + lift[id] * W(6), -1, 1);
                for (int k = 16 + i * 3; k < 19 + i * 3; k++)
                    v[k] = Mathf.Clamp(v[k] + W(4) + sprint * W(7), -1, 1);
            }

            return a;
        }

        static float Z(float x) => Clamp(x, -1, 1);
        HorseAction Compute(int id, HorseAction a)
        {
            float G(int j) => entrants[id].u[j];
            var h = horses[id];
            bool gallop = stamina[id].Sprinting;
            var raw = gallop ? (float[])a.values.Clone() : null;
            var cmd = Adapt(id, a);
            var v = cmd.values;
            if (gallop)
                for (int k = 0; k < 28; k++)
                    v[k] = Lerp(v[k], raw[k], entrants[id].post);
            if (entrants[id].u == null || (!gallop && G(17) == 0))
                return cmd;
            var r = race.Results[id];
            var down = h.LocalDirection(Vector3.down);
            var omega = h.LocalDirection(h.Torso.angularVelocity);
            var dir = route.Sample(r.routeS);
            float lateral = Vector3.Dot(h.Torso.linearVelocity, dir.right);
            float e = r.lateralError - h.GuidanceOffset;
            float g = gallop ? Clamp01(.2f + dual[id].Decisions * .08f) : G(17);
            float roll = Clamp(down.x - G(1) * omega.z, -.45f, .45f);
            float pitch = Clamp(down.z + G(4) * omega.x, -.35f, .35f);
            float tilt = Max(0, pitch - G(5));
            float path = Z(G(8) * e + G(9) * lateral);
            float turn = Z(h.Locomotion.DesiredYaw * 2);
            for (int leg = 0; leg < 4; leg++)
            {
                bool fore = leg < 2, contact = h.HoofContact[leg];
                float side = leg % 2 == 0 ? -1 : 1;
                int j = 4 * leg;
                float lateralAngle = G(0) * roll + path + side * G(2) + (fore ? 1 : -1) * G(10) * turn;
                float mix = contact ? G(11) : 1;
                v[j + 1] = Z(v[j + 1] + g * (mix * lateralAngle - G(12) * v[j + 1]));
                float gain = G(3) * tilt + G(6) * pitch;
                v[j] = Z(v[j] + g * ((fore ? 1 : G(7)) * gain + G(13) * (v[j] - (fore ? .1f : -.16f)) + (fore ? G(14) : G(15))));
                if (fore)
                    v[j + 2] = Z(v[j + 2] - g * G(16) * tilt);
                if (fore)
                    v[j + 3] = Z(v[j + 3] - g * G(18) * tilt);
                for (int k = 16 + 3 * leg; k < 19 + 3 * leg; k++)
                    v[k] = Z(v[k] + g * (G(19) + (fore ? G(20) : -G(20)) * tilt));
            }

            return cmd;
        }

        // A residual policy on the 28 original action channels. The reference is
        // estimated from balanced racing steps and has no time or course index.
        [System.Serializable]
        internal sealed class BalanceSettings
        {
            public float[] profile;
            public float look, deadX, deadZ, roll, pitch, heave, swing, stance;
            public float landX, landZ, fore, rear, spread, lean, pitchPower, rollPower;
            public float speedBias, lateralBias, lateralVelocity, steerYaw;
            public float frontObstacle, backObstacle, contact, predict, width, geo;
            public float damping, cap, ride, rise, roller, heightDead;
            public bool center;
        }

        readonly HorseLegKinematics[] legModels = new HorseLegKinematics[HorseCount];
        readonly float[] angles = new float[3];
        readonly Vector3[] jac = new Vector3[3];
        static float Deadzone(float v, float threshold) => Sign(v) * Max(Abs(v) - threshold, 0);
        static int Motor(int leg, int part) => 4 * leg + (part == 0 ? 0 : part + 1);
        // Two coordinates of a damped least squares update. Only the joint
        // targets are changed, leaving drive rate, torque and all physics intact.
        void SolveHeight(int id, HorseAction action, int leg, Vector3 normal, Vector3 direction, float lift, float lead, float regularization, float maxAngle)
        {
            if (Abs(lift) + Abs(lead) < .0002f)
                return;
            var horse = horses[id];
            var v = action.values;
            var fk = legModels[id] ?? (legModels[id] = new HorseLegKinematics(horse));
            for (int k = 0; k < 3; k++)
            {
                int j = Motor(leg, k);
                var desc = horse.LegJoints[4 * leg + k];
                float prev = desc.ActionAngle(horse.LastActionValues[j]);
                float next = desc.ActionAngle(v[j]);
                angles[k] = Clamp(Clamp(next, prev - 30, prev + 30), desc.SoftMin, desc.SoftMax);
            }

            float side = v[leg * 4 + 1] * horse.LegJoints[leg * 4].Side;
            float yy = regularization * regularization, zz = yy, yz = 0;
            for (int k = 0; k < 3; k++)
            {
                float old = angles[k];
                angles[k] = old + .5f;
                var a = fk.ForwardSide(leg, angles, side);
                angles[k] = old - .5f;
                var b = fk.ForwardSide(leg, angles, side);
                angles[k] = old;
                float y = Vector3.Dot(normal, a - b);
                float z = Vector3.Dot(direction, a - b);
                jac[k] = new Vector3(0, y, z);
                yy += y * y;
                zz += z * z;
                yz += z * y;
            }

            float det = Max(1e-14f, yy * zz - yz * yz);
            float dY = (zz * lift - yz * lead) / det, dZ = (yy * lead - yz * lift) / det;
            for (int k = 0; k < 3; k++)
            {
                int j = Motor(leg, k);
                float delta = Clamp(jac[k].y * dY + jac[k].z * dZ, -maxAngle, maxAngle);
                var desc = horse.LegJoints[4 * leg + k];
                // Preserve the network's intent if this joint is already slew-limited.
                float orig = desc.ActionAngle(v[j]);
                float angle = orig + delta;
                v[j] = Z(angle / (angle >= 0 ? desc.Max : -desc.Min));
            }
        }

        void Balance(int id, HorseAction action)
        {
            var p = entrants[id].balance;
            if (p == null)
                return;
            var h = horses[id];
            var r = race.Results[id];
            if (h.Condition != HorseCondition.Standing)
                return;
            var axes = route.Sample(r.routeS);
            var down = h.LocalDirection(Vector3.down);
            var direction = h.LocalDirection(axes.tangent);
            var omega = h.LocalDirection(h.Torso.angularVelocity);
            float v = rate[id], pitch = 0, roll = 0, heave = 0, gate = 0, err = 0, turn = 0;
            var a = action.values;
            if (stamina[id].Sprinting)
            {
                float phase = h.Locomotion.Phase * 2 * PI;
                float x = Sin(phase), y = Cos(phase), dx = 2 * x * y, dy = y * y - x * x;
                float Ref(int block, int j)
                {
                    if (p.profile == null || p.profile.Length != 90)
                        return 0;
                    int i = 30 * block + 5 * j;
                    var w = p.profile;
                    return w[i] + w[i + 1] * x + w[i + 2] * y + w[i + 3] * dx + w[i + 4] * dy;
                }

                float RefSpeed(int j)
                {
                    if (p.profile == null || p.profile.Length != 90)
                        return j == 4 ? .93f : 0;
                    return v < 5.5f ? Lerp(Ref(0, j), Ref(1, j), InverseLerp(4.25f, 5.5f, v)) : Lerp(Ref(1, j), Ref(2, j), InverseLerp(5.5f, 6.8f, v));
                }

                gate = Clamp01(stamina[id].SprintAge * 2);
                float orientation = 1;
                roll = gate * Deadzone(Clamp(down.x - orientation * RefSpeed(0) - p.look * (omega.z - orientation * RefSpeed(2)), -.48f, .48f), p.deadX);
                pitch = gate * Deadzone(Clamp(down.z - RefSpeed(1) + p.look * (omega.x - RefSpeed(3)), -.37f, .37f), p.deadZ);
                heave = gate * Deadzone(Clamp(h.TorsoClearance / h.RestTorsoClearance - RefSpeed(4) + p.look * (h.Torso.linearVelocity.y - RefSpeed(5)), -.18f, .18f), p.heightDead);
                float drift = Vector3.Dot(h.Torso.linearVelocity, axes.right);
                err = Clamp((r.lateralError - h.GuidanceOffset) * p.lateralBias + p.lateralVelocity * drift, -.36f, .36f) * gate;
                turn = gate * h.Locomotion.DesiredYaw * p.steerYaw;
            }

            float z = float.PositiveInfinity;
            if (p.frontObstacle != 0 || p.backObstacle != 0)
                foreach (var b in roots)
                    if (!b.high && Abs(r.routeS - b.s) < 5 && Abs(r.lateralError - b.x) < .5f * b.width + .5f)
                    {
                        z = b.s - r.routeS;
                        break;
                    }

            if (gate == 0 && float.IsInfinity(z))
                return;
            for (int l = 0; l < 4; l++)
            {
                bool front = l < 2, loaded = h.HoofContact[l];
                float side = l % 2 == 0 ? -1 : 1;
                int i = 4 * l;
                float damp = loaded ? p.stance : p.swing;
                float dz = (front ? 1 : -1);
                float dY = damp * (p.heave * heave - p.pitch * dz * .75f * pitch - p.roll * side * .27f * roll);
                float dZ = damp * (p.landZ * pitch + p.lean * side * roll);
                float lift = 0;
                if (!float.IsInfinity(z))
                {
                    var foot = h.bodies[6 + l * 4];
                    float rel = z - Vector3.Dot(foot.position - h.Torso.position, axes.tangent);
                    float footSpeed = Vector3.Dot(foot.linearVelocity, axes.tangent);
                    float pred = Lerp(z - (front ? 1.25f : .04f) - v * p.predict, rel - Clamp(footSpeed, 0, 13) * p.predict, p.geo);
                    float blend = 1 - SmoothStep(0, 1, InverseLerp(Max(0, p.width - .24f), p.width + .24f, Abs(pred)));
                    lift = (front ? p.frontObstacle : p.backObstacle) * blend * (loaded ? p.contact : 1);
                    dY += lift;
                    dZ += lift * p.ride;
                }

                SolveHeight(id, action, l, -down, direction, Clamp(dY, -.13f, .16f), Clamp(dZ, -.13f, .13f), Max(.001f, p.damping), p.cap);
                float slip = loaded ? p.roller : 1f;
                a[i + 1] = Z(a[i + 1] + slip * (p.landX * roll + err + turn * dz + gate * ((front ? p.fore : p.rear) + side * p.spread)));
                float thrust = (p.pitchPower * dz * pitch + p.rollPower * side * roll) * damp;
                for (int k = 16 + 3 * l; k < 19 + 3 * l; k++)
                    a[k] = Z(a[k] + thrust);
            }
        }
    }
}
