using System;
using System.Collections.Generic;
using EFT.InventoryLogic;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Scale-free 3D rigid weapon rig geometry helpers (transform chains, rear buttpad upper-pocket slicing,
/// direct LOD0 mesh centroids, WeaponCustomizer delta accumulation, and hover-compare slot-path bone resolution).
/// Extracted out of <see cref="EftWeaponSynthesizer"/> so EFT item synthesis stays decoupled from Unity mesh math.
/// </summary>
internal static partial class EftWeaponSynthesizer
{
    // Depth of the rearmost stock buttplate slice (8 cm) used to isolate shoulder-pocket height from
    // forward receiver mounts, buffer tubes, and cheek risers.
    private const double ButtpadRearSliceDepthM = 0.080;

    // Human shoulder pocket contacts the upper ~68% of the buttpad face (below the top heel, well above the toe).
    private const double ButtpadUpperPocketFraction = 0.68;

    // Single-mesh stocks longer than 45 cm are full-length one-piece rifle stocks/chassis (Mosin wood, M700 Hogue,
    // SKS, SV-98) whose single GPU AABB spans from buttplate to forend/upper handguard: their rearmost X/Z plane
    // still gives exact 3D LOP, but their global minY/maxY cannot isolate the rear buttplate height cleanly.
    private const double MaxModularButtstockSpanM = 0.45;

    private static readonly List<(double Fwd, double YRel, bool ValidVerticalSlice)> ButtpadStockCornersBuffer = new(64);
    private static readonly List<(double Fwd, double YRel, bool ValidVerticalSlice)> ButtpadDedicatedCornersBuffer = new(32);
    private static readonly List<MeshFilter> OwnMeshFilterBuffer = new(16);
    private static readonly HashSet<Transform> ButtpadSlotSocketBonesBuffer = new();
    private static readonly HashSet<Transform> MassLoopSlotSocketBonesBuffer = new();
    private static readonly HashSet<Transform> OverlaySlotSocketBonesBuffer = new();

    /// <summary>
    /// Populates <paramref name="target"/> with every real child <see cref="Slot"/> socket transform registered in
    /// <paramref name="ccv"/> so own-mesh walkers stop strictly at nested attachment slots (e.g. <c>mod_pistol_grip</c>)
    /// while traversing BSG's internal animation/mesh nodes that also start with <c>mod_</c> (such as Benelli M3's
    /// <c>mod_stock_position</c>, RPD's <c>mod_cover_part_000</c>, and VPO-101's <c>mod_barrel_vpo101_std_LOD0</c>).
    /// </summary>
    internal static HashSet<Transform>? CollectSlotSocketBones(ContainerCollectionView? ccv, HashSet<Transform> target)
    {
        target.Clear();
        if (ccv == null || ccv.ContainerBones == null)
            return null;
        try
        {
            foreach (var kv in ccv.ContainerBones)
            {
                if (kv.Key is Slot && kv.Value != null && kv.Value.Bone != null)
                    target.Add(kv.Value.Bone);
            }
        }
        catch { }
        return target.Count > 0 ? target : null;
    }

    private static bool IsNestedAttachmentSocket(Transform ch, Transform rootModBone, HashSet<Transform>? slotSocketBones)
    {
        if (ReferenceEquals(ch, rootModBone))
            return false;
        if (slotSocketBones != null)
            return slotSocketBones.Contains(ch);
        string nm = ch.name;
        return nm.StartsWith("mod_", StringComparison.OrdinalIgnoreCase)
            && !nm.EndsWith("_position", StringComparison.OrdinalIgnoreCase)
            && nm.IndexOf("LOD", StringComparison.OrdinalIgnoreCase) < 0;
    }

    /// <summary>
    /// Walks localPosition/localRotation/localScale from <paramref name="child"/> strictly below
    /// <paramref name="ancestor"/> so intermediate prefab scale nodes inside the weapon are preserved
    /// while remaining 100% immune to scales above <paramref name="ancestor"/> (EFT <c>RibcageScaleCurrent</c>
    /// FOV compression and <c>WeaponPreview</c> rotator scaling).
    /// </summary>
    internal static bool TryGetRigidTransformRelativeTo(
        Transform? child,
        Transform? ancestor,
        out Vector3 rigidLocalPos,
        out Quaternion rigidLocalRot)
    {
        rigidLocalPos = Vector3.zero;
        rigidLocalRot = Quaternion.identity;

        if (child == null || ancestor == null)
            return false;

        Transform? cur = child;
        int guard = 0;
        while (cur != null && cur != ancestor && guard < 32)
        {
            rigidLocalPos = cur.localRotation * Vector3.Scale(cur.localScale, rigidLocalPos) + cur.localPosition;
            rigidLocalRot = cur.localRotation * rigidLocalRot;
            cur = cur.parent;
            guard++;
        }

        return cur == ancestor;
    }

    /// <summary>
    /// Builds the exact local-to-<paramref name="ancestor"/> affine transform matrix walking strictly below
    /// <paramref name="ancestor"/>, preserving all intermediate prefab <c>localScale</c> nodes inside the weapon
    /// while remaining 100% immune to scales above <paramref name="ancestor"/> (EFT <c>RibcageScaleCurrent</c>
    /// and <c>WeaponPreview</c> rotator scaling).
    /// </summary>
    internal static bool TryGetLocalToAncestorMatrix(
        Transform? child,
        Transform? ancestor,
        out Matrix4x4 localToAncestor)
    {
        localToAncestor = Matrix4x4.identity;
        if (child == null || ancestor == null)
            return false;

        Transform? cur = child;
        int guard = 0;
        while (cur != null && cur != ancestor && guard < 32)
        {
            localToAncestor = Matrix4x4.TRS(cur.localPosition, cur.localRotation, cur.localScale) * localToAncestor;
            cur = cur.parent;
            guard++;
        }

        return cur == ancestor;
    }

    private static void CollectOwnActiveMeshFilters(
        Transform? t,
        Transform rootModBone,
        HashSet<Transform>? slotSocketBones,
        List<MeshFilter> output,
        int depth)
    {
        if (t == null || !t.gameObject.activeInHierarchy || depth > 8)
            return;

        MeshFilter? mf = t.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
            output.Add(mf);

        int count = t.childCount;
        for (int i = 0; i < count; i++)
        {
            Transform ch = t.GetChild(i);
            // Stop strictly at nested attachment Slot sockets (never at internal mod_*_position animation bones!)
            if (IsNestedAttachmentSocket(ch, rootModBone, slotSocketBones))
                continue;
            CollectOwnActiveMeshFilters(ch, rootModBone, slotSocketBones, output, depth + 1);
        }
    }

    /// <summary>
    /// Measures the rearmost stock buttpad face along <paramref name="fwdLocal"/> and its upper shoulder-pocket
    /// vertical drop below the <paramref name="fireportRigidPos"/> bore axis using GPU-safe
    /// <c>MeshFilter.sharedMesh.bounds</c> on each stock mod's OWN active LOD0 meshes (stopping at nested
    /// <c>mod_*</c> sockets so child buttstocks or AXMC's <c>mod_reciever</c> never contaminate the scan).
    /// Prefers dedicated buttpad mod mesh bounds when mounted at the rear of the stock; otherwise applies
    /// two-pass rear slicing to isolate the rearmost 8 cm buttplate face and evaluate the upper 68% pocket.
    /// </summary>
    internal static bool TryMeasureStockButtpad3D(
        ContainerCollectionView ccv,
        List<Mod> stockSubtreeMods,
        List<Mod>? dedicatedButtpadMods,
        Weapon weapon,
        bool isCompareClone,
        Transform weaponTf,
        Vector3 fireportRigidPos,
        Vector3 fwdLocal,
        Vector3 upLocal,
        out double buttpadRearFwd,
        out double buttpadDropBelowBore)
    {
        buttpadRearFwd = 0.0;
        buttpadDropBelowBore = 0.0;

        try
        {
            ButtpadStockCornersBuffer.Clear();
            ButtpadDedicatedCornersBuffer.Clear();
            HashSet<Transform>? slotSocketBones = CollectSlotSocketBones(ccv, ButtpadSlotSocketBonesBuffer);
            double stockMinFwd = double.PositiveInfinity;
            double dedicatedMinFwd = double.PositiveInfinity;

            for (int i = 0; i < stockSubtreeMods.Count; i++)
            {
                Mod stockMod = stockSubtreeMods[i];
                if (!TryFindModBone(ccv, stockMod, weapon, isCompareClone, out Transform? stockBone, out bool stockSameItem)
                    || !stockSameItem || stockBone == null || !stockBone.gameObject.activeInHierarchy)
                {
                    continue;
                }

                OwnMeshFilterBuffer.Clear();
                CollectOwnActiveMeshFilters(stockBone, stockBone, slotSocketBones, OwnMeshFilterBuffer, 0);
                if (OwnMeshFilterBuffer.Count == 0)
                    continue;

                bool isDedicatedButtpad = dedicatedButtpadMods != null && dedicatedButtpadMods.Contains(stockMod);

                // Prefer LOD0 meshes; skip lower LODs and shadow-only/collider helpers
                bool hasLod0 = false;
                for (int f = 0; f < OwnMeshFilterBuffer.Count; f++)
                {
                    MeshFilter mf = OwnMeshFilterBuffer[f];
                    if (mf != null && mf.sharedMesh != null
                        && mf.name.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasLod0 = true;
                        break;
                    }
                }

                for (int f = 0; f < OwnMeshFilterBuffer.Count; f++)
                {
                    MeshFilter mf = OwnMeshFilterBuffer[f];
                    if (mf == null || mf.sharedMesh == null)
                        continue;

                    string nm = mf.name;
                    if (hasLod0)
                    {
                        if (nm.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                    }
                    else if (nm.IndexOf("LOD1", StringComparison.OrdinalIgnoreCase) >= 0
                          || nm.IndexOf("LOD2", StringComparison.OrdinalIgnoreCase) >= 0
                          || nm.IndexOf("LOD3", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    if (!TryGetLocalToAncestorMatrix(mf.transform, weaponTf, out Matrix4x4 m))
                        continue;

                    Bounds bb = mf.sharedMesh.bounds;
                    Vector3 sz = bb.size;
                    float sx = sz.x * m.GetColumn(0).magnitude;
                    float sy = sz.y * m.GetColumn(1).magnitude;
                    float szM = sz.z * m.GetColumn(2).magnitude;
                    if (sx * sx + sy * sy + szM * szM < 0.0009f) // skip tiny screw/pin submeshes (<3 cm)
                        continue;

                    Vector3 c = bb.center;
                    Vector3 e = bb.extents;
                    double meshAxialSpan = 2.0 * (
                        Math.Abs(e.x * Vector3.Dot(m.GetColumn(0), fwdLocal))
                        + Math.Abs(e.y * Vector3.Dot(m.GetColumn(1), fwdLocal))
                        + Math.Abs(e.z * Vector3.Dot(m.GetColumn(2), fwdLocal)));
                    bool validVertical = isDedicatedButtpad || meshAxialSpan <= MaxModularButtstockSpanM;

                    for (int cx = -1; cx <= 1; cx += 2)
                    {
                        for (int cy = -1; cy <= 1; cy += 2)
                        {
                            for (int cz = -1; cz <= 1; cz += 2)
                            {
                                Vector3 localCorner = new(
                                    c.x + cx * e.x,
                                    c.y + cy * e.y,
                                    c.z + cz * e.z);
                                Vector3 rigidPt = m.MultiplyPoint3x4(localCorner);
                                double fwd = Vector3.Dot(rigidPt, fwdLocal);
                                double yRel = Vector3.Dot(rigidPt - fireportRigidPos, upLocal);
                                if (fwd < stockMinFwd)
                                    stockMinFwd = fwd;
                                ButtpadStockCornersBuffer.Add((fwd, yRel, validVertical));
                                if (isDedicatedButtpad)
                                {
                                    if (fwd < dedicatedMinFwd)
                                        dedicatedMinFwd = fwd;
                                    ButtpadDedicatedCornersBuffer.Add((fwd, yRel, true));
                                }
                            }
                        }
                    }
                }
            }

            // Prefer dedicated buttpad mesh bounds when present at the rear of the stock so a single-mesh
            // chassis/stock AABB never inflates vertical buttpad height with forward risers or pistol grips.
            bool useDedicated = ButtpadDedicatedCornersBuffer.Count > 0
                && !double.IsInfinity(dedicatedMinFwd)
                && (double.IsInfinity(stockMinFwd) || dedicatedMinFwd <= stockMinFwd + 0.030);
            List<(double Fwd, double YRel, bool ValidVerticalSlice)> corners = useDedicated
                ? ButtpadDedicatedCornersBuffer
                : ButtpadStockCornersBuffer;
            double bestMinFwd = useDedicated ? dedicatedMinFwd : stockMinFwd;

            if (corners.Count == 0 || double.IsInfinity(bestMinFwd))
                return false;

            // Pass 2: isolate rear-slice vertical buttplate bounds strictly from modular rear stocks or dedicated
            // buttpads (<= 45 cm span); full-length one-piece rifle stocks still return exact buttpadRearFwd for 3D LOP
            // while leaving buttpadDropBelowBore = 0 so upper handguards and forends never corrupt bore-offset h.
            double sliceMaxFwd = bestMinFwd + ButtpadRearSliceDepthM;
            double rearSliceMinY = double.PositiveInfinity;
            double rearSliceMaxY = double.NegativeInfinity;
            for (int i = 0; i < corners.Count; i++)
            {
                if (corners[i].ValidVerticalSlice && corners[i].Fwd <= sliceMaxFwd)
                {
                    double y = corners[i].YRel;
                    if (y < rearSliceMinY) rearSliceMinY = y;
                    if (y > rearSliceMaxY) rearSliceMaxY = y;
                }
            }

            buttpadRearFwd = bestMinFwd;
            if (!double.IsInfinity(rearSliceMinY) && !double.IsInfinity(rearSliceMaxY))
            {
                double pocketY = rearSliceMinY + ButtpadUpperPocketFraction * (rearSliceMaxY - rearSliceMinY);
                buttpadDropBelowBore = -pocketY;
            }
            else
            {
                buttpadDropBelowBore = 0.0;
            }
            return true;
        }
        finally
        {
            ButtpadStockCornersBuffer.Clear();
            ButtpadDedicatedCornersBuffer.Clear();
            OwnMeshFilterBuffer.Clear();
            ButtpadSlotSocketBonesBuffer.Clear();
        }
    }

    /// <summary>
    /// Computes the volume-weighted 3D center of a mod's (or base weapon root's) OWN active LOD0 meshes
    /// (stopping at nested <c>mod_*</c> child sockets so sub-attachments don't pull the parent's centroid)
    /// in rigid <paramref name="weaponTf"/> local meter coordinates, propagating intermediate prefab scales.
    /// </summary>
    internal static bool TryGetModOwnMeshCenterRigid(
        Transform modBone,
        Transform weaponTf,
        out Vector3 rigidCenter,
        HashSet<Transform>? slotSocketBones = null)
        => TryGetModOwnMeshCenterRigid(modBone, weaponTf, Vector3.zero, out rigidCenter, out _, slotSocketBones);

    /// <summary>
    /// Overload that also measures the combined axial AABB span along <paramref name="fwdLocal"/> (meters),
    /// allowing <see cref="EftWeaponSynthesizer"/> to apply first-principles rear-weighted centroid taper
    /// on extended single-mesh rifle stocks, tapered barrels, and integral-tube receivers without touching
    /// compact modular parts (&lt;= 30-34 cm).
    /// </summary>
    internal static bool TryGetModOwnMeshCenterRigid(
        Transform modBone,
        Transform weaponTf,
        Vector3 fwdLocal,
        out Vector3 rigidCenter,
        out double axialSpanM,
        HashSet<Transform>? slotSocketBones = null)
    {
        rigidCenter = Vector3.zero;
        axialSpanM = 0.0;
        if (modBone == null || weaponTf == null)
            return false;

        bool measureSpan = fwdLocal.sqrMagnitude > 0.5f;
        Vector3 lod0Sum = Vector3.zero;
        float lod0Weight = 0f;
        double lod0MinFwd = double.PositiveInfinity;
        double lod0MaxFwd = double.NegativeInfinity;
        Vector3 anySum = Vector3.zero;
        float anyWeight = 0f;
        double anyMinFwd = double.PositiveInfinity;
        double anyMaxFwd = double.NegativeInfinity;

        void WalkOwn(Transform t, int depth)
        {
            if (t == null || !t.gameObject.activeInHierarchy || depth > 8)
                return;

            MeshFilter? mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                string nm = t.name;
                bool isLowLod = nm.IndexOf("LOD1", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("LOD2", StringComparison.OrdinalIgnoreCase) >= 0
                    || nm.IndexOf("LOD3", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isLowLod && TryGetLocalToAncestorMatrix(t, weaponTf, out Matrix4x4 m))
                {
                    Bounds bb = mf.sharedMesh.bounds;
                    Vector3 sz = bb.size;
                    float sx = sz.x * m.GetColumn(0).magnitude;
                    float sy = sz.y * m.GetColumn(1).magnitude;
                    float szM = sz.z * m.GetColumn(2).magnitude;
                    if (sx * sx + sy * sy + szM * szM >= 0.0002f)
                    {
                        Vector3 pt = m.MultiplyPoint3x4(bb.center);
                        float vol = Mathf.Max(1e-5f, Math.Abs(sx * sy * szM));
                        double meshMinFwd = double.PositiveInfinity;
                        double meshMaxFwd = double.NegativeInfinity;
                        if (measureSpan)
                        {
                            Vector3 c = bb.center;
                            Vector3 e = bb.extents;
                            for (int cx = -1; cx <= 1; cx += 2)
                            {
                                for (int cy = -1; cy <= 1; cy += 2)
                                {
                                    for (int cz = -1; cz <= 1; cz += 2)
                                    {
                                        Vector3 corner = m.MultiplyPoint3x4(new Vector3(c.x + cx * e.x, c.y + cy * e.y, c.z + cz * e.z));
                                        double f = Vector3.Dot(corner, fwdLocal);
                                        if (f < meshMinFwd) meshMinFwd = f;
                                        if (f > meshMaxFwd) meshMaxFwd = f;
                                    }
                                }
                            }
                        }

                        if (nm.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            lod0Sum += pt * vol;
                            lod0Weight += vol;
                            if (measureSpan)
                            {
                                if (meshMinFwd < lod0MinFwd) lod0MinFwd = meshMinFwd;
                                if (meshMaxFwd > lod0MaxFwd) lod0MaxFwd = meshMaxFwd;
                            }
                        }
                        else
                        {
                            anySum += pt * vol;
                            anyWeight += vol;
                            if (measureSpan)
                            {
                                if (meshMinFwd < anyMinFwd) anyMinFwd = meshMinFwd;
                                if (meshMaxFwd > anyMaxFwd) anyMaxFwd = meshMaxFwd;
                            }
                        }
                    }
                }
            }

            int count = t.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform ch = t.GetChild(i);
                // Stop strictly at nested attachment Slot sockets (never at internal mod_*_position animation bones!)
                if (IsNestedAttachmentSocket(ch, modBone, slotSocketBones))
                    continue;
                WalkOwn(ch, depth + 1);
            }
        }

        WalkOwn(modBone, 0);
        if (lod0Weight > 0f)
        {
            rigidCenter = lod0Sum / lod0Weight;
            if (measureSpan && !double.IsInfinity(lod0MinFwd) && !double.IsInfinity(lod0MaxFwd))
                axialSpanM = Math.Max(0.0, lod0MaxFwd - lod0MinFwd);
            return true;
        }
        if (anyWeight > 0f)
        {
            rigidCenter = anySum / anyWeight;
            if (measureSpan && !double.IsInfinity(anyMinFwd) && !double.IsInfinity(anyMaxFwd))
                axialSpanM = Math.Max(0.0, anyMaxFwd - anyMinFwd);
            return true;
        }
        return false;
    }

    internal static bool TryGetAnyAncestorWcDelta(Transform startBone, Transform stopAncestor, out Vector3 totalDelta)
    {
        totalDelta = Vector3.zero;
        bool found = false;
        Transform? cur = startBone;
        int guard = 0;
        while (cur != null && cur != stopAncestor && guard < 16)
        {
            if (cur.parent != null
                && WeaponCustomizerBridge.TryGetLocalDelta(cur, out Vector3 localDeltaInParent)
                && TryGetLocalToAncestorMatrix(cur.parent, stopAncestor, out Matrix4x4 parentToAncestor))
            {
                totalDelta += parentToAncestor.MultiplyVector(localDeltaInParent);
                found = true;
            }
            cur = cur.parent;
            guard++;
        }
        return found;
    }

    /// <summary>
    /// Finds the 3D bone of any currently-mounted real foregrip (excluding carry handles) across ALL slots
    /// in <paramref name="ccv"/>, regardless of slot ID (<c>mod_foregrip</c>, <c>mod_mount_000</c>,
    /// <c>mod_mount_003</c>, <c>mod_handguard</c>, etc.).
    /// </summary>
    internal static bool TryFindOccupiedForegripBone(ContainerCollectionView ccv, out Transform? bone)
    {
        bone = null;
        try
        {
            if (ccv.ContainerBones == null)
                return false;
            foreach (var kv in ccv.ContainerBones)
            {
                if (kv.Key is Slot s
                    && s.ContainedItem is Foregrip fg
                    && !ModPartClassifier.ClassifyForegrip(fg).IsCarryHandle
                    && kv.Value != null && kv.Value.Bone != null)
                {
                    bone = kv.Value.Bone;
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    internal static bool TryFindEmptySlotBone(ContainerCollectionView ccv, string slotId, out Transform? bone)
    {
        bone = null;
        try
        {
            if (ccv.ContainerBones == null)
                return false;
            foreach (var kv in ccv.ContainerBones)
            {
                if (kv.Key is Slot s && string.Equals(s.ID, slotId, StringComparison.OrdinalIgnoreCase)
                    && kv.Value != null && kv.Value.Bone != null)
                {
                    bone = kv.Value.Bone;
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    /// <summary>
    /// Resolves a mounted mod's 3D socket bone inside <paramref name="ccv"/> without triggering EFT's
    /// Debug.Log-spamming LINQ <c>GetViewForSlot</c>. During hover-compare clones (<paramref name="allowSlotPathMatch"/>),
    /// prefers an identical TemplateId match at the same slot path (<paramref name="matchedSameItem"/> = true),
    /// and falls back to the exact matching slot socket bone (<paramref name="matchedSameItem"/> = false) across
    /// ALL attachment slots so hovered suppressors, optics, magazines, foregrips, and stocks stay anchored in 3D.
    /// </summary>
    internal static bool TryFindModBone(
        ContainerCollectionView ccv,
        Mod mod,
        Weapon rootWeapon,
        bool allowSlotPathMatch,
        out Transform? bone,
        out bool matchedSameItem)
    {
        bone = null;
        matchedSameItem = false;
        try
        {
            if (mod.CurrentAddress?.Container is Slot parentSlot && ccv.ContainerBones != null)
            {
                if (ccv.ContainerBones.TryGetValue(parentSlot, out ContainerCollectionView.SlotView? sv)
                    && sv != null && sv.Bone != null)
                {
                    bone = sv.Bone;
                    matchedSameItem = true;
                    return true;
                }

                if (allowSlotPathMatch && !string.IsNullOrEmpty(parentSlot.ID))
                {
                    string targetPath = BuildSlotPath(parentSlot, rootWeapon);
                    Transform? socketFallback = null;

                    foreach (var kv in ccv.ContainerBones)
                    {
                        if (kv.Key is Slot ccvSlot
                            && string.Equals(ccvSlot.ID, parentSlot.ID, StringComparison.Ordinal)
                            && kv.Value != null && kv.Value.Bone != null
                            && string.Equals(BuildSlotPath(ccvSlot, null), targetPath, StringComparison.Ordinal))
                        {
                            if (ccvSlot.ContainedItem != null && ccvSlot.ContainedItem.TemplateId == mod.TemplateId)
                            {
                                bone = kv.Value.Bone;
                                matchedSameItem = true;
                                return true;
                            }
                            if (socketFallback == null)
                            {
                                socketFallback = kv.Value.Bone;
                            }
                        }
                    }

                    if (socketFallback != null)
                    {
                        bone = socketFallback;
                        matchedSameItem = false;
                        return true;
                    }
                }
            }
        }
        catch { }
        return false;
    }

    internal static string BuildSlotPath(Slot slot, Weapon? stopWeapon)
    {
        string path = slot.ID ?? string.Empty;
        Item? cur = slot.ParentItem;
        int guard = 0;
        while (guard < 12 && cur != null && !(cur is Weapon) && !ReferenceEquals(cur, stopWeapon))
        {
            if (cur.CurrentAddress?.Container is Slot parentSlot)
            {
                path = (parentSlot.ID ?? string.Empty) + "/" + path;
                cur = parentSlot.ParentItem;
            }
            else
            {
                break;
            }
            guard++;
        }
        return path;
    }
}
