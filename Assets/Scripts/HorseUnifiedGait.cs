using System;
using UnityEngine;

namespace QHop
{
    // This ABI reuses the gait observation block and the physical motor channels.
    public sealed class HorseUnifiedGait
    {
        public const string Contract = "unified-gait-v2:absolute-28;20hz-policy;100hz-drive;50ms-interpolation;causal-route-state";
        public const string SprintActionGridContract = "sprint-action-grid-v1:opt-in;absolute-targets-before-drive-filter";
        public const string SprintStartDriveGridContract = "sprint-start-drive-grid-v1:strength-channels;first-2.25-seconds";
        public const string SlipStanceContract = "cruise-slip-stance-v1:opt-in;measured-contact-velocity;100hz";
        public const string RightSStanceSlipContract = "cruise-right-s-stance-slip-v1:backward-left-hind-contact;100hz";
        public const string LeftSForeLateralDampingContract = "cruise-left-s-fore-lateral-v1:outward-loaded-right-fore;velocity-only;100hz";
        public const string SprintSupportDampingContract = "sprint-support-damping-v1:sustained-hind-load;velocity-only;100hz";
        public const string SprintPassiveHoofContract = "sprint-passive-hoof-v1:measured-rear-toe-rotation;damper-only;100hz";
        public const string SprintUnloadingLiftContract = "sprint-unloading-lift-v1:sustained-low-load;measured-backward-slip;100hz";
        public const string SprintKneeForceContract = "sprint-knee-force-v1:sustained-hind-load;force-cap-only;100hz";
        public const string SprintKneeSpringContract = "sprint-knee-spring-v1:sustained-hind-load;stiffness-only;100hz";
        public const string SprintLoadedAnkleSlewContract = "sprint-loaded-ankle-slew-v1:left-rear;positive-rate;100hz";
        public const string SprintFollowingHindContract = "sprint-following-hind-v1:new-right-support;near-left-clearance;100hz";
        public const string SprintFollowingHindPreviewContract = "sprint-following-hind-preview-v1:descending-before-right-contact;100hz";
        public const string SprintLeftHindSwingContract = "sprint-left-hind-swing-v1:forward-travel;airborne-after-start;100hz";
        public const string SprintLeftHindRetouchContract = "sprint-left-hind-retouch-v1:recent-load;descending-near-ground;100hz";
        public const string SprintRightTrailingForeContract = "sprint-right-trailing-fore-v1:left-fore-swing;actual-hind-support;100hz";
        public const string SprintLeftTrailingForeContract = "sprint-left-trailing-fore-v1:right-fore-swing;actual-hind-support;100hz";
        public const string SprintLeftHindRollSupportContract = "sprint-left-roll-support-v1:loaded-left-hind;right-side-raised;100hz";
        public const string SprintRightHindShortSwingContract = "sprint-right-hind-short-swing-v1:recent-actual-load;shallow-rising;fore-aft-only;100hz";
        public const string SprintHindRecontactGuardContract = "sprint-hind-recontact-v1:leading-hind-descending;missing-opposite-fore;native-landing-clock;100hz";
        public const string SprintHindEarlyPhaseContract = "sprint-hind-early-phase-v1:leading-hind-extra-contact;opposite-hooves-loaded;100hz";
        public const string SprintRightForePeakContract = "sprint-right-fore-peak-v1:left-fore-excess-height;measured-forward-travel;100hz";
        public const string SprintBilateralTouchdownContract = "sprint-bilateral-touchdown-v1:loaded-homologous-partner;leading-hoof;native-tolerance;100hz";
        public const string SprintLeftForeTransferContract = "sprint-left-fore-transfer-v1:pre-pace;loaded-right-fore-and-left-hind;100hz";
        public const string SprintHindLateralSlipContract = "sprint-hind-lateral-slip-v1:leading-hind;loaded-collision-point;lateral-velocity;100hz";
        public const string SprintHindLongitudinalGuardContract = "sprint-hind-lateral-slip-longitudinal-guard-v1:collision-point-jacobian;100hz";
        public const string SprintHindTangentVelocityContract = "sprint-hind-tangent-velocity-v1:both-hind-hooves;ten-loaded-ticks;combined-contact-jacobian;100hz";
        public const string CanterHindTangentVelocityContract = "canter-hind-tangent-velocity-v1:outside-hind;ten-loaded-ticks;fixed-reference;100hz";
        public const string SprintHindEstablishedTangentContract = "sprint-hind-established-tangent-v1:causal-three-qualified-flights;100hz";
        public const string SprintHindSupportTangentContract = "sprint-hind-support-tangent-v1:measured-hind-load-at-least-fore;100hz";
        public const string SprintLoadedReleaseHoldContract = "sprint-loaded-release-hold-v2:signed-applied-target-correction;leading-hind;100hz";
        public const string SprintRightForeContactClockContract = "sprint-right-fore-contact-clock-v1:causal-last-right-hind-valid-landing;100hz";
        public const string SprintRightForeContactDelayContract = "sprint-right-fore-contact-delay-v1:absolute-route-metres;2m-ramp;100hz";
        public const string CruiseLeftObservedDiagonalContract = "cruise-left-diagonal-v1:right-fore-contact-or-descent;left-hind-vertical-target;100hz";
        public const string CruiseRightObservedDiagonalContract = "cruise-right-diagonal-v1:right-hind-recent-or-imminent-contact;left-fore-vertical-target;100hz";
        public const string CruiseLeftOvalObservedDiagonalContract = "cruise-left-oval-diagonal-v1:right-fore-recent-or-imminent-contact;descending-left-hind;100hz";
        public const string CruiseRightReversalDiagonalContract = "cruise-right-reversal-diagonal-v1:early-s;loaded-left-fore;descending-right-hind;100hz";
        public const float ObservationMarker = 39f;
        readonly HorseAction target = new HorseAction(), output = new HorseAction();
        readonly float warmupSeconds;
        readonly int sprintActionGrid;
        readonly int sprintStartDriveGrid;
        readonly float slipStanceGain;
        readonly float rightSStanceSlipGain;
        readonly float leftSForeLateralDamping;
        readonly float sprintSupportDamping;
        readonly float sprintPassiveHoofDamping;
        readonly float sprintUnloadingLift;
        readonly float sprintKneeForce;
        readonly float sprintKneeSpring;
        readonly float sprintLoadedAnkleSlew;
        readonly float sprintFollowingHindClearance;
        readonly bool sprintFollowingHindPreview;
        readonly float sprintLeftHindSwingAdvance;
        readonly bool sprintLeftHindRetouch;
        readonly float sprintRightTrailingForeDrop;
        readonly float sprintLeftTrailingForeDrop;
        readonly float sprintLeftHindRollSupport;
        readonly float sprintRightHindShortSwing;
        readonly bool sprintRightForeContactClock;
        readonly float sprintRightForeContactAfter;
        readonly float cruiseLeftObservedDiagonal;
        readonly float cruiseRightObservedDiagonal;
        readonly float cruiseLeftOvalObservedDiagonal;
        readonly float sprintHindRecontactGuard;
        readonly bool sprintHindRecontactEarlyPhase;
        readonly float sprintRightForePeakLimit;
        readonly float sprintBilateralTouchdown;
        readonly float sprintLeftForeTransfer;
        readonly float sprintHindLateralSlip;
        readonly bool sprintHindLongitudinalGuard;
        readonly float sprintHindTangentVelocity;
        readonly bool sprintHindEstablishedTangent;
        readonly bool sprintHindSupportTangent;
        readonly float sprintLoadedReleaseHold;
        HorseMotionKinematics releaseKinematics;
        readonly float cruiseRightReversalDiagonal;
        readonly float[] sprintKneeForceWeights;
        readonly float[] slipAngles;
        readonly Vector3[] slipJacobian;
        readonly int[] hindLoadTicks;
        readonly float[] sprintSpeedJacobian;
        Vector3[] contactVelocityJacobian;
        bool canterHindTangentVelocity;
        int canterHindLoadedTicks;
        public int CanterHindTangentVelocityTicks { get; private set; }
        public float CanterHindTangentVelocityAt { get; private set; } = -1f;
        readonly float[] passiveHoofBaseDampers;
        bool passiveHoofDampersReady;
        HorseLegKinematics slipKinematics;
        float commandTimeLeft;
        public readonly float[] Velocity = new float[HorseAction.AngleCount];
        internal const float StandardSagittalRate = 600f;
        internal float SagittalRate { get; set; } = StandardSagittalRate;
        public bool Driving { get; private set; }
        public int SprintSupportVelocityTicks { get; private set; }
        public int SprintPassiveHoofTicks { get; private set; }
        public int SprintUnloadingLiftTicks { get; private set; }
        public int SprintKneeForceTicks { get; private set; }
        public int SprintKneeSpringTicks { get; private set; }
        public int SprintLoadedAnkleSlewTicks { get; private set; }
        public int SprintFollowingHindTicks { get; private set; }
        public int SprintFollowingHindPreviewTicks { get; private set; }
        public int SprintLeftHindSwingTicks { get; private set; }
        public int RightSStanceSlipTicks { get; private set; }
        public int LeftSForeLateralDampingTicks { get; private set; }
        public int SprintRightTrailingForeTicks { get; private set; }
        public int SprintLeftTrailingForeTicks { get; private set; }
        public int SprintLeftHindRollSupportTicks { get; private set; }
        public int SprintRightHindShortSwingTicks { get; private set; }
        public int SprintHindRecontactGuardTicks { get; private set; }
        public int SprintRightForePeakTicks { get; private set; }
        public int SprintBilateralTouchdownTicks { get; private set; }
        public int SprintLeftForeTransferTicks { get; private set; }
        public int SprintHindLateralSlipTicks { get; private set; }
        public int SprintHindLongitudinalGuardTicks { get; private set; }
        public int SprintHindTangentVelocityTicks { get; private set; }
        public int SprintLoadedReleaseHoldTicks { get; private set; }
        public int SprintStartDriveGridDecisions { get; private set; }
        public int CruiseLeftObservedDiagonalTicks { get; private set; }
        public int CruiseRightObservedDiagonalTicks { get; private set; }
        public int CruiseRightReversalDiagonalTicks { get; private set; }

