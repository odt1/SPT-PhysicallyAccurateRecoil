using System;
using System.Collections.Generic;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Inspects EFT's native 3D FBBIK <see cref="GripPose"/> components directly on mounted foregrip prefabs
/// in rigid unscaled weapon space, caching measured pose metrics per <c>TemplateId</c> so Weapon Modding
/// hover-compare and Attachment Inspector cards get real 3D wrist geometry automatically.
/// </summary>
internal static class GripPoseAnalyzer
{
    private static readonly Dictionary<string, ForegripPoseMetrics> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<GripPose> GripPoseBuffer = new(16);
    private static readonly List<Transform> TransformBuffer = new(64);

    public static bool TryGetCached(string? templateId, out ForegripPoseMetrics metrics)
    {
        if (!string.IsNullOrEmpty(templateId) && Cache.TryGetValue(templateId!, out metrics))
            return true;
        metrics = ForegripPoseMetrics.None;
        return false;
    }

    public static void ClearCache()
    {
        Cache.Clear();
    }

    /// <summary>
    /// Measures a mounted foregrip's Left-hand Common <see cref="GripPose"/> relative to its parent rail bone
    /// in rigid weapon space (<paramref name="rightLocal"/>, <paramref name="upLocal"/>, <paramref name="fwdLocal"/>),
    /// and caches the result under <paramref name="templateId"/>.
    /// </summary>
    public static bool TryMeasureFromBone(
        Transform foregripRailBone,
        Transform weaponTf,
        Vector3 rightLocal,
        Vector3 upLocal,
        Vector3 fwdLocal,
        string? templateId,
        out ForegripPoseMetrics metrics)
    {
        metrics = ForegripPoseMetrics.None;
        if (foregripRailBone == null || weaponTf == null || !foregripRailBone.gameObject.activeInHierarchy)
            return false;

        try
        {
            GripPoseBuffer.Clear();
            foregripRailBone.GetComponentsInChildren(includeInactive: false, GripPoseBuffer);
            if (GripPoseBuffer.Count == 0)
                return false;

            GripPose? commonLeft = null;
            GripPose? fallbackLeft = null;
            bool hasAlternative = false;

            for (int i = 0; i < GripPoseBuffer.Count; i++)
            {
                GripPose p = GripPoseBuffer[i];
                if (p == null || p.Hand != GripPose.EHand.Left || !p.gameObject.activeInHierarchy)
                    continue;
                if (p.GripType == GripPose.EGripType.Common && commonLeft == null)
                    commonLeft = p;
                else if (p.GripType == GripPose.EGripType.Alternative)
                    hasAlternative = true;
                if (fallbackLeft == null)
                    fallbackLeft = p;
            }

            GripPose? chosen = commonLeft ?? fallbackLeft;
            if (chosen == null || chosen.transform == null)
                return false;

            if (!EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(foregripRailBone, weaponTf, out Vector3 railPos, out _))
                return false;
            if (!EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(chosen.transform, weaponTf, out Vector3 palmPos, out Quaternion palmRot))
                return false;

            Vector3 relPos = palmPos - railPos;
            double latOffsetAbsM = Math.Abs(Vector3.Dot(relPos, rightLocal));
            double dropBelowRailM = -Vector3.Dot(relPos, upLocal);

            Vector3 palmUp = palmRot * Vector3.up;
            Vector3 palmFwd = palmRot * Vector3.forward;

            double uUp = Vector3.Dot(palmUp, upLocal);
            double uFwd = Vector3.Dot(palmUp, fwdLocal);
            double fRight = Vector3.Dot(palmFwd, rightLocal);
            double fFwd = Vector3.Dot(palmFwd, fwdLocal);

            metrics = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(
                latOffsetAbsM: latOffsetAbsM,
                dropBelowRailM: dropBelowRailM,
                uUp: uUp,
                uFwd: uFwd,
                fRight: fRight,
                fFwd: fFwd,
                hasAlternativePose: hasAlternative);

            if (!string.IsNullOrEmpty(templateId))
                Cache[templateId!] = metrics;

            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            GripPoseBuffer.Clear();
        }
    }

