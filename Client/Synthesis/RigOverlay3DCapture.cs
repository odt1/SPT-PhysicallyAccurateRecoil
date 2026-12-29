using System;
using System.Collections.Generic;
using EFT;
using EFT.Animations;
using EFT.InventoryLogic;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

internal static partial class EftWeaponSynthesizer
{
    public enum RigPartCategory
    {
        CoreStock,
        BarrelMuzzle,
        AboveBore,
        BelowBoreKeel,
        SideRail,
        MagazineAmmo,
    }

    public readonly struct RigPartMassNode
    {
        public readonly Vector3 LocalPos;
        public readonly float WeightKg;
        public readonly string Label;
        public readonly string WeightLabel;
        public readonly RigPartCategory Category;

        public RigPartMassNode(Vector3 localPos, float weightKg, string label, RigPartCategory category)
        {
            LocalPos = localPos;
            WeightKg = weightKg;
            Label = label;
            WeightLabel = weightKg >= 0.30f ? $"{weightKg:F2}kg" : string.Empty;
            Category = category;
        }
    }

    /// <summary>
    /// Cached 3D weapon-local anchor points, force vectors, reciprocating BCG stroke, and color-coded
    /// part mass centroids for the toggleable in-game 3D X-Ray Physics Overlay (rebuilt only on
    /// weapon/part/WeaponCustomizer change; projected at 60+ FPS with zero allocations).
    /// </summary>
    public sealed class RigOverlay3DData
    {
        public readonly Transform WeaponRoot;
        public readonly Vector3 FireportLocal;
        public readonly Vector3 FwdLocal;
        public readonly Vector3 UpLocal;
        public readonly Vector3 RightLocal;
        public readonly Vector3 PivotBoreLocal;
        public readonly Vector3 ShoulderPivotLocal;
        public readonly Vector3 ComLocal;
        public readonly bool HasHands;
        public readonly Vector3 FiringHandLocal;
        public readonly Vector3 SupportHandLocal;
        public readonly string SupportHandTag;
        public readonly bool HasBcg;
        public readonly Vector3 BcgFrontLocal;
        public readonly Vector3 BcgRearLocal;
        public readonly bool IsRedirectedBolt;
        public readonly RigPartMassNode[] Parts;
        public readonly WeaponArchetype Archetype;
        public readonly WeaponModInput Mods;
        public readonly WeaponPhysicsSnapshot Snapshot;

        public RigOverlay3DData(
            Transform weaponRoot,
            Vector3 fireportLocal,
            Vector3 fwdLocal,
            Vector3 upLocal,
            Vector3 rightLocal,
            Vector3 pivotBoreLocal,
            Vector3 shoulderPivotLocal,
            Vector3 comLocal,
            bool hasHands,
            Vector3 firingHandLocal,
            Vector3 supportHandLocal,
            string supportHandTag,
            bool hasBcg,
            Vector3 bcgFrontLocal,
            Vector3 bcgRearLocal,
            bool isRedirectedBolt,
            RigPartMassNode[] parts,
            WeaponArchetype archetype,
            WeaponModInput mods,
            WeaponPhysicsSnapshot snapshot)
        {
            WeaponRoot = weaponRoot;
            FireportLocal = fireportLocal;
            FwdLocal = fwdLocal;
            UpLocal = upLocal;
            RightLocal = rightLocal;
            PivotBoreLocal = pivotBoreLocal;
            ShoulderPivotLocal = shoulderPivotLocal;
            ComLocal = comLocal;
            HasHands = hasHands;
            FiringHandLocal = firingHandLocal;
            SupportHandLocal = supportHandLocal;
            SupportHandTag = supportHandTag;
            HasBcg = hasBcg;
            BcgFrontLocal = bcgFrontLocal;
            BcgRearLocal = bcgRearLocal;
            IsRedirectedBolt = isRedirectedBolt;
            Parts = parts;
            Archetype = archetype;
            Mods = mods;
            Snapshot = snapshot;
        }
    }