        public HorseUnifiedGait(float warmupSeconds, float sprintSupportDamping = 0f, float sprintPassiveHoofDamping = 0f,
            float sprintUnloadingLift = 0f, float sprintKneeForce = 0f, float sprintKneeSpring = 0f,
            float sprintLoadedAnkleSlew = 0f, float sprintFollowingHindClearance = 0f,
            bool sprintFollowingHindPreview = false, float sprintLeftHindSwingAdvance = 0f, bool sprintLeftHindRetouch = false,
            float sprintRightTrailingForeDrop = 0f, float sprintLeftTrailingForeDrop = 0f, float leftSForeLateralDamping = 0f,
            float sprintLeftHindRollSupport = 0f, float sprintRightHindShortSwing = 0f, bool sprintRightForeContactClock = false,
            float sprintRightForeContactAfter = 0f, float cruiseLeftObservedDiagonal = 0f,
            float cruiseRightObservedDiagonal = 0f, float cruiseLeftOvalObservedDiagonal = 0f,
            float sprintHindRecontactGuard = 0f, float sprintRightForePeakLimit = 0f, bool sprintHindRecontactEarlyPhase = false,
            float cruiseRightReversalDiagonal = 0f, float sprintBilateralTouchdown = 0f, float sprintHindLateralSlip = 0f,
            bool sprintHindLongitudinalGuard = false, float sprintLoadedReleaseHold = 0f, float sprintLeftForeTransfer = 0f,
            float sprintHindTangentVelocity = 0f, bool sprintHindEstablishedTangent = false, bool sprintHindSupportTangent = false)
        {
            this.warmupSeconds = warmupSeconds;
            this.sprintSupportDamping = sprintSupportDamping;
            this.sprintPassiveHoofDamping = sprintPassiveHoofDamping;
            this.sprintUnloadingLift = sprintUnloadingLift;
            this.sprintKneeForce = sprintKneeForce;
            this.sprintKneeSpring = sprintKneeSpring;
            this.sprintLoadedAnkleSlew = sprintLoadedAnkleSlew;
            this.sprintFollowingHindClearance = sprintFollowingHindClearance;
            this.sprintFollowingHindPreview = sprintFollowingHindPreview;
            this.sprintLeftHindSwingAdvance = sprintLeftHindSwingAdvance;
            this.sprintLeftHindRetouch = sprintLeftHindRetouch;
            this.sprintRightTrailingForeDrop = sprintRightTrailingForeDrop;
            this.sprintLeftTrailingForeDrop = sprintLeftTrailingForeDrop;
            this.leftSForeLateralDamping = leftSForeLateralDamping;
            this.sprintLeftHindRollSupport = sprintLeftHindRollSupport;
            this.sprintRightHindShortSwing = sprintRightHindShortSwing;
            this.sprintRightForeContactClock = sprintRightForeContactClock;
            this.sprintRightForeContactAfter = sprintRightForeContactAfter;
            this.cruiseLeftObservedDiagonal = cruiseLeftObservedDiagonal;
            this.cruiseRightObservedDiagonal = cruiseRightObservedDiagonal;
            this.cruiseLeftOvalObservedDiagonal = cruiseLeftOvalObservedDiagonal;
            this.sprintHindRecontactGuard = sprintHindRecontactGuard;
            this.sprintHindRecontactEarlyPhase = sprintHindRecontactEarlyPhase;
            this.sprintRightForePeakLimit = sprintRightForePeakLimit;
            this.sprintBilateralTouchdown = sprintBilateralTouchdown;
            this.sprintLeftForeTransfer = sprintLeftForeTransfer;
            this.sprintHindLateralSlip = sprintHindLateralSlip;
            this.sprintHindLongitudinalGuard = sprintHindLongitudinalGuard;
            this.sprintHindTangentVelocity = sprintHindTangentVelocity;
            this.sprintHindEstablishedTangent = sprintHindEstablishedTangent;
            this.sprintHindSupportTangent = sprintHindSupportTangent;
            this.sprintLoadedReleaseHold = sprintLoadedReleaseHold;
            this.cruiseRightReversalDiagonal = cruiseRightReversalDiagonal;
            if (sprintPassiveHoofDamping > 0f) passiveHoofBaseDampers = new float[2];
            if (sprintKneeForce > 0f || sprintKneeSpring > 0f) sprintKneeForceWeights = new float[2];
            if (sprintSupportDamping > 0f || sprintUnloadingLift > 0f || sprintKneeForceWeights != null ||
                sprintLoadedAnkleSlew > 0f || sprintFollowingHindClearance > 0f || sprintHindLateralSlip > 0f ||
                sprintHindTangentVelocity > 0f) hindLoadTicks = new int[2];
            if (sprintSupportDamping > 0f) sprintSpeedJacobian = new float[3];
            if (sprintHindTangentVelocity > 0f) contactVelocityJacobian = new Vector3[4];
            sprintActionGrid = ReadActionGrid("sprint-action-grid");
            sprintStartDriveGrid = ReadActionGrid("sprint-start-drive-grid");
            if (sprintActionGrid != 0 && sprintStartDriveGrid != 0)
                throw new ArgumentException("Select either the full action grid or the starting strength grid");
            slipStanceGain = HorseGaitCommands.BoundedSetting("unified-slip-stance-gain", 0f, 0f, 1f);
            rightSStanceSlipGain = HorseGaitCommands.BoundedSetting("right-s-hind-slip-gain", 0f, 0f, 1f);
            if (slipStanceGain > 0f || sprintUnloadingLift > 0f || sprintFollowingHindClearance > 0f ||
                sprintLeftHindSwingAdvance > 0f || rightSStanceSlipGain > 0f ||
                sprintRightTrailingForeDrop > 0f || sprintLeftTrailingForeDrop > 0f || sprintLeftHindRollSupport > 0f ||
                sprintRightHindShortSwing > 0f || cruiseLeftObservedDiagonal > 0f || cruiseRightObservedDiagonal > 0f ||
                cruiseLeftOvalObservedDiagonal > 0f || sprintHindRecontactGuard > 0f || sprintRightForePeakLimit > 0f ||
                sprintBilateralTouchdown > 0f || sprintLeftForeTransfer > 0f || sprintLoadedReleaseHold != 0f ||
                cruiseRightReversalDiagonal > 0f)
            {
                slipAngles = new float[3];
                slipJacobian = new Vector3[3];
            }
        }

        static int ReadActionGrid(string setting)
        {
            string value = HorseExperimentSettings.Text(setting, "0");
            if (!int.TryParse(value, out int levels) || levels != 0 &&
                (levels < 64 || levels > 4096 || (levels & (levels - 1)) != 0))
                throw new ArgumentException("Sprint action grid must be zero or a power of two in 64..4096");
            return levels;
        }

        public void ResetDrive()
        {
            Driving=false;
            commandTimeLeft=0f;
            Array.Clear(Velocity,0,Velocity.Length);
            if (hindLoadTicks != null) Array.Clear(hindLoadTicks, 0, hindLoadTicks.Length);
            if (sprintKneeForceWeights != null) Array.Clear(sprintKneeForceWeights, 0, sprintKneeForceWeights.Length);
            SprintSupportVelocityTicks=0;
            SprintPassiveHoofTicks=0;
            SprintUnloadingLiftTicks=0;
            SprintKneeForceTicks = 0;
            SprintKneeSpringTicks = 0;
            SprintLoadedAnkleSlewTicks = 0;
            SprintFollowingHindTicks = 0;
            SprintFollowingHindPreviewTicks = 0;
            SprintLeftHindSwingTicks = 0;
            RightSStanceSlipTicks = 0;
            LeftSForeLateralDampingTicks = 0;
            SprintRightTrailingForeTicks = 0;
            SprintLeftTrailingForeTicks = 0;
            SprintLeftHindRollSupportTicks = 0;
            SprintRightHindShortSwingTicks = 0;
            SprintHindRecontactGuardTicks = 0;
            SprintRightForePeakTicks = 0;
            SprintBilateralTouchdownTicks = 0;
            SprintLeftForeTransferTicks = 0;
            SprintHindLateralSlipTicks = 0;
            SprintHindLongitudinalGuardTicks = 0;
            SprintHindTangentVelocityTicks = 0;
            CanterHindTangentVelocityTicks = 0;
            CanterHindTangentVelocityAt = -1f;
            canterHindTangentVelocity = false;
            canterHindLoadedTicks = 0;
            SprintLoadedReleaseHoldTicks = 0;
            SprintStartDriveGridDecisions = 0;
            releaseKinematics = null;
            CruiseLeftObservedDiagonalTicks = 0;
            CruiseRightObservedDiagonalTicks = 0;
            CruiseRightReversalDiagonalTicks = 0;
        }

