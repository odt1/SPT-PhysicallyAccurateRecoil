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
        if (foregripRailBone == null || weaponTf == null)
            return false;

        try
        {
            GripPose[] poses = foregripRailBone.GetComponentsInChildren<GripPose>(includeInactive: true);
            if (poses == null || poses.Length == 0)
                return false;

            GripPose? commonLeft = null;
            GripPose? fallbackLeft = null;
            bool hasAlternative = false;

            for (int i = 0; i < poses.Length; i++)
            {
                GripPose p = poses[i];
                if (p == null || p.Hand != GripPose.EHand.Left)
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
    }

    /// <summary>
    /// Finds the deepest active <see cref="GripPose"/> for <paramref name="hand"/> under <paramref name="weaponTf"/>,
    /// mirroring EFT's <c>Player.UpdateFirstPersonGrip</c> selection (prefers <see cref="GripPose.EGripType.Common"/>
    /// over <see cref="GripPose.EGripType.Alternative"/>, ignores <see cref="GripPose.EGripType.UnderbarrelWeapon"/>,
    /// and optionally excludes a subtree such as a currently-mounted foregrip during hover-removal preview).
    /// </summary>
    public static bool TryFindDeepestHandPose(
        Transform weaponTf,
        GripPose.EHand hand,
        Transform? excludeSubtree,
        out Transform? poseTransform)
    {
        poseTransform = null;
        if (weaponTf == null)
            return false;

        try
        {
            GripPose[] poses = weaponTf.GetComponentsInChildren<GripPose>(includeInactive: true);
            if (poses == null || poses.Length == 0)
                return false;

            Transform? bestCommon = null;
            int bestCommonDepth = -1;
            Transform? bestFallback = null;
            int bestFallbackDepth = -1;

            for (int i = 0; i < poses.Length; i++)
            {
                GripPose p = poses[i];
                if (p == null || p.Hand != hand || p.transform == null)
                    continue;
                if (p.GripType == GripPose.EGripType.UnderbarrelWeapon)
                    continue;
                if (excludeSubtree != null && IsSameOrDescendant(p.transform, excludeSubtree))
                    continue;

                int depth = ComputeDepthRelativeTo(p.transform, weaponTf);
                if (depth < 0)
                    continue;

                if (p.GripType == GripPose.EGripType.Common)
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

            poseTransform = bestCommon ?? bestFallback;
            return poseTransform != null;
        }
        catch
        {
            poseTransform = null;
            return false;
        }
    }

    /// <summary>
    /// Finds EFT's default bare-weapon left-hand IK marker (<c>weapon_L_hand_marker</c> / <c>weapon_L_IK_marker</c>)
    /// under <paramref name="weaponTf"/> for weapons whose bare receiver/barrel has no <see cref="GripPose"/> component
    /// (e.g. unmodded PKM at 18.4 cm beside the box mag, M249, bare receivers).
    /// </summary>
    public static bool TryFindWeaponLeftHandMarker(Transform weaponTf, out Transform? marker)
    {
        marker = null;
        if (weaponTf == null)
            return false;

        try
        {
            Transform[] children = weaponTf.GetComponentsInChildren<Transform>(includeInactive: true);
            Transform? handMarker = null;
            int handDepth = int.MaxValue;
            Transform? ikMarker = null;
            int ikDepth = int.MaxValue;

            for (int i = 0; i < children.Length; i++)
            {
                Transform t = children[i];
                if (t == null || t == weaponTf)
                    continue;
                string name = t.name;
                if (string.Equals(name, "weapon_L_hand_marker", StringComparison.OrdinalIgnoreCase))
                {
                    int d = ComputeDepthRelativeTo(t, weaponTf);
                    if (d >= 0 && d < handDepth)
                    {
                        handDepth = d;
                        handMarker = t;
                    }
                }
                else if (string.Equals(name, "weapon_L_IK_marker", StringComparison.OrdinalIgnoreCase))
                {
                    int d = ComputeDepthRelativeTo(t, weaponTf);
                    if (d >= 0 && d < ikDepth)
                    {
                        ikDepth = d;
                        ikMarker = t;
                    }
                }
            }

            marker = handMarker ?? ikMarker;
            return marker != null;
        }
        catch
        {
            marker = null;
            return false;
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
