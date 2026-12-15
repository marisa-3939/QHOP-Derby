using System;
using UnityEngine;

namespace QHop
{
    // Diagnostic state belongs to one horse instance and one recorder. It is
    // excluded from observations, rewards and locomotion control.
    public sealed class HorseMotionKinematics
    {
        [Serializable] public sealed class Measurement
        {
            public string contract = "r17-mechanics-v1:post-physics;applied-targets;material-point-velocity;measured-passive-pose;ideal-target-anchors;constraint-feedback-is-not-drive-torque";
            public string appliedCommandVelocityScope = "Unity drive velocity encoding mapped through rest/drive coordinates, not the quaternion target derivative; material-point prediction uses targetQuaternionDerivative";
            public string massProfile;
            public bool targetDerivativeValid;
            public float[] appliedLegPhase, appliedPlannedSupport;
            public float appliedDesiredYaw;
            public float totalMass;
            public Vector3 wholeCenterOfMass, wholeVelocity, wholeMomentum;
            public float[] bodyMass;
            public Vector3[] bodyCenterOfMass, bodyVelocity;
            public Quaternion[] appliedRelativeTarget, appliedJointSpaceTarget;
            public Vector3[] appliedCommandAngularVelocity, appliedJointSpaceAngularVelocity, targetQuaternionDerivative;
            public float[] appliedSpring, appliedDamper, appliedForceLimit;
            public Vector3[] constraintForceParent, constraintTorqueParent, measuredAnchorGapWorld;
            public Vector3[] targetHoofWorld, targetHoofVelocity, targetHoofAngularVelocity;
            public Quaternion[] targetHoofRotation;
            public Vector3[] contactMaterialPoint, targetContactVelocity, targetContactTangentVelocity, surfacePointVelocity;
            public float[] measuredAnchorMatchedFkError;
        }

        readonly HorseActor horse;
        readonly Vector3[] anchor = new Vector3[16], connectedAnchor = new Vector3[16];
        readonly Quaternion[] previous = new Quaternion[16];
        int previousEpisode = -1;
        float previousTime;

        public HorseMotionKinematics(HorseActor horse)
        {
            this.horse = horse;
            for (int index = 0; index < 16; index++)
            {
                anchor[index] = horse.LegJoints[index].Joint.anchor;
                connectedAnchor[index] = horse.LegJoints[index].Joint.connectedAnchor;
            }
        }

        public static Vector3 AngularDifference(Quaternion current, Quaternion before, float dt)
        {
            Quaternion delta = current * Quaternion.Inverse(before);
            if (delta.w < 0) delta = new Quaternion(-delta.x, -delta.y, -delta.z, -delta.w);
            var vector = new Vector3(delta.x, delta.y, delta.z);
            float magnitude = vector.magnitude;
            return magnitude < 1e-10f ? Vector3.zero
                : vector * (2f * Mathf.Atan2(magnitude, delta.w) / (magnitude * dt));
        }