        [Serializable]
        public sealed class DriveState
        {
            public bool driving;
            public float commandTimeLeft;
            public float[] target,filtered,velocity;
        }

        public DriveState CaptureDrive()=>new DriveState{driving=Driving,commandTimeLeft=commandTimeLeft,
            target=(float[])target.values.Clone(),filtered=(float[])output.values.Clone(),velocity=(float[])Velocity.Clone()};

        public void ResumeDrive(DriveState saved)
        {
            Driving=saved.driving;
            commandTimeLeft=saved.commandTimeLeft;
            Array.Copy(saved.target,target.values,HorseAction.Size);
            Array.Copy(saved.filtered,output.values,HorseAction.Size);
            Array.Copy(saved.velocity,Velocity,HorseAction.AngleCount);
        }

        public bool PolicyDue(HorseActor horse) => horse.Gait.Clock + .0001f >= warmupSeconds;

        internal void EnableCanterHindTangentVelocity()
        {
            contactVelocityJacobian ??= new Vector3[4];
            canterHindTangentVelocity = true;
        }

        public void Submit(HorseActor horse, HorseAction action, float commandSeconds = .05f)
        {
            if (!PolicyDue(horse)) return;
            if (!Driving)
            {
                for (int i = 0; i < HorseAction.Size; i++) output.values[i] = horse.LastActionValues[i];
                Driving = true;
            }
            Array.Copy(action.values, target.values, HorseAction.Size);
            if (sprintActionGrid != 0 && horse.GaitProgram.Current.Task == 2)
                for (int index = 0; index < HorseAction.Size; index++)
                    target.values[index] = Mathf.Round(target.values[index] * sprintActionGrid) / sprintActionGrid;
            if (sprintStartDriveGrid != 0 && horse.GaitProgram.Current.Task == 2 && horse.Gait.Clock <= 2.25f)
            {
                bool changed = false;
                for (int index = HorseAction.AngleCount; index < HorseAction.Size; index++)
                {
                    float rounded = Mathf.Round(target.values[index] * sprintStartDriveGrid) / sprintStartDriveGrid;
                    changed |= rounded != target.values[index];
                    target.values[index] = rounded;
                }
                if (changed) SprintStartDriveGridDecisions++;
            }
            commandTimeLeft=commandSeconds;
        }

        public HorseAction Step(HorseActor horse, float dt)
        {
            // Keep the calibrated drive and clamp the requested angle in its
            // physical coordinates before applying a continuous target rate.
            float fraction=Mathf.Clamp01(dt/Mathf.Max(dt,commandTimeLeft));
            commandTimeLeft=Mathf.Max(0f,commandTimeLeft-dt);
            bool slipFeedback = slipStanceGain > 0f && horse.GaitProgram.Current.Task == 1 &&
                horse.GaitProgram.Current.lead == "left" && horse.Route?.Definition.closed == true;
            bool observedDiagonal = cruiseLeftObservedDiagonal > 0f && horse.GaitProgram.Current.Task == 1 &&
                horse.GaitProgram.Current.lead == "left" && horse.Route?.Definition.closed == false;
            bool rightObservedDiagonal = cruiseRightObservedDiagonal > 0f && horse.GaitProgram.Current.Task == 1 &&
                horse.GaitProgram.Current.lead == "right" && horse.Route?.Definition.name == "s" && !horse.Route.Definition.closed;
            bool leftOvalObservedDiagonal = cruiseLeftOvalObservedDiagonal > 0f && horse.GaitProgram.Current.Task == 1 &&
                horse.GaitProgram.Current.lead == "left" && horse.Route?.Definition.closed == true;
            bool rightReversalDiagonal = cruiseRightReversalDiagonal > 0f && horse.GaitProgram.Current.Task == 1 &&
                horse.GaitProgram.Current.lead == "right" && horse.Route?.Definition.name == "s" && !horse.Route.Definition.closed;
            bool sprint = (sprintSupportDamping > 0f || sprintPassiveHoofDamping > 0f || sprintUnloadingLift > 0f ||
                sprintKneeForceWeights != null || sprintLoadedAnkleSlew > 0f || sprintFollowingHindClearance > 0f ||
                sprintLeftHindSwingAdvance > 0f || sprintRightTrailingForeDrop > 0f || sprintLeftTrailingForeDrop > 0f ||
                sprintLeftHindRollSupport > 0f || sprintRightHindShortSwing > 0f || sprintHindRecontactGuard > 0f ||
                sprintRightForePeakLimit > 0f || sprintBilateralTouchdown > 0f || sprintLeftForeTransfer > 0f || sprintHindLateralSlip > 0f ||
                sprintLoadedReleaseHold != 0f || sprintHindTangentVelocity > 0f) &&
                horse.GaitProgram.Current.Task == 2 && horse.Route != null;
            int releaseHind = -1;
            Vector3 releaseShift = Vector3.zero;
            if (sprint && sprintLoadedReleaseHold != 0f)
            {
                releaseHind = horse.GaitProgram.Current.lead == "right" ? 3 : 2;
                releaseShift = LoadedReleaseShift(horse, releaseHind);
            }
            if (sprint && hindLoadTicks != null)
            {
                int maximumLoadTicks = sprintHindTangentVelocity > 0f ? 10 : sprintHindLateralSlip > 0f ? 8 : 6;
                for (int hind = 0; hind < 2; hind++)
                    hindLoadTicks[hind] = horse.Contacts.Load[hind + 2] >= .05f ? Mathf.Min(hindLoadTicks[hind] + 1, maximumLoadTicks) : 0;
            }
            for (int leg = 0; leg < 4; leg++)
            {
                int first = leg * 4;
                bool corrected = slipFeedback && (leg == 1 || leg == 3) && PrepareSlipAngles(horse, leg);
                if (sprint && sprintUnloadingLift > 0f && leg >= 2 && hindLoadTicks[leg - 2] >= 6)
                    corrected = PrepareUnloadingLift(horse, leg);
                if (sprint && sprintFollowingHindClearance > 0f && leg == 2)
                    corrected = PrepareFollowingHindClearance(horse);
                if (sprint && sprintLeftHindSwingAdvance > 0f && leg == 2)
                    corrected = PrepareLeftHindSwingAdvance(horse);
                if (sprint && sprintLeftHindRollSupport > 0f && leg == 2)
                    corrected = PrepareLeftHindRollSupport(horse);
                if (sprint && sprintRightHindShortSwing > 0f && leg == 3)
                    corrected |= PrepareRightHindShortSwing(horse);
                if (sprint && sprintHindRecontactGuard > 0f && leg == (horse.GaitProgram.Current.lead == "right" ? 3 : 2))
                    corrected |= PrepareSprintHindRecontactGuard(horse, leg);
                if (sprint && sprintRightForePeakLimit > 0f && leg == 0 && horse.GaitProgram.Current.lead == "right")
                    corrected |= PrepareSprintRightForePeakLimit(horse);
                if (sprint && sprintBilateralTouchdown > 0f && (leg % 2 == (horse.GaitProgram.Current.lead == "right" ? 1 : 0)))
                    corrected |= PrepareSprintBilateralTouchdown(horse, leg);
                if (sprint && sprintLeftForeTransfer > 0f && leg == 0 && horse.GaitProgram.Current.lead == "left")
                    corrected |= PrepareSprintLeftForeTransfer(horse);
                if (leg == releaseHind && releaseShift.sqrMagnitude > 0f && PrepareFootShift(horse, leg, releaseShift, 5f))
                {
                    corrected = true;
                    SprintLoadedReleaseHoldTicks++;
                }
                if (observedDiagonal && leg == 2)
                    corrected |= PrepareCruiseLeftObservedDiagonal(horse);
                if (rightObservedDiagonal && leg == 0)
                    corrected |= PrepareCruiseRightObservedDiagonal(horse);
                if (leftOvalObservedDiagonal && leg == 2)
                    corrected |= PrepareCruiseLeftOvalObservedDiagonal(horse);
                if (rightReversalDiagonal && leg == 3)
                    corrected |= PrepareCruiseRightReversalDiagonal(horse);
                if (sprint && sprintRightTrailingForeDrop > 0f && leg == 0)
                {
                    corrected = PrepareTrailingForeDrop(horse, leg, sprintRightTrailingForeDrop);
                    if (corrected) SprintRightTrailingForeTicks++;
                }
                if (sprint && sprintLeftTrailingForeDrop > 0f && leg == 1)
                {
                    corrected = PrepareTrailingForeDrop(horse, leg, sprintLeftTrailingForeDrop);
                    if (corrected) SprintLeftTrailingForeTicks++;
                }
                if (rightSStanceSlipGain > 0f && leg == 2)
                    corrected |= PrepareRightSStanceSlip(horse);
                for (int part = 0; part < 3; part++)
                {
                    int i = first + (part == 0 ? 0 : part + 1);
                    var joint = horse.LegJoints[first + part];
                    float previous = joint.ActionAngle(output.values[i]);
                    float desired = Mathf.Clamp(joint.ActionAngle(target.values[i]), joint.SoftMin, joint.SoftMax);
                    if (corrected) desired = slipAngles[part];
                    float interpolated = Mathf.Lerp(previous, desired, fraction);
                    float maxDelta = SagittalRate * dt;
                    if (sprint && sprintLoadedAnkleSlew > 0f && leg == 2 && part == 2 && hindLoadTicks[0] >= 4 &&
                        horse.GaitProgram.Current.lead == "left" && interpolated > previous)
                    {
                        float rated = Mathf.Clamp01((horse.RouteSpeed - 3f) / .25f);
                        float sustainedLoad = Mathf.Clamp01((horse.Contacts.Load[2] - .05f) / .10f);
                        maxDelta = Mathf.Lerp(600f, sprintLoadedAnkleSlew, rated * sustainedLoad) * dt;
                        if (maxDelta < 600f * dt && interpolated - previous > maxDelta) SprintLoadedAnkleSlewTicks++;
                    }
                    float next = Mathf.MoveTowards(previous, interpolated, maxDelta);
                    output.values[i] = next / (next >= 0f ? joint.Max : -joint.Min);
                    Velocity[i] = (next - previous) / dt;
                }
                int side = first + 1;
                float before = output.values[side];
                output.values[side] = Mathf.MoveTowards(before, Mathf.Lerp(before,target.values[side],fraction), 15f * dt);
                Velocity[side] = (output.values[side] - before) * horse.LegJoints[first].Side / dt;
            }
            for (int i = HorseAction.AngleCount; i < HorseAction.Size; i++)
                output.values[i] = Mathf.MoveTowards(output.values[i], Mathf.Lerp(output.values[i],target.values[i],fraction), 4f * dt);
            if (sprintSupportDamping > 0f && sprint)
                StabilizeSprintSupportVelocity(horse);
            if (leftSForeLateralDamping > 0f)
                StabilizeLeftSForeLateralVelocity(horse);
            if (sprint && sprintHindLateralSlip > 0f)
                StabilizeSprintHindLateralVelocity(horse);
            if (sprint && sprintHindTangentVelocity > 0f)
                StabilizeSprintHindTangentVelocity(horse);
            if (canterHindTangentVelocity)
                StabilizeCanterHindTangentVelocity(horse);
            if (sprintPassiveHoofDamping > 0f && sprint)
                UpdatePassiveHoofDamping(horse);
            if (sprintKneeForceWeights != null && sprint)
                UpdateSprintKneeSupport(horse);
            return output;
        }