    /// <summary>
    /// Measures a mounted foregrip's Left-hand palm center (matching bare handguard GripPose and live
    /// HandsHierarchy IK coordinates) in rigid <paramref name="weaponTf"/> local space.
    /// </summary>
    public static bool TryGetLeftPalmCenterFromBone(
        Transform foregripRailBone,
        Transform weaponTf,
        out Vector3 palmLocal)
    {
        palmLocal = Vector3.zero;
        if (foregripRailBone == null || weaponTf == null || !foregripRailBone.gameObject.activeInHierarchy)
            return false;

        try
        {
            GripPoseBuffer.Clear();
            foregripRailBone.GetComponentsInChildren(includeInactive: false, GripPoseBuffer);
            if (GripPoseBuffer.Count == 0)
                return false;

            GripPose? commonLeft = null;
            GripPose? fallbackLeft = null;
            for (int i = 0; i < GripPoseBuffer.Count; i++)
            {
                GripPose p = GripPoseBuffer[i];
                if (p == null || p.Hand != GripPose.EHand.Left || p.transform == null || !p.gameObject.activeInHierarchy)
                    continue;
                if (p.GripType == GripPose.EGripType.Common && commonLeft == null)
                    commonLeft = p;
                if (fallbackLeft == null)
                    fallbackLeft = p;
            }

            GripPose? chosen = commonLeft ?? fallbackLeft;
            if (chosen == null || chosen.transform == null)
                return false;

            if (!EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(chosen.transform, weaponTf, out Vector3 wristPos, out Quaternion wristRot))
                return false;

            palmLocal = WristToLeftPalmCenter(wristPos, wristRot);
            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            GripPoseBuffer.Clear();
        }
    }

    /// <summary>
    /// Finds the deepest active <see cref="GripPose"/> for <paramref name="hand"/> under <paramref name="weaponTf"/>,
    /// mirroring EFT's <c>Player.UpdateFirstPersonGrip</c> selection (respects <c>activeInHierarchy</c>, prioritizes
    /// active <see cref="GripPose.EGripType.UnderbarrelWeapon"/> poses over <see cref="GripPose.EGripType.Common"/>
    /// on the Left hand, prefers <see cref="GripPose.EGripType.Common"/> over <see cref="GripPose.EGripType.Alternative"/>,
    /// and optionally excludes a subtree such as a currently-mounted foregrip during hover-removal preview).
    /// </summary>
    public static bool TryFindDeepestHandPose(
        Transform weaponTf,
        GripPose.EHand hand,
        Transform? excludeSubtree,
        out Transform? poseTransform)
    {
        poseTransform = null;
        if (weaponTf == null || !weaponTf.gameObject.activeInHierarchy)
            return false;

        try
        {
            GripPoseBuffer.Clear();
            weaponTf.GetComponentsInChildren(includeInactive: false, GripPoseBuffer);
            if (GripPoseBuffer.Count == 0)
                return false;

            Transform? bestUnderbarrel = null;
            int bestUnderbarrelDepth = -1;
            Transform? bestCommon = null;
            int bestCommonDepth = -1;
            Transform? bestFallback = null;
            int bestFallbackDepth = -1;

            for (int i = 0; i < GripPoseBuffer.Count; i++)
            {
                GripPose p = GripPoseBuffer[i];
                if (p == null || p.Hand != hand || p.transform == null || !p.gameObject.activeInHierarchy)
                    continue;
                if (p.GripType == GripPose.EGripType.UnderbarrelWeapon && hand != GripPose.EHand.Left)
                    continue;
                if (excludeSubtree != null && IsSameOrDescendant(p.transform, excludeSubtree))
                    continue;

                int depth = ComputeDepthRelativeTo(p.transform, weaponTf);
                if (depth < 0)
                    continue;

                if (p.GripType == GripPose.EGripType.UnderbarrelWeapon)
                {
                    if (depth > bestUnderbarrelDepth)
                    {
                        bestUnderbarrelDepth = depth;
                        bestUnderbarrel = p.transform;
                    }
                }
                else if (p.GripType == GripPose.EGripType.Common)
                {
                    if (depth > bestCommonDepth)
                    {
                        bestCommonDepth = depth;
                        bestCommon = p.transform;
                    }
                }
                else if (depth > bestFallbackDepth)
                {
                    bestFallbackDepth = depth;
                    bestFallback = p.transform;
                }
            }

            poseTransform = bestUnderbarrel ?? bestCommon ?? bestFallback;
            return poseTransform != null;
        }
        catch
        {
            poseTransform = null;
            return false;
        }
        finally
        {
            GripPoseBuffer.Clear();
        }
    }

