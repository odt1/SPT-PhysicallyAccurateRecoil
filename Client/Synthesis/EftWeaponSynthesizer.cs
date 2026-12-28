using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.Animations;
using EFT.InventoryLogic;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Walks a live EFT Weapon's attachment tree and 3D skeleton (including WeaponCustomizer bone
/// transforms) to build safe, slot-aware Core physics inputs. Every branch falls back cleanly
/// on missing/modded items (safety > correctness).
/// </summary>
internal static class EftWeaponSynthesizer
{
    public sealed class PreviewRigContext
    {
        public readonly Weapon OwnerWeapon;
        public readonly Transform WeaponRoot;
        public readonly Transform Fireport;
        public readonly ContainerCollectionView Ccv;
        public double BaseBarrelLengthIn;

        public PreviewRigContext(Weapon ownerWeapon, Transform weaponRoot, Transform fireport, ContainerCollectionView ccv)
        {
            OwnerWeapon = ownerWeapon;
            WeaponRoot = weaponRoot;
            Fireport = fireport;
            Ccv = ccv;
        }

        public bool IsValid => WeaponRoot != null && Fireport != null && Ccv != null;
    }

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
        public readonly RigPartCategory Category;

        public RigPartMassNode(Vector3 localPos, float weightKg, string label, RigPartCategory category)
        {
            LocalPos = localPos;
            WeightKg = weightKg;
            Label = label;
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

    public readonly struct SynthesisDiagnostics
    {
        public readonly string WeaponTemplateId;
        public readonly string WeaponClass;
        public readonly string MuzzleLabel;
        public readonly string StockLabel;
        public readonly string GeometrySource;
        public readonly bool UsedWeaponCustomizerStock;
        public readonly bool UsedWeaponCustomizerGrip;

        // Clean player-facing labels for the F8 Physics HUD
        public readonly string MuzzleItemName;
        public readonly string StockItemName;
        public readonly string ForegripItemName;
        public readonly bool HasMountedForegrip;
        public readonly bool HasFiringHandAnchor;
        public readonly Vector3 FiringHandLocal;
        public readonly bool HasAdjustableGasBlock;
        public readonly int MuzzleWeightGrams;

        // Detailed attachment snapshot for extended debug logs
        public readonly string BarrelDetail;
        public readonly string MuzzleDetail;
        public readonly string StockDetail;
        public readonly string ForegripHandguardGasDetail;
        public readonly string RigidGeoDetail;

        public SynthesisDiagnostics(
            string weaponTemplateId,
            string weaponClass,
            string muzzleLabel,
            string stockLabel,
            string geometrySource,
            bool usedWcStock,
            bool usedWcGrip,
            string muzzleItemName,
            string stockItemName,
            string foregripItemName,
            bool hasMountedForegrip,
            bool hasFiringHandAnchor,
            Vector3 firingHandLocal,
            bool hasAdjustableGasBlock,
            int muzzleWeightGrams,
            string barrelDetail,
            string muzzleDetail,
            string stockDetail,
            string foregripHandguardGasDetail,
            string rigidGeoDetail)
        {
            WeaponTemplateId = weaponTemplateId;
            WeaponClass = weaponClass;
            MuzzleLabel = muzzleLabel;
            StockLabel = stockLabel;
            GeometrySource = geometrySource;
            UsedWeaponCustomizerStock = usedWcStock;
            UsedWeaponCustomizerGrip = usedWcGrip;
            MuzzleItemName = muzzleItemName;
            StockItemName = stockItemName;
            ForegripItemName = foregripItemName;
            HasMountedForegrip = hasMountedForegrip;
            HasFiringHandAnchor = hasFiringHandAnchor;
            FiringHandLocal = firingHandLocal;
            HasAdjustableGasBlock = hasAdjustableGasBlock;
            MuzzleWeightGrams = muzzleWeightGrams;
            BarrelDetail = barrelDetail;
            MuzzleDetail = muzzleDetail;
            StockDetail = stockDetail;
            ForegripHandguardGasDetail = foregripHandguardGasDetail;
            RigidGeoDetail = rigidGeoDetail;
        }
    }

    public static AmmoPhysicsInput SynthesizeAmmo(AmmoTemplate? template, string? weaponCaliberFallback)
    {
        if (template == null)
        {
            return BuildFallbackAmmo(weaponCaliberFallback);
        }

        string name = WeaponArchetypeDatabase.GetLocalizedName(template);
        string cal = !string.IsNullOrEmpty(template.Caliber) ? template.Caliber : (weaponCaliberFallback ?? "Caliber556x45NATO");

        return new AmmoPhysicsInput
        {
            TemplateId = template._id.ToString(),
            Name = name,
            Caliber = cal,
            BulletMassGrams = SafeMath.FiniteClamp(template.BulletMassGram, 0.0, 300.0, 0.0),
            ProjectileCount = Math.Max(1, Math.Min(64, template.ProjectileCount)),
            InitialSpeedMps = SafeMath.FiniteClamp(template.InitialSpeed, 40.0, 1800.0, 500.0),
            CartridgeWeightKg = SafeMath.FiniteClamp(template.Weight, 0.001, 0.400, 0.012),
            BulletDiameterMm = SafeMath.FiniteClamp(template.BulletDiameterMilimeters, 0.0, 40.0, 7.62),
        };
    }

    public static AmmoPhysicsInput BuildFallbackAmmo(string? caliber)
    {
        return BallisticCatalog.CreateFallbackAmmo(caliber);
    }

    internal static bool HasCompatibleLoadedAmmo(Weapon weapon)
    {
        try
        {
            WeaponTemplate? wt = weapon.Template;
            AmmoTemplate? chamberAmmo = weapon.CurrentAmmoTemplate;
            if (chamberAmmo == null)
            {
                try { chamberAmmo = weapon.GetCurrentMagazine()?.FirstRealAmmo()?.Template as AmmoTemplate; }
                catch { }
            }
            if (chamberAmmo == null)
                return false;
            if (!string.IsNullOrEmpty(wt?.ammoCaliber) && !string.IsNullOrEmpty(chamberAmmo.Caliber)
                && !string.Equals(chamberAmmo.Caliber, wt!.ammoCaliber, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static (WeaponArchetype archetype, AmmoPhysicsInput ammo, WeaponModInput mods, SynthesisDiagnostics diag) SynthesizeWeapon(
        Weapon weapon,
        Player.FirearmController? firearmController,
        ProceduralWeaponAnimation? pwa,
        PreviewRigContext? previewRig = null)
    {
        WeaponTemplate? wt = weapon.Template;
        WeaponArchetype arch = WeaponArchetypeDatabase.Resolve(wt);

        AmmoTemplate? chamberAmmo = weapon.CurrentAmmoTemplate;
        // Fallback for cylinder/revolver mags where Weapon.CurrentAmmoTemplate skips FirstRealAmmo() if Cartridges == null
        if (chamberAmmo == null)
        {
            try
            {
                chamberAmmo = weapon.GetCurrentMagazine()?.FirstRealAmmo()?.Template as AmmoTemplate;
            }
            catch { }
        }
        // Guard against cross-caliber magazines (e.g. .300 BLK mag in HK 416A5 or 6.8x51 SR-25 drum in 7.62x51 X-17):
        // if CurrentAmmoTemplate came from an incompatible mag, fall back to the weapon's own caliber.
        if (chamberAmmo != null && !string.IsNullOrEmpty(wt?.ammoCaliber) && !string.IsNullOrEmpty(chamberAmmo.Caliber)
            && !string.Equals(chamberAmmo.Caliber, wt!.ammoCaliber, StringComparison.OrdinalIgnoreCase))
        {
            chamberAmmo = null;
        }
        AmmoPhysicsInput ammo = SynthesizeAmmo(chamberAmmo, wt?.ammoCaliber);

        var mods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = SafeMath.FiniteClamp(weapon.TotalWeight, 0.35, 30.0, arch.IsPistol ? 1.0 : 3.4),
            DirectSpeedFactor = SafeMath.FiniteClamp(weapon.SpeedFactor, 0.40, 1.80, 1.0),
            RefBarrelLengthIn = arch.RefBarrelLengthIn,
            TotalErgonomics = SafeMath.FiniteClamp(weapon.ErgonomicsTotal, 0.0, 100.0, 50.0),
            Durability = SafeMath.FiniteClamp(weapon.Repairable?.Durability ?? 100f, 30.0, 100.0, 100.0),
        };

        // Gather installed mods safely (respecting JSON ignoreMod overrides)
        List<Mod> allMods = new List<Mod>(24);
        try
        {
            foreach (Mod m in weapon.Mods)
            {
                if (m != null && !PartClassificationRules.IsIgnoredByOverride(m.TemplateId.ToString()))
                    allMods.Add(m);
            }
        }
        catch
        {
            // Safe partial list fallback
        }

        // 1. Barrel inspection (also catches modded barrels erroneously parented as Silencer, e.g. Colt RO991 13.8")
        Barrel? barrelMod = null;
        Mod? pseudoBarrelMod = null;
        double barrelWeight = 0.0;
        bool barrelIsIntegralSilencer = false;
        double barrelDurabBurn = 1.0;
        double barrelHeat = 1.0;
        string barrelDetail = "Integral";
        foreach (Mod m in allMods)
        {
            if (m is Barrel b)
            {
                barrelMod = b;
                barrelWeight = SafeMath.FiniteClamp(b.Template?.Weight ?? 0.5, 0.08, 7.5, 0.5);
                if (b.Template is BarrelTemplate bt)
                {
                    barrelIsIntegralSilencer = bt.IsSilencer;
                    barrelDurabBurn = SafeMath.FiniteClamp(bt.DurabilityBurnModificator, 0.5, 2.5, 1.0);
                    barrelHeat = SafeMath.FiniteClamp(bt.HeatFactor, 0.5, 2.0, 1.0);
                    barrelDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(bt)} (wt={barrelWeight:F2}kg vel={bt.Velocity:+0.0;-0.0;0}% cells={bt.ExtraSizeLeft}{(bt.IsSilencer ? " SIL" : "")})";
                }
                break;
            }
            if (pseudoBarrelMod == null && m is Silencer silBar && silBar.Template is MuzzleModTemplate silBarTpl
                && PartClassificationRules.IsSilencerParentedBarrel(GetCanonicalSearchText(silBarTpl), silBarTpl.Loudness, silBarTpl.muzzleModType.ToString()))
            {
                pseudoBarrelMod = silBar;
            }
        }
        if (barrelMod == null && pseudoBarrelMod?.Template != null)
        {
            barrelWeight = SafeMath.FiniteClamp(pseudoBarrelMod.Template.Weight, 0.08, 7.5, 0.5);
            barrelDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(pseudoBarrelMod.Template)} (wt={barrelWeight:F2}kg, mod-barrel)";
        }
        mods.BarrelWeightKg = barrelWeight > 0.0 ? barrelWeight : (arch.IsPistol ? 0.14 : 0.52);

        // Estimate barrel length: prefer explicit barrel spec ("508mm", "14.5 inch", "750мм") from template/name;
        // otherwise estimate from ExtraSizeLeft / Velocity and refine via 3D rigid geometry below.
        double estBarrelIn = arch.RefBarrelLengthIn;
        bool hasParsedBarrelLen = false;
        ItemTemplate? activeBarrelTpl = barrelMod?.Template ?? pseudoBarrelMod?.Template;
        if (activeBarrelTpl != null
            && PartClassificationRules.TryParseBarrelLengthInches(GetCanonicalSearchText(activeBarrelTpl), out double parsedBarrelIn))
        {
            double minB = arch.IsPistol ? 2.5 : 4.0;
            double maxB = arch.IsPistol ? 12.0 : 36.0;
            if (parsedBarrelIn >= minB && parsedBarrelIn <= maxB)
            {
                estBarrelIn = parsedBarrelIn;
                hasParsedBarrelLen = true;
            }
        }
        else if (barrelMod?.Template != null)
        {
            int extraLeft = Math.Max(0, barrelMod.Template.ExtraSizeLeft);
            double velPct = SafeMath.FiniteClamp(barrelMod.Template.Velocity, -35.0, 35.0, 0.0);
            if (!arch.IsPistol)
            {
                double byCells = 6.5 + extraLeft * 3.4;
                double byVel = arch.RefBarrelLengthIn * Math.Pow(Math.Max(0.5, 1.0 + velPct / 100.0), 1.8);
                estBarrelIn = SafeMath.Clamp(0.55 * byCells + 0.45 * byVel, 4.5, 32.0);
            }
            else
            {
                estBarrelIn = SafeMath.Clamp(4.0 + extraLeft * 1.5, 2.5, 10.0);
            }
        }
        mods.BarrelLengthIn = estBarrelIn;
        mods.PresetBarrelLengthIn = estBarrelIn;

        // 2. Muzzle device tree (OUTERMOST-DEVICE RULE: QD suppressor seals inner brake/comp;
        //    outer blast-diffuser shrouds like BMD/CRD/Warden override sibling/inner brakes;
        //    excludes Silencer-parented barrels and guards FlashHider brakes tagged muzzleModType=silencer!)
        MuzzleMod? outermostMuzzle = null;
        MuzzleMod? innerAdapterMuzzle = null;
        Mount? pistolFrameCompMount = null;
        int bestMuzzlePriority = -1;
        int bestMuzzleDepth = -1;
        int bestInnerPriority = -1;
        int bestInnerDepth = -1;
        double totalMuzzleTreeWeight = 0.0;
        int muzzleModCount = 0;

        foreach (Mod m in allMods)
        {
            if (m is MuzzleMod mm)
            {
                if (ReferenceEquals(mm, pseudoBarrelMod))
                    continue;

                muzzleModCount++;
                totalMuzzleTreeWeight += SafeMath.FiniteClamp(mm.Template?.Weight ?? 0.05, 0.0, 2.0, 0.05);
                int depth = ComputeParentDepth(mm, weapon);
                int prio = GetMuzzleDevicePriority(mm);

                if (outermostMuzzle == null
                    || prio > bestMuzzlePriority
                    || (prio == bestMuzzlePriority && depth > bestMuzzleDepth))
                {
                    if (outermostMuzzle != null
                        && (innerAdapterMuzzle == null || bestMuzzlePriority > bestInnerPriority
                            || (bestMuzzlePriority == bestInnerPriority && bestMuzzleDepth > bestInnerDepth)))
                    {
                        innerAdapterMuzzle = outermostMuzzle;
                        bestInnerPriority = bestMuzzlePriority;
                        bestInnerDepth = bestMuzzleDepth;
                    }
                    outermostMuzzle = mm;
                    bestMuzzlePriority = prio;
                    bestMuzzleDepth = depth;
                }
                else if (innerAdapterMuzzle == null || prio > bestInnerPriority
                    || (prio == bestInnerPriority && depth > bestInnerDepth))
                {
                    innerAdapterMuzzle = mm;
                    bestInnerPriority = prio;
                    bestInnerDepth = depth;
                }
            }
            else if (arch.IsPistol && m is Mount mnt && mnt.Template != null && mnt.Template.Recoil <= -5.0)
            {
                // Frame-mounted pistol compensators (USP Match -15%, USP Elite -10%, HK UCP -11%) are typed as Mount in EFT.
                string mntSearch = GetCanonicalSearchText(mnt.Template);
                if (mntSearch.Contains("compensator") || mntSearch.Contains("brake") || mntSearch.Contains("компенсатор"))
                {
                    if (pistolFrameCompMount == null || mnt.Template.Recoil < (pistolFrameCompMount.Template?.Recoil ?? 0.0))
                        pistolFrameCompMount = mnt;
                }
            }
        }

        string muzzleLabel = "Bare";
        string muzzleItemName = "Bare Muzzle";
        string muzzleDetail = "None";
        mods.MuzzleWeightKg = totalMuzzleTreeWeight;

        bool outerIsSilencer = outermostMuzzle != null && bestMuzzlePriority >= 4;
        bool barrelIsPortedComp = barrelMod?.Template is BarrelTemplate pbt
            && PartClassificationRules.IsPortedCompensatedBarrel(
                barrelIsIntegralSilencer,
                barrelMod.Slots != null && barrelMod.Slots.Length > 0,
                pbt.Recoil,
                GetCanonicalSearchText(pbt));

        if ((barrelIsIntegralSilencer || arch.IsIntegrallySuppressed) && !outerIsSilencer)
        {
            mods.MuzzleType = MuzzleType.Suppressor;
            mods.MuzzleRecoilPct = -12.0;
            mods.MuzzleBackpressure = SafeMath.Clamp((barrelDurabBurn - 1.05) * 0.45 + (barrelHeat - 1.0) * 0.5, 0.16, 0.42);
            muzzleLabel = "IntegralSuppressor";
            muzzleItemName = "Integral Suppressor";
            muzzleDetail = $"Integral (burn={barrelDurabBurn:F2} heat={barrelHeat:F2})";
        }
        else if (outermostMuzzle != null && bestMuzzlePriority > 0 && outermostMuzzle.Template is MuzzleModTemplate mmt)
        {
            string mTplId = mmt._id.ToString();
            string mSearch = GetCanonicalSearchText(mmt);
            PartRuleRegistry.Current.TryGetPartOverride(mTplId, out PartOverrideEntry? mOvr);
            bool hasMuzzleOverride = mOvr != null && mOvr.MuzzleType.HasValue;

            bool isSilModType = mmt.muzzleModType == EMuzzleType.silencer || mmt.muzzleModType == EMuzzleType.pms;
            bool falseSilencerBrake = PartClassificationRules.IsFalseSilencerMuzzleBrake(
                outermostMuzzle is Silencer,
                isSilModType,
                mSearch,
                mmt.Loudness);
            bool isTrueSilencer = hasMuzzleOverride
                ? (mOvr!.MuzzleType == MuzzleType.Suppressor || mOvr.MuzzleType == MuzzleType.FlowSuppressor)
                : (!falseSilencerBrake && (outermostMuzzle is Silencer || isSilModType));

            bool hasSealedInner = muzzleModCount > 1 && isTrueSilencer;
            mods.MuzzleSealedAdapterPresent = hasSealedInner;
            mods.MuzzleRecoilPct = SafeMath.FiniteClamp(mmt.Recoil, -35.0, 15.0, 0.0);
            double dburn = SafeMath.FiniteClamp(mmt.DurabilityBurnModificator, 0.5, 2.5, 1.0);
            double heat = SafeMath.FiniteClamp(mmt.HeatFactor, 0.5, 2.0, 1.0);
            string mName = WeaponArchetypeDatabase.GetLocalizedName(mmt);
            muzzleItemName = mName;
            string innerName = innerAdapterMuzzle?.Template != null ? $" over [{WeaponArchetypeDatabase.GetLocalizedName(innerAdapterMuzzle.Template)}]" : "";

            if (isTrueSilencer)
            {
                bool isFlow = hasMuzzleOverride
                    ? mOvr!.MuzzleType == MuzzleType.FlowSuppressor
                    : PartClassificationRules.IsFlowThroughSuppressor(mSearch);
                mods.MuzzleType = isFlow ? MuzzleType.FlowSuppressor : MuzzleType.Suppressor;
                double bpFromDb = SafeMath.Clamp((dburn - 1.08) * 0.52 + (heat - 1.02) * 0.70, 0.06, 0.55);
                mods.MuzzleBackpressure = isFlow ? Math.Min(bpFromDb, 0.14) : Math.Max(0.24, bpFromDb);
                muzzleLabel = (isFlow ? "FlowCan" : "Suppressor") + (hasSealedInner ? " (sealed QD)" : "");
            }
            else
            {
                mods.MuzzleType = PartClassificationRules.ClassifyNonSilencerMuzzle(
                    mmt.muzzleModType.ToString(),
                    mmt.Recoil,
                    mSearch,
                    mTplId);
                muzzleLabel = mods.MuzzleType switch
                {
                    MuzzleType.BlastDiffuser => "BlastDiffuser",
                    MuzzleType.MuzzleBrake => "MuzzleBrake",
                    MuzzleType.Compensator => "Compensator",
                    MuzzleType.Bare => "Bare",
                    _ => "FlashHider",
                };
            }

            muzzleDetail = $"{mName}{innerName} (type={mmt.muzzleModType} loud={mmt.Loudness} rec={mmt.Recoil:0.#}% wt={totalMuzzleTreeWeight:F2}kg burn={dburn:F2} heat={heat:F2})";
        }
        else if (pistolFrameCompMount?.Template != null)
        {
            double compWt = SafeMath.FiniteClamp(pistolFrameCompMount.Template.Weight, 0.0, 1.0, 0.25);
            totalMuzzleTreeWeight += compWt;
            mods.MuzzleWeightKg = totalMuzzleTreeWeight;
            mods.MuzzleType = MuzzleType.Compensator;
            mods.MuzzleRecoilPct = SafeMath.FiniteClamp(pistolFrameCompMount.Template.Recoil, -25.0, 0.0, -10.0);
            muzzleLabel = "Compensator";
            muzzleItemName = WeaponArchetypeDatabase.GetLocalizedName(pistolFrameCompMount.Template);
            muzzleDetail = $"{muzzleItemName} (frame comp rec={pistolFrameCompMount.Template.Recoil:0.#}% wt={compWt:F2}kg)";
        }
        else if (barrelIsPortedComp && barrelMod?.Template is BarrelTemplate portedBt)
        {
            mods.MuzzleType = MuzzleType.Compensator;
            mods.MuzzleRecoilPct = SafeMath.FiniteClamp(portedBt.Recoil, -15.0, 0.0, -5.0);
            muzzleLabel = "PortedBarrel";
            muzzleItemName = WeaponArchetypeDatabase.GetLocalizedName(portedBt);
            muzzleDetail = $"Ported Barrel ({muzzleItemName}, rec={portedBt.Recoil:0.#}%)";
        }
        else
        {
            mods.MuzzleType = MuzzleType.Bare;
            mods.MuzzleRecoilPct = 0.0;
            if (outermostMuzzle?.Template != null)
            {
                muzzleDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(outermostMuzzle.Template)} (thread cap/adapter, 0% rec)";
            }
        }

        // 3. Stock subtree (buffer tube + buttstock + rubber buttpad + PistolGrip thumbhole stocks;
        //    never swallow Stock-parented tactical accessories mounted outside mod_stock* slots!)
        double stockWeight = 0.0;
        double stockRecoilSum = 0.0;
        bool hasRealButtstock = false;
        bool hasFullChassisStock = false;
        bool realButtIsInline = false;
        bool realButtIsWire = false;
        bool realButtIsStandard = false;
        bool hasInlineAdapterOrTube = false;
        bool hasButtpad = false;
        double buttpadRecoilSum = 0.0;
        BufferTubeTier bufferTubeTier = BufferTubeTier.None;
        double bufferTubeRecoil = 0.0;
        Stock? combinedPistolGripStock = null;
        List<Mod> stockSubtreeMods = new List<Mod>(4);

        foreach (Mod m in allMods)
        {
            bool isStockInStockSlot = m is Stock && IsInsideStockSlotOrSubtree(m, weapon);
            bool isThumbholeGripStock = m is PistolGrip pgStock
                && pgStock.Template != null
                && PartClassificationRules.IsPistolGripThumbholeStock(
                    pgStock.Template.HasShoulderContact,
                    GetCanonicalSearchText(pgStock.Template),
                    HasEmptyButtstockChildSlot(pgStock.Slots));
            bool isStockButtpad = !isStockInStockSlot && !isThumbholeGripStock
                && !(m is Barrel || m is MuzzleMod || m is Handguard || m is Foregrip || m is PistolGrip || m is Gasblock)
                && IsDirectChildOfType<Stock>(m, weapon)
                && IsButtpadOrStockAccessory(m);

            if (!isStockInStockSlot && !isThumbholeGripStock && !isStockButtpad)
                continue;

            stockSubtreeMods.Add(m);
            double rawPieceWt = SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 3.0, 0.0);
            double pieceWt = rawPieceWt;
            bool isChassisPiece = m is Stock stMod && (IsChassisStock(stMod) || rawPieceWt >= 0.90);
            if (isChassisPiece)
                pieceWt = Math.Min(pieceWt, 0.85);
            stockWeight += pieceWt;

            string pieceTplId = m.TemplateId.ToString();
            string pieceSearch = GetCanonicalSearchText(m.Template);
            double pieceRec = SafeMath.FiniteClamp(m.Template?.Recoil ?? 0.0, -50.0, 20.0, 0.0);
            // Rubber buttpad sensor: JSON override / token rule OR pure slot topology (child mod_stock* mounted on a real buttstock, excluding cheek rests)
            bool isTopologyButtpad = IsMountedAsButtpadOnRealButtstock(m, pieceSearch);
            bool isRubberPad = isStockButtpad || isTopologyButtpad || PartClassificationRules.IsRubberButtpad(pieceSearch, pieceTplId);
            if (isRubberPad)
            {
                hasButtpad = true;
                buttpadRecoilSum += SafeMath.Clamp(pieceRec, -15.0, 5.0);
            }
            else
            {
                stockRecoilSum += pieceRec;
            }

            if (isThumbholeGripStock)
            {
                hasRealButtstock = true;
                realButtIsStandard = true;
            }
            else if (m is Stock st)
            {
                bool isRealButt = !isRubberPad && IsRealShoulderButtstock(st);
                if (isRealButt)
                {
                    hasRealButtstock = true;
                    if (isChassisPiece && !HasEmptyButtstockChildSlot(st.Slots))
                        hasFullChassisStock = true;
                }

                // Combined pistol-grip buttstocks (Hera CQR / CQR47 / Urbino / thumbhole stocks) replace mod_pistol_grip
                if (combinedPistolGripStock == null && IsCombinedPistolGripStock(st, pieceSearch))
                    combinedPistolGripStock = st;

                BufferTubeTier btTier = PartClassificationRules.ClassifyBufferTubeTier(pieceSearch, pieceRec, pieceTplId);
                if (btTier > bufferTubeTier)
                {
                    bufferTubeTier = btTier;
                    bufferTubeRecoil = SafeMath.Clamp(pieceRec, -10.0, 5.0);
                }

                PartClassificationRules.ClassifyStockStyle(pieceSearch, out bool isInlineStyle, out bool isWireStyle, pieceTplId);
                if (isRealButt)
                {
                    if (isWireStyle)
                        realButtIsWire = true;
                    else if (isInlineStyle)
                        realButtIsInline = true;
                    else
                        realButtIsStandard = true;
                }
                else if (isInlineStyle)
                {
                    hasInlineAdapterOrTube = true;
                }
            }
        }

        bool isFolded = false;
        try { isFolded = weapon.Folded; } catch { isFolded = false; }

        // Check ALL slots (including nested receiver/grip slots on MP5, MP5K-N, AXMC!) for mod_stock
        bool hasStockSlot = HasSlotMatching(weapon, "mod_stock");
        bool hasEffectiveStock;
        if (isFolded)
        {
            hasEffectiveStock = false;
        }
        else if (arch.HasIntegralStock)
        {
            // Weapons with an integral wood/polymer stock whose mod_stock slot holds only an optional buttpad (e.g. MP-43-1C)
            hasEffectiveStock = true;
            if (stockRecoilSum > -12.0)
                stockRecoilSum = -22.0 + stockRecoilSum;
        }
        else if (hasRealButtstock)
        {
            hasEffectiveStock = true;
        }
        else if (stockSubtreeMods.Count == 0 && !hasStockSlot && !arch.IsPistol && arch.DefaultStockType != StockType.FoldedOrNone)
        {
            // Integral-stock bullpups/rifles with NO mod_stock slot anywhere (AUG, MDR, RFB, Ash-12, AVT, SVT, etc.)
            hasEffectiveStock = true;
            stockRecoilSum = -22.0;
        }
        else
        {
            hasEffectiveStock = false;
        }

        string stockLabel;
        if (!hasEffectiveStock)
        {
            mods.StockType = StockType.FoldedOrNone;
            mods.StockRecoilPct = 0.0;
            mods.StockWeightKg = 0.0;
            mods.HasButtpad = false;
            mods.ButtpadRecoilPct = 0.0;
            mods.BufferTubeTier = BufferTubeTier.None;
            mods.BufferTubeRecoilPct = 0.0;
            stockLabel = isFolded ? "Folded" : (arch.IsPistol ? "Pistol" : "NoStock");
        }
        else
        {
            // Full precision sniper chassis with integral folding buttstock (e.g. Sako TRG M10 1.27 kg chassis,
            // where BSG put -17% recoil on the barrel and only -4% on the chassis) should never couple worse
            // than a standard rifle stock (~-20% equivalent -> ~88-89% lock).
            double effStockRecoilSum = (hasFullChassisStock && stockRecoilSum > -16.0)
                ? Math.Min(stockRecoilSum, -20.0)
                : stockRecoilSum;
            mods.StockWeightKg = stockWeight > 0.0 ? stockWeight : 0.45;
            mods.StockRecoilPct = SafeMath.Clamp(effStockRecoilSum, -50.0, 0.0);
            mods.HasButtpad = hasButtpad;
            mods.ButtpadRecoilPct = SafeMath.Clamp(buttpadRecoilSum, -15.0, 0.0);
            mods.BufferTubeTier = bufferTubeTier;
            mods.BufferTubeRecoilPct = SafeMath.Clamp(bufferTubeRecoil, -10.0, 0.0);
            mods.StockType = PartClassificationRules.ResolveEffectiveStockType(
                arch.DefaultStockType,
                arch.IsPistol,
                stockWeight,
                realButtIsInline,
                realButtIsWire,
                realButtIsStandard,
                hasInlineAdapterOrTube);

            if (arch.IsPistol)
            {
                stockLabel = mods.StockType == StockType.Inline ? "Inline (Pistol Chassis)" : "Wire/Clip (Pistol Stock)";
            }
            else if (mods.StockType == StockType.WireOrFolding)
            {
                stockLabel = "Wire/Folder";
            }
            else if (mods.StockType == StockType.Inline && (realButtIsInline || hasInlineAdapterOrTube))
            {
                stockLabel = "Inline (AR/Tube)";
            }
            else
            {
                stockLabel = mods.StockType.ToString();
            }
        }

        // 4. Foregrip, Handguard, PistolGrip, Receiver/Slide, & Gas Block (with heavy AK gas-tube handguard disambiguation!)
        Foregrip? foregripMod = null;
        Handguard? handguardMod = null;
        PistolGrip? pistolGripMod = null;
        ForegripPoseMetrics foregripPose = ForegripPoseMetrics.None;
        bool hasForegripPoseOverride = false;
        double foregripRec = 0.0;
        double handguardWt = 0.0;
        double handguardRec = 0.0;
        int maxHandguardCells = 0;
        string primaryHgName = "None";
        double receiverRec = 0.0;
        string receiverName = "Std";
        bool hasAdjGasBlock = false;
        double gasBlockRec = 0.0;
        double frontAccWt = 0.0;
        int frontAccCount = 0;
        double bipodWt = 0.0;
        double opticWt = 0.0;
        string fgDetail = "None";
        string hgDetail = "None";
        string gbDetail = "None";

        foreach (Mod m in allMods)
        {
            if (m is Foregrip fg)
            {
                string fgTplId = fg.TemplateId.ToString();
                string fgSearch = GetCanonicalSearchText(fg.Template);
                if (PartClassificationRules.IsCarryHandleNotForegrip(fgSearch))
                    continue;
                foregripMod = fg;
                foregripRec += SafeMath.FiniteClamp(fg.Template?.Recoil ?? 0.0, -15.0, 10.0, 0.0);

                // Precedence: 1) explicit JSON partOverride, 2) cached 3D GripPose (or live 3D below), 3) smooth prior
                if (PartRuleRegistry.Current.TryGetPartOverride(fgTplId, out PartOverrideEntry fgOvr)
                    && (fgOvr.ForegripAngledBias.HasValue || fgOvr.ForegripCant45.HasValue || fgOvr.ForegripEnclosed.HasValue))
                {
                    hasForegripPoseOverride = true;
                    foregripPose = PartClassificationRules.EvaluateForegripPrior(fgTplId, fgSearch, fg.Template?.Ergonomics ?? 0.0, fg.Template?.Recoil ?? 0.0);
                }
                else if (GripPoseAnalyzer.TryGetCached(fgTplId, out ForegripPoseMetrics cachedPose))
                {
                    foregripPose = cachedPose;
                }
                else
                {
                    foregripPose = PartClassificationRules.EvaluateForegripPrior(fgTplId, fgSearch, fg.Template?.Ergonomics ?? 0.0, fg.Template?.Recoil ?? 0.0);
                }
            }
            else if (m is Handguard hg)
            {
                int cells = Math.Max(0, hg.Template?.ExtraSizeLeft ?? 0);
                if (handguardMod == null || cells > maxHandguardCells)
                {
                    handguardMod = hg;
                    if (hg.Template != null)
                        primaryHgName = WeaponArchetypeDatabase.GetLocalizedName(hg.Template);
                }
                if (cells > maxHandguardCells)
                    maxHandguardCells = cells;
                if (hg.Template != null)
                {
                    handguardWt += SafeMath.FiniteClamp(hg.Template.Weight, 0.0, 2.5, 0.0);
                    handguardRec += SafeMath.FiniteClamp(hg.Template.Recoil, -12.0, 10.0, 0.0);
                }
            }
            else if (m is PistolGrip pg)
            {
                pistolGripMod = pg;
            }
            else if (m is Receiver rcv)
            {
                if (rcv.Template != null)
                {
                    receiverRec += SafeMath.FiniteClamp(rcv.Template.Recoil, -12.0, 10.0, 0.0);
                    receiverName = WeaponArchetypeDatabase.GetLocalizedName(rcv.Template);
                }
            }
            else if (m is Gasblock gb)
            {
                string gbTplId = gb.TemplateId.ToString();
                double gbWt = SafeMath.FiniteClamp(gb.Template?.Weight ?? 0.10, 0.01, 2.0, 0.10);
                bool hasHandguardRailSlots = HasHandguardComboSlots(gb.Slots);
                bool isAdj = PartClassificationRules.IsGenuineAdjustableGasBlock(gbWt, hasHandguardRailSlots, GetCanonicalSearchText(gb.Template), gbTplId);
                if (isAdj)
                {
                    hasAdjGasBlock = true;
                    gasBlockRec += SafeMath.FiniteClamp(gb.Template?.Recoil ?? 0.0, -10.0, 5.0, 0.0);
                }
                else if (hasHandguardRailSlots && gb.Template != null)
                {
                    // Handguard-combo gas tubes (VS-24+VS-33c, TROY, SLR ION Lite, AK-50 MLOK, SAG MK1) act as front rails
                    handguardWt += SafeMath.FiniteClamp(gbWt - 0.10, 0.0, 2.0, 0.0);
                    handguardRec += SafeMath.FiniteClamp(gb.Template.Recoil, -10.0, 5.0, 0.0);
                }
                if (gb.Template != null)
                    gbDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(gb.Template)} (wt={gbWt:F2}kg rec={gb.Template.Recoil:0.#}% {(isAdj ? "ADJ" : (hasHandguardRailSlots ? "HG-Combo" : "Fixed"))})";
            }
            else if (m is TacticalCombo || m is Flashlight)
            {
                double accWt = SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 2.0, 0.0);
                frontAccWt += accWt;
                frontAccCount++;
            }
            else if (m is Bipod)
            {
                // Factory/rail bipods add honest forward cantilever weight when standing offhand (and 0% when
                // deployed on Bipod/Prone), without triggering the stacked-flashlight off-axis rail clutter penalty.
                bipodWt += SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 2.5, 0.0);
            }
            else if (m is SightMod)
            {
                opticWt += SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 3.0, 0.0);
            }
            else if (m is Mount && !ReferenceEquals(m, pistolFrameCompMount) && !stockSubtreeMods.Contains(m))
            {
                double mntWt = SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 2.0, 0.0);
                if (IsMountedOnFrontRail(m, weapon))
                {
                    frontAccWt += mntWt;
                    if (mntWt >= 0.15)
                        frontAccCount++;
                }
                else
                {
                    opticWt += mntWt;
                }
            }
        }

        if (handguardMod != null)
        {
            hgDetail = $"{primaryHgName} (wt={handguardWt:F2}kg cells={maxHandguardCells} rec={handguardRec:0.#}%)";
        }

        mods.ForegripPose = foregripPose;
        mods.ForegripStyle = foregripMod != null ? foregripPose.ToDisplayStyle() : ForegripStyle.None;
        mods.ForegripRecoilPct = foregripRec;
        mods.HandguardWeightKg = SafeMath.Clamp(handguardWt, 0.0, 3.0);
        mods.HandguardRecoilPct = SafeMath.Clamp(handguardRec, -12.0, 10.0);
        mods.FrontAccessoryWeightKg = SafeMath.Clamp(frontAccWt, 0.0, 4.0);
        mods.FrontAccessoryCount = frontAccCount;
        mods.BipodWeightKg = SafeMath.Clamp(bipodWt, 0.0, 2.5);
        mods.OpticWeightKg = SafeMath.Clamp(opticWt, 0.0, 3.5);
        mods.ReceiverRecoilPct = SafeMath.Clamp(receiverRec, -12.0, 10.0);

        string pgDetail = "None";
        if (pistolGripMod?.Template != null)
        {
            mods.HasPistolGrip = true;
            mods.PistolGripErgonomics = SafeMath.FiniteClamp(pistolGripMod.Template.Ergonomics, -10.0, 30.0, 5.0);
            mods.PistolGripRecoilPct = SafeMath.FiniteClamp(pistolGripMod.Template.Recoil, -10.0, 10.0, 0.0);
            pgDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(pistolGripMod.Template)} (e={mods.PistolGripErgonomics:+0.#;-0.#;0} rec={mods.PistolGripRecoilPct:0.#}%)";
        }
        else if (combinedPistolGripStock?.Template != null)
        {
            // Combined pistol-grip buttstocks (Hera CQR / CQR47 / Urbino) integrate a full ergonomic grip
            // while removing mod_pistol_grip; grant proportional Ergo grip credit without double-counting stock -Recoil%.
            mods.HasPistolGrip = true;
            mods.PistolGripErgonomics = SafeMath.Clamp(combinedPistolGripStock.Template.Ergonomics * 0.70, 3.0, 15.0);
            mods.PistolGripRecoilPct = 0.0;
            pgDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(combinedPistolGripStock.Template)} [combo] (e={mods.PistolGripErgonomics:+0.#;-0.#;0})";
        }
        mods.HasAdjustableGasBlock = hasAdjGasBlock;
        mods.GasBlockRecoilPct = gasBlockRec;

        string rcvDetail = Math.Abs(receiverRec) > 0.05 ? $"{receiverName} (rec={receiverRec:0.#}%)" : "Std";
        string accDetail = (frontAccWt > 0.01 || bipodWt > 0.01 || opticWt > 0.01)
            ? $" | Acc={frontAccWt:F2}kg/{frontAccCount}{(bipodWt > 0.01 ? $" Bip={bipodWt:F2}kg" : "")} Opt={opticWt:F2}kg"
            : string.Empty;

        string stockNames = stockSubtreeMods.Count > 0
            ? string.Join(" + ", stockSubtreeMods.ConvertAll(sm => sm.Template != null ? WeaponArchetypeDatabase.GetLocalizedName(sm.Template) : "?"))
            : (hasEffectiveStock ? "Integral" : "None");
        string stockDetail = $"{stockNames} (folded={isFolded} hasButt={hasRealButtstock} rec={mods.StockRecoilPct:0.#}% wt={stockWeight:F2}kg -> {stockLabel})";
        string gripHgGbDetail = $"FG={fgDetail} | HG={hgDetail} | GB={gbDetail} | PG={pgDetail} | RCV={rcvDetail}{accDetail}";

        // Default support-hand reach from barrel/handguard before 3D bone measurement.
        // Use Math.Max so full-length rifles/LMGs whose handguard has ExtraSizeLeft == 0 (RPD, AKMS, M249,
        // Valmet M78, Saiga-12K, MP-153) are never crushed downward to 22 cm!
        double fallbackReachM = arch.IsPistol ? 0.14 : SafeMath.Clamp(0.18 + (estBarrelIn / 16.0) * 0.10, 0.18, 0.38);
        if (handguardMod?.Template != null)
        {
            double hgCellReach = SafeMath.Clamp(0.22 + maxHandguardCells * 0.055, 0.19, 0.42);
            fallbackReachM = Math.Max(fallbackReachM, hgCellReach);
        }
        mods.HandguardReachM = fallbackReachM;

        // 5. Live Unscaled Rigid-Body 3D Geometry + com.tyfon.weaponcustomizer Grip & Stock Bone Integration!
        // Measure strictly between REAL weapon child bones (PistolGrip -> Fireport / Foregrip) in unscaled
        // rigid weaponTf space so we are 100% immune to:
        //   - EFT's dynamic RibcageScaleCurrent FOV scaling (any FOV 50..75 or FOVFix)
        //   - Draw/holster animations and stale empty-hands dummy Fireport transforms during weapon swap
        //   - Differing weapon_root origins across EFT/modded prefabs (buttpad vs receiver vs grip)
        string geoSource = "Template";
        bool usedWcStock = false;
        bool usedWcGrip = false;
        string rigidGeoDetail = "Template fallback";
        bool diagHasFiringHand = false;
        Vector3 diagFiringHandLocal = Vector3.zero;

        try
        {
            bool usingPreviewRig = firearmController == null && pwa == null && previewRig != null && previewRig.IsValid;
            bool isCompareClone = usingPreviewRig && !ReferenceEquals(weapon, previewRig!.OwnerWeapon);

            Transform? weaponTf;
            Transform? activeFireport;
            ContainerCollectionView? ccv;

            if (usingPreviewRig)
            {
                weaponTf = previewRig!.WeaponRoot;
                activeFireport = previewRig.Fireport;
                ccv = previewRig.Ccv;
            }
            else
            {
                PlayerSpring? hc = pwa != null ? pwa.HandsContainer : null;
                weaponTf = hc != null ? hc.Weapon : null;

                // Explicit Unity != null checks (never use C# ?. or ?? on UnityEngine.Object subclasses!)
                activeFireport = null;
                if (firearmController != null && firearmController.CurrentFireport != null && firearmController.CurrentFireport.Original != null)
                    activeFireport = firearmController.CurrentFireport.Original;
                else if (hc != null && hc.Fireport != null)
                    activeFireport = hc.Fireport;

                ccv = firearmController != null ? firearmController.CCV : null;
            }

            if (weaponTf != null && activeFireport != null
                && TryGetRigidTransformRelativeTo(activeFireport, weaponTf, out Vector3 fireportRigidPos, out Quaternion fireportRigidRot))
            {
                // Verify this is the live weapon prefab (not the empty-hands 34.9cm dummy Fireport!)
                // by confirming at least one real mod bone from this weapon's CCV is a child of weaponTf.
                bool hasLiveModBone = usingPreviewRig;
                Vector3 pistolGripRigidPos = Vector3.zero;
                bool hasPistolGripBone = false;
                bool pistolGripFromTrigger = false;
                bool pistolGripFromRightPose = false;
                bool pistolGripFromRightMarker = false;

                if (ccv != null)
                {
                    if (pistolGripMod != null && TryFindModBone(ccv, pistolGripMod, weapon, isCompareClone, out Transform? pgBone, out _)
                        && pgBone != null && TryGetRigidTransformRelativeTo(pgBone, weaponTf, out pistolGripRigidPos, out _))
                    {
                        hasPistolGripBone = true;
                        hasLiveModBone = true;
                    }
                    else
                    {
                        // Priority 2: Empty mod_pistol_grip socket bone on the live weapon (e.g. M4A1/AK with Hera CQR stock!).
                        if (TryFindEmptySlotBone(ccv, "mod_pistol_grip", out Transform? emptyPgBone)
                            && emptyPgBone != null && TryGetRigidTransformRelativeTo(emptyPgBone, weaponTf, out pistolGripRigidPos, out _))
                        {
                            hasPistolGripBone = true;
                            hasLiveModBone = true;
                        }

                        if (!hasLiveModBone)
                        {
                            for (int i = 0; i < allMods.Count; i++)
                            {
                                if (TryFindModBone(ccv, allMods[i], weapon, isCompareClone, out Transform? anyBone, out _)
                                    && anyBone != null && anyBone.IsChildOf(weaponTf))
                                {
                                    hasLiveModBone = true;
                                    break;
                                }
                            }
                        }
                    }
                }

                if (hasLiveModBone)
                {
                    // In rigid weaponTf space: -Fireport.up = forward toward muzzle, +Fireport.forward = weapon up
                    Vector3 fwdLocal = fireportRigidRot * Vector3.down;
                    if (fwdLocal.sqrMagnitude < 1e-4f) fwdLocal = new Vector3(0f, -1f, 0f);
                    else fwdLocal.Normalize();

                    Vector3 upLocal = fireportRigidRot * Vector3.forward;
                    if (upLocal.sqrMagnitude < 1e-4f) upLocal = new Vector3(0f, 0f, 1f);
                    else upLocal.Normalize();

                    Vector3 rightLocal = Vector3.Cross(upLocal, fwdLocal);
                    if (rightLocal.sqrMagnitude < 1e-4f) rightLocal = fireportRigidRot * Vector3.right;
                    else rightLocal.Normalize();

                    // Priority 3: Centerline weapon_trigger / mod_trigger shifted -2 cm back to pistol-grip plane.
                    // Fixes integral-grip weapons (M700, M249, MP5, MP-153, RFB, ASh-12, TRG M10, Obrez) whose
                    // weapon_R_IK_marker sits 15 cm behind the trigger at the right wrist!
                    if (!hasPistolGripBone
                        && GripPoseAnalyzer.TryFindWeaponTriggerBone(
                            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
                            out _, out Vector3 triggerPos))
                    {
                        pistolGripRigidPos = triggerPos - fwdLocal * 0.020f;
                        hasPistolGripBone = true;
                        pistolGripFromTrigger = true;
                    }

                    // Priority 4: Deepest Right-hand GripPose under weaponTf (custom weapons lacking weapon_trigger).
                    if (!hasPistolGripBone
                        && GripPoseAnalyzer.TryFindDeepestHandPose(weaponTf, GripPose.EHand.Right, excludeSubtree: null, out Transform? rPoseTf)
                        && rPoseTf != null && TryGetRigidTransformRelativeTo(rPoseTf, weaponTf, out pistolGripRigidPos, out _))
                    {
                        hasPistolGripBone = true;
                        pistolGripFromRightPose = true;
                    }

                    // Priority 5: Last-resort centerline weapon_R_IK_marker / weapon_R_hand_marker shifted +13.5 cm
                    // forward from right wrist to pistol-grip plane for custom mod weapons without weapon_trigger.
                    if (!hasPistolGripBone
                        && GripPoseAnalyzer.TryFindWeaponRightHandMarker(
                            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
                            out _, out Vector3 rMarkerPos))
                    {
                        pistolGripRigidPos = rMarkerPos + fwdLocal * 0.135f;
                        hasPistolGripBone = true;
                        pistolGripFromRightMarker = true;
                    }

                    if (hasPistolGripBone)
                    {
                        diagHasFiringHand = true;
                        diagFiringHandLocal = pistolGripRigidPos;
                    }

                    bool unstockedPistol = arch.IsPistol && !hasEffectiveStock;
                    double fpDot = Vector3.Dot(fireportRigidPos, fwdLocal);
                    double measuredMuzzleDist;
                    string originTag;

                    // Pre-extract WeaponCustomizer stock delta & real 3D buttpad bounds (MeshFilter.sharedMesh.bounds)
                    // so MeasuredLopM, MeasuredButtpadDropM, MeasuredMuzzleDistM, and Mass3D pivotFwd all anchor
                    // cleanly to the true 3D stock buttpad face (without double-counting WC slides!).
                    double wcStockAxialPre = 0.0;
                    double wcStockVertPre = 0.0;
                    bool usedWcStockPre = false;
                    if (hasEffectiveStock && ccv != null && stockSubtreeMods.Count > 0)
                    {
                        Vector3 totalStockRigidDelta = Vector3.zero;
                        for (int i = 0; i < stockSubtreeMods.Count; i++)
                        {
                            if (TryFindModBone(ccv, stockSubtreeMods[i], weapon, isCompareClone, out Transform? stockBone, out bool stockSameItem)
                                && stockSameItem && stockBone != null && stockBone.parent != null
                                && WeaponCustomizerBridge.TryGetLocalDelta(stockBone, out Vector3 localDeltaInParent)
                                && TryGetRigidTransformRelativeTo(stockBone.parent, weaponTf, out _, out Quaternion parentRigidRot))
                            {
                                totalStockRigidDelta += parentRigidRot * localDeltaInParent;
                                usedWcStockPre = true;
                            }
                        }

                        if (usedWcStockPre)
                        {
                            wcStockAxialPre = -Vector3.Dot(totalStockRigidDelta, fwdLocal);
                            wcStockVertPre = Vector3.Dot(totalStockRigidDelta, upLocal);
                        }
                    }

                    bool hasMeasuredLop3D = false;
                    double measuredBaseLopM = 0.0;
                    double measuredButtpadDropM = 0.0;
                    if (hasPistolGripBone)
                    {
                        // Real 3D firing-hand palm drop below bore line (mod_pistol_grip screw sits ~3.2 cm above palm;
                        // GripPose and weapon_R_*_marker already sit at the palm center).
                        bool isPalmAnchor = pistolGripFromRightPose || pistolGripFromRightMarker;
                        double firingDrop = -Vector3.Dot(pistolGripRigidPos - fireportRigidPos, upLocal)
                            + (isPalmAnchor ? 0.0 : 0.032);
                        if (firingDrop >= 0.025 && firingDrop <= 0.15)
                            mods.MeasuredFiringHandDropM = firingDrop;

                        if (hasEffectiveStock && ccv != null && stockSubtreeMods.Count > 0
                            && TryMeasureStockButtpad3D(
                                ccv, stockSubtreeMods, weapon, isCompareClone, weaponTf,
                                fireportRigidPos, fwdLocal, upLocal,
                                out double buttpadRearFwd, out double buttpadDropBelowBore))
                        {
                            double pgFwd = Vector3.Dot(pistolGripRigidPos, fwdLocal);
                            double palmTrim = pistolGripFromRightPose ? 0.02 : 0.0;
                            double rawLopWithWc = (pgFwd - buttpadRearFwd) - palmTrim;
                            if (rawLopWithWc >= 0.15 && rawLopWithWc <= 0.50)
                            {
                                measuredBaseLopM = SafeMath.Clamp(rawLopWithWc - wcStockAxialPre, 0.16, 0.46);
                                mods.MeasuredLopM = measuredBaseLopM;
                                hasMeasuredLop3D = true;
                                if (buttpadDropBelowBore >= 0.005 && buttpadDropBelowBore <= 0.14)
                                {
                                    measuredButtpadDropM = buttpadDropBelowBore;
                                    mods.MeasuredButtpadDropM = buttpadDropBelowBore;
                                }
                            }
                        }

                        // Exact physical distance from firing hand (PistolGrip socket, Right GripPose, or Right IK marker)
                        // to Fireport + true 3D buttpad-to-grip LOP (or default 32/35cm shoulder offset when stock is integral).
                        double pgToMuzzle = Vector3.Dot(fireportRigidPos - pistolGripRigidPos, fwdLocal);
                        double palmTrimMuz = pistolGripFromRightPose ? 0.02 : 0.0;
                        double shoulderBehindGrip = unstockedPistol
                            ? (0.08 - palmTrimMuz)
                            : (hasEffectiveStock
                                ? (hasMeasuredLop3D
                                    ? measuredBaseLopM
                                    : ((arch.IsBullpup ? SupportArmBiomechanics.DefaultBullpupLopM : SupportArmBiomechanics.DefaultConventionalLopM) - palmTrimMuz))
                                : (0.10 - palmTrimMuz));
                        measuredMuzzleDist = pgToMuzzle + shoulderBehindGrip;
                        string pgSrcTag = pistolGripFromTrigger
                            ? "trigToFp"
                            : (pistolGripFromRightPose ? "rPoseToFp" : (pistolGripFromRightMarker ? "rMkrToFp" : "pgToFp"));
                        string shTag = hasMeasuredLop3D ? $"lop3D={measuredBaseLopM * 100:F1}cm" : $"sh={shoulderBehindGrip * 100:F0}cm";
                        originTag = $"{pgSrcTag}={pgToMuzzle * 100:F1}cm+{shTag}";
                    }
                    else
                    {
                        // Last-resort fallback when neither PistolGrip bone nor Right GripPose exists:
                        // When fpDot > 0.55 on stocked rifles, weapon_root is ALREADY at the buttpad (rearMargin = 0.00,
                        // preventing the +8 cm double-count on integral-stock guns!).
                        double rearMargin = unstockedPistol
                            ? 0.11
                            : (hasEffectiveStock
                                ? (fpDot > 0.55 ? 0.00 : 0.20)
                                : (fpDot > 0.55 ? -0.20 : 0.10));
                        measuredMuzzleDist = fpDot + rearMargin;
                        originTag = $"fpDot={fpDot * 100:F1}cm{rearMargin * 100:+0;-0;+0}cm";
                    }

                    // When comparing a hovered barrel of different length against the live 3D preview rig,
                    // shift the measured muzzle distance by the exact barrel length difference so hover compare stays faithful.
                    if (isCompareClone && previewRig!.BaseBarrelLengthIn > 0.5 && Math.Abs(estBarrelIn - previewRig.BaseBarrelLengthIn) > 0.2)
                    {
                        measuredMuzzleDist += (estBarrelIn - previewRig.BaseBarrelLengthIn) * 0.0254;
                    }

                    double minValidMuzzle = unstockedPistol ? 0.12 : 0.30;
                    double maxValidMuzzle = unstockedPistol ? 0.55 : 1.50;

                    if (measuredMuzzleDist >= minValidMuzzle && measuredMuzzleDist <= maxValidMuzzle)
                    {
                        mods.MeasuredMuzzleDistM = measuredMuzzleDist;
                        geoSource = usingPreviewRig ? "3D-Preview" : "3D-Rigid";
                        string gripGeoInfo = "no-fg";
                        string stockGeoInfo = "std";

                        // Refine BarrelLengthIn from rigid 3D geometry only when the barrel did not provide an explicit
                        // physical length spec ("508mm", "14.5 inch", "750мм"), e.g. integral SBRs or unnamed mod barrels.
                        // Note: EFT's CurrentFireport stays on the barrel muzzle crown even with brakes/suppressors
                        // attached on most weapons, so zero muzzleOverhang subtraction is applied.
                        if (!hasParsedBarrelLen && !isCompareClone)
                        {
                            if (hasPistolGripBone)
                            {
                                double pgToMuz = Vector3.Dot(fireportRigidPos - pistolGripRigidPos, fwdLocal);
                                double chamberAheadOfGripM = unstockedPistol ? 0.035 : (arch.IsBullpup ? -0.10 : 0.14);
                                double geomBarrelIn = (pgToMuz - chamberAheadOfGripM) / 0.0254;
                                double minB = unstockedPistol ? 2.0 : 4.0;
                                double maxB = unstockedPistol ? 10.0 : 32.0;
                                if (geomBarrelIn >= minB && geomBarrelIn <= maxB)
                                {
                                    mods.BarrelLengthIn = geomBarrelIn;
                                    mods.PresetBarrelLengthIn = geomBarrelIn;
                                }
                            }
                            else if (!arch.IsPistol && (barrelMod != null || arch.IsFallbackArchetype))
                            {
                                // Integral-pistol-grip rifles/LMGs/shotguns without an explicit length tag:
                                // refine barrel length from buttpad/hand-to-muzzle distance.
                                double behindChamberM = hasEffectiveStock ? (arch.IsBullpup ? 0.33 : 0.54) : 0.26;
                                double geomBarrelIn = (measuredMuzzleDist - behindChamberM) / 0.0254;
                                if (geomBarrelIn >= 4.0 && geomBarrelIn <= 34.0)
                                {
                                    mods.BarrelLengthIn = geomBarrelIn;
                                    mods.PresetBarrelLengthIn = geomBarrelIn;
                                }
                            }
                        }

                        if (usingPreviewRig && !isCompareClone)
                        {
                            previewRig!.BaseBarrelLengthIn = mods.BarrelLengthIn;
                        }

                        if (ccv != null)
                        {
                            // A. Live Foregrip rigid reach + 3D GripPose measurement!
                            //    When hovering a DIFFERENT foregrip (or onto an empty mod_foregrip slot), gripBone still
                            //    gives the exact 3D rail position so compare reach never snaps to template fallback!
                            if (foregripMod != null && TryFindModBone(ccv, foregripMod, weapon, isCompareClone, out Transform? gripBone, out bool gripSameItem)
                                && gripBone != null
                                && TryGetRigidTransformRelativeTo(gripBone, weaponTf, out Vector3 gripRigidPos, out _))
                            {
                                if (gripSameItem && !hasForegripPoseOverride
                                    && GripPoseAnalyzer.TryMeasureFromBone(
                                        gripBone, weaponTf, rightLocal, upLocal, fwdLocal,
                                        foregripMod.TemplateId.ToString(), out ForegripPoseMetrics livePose))
                                {
                                    foregripPose = livePose;
                                    mods.ForegripPose = livePose;
                                    mods.ForegripStyle = livePose.ToDisplayStyle();
                                }

                                double gripAheadM;
                                if (hasPistolGripBone)
                                {
                                    // Direct physical hand-to-hand distance along the barrel axis!
                                    gripAheadM = Vector3.Dot(gripRigidPos - pistolGripRigidPos, fwdLocal);
                                }
                                else
                                {
                                    // Estimate firing-hand position ~28cm ahead of buttpad/root when pistol grip is integral
                                    gripAheadM = Vector3.Dot(gripRigidPos, fwdLocal) - (fpDot > 0.55 ? 0.28 : 0.0);
                                }

                                if (gripAheadM >= 0.08 && gripAheadM <= 0.65)
                                {
                                    // Check WC delta on foregripBone only when it belongs to the same item; always include parent rail mounts!
                                    Transform? wcStart = gripSameItem ? gripBone : gripBone.parent;
                                    Vector3 gripWc = Vector3.zero;
                                    usedWcGrip = wcStart != null && TryGetAnyAncestorWcDelta(wcStart, weaponTf, out gripWc);
                                    double maxReach = Math.Max(0.22, Math.Min(usedWcGrip ? 0.54 : 0.48, measuredMuzzleDist - 0.06));
                                    double liveReachM = SafeMath.Clamp(gripAheadM, 0.14, maxReach);
                                    mods.HandguardReachM = liveReachM;
                                    mods.HasCustomForegripReach = usedWcGrip;
                                    string poseTag = foregripPose.IsMeasured3D ? $"3D-Pose(b={foregripPose.AngledBias:+0.00;-0.00})" : "Prior";
                                    gripGeoInfo = usedWcGrip
                                        ? $"handSpan={gripAheadM * 100:F1}cm {poseTag} (WC d={gripWc.magnitude * 100:F1}cm)"
                                        : $"handSpan={gripAheadM * 100:F1}cm {poseTag}";
                                    if (usedWcGrip)
                                        geoSource += "+WC-Grip";
                                }
                            }
                            else if (foregripMod == null && !arch.IsPistol)
                            {
                                // A2. Bare handguard / bare weapon 3D Left-hand GripPose reach!
                                //     Eliminates template vs 3D inversion on bare KAC RIS vs CQR foregrip
                                //     and replaces barrel-length guesses on bare PKM / RPD / AKMS / M249 with real hand IK!
                                Transform? excludeFgBone = null;
                                if (isCompareClone)
                                    TryFindEmptySlotBone(ccv, "mod_foregrip", out excludeFgBone);

                                Transform? bareSupportTf = null;
                                Vector3 bareLeftPos = Vector3.zero;
                                bool hasBareLeftPos = false;
                                string bareTag = "bare-3D";
                                if (GripPoseAnalyzer.TryFindDeepestHandPose(weaponTf, GripPose.EHand.Left, excludeFgBone, out Transform? bareLeftPose)
                                    && bareLeftPose != null
                                    && TryGetRigidTransformRelativeTo(bareLeftPose, weaponTf, out Vector3 bareWristPos, out Quaternion bareWristRot))
                                {
                                    bareLeftPos = GripPoseAnalyzer.WristToLeftPalmCenter(bareWristPos, bareWristRot);
                                    bareSupportTf = bareLeftPose;
                                    hasBareLeftPos = true;
                                    bareTag = "bare-3D";
                                }
                                else if (GripPoseAnalyzer.TryFindWeaponLeftHandMarker(
                                    weaponTf, fireportRigidPos, rightLocal, fwdLocal,
                                    out Transform? bareIkMarker, out bareLeftPos)
                                    && bareIkMarker != null)
                                {
                                    // Bare receivers/barrels with no GripPose use centerline-validated weapon_L_*_marker
                                    // shifted from wrist to palm center (off-side rest-pose dummy markers like PKM's
                                    // side marker are rejected here and resolved dynamically from live HandsHierarchy IK).
                                    bareSupportTf = bareIkMarker;
                                    hasBareLeftPos = true;
                                    bareTag = "bare-IK";
                                }

                                if (bareSupportTf != null && hasBareLeftPos)
                                {
                                    double bareAheadM = hasPistolGripBone
                                        ? Vector3.Dot(bareLeftPos - pistolGripRigidPos, fwdLocal)
                                        : (Vector3.Dot(bareLeftPos, fwdLocal) - (fpDot > 0.55 ? 0.28 : 0.0));
                                    if (bareAheadM >= 0.10 && bareAheadM <= 0.58)
                                    {
                                        double maxReach = Math.Max(0.22, Math.Min(0.46, measuredMuzzleDist - 0.10));
                                        mods.HandguardReachM = SafeMath.Clamp(bareAheadM, 0.14, maxReach);
                                        gripGeoInfo = $"{bareTag}={bareAheadM * 100:F1}cm";
                                    }
                                }
                            }

                            // B. Record pre-extracted WeaponCustomizer Stock delta & 3D buttpad diagnostics
                            if (usedWcStockPre)
                            {
                                mods.StockAxialDeltaM = wcStockAxialPre;
                                mods.StockVerticalDeltaM = wcStockVertPre;
                                usedWcStock = true;
                                geoSource += "+WC-Stock";
                                stockGeoInfo = $"WC raw dAx={mods.StockAxialDeltaM * 100:+0.0;-0.0;0.0}cm dVt={mods.StockVerticalDeltaM * 1000:+0.0;-0.0;0.0}mm";
                            }
                            if (hasMeasuredLop3D)
                            {
                                string lopNote = $"3D-LOP={measuredBaseLopM * 100:F1}cm" + (measuredButtpadDropM > 0.005 ? $" drop={measuredButtpadDropM * 1000:F0}mm" : "");
                                stockGeoInfo = stockGeoInfo == "std" ? lopNote : $"{stockGeoInfo} ({lopNote})";
                            }

                            // C. True 3D Rigid-Body Point-Mass Accumulation relative to fireport bore centerline (X=0, Y=0)
                            //    and shoulder/wrist pivot (Z=0). Feeds true 3D CoM, (I_pitch, I_yaw, I_roll), above/below bore
                            //    attenuation, top-heavy roll inertia, and asymmetric side-rail yaw pull!
                            double pivotFwd = fpDot - measuredMuzzleDist;
                            double defaultRecZ = hasPistolGripBone
                                ? SafeMath.Clamp(Vector3.Dot(pistolGripRigidPos, fwdLocal) - pivotFwd + (arch.IsBullpup ? -0.02 : 0.06), 0.05, measuredMuzzleDist * 0.85)
                                : SafeMath.Clamp(unstockedPistol ? 0.07 : (hasEffectiveStock ? (arch.IsBullpup ? 0.24 : 0.30) : 0.15), 0.05, measuredMuzzleDist * 0.85);
                            double barrelLenEstM = SafeMath.Clamp(mods.BarrelLengthIn * 0.0254, 0.06, 0.95);

                            int measuredCount = 0;
                            double fixedModMass = 0.0;
                            double sumMx = 0.0, sumMy = 0.0, sumMz = 0.0;
                            double sumMxx = 0.0, sumMyy = 0.0, sumMzz = 0.0;
                            double magX = 0.0, magY = -0.065, magZ = SafeMath.Clamp(defaultRecZ + (arch.IsBullpup ? -0.07 : 0.04), 0.04, measuredMuzzleDist);
                            bool hasMagBone = false;
                            double aboveBoreKg = 0.0, belowBoreKg = 0.0, offAxisKg = 0.0;

                            for (int i = 0; i < allMods.Count; i++)
                            {
                                Mod m = allMods[i];
                                if (m?.Template == null)
                                    continue;
                                double modWt = SafeMath.FiniteClamp(m.Template.Weight, 0.0, 12.0, 0.0);
                                if (modWt <= 0.001)
                                    continue;

                                if (!TryFindModBone(ccv, m, weapon, isCompareClone, out Transform? modBone, out _)
                                    || modBone == null)
                                {
                                    continue;
                                }

                                bool usedMeshCenter = TryGetModOwnMeshCenterRigid(modBone, weaponTf, out Vector3 modPos);
                                if (!usedMeshCenter && !TryGetRigidTransformRelativeTo(modBone, weaponTf, out modPos, out _))
                                    continue;

                                double mx = SafeMath.Clamp(Vector3.Dot(modPos - fireportRigidPos, rightLocal), -0.30, 0.30);
                                double my = SafeMath.Clamp(Vector3.Dot(modPos - fireportRigidPos, upLocal), -0.30, 0.45);
                                double mz = SafeMath.Clamp(Vector3.Dot(modPos, fwdLocal) - pivotFwd, 0.02, measuredMuzzleDist + 0.15);

                                // Fallback socket-offset heuristics ONLY when a mod has no direct LOD0 mesh bounds
                                if (!usedMeshCenter)
                                {
                                    if (m is Barrel || ReferenceEquals(m, pseudoBarrelMod))
                                    {
                                        mx = 0.0;
                                        my = 0.0;
                                        mz = SafeMath.Clamp(mz + 0.45 * barrelLenEstM, 0.08, measuredMuzzleDist);
                                    }
                                    else if (m is Stock && !isFolded)
                                    {
                                        mz = Math.Max(0.05, mz - 0.11);
                                    }
                                    else if (m is Handguard)
                                    {
                                        mz = SafeMath.Clamp(mz + 0.09, 0.10, measuredMuzzleDist);
                                    }
                                    else if (m is Silencer)
                                    {
                                        mz = SafeMath.Clamp(mz + 0.07, 0.12, measuredMuzzleDist + 0.12);
                                    }
                                    else if (m is Magazine)
                                    {
                                        my = SafeMath.Clamp(my - 0.055, -0.30, 0.15);
                                    }
                                    else if (m is SightMod)
                                    {
                                        my = SafeMath.Clamp(my + 0.020, -0.10, 0.45);
                                    }
                                    else if (m is Bipod)
                                    {
                                        my = SafeMath.Clamp(my - 0.025, -0.25, 0.15);
                                    }
                                }

                                if (m is Magazine)
                                {
                                    magX = mx;
                                    magY = my;
                                    magZ = mz;
                                    hasMagBone = true;
                                }

                                measuredCount++;
                                fixedModMass += modWt;
                                sumMx += modWt * mx;
                                sumMy += modWt * my;
                                sumMz += modWt * mz;
                                sumMxx += modWt * (mx * mx);
                                sumMyy += modWt * (my * my);
                                sumMzz += modWt * (mz * mz);

                                if (my > 0.025) aboveBoreKg += modWt;
                                else if (my < -0.025) belowBoreKg += modWt;

                                bool isSideRailGear = m is TacticalCombo || m is Flashlight || (m is Mount && IsMountedOnFrontRail(m, weapon));
                                if (isSideRailGear && Math.Abs(mx) > 0.028)
                                    offAxisKg += modWt;
                            }

                            if (!hasMagBone)
                            {
                                magY = unstockedPistol ? -0.055 : -0.075;
                            }

                            if (measuredCount > 0 && fixedModMass > 0.01)
                            {
                                mods.Mass3D = new MassDistribution3D(
                                    measuredModCount: measuredCount,
                                    fixedModMassKg: fixedModMass,
                                    sumMx: sumMx,
                                    sumMy: sumMy,
                                    sumMz: sumMz,
                                    sumMxx: sumMxx,
                                    sumMyy: sumMyy,
                                    sumMzz: sumMzz,
                                    magX: magX,
                                    magY: magY,
                                    magZ: magZ,
                                    receiverZ: defaultRecZ,
                                    aboveBoreMassKg: aboveBoreKg,
                                    belowBoreMassKg: belowBoreKg,
                                    offAxisMassKg: offAxisKg);
                            }
                        }

                        rigidGeoDetail = $"{originTag} | grip={gripGeoInfo} | stock={stockGeoInfo}";
                    }
                    else
                    {
                        rigidGeoDetail = $"Template fallback ({originTag}, dist={measuredMuzzleDist * 100:F1}cm out of [{minValidMuzzle * 100:F0}..{maxValidMuzzle * 100:F0}]cm)";
                    }
                }
                else
                {
                    rigidGeoDetail = $"Template fallback (no CCV mod bone under weaponTf, mods={allMods.Count})";
                }
            }
        }
        catch
        {
            geoSource = "Template(Fallback)";
        }

        // 6. Live magazine / chamber ammo weight (sums exact mixed-mag cartridge weights with zero LINQ; TotalWeaponWeightKg includes it!)
        try
        {
            Magazine? mag = weapon.GetCurrentMagazine();
            if (mag != null)
            {
                double liveAmmoKg = ComputeLoadedMagAmmoWeightKg(mag, ammo.CartridgeWeightKg);
                mods.AmmoMassKg = SafeMath.Clamp(liveAmmoKg, 0.0, 5.0);
            }
            else
            {
                // Break-action shotguns (MP-43 / Obrez) & magless/unloaded weapons: sum loaded chambers (0 when empty!)
                double chamberKg = 0.0;
                Slot[]? chambers = weapon.Chambers;
                if (chambers != null)
                {
                    for (int i = 0; i < chambers.Length; i++)
                    {
                        Item? round = chambers[i]?.ContainedItem;
                        if (round != null)
                            chamberKg += SafeMath.FiniteClamp(round.TotalWeight, 0.0, 0.5, ammo.CartridgeWeightKg);
                    }
                }
                mods.AmmoMassKg = SafeMath.Clamp(chamberKg, 0.0, 5.0);
            }
        }
        catch
        {
            mods.AmmoMassKg = 0.0;
        }

        if (foregripMod?.Template != null)
        {
            string poseSrc = foregripPose.IsMeasured3D ? "3D" : "Prior";
            fgDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(foregripMod.Template)} ({mods.ForegripStyle}/{poseSrc} b={foregripPose.AngledBias:+0.00;-0.00} c={foregripPose.Cant45Score:0.0} e={foregripPose.EnclosedScore:0.0}, rec={foregripMod.Template.Recoil:0.#}% ergo={foregripMod.Template.Ergonomics:+0;-0;0})";
            gripHgGbDetail = $"FG={fgDetail} | HG={hgDetail} | GB={gbDetail} | PG={pgDetail} | RCV={rcvDetail}{accDetail}";
        }

        string stockItemName = !hasEffectiveStock
            ? (isFolded ? "Folded" : (arch.IsPistol ? "No Stock (Handgun)" : "No Stock"))
            : (stockSubtreeMods.Count > 0 ? stockNames : "Integral Stock");
        string foregripItemName = foregripMod?.Template != null
            ? WeaponArchetypeDatabase.GetLocalizedName(foregripMod.Template)
            : "None";

        var diag = new SynthesisDiagnostics(
            weaponTemplateId: wt?._id.ToString() ?? string.Empty,
            weaponClass: wt?.weapClass ?? string.Empty,
            muzzleLabel: muzzleLabel,
            stockLabel: stockLabel,
            geometrySource: geoSource,
            usedWcStock: usedWcStock,
            usedWcGrip: usedWcGrip,
            muzzleItemName: muzzleItemName,
            stockItemName: stockItemName,
            foregripItemName: foregripItemName,
            hasMountedForegrip: foregripMod != null,
            hasFiringHandAnchor: diagHasFiringHand,
            firingHandLocal: diagFiringHandLocal,
            hasAdjustableGasBlock: hasAdjGasBlock,
            muzzleWeightGrams: (int)Math.Round(totalMuzzleTreeWeight * 1000.0),
            barrelDetail: barrelDetail,
            muzzleDetail: muzzleDetail,
            stockDetail: stockDetail,
            foregripHandguardGasDetail: gripHgGbDetail,
            rigidGeoDetail: rigidGeoDetail);
        return (arch, ammo, mods, diag);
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
            try
            {
                FoldableComponent? fold = weapon.GetItemComponent<FoldableComponent>();
                isFolded = fold != null && fold.Folded;
            }
            catch { }

            PistolGrip? pgMod = null;
            Foregrip? fgMod = null;
            for (int i = 0; i < allMods.Count; i++)
            {
                if (pgMod == null && allMods[i] is PistolGrip pg) pgMod = pg;
                else if (fgMod == null && allMods[i] is Foregrip fg) fgMod = fg;
            }

            bool GetRigidPos(Transform tf, out Vector3 loc)
            {
                if (TryGetRigidTransformRelativeTo(tf, weaponTf, out loc, out _))
                    return true;
                loc = weaponTf.InverseTransformPoint(tf.position);
                return true;
            }

            bool hasFiringHand = false;
            Vector3 firingHandLocal = Vector3.zero;
            if (pgMod != null && TryFindModBone(ccv, pgMod, weapon, false, out Transform? pgBone, out _) && pgBone != null)
            {
                hasFiringHand = GetRigidPos(pgBone, out firingHandLocal);
            }
            else if (TryFindEmptySlotBone(ccv, "mod_pistol_grip", out Transform? emptyPg) && emptyPg != null)
            {
                hasFiringHand = GetRigidPos(emptyPg, out firingHandLocal);
            }
            else if (GripPoseAnalyzer.TryFindWeaponTriggerBone(weaponTf, fpLocal, rightLocal, fwdLocal, out _, out Vector3 trigPos))
            {
                firingHandLocal = trigPos - fwdLocal * 0.020f;
                hasFiringHand = true;
            }
            else if (GripPoseAnalyzer.TryFindDeepestHandPose(weaponTf, GripPose.EHand.Right, null, out Transform? rPose) && rPose != null)
            {
                hasFiringHand = GetRigidPos(rPose, out firingHandLocal);
            }
            else if (GripPoseAnalyzer.TryFindWeaponRightHandMarker(weaponTf, fpLocal, rightLocal, fwdLocal, out _, out Vector3 rMarkerPos))
            {
                firingHandLocal = rMarkerPos + fwdLocal * 0.135f;
                hasFiringHand = true;
            }

            bool hasSupportHand = false;
            Vector3 supportHandLocal = Vector3.zero;
            string supportTag = "bare";
            if (fgMod != null && TryFindModBone(ccv, fgMod, weapon, false, out Transform? fgBone, out _) && fgBone != null)
            {
                hasSupportHand = GetRigidPos(fgBone, out supportHandLocal);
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
            float recZ = hasFiringHand
                ? Mathf.Clamp(Vector3.Dot(firingHandLocal - pivotBoreLocal, fwdLocal) + (arch.IsBullpup ? -0.02f : 0.06f), 0.08f, (float)snapshot.MuzzleDistM * 0.78f)
                : (float)SafeMath.Clamp(snapshot.ComZMeters * 0.75, 0.12, snapshot.MuzzleDistM * 0.70);
            float travelM = (float)SafeMath.FiniteClamp(arch.BcgTravelM, 0.04, 0.16, 0.095);
            float bcgH = (float)SafeMath.FiniteClamp(arch.BcgHeightOffsetM, -0.03, 0.04, 0.005);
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

                bool usedMesh = TryGetModOwnMeshCenterRigid(bone, weaponTf, out Vector3 loc);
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
                else if (m is SightMod)
                {
                    if (!usedMesh) loc += upLocal * 0.020f;
                    cat = RigPartCategory.AboveBore;
                }
                else if (m is Bipod)
                {
                    if (!usedMesh) loc -= upLocal * 0.025f;
                    cat = RigPartCategory.BelowBoreKeel;
                }
                else if (m is TacticalCombo || m is Flashlight || (m is Mount && IsMountedOnFrontRail(m, weapon)))
                {
                    cat = Math.Abs(relX) > 0.025f ? RigPartCategory.SideRail : (relY > 0.025f ? RigPartCategory.AboveBore : RigPartCategory.BelowBoreKeel);
                }
                else
                {
                    cat = relY > 0.028f
                        ? RigPartCategory.AboveBore
                        : (relY < -0.028f ? RigPartCategory.BelowBoreKeel : RigPartCategory.CoreStock);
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
    }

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
    /// Measures the rearmost stock buttpad face along <paramref name="fwdLocal"/> and its vertical center drop
    /// below the <paramref name="fireportRigidPos"/> bore axis using GPU-safe <c>MeshFilter.sharedMesh.bounds</c>
    /// on active LOD0 stock subtree meshes. Gives true 3D Length of Pull (short PDW vs carbine vs PRS Gen3 vs
    /// wood shotgun stock) and automatically tracks live WeaponCustomizer stock slides.
    /// </summary>
    private static bool TryMeasureStockButtpad3D(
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

        double bestMinFwd = double.PositiveInfinity;
        double rearModMinY = 0.0;
        double rearModMaxY = 0.0;
        bool foundAny = false;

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

            double modMinFwd = double.PositiveInfinity;
            double modMinY = double.PositiveInfinity;
            double modMaxY = double.NegativeInfinity;
            bool modHasMesh = false;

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
                            if (fwd < modMinFwd) modMinFwd = fwd;
                            if (yRel < modMinY) modMinY = yRel;
                            if (yRel > modMaxY) modMaxY = yRel;
                            modHasMesh = true;
                        }
                    }
                }
            }

            if (modHasMesh && modMinFwd < bestMinFwd)
            {
                bestMinFwd = modMinFwd;
                rearModMinY = modMinY;
                rearModMaxY = modMaxY;
                foundAny = true;
            }
        }

        if (!foundAny)
            return false;

        buttpadRearFwd = bestMinFwd;
        buttpadDropBelowBore = -0.5 * (rearModMinY + rearModMaxY);
        return true;
    }

    /// <summary>
    /// Computes the volume-weighted 3D center of a mod's OWN active LOD0 meshes (stopping at nested
    /// <c>mod_*</c> child sockets so sub-attachments don't pull the parent's centroid) in rigid
    /// <paramref name="weaponTf"/> local meter coordinates.
    /// </summary>
    private static bool TryGetModOwnMeshCenterRigid(Transform modBone, Transform weaponTf, out Vector3 rigidCenter)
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

    private static bool TryGetAnyAncestorWcDelta(Transform startBone, Transform stopAncestor, out Vector3 totalDelta)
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

    private static double ComputeLoadedMagAmmoWeightKg(Magazine mag, double fallbackRoundKg)
    {
        double sumKg = 0.0;
        if (mag is CylinderMagazine cyl && cyl.Camoras != null)
        {
            for (int i = 0; i < cyl.Camoras.Length; i++)
            {
                Item? round = cyl.Camoras[i]?.ContainedItem;
                if (round != null)
                    sumKg += SafeMath.FiniteClamp(round.TotalWeight, 0.0, 0.5, fallbackRoundKg);
            }
            if (sumKg > 0.0)
                return sumKg;
        }

        var items = mag.Cartridges?._items;
        if (items != null && items.Count > 0)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Item stack = items[i];
                if (stack?.Template != null)
                {
                    double perRound = SafeMath.FiniteClamp(stack.Template.Weight, 0.001, 0.400, fallbackRoundKg);
                    sumKg += perRound * Math.Max(0, stack.StackObjectsCount);
                }
            }
            return sumKg;
        }

        return mag.Count * fallbackRoundKg;
    }

    internal static string GetCanonicalSearchText(ItemTemplate? tpl)
    {
        if (tpl == null)
            return string.Empty;
        string shortLoc = WeaponArchetypeDatabase.GetLocalizedName(tpl);
        string fullLoc = WeaponArchetypeDatabase.GetFullLocalizedName(tpl);
        return ((tpl._name ?? "") + " " + shortLoc + " " + fullLoc).ToLowerInvariant();
    }

    private static int ComputeParentDepth(Item item, Weapon rootWeapon)
    {
        int depth = 0;
        Item? cur = item;
        while (depth < 16 && cur != null && !ReferenceEquals(cur, rootWeapon))
        {
            ItemAddress? addr = cur.CurrentAddress;
            if (addr == null)
                break;
            Item? parent = addr.Container?.ParentItem;
            if (parent == null)
                break;
            cur = parent;
            depth++;
        }
        return depth;
    }

    private static int GetMuzzleDevicePriority(MuzzleMod mm)
    {
        if (mm.Template is MuzzleModTemplate mmt)
        {
            string mTplId = mmt._id.ToString();
            if (PartRuleRegistry.Current.TryGetPartOverride(mTplId, out PartOverrideEntry ovr) && ovr.MuzzleType.HasValue)
            {
                return ovr.MuzzleType.Value switch
                {
                    MuzzleType.Suppressor or MuzzleType.FlowSuppressor => 4,
                    MuzzleType.BlastDiffuser => 3,
                    MuzzleType.MuzzleBrake or MuzzleType.Compensator => 2,
                    MuzzleType.FlashHider => 1,
                    _ => 0,
                };
            }

            string search = GetCanonicalSearchText(mmt);
            bool isSilModType = mmt.muzzleModType == EMuzzleType.silencer || mmt.muzzleModType == EMuzzleType.pms;
            bool falseSilBrake = PartClassificationRules.IsFalseSilencerMuzzleBrake(mm is Silencer, isSilModType, search, mmt.Loudness);
            if (!falseSilBrake && (mm is Silencer || isSilModType))
                return 4;

            bool isBrakeOrComp = falseSilBrake || mmt.muzzleModType == EMuzzleType.brake || mmt.muzzleModType == EMuzzleType.conpensator;
            if (PartClassificationRules.IsThreadProtectorOrAdapter(search, mmt.Recoil, isBrakeOrComp, HasChildMuzzleSlot(mm.Slots)))
                return 0;

            if (PartClassificationRules.IsBlastDiffuserShroud(search))
                return 3;

            return isBrakeOrComp ? 2 : 1;
        }
        return mm is Silencer ? 4 : 0;
    }

    internal static bool HasChildMuzzleSlot(Slot[]? slots)
    {
        if (slots == null) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            string sid = slots[i]?.ID ?? string.Empty;
            if (sid.IndexOf("muzzle", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    private static bool IsButtstockChildSlotName(string? sid)
    {
        if (string.IsNullOrEmpty(sid)) return false;
        return sid!.Equals("mod_stock", StringComparison.OrdinalIgnoreCase)
            || sid.Equals("mod_stock_000", StringComparison.OrdinalIgnoreCase)
            || sid.Equals("mod_stock_001", StringComparison.OrdinalIgnoreCase)
            || sid.Equals("mod_stock_axis", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Pure slot-topology sensor: checks if a Stock has an empty child `mod_stock*` slot whose EFT
    /// ItemFilter accepts real shoulder buttstocks (HasShoulderContact=true &amp;&amp; Weight &gt;= 0.14 kg).
    /// Separates 100% of buffer tubes, stock adapters, and stripped chassis from complete buttstocks
    /// that only carry an optional rubber buttpad or cheek rest slot - with zero string matching!
    /// </summary>
    internal static bool RequiresPopulatedChildButtstockSlotForItem(Stock st)
    {
        ModTemplate? tpl = st.Template;
        if (tpl == null) return false;
        Slot[]? slots = st.Slots;
        if (slots == null || slots.Length == 0) return false;

        ItemFactory? factory = Singleton<ItemFactory>.Instantiated ? Singleton<ItemFactory>.Instance : null;
        var templates = factory?.ItemTemplates;
        bool inspectedAnyFilter = false;

        for (int i = 0; i < slots.Length; i++)
        {
            Slot? slot = slots[i];
            if (slot == null || !IsButtstockChildSlotName(slot.ID))
                continue;

            if (templates != null && slot.Filters != null)
            {
                for (int f = 0; f < slot.Filters.Length; f++)
                {
                    MongoID[]? filter = slot.Filters[f]?.Filter;
                    if (filter == null) continue;
                    for (int k = 0; k < filter.Length; k++)
                    {
                        if (!templates.TryGetValue(filter[k], out ItemTemplate? childTpl) || childTpl == null)
                            continue;
                        inspectedAnyFilter = true;
                        if (childTpl is ModTemplate cmt
                            && cmt.HasShoulderContact
                            && cmt.Weight >= 0.14f
                            && !PartClassificationRules.IsNonButtstockAccessoryOrGrip(GetCanonicalSearchText(cmt), cmt._id.ToString()))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        if (inspectedAnyFilter)
            return false;

        // Fallback only if ItemFactory templates were unavailable
        return PartClassificationRules.RequiresPopulatedChildButtstockSlot(GetCanonicalSearchText(tpl), tpl.Recoil);
    }

    internal static bool IsRealShoulderButtstock(Stock st)
    {
        ModTemplate? tpl = st.Template;
        if (tpl == null)
            return false;

        string tplId = tpl._id.ToString();
        if (PartRuleRegistry.Current.TryGetPartOverride(tplId, out PartOverrideEntry ovr) && ovr.IsRealButtstock.HasValue)
            return ovr.IsRealButtstock.Value;

        if (!tpl.HasShoulderContact)
            return false;

        string search = GetCanonicalSearchText(tpl);
        if (PartClassificationRules.IsNonButtstockAccessoryOrGrip(search, tplId))
            return false;

        if (HasEmptyButtstockChildSlot(st.Slots) && RequiresPopulatedChildButtstockSlotForItem(st))
            return false;

        return true;
    }

    private static bool IsMountedAsButtpadOnRealButtstock(Mod m, string pieceSearch)
    {
        if (m.CurrentAddress?.Container is not Slot parentSlot)
            return false;
        if (!IsButtstockChildSlotName(parentSlot.ID))
            return false;
        if (parentSlot.ParentItem is not Stock parentSt)
            return false;
        if (PartClassificationRules.IsCheekRestOrPouch(pieceSearch))
            return false;
        // If parent Stock is already a complete shoulder buttstock (not an adapter/tube/chassis),
        // any non-cheek-rest child attached in its mod_stock* slot is a rubber buttpad / shoulder pad!
        return !RequiresPopulatedChildButtstockSlotForItem(parentSt) && IsRealShoulderButtstock(parentSt);
    }

    internal static bool HasEmptyButtstockChildSlot(Slot[]? slots)
    {
        if (slots == null)
            return false;
        for (int i = 0; i < slots.Length; i++)
        {
            Slot? slot = slots[i];
            if (slot != null && IsButtstockChildSlotName(slot.ID) && slot.ContainedItem == null)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Verifies a Stock-typed mod actually sits inside a `mod_stock*` slot (or under another Stock in one),
    /// preventing Stock-parented accessories in `mod_tactical*` (e.g. Tavor X95 recoil pad, Henry ammo holder)
    /// from stripping an integral rifle stock.
    /// </summary>
    private static bool IsInsideStockSlotOrSubtree(Item item, Weapon rootWeapon)
    {
        Item? cur = item;
        int guard = 0;
        while (guard < 8 && cur != null && !ReferenceEquals(cur, rootWeapon))
        {
            ItemAddress? addr = cur.CurrentAddress;
            if (addr?.Container is Slot slot)
            {
                string sid = slot.ID ?? string.Empty;
                if (sid.IndexOf("stock", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (sid.IndexOf("tactical", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }
            cur = addr?.Container?.ParentItem;
            guard++;
        }
        // Safe fallback if a modded receiver uses a custom slot name for its main stock
        return true;
    }

    internal static bool HasHandguardComboSlots(Slot[]? slots)
    {
        if (slots == null) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            string id = slots[i]?.ID ?? string.Empty;
            if (id.IndexOf("foregrip", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("mount", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("tactical", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("scope", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("handguard", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsDirectChildOfType<T>(Item item, Weapon rootWeapon) where T : Item
    {
        if (ReferenceEquals(item, rootWeapon))
            return false;
        ItemAddress? addr = item.CurrentAddress;
        return addr?.Container?.ParentItem is T;
    }

    private static bool IsButtpadOrStockAccessory(Mod m)
    {
        if (m.Template == null)
            return false;
        if (m.Template.HasShoulderContact)
            return true;
        string slotId = (m.CurrentAddress?.Container as Slot)?.ID ?? string.Empty;
        string name = GetCanonicalSearchText(m.Template);
        return slotId.IndexOf("stock", StringComparison.OrdinalIgnoreCase) >= 0
            || slotId.IndexOf("pad", StringComparison.OrdinalIgnoreCase) >= 0
            || name.Contains("butt") || name.Contains("pad") || name.Contains("rubber")
            || name.Contains("тыл") || name.Contains("затыл");
    }

    private static bool IsChassisStock(Stock st)
    {
        try
        {
            Slot[]? slots = st.Slots;
            if (slots == null) return false;
            for (int i = 0; i < slots.Length; i++)
            {
                string id = slots[i]?.ID ?? string.Empty;
                if (id.IndexOf("barrel", StringComparison.OrdinalIgnoreCase) >= 0
                    || id.IndexOf("handguard", StringComparison.OrdinalIgnoreCase) >= 0
                    || id.IndexOf("pistol_grip", StringComparison.OrdinalIgnoreCase) >= 0
                    || id.IndexOf("pistolgrip", StringComparison.OrdinalIgnoreCase) >= 0
                    || id.IndexOf("bipod", StringComparison.OrdinalIgnoreCase) >= 0
                    || id.IndexOf("foregrip", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
        }
        catch { }
        return false;
    }

    private static bool IsCombinedPistolGripStock(Stock st, string pieceSearch)
    {
        if (st.Template == null)
            return false;
        if (pieceSearch.Contains("cqr") || pieceSearch.Contains("urbino")
            || pieceSearch.Contains("thumbhole") || pieceSearch.Contains("pistol grip")
            || pieceSearch.Contains("пистолетн"))
            return true;
        return false;
    }

    private static bool IsMountedOnFrontRail(Item item, Weapon rootWeapon)
    {
        Item? cur = item;
        int guard = 0;
        while (guard < 8 && cur != null && !ReferenceEquals(cur, rootWeapon))
        {
            ItemAddress? addr = cur.CurrentAddress;
            Item? parent = addr?.Container?.ParentItem;
            if (parent is Handguard || parent is Gasblock || parent is Barrel)
                return true;
            if (parent is Receiver)
                return false;
            cur = parent;
            guard++;
        }
        return false;
    }

    private static bool TryFindEmptySlotBone(ContainerCollectionView ccv, string slotId, out Transform? bone)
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

    private static bool HasSlotMatching(Weapon weapon, string slotSubstr)
    {
        try
        {
            foreach (Slot slot in weapon.AllSlots)
            {
                if (slot?.ID != null && slot.ID.IndexOf(slotSubstr, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
        }
        catch { }
        return false;
    }

    private static bool TryFindModBone(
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
            // Direct dictionary lookup avoids ContainerCollectionView.GetViewForSlot() Debug.Log spam & LINQ allocs!
            if (mod.CurrentAddress?.Container is Slot parentSlot && ccv.ContainerBones != null)
            {
                if (ccv.ContainerBones.TryGetValue(parentSlot, out ContainerCollectionView.SlotView? sv)
                    && sv != null && sv.Bone != null)
                {
                    bone = sv.Bone;
                    matchedSameItem = true;
                    return true;
                }

                // Compare-clone path match:
                // 1) Prefer exact TemplateId match at identical slot path (same item -> WC delta + GripPose valid).
                // 2) For foregrip/pistol_grip/stock sockets, ALSO accept the live slot bone even when hovering
                //    a different item or into an empty slot so 3D reach never jumps to template fallback!
                if (allowSlotPathMatch && !string.IsNullOrEmpty(parentSlot.ID))
                {
                    string targetPath = BuildSlotPath(parentSlot, rootWeapon);
                    bool allowSocketFallback = parentSlot.ID.IndexOf("foregrip", StringComparison.OrdinalIgnoreCase) >= 0
                        || parentSlot.ID.IndexOf("pistol_grip", StringComparison.OrdinalIgnoreCase) >= 0
                        || parentSlot.ID.IndexOf("stock", StringComparison.OrdinalIgnoreCase) >= 0;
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
                            if (allowSocketFallback && socketFallback == null)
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

    private static string BuildSlotPath(Slot slot, Weapon? stopWeapon)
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
