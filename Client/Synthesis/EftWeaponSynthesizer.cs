using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.Animations;
using EFT.AssetsManager;
using EFT.InventoryLogic;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Walks a live EFT Weapon's attachment tree and 3D skeleton (including WeaponCustomizer bone
/// transforms) to build safe, slot-aware Core physics inputs. Every branch falls back cleanly
/// on missing/modded items (safety > correctness).
/// </summary>
internal static partial class EftWeaponSynthesizer
{
    private static PartRuleSet? _buttstockSlotCacheRules;
    private static readonly Dictionary<string, bool> RequiresButtstockSlotCache = new(StringComparer.OrdinalIgnoreCase);

    public sealed class PreviewRigContext
    {
        public readonly Weapon OwnerWeapon;
        public readonly Transform WeaponRoot;
        public readonly Transform Fireport;
        public readonly ContainerCollectionView Ccv;
        public readonly AssetPoolObject? PoolObject;
        public double BaseBarrelLengthIn;
        public bool HasBaseStockGeometry;
        public double BaseLopM;
        public double BaseButtpadDropM;
        public StockType BaseStockType;

        public PreviewRigContext(
            Weapon ownerWeapon,
            Transform weaponRoot,
            Transform fireport,
            ContainerCollectionView ccv,
            AssetPoolObject? poolObject = null)
        {
            OwnerWeapon = ownerWeapon;
            WeaponRoot = weaponRoot;
            Fireport = fireport;
            Ccv = ccv;
            PoolObject = poolObject;
        }

        public bool IsValid => WeaponRoot != null
            && WeaponRoot.gameObject.activeInHierarchy
            && Fireport != null
            && Ccv != null
            && (PoolObject == null || (!PoolObject.IsInPool && ReferenceEquals(PoolObject.ContainerCollectionView, Ccv)));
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
            TemplateName = template._name ?? string.Empty,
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
                && ModPartClassifier.ClassifyMuzzle(silBar, silBarTpl).IsSilencerParentedBarrel)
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
            double minB = arch.IsPistol ? 1.8 : 4.0;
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
        ModPartClassifier.MuzzleClassification outermostMuzzleClass = default;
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

                ModPartClassifier.MuzzleClassification mc = default;
                int prio;
                if (mm.Template is MuzzleModTemplate mmTpl)
                {
                    mc = ModPartClassifier.ClassifyMuzzle(mm, mmTpl);
                    if (mc.IsSilencerParentedBarrel)
                        continue;
                    prio = GetMuzzleTypePriority(mc.MuzzleType);
                }
                else
                {
                    prio = mm is Silencer ? 4 : 0;
                }

                muzzleModCount++;
                totalMuzzleTreeWeight += SafeMath.FiniteClamp(mm.Template?.Weight ?? 0.05, 0.0, 2.0, 0.05);
                int depth = ComputeParentDepth(mm, weapon);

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
                    outermostMuzzleClass = mc;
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
                HasChildMuzzleSlot(barrelMod.Slots),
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
            ModPartClassifier.MuzzleClassification mc = outermostMuzzleClass;
            bool hasSealedInner = muzzleModCount > 1 && mc.IsTrueSilencer;
            mods.MuzzleSealedAdapterPresent = hasSealedInner;
            mods.MuzzleRecoilPct = SafeMath.FiniteClamp(mmt.Recoil, -35.0, 15.0, 0.0);
            string mName = WeaponArchetypeDatabase.GetLocalizedName(mmt);
            muzzleItemName = mName;
            string innerName = innerAdapterMuzzle?.Template != null ? $" over [{WeaponArchetypeDatabase.GetLocalizedName(innerAdapterMuzzle.Template)}]" : "";

            mods.MuzzleType = mc.MuzzleType;
            if (mc.IsTrueSilencer)
            {
                mods.MuzzleBackpressure = mc.EstimatedBackpressure;
                muzzleLabel = (mc.IsFlowSuppressor ? "FlowCan" : "Suppressor") + (hasSealedInner ? " (sealed QD)" : "");
            }
            else
            {
                muzzleLabel = mods.MuzzleType switch
                {
                    MuzzleType.BlastDiffuser => "BlastDiffuser",
                    MuzzleType.MuzzleBrake => "MuzzleBrake",
                    MuzzleType.Compensator => "Compensator",
                    MuzzleType.Bare => "Bare",
                    _ => "FlashHider",
                };
            }