    /// <summary>
    /// Rigid local-space offset in EFT's <c>Base HumanLPalm</c> / <c>weapon_L_IK_marker</c> / <c>GripPose</c>
    /// bone frame from the radiocarpal wrist joint to the center of the palm gripping the rail, foregrip, or
    /// carry handle (calibrated against <c>Base HumanLDigit31</c> at <c>(-10.8, +1.2, +0.9) cm</c> across EFT
    /// foregrip and weapon bundles).
    /// </summary>
    public static readonly Vector3 LeftPalmCenterLocalOffset = new(-0.095f, 0.010f, 0.008f);

    /// <summary>
    /// Shifts an EFT left-hand wrist IK transform (<c>GripPose</c> or <c>weapon_L_IK_marker</c>) to the actual
    /// palm-center grip contact point in the same rigid coordinate frame.
    /// </summary>
    public static Vector3 WristToLeftPalmCenter(Vector3 wristPos, Quaternion wristRot)
    {
        return wristPos + wristRot * LeftPalmCenterLocalOffset;
    }

    /// <summary>
    /// Finds EFT's centerline trigger bone (<c>weapon_trigger</c> or <c>mod_trigger</c>) under <paramref name="weaponTf"/>
    /// for integral-grip weapons (M700, M249, MP5, MP-153, RFB, ASh-12, TRG M10, Obrez) that have no separate
    /// <c>mod_pistol_grip</c> socket. Sits consistently ~1.9 cm ahead of the pistol-grip screw plane on the bore centerline.
    /// </summary>
    public static bool TryFindWeaponTriggerBone(
        Transform weaponTf,
        Vector3 fireportRigidPos,
        Vector3 rightLocal,
        Vector3 fwdLocal,
        out Transform? triggerBone,
        out Vector3 rigidPos)
    {
        return TryFindValidatedWeaponHandMarker(
            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
            primaryName: "weapon_trigger",
            secondaryName: "mod_trigger",
            maxLateralAbsM: 0.08f,
            minBehindMuzzleM: 0.05f,
            applyLeftPalmOffset: false,
            out triggerBone,
            out rigidPos);
    }

    /// <summary>
    /// Finds EFT's default bare-weapon left-hand marker (<c>weapon_L_hand_marker</c> static rest bone first,
    /// falling back to <c>weapon_L_IK_marker</c> only when allowed/idle) under <paramref name="weaponTf"/>,
    /// converts it from wrist joint to palm center, and validates that the palm lies near the bore centerline
    /// (<c>|X| &lt;= 10 cm</c> and behind the muzzle) so off-side rest-pose dummy markers (e.g. PKM's side marker
    /// or TRG M10's T-pose dummy) and mid-reload animated IK poses are cleanly rejected.
    /// </summary>
    public static bool TryFindWeaponLeftHandMarker(
        Transform weaponTf,
        Vector3 fireportRigidPos,
        Vector3 rightLocal,
        Vector3 fwdLocal,
        out Transform? marker,
        out Vector3 rigidPos,
        bool allowAnimatedIkFallback = true)
    {
        return TryFindValidatedWeaponHandMarker(
            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
            primaryName: "weapon_L_hand_marker",
            secondaryName: allowAnimatedIkFallback ? "weapon_L_IK_marker" : string.Empty,
            maxLateralAbsM: 0.10f,
            minBehindMuzzleM: 0.02f,
            applyLeftPalmOffset: true,
            out marker,
            out rigidPos);
    }

