using System;
using EFT;
using EFT.Animations;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Runtime;

internal static partial class RecoilController
{
    // Live first-person rigid HandsHierarchy IK hand latch per (Ads, LeftStance) posture (4 slots, zero allocations).
    // Automatically tracks posture-changing hand animations (e.g. unmodded PKM Hip-Fire top carry handle
    // vs ADS ammo-box hold, SA-1 top carry handle, and any modded weapon) without per-weapon hardcoding.
    internal readonly struct LatchedPostureHands
    {
        public readonly bool Valid;
        public readonly Vector3 FiringHandLocal;
        public readonly Vector3 SupportHandLocal;
        public readonly double ReachM;
        public readonly double SupportDropBelowBoreM;

        public LatchedPostureHands(Vector3 firingHandLocal, Vector3 supportHandLocal, double reachM, double supportDropBelowBoreM)
        {
            Valid = true;
            FiringHandLocal = firingHandLocal;
            SupportHandLocal = supportHandLocal;
            ReachM = reachM;
            SupportDropBelowBoreM = supportDropBelowBoreM;
        }
    }

    private static readonly LatchedPostureHands[] _postureHands = new LatchedPostureHands[4];
    private static int _lastPostureSlot = -1;
    private static float _postureStableTime;
    private static bool _hasPrevPalmSample;
    private static Vector3 _prevLeftPalmLocal;
    private static Transform? _cachedLeftGripPose;
    private static float _revalCooldown;
    private static float _revalDriftTime;

    private const float RevalidateIntervalS = 0.40f;
    private const float RevalidateShiftThresholdM = 0.035f;
    private const float RevalidateConfirmTimeS = 0.12f;

    internal static bool TryGetLivePostureHands(bool ads, bool leftStance, out LatchedPostureHands hands)
    {
        int slot = (ads ? 2 : 0) | (leftStance ? 1 : 0);
        hands = _postureHands[slot];
        return hands.Valid;
    }

    private static void ClearLatchedPostureHands()
    {
        for (int i = 0; i < _postureHands.Length; i++)
            _postureHands[i] = default;
        _lastPostureSlot = -1;
        _postureStableTime = 0f;
        _hasPrevPalmSample = false;
        _cachedLeftGripPose = null;
        _revalCooldown = 0f;
        _revalDriftTime = 0f;
        Simulator.Operator.HasLiveSupportHand = false;
    }

    /// <summary>
    /// Samples EFT's first-person support-hand IK target rigidly inside <c>HandsHierarchy.Self</c>
    /// (exact scale-free mirror of <c>Player.IkProcess</c>, blending <c>weapon_L_IK_marker</c> toward the deepest
    /// Left <c>GripPose</c> and shifting from the radiocarpal wrist joint to palm center) and latches it per
    /// <c>(Ads, LeftStance)</c> posture once ADS blend has settled and the weapon animator is idle and stationary
    /// for 60 ms. Once latched, performs lightweight periodic idle re-validation (every 0.40 s) so posture or
    /// grip changes update cleanly without thrashing during recoil or animation blends.
    /// </summary>
    private static bool UpdateLivePostureHands(
        Player player,
        ProceduralWeaponAnimation pwa,
        Player.FirearmController? fc,
        PhysicsOperatorState op,
        float deltaTime)
    {
        bool prevHas = op.HasLiveSupportHand;
        double prevReach = op.LiveSupportReachM;
        double prevDrop = op.LiveSupportDropBelowBoreM;

        // Pistols without a mounted foregrip are always held two-handed around the firing grip; never latch a rifle reach line.
        if (Simulator.Archetype.IsPistol && !_lastDiag.HasMountedForegrip)
        {
            op.HasLiveSupportHand = false;
            return prevHas;
        }

        // Wait for 3D-Rigid weapon mount synthesis to settle so weapon-swap frames never latch transient prefab data.
        if (!_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal))
        {
            op.HasLiveSupportHand = false;
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return prevHas;
        }

        int slot = (op.Ads ? 2 : 0) | (op.LeftStance ? 1 : 0);
        if (slot != _lastPostureSlot)
        {
            _lastPostureSlot = slot;
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalCooldown = 0f;
            _revalDriftTime = 0f;
        }

        float dt = Mathf.Clamp(deltaTime, 0.001f, 0.1f);
        bool alreadyLatched = _postureHands[slot].Valid;
        bool changedFromPrev;

        if (alreadyLatched)
        {
            LatchedPostureHands h = _postureHands[slot];
            op.HasLiveSupportHand = true;
            op.LiveSupportReachM = h.ReachM;
            op.LiveSupportDropBelowBoreM = h.SupportDropBelowBoreM;
            changedFromPrev = prevHas != op.HasLiveSupportHand
                || Math.Abs(prevReach - op.LiveSupportReachM) > 0.015
                || Math.Abs(prevDrop - op.LiveSupportDropBelowBoreM) > 0.015;

            // Lightweight periodic idle re-validation: skip work between checks unless already confirming a drift
            if (_revalDriftTime <= 0f)
            {
                _revalCooldown += dt;
                if (_revalCooldown < RevalidateIntervalS)
                    return changedFromPrev;
                _revalCooldown = 0f;
            }
        }
        else
        {
            // Not latched yet for this posture: keep static rig active while waiting for idle settle
            op.HasLiveSupportHand = false;
            changedFromPrev = prevHas;
        }

