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

    /// <summary>
    /// Walks localPosition/localRotation from <paramref name="child"/> up to <paramref name="ancestor"/>
    /// strictly ignoring all intermediate localScale transforms (100% immune to EFT RibcageScaleCurrent FOV compression).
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
            rigidLocalPos = cur.localRotation * rigidLocalPos + cur.localPosition;
            rigidLocalRot = cur.localRotation * rigidLocalRot;
            cur = cur.parent;
            guard++;
        }

        return cur == ancestor;
    }

    /// <summary>
    /// Measures the rearmost stock buttpad face along <paramref name="fwdLocal"/> and its upper shoulder-pocket
    /// vertical drop below the <paramref name="fireportRigidPos"/> bore axis using GPU-safe
    /// <c>MeshFilter.sharedMesh.bounds</c> on active LOD0 stock subtree meshes.
    /// Two-pass rear slicing isolates the rearmost 8 cm buttplate face from forward buffer tubes/cheek risers
    /// and evaluates the upper 68% shoulder-pocket contact point instead of the whole-stock AABB midpoint.
    /// </summary>
    internal static bool TryMeasureStockButtpad3D(
        ContainerCollectionView ccv,
        List<Mod> stockSubtreeMods,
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

        // Collect all candidate LOD0 AABB corners across stock subtree mods in a small reusable buffer (<= ~128 corners)
        List<(double Fwd, double YRel)> corners = new(64);
        double bestMinFwd = double.PositiveInfinity;

        for (int i = 0; i < stockSubtreeMods.Count; i++)
        {
            if (!TryFindModBone(ccv, stockSubtreeMods[i], weapon, isCompareClone, out Transform? stockBone, out bool stockSameItem)
                || !stockSameItem || stockBone == null)
            {
                continue;
            }

            MeshFilter[] filters = stockBone.GetComponentsInChildren<MeshFilter>(includeInactive: false);
            if (filters == null || filters.Length == 0)
                continue;

            // Prefer LOD0 meshes; skip lower LODs and shadow-only/collider helpers
            bool hasLod0 = false;
            for (int f = 0; f < filters.Length; f++)
            {
                MeshFilter mf = filters[f];
                if (mf != null && mf.sharedMesh != null
                    && mf.name.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hasLod0 = true;
                    break;
                }
            }

            for (int f = 0; f < filters.Length; f++)
            {
                MeshFilter mf = filters[f];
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

                Bounds bb = mf.sharedMesh.bounds;
                if (bb.size.sqrMagnitude < 0.0009f) // skip tiny screw/pin submeshes (<3 cm)
                    continue;

                if (!TryGetRigidTransformRelativeTo(mf.transform, weaponTf, out Vector3 mPos, out Quaternion mRot))
                    continue;

                Vector3 c = bb.center;
                Vector3 e = bb.extents;
                Vector3 ls = mf.transform.localScale;

                for (int cx = -1; cx <= 1; cx += 2)
                {
                    for (int cy = -1; cy <= 1; cy += 2)
                    {
                        for (int cz = -1; cz <= 1; cz += 2)
                        {
                            Vector3 localCorner = new(
                                (c.x + cx * e.x) * ls.x,
                                (c.y + cy * e.y) * ls.y,
                                (c.z + cz * e.z) * ls.z);
                            Vector3 rigidPt = mPos + mRot * localCorner;
                            double fwd = Vector3.Dot(rigidPt, fwdLocal);
                            double yRel = Vector3.Dot(rigidPt - fireportRigidPos, upLocal);
                            if (fwd < bestMinFwd)
                                bestMinFwd = fwd;
                            corners.Add((fwd, yRel));
                        }
                    }
                }
            }
        }

        if (corners.Count == 0 || double.IsInfinity(bestMinFwd))
            return false;

        // Pass 2: isolate corners within the rearmost 8 cm buttplate slice
        double sliceMaxFwd = bestMinFwd + ButtpadRearSliceDepthM;
        double rearSliceMinY = double.PositiveInfinity;
        double rearSliceMaxY = double.NegativeInfinity;
        for (int i = 0; i < corners.Count; i++)
        {
            if (corners[i].Fwd <= sliceMaxFwd)
            {
                double y = corners[i].YRel;
                if (y < rearSliceMinY) rearSliceMinY = y;
                if (y > rearSliceMaxY) rearSliceMaxY = y;
            }
        }

        if (double.IsInfinity(rearSliceMinY) || double.IsInfinity(rearSliceMaxY))
            return false;

        double pocketY = rearSliceMinY + ButtpadUpperPocketFraction * (rearSliceMaxY - rearSliceMinY);
        buttpadRearFwd = bestMinFwd;
        buttpadDropBelowBore = -pocketY;
        return true;
    }

    /// <summary>
    /// Computes the volume-weighted 3D center of a mod's (or base weapon root's) OWN active LOD0 meshes
    /// (stopping at nested <c>mod_*</c> child sockets so sub-attachments don't pull the parent's centroid)
    /// in rigid <paramref name="weaponTf"/> local meter coordinates.
    /// </summary>
    internal static bool TryGetModOwnMeshCenterRigid(Transform modBone, Transform weaponTf, out Vector3 rigidCenter)
    {
        rigidCenter = Vector3.zero;
        if (modBone == null || weaponTf == null)
            return false;

        Vector3 lod0Sum = Vector3.zero;
        float lod0Weight = 0f;
        Vector3 anySum = Vector3.zero;
        float anyWeight = 0f;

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
                if (!isLowLod)
                {
                    Bounds bb = mf.sharedMesh.bounds;
                    Vector3 sz = bb.size;
                    if (sz.sqrMagnitude >= 0.0002f
                        && TryGetRigidTransformRelativeTo(t, weaponTf, out Vector3 mPos, out Quaternion mRot))
                    {
                        Vector3 ls = t.localScale;
                        Vector3 scaledCenter = new(bb.center.x * ls.x, bb.center.y * ls.y, bb.center.z * ls.z);
                        Vector3 pt = mPos + mRot * scaledCenter;
                        float vol = Mathf.Max(1e-5f, Math.Abs(sz.x * sz.y * sz.z));
                        if (nm.IndexOf("LOD0", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            lod0Sum += pt * vol;
                            lod0Weight += vol;
                        }
                        else
                        {
                            anySum += pt * vol;
                            anyWeight += vol;
                        }
                    }
                }
            }

            int count = t.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform ch = t.GetChild(i);
                // Do not cross into child attachment sockets (mod_*)
                if (ch.name.StartsWith("mod_", StringComparison.OrdinalIgnoreCase))
                    continue;
                WalkOwn(ch, depth + 1);
            }
        }

        WalkOwn(modBone, 0);
        if (lod0Weight > 0f)
        {
            rigidCenter = lod0Sum / lod0Weight;
            return true;
        }
        if (anyWeight > 0f)
        {
            rigidCenter = anySum / anyWeight;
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
            if (WeaponCustomizerBridge.TryGetLocalDelta(cur, out Vector3 delta))
            {
                totalDelta += delta;
                found = true;
            }
            cur = cur.parent;
            guard++;
        }
        return found;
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