        void UpdateSprintKneeSupport(HorseActor horse)
        {
            Vector3 tangent = horse.Route.Sample(horse.RouteS).tangent;
            float pace = Mathf.Clamp01((horse.RouteSpeed - 3f) / .35f);
            for (int hind = 0; hind < sprintKneeForceWeights.Length; hind++)
            {
                int leg = hind + 2;
                float backward = -Vector3.Dot(horse.Contacts.RelativeVelocity[leg], tangent);
                float weight = hindLoadTicks[hind] < 4 ? 0f :
                    pace * Mathf.Clamp01((backward - .75f) / 2.25f) * Mathf.Clamp01((horse.Contacts.Load[leg] - .05f) / .25f);
                sprintKneeForceWeights[hind] = weight;
            }
        }

        public void CalibrateSprintKneeDrive(int strengthIndex, ref JointDrive drive)
        {
            if (sprintKneeForceWeights == null || strengthIndex != 7 && strengthIndex != 10) return;
            float weight = sprintKneeForceWeights[(strengthIndex - 7) / 3];
            if (weight <= 0f || sprintKneeSpring <= 0f) return;
            drive.positionSpring *= 1f + sprintKneeSpring * weight;
            SprintKneeSpringTicks++;
        }

        public float SprintDriveForcePower(int strengthIndex, float power)
        {
            if (sprintKneeForce <= 0f || strengthIndex != 7 && strengthIndex != 10) return power;
            float adjusted = Mathf.Lerp(power, 1f, sprintKneeForce * sprintKneeForceWeights[(strengthIndex - 7) / 3]);
            if (adjusted > power) SprintKneeForceTicks++;
            return adjusted;
        }

        bool PrepareLeftHindSwingAdvance(HorseActor horse)
        {
            const int leftHind = 2;
            if (horse.GaitProgram.Current.lead != "left" || horse.Gait.Clock < 2f ||
                horse.RouteSpeed < 3f || horse.RouteSpeed > 4.8f ||
                horse.HoofContact[leftHind] || horse.Contacts.Load[leftHind] >= .05f)
                return false;
            float phase = horse.Locomotion.Phase;
            float window = Mathf.Clamp01((phase - .14f) / .055f) * Mathf.Clamp01((.37f - phase) / .055f);
            if (window <= 0f) return false;
            Vector3 direction = Vector3.forward;
            if (sprintLeftHindRetouch)
            {
                float recentLoad = Mathf.Clamp01((.10f - horse.Contacts.TimeSinceLoaded(leftHind)) / .04f);
                if (recentLoad <= 0f || horse.Hooves[leftHind].linearVelocity.y >= -.35f ||
                    horse.HoofClearance(leftHind) > .045f)
                    return false;
                window *= recentLoad;
                direction = horse.LocalDirection(Vector3.up);
            }
            bool adjusted = PrepareFootShift(horse, leftHind, direction * (sprintLeftHindSwingAdvance * window), 7f);
            if (adjusted) SprintLeftHindSwingTicks++;
            return adjusted;
        }

        bool PrepareFollowingHindClearance(HorseActor horse)
        {
            const int leftHind = 2, rightHind = 3;
            int rightSupportTicks = hindLoadTicks[1];
            if (horse.GaitProgram.Current.lead != "left" || horse.Gait.Clock < 4.8f || horse.RouteSpeed < 3f ||
                rightSupportTicks > 2 || rightSupportTicks == 0 && !sprintFollowingHindPreview ||
                horse.HoofContact[leftHind] || horse.Hooves[leftHind].linearVelocity.y >= -.15f)
                return false;
            float leftClearance = horse.HoofClearance(leftHind);
            bool beforeRightSupport = rightSupportTicks == 0;
            if (leftClearance > (beforeRightSupport ? .055f : .033f))
                return false;
            if (beforeRightSupport && (horse.HoofContact[rightHind] ||
                horse.Hooves[rightHind].linearVelocity.y >= -1f || horse.HoofClearance(rightHind) > .006f))
                return false;
            Vector3 shift = horse.LocalDirection(Vector3.up) * sprintFollowingHindClearance;
            bool adjusted = PrepareFootShift(horse, leftHind, shift, 7f);
            if (adjusted)
            {
                SprintFollowingHindTicks++;
                if (beforeRightSupport) SprintFollowingHindPreviewTicks++;
            }
            return adjusted;
        }

        bool PrepareRightHindShortSwing(HorseActor horse)
        {
            const int rightHind = 3;
            if (horse.GaitProgram.Current.lead != "right" || horse.Gait.Clock < 2.5f ||
                horse.RouteSpeed < 3f || horse.RouteSpeed > 4.8f || horse.Contacts.Load[rightHind] >= .05f)
                return false;

            float clearance = horse.HoofClearance(rightHind);
            float lift = Mathf.Clamp01((clearance - .005f) / .012f) * Mathf.Clamp01((.067f - clearance) / .025f);
            float rising = Mathf.Clamp01((horse.Hooves[rightHind].linearVelocity.y - .12f) / .38f);
            float recentlyLoaded = Mathf.Clamp01((.075f - horse.Contacts.TimeSinceLoaded(rightHind)) / .045f);
            float shift = sprintRightHindShortSwing * lift * rising * recentlyLoaded;
            if (shift <= 0f) return false;

            bool adjusted = PrepareFootShift(horse, rightHind, Vector3.forward * shift, 7f);
            if (adjusted) SprintRightHindShortSwingTicks++;
            return adjusted;
        }