        // Gate on settled ADS blend (prevents latching mid-ADS transition frames or mounted/bipod overrides!)
        float aimWt = pwa._aimingWeight;
        bool adsBlendSettled = op.Ads ? (aimWt >= 0.92f) : (aimWt <= 0.08f);
        if (!adsBlendSettled
            || pwa.IsMountedState
            || fc == null || _burstShots > 0 || player.IsSprintEnabled || player.LeftHandInteractionTarget != null
            || Mathf.Abs(pwa.BlindfireBlender.Value) > 0.25f)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }
        MovementContext? mc = player.MovementContext;
        if (mc != null && !mc.IsGrounded)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }
        if (fc.IsInReloadOperation() || fc.IsInventoryOpen())
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }
        FirearmsAnimator? anim = fc.FirearmsAnimator;
        if (anim == null || !anim.IsIdling() || anim.IsHandsProcessing())
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }
        if (anim.LACTIONS_LAYER_INDEX >= 0
            && (anim.GetLayerWeight(anim.LACTIONS_LAYER_INDEX) >= 0.01f
                || (anim.Animator != null && anim.Animator.IsInTransition(anim.LACTIONS_LAYER_INDEX))))
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }

        TransformLinks? hier = fc.HandsHierarchy;
        Transform? hierRoot = hier != null ? hier.Self : null;
        Transform? lMarker = hier != null ? hier.GetTransformOutOfRangeSafe(ECharacterWeaponBones.weapon_L_IK_marker) : null;
        Transform? lGripRef = hier != null ? hier.GetTransformOutOfRangeSafe(ECharacterWeaponBones.weapon_L_hand_marker) : null;
        PlayerSpring? hc = pwa.HandsContainer;
        Transform? weaponTf = hc != null ? hc.Weapon : null;
        Transform? fp = (fc.CurrentFireport != null && fc.CurrentFireport.Original != null)
            ? fc.CurrentFireport.Original
            : (hc != null ? hc.Fireport : null);
        if (hierRoot == null || lMarker == null || weaponTf == null || fp == null)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }

        if (!EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(fp, weaponTf, out Vector3 fpLocal, out Quaternion fpRot)
            || !EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(weaponTf, hierRoot, out Vector3 weaponPosHier, out Quaternion weaponRotHier)
            || !EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(lMarker, hierRoot, out Vector3 lMarkerPosHier, out Quaternion lMarkerRotHier))
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }

        Vector3 fwdLocal = fpRot * Vector3.down;
        if (fwdLocal.sqrMagnitude < 1e-4f) fwdLocal = new Vector3(0f, -1f, 0f);
        else fwdLocal.Normalize();

        Vector3 upLocal = fpRot * Vector3.forward;
        if (upLocal.sqrMagnitude < 1e-4f) upLocal = new Vector3(0f, 0f, 1f);
        else upLocal.Normalize();

        Vector3 rightLocal = Vector3.Cross(upLocal, fwdLocal);
        if (rightLocal.sqrMagnitude < 1e-4f) rightLocal = fpRot * Vector3.right;
        else rightLocal.Normalize();

        // Mirror Player.IkProcess rigidly in HandsHierarchy.Self space (scale-invariant 1:1 meters)
        Vector3 wristPosHier = lMarkerPosHier;
        Quaternion wristRotHier = lMarkerRotHier;
        if (_cachedLeftGripPose != null && lGripRef != null
            && EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(lGripRef, hierRoot, out Vector3 lGripRefPosHier, out _)
            && EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(_cachedLeftGripPose, hierRoot, out Vector3 gripPosHier, out Quaternion gripRotHier))
        {
            float markerDist = Vector3.Distance(lMarkerPosHier, lGripRefPosHier);
            float gripWeight = Mathf.InverseLerp(0.10f, 0f, markerDist);
            // Reject mid-blend hand transitions (0.05..0.90); allow both full GripPose hold (>=0.90) and
            // intentional alternate idle holds where the animator moves weapon_L_IK_marker off the grip (<=0.05).
            if (gripWeight > 0.05f && gripWeight < 0.90f)
            {
                _postureStableTime = 0f;
                _hasPrevPalmSample = false;
                _revalDriftTime = 0f;
                return changedFromPrev;
            }
            wristPosHier = Vector3.Lerp(lMarkerPosHier, gripPosHier, gripWeight);
            wristRotHier = Quaternion.Slerp(lMarkerRotHier, gripRotHier, gripWeight);
        }

        Vector3 palmPosHier = GripPoseAnalyzer.WristToLeftPalmCenter(wristPosHier, wristRotHier);
        Vector3 leftLocal = Quaternion.Inverse(weaponRotHier) * (palmPosHier - weaponPosHier);

        // Sanity-check bounds relative to fireport (rejects mid-equip / holster / off-weapon poses / NaN)
        float lX = Vector3.Dot(leftLocal - fpLocal, rightLocal);
        float lY = Vector3.Dot(leftLocal - fpLocal, upLocal);
        float lBehind = Vector3.Dot(fpLocal - leftLocal, fwdLocal);

        if (float.IsNaN(lX) || float.IsNaN(lY) || float.IsNaN(lBehind)
            || Mathf.Abs(lX) > 0.22f || lY < -0.24f || lY > 0.24f || lBehind < -0.02f || lBehind > 1.45f)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            _revalDriftTime = 0f;
            return changedFromPrev;
        }

        if (alreadyLatched)
        {
            float shiftM = Vector3.Distance(leftLocal, _postureHands[slot].SupportHandLocal);
            if (shiftM <= RevalidateShiftThresholdM)
            {
                _revalDriftTime = 0f;
                _hasPrevPalmSample = false;
                return changedFromPrev;
            }

            // Confirm the shifted palm is stationary for RevalidateConfirmTimeS before updating the latch
            if (!_hasPrevPalmSample)
            {
                _prevLeftPalmLocal = leftLocal;
                _hasPrevPalmSample = true;
                _revalDriftTime = 0.001f;
                return changedFromPrev;
            }

            float maxDriftMove = Mathf.Max(0.005f, 0.05f * dt);
            if (Vector3.Distance(leftLocal, _prevLeftPalmLocal) > maxDriftMove)
            {
                _prevLeftPalmLocal = leftLocal;
                _revalDriftTime = 0.001f;
                return changedFromPrev;
            }

            _prevLeftPalmLocal = leftLocal;
            _revalDriftTime += dt;
            if (_revalDriftTime < RevalidateConfirmTimeS)
                return changedFromPrev;
            _revalDriftTime = 0f;
            _hasPrevPalmSample = false;
        }
        else
        {
            if (!_hasPrevPalmSample)
            {
                _prevLeftPalmLocal = leftLocal;
                _hasPrevPalmSample = true;
                _postureStableTime = 0f;
                return changedFromPrev;
            }

            float maxMove = Mathf.Max(0.004f, 0.045f * dt);
            if (Vector3.Distance(leftLocal, _prevLeftPalmLocal) > maxMove)
            {
                _prevLeftPalmLocal = leftLocal;
                _postureStableTime = 0f;
                return changedFromPrev;
            }

            _prevLeftPalmLocal = leftLocal;
            _postureStableTime += dt;
            if (_postureStableTime < 0.06f)
                return changedFromPrev;
        }

        WeaponPhysicsSnapshot s = Simulator.Snapshot;
        Vector3 pivotBoreLocal = fpLocal - fwdLocal * (float)s.MuzzleDistM;
        Vector3 firingHandLocal = _lastDiag.HasFiringHandAnchor
            ? _lastDiag.FiringHandLocal
            : (pivotBoreLocal + fwdLocal * (float)(s.ArmRig.Active ? s.EffectiveLopM : 0.10));

        double reachM = SafeMath.Clamp(Vector3.Dot(leftLocal - firingHandLocal, fwdLocal), -0.22, 0.60);
        double dropBelowBoreM = SafeMath.Clamp(-Vector3.Dot(leftLocal - fpLocal, upLocal), -0.20, 0.22);

        _postureHands[slot] = new LatchedPostureHands(firingHandLocal, leftLocal, reachM, dropBelowBoreM);
        op.HasLiveSupportHand = true;
        op.LiveSupportReachM = reachM;
        op.LiveSupportDropBelowBoreM = dropBelowBoreM;

        if (RecoilSettings.VerboseLogging.Value)
        {
            string verb = alreadyLatched ? "Re-latched" : "Latched";
            string modeTag = $"{(op.LeftStance ? "L-Swap" : "R-Sh")} {(op.Ads ? "ADS" : "Hip")}";
            string holdKind = dropBelowBoreM < -0.025
                ? $"OVER-BORE +{-dropBelowBoreM * 100:F1}cm"
                : (reachM < 0.08 ? "REAR-STOCK" : "UNDER-BORE");
            string srcTag = _cachedLeftGripPose != null ? "GripPose" : "IKMarker";
            Plugin.Log.LogInfo(
                $"[Hands] {verb} {Simulator.Archetype.Name} ({modeTag}, {srcTag}): reach={reachM * 100:+0.0;-0.0;0.0}cm " +
                $"drop={dropBelowBoreM * 100:+0.0;-0.0;0.0}cm ({holdKind}) | L=({lX * 100:+0.0;-0.0;0.0},{lY * 100:+0.0;-0.0;0.0}cm)");
        }

        return true;
    }
}