    internal enum FiringHandAnchorSource
    {
        None,
        PistolGripMod,
        EmptyPistolGripSocket,
        TriggerBone,
        RightGripPose,
        RightIkMarker,
    }

    private static readonly string[] PistolGripSlotIds =
    {
        "mod_pistol_grip",
        "mod_pistolgrip",
        "mod_pistol_grip_akms",
        "mod_pistolgrip_000",
        "mod_pistolgrip_001",
    };

    private static bool TryFindEmptyPistolGripSlotBone(ContainerCollectionView ccv, out Transform? bone)
    {
        for (int i = 0; i < PistolGripSlotIds.Length; i++)
        {
            if (TryFindEmptySlotBone(ccv, PistolGripSlotIds[i], out bone) && bone != null)
                return true;
        }
        bone = null;
        return false;
    }

    /// <summary>
    /// Single shared 5-priority firing-hand anchor resolver used by both <see cref="SynthesizeWeapon"/>
    /// and <see cref="CaptureRigOverlay3D"/> so synthesis geometry and 3D X-Ray anchors never drift apart:
    ///   1. Mounted <c>mod_pistol_grip</c> bone
    ///   2. Empty <c>mod_pistol_grip*</c> socket bone (e.g. Hera CQR thumbhole stock, AKMS, M60, PKM)
    ///   3. Centerline <c>weapon_trigger</c> / <c>mod_trigger</c> shifted -2.0 cm back to grip plane
    ///   4. Deepest Right-hand <c>GripPose</c> under <paramref name="weaponTf"/>
    ///   5. Last-resort centerline <c>weapon_R_IK_marker</c> / <c>weapon_R_hand_marker</c> shifted +13.5 cm forward
    /// </summary>
    internal static bool TryResolveFiringHandAnchor(
        ContainerCollectionView? ccv,
        PistolGrip? pistolGripMod,
        Weapon weapon,
        bool isCompareClone,
        Transform weaponTf,
        Vector3 fireportRigidPos,
        Vector3 rightLocal,
        Vector3 fwdLocal,
        bool allowFallbackMarkers,
        out Vector3 firingHandLocal,
        out FiringHandAnchorSource source)
    {
        firingHandLocal = Vector3.zero;
        source = FiringHandAnchorSource.None;

        if (ccv != null)
        {
            if (pistolGripMod != null
                && TryFindModBone(ccv, pistolGripMod, weapon, isCompareClone, out Transform? pgBone, out _)
                && pgBone != null
                && TryGetRigidTransformRelativeTo(pgBone, weaponTf, out firingHandLocal, out _))
            {
                source = FiringHandAnchorSource.PistolGripMod;
                return true;
            }

            if (TryFindEmptyPistolGripSlotBone(ccv, out Transform? emptyPgBone)
                && emptyPgBone != null
                && TryGetRigidTransformRelativeTo(emptyPgBone, weaponTf, out firingHandLocal, out _))
            {
                source = FiringHandAnchorSource.EmptyPistolGripSocket;
                return true;
            }
        }

        if (!allowFallbackMarkers)
            return false;

        if (GripPoseAnalyzer.TryFindWeaponTriggerBone(
            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
            out _, out Vector3 triggerPos))
        {
            firingHandLocal = triggerPos - fwdLocal * 0.020f;
            source = FiringHandAnchorSource.TriggerBone;
            return true;
        }

        if (GripPoseAnalyzer.TryFindDeepestHandPose(weaponTf, GripPose.EHand.Right, excludeSubtree: null, out Transform? rPoseTf)
            && rPoseTf != null
            && TryGetRigidTransformRelativeTo(rPoseTf, weaponTf, out firingHandLocal, out _))
        {
            source = FiringHandAnchorSource.RightGripPose;
            return true;
        }

        if (GripPoseAnalyzer.TryFindWeaponRightHandMarker(
            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
            out _, out Vector3 rMarkerPos))
        {
            firingHandLocal = rMarkerPos + fwdLocal * 0.135f;
            source = FiringHandAnchorSource.RightIkMarker;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Builds a weapon-local 3D visualization snapshot for the toggleable in-game 3D Physics X-Ray Overlay
    /// in Weapon Modding, Edit Preset, and Item Inspector. Only called when the overlay is enabled.
    /// </summary>
    public static RigOverlay3DData? CapturePreviewRigOverlay3D(
        Weapon weapon,
        PreviewRigContext previewRig,
        WeaponArchetype arch,
        WeaponModInput mods,
        WeaponPhysicsSnapshot snapshot)
    {
        if (weapon == null || previewRig == null || !previewRig.IsValid)
            return null;

        return CaptureRigOverlay3D(weapon, previewRig.WeaponRoot, previewRig.Fireport, previewRig.Ccv, arch, mods, snapshot);
    }

    /// <summary>
    /// Builds a weapon-local 3D visualization snapshot for the player's live held weapon in first-person
    /// (Hideout shooting range or raid main camera).
    /// </summary>
    public static RigOverlay3DData? CaptureLiveWeaponOverlay3D(
        Weapon? weapon,
        Player.FirearmController? firearmController,
        ProceduralWeaponAnimation? pwa,
        WeaponArchetype arch,
        WeaponModInput mods,
        WeaponPhysicsSnapshot snapshot)
    {
        if (weapon == null || pwa == null || firearmController == null)
            return null;

        PlayerSpring? hc = pwa.HandsContainer;
        Transform? weaponTf = hc != null ? hc.Weapon : null;
        Transform? fireport = null;
        if (firearmController.CurrentFireport != null && firearmController.CurrentFireport.Original != null)
            fireport = firearmController.CurrentFireport.Original;
        else if (hc != null && hc.Fireport != null)
            fireport = hc.Fireport;

        ContainerCollectionView? ccv = firearmController.CCV;
        if (weaponTf == null || fireport == null || ccv == null)
            return null;

        // Suppress transient pre-mount frames where CurrentFireport is not yet parented under HandsContainer.Weapon
        // (eliminates 1-3 frame init flashing when equipping or swapping weapons).
        if (!TryGetRigidTransformRelativeTo(fireport, weaponTf, out _, out _))
            return null;

        return CaptureRigOverlay3D(weapon, weaponTf, fireport, ccv, arch, mods, snapshot);
    }

    private static RigOverlay3DData? CaptureRigOverlay3D(
        Weapon weapon,
        Transform weaponTf,
        Transform fireport,
        ContainerCollectionView ccv,
        WeaponArchetype arch,
        WeaponModInput mods,
        WeaponPhysicsSnapshot snapshot)
    {
        if (weapon == null || weaponTf == null || fireport == null || ccv == null)
            return null;

        try
        {
            // Compute exact rigid local frame inside weaponTf (1.0 local unit == 1.0 real meter; TransformPoint
            // automatically applies WeaponPreview Rotator scale or EFT RibcageScaleCurrent identically to meshes).
            if (!TryGetRigidTransformRelativeTo(fireport, weaponTf, out Vector3 fpLocal, out Quaternion fpRot))
            {
                fpLocal = weaponTf.InverseTransformPoint(fireport.position);
                fpRot = Quaternion.Inverse(weaponTf.rotation) * fireport.rotation;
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

            // Inside weaponTf's own local space, 1.0 local unit IS 1.0 physical meter (WeaponPreview applies
            // its camera-fit preview scale on the parent Rotator, so TransformPoint scales gun and overlay 1:1).
            Vector3 pivotBoreLocal = fpLocal - fwdLocal * (float)snapshot.MuzzleDistM;
            Vector3 shoulderPivotLocal = pivotBoreLocal - upLocal * (float)snapshot.BoreOffsetM;
            Vector3 comLocal = pivotBoreLocal
                + rightLocal * (float)snapshot.ComXMeters
                + upLocal * (float)snapshot.ComYMeters
                + fwdLocal * (float)snapshot.ComZMeters;

            // Gather mods for color-coded 3D mass nodes + live hand span anchors
            List<Mod> allMods = new(24);
            try
            {
                foreach (Mod m in weapon.Mods)
                {
                    if (m != null && !PartClassificationRules.IsIgnoredByOverride(m.TemplateId.ToString()))
                        allMods.Add(m);
                }
            }
            catch { }

            bool isFolded = false;
            try { isFolded = weapon.Folded; } catch { isFolded = false; }

            PistolGrip? pgMod = SelectPrimaryPistolGrip(allMods);
            Foregrip? fgMod = null;
            for (int i = 0; i < allMods.Count; i++)
            {
                if (fgMod == null && allMods[i] is Foregrip fg && !ModPartClassifier.ClassifyForegrip(fg).IsCarryHandle)
                {
                    fgMod = fg;
                    break;
                }
            }

            bool GetRigidPos(Transform tf, out Vector3 loc)
            {
                if (TryGetRigidTransformRelativeTo(tf, weaponTf, out loc, out _))
                    return true;
                loc = weaponTf.InverseTransformPoint(tf.position);
                return true;
            }

            bool hasFiringHand = TryResolveFiringHandAnchor(
                ccv, pgMod, weapon, isCompareClone: false,
                weaponTf, fpLocal, rightLocal, fwdLocal,
                allowFallbackMarkers: true,
                out Vector3 firingHandLocal, out _);

            bool hasSupportHand = false;
            Vector3 supportHandLocal = Vector3.zero;
            string supportTag = "bare";
            if (fgMod != null && TryFindModBone(ccv, fgMod, weapon, false, out Transform? fgBone, out _) && fgBone != null)
            {
                hasSupportHand = GripPoseAnalyzer.TryGetLeftPalmCenterFromBone(fgBone, weaponTf, out supportHandLocal)
                    || GetRigidPos(fgBone, out supportHandLocal);
                supportTag = snapshot.ActiveForegripStyle.ToString();
            }
            else if (!arch.IsPistol)
            {
                if (GripPoseAnalyzer.TryFindDeepestHandPose(weaponTf, GripPose.EHand.Left, null, out Transform? lPose)
                    && lPose != null
                    && TryGetRigidTransformRelativeTo(lPose, weaponTf, out Vector3 lWristPos, out Quaternion lWristRot))
                {
                    supportHandLocal = GripPoseAnalyzer.WristToLeftPalmCenter(lWristPos, lWristRot);
                    hasSupportHand = true;
                    supportTag = "bare-3D";
                }
                else if (GripPoseAnalyzer.TryFindWeaponLeftHandMarker(weaponTf, fpLocal, rightLocal, fwdLocal, out _, out Vector3 lMarkerPos))
                {
                    supportHandLocal = lMarkerPos;
                    hasSupportHand = true;
                    supportTag = "bare-IK";
                }
                else if (hasFiringHand)
                {
                    // Static preview fallback when weapon_L_*_marker is off-center (e.g. bare PKM rest pose):
                    // anchor along the bore centerline at EffectiveHandguardReachM rather than floating off-weapon.
                    float estReach = (float)SafeMath.Clamp(snapshot.EffectiveHandguardReachM, 0.14, Math.Max(0.20, snapshot.MuzzleDistM - 0.12));
                    supportHandLocal = firingHandLocal + fwdLocal * estReach;
                    hasSupportHand = true;
                    supportTag = "est-hold";
                }
            }

            // Reciprocating BCG travel vector inside receiver (in weaponTf local meters)
            bool hasBcg = arch.Action != ActionType.BoltAction && snapshot.BcgImpulseNs > 0.02;
            bool isRedirected = arch.Action == ActionType.RedirectedBolt;
            float travelM = (float)SafeMath.FiniteClamp(arch.BcgTravelM, 0.04, 0.16, 0.095);
            float bcgH = (float)SafeMath.FiniteClamp(arch.BcgHeightOffsetM, -0.03, 0.04, 0.005);
            float firingZ = hasFiringHand
                ? Vector3.Dot(firingHandLocal - pivotBoreLocal, fwdLocal)
                : (float)SafeMath.Clamp(snapshot.ComZMeters * 0.75, 0.12, snapshot.MuzzleDistM * 0.70);

            HashSet<Transform>? overlaySlotBones = CollectSlotSocketBones(ccv, OverlaySlotSocketBonesBuffer);
            float recZ;
            if (arch.IsBullpup)
            {
                // Bullpup breech sits behind the firing hand directly above the rear magazine well (RFB, ASh-12, SA-1,
                // AUG, MDR). Use the real 3D Magazine LOD0 center when it sits behind the grip; for top-mag bullpups
                // (e.g. P90 where the horizontal mag runs forward on top), anchor in the rear receiver behind the grip.
                float defaultBullpupRecZ = Mathf.Clamp(firingZ - 0.14f, 0.08f, Math.Max(0.09f, firingZ - 0.04f));
                recZ = defaultBullpupRecZ;
                for (int i = 0; i < allMods.Count; i++)
                {
                    if (allMods[i] is Magazine magMod
                        && TryFindModBone(ccv, magMod, weapon, false, out Transform? magBone, out _) && magBone != null)
                    {
                        Vector3 magCenter;
                        if (TryGetModOwnMeshCenterRigid(magBone, weaponTf, out magCenter, overlaySlotBones)
                            || TryGetRigidTransformRelativeTo(magBone, weaponTf, out magCenter, out _))
                        {
                            float magZ = Vector3.Dot(magCenter - pivotBoreLocal, fwdLocal);
                            if (magZ >= 0.05f && magZ <= firingZ - 0.02f)
                                recZ = Mathf.Clamp(magZ, 0.07f, Math.Max(0.08f, firingZ - 0.03f));
                        }
                        break;
                    }
                }
            }
            else
            {
                recZ = hasFiringHand
                    ? Mathf.Clamp(firingZ + 0.06f, 0.08f, (float)snapshot.MuzzleDistM * 0.78f)
                    : (float)SafeMath.Clamp(snapshot.ComZMeters * 0.75, 0.12, snapshot.MuzzleDistM * 0.70);
            }

            Vector3 bcgFrontLocal = pivotBoreLocal + fwdLocal * (recZ + travelM * 0.45f) + upLocal * bcgH;
            Vector3 bcgRearLocal = isRedirected
                ? (bcgFrontLocal - fwdLocal * (travelM * 0.35f) - upLocal * (travelM * 0.90f))
                : (bcgFrontLocal - fwdLocal * travelM);

            // Collect color-coded 3D part mass nodes at each mod's real LOD0 mesh center
            List<RigPartMassNode> nodes = new(24);
            double barrelLenM = SafeMath.Clamp(mods.BarrelLengthIn * 0.0254, 0.06, 0.95);
            for (int i = 0; i < allMods.Count; i++)
            {
                Mod m = allMods[i];
                if (m?.Template == null) continue;
                float wt = (float)SafeMath.FiniteClamp(m.Template.Weight, 0.0, 12.0, 0.0);
                // Include magazines even when empty (ammo adds weight); skip sub-50g tiny sights/covers from cluttering visual rings
                if (m is not Magazine && wt < 0.05f) continue;

                if (!TryFindModBone(ccv, m, weapon, false, out Transform? bone, out _) || bone == null)
                    continue;

                bool usedMesh = TryGetModOwnMeshCenterRigid(bone, weaponTf, out Vector3 loc, overlaySlotBones);
                if (!usedMesh)
                    loc = weaponTf.InverseTransformPoint(bone.position);

                float relX = Vector3.Dot(loc - fpLocal, rightLocal);
                float relY = Vector3.Dot(loc - fpLocal, upLocal);
                RigPartCategory cat;

                if (m is Barrel)
                {
                    if (!usedMesh) loc += fwdLocal * (float)(0.45 * barrelLenM);
                    cat = RigPartCategory.BarrelMuzzle;
                }
                else if (m is Silencer || m is MuzzleMod)
                {
                    if (!usedMesh && m is Silencer) loc += fwdLocal * 0.07f;
                    cat = RigPartCategory.BarrelMuzzle;
                }
                else if (m is Magazine)
                {
                    if (!usedMesh) loc -= upLocal * 0.055f;
                    wt += (float)SafeMath.Clamp(mods.AmmoMassKg, 0.0, 5.0);
                    cat = RigPartCategory.MagazineAmmo;
                }
                else if (m is Stock)
                {
                    if (!usedMesh && !isFolded) loc -= fwdLocal * 0.11f;
                    cat = RigPartCategory.CoreStock;
                }
                else if (m is Handguard)
                {
                    if (!usedMesh) loc += fwdLocal * 0.09f;
                    cat = RigPartCategory.CoreStock;
                }
                else if (m is IronSight)
                {
                    cat = RigPartCategory.CoreStock;
                }
                else if (m is SightMod)
                {
                    if (!usedMesh) loc += upLocal * 0.020f;
                    cat = RigPartCategory.AboveBore;
                }
                else if (m is Bipod || m is Launcher)
                {
                    if (!usedMesh && m is Bipod) loc -= upLocal * 0.025f;
                    cat = RigPartCategory.BelowBoreKeel;
                }
                else if (m is TacticalCombo || m is Flashlight)
                {
                    cat = Math.Abs(relX) > 0.028f
                        ? RigPartCategory.SideRail
                        : (relY > 0.025f ? RigPartCategory.AboveBore : RigPartCategory.BelowBoreKeel);
                }
                else if (m is Mount mnt)
                {
                    cat = ClassifyMountRole(mnt, weapon) switch
                    {
                        MountRole.OpticMount => relY > 0.025f ? RigPartCategory.AboveBore : RigPartCategory.CoreStock,
                        MountRole.FrontOrSideRail => Math.Abs(relX) > 0.028f
                            ? RigPartCategory.SideRail
                            : (relY < -0.025f ? RigPartCategory.BelowBoreKeel : RigPartCategory.CoreStock),
                        MountRole.HandguardOrFront => relY < -0.028f ? RigPartCategory.BelowBoreKeel : RigPartCategory.CoreStock,
                        _ => RigPartCategory.CoreStock,
                    };
                }
                else
                {
                    cat = relY < -0.028f ? RigPartCategory.BelowBoreKeel : RigPartCategory.CoreStock;
                }

                string shortName = WeaponArchetypeDatabase.GetLocalizedName(m.Template);
                if (shortName.Length > 14) shortName = shortName.Substring(0, 13) + ".";
                nodes.Add(new RigPartMassNode(loc, wt, shortName, cat));
            }

            return new RigOverlay3DData(
                weaponRoot: weaponTf,
                fireportLocal: fpLocal,
                fwdLocal: fwdLocal,
                upLocal: upLocal,
                rightLocal: rightLocal,
                pivotBoreLocal: pivotBoreLocal,
                shoulderPivotLocal: shoulderPivotLocal,
                comLocal: comLocal,
                hasHands: hasFiringHand && hasSupportHand,
                firingHandLocal: firingHandLocal,
                supportHandLocal: supportHandLocal,
                supportHandTag: supportTag,
                hasBcg: hasBcg,
                bcgFrontLocal: bcgFrontLocal,
                bcgRearLocal: bcgRearLocal,
                isRedirectedBolt: isRedirected,
                parts: nodes.ToArray(),
                archetype: arch,
                mods: mods,
                snapshot: snapshot);
        }
        catch
        {
            return null;
        }
        finally
        {
            OverlaySlotSocketBonesBuffer.Clear();
        }
    }
}