        bool PrepareSprintHindRecontactGuard(HorseActor horse, int hind)
        {
            if (horse.Gait.Clock < 2f || horse.RouteSpeed < 2.6f || horse.RouteSpeed > 4.8f ||
                horse.HoofContact[hind] || horse.Contacts.Load[hind] >= .05f)
                return false;
            float window;
            if (sprintHindRecontactEarlyPhase)
            {
                bool otherSupport = false;
                for (int leg = 0; leg < 4; leg++)
                    otherSupport |= leg != hind && horse.HoofContact[leg] && horse.Contacts.Load[leg] >= .05f;
                if (!otherSupport) return false;
                float phase = horse.Locomotion.Phase;
                window = Mathf.Max(Mathf.Clamp01((phase - .85f) / .04f), Mathf.Clamp01((.11f - phase) / .04f));
            }
            else
            {
                int oppositeFore = hind == 2 ? 1 : 0;
                float lastLanding = horse.Gait.ValidLandingTime(hind);
                if (horse.Gait.ValidLandingTime(oppositeFore) > lastLanding) return false;
                float age = horse.Gait.Clock - lastLanding;
                float maximumAge = .80f / horse.Locomotion.GallopCadence;
                window = Mathf.Clamp01((age - .1f) / .025f) * Mathf.Clamp01((maximumAge - age) / .025f);
            }
            float clearance = horse.HoofClearance(hind);
            float room = Mathf.Clamp01((clearance - .003f) / .011f) * Mathf.Clamp01((.075f - clearance) / .020f);
            float descent = Mathf.Clamp01((-horse.Hooves[hind].linearVelocity.y - .20f) / .45f);
            float shift = sprintHindRecontactGuard * window * room * descent;
            if (shift <= 0f) return false;

            bool adjusted = PrepareFootShift(horse, hind, horse.LocalDirection(Vector3.up) * shift, 7f);
            if (adjusted) SprintHindRecontactGuardTicks++;
            return adjusted;
        }

        bool PrepareSprintBilateralTouchdown(HorseActor horse, int leading)
        {
            int other = leading ^ 1;
            if (horse.RouteSpeed < 3.2f || horse.RouteSpeed > 4.8f || horse.Gait.Quality >= 2f / 3f ||
                !horse.HoofContact[other] || horse.Contacts.Load[other] < .05f ||
                horse.HoofContact[leading] || horse.Contacts.Load[leading] >= .05f)
                return false;
            float clearance = horse.HoofClearance(leading);
            float descent = -horse.Hooves[leading].linearVelocity.y;
            float age = horse.Gait.Clock - horse.Gait.ValidLandingTime(other);
            float spacing = Mathf.Clamp(horse.Gait.Period * .08f, .02f, .06f) + .01f;
            if (clearance < .003f || clearance > .080f || descent < .20f || age < 0f || age >= spacing)
                return false;
            float shift = sprintBilateralTouchdown * Mathf.Clamp01((spacing - age) / .018f);
            bool adjusted = PrepareFootShift(horse, leading, horse.LocalDirection(Vector3.up) * shift, 7f);
            if (adjusted) SprintBilateralTouchdownTicks++;
            return adjusted;
        }

        bool PrepareSprintLeftForeTransfer(HorseActor horse)
        {
            const int leftFore = 0, rightFore = 1, leftHind = 2;
            if (horse.Gait.Clock < 1.1f || horse.Gait.Clock > 3.2f || horse.RouteSpeed < 2.35f || horse.RouteSpeed > 3.05f ||
                horse.HoofContact[leftFore] || horse.Contacts.Load[leftFore] >= .05f ||
                !horse.HoofContact[rightFore] || horse.Contacts.Load[rightFore] < .25f ||
                !horse.HoofContact[leftHind] || horse.Contacts.Load[leftHind] < .18f)
                return false;

            float clearance = horse.HoofClearance(leftFore);
            if (clearance < .004f || clearance > .04f || horse.Hooves[leftFore].linearVelocity.y > -.20f)
                return false;

            bool adjusted = PrepareFootShift(horse, leftFore, horse.LocalDirection(Vector3.up) * sprintLeftForeTransfer, 6f);
            if (adjusted) SprintLeftForeTransferTicks++;
            return adjusted;
        }

        bool PrepareSprintRightForePeakLimit(HorseActor horse)
        {
            const int leftFore = 0, rightHind = 3;
            if (horse.Gait.Clock < 2f || horse.RouteSpeed < 2.6f || horse.RouteSpeed > 4.8f ||
                horse.HoofContact[leftFore] || horse.Contacts.Load[leftFore] >= .05f)
                return false;
            float landing = horse.Gait.ValidLandingTime(rightHind);
            if (horse.Gait.ValidLandingTime(leftFore) >= landing) return false;
            float age = horse.Gait.Clock - landing;
            float window = Mathf.Clamp01((age - .06f) / .035f) *
                Mathf.Clamp01((.80f / horse.Locomotion.GallopCadence - age) / .025f);
            float flightTravel = Mathf.Clamp01((horse.Gait.ForwardTravelSinceLiftoff(leftFore) - .05f) / .11f);
            float torsoRise = Mathf.Max(0f, horse.TorsoClearance - horse.RestTorsoClearance);
            float excess = horse.HoofClearance(leftFore) - torsoRise - .16f * horse.LegLength(leftFore);
            float shift = Mathf.Min(sprintRightForePeakLimit, excess) * window * flightTravel;
            if (shift <= 0f) return false;

            bool adjusted = PrepareFootShift(horse, leftFore, horse.LocalDirection(Vector3.down) * shift, 7f);
            if (adjusted) SprintRightForePeakTicks++;
            return adjusted;
        }

        bool PrepareCruiseLeftObservedDiagonal(HorseActor horse)
        {
            const int rightFore = 1, leftHind = 2;
            if (horse.RouteSpeed < 1.35f || horse.HoofContact[leftHind] || horse.Contacts.Load[leftHind] >= .05f ||
                horse.Hooves[leftHind].linearVelocity.y > .18f)
                return false;

            float section = Mathf.Clamp01((horse.RouteS - 40f) / 2f) * Mathf.Clamp01((49f - horse.RouteS) / 2f);
            if (section <= 0f) return false;

            float rightForeClock = horse.Gait.Clock - horse.Gait.ValidLandingTime(rightFore);
            float contact = horse.HoofContact[rightFore] && horse.Contacts.Load[rightFore] >= .05f ?
                Mathf.Clamp01((.065f - rightForeClock) / .035f) : 0f;
            float approach = Mathf.Clamp01((.065f - horse.HoofClearance(rightFore)) / .04f) *
                Mathf.Clamp01((-horse.Hooves[rightFore].linearVelocity.y - .50f) / .6f);
            float clearance = horse.HoofClearance(leftHind);
            float room = Mathf.Clamp01((clearance - .025f) / .04f) * Mathf.Clamp01((.19f - clearance) / .05f);
            float displacement = cruiseLeftObservedDiagonal * section * Mathf.Max(contact, approach) * room;
            if (displacement <= 0f) return false;

            bool adjusted = PrepareFootShift(horse, leftHind, horse.LocalDirection(Vector3.down) * displacement, 9f);
            if (adjusted) CruiseLeftObservedDiagonalTicks++;
            return adjusted;
        }

        bool PrepareCruiseRightObservedDiagonal(HorseActor horse)
        {
            const int leftFore = 0, rightHind = 3;
            float foreDescent = -horse.Hooves[leftFore].linearVelocity.y;
            if (horse.RouteSpeed < 1.35f || horse.HoofContact[leftFore] || foreDescent < .3f) return false;

            float section = Mathf.Clamp01((horse.RouteS - 58f) / 2f) * Mathf.Clamp01((77f - horse.RouteS) / 2f);
            float clearance = horse.HoofClearance(leftFore);
            float room = Mathf.Clamp01((clearance - .003f) / .012f) * Mathf.Clamp01((.065f - clearance) / .022f);
            if (section <= 0f || room <= 0f) return false;

            float hindAge = horse.Gait.Clock - horse.Gait.ValidLandingTime(rightHind);
            float recentSupport = horse.HoofContact[rightHind] && horse.Contacts.Load[rightHind] >= .05f ?
                Mathf.Clamp01((.050f - hindAge) / .025f) : 0f;
            float hindDescent = -horse.Hooves[rightHind].linearVelocity.y;
            float imminentSupport = !horse.HoofContact[rightHind] && hindDescent >= .35f ?
                Mathf.Clamp01((.035f - horse.HoofClearance(rightHind) / hindDescent) / .025f) : 0f;
            float shift = cruiseRightObservedDiagonal * section * room * Mathf.Max(recentSupport, imminentSupport);
            if (shift <= 0f) return false;

            bool adjusted = PrepareFootShift(horse, leftFore, horse.LocalDirection(Vector3.down) * shift, 4f);
            if (adjusted) CruiseRightObservedDiagonalTicks++;
            return adjusted;
        }

        bool PrepareCruiseLeftOvalObservedDiagonal(HorseActor horse)
        {
            if (horse.RouteSpeed < 2.2f || horse.RouteSpeed > 3.6f) return false;
            bool adjusted = PrepareCruiseHindTouchdown(horse, 1, 2,
                cruiseLeftOvalObservedDiagonal * Mathf.Clamp01((horse.RouteS - 6f) / 3f), true, .25f);
            if (adjusted) CruiseLeftObservedDiagonalTicks++;
            return adjusted;
        }