        public Measurement Measure(int episode, float time)
        {
            float dt = time - previousTime;
            var result = new Measurement
            {
                massProfile=horse.PhysicsMassProfile,
                targetDerivativeValid = episode == previousEpisode && dt > 1e-5f && dt <= .1f,
                appliedLegPhase = (float[])horse.AppliedLegPhase.Clone(),
                appliedPlannedSupport = (float[])horse.AppliedPlannedSupport.Clone(),
                appliedDesiredYaw = horse.AppliedDesiredYaw,
                bodyMass = new float[horse.bodies.Count],
                bodyCenterOfMass = new Vector3[horse.bodies.Count], bodyVelocity = new Vector3[horse.bodies.Count],
                appliedRelativeTarget = (Quaternion[])horse.AppliedRelativeRotations.Clone(),
                appliedJointSpaceTarget = (Quaternion[])horse.AppliedJointSpaceRotations.Clone(),
                appliedCommandAngularVelocity = (Vector3[])horse.AppliedRelativeAngularVelocities.Clone(),
                appliedJointSpaceAngularVelocity = (Vector3[])horse.AppliedJointSpaceAngularVelocities.Clone(),
                appliedSpring = (float[])horse.AppliedSprings.Clone(), appliedDamper = (float[])horse.AppliedDampers.Clone(),
                appliedForceLimit = (float[])horse.AppliedForceLimits.Clone(), targetQuaternionDerivative = new Vector3[16],
                constraintForceParent = new Vector3[16], constraintTorqueParent = new Vector3[16], measuredAnchorGapWorld = new Vector3[16],
                targetHoofWorld = new Vector3[4], targetHoofVelocity = new Vector3[4], targetHoofAngularVelocity = new Vector3[4],
                targetHoofRotation = new Quaternion[4], contactMaterialPoint = new Vector3[4],
                targetContactVelocity = new Vector3[4], targetContactTangentVelocity = new Vector3[4],
                surfacePointVelocity = (Vector3[])horse.Contacts.SurfacePointVelocity.Clone(),
                measuredAnchorMatchedFkError = new float[4]
            };
            for (int index = 0; index < horse.bodies.Count; index++)
            {
                var body = horse.bodies[index];
                result.bodyMass[index] = body.mass;
                result.bodyCenterOfMass[index] = body.worldCenterOfMass;
                result.bodyVelocity[index] = body.linearVelocity;
                result.totalMass += body.mass;
                result.wholeCenterOfMass += body.mass * body.worldCenterOfMass;
                result.wholeMomentum += body.mass * body.linearVelocity;
            }
            result.wholeCenterOfMass /= result.totalMass;
            result.wholeVelocity = result.wholeMomentum / result.totalMass;
            for (int index = 0; index < 16; index++)
            {
                var descriptor = horse.LegJoints[index];
                var parent = descriptor.Joint.connectedBody;
                result.constraintForceParent[index] = descriptor.Joint.currentForce;
                result.constraintTorqueParent[index] = descriptor.Joint.currentTorque;
                result.measuredAnchorGapWorld[index] = descriptor.Body.position + descriptor.Body.rotation * anchor[index]
                    - parent.position - parent.rotation * connectedAnchor[index];
                if (result.targetDerivativeValid)
                    result.targetQuaternionDerivative[index] = AngularDifference(result.appliedRelativeTarget[index], previous[index], dt);
                previous[index] = result.appliedRelativeTarget[index];
            }
            for (int leg = 0; leg < 4; leg++) MeasureLeg(leg, result);
            previousEpisode = episode;
            previousTime = time;
            return result;
        }

        void MeasureLeg(int leg, Measurement result)
        {
            Vector3 position = horse.Torso.position, velocity = horse.Torso.GetPointVelocity(horse.Torso.position);
            Vector3 omega = horse.Torso.angularVelocity;
            Quaternion rotation = horse.Torso.rotation;
            Vector3 measuredPosition = position;
            Quaternion measuredRotation = rotation;
            for (int part = 0; part < 4; part++)
            {
                int index = leg * 4 + part;
                var descriptor = horse.LegJoints[index];
                var parent = descriptor.Joint.connectedBody;
                Quaternion actualRelative = Quaternion.Inverse(parent.rotation) * descriptor.Body.rotation;
                // Passive hoof motion is conditioned on the measured state and
                // is labelled accordingly, rather than inventing an actuator.
                Quaternion relative = part < 3 ? result.appliedRelativeTarget[index] : actualRelative;
                Vector3 localOmega = part < 3 ? result.targetQuaternionDerivative[index]
                    : Quaternion.Inverse(parent.rotation) * (descriptor.Body.angularVelocity - parent.angularVelocity);
                Quaternion childRotation = rotation * relative;
                Vector3 childOmega = omega + rotation * localOmega;
                Vector3 parentOffset = rotation * connectedAnchor[index];
                Vector3 childOffset = childRotation * anchor[index];
                position += parentOffset - childOffset;
                velocity += Vector3.Cross(omega, parentOffset) - Vector3.Cross(childOmega, childOffset);
                rotation = childRotation;
                omega = childOmega;
                Quaternion actualChild = measuredRotation * actualRelative;
                measuredPosition += measuredRotation * connectedAnchor[index] - actualChild * anchor[index]
                    + result.measuredAnchorGapWorld[index];
                measuredRotation = actualChild;
            }
            result.targetHoofWorld[leg] = position;
            result.targetHoofRotation[leg] = rotation;
            result.targetHoofVelocity[leg] = velocity;
            result.targetHoofAngularVelocity[leg] = omega;
            result.measuredAnchorMatchedFkError[leg] = (measuredPosition - horse.Hooves[leg].position).magnitude;
            if (horse.Contacts.NormalImpulse[leg] <= 0) return;
            var hoof = horse.Hooves[leg];
            Vector3 materialPoint = Quaternion.Inverse(hoof.rotation) * (horse.Contacts.Point[leg] - hoof.position);
            result.contactMaterialPoint[leg] = materialPoint;
            Vector3 pointVelocity = velocity + Vector3.Cross(omega, rotation * materialPoint);
            result.targetContactVelocity[leg] = pointVelocity - result.surfacePointVelocity[leg];
            result.targetContactTangentVelocity[leg] = Vector3.ProjectOnPlane(result.targetContactVelocity[leg], horse.Contacts.Normal[leg]);
        }
    }
}