            muzzleDetail = $"{mName}{innerName} (type={mmt.muzzleModType} loud={mmt.Loudness} rec={mmt.Recoil:0.#}% wt={totalMuzzleTreeWeight:F2}kg burn={mc.DurabilityBurn:F2} heat={mc.HeatFactor:F2})";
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
        else if (arch.IntegralMuzzleType != MuzzleType.Bare)
        {
            mods.MuzzleType = arch.IntegralMuzzleType;
            mods.MuzzleRecoilPct = SafeMath.FiniteClamp(arch.IntegralMuzzleRecoilPct, -35.0, 0.0, -8.0);
            muzzleLabel = arch.IntegralMuzzleType == MuzzleType.MuzzleBrake ? "IntegralBrake" : "IntegralComp";
            muzzleItemName = arch.IntegralMuzzleType == MuzzleType.MuzzleBrake ? "Integral Muzzle Brake" : "Integral Compensator";
            muzzleDetail = $"{muzzleItemName} (rec={mods.MuzzleRecoilPct:0.#}%)";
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
        List<Mod>? buttpadMods = null;

        foreach (Mod m in allMods)
        {
            bool isStockInStockSlot = m is Stock && IsInsideStockSlotOrSubtree(m, weapon);
            bool isThumbholeGripStock = m is PistolGrip pgStock
                && pgStock.Template != null
                && PartClassificationRules.IsPistolGripThumbholeStock(
                    pgStock.Template.HasShoulderContact,
                    GetCanonicalSearchText(pgStock.Template),
                    HasEmptyButtstockChildSlot(pgStock.Slots),
                    SafeMath.FiniteClamp(pgStock.Template.Recoil, -50.0, 20.0, 0.0));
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
            // Rubber buttpad sensor: JSON override / token rule OR pure slot topology (child mod_stock* mounted on a real buttstock or integral-stock receiver, excluding cheek rests)
            bool isTopologyButtpad = IsMountedAsButtpadOnRealButtstock(m, pieceSearch, arch.HasIntegralStock);
            bool isRubberPad = isStockButtpad || isTopologyButtpad || PartClassificationRules.IsRubberButtpad(pieceSearch, pieceTplId);
            if (isRubberPad)
            {
                hasButtpad = true;
                buttpadRecoilSum += SafeMath.Clamp(pieceRec, -15.0, 5.0);
                (buttpadMods ??= new List<Mod>(2)).Add(m);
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
                if (combinedPistolGripStock == null && PartClassificationRules.IsCombinedPistolGripStock(pieceSearch))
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
            // where BSG put -17% recoil on the barrel and only -4% on the chassis), mandatory rigid bullpup
            // stock bodies (e.g. FN P90/PS90 stock at -6% recoil), and 0%-recoil OEM factory buttstocks (e.g.
            // M60E4/M60E6, where BSG placed recoil tuning on the receiver) should never couple worse than a
            // standard rifle stock (~-20% equivalent -> ~88-89% lock).
            bool applyOemFullStockFloor =
                (hasFullChassisStock && stockRecoilSum > -16.0)
                || (arch.IsBullpup && hasRealButtstock && !realButtIsWire && stockRecoilSum > -16.0)
                || (hasRealButtstock && !arch.IsPistol && Math.Abs(stockRecoilSum) < 0.05);
            double effStockRecoilSum = applyOemFullStockFloor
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
        PistolGrip? pistolGripMod = SelectPrimaryPistolGrip(allMods);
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
                ModPartClassifier.ForegripClassification fc = ModPartClassifier.ClassifyForegrip(fg);
                if (fc.IsCarryHandle)
                    continue;
                foregripMod = fg;
                foregripRec += SafeMath.FiniteClamp(fg.Template?.Recoil ?? 0.0, -15.0, 10.0, 0.0);
                hasForegripPoseOverride = fc.HasExplicitOverride;
                foregripPose = fc.Pose;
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
                ModPartClassifier.GasblockClassification gc = ModPartClassifier.ClassifyGasblock(gb);
                if (gc.IsAdjustable)
                {
                    hasAdjGasBlock = true;
                    gasBlockRec += SafeMath.FiniteClamp(gb.Template?.Recoil ?? 0.0, -10.0, 5.0, 0.0);
                }
                else if (gc.HasHandguardComboSlots && gb.Template != null)
                {
                    handguardWt += SafeMath.FiniteClamp(gc.WeightKg - 0.10, 0.0, 2.0, 0.0);
                    handguardRec += SafeMath.FiniteClamp(gb.Template.Recoil, -10.0, 5.0, 0.0);
                }
                if (gb.Template != null)
                    gbDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(gb.Template)} (wt={gc.WeightKg:F2}kg rec={gb.Template.Recoil:0.#}% {(gc.IsAdjustable ? "ADJ" : (gc.HasHandguardComboSlots ? "HG-Combo" : "Fixed"))})";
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
            else if (m is Launcher)
            {
                // Underbarrel grenade launchers (GP-25/34, M203 ~1.36-1.40 kg) sit under the barrel/forend;
                // account for their forward mass in Template fallback without triggering rail-clutter penalties.
                handguardWt += SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 3.0, 0.0);
            }
            else if (m is SightMod && m is not IronSight)
            {
                opticWt += SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 3.0, 0.0);
            }
            else if (m is Mount mnt && !ReferenceEquals(mnt, pistolFrameCompMount) && !stockSubtreeMods.Contains(mnt))
            {
                double mntWt = SafeMath.FiniteClamp(mnt.Template?.Weight ?? 0.0, 0.0, 2.0, 0.0);
                switch (ClassifyMountRole(mnt, weapon))
                {
                    case MountRole.OpticMount:
                        opticWt += mntWt;
                        break;
                    case MountRole.FrontOrSideRail:
                        frontAccWt += mntWt;
                        if (mntWt >= 0.15)
                            frontAccCount++;
                        break;
                    case MountRole.HandguardOrFront:
                        handguardWt += mntWt;
                        break;
                    case MountRole.StockOrStructural:
                        break;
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

                bool hasPistolGripBone = TryResolveFiringHandAnchor(
                    ccv, pistolGripMod, weapon, isCompareClone,
                    weaponTf, fireportRigidPos, rightLocal, fwdLocal,
                    allowFallbackMarkers: false,
                    out Vector3 pistolGripRigidPos, out FiringHandAnchorSource firingSrc);
                if (hasPistolGripBone)
                {
                    hasLiveModBone = true;
                }
                else if (!hasLiveModBone && ccv != null)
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

                if (hasLiveModBone)
                {
                    if (!hasPistolGripBone)
                    {
                        hasPistolGripBone = TryResolveFiringHandAnchor(
                            ccv: null, pistolGripMod: null, weapon, isCompareClone,
                            weaponTf, fireportRigidPos, rightLocal, fwdLocal,
                            allowFallbackMarkers: true,
                            out pistolGripRigidPos, out firingSrc);
                    }

                    bool pistolGripFromTrigger = firingSrc == FiringHandAnchorSource.TriggerBone;
                    bool pistolGripFromRightPose = firingSrc == FiringHandAnchorSource.RightGripPose;
                    bool pistolGripFromRightMarker = firingSrc == FiringHandAnchorSource.RightIkMarker;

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
                                && TryGetLocalToAncestorMatrix(stockBone.parent, weaponTf, out Matrix4x4 parentToWeapon))
                            {
                                totalStockRigidDelta += parentToWeapon.MultiplyVector(localDeltaInParent);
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
                    bool hasMeasuredButtpadRearFwd = false;
                    double boneLopOffset = 0.0;
                    double measuredBaseLopM = 0.0;
                    double measuredButtpadDropM = 0.0;
                    double measuredButtpadRearFwd = 0.0;
                    if (hasPistolGripBone)
                    {
                        // Real 3D firing-hand palm drop below bore line (mod_pistol_grip screw sits ~3.2 cm above palm;
                        // GripPose and weapon_R_*_marker already sit at the palm center).
                        bool isPalmAnchor = pistolGripFromRightPose || pistolGripFromRightMarker;
                        double firingDrop = -Vector3.Dot(pistolGripRigidPos - fireportRigidPos, upLocal)
                            + (isPalmAnchor ? 0.0 : 0.032);
                        if (firingDrop >= 0.025 && firingDrop <= 0.15)
                            mods.MeasuredFiringHandDropM = firingDrop;

                        // Normalize all firing-hand anchor bones into the canonical mod_pistol_grip LOP plane
                        // expected by SupportArmBiomechanics: TryResolveFiringHandAnchor already shifted TriggerBone
                        // -2.0 cm rearward onto the mod_pistol_grip plane, while Right GripPose/IK palm anchors sit
                        // ~2.0 cm ahead of the rear grip screw.
                        boneLopOffset = isPalmAnchor ? 0.020 : 0.0;

                        bool allStockModsMatchedSameItem = stockSubtreeMods.Count > 0;
                        if (isCompareClone && stockSubtreeMods.Count > 0 && ccv != null)
                        {
                            for (int i = 0; i < stockSubtreeMods.Count; i++)
                            {
                                if (!TryFindModBone(ccv, stockSubtreeMods[i], weapon, true, out _, out bool same) || !same)
                                {
                                    allStockModsMatchedSameItem = false;
                                    break;
                                }
                            }
                        }

                        if (hasEffectiveStock && ccv != null && stockSubtreeMods.Count > 0 && allStockModsMatchedSameItem
                            && TryMeasureStockButtpad3D(
                                ccv, stockSubtreeMods, buttpadMods, weapon, isCompareClone, weaponTf,
                                fireportRigidPos, fwdLocal, upLocal,
                                out double buttpadRearFwd, out double buttpadDropBelowBore))
                        {
                            double pgFwd = Vector3.Dot(pistolGripRigidPos, fwdLocal);
                            double rawLopWithWc = (pgFwd - buttpadRearFwd) - boneLopOffset;
                            double rawLopBase = rawLopWithWc - wcStockAxialPre;
                            if (rawLopBase >= 0.15 && rawLopBase <= 0.50)
                            {
                                measuredBaseLopM = SafeMath.Clamp(rawLopBase, 0.16, 0.46);
                                measuredButtpadRearFwd = buttpadRearFwd;
                                mods.MeasuredLopM = measuredBaseLopM;
                                hasMeasuredLop3D = true;
                                hasMeasuredButtpadRearFwd = true;
                                double baseButtpadDrop = buttpadDropBelowBore + wcStockVertPre;
                                if (baseButtpadDrop >= 0.005 && baseButtpadDrop <= 0.14)
                                {
                                    measuredButtpadDropM = baseButtpadDrop;
                                    mods.MeasuredButtpadDropM = baseButtpadDrop;
                                }
                            }
                        }
                        else if (isCompareClone && hasEffectiveStock && previewRig!.HasBaseStockGeometry)
                        {
                            // Carry forward cached un-WC'd base stock geometry cleanly when hovering another real buttstock
                            // so single-piece stock swaps and child buttstock swaps never jump 6-10 cm to template LOP.
                            measuredBaseLopM = previewRig.BaseLopM;
                            mods.MeasuredLopM = measuredBaseLopM;
                            hasMeasuredLop3D = true;
                            if (previewRig.BaseButtpadDropM >= 0.005 && previewRig.BaseButtpadDropM <= 0.14
                                && mods.StockType == previewRig.BaseStockType)
                            {
                                measuredButtpadDropM = previewRig.BaseButtpadDropM;
                                mods.MeasuredButtpadDropM = measuredButtpadDropM;
                            }
                        }

                        // Exact physical distance from buttpad/shoulder (or radiocarpal wrist pivot on pistols, ~4.5 cm
                        // behind mod_pistol_grip) to Fireport: when 3D buttpad was measured, compute directly!
                        // Because RightGripPose/RightIkMarker sit +boneLopOffset (~2.0 cm) AHEAD of mod_pistol_grip,
                        // pgToMuzzle is shorter by boneLopOffset and shoulderBehindGrip must ADD boneLopOffset so
                        // pgToMuzzle + shoulderBehindGrip stays 100% invariant across anchor types.
                        double pgToMuzzle = Vector3.Dot(fireportRigidPos - pistolGripRigidPos, fwdLocal);
                        double defaultLop = arch.IsBullpup
                            ? SupportArmBiomechanics.DefaultBullpupLopM
                            : SupportArmBiomechanics.DefaultConventionalLopM;
                        double shoulderBehindGrip = unstockedPistol
                            ? (0.045 + boneLopOffset)
                            : (hasEffectiveStock
                                ? ((hasMeasuredLop3D ? measuredBaseLopM : defaultLop) + boneLopOffset)
                                : (0.10 + boneLopOffset));
                        measuredMuzzleDist = hasMeasuredButtpadRearFwd
                            ? ((fpDot - measuredButtpadRearFwd) - wcStockAxialPre)
                            : (pgToMuzzle + shoulderBehindGrip);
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
                            ? 0.065
                            : (hasEffectiveStock
                                ? (fpDot > 0.55 ? 0.00 : 0.20)
                                : (fpDot > 0.55 ? -0.20 : 0.10));
                        measuredMuzzleDist = fpDot + rearMargin;
                        originTag = $"fpDot={fpDot * 100:F1}cm{rearMargin * 100:+0;-0;+0}cm";
                    }

                    // Capture base measured muzzle distance BEFORE adding barrel hover delta so Mass3D pivotFwd stays
                    // anchored to the true receiver/stock shoulder origin and only muzzle children of the swapped barrel shift.
                    double baseMeasuredMuzzleDist = measuredMuzzleDist;
                    double barrelDeltaM = 0.0;
                    if (isCompareClone && previewRig!.BaseBarrelLengthIn > 0.5 && Math.Abs(estBarrelIn - previewRig.BaseBarrelLengthIn) > 0.2)
                    {
                        barrelDeltaM = (estBarrelIn - previewRig.BaseBarrelLengthIn) * 0.0254;
                        measuredMuzzleDist += barrelDeltaM;
                    }

                    double minValidMuzzle = unstockedPistol ? 0.12 : (hasEffectiveStock ? 0.30 : 0.20);
                    double maxValidMuzzle = unstockedPistol ? 0.55 : 1.85;

                    if (measuredMuzzleDist >= minValidMuzzle && measuredMuzzleDist <= maxValidMuzzle)
                    {
                        mods.MeasuredMuzzleDistM = measuredMuzzleDist;
                        geoSource = usingPreviewRig ? "3D-Preview" : "3D-Rigid";
                        string gripGeoInfo = "no-fg";
                        string stockGeoInfo = "std";

                        // Refine BarrelLengthIn from rigid 3D geometry only when an unnamed detachable barrel or
                        // unknown fallback weapon lacks an explicit length spec ("508mm", "14.5 inch", "750мм").
                        // Never overwrite curated integral-barrel archetypes (e.g. AN-94 16.0" whose fireport sits
                        // at the tip of its integral figure-8 brake, or AS VAL/VSS integral suppressors).
                        bool muzzleExtendsFireport = arch.IsIntegrallySuppressed
                            || mods.MuzzleType is MuzzleType.Suppressor or MuzzleType.FlowSuppressor;
                        bool canRefineIntegralGeomBarrel = barrelMod != null || arch.IsFallbackArchetype;
                        if (!hasParsedBarrelLen && !isCompareClone && !muzzleExtendsFireport && canRefineIntegralGeomBarrel)
                        {
                            if (hasPistolGripBone)
                            {
                                double pgToMuz = Vector3.Dot(fireportRigidPos - pistolGripRigidPos, fwdLocal) + boneLopOffset;
                                double chamberAheadOfGripM = arch.IsPistol
                                    ? 0.035
                                    : (arch.IsBullpup ? -0.10 : 0.14);
                                double geomBarrelIn = (pgToMuz - chamberAheadOfGripM) / 0.0254;
                                double minB = arch.IsPistol ? 2.0 : 4.0;
                                double maxB = arch.IsPistol ? 10.0 : 32.0;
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
                            previewRig.HasBaseStockGeometry = hasMeasuredLop3D;
                            previewRig.BaseLopM = hasMeasuredLop3D ? measuredBaseLopM : 0.0;
                            previewRig.BaseButtpadDropM = hasMeasuredLop3D ? measuredButtpadDropM : 0.0;
                            previewRig.BaseStockType = mods.StockType;
                        }

                        if (ccv != null)
                        {
                            // A. Live Foregrip rigid reach + 3D GripPose measurement!
                            //    When hovering a DIFFERENT foregrip (or onto an empty mod_foregrip slot), gripBone still
                            //    gives the exact 3D rail position so compare reach never snaps to template fallback!
                            //    When the foregrip is mounted on the live prefab (gripSameItem), anchor to its actual
                            //    Left GripPose palm center so mounted-foregrip, bare-handguard, and live-IK reach all
                            //    share the exact same palm coordinate frame (zero 2-4 cm rail-screw bias on swept grips).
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

                                Vector3 supportAnchorPos = (gripSameItem
                                    && GripPoseAnalyzer.TryGetLeftPalmCenterFromBone(gripBone, weaponTf, out Vector3 fgPalmPos))
                                    ? fgPalmPos
                                    : gripRigidPos;

                                double gripAheadM;
                                if (hasPistolGripBone)
                                {
                                    // Direct physical hand-to-hand distance along the barrel axis!
                                    gripAheadM = Vector3.Dot(supportAnchorPos - pistolGripRigidPos, fwdLocal);
                                }
                                else
                                {
                                    // Estimate firing-hand position ~28cm ahead of buttpad/root when pistol grip is integral
                                    gripAheadM = Vector3.Dot(supportAnchorPos, fwdLocal) - (fpDot > 0.55 ? 0.28 : 0.0);
                                }

                                if (gripAheadM >= 0.08 && gripAheadM <= 0.65)
                                {
                                    // Check WC delta on foregripBone only when it belongs to the same item; always include parent rail mounts!
                                    Transform? wcStart = gripSameItem ? gripBone : gripBone.parent;
                                    Vector3 gripWc = Vector3.zero;
                                    usedWcGrip = wcStart != null && TryGetAnyAncestorWcDelta(wcStart, weaponTf, out gripWc);
                                    double maxReach = Math.Max(0.14, Math.Min(usedWcGrip ? 0.54 : 0.48, measuredMuzzleDist - 0.06));
                                    double liveReachM = SafeMath.Clamp(gripAheadM, 0.08, maxReach);
                                    mods.HandguardReachM = liveReachM;
                                    mods.HasCustomForegripReach = usedWcGrip;
                                    mods.ForegripAxialDeltaM = usedWcGrip ? Vector3.Dot(gripWc, fwdLocal) : 0.0;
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
                                    TryFindOccupiedForegripBone(ccv, out excludeFgBone);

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
                                    out Transform? bareIkMarker, out bareLeftPos,
                                    allowAnimatedIkFallback: usingPreviewRig
                                        || firearmController == null
                                        || (!firearmController.IsInReloadOperation()
                                            && (firearmController.FirearmsAnimator == null || firearmController.FirearmsAnimator.IsIdling())))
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
                                    if (bareAheadM >= 0.06 && bareAheadM <= 0.58)
                                    {
                                        double maxReach = Math.Max(0.14, Math.Min(0.46, measuredMuzzleDist - 0.06));
                                        mods.HandguardReachM = SafeMath.Clamp(bareAheadM, 0.08, maxReach);
                                        gripGeoInfo = $"{bareTag}={bareAheadM * 100:F1}cm";
                                    }
                                }
                                else if (hasPistolGripBone)
                                {
                                    // Pre-latch compact bullpup/SMG fallback (e.g. P90 pgToFp=13.9cm): never leave
                                    // template reach sticking ahead of the actual 3D muzzle before live IK latches!
                                    double pgToMuzCap = Vector3.Dot(fireportRigidPos - pistolGripRigidPos, fwdLocal) - 0.02;
                                    if (pgToMuzCap >= 0.08 && mods.HandguardReachM > pgToMuzCap)
                                        mods.HandguardReachM = pgToMuzCap;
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

                            // Anchor base receiver/action steel mass (remCore) cleanly to the measured firing-hand / breech
                            // bone rather than weaponTf's root mesh AABB: root AABBs frequently include thin tube mags
                            // (M1894), 14" shrouds (RSh-12), carry handles (PM-9), or custom modded mesh origins that shift
                            // base CoM wildly, whereas modular attachments below use exact 3D mesh positions.
                            double pivotFwd = fpDot - baseMeasuredMuzzleDist;
                            double receiverZ;
                            if (hasPistolGripBone)
                            {
                                double gripZ = (Vector3.Dot(pistolGripRigidPos, fwdLocal) - boneLopOffset) - pivotFwd;
                                if (arch.IsPistol)
                                {
                                    receiverZ = SafeMath.Clamp(
                                        gripZ + 0.035,
                                        0.04,
                                        unstockedPistol ? 0.13 : Math.Max(0.13, baseMeasuredMuzzleDist * 0.80));
                                }
                                else if (arch.IsBullpup)
                                {
                                    receiverZ = SafeMath.Clamp(gripZ - 0.03, 0.08, baseMeasuredMuzzleDist * 0.75);
                                }
                                else
                                {
                                    // TryResolveFiringHandAnchor already normalized TriggerBone onto the mod_pistol_grip
                                    // plane, so conventional receiver/action breech sits ~8.5 cm ahead of gripZ.
                                    const double breechAhead = 0.085;
                                    receiverZ = SafeMath.Clamp(gripZ + breechAhead, 0.08, baseMeasuredMuzzleDist * 0.75);
                                }
                            }
                            else
                            {
                                receiverZ = SafeMath.Clamp(
                                    unstockedPistol ? 0.07 : (hasEffectiveStock ? (arch.IsBullpup ? 0.24 : 0.30) : 0.15),
                                    0.04, baseMeasuredMuzzleDist * 0.75);
                            }
                            double barrelLenEstM = SafeMath.Clamp(mods.BarrelLengthIn * 0.0254, 0.06, 0.95);
                            Mod? activeBarrelMod = (Mod?)barrelMod ?? pseudoBarrelMod;

                            const bool hasMeasuredReceiver = false;
                            const double receiverX = 0.0;
                            double receiverY = arch.IsPistol ? -0.024 : -0.015;

                            int measuredCount = 0;
                            double fixedModMass = 0.0;
                            double sumMx = 0.0, sumMy = 0.0, sumMz = 0.0;
                            double sumMxx = 0.0, sumMyy = 0.0, sumMzz = 0.0;
                            double magX = 0.0, magY = -0.065, magZ = SafeMath.Clamp(receiverZ + (arch.IsBullpup ? -0.07 : 0.04), 0.04, measuredMuzzleDist);
                            bool hasMagBone = false;
                            double aboveBoreKg = 0.0, aboveBoreMy = 0.0, aboveBoreMyy = 0.0, belowBoreKg = 0.0, offAxisKg = 0.0, sideRailMx = 0.0;
                            HashSet<Transform>? massSlotBones = CollectSlotSocketBones(ccv, MassLoopSlotSocketBonesBuffer);

                            for (int i = 0; i < allMods.Count; i++)
                            {
                                Mod m = allMods[i];
                                if (m?.Template == null)
                                    continue;
                                double modWt = SafeMath.FiniteClamp(m.Template.Weight, 0.0, 12.0, 0.0);
                                if (modWt <= 0.001)
                                    continue;

                                if (!TryFindModBone(ccv, m, weapon, isCompareClone, out Transform? modBone, out bool modSameItem)
                                    || modBone == null)
                                {
                                    continue;
                                }

                                // Only read mesh center when modBone holds the SAME item; when hover-comparing a different
                                // attachment over an occupied slot, use the socket bone + slot-offset heuristic so the old
                                // item's mesh center never contaminates the hovered part's 3D mass placement.
                                Vector3 modPos = Vector3.zero;
                                double modSpanM = 0.0;
                                bool usedMeshCenter = modSameItem && TryGetModOwnMeshCenterRigid(modBone, weaponTf, fwdLocal, out modPos, out modSpanM, massSlotBones);
                                if (!usedMeshCenter && !TryGetRigidTransformRelativeTo(modBone, weaponTf, out modPos, out _))
                                    continue;

                                double mx = SafeMath.Clamp(Vector3.Dot(modPos - fireportRigidPos, rightLocal), -0.30, 0.30);
                                double my = SafeMath.Clamp(Vector3.Dot(modPos - fireportRigidPos, upLocal), -0.30, 0.45);
                                double rawMz = Vector3.Dot(modPos, fwdLocal) - pivotFwd;
                                // First-principles structural taper on long single-mesh stocks (heavy rear butt, hollowed
                                // forward barrel channel) and long rifle barrels (heavy chamber/breech tapering to muzzle).
                                // Compact modular parts (<= 32-34 cm) have SmoothStep == 0 and keep exact mesh AABB centers.
                                if (usedMeshCenter)
                                {
                                    if (m is Stock && !isFolded && modSpanM > 0.34)
                                    {
                                        rawMz -= modSpanM * 0.16 * SupportArmBiomechanics.SmoothStep01((modSpanM - 0.34) / 0.24);
                                    }
                                    else if ((m is Barrel || ReferenceEquals(m, pseudoBarrelMod)) && modSpanM > 0.32)
                                    {
                                        rawMz -= modSpanM * 0.08 * SupportArmBiomechanics.SmoothStep01((modSpanM - 0.32) / 0.28);
                                    }
                                }
                                if (isCompareClone && Math.Abs(barrelDeltaM) > 1e-4
                                    && activeBarrelMod != null
                                    && !ReferenceEquals(m, activeBarrelMod)
                                    && m is MuzzleMod
                                    && IsDescendantOfItem(m, activeBarrelMod, weapon))
                                {
                                    rawMz += barrelDeltaM;
                                }
                                double mz = SafeMath.Clamp(rawMz, 0.02, measuredMuzzleDist + 0.15);

                                // Fallback socket-offset heuristics ONLY when a mod has no direct LOD0 mesh bounds (or hover-compare socket)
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
                                    else if (m is SightMod && m is not IronSight)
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

                                // Gate dedicated above-bore top-heavy mass/inertia strictly on mounted above-bore gear
                                // (real optics, optic mounts, rail lasers/lights) so iron sights, non-optic handguard/rail
                                // mounts, structural upper receivers (e.g. AK-50 1.64 kg dust cover), and top gas blocks
                                // never impersonate a multi-kilogram optic tower.
                                MountRole mountRole = m is Mount mnt3d
                                    ? ClassifyMountRole(mnt3d, weapon)
                                    : MountRole.StockOrStructural;
                                bool isAboveBoreGear = (m is SightMod && m is not IronSight)
                                    || m is TacticalCombo
                                    || m is Flashlight
                                    || (m is Mount && !ReferenceEquals(m, pistolFrameCompMount) && !stockSubtreeMods.Contains(m)
                                        && mountRole == MountRole.OpticMount);
                                if (my > 0.025 && isAboveBoreGear)
                                {
                                    aboveBoreKg += modWt;
                                    aboveBoreMy += modWt * my;
                                    aboveBoreMyy += modWt * (my * my);
                                }
                                else if (my < -0.025)
                                {
                                    belowBoreKg += modWt;
                                }

                                bool isSideRailGear = m is TacticalCombo
                                    || m is Flashlight
                                    || (m is Mount && !ReferenceEquals(m, pistolFrameCompMount) && !stockSubtreeMods.Contains(m)
                                        && mountRole == MountRole.FrontOrSideRail);
                                if (isSideRailGear && Math.Abs(mx) > 0.028)
                                {
                                    offAxisKg += modWt;
                                    sideRailMx += modWt * mx;
                                }
                            }

                            if (!hasMagBone)
                            {
                                magY = arch.IsPistol ? -0.055 : -0.075;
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
                                    receiverZ: receiverZ,
                                    aboveBoreMassKg: aboveBoreKg,
                                    belowBoreMassKg: belowBoreKg,
                                    offAxisMassKg: offAxisKg,
                                    hasMeasuredReceiver: hasMeasuredReceiver,
                                    receiverX: receiverX,
                                    receiverY: receiverY,
                                    hasSideRailMx: true,
                                    sideRailMx: sideRailMx,
                                    aboveBoreMy: aboveBoreMy,
                                    aboveBoreMyy: aboveBoreMyy);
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
        finally
        {
            MassLoopSlotSocketBonesBuffer.Clear();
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

    private static bool IsDescendantOfItem(Item item, Item ancestor, Weapon rootWeapon)
    {
        Item? cur = item;
        int guard = 0;
        while (guard < 16 && cur != null && !ReferenceEquals(cur, rootWeapon))
        {
            ItemAddress? addr = cur.CurrentAddress;
            if (addr == null)
                break;
            Item? parent = addr.Container?.ParentItem;
            if (parent == null)
                break;
            if (ReferenceEquals(parent, ancestor))
                return true;
            cur = parent;
            guard++;
        }
        return false;
    }

    private static int GetMuzzleTypePriority(MuzzleType muzzleType) => muzzleType switch
    {
        MuzzleType.Suppressor or MuzzleType.FlowSuppressor => 4,
        MuzzleType.BlastDiffuser => 3,
        MuzzleType.MuzzleBrake or MuzzleType.Compensator => 2,
        MuzzleType.FlashHider => 1,
        _ => 0,
    };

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
            || sid.Equals("mod_stock_002", StringComparison.OrdinalIgnoreCase)
            || sid.Equals("mod_stock_akms", StringComparison.OrdinalIgnoreCase)
            || sid.Equals("mod_stock_axis", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Pure slot-topology sensor: checks if a Stock has an empty child `mod_stock*` slot whose EFT
    /// ItemFilter accepts real shoulder buttstocks (HasShoulderContact=true &amp;&amp; Weight &gt;= 0.14 kg).
    /// Separates 100% of buffer tubes, stock adapters, and stripped chassis from complete buttstocks
    /// that only carry an optional rubber buttpad or cheek rest slot - with zero string matching!
    /// Cached per stock template ID (auto-invalidated if <see cref="PartRuleRegistry.Current"/> reloads).
    /// </summary>
    internal static bool RequiresPopulatedChildButtstockSlotForItem(Stock st)
    {
        ModTemplate? tpl = st.Template;
        if (tpl == null) return false;
        Slot[]? slots = st.Slots;
        if (slots == null || slots.Length == 0) return false;

        PartRuleSet currentRules = PartRuleRegistry.Current;
        if (!ReferenceEquals(_buttstockSlotCacheRules, currentRules))
        {
            RequiresButtstockSlotCache.Clear();
            _buttstockSlotCacheRules = currentRules;
        }

        string tplId = tpl._id.ToString();
        if (!string.IsNullOrEmpty(tplId) && RequiresButtstockSlotCache.TryGetValue(tplId, out bool cached))
            return cached;

        ItemFactory? factory = Singleton<ItemFactory>.Instantiated ? Singleton<ItemFactory>.Instance : null;
        var templates = factory?.ItemTemplates;
        bool inspectedAnyFilter = false;
        bool requiresButtstock = false;

        for (int i = 0; i < slots.Length && !requiresButtstock; i++)
        {
            Slot? slot = slots[i];
            if (slot == null || !IsButtstockChildSlotName(slot.ID))
                continue;

            if (templates != null && slot.Filters != null)
            {
                for (int f = 0; f < slot.Filters.Length && !requiresButtstock; f++)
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
                            requiresButtstock = true;
                            break;
                        }
                    }
                }
            }
        }

        if (inspectedAnyFilter)
        {
            if (!string.IsNullOrEmpty(tplId))
                RequiresButtstockSlotCache[tplId] = requiresButtstock;
            return requiresButtstock;
        }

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

    private static bool IsMountedAsButtpadOnRealButtstock(Mod m, string pieceSearch, bool hasIntegralStock)
    {
        if (m.CurrentAddress?.Container is not Slot parentSlot)
            return false;
        if (!IsButtstockChildSlotName(parentSlot.ID))
            return false;
        if (PartClassificationRules.IsCheekRestOrPouch(pieceSearch))
            return false;
        if (parentSlot.ParentItem is Stock parentSt)
        {
            // If parent Stock is already a complete shoulder buttstock (not an adapter/tube/chassis),
            // any non-cheek-rest child attached in its mod_stock* slot is a rubber buttpad / shoulder pad!
            return !RequiresPopulatedChildButtstockSlotForItem(parentSt) && IsRealShoulderButtstock(parentSt);
        }
        // On weapons with an integral receiver stock (e.g. Barrett M107A1, XM109, MP-43-1C),
        // a non-cheek-rest mod in mod_stock* with HasShoulderContact == false (cloned from 6G15U/P90 recoil pad)
        // is a rubber recoil buttpad regardless of localization (full replacement stocks have HasShoulderContact == true).
        if (hasIntegralStock && parentSlot.ParentItem is Weapon && m.Template != null && !m.Template.HasShoulderContact)
        {
            return true;
        }
        return false;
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

    internal enum MountRole
    {
        StockOrStructural,
        HandguardOrFront,
        OpticMount,
        FrontOrSideRail,
    }

    /// <summary>
    /// Slot-topology classifier for EFT <see cref="Mount"/> items (shared by synthesis and 3D X-Ray capture):
    /// separates stock adapters, structural barrel/sight bands, handguard/foregrip rail extensions, optic
    /// mounts/bridges, and side/front tactical rail sections without brittle string heuristics.
    /// </summary>
    internal static MountRole ClassifyMountRole(Mount m, Weapon rootWeapon, int depth = 0)
    {
        string parentSlotId = (m.CurrentAddress?.Container as Slot)?.ID ?? string.Empty;
        if (parentSlotId.StartsWith("mod_stock", StringComparison.OrdinalIgnoreCase))
            return MountRole.StockOrStructural;

        bool hasForegripOrHgOrBipod = false;
        bool hasScopeOrNvg = false;
        bool hasTacticalOrFlashlight = false;
        bool hasStructuralGasOrMuzzle = false;

        Slot[]? slots = m.Slots;
        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot? slot = slots[i];
                if (slot == null)
                    continue;

                string sid = slot.ID ?? string.Empty;
                if (sid.StartsWith("mod_stock", StringComparison.OrdinalIgnoreCase))
                    return MountRole.StockOrStructural;

                if (sid.StartsWith("mod_gas", StringComparison.OrdinalIgnoreCase)
                    || sid.StartsWith("mod_muzzle", StringComparison.OrdinalIgnoreCase))
                {
                    hasStructuralGasOrMuzzle = true;
                }

                if (sid.StartsWith("mod_foregrip", StringComparison.OrdinalIgnoreCase)
                    || sid.StartsWith("mod_handguard", StringComparison.OrdinalIgnoreCase)
                    || sid.StartsWith("mod_bipod", StringComparison.OrdinalIgnoreCase))
                {
                    hasForegripOrHgOrBipod = true;
                }

                if (sid.StartsWith("mod_scope", StringComparison.OrdinalIgnoreCase)
                    || sid.StartsWith("mod_nvg", StringComparison.OrdinalIgnoreCase))
                {
                    hasScopeOrNvg = true;
                }

                if (sid.StartsWith("mod_tactical", StringComparison.OrdinalIgnoreCase)
                    || sid.StartsWith("mod_flashlight", StringComparison.OrdinalIgnoreCase))
                {
                    hasTacticalOrFlashlight = true;
                }

                Item? contained = slot.ContainedItem;
                if (contained is SightMod && contained is not IronSight)
                {
                    hasScopeOrNvg = true;
                }
                else if (depth < 2 && contained is Mount childMount
                    && ClassifyMountRole(childMount, rootWeapon, depth + 1) == MountRole.OpticMount)
                {
                    hasScopeOrNvg = true;
                }
            }
        }

        if (hasStructuralGasOrMuzzle && !hasScopeOrNvg && !hasForegripOrHgOrBipod)
            return MountRole.StockOrStructural;
        if (hasForegripOrHgOrBipod)
            return MountRole.HandguardOrFront;
        if (hasScopeOrNvg)
            return MountRole.OpticMount;
        if (hasTacticalOrFlashlight || IsMountedOnFrontRail(m, rootWeapon))
            return MountRole.FrontOrSideRail;
        return MountRole.StockOrStructural;
    }

    /// <summary>
    /// Selects the primary firing-hand <see cref="PistolGrip"/> deterministically when a weapon mounts
    /// multiple <see cref="PistolGrip"/> items (e.g. M60E4/E6 trigger group + grip, AK CG101 / SVDS Lynx Arms
    /// grip adapters, or modded carry handles), always preferring the leaf grip inside a <c>mod_pistol*</c> slot.
    /// </summary>
    internal static PistolGrip? SelectPrimaryPistolGrip(List<Mod> allMods)
    {
        PistolGrip? best = null;
        int bestPriority = int.MinValue;
        for (int i = 0; i < allMods.Count; i++)
        {
            if (allMods[i] is not PistolGrip pg)
                continue;

            int prio;
            if (HasChildPistolGrip(pg))
            {
                // Parent trigger group or grip adapter hosting the real leaf PistolGrip
                prio = 0;
            }
            else
            {
                string slotId = (pg.CurrentAddress?.Container as Slot)?.ID ?? string.Empty;
                string search = GetCanonicalSearchText(pg.Template);
                if (search.Contains("carry_handle") || search.Contains("carry handle"))
                    prio = -1;
                else if (slotId.StartsWith("mod_pistol", StringComparison.OrdinalIgnoreCase))
                    prio = 3;
                else if (slotId.StartsWith("mod_stock", StringComparison.OrdinalIgnoreCase))
                    prio = 2;
                else
                    prio = 1;
            }

            if (best == null || prio > bestPriority)
            {
                best = pg;
                bestPriority = prio;
            }
        }
        return best;
    }

    private static bool HasChildPistolGrip(PistolGrip pg)
    {
        Slot[]? slots = pg.Slots;
        if (slots == null)
            return false;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i]?.ContainedItem is PistolGrip)
                return true;
        }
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
}