        bool PrepareCruiseRightReversalDiagonal(HorseActor horse)
        {
            if (horse.RouteSpeed < 1f || horse.RouteSpeed > 2.4f) return false;
            float section = Mathf.Clamp01((horse.RouteS - 38f) / 2f) * Mathf.Clamp01((62f - horse.RouteS) / 2f);
            bool adjusted = PrepareCruiseHindTouchdown(horse, 0, 3, cruiseRightReversalDiagonal * section, false, .20f);
            if (adjusted) CruiseRightReversalDiagonalTicks++;
            return adjusted;
        }

        bool PrepareCruiseHindTouchdown(HorseActor horse, int fore, int hind, float displacement, bool forecast, float minDescent)
        {
            if (displacement <= 0f || horse.HoofContact[hind] || -horse.Hooves[hind].linearVelocity.y < minDescent) return false;
            float clearance = horse.HoofClearance(hind);
            float room = Mathf.Clamp01((clearance - .004f) / .014f) * Mathf.Clamp01((.09f - clearance) / .023f);
            if (room <= 0f) return false;

            float foreAge = horse.Gait.Clock - horse.Gait.ValidLandingTime(fore);
            float recentSupport = horse.HoofContact[fore] && horse.Contacts.Load[fore] >= .05f ?
                Mathf.Clamp01((.055f - foreAge) / .025f) : 0f;
            float foreDescent = -horse.Hooves[fore].linearVelocity.y;
            float nearSupport = forecast && !horse.HoofContact[fore] && foreDescent >= .35f ?
                Mathf.Clamp01((.035f - horse.HoofClearance(fore) / foreDescent) / .025f) : 0f;
            float shift = displacement * room * Mathf.Max(recentSupport, nearSupport);
            if (shift <= 0f) return false;

            return PrepareFootShift(horse, hind, horse.LocalDirection(Vector3.down) * shift, 4f);
        }

        bool PrepareTrailingForeDrop(HorseActor horse, int fore, float distance)
        {
            bool rightLead = fore == 0;
            if (horse.GaitProgram.Current.lead != (rightLead ? "right" : "left") || horse.Gait.Clock < 2.5f ||
                horse.RouteSpeed < 3f || horse.RouteSpeed > 4.8f || horse.TorsoGrounded ||
                horse.HoofContact[0] || horse.HoofContact[1] || horse.Contacts.Load[fore] >= .05f)
                return false;
            bool hindSupport = (horse.HoofContact[2] && horse.Contacts.Load[2] >= .05f) ||
                (horse.HoofContact[3] && horse.Contacts.Load[3] >= .05f);
            if (!hindSupport) return false;
            float phase = horse.Locomotion.Phase;
            float clearance = horse.HoofClearance(fore);
            float start = rightLead ? .60f : .63f, end = rightLead ? .86f : .91f;
            float window = Mathf.Clamp01((phase - start) / .075f) * Mathf.Clamp01((end - phase) / .07f);
            if (rightLead && sprintRightForeContactClock)
            {
                const int rightHind = 3;
                float landed = horse.Gait.ValidLandingTime(rightHind);
                if (landed <= horse.Gait.ValidLandingTime(0) || landed <= horse.Gait.ValidLandingTime(1))
                    return false;
                float age = horse.Gait.Clock - landed;
                window = Mathf.Clamp01((age - .015f) / .045f) * Mathf.Clamp01((.24f - age) / .05f);
                if (sprintRightForeContactAfter > 0f)
                    window *= Mathf.Clamp01((horse.RouteS - sprintRightForeContactAfter) / 2f);
            }
            float room = Mathf.Clamp01((clearance - .025f) / .04f) * Mathf.Clamp01((.19f - clearance) / .045f);
            Vector3 shift = horse.LocalDirection(Vector3.down) * (distance * window * room);
            return PrepareFootShift(horse, fore, shift, 7f);
        }

        bool PrepareLeftHindRollSupport(HorseActor horse)
        {
            const int leftHind = 2, rightHind = 3;
            float clock = horse.Gait.Clock;
            if (horse.GaitProgram.Current.lead != "left" || clock <= 2.35f || clock >= 3.65f ||
                horse.RouteSpeed < 2.2f || horse.RouteSpeed > 4.8f || horse.TorsoGrounded ||
                !horse.HoofContact[leftHind] || horse.Contacts.Load[leftHind] < .05f ||
                horse.HoofContact[rightHind] && horse.Contacts.Load[rightHind] >= .05f)
                return false;
            float rightSideHeight = Vector3.Dot(horse.Torso.rotation * Vector3.right, Vector3.up);
            float roll = Mathf.Clamp01((rightSideHeight - .16f) / .16f) * Mathf.Clamp01((.48f - rightSideHeight) / .10f);
            float time = Mathf.Clamp01((clock - 2.35f) / .20f) * Mathf.Clamp01((3.65f - clock) / .15f);
            float gain = sprintLeftHindRollSupport * roll * time * Mathf.Clamp01(horse.Contacts.Load[leftHind] / .35f);
            bool adjusted = PrepareFootShift(horse, leftHind, horse.LocalDirection(Vector3.down) * gain, 7f);
            if (adjusted) SprintLeftHindRollSupportTicks++;
            return adjusted;
        }

        bool PrepareUnloadingLift(HorseActor horse, int leg)
        {
            float load = horse.Contacts.Load[leg];
            float pace = Mathf.Clamp01((horse.RouteSpeed - 3.05f) / .25f);
            if (pace == 0f || load >= .45f) return false;
            Vector3 direction = horse.Route.Sample(horse.RouteS).tangent;
            float backward = -Vector3.Dot(horse.Contacts.RelativeVelocity[leg], direction);
            float weight = pace * Mathf.Clamp01((backward - 1.4f) / 2f) * Mathf.Clamp01((.45f - load) / .25f);
            bool applied = PrepareFootShift(horse, leg, horse.LocalDirection(Vector3.up) * (sprintUnloadingLift * weight), 5f);
            if (applied) SprintUnloadingLiftTicks++;
            return applied;
        }

        void UpdatePassiveHoofDamping(HorseActor horse)
        {
            Vector3 tangent = horse.Route.Sample(horse.RouteS).tangent;
            float pace = Mathf.Clamp01((horse.RouteSpeed - 3f) / .30f);
            for (int hind = 0; hind < 2; hind++)
            {
                int leg = hind + 2;
                var hoof = horse.LegJoints[leg * 4 + 3];
                var drive = hoof.Joint.slerpDrive;
                if (!passiveHoofDampersReady) passiveHoofBaseDampers[hind] = drive.positionDamper;
                float weight = 0f;
                if (horse.Contacts.Load[leg] >= .05f && pace > 0f)
                {
                    Vector3 relative = hoof.Body.angularVelocity - hoof.Joint.connectedBody.angularVelocity;
                    Vector3 arm = horse.Contacts.Point[leg] - hoof.Body.worldCenterOfMass;
                    Vector3 direction = Vector3.ProjectOnPlane(tangent, horse.Contacts.Normal[leg]).normalized;
                    float backward = -Vector3.Dot(Vector3.Cross(relative, arm), direction);
                    weight = pace * Mathf.Clamp01((backward - .30f) / .90f);
                }
                float damping = passiveHoofBaseDampers[hind] * (1f + sprintPassiveHoofDamping * weight);
                if (weight > 0f) SprintPassiveHoofTicks++;
                if (drive.positionDamper == damping) continue;
                drive.positionDamper = damping;
                hoof.Joint.slerpDrive = drive;
            }
            passiveHoofDampersReady = true;
        }

        void StabilizeSprintSupportVelocity(HorseActor horse)
        {
            Vector3 tangent = horse.Route.Sample(horse.RouteS).tangent;
            float pace = Mathf.Clamp01((horse.RouteSpeed - 3f) / .30f);
            for (int hind = 0; hind < 2; hind++)
            {
                int leg = hind + 2;
                if (hindLoadTicks[hind] < 4 || pace == 0f) continue;
                Vector3 normal = horse.Contacts.Normal[leg];
                Vector3 direction = Vector3.ProjectOnPlane(tangent, normal).normalized;
                float backward = -Vector3.Dot(horse.Contacts.RelativeVelocity[leg], direction);
                float correction = Mathf.Clamp((backward - .75f) * sprintSupportDamping * pace, 0f, 1.2f);
                if (correction == 0f) continue;
                SprintSupportVelocityTicks++;

                // Project onto the measured tangent using the actual joint axes
                // and last grounded contact point. Only the velocity drive changes.
                Vector3 point = horse.Contacts.Point[leg];
                float denominator = .00006f;
                int first = leg * 4;
                for (int part = 0; part < 3; part++)
                {
                    var joint = horse.LegJoints[first + part];
                    var parent = joint.Joint.connectedBody;
                    Vector3 hinge = parent.position + parent.rotation * joint.Joint.connectedAnchor;
                    Vector3 axis = parent.rotation * joint.AxisInParent * (joint.BodySign * Mathf.Deg2Rad);
                    float derivative = Vector3.Dot(Vector3.Cross(axis, point - hinge), direction);
                    sprintSpeedJacobian[part] = derivative;
                    denominator += derivative * derivative;
                }
                for (int part = 0; part < 3; part++)
                {
                    int channel = first + (part == 0 ? 0 : part + 1);
                    float delta = correction * sprintSpeedJacobian[part] / denominator;
                    Velocity[channel] += Mathf.Clamp(delta, -120f, 120f);
                }
            }
        }