    /// <summary>
    /// Finds EFT's default right-hand wrist IK marker (<c>weapon_R_IK_marker</c> / <c>weapon_R_hand_marker</c>)
    /// under <paramref name="weaponTf"/> as a last-resort fallback for custom weapons lacking both
    /// <c>mod_pistol_grip</c> and <c>weapon_trigger</c>, rejecting off-side T-pose dummies (<c>|X| &gt; 12 cm</c>).
    /// </summary>
    public static bool TryFindWeaponRightHandMarker(
        Transform weaponTf,
        Vector3 fireportRigidPos,
        Vector3 rightLocal,
        Vector3 fwdLocal,
        out Transform? marker,
        out Vector3 rigidPos)
    {
        return TryFindValidatedWeaponHandMarker(
            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
            primaryName: "weapon_R_IK_marker",
            secondaryName: "weapon_R_hand_marker",
            maxLateralAbsM: 0.12f,
            minBehindMuzzleM: 0.05f,
            applyLeftPalmOffset: false,
            out marker,
            out rigidPos);
    }

    private static bool TryFindValidatedWeaponHandMarker(
        Transform weaponTf,
        Vector3 fireportRigidPos,
        Vector3 rightLocal,
        Vector3 fwdLocal,
        string primaryName,
        string secondaryName,
        float maxLateralAbsM,
        float minBehindMuzzleM,
        bool applyLeftPalmOffset,
        out Transform? marker,
        out Vector3 rigidPos)
    {
        marker = null;
        rigidPos = Vector3.zero;
        if (weaponTf == null || !weaponTf.gameObject.activeInHierarchy)
            return false;

        try
        {
            TransformBuffer.Clear();
            weaponTf.GetComponentsInChildren(includeInactive: false, TransformBuffer);
            Transform? bestPrimary = null;
            Vector3 bestPrimaryPos = Vector3.zero;
            float bestPrimaryLat = float.MaxValue;
            Transform? bestSecondary = null;
            Vector3 bestSecondaryPos = Vector3.zero;
            float bestSecondaryLat = float.MaxValue;

            for (int i = 0; i < TransformBuffer.Count; i++)
            {
                Transform t = TransformBuffer[i];
                if (t == null || t == weaponTf || !t.gameObject.activeInHierarchy)
                    continue;
                string name = t.name;
                bool isPrimary = string.Equals(name, primaryName, StringComparison.OrdinalIgnoreCase);
                bool isSecondary = !isPrimary && !string.IsNullOrEmpty(secondaryName)
                    && string.Equals(name, secondaryName, StringComparison.OrdinalIgnoreCase);
                if (!isPrimary && !isSecondary)
                    continue;

                if (!EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(t, weaponTf, out Vector3 rawPos, out Quaternion rawRot))
                    continue;

                Vector3 pos = applyLeftPalmOffset ? WristToLeftPalmCenter(rawPos, rawRot) : rawPos;
                float absLat = Mathf.Abs(Vector3.Dot(pos - fireportRigidPos, rightLocal));
                float behindMuzzle = Vector3.Dot(fireportRigidPos - pos, fwdLocal);
                if (absLat > maxLateralAbsM || behindMuzzle < minBehindMuzzleM || behindMuzzle > 1.35f)
                    continue;

                if (isPrimary)
                {
                    if (absLat < bestPrimaryLat)
                    {
                        bestPrimaryLat = absLat;
                        bestPrimary = t;
                        bestPrimaryPos = pos;
                    }
                }
                else if (absLat < bestSecondaryLat)
                {
                    bestSecondaryLat = absLat;
                    bestSecondary = t;
                    bestSecondaryPos = pos;
                }
            }

            if (bestPrimary != null)
            {
                marker = bestPrimary;
                rigidPos = bestPrimaryPos;
                return true;
            }
            if (bestSecondary != null)
            {
                marker = bestSecondary;
                rigidPos = bestSecondaryPos;
                return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            TransformBuffer.Clear();
        }
    }

    private static bool IsSameOrDescendant(Transform candidate, Transform ancestor)
    {
        Transform? cur = candidate;
        int guard = 0;
        while (cur != null && guard < 32)
        {
            if (cur == ancestor)
                return true;
            cur = cur.parent;
            guard++;
        }
        return false;
    }

    private static int ComputeDepthRelativeTo(Transform child, Transform ancestor)
    {
        Transform? cur = child;
        int depth = 0;
        while (cur != null && cur != ancestor && depth < 32)
        {
            cur = cur.parent;
            depth++;
        }
        return cur == ancestor ? depth : -1;
    }
}
