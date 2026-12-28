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
}