        bool PrepareRightSStanceSlip(HorseActor horse)
        {
            const int leftHind = 2;
            var route = horse.Route;
            var program = horse.GaitProgram;
            if (route == null || route.Definition.closed || route.Definition.name != "s" || program.Plan.steps.Length != 1 ||
                program.Current.Task != 1 || program.Current.lead != "right" || Mathf.Abs(program.Current.speed - 3f) > .001f ||
                horse.Locomotion.DesiredYaw >= -.10f || !horse.HoofContact[leftHind] || horse.Contacts.Load[leftHind] <= .05f)
                return false;
            float progress = horse.RouteS / route.RaceLength;
            float arc = Mathf.Clamp01((progress - .335f) / .04f) * Mathf.Clamp01((.59f - progress) / .04f);
            float pace = Mathf.Clamp01((horse.RouteSpeed - .70f) / .45f) * Mathf.Clamp01((2.40f - horse.RouteSpeed) / .40f);
            if (arc <= 0f || pace <= 0f) return false;
            Vector3 tangent = route.Sample(horse.RouteS).tangent;
            float backward = -Vector3.Dot(horse.Contacts.RelativeVelocity[leftHind], tangent);
            float magnitude = .032f * rightSStanceSlipGain * arc * pace *
                Mathf.Clamp01((backward - .45f) / 1.05f) * Mathf.Clamp01((horse.Contacts.Load[leftHind] - .05f) / .27f);
            bool adjusted = PrepareFootShift(horse, leftHind, horse.LocalDirection(tangent) * magnitude, 4f);
            if (adjusted) RightSStanceSlipTicks++;
            return adjusted;
        }

        void StabilizeLeftSForeLateralVelocity(HorseActor horse)
        {
            const int rightFore = 1, lateralChannel = rightFore * 4 + 1;
            var route = horse.Route;
            var current = horse.GaitProgram.Current;
            if (route == null || route.Definition.closed || route.Definition.name != "s" || current.Task != 1 ||
                current.lead != "left" || Mathf.Abs(current.speed - 3f) > .001f || horse.Locomotion.DesiredYaw >= -.10f ||
                !horse.HoofContact[rightFore] || horse.Contacts.Load[rightFore] <= .05f)
                return;
            float distance = horse.RouteS;
            float window = Mathf.Clamp01((distance - 41.5f) / 2.5f) * Mathf.Clamp01((49.5f - distance) / 2f);
            float pace = Mathf.Clamp01((horse.RouteSpeed - .70f) / .45f);
            if (window <= 0f || pace <= 0f) return;

            var direction = route.Sample(distance).right;
            float outward = Vector3.Dot(horse.Contacts.RelativeVelocity[rightFore], direction);
            float change = leftSForeLateralDamping * window * pace * Mathf.Clamp(outward - .35f, 0f, 1.2f);
            if (change <= 0f) return;

            float derivative = Vector3.Dot(ContactLateralJointJacobian(horse, rightFore), direction);
            float correction = Mathf.Clamp(-change * derivative / (derivative * derivative + .00006f), -100f, 100f);
            if (Mathf.Abs(correction) <= .01f) return;
            Velocity[lateralChannel] += correction;
            LeftSForeLateralDampingTicks++;
        }

        void StabilizeSprintHindLateralVelocity(HorseActor horse)
        {
            int hind = horse.GaitProgram.Current.lead == "right" ? 3 : 2;
            if (hindLoadTicks[hind - 2] < 8 || !horse.HoofContact[hind] || horse.Contacts.Load[hind] < .12f ||
                horse.RouteSpeed < 3.2f || horse.RouteSpeed > 4.8f) return;
            float landingAge = horse.Gait.Clock - horse.Gait.ValidLandingTime(hind);
            if (landingAge < .07f || landingAge > .25f) return;

            var course = horse.Route.Sample(horse.RouteS);
            Vector3 contactVelocity = horse.Contacts.RelativeVelocity[hind];
            float lateralSpeed = Vector3.Dot(contactVelocity, course.right);
            float excess = Mathf.Clamp(Mathf.Abs(lateralSpeed) - .75f, 0f, 2.5f);
            if (excess <= 0f) return;

            Vector3 jacobian = ContactLateralJointJacobian(horse, hind);
            float derivative = Vector3.Dot(jacobian, course.right);
            float correction = -Mathf.Sign(lateralSpeed) * excess * derivative / (derivative * derivative + .00006f);
            correction = sprintHindLateralSlip * Mathf.Clamp(correction, -100f, 100f);
            if (sprintHindLongitudinalGuard)
            {
                float longitudinalSpeed = Vector3.Dot(contactVelocity, course.tangent);
                float predictedChange = correction * Vector3.Dot(jacobian, course.tangent);
                float maximumAbsoluteSpeed = Mathf.Abs(longitudinalSpeed);
                if (Mathf.Abs(predictedChange) > 1e-5f && Mathf.Abs(longitudinalSpeed + predictedChange) > maximumAbsoluteSpeed)
                {
                    float guardedSpeed = Mathf.Clamp(longitudinalSpeed + predictedChange, -maximumAbsoluteSpeed, maximumAbsoluteSpeed);
                    correction *= Mathf.Clamp01((guardedSpeed - longitudinalSpeed) / predictedChange);
                    SprintHindLongitudinalGuardTicks++;
                }
            }
            if (Mathf.Abs(correction) <= .01f) return;
            Velocity[hind * 4 + 1] += correction;
            SprintHindLateralSlipTicks++;
        }

        void StabilizeSprintHindTangentVelocity(HorseActor horse)
        {
            if (horse.RouteSpeed < 3.2f || horse.RouteSpeed > 4.8f ||
                sprintHindEstablishedTangent && horse.GaitEvidence?.GallopingAtCommand != true) return;
            var load = horse.Contacts.Load;
            if (sprintHindSupportTangent && load[2] + load[3] < load[0] + load[1]) return;
            for (int leg = 2; leg < 4; leg++)
            {
                if (hindLoadTicks[leg - 2] < 10 || !horse.HoofContact[leg] || load[leg] < .12f)
                    continue;
                Vector3 normal = horse.Contacts.Normal[leg];
                Vector3 current = Vector3.ProjectOnPlane(horse.Contacts.RelativeVelocity[leg], normal);
                float excess = current.magnitude - .75f;
                if (excess <= 0f) continue;

                Vector3 requested = -current.normalized * (sprintHindTangentVelocity * Mathf.Min(excess, 1.5f));
                if (CorrectContactVelocity(horse,leg,normal,current,requested)) SprintHindTangentVelocityTicks++;
            }
        }

        void StabilizeCanterHindTangentVelocity(HorseActor horse)
        {
            int leg = horse.GaitProgram.Current.lead == "right" ? 2 : 3;
            if (!horse.HoofContact[leg] || horse.Contacts.Load[leg] < .05f)
            {
                canterHindLoadedTicks = 0;
                return;
            }
            canterHindLoadedTicks = Mathf.Min(10,canterHindLoadedTicks + 1);
            if (canterHindLoadedTicks < 10 || horse.Locomotion.PlannedSupport[leg] < .5f) return;
            Vector3 normal = horse.Contacts.Normal[leg];
            Vector3 current = Vector3.ProjectOnPlane(horse.Contacts.RelativeVelocity[leg],normal);
            Vector3 forward = Vector3.ProjectOnPlane(horse.Route.Sample(horse.RouteS).tangent,normal).normalized;
            float excess = -Vector3.Dot(current,forward) - .75f;
            if (excess <= 0f || !CorrectContactVelocity(horse,leg,normal,current,forward * Mathf.Min(excess,1f))) return;
            if (CanterHindTangentVelocityAt < 0f) CanterHindTangentVelocityAt = horse.Gait.Clock;
            CanterHindTangentVelocityTicks++;
        }

        bool CorrectContactVelocity(HorseActor horse,int leg,Vector3 normal,Vector3 current,Vector3 requested)
        {
            int first = leg * 4;
            Vector3 contact = horse.Contacts.Point[leg];
            for (int part = 0; part < 3; part++)
            {
                var joint = horse.LegJoints[first + part];
                var parent = joint.Joint.connectedBody;
                Vector3 pivot = parent.position + parent.rotation * joint.Joint.connectedAnchor;
                Vector3 axis = parent.rotation * joint.AxisInParent * (joint.BodySign * Mathf.Deg2Rad);
                contactVelocityJacobian[part == 0 ? 0 : part + 1] = Vector3.Cross(axis,contact - pivot);
            }
            contactVelocityJacobian[1] = ContactLateralJointJacobian(horse,leg);
            if (!SolveContactTarget(contactVelocityJacobian,requested,out Vector3 solution)) return false;

            float peakRate = 0f;
            Vector3 achieved = Vector3.zero;
            foreach (Vector3 column in contactVelocityJacobian)
            {
                float change = Vector3.Dot(column,solution);
                peakRate = Mathf.Max(peakRate,Mathf.Abs(change));
                achieved += column * change;
            }
            if (peakRate <= .01f) return false;
            float scale = Mathf.Min(1f,90f / peakRate);
            float normalSpeed = Mathf.Abs(Vector3.Dot(achieved,normal));
            if (normalSpeed > .12f) scale = Mathf.Min(scale,.12f / normalSpeed);
            if ((current + scale * Vector3.ProjectOnPlane(achieved,normal)).sqrMagnitude >= current.sqrMagnitude)
                return false;
            for (int channel = 0; channel < contactVelocityJacobian.Length; channel++)
                Velocity[first + channel] += scale * Vector3.Dot(contactVelocityJacobian[channel],solution);
            return true;
        }

        internal static Vector3 ContactLateralJointJacobian(HorseActor horse, int leg)
        {
            var hip = horse.LegJoints[leg * 4];
            var parent = hip.Joint.connectedBody;
            Vector3 anchor = parent.position + parent.rotation * hip.Joint.connectedAnchor;
            Vector3 axis = parent.rotation * hip.SideInParent * Mathf.Deg2Rad;
            Vector3 point = horse.Contacts.Point[leg];
            return Vector3.Cross(axis, point - anchor);
        }

        Vector3 LoadedReleaseShift(HorseActor horse, int hind)
        {
            releaseKinematics ??= new HorseMotionKinematics(horse);
            var targets = releaseKinematics.Measure(0, horse.Gait.Clock);
            if (!targets.targetDerivativeValid || !horse.HoofContact[hind] || horse.Contacts.Load[hind] < .12f ||
                horse.RouteSpeed < 3.2f || horse.RouteSpeed > 4.8f) return Vector3.zero;

            float targetTangentSpeed = targets.targetContactTangentVelocity[hind].magnitude;
            Vector3 normal = horse.Contacts.Normal[hind];
            float rise = Vector3.Dot(targets.targetContactVelocity[hind], normal);
            float transition = Mathf.Clamp01((rise - .65f) / .65f) * Mathf.Clamp01((targetTangentSpeed - 2.5f) / 1.5f);
            return -horse.LocalDirection(normal) * (.024f * sprintLoadedReleaseHold * transition);
        }

        bool PrepareSlipAngles(HorseActor horse, int leg)
        {
            float load = horse.Contacts.Load[leg];
            if (!horse.HoofContact[leg] || load <= .06f || horse.Contacts.PointSlip[leg] <= .55f)
                return false;
            float pace = Mathf.Clamp01((horse.RouteSpeed - 2.15f) / .45f);
            Vector3 velocity = horse.LocalDirection(horse.Contacts.RelativeVelocity[leg]);
            velocity.y = 0f;
            Vector3 shift = Vector3.ClampMagnitude(-velocity * (.025f * slipStanceGain * pace *
                Mathf.Clamp01((load - .06f) / .30f)), .035f);
            return PrepareFootShift(horse, leg, shift, 2.5f);
        }

        bool PrepareFootShift(HorseActor horse, int leg, Vector3 shift, float maxDegrees)
        {
            if (shift.sqrMagnitude < 1e-8f) return false;

            slipKinematics ??= new HorseLegKinematics(horse);
            int first = leg * 4;
            for (int part = 0; part < 3; part++)
            {
                var joint = horse.LegJoints[first + part];
                int channel = first + (part == 0 ? 0 : part + 1);
                slipAngles[part] = Mathf.Clamp(joint.ActionAngle(target.values[channel]), joint.SoftMin, joint.SoftMax);
            }
            float side = target.values[first + 1] * horse.LegJoints[first].Side;
            for (int part = 0; part < 3; part++)
            {
                var joint = horse.LegJoints[first + part];
                float angle = slipAngles[part];
                slipAngles[part] = Mathf.Min(joint.SoftMax, angle + .75f);
                Vector3 above = slipKinematics.ForwardSide(leg, slipAngles, side);
                slipAngles[part] = Mathf.Max(joint.SoftMin, angle - .75f);
                Vector3 below = slipKinematics.ForwardSide(leg, slipAngles, side);
                slipAngles[part] = angle;
                slipJacobian[part] = (above - below) / 1.5f;
            }

            if (!SolveContactTarget(slipJacobian, shift, out Vector3 solution)) return false;
            for (int part = 0; part < 3; part++)
            {
                var joint = horse.LegJoints[first + part];
                float offset = Mathf.Clamp(Vector3.Dot(slipJacobian[part], solution), -maxDegrees, maxDegrees);
                slipAngles[part] = Mathf.Clamp(slipAngles[part] + offset, joint.SoftMin, joint.SoftMax);
            }
            return true;
        }

        static bool SolveContactTarget(Vector3[] jacobian, Vector3 target, out Vector3 solution)
        {
            // Solve in contact space before mapping back to joint coordinates.
            const float damping = .00006f;
            Vector3 x = Vector3.right * damping, y = Vector3.up * damping, z = Vector3.forward * damping;
            foreach (Vector3 column in jacobian)
            {
                x += column * column.x;
                y += column * column.y;
                z += column * column.z;
            }
            Vector3 crossYZ = Vector3.Cross(y, z);
            float determinant = Vector3.Dot(x, crossYZ);
            if (determinant <= 1e-15f)
            {
                solution = Vector3.zero;
                return false;
            }
            solution = new Vector3(Vector3.Dot(target, crossYZ), Vector3.Dot(target, Vector3.Cross(z, x)),
                Vector3.Dot(target, Vector3.Cross(x, y))) / determinant;
            return true;
        }

        public float[] Observation(HorseActor horse)
        {
            var current = horse.GaitProgram.Current;
            var previous = horse.GaitProgram.Previous;
            var data = new float[HorseRaceObservation.GaitState];
            data[Gear(current.Task)] = 1f;
            data[4 + Gear(previous.Task)] = 1f;
            float speedScale = horse.GaitProgram.RacingSprint ? 15f : 4f;
            data[8] = current.speed / speedScale;
            data[9] = previous.speed / speedScale;
            data[10] = current.lead == "right" ? 1f : -1f;
            data[11] = previous.lead == "right" ? 1f : -1f;
            data[12] = Mathf.Clamp01((horse.Gait.Clock - horse.GaitProgram.RequestTime) / 8f);
            data[13] = horse.RouteSpeed / speedScale;
            for (int hoof = 0; hoof < 4; hoof++)
            {
                data[14 + hoof] = horse.HoofContact[hoof] ? 1f : 0f;
                data[18 + hoof] = Mathf.Clamp(horse.Contacts.Load[hoof], 0f, 4f);
            }
            data[22] = Mathf.Clamp01(horse.Gait.Quality);
            data[23] = Mathf.Clamp01(horse.Gait.Period / 2.5f);
            data[24] = horse.Locomotion.DesiredYaw;
            data[25] = PolicyDue(horse) ? 1f : 0f;
            data[26] = Driving ? 1f : 0f;
            data[27] = ObservationMarker;
            return data;
        }

        static int Gear(int task) => task < 0 ? 0 : task + 1;

        public static HorseGaitPlan TrainingPlan(int stage, int seed, int area, int episode)
        {
            var random = new System.Random(unchecked(seed + area * 100003 + episode * 19447));
            string lead = ((area / 4 + episode) & 1) == 0 ? "left" : "right";
            int kind = (area + episode) % 4;
            int from = kind == 2 ? 4 : 1, to = from == 4 ? 1 : 4;
            if (kind == 0 && ((area / 8 + episode) & 1) == 0) from = 4;
            if (stage > 1 && (area / 4 + episode) % 4 != 0)
            {
                int maximum = stage >= 3 ? 5 : 4;
                if (stage == 3) { from = 5; kind = 0; }
                else
                {
                    from = random.Next(maximum + 1);
                    to = (from + 1 + random.Next(maximum)) % (maximum + 1);
                    if (kind == 1 && from > to || kind == 2 && from < to) (from, to) = (to, from);
                }
            }
            float change = 4f + (float)random.NextDouble() * 4f;
            var first = Command(from, 0f, lead);
            var second = Command(to, change, lead);
            var third = Command(from, change + 2f + (float)random.NextDouble() * 5f, lead);
            return new HorseGaitPlan { version = 2, steps = kind == 0 ? new[] { first } :
                kind == 3 ? new[] { first, second, third } : new[] { first, second } };
        }

        static HorseGaitCommand Command(int gear, float time, string lead)
        {
            var config = HorseGaitCommands.Config;
            string gait = gear == 0 ? "walk" : gear < 4 ? "trot" : gear == 4 ? "canter" : "gallop";
            float speed = gear == 0 ? config.walk : gear < 4 ? config.trot[gear - 1] :
                gear == 4 ? config.canter : config.gallop;
            return new HorseGaitCommand { at = time, gait = gait, speed = speed, lead = lead };
        }
    }
}
