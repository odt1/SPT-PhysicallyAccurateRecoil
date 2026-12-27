using System;
using System.Collections.Generic;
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
    // Known low-backpressure / flow-through suppressors (supplemented continuously by DurabilityBurnModificator!)
    private static readonly string[] FlowThroughKeywords =
    {
        "hux", "oss", "hx-qd", "hx_qd", "flow", "srd", "slx", "rotex", "vent", "banish", "rad"
    };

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
            BulletMassGrams = SafeMath.FiniteClamp(template.BulletMassGram, 0.0, 200.0, 0.0),
            ProjectileCount = Math.Max(1, Math.Min(64, template.ProjectileCount)),
            InitialSpeedMps = SafeMath.FiniteClamp(template.InitialSpeed, 40.0, 1800.0, 500.0),
            CartridgeWeightKg = SafeMath.FiniteClamp(template.Weight, 0.001, 0.400, 0.012),
            BulletDiameterMm = SafeMath.FiniteClamp(template.BulletDiameterMilimeters, 2.0, 25.0, 7.62),
        };
    }

    public static AmmoPhysicsInput BuildFallbackAmmo(string? caliber)
    {
        string cal = caliber ?? string.Empty;
        if (cal.IndexOf("12g", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "12ga Default", Caliber = cal, BulletMassGrams = 32.0, ProjectileCount = 1, InitialSpeedMps = 400.0, CartridgeWeightKg = 0.050, BulletDiameterMm = 18.5 };
        if (cal.IndexOf("20g", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "20ga Default", Caliber = cal, BulletMassGrams = 24.0, ProjectileCount = 1, InitialSpeedMps = 410.0, CartridgeWeightKg = 0.036, BulletDiameterMm = 15.6 };
        if (cal.IndexOf("23x75", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "23x75 Default", Caliber = cal, BulletMassGrams = 50.0, ProjectileCount = 1, InitialSpeedMps = 350.0, CartridgeWeightKg = 0.080, BulletDiameterMm = 23.0 };
        if (cal.IndexOf("762x51", StringComparison.OrdinalIgnoreCase) >= 0 || cal.IndexOf("762x54", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "Full-Power Rifle", Caliber = cal, BulletMassGrams = 9.6, ProjectileCount = 1, InitialSpeedMps = 830.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
        if (cal.IndexOf("86x70", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = ".338 LM Default", Caliber = cal, BulletMassGrams = 16.2, ProjectileCount = 1, InitialSpeedMps = 900.0, CartridgeWeightKg = 0.044, BulletDiameterMm = 8.60 };
        if (cal.IndexOf("127x99", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = ".50 BMG Default", Caliber = cal, BulletMassGrams = 43.0, ProjectileCount = 1, InitialSpeedMps = 880.0, CartridgeWeightKg = 0.115, BulletDiameterMm = 12.95 };
        if (cal.IndexOf("127x55", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "12.7x55 Default", Caliber = cal, BulletMassGrams = 33.0, ProjectileCount = 1, InitialSpeedMps = 300.0, CartridgeWeightKg = 0.056, BulletDiameterMm = 12.70 };
        if (cal.IndexOf("127x33", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = ".50 AE Default", Caliber = cal, BulletMassGrams = 19.4, ProjectileCount = 1, InitialSpeedMps = 450.0, CartridgeWeightKg = 0.029, BulletDiameterMm = 12.70 };
        if (cal.IndexOf("9x33", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = ".357 Mag Default", Caliber = cal, BulletMassGrams = 10.2, ProjectileCount = 1, InitialSpeedMps = 420.0, CartridgeWeightKg = 0.017, BulletDiameterMm = 9.07 };
        if (cal.IndexOf("68x51", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "6.8x51 Default", Caliber = cal, BulletMassGrams = 8.7, ProjectileCount = 1, InitialSpeedMps = 890.0, CartridgeWeightKg = 0.022, BulletDiameterMm = 6.80 };
        if (cal.IndexOf("762x35", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = ".300 BLK Default", Caliber = cal, BulletMassGrams = 9.5, ProjectileCount = 1, InitialSpeedMps = 620.0, CartridgeWeightKg = 0.015, BulletDiameterMm = 7.82 };
        if (cal.IndexOf("366", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = ".366 TKM Default", Caliber = cal, BulletMassGrams = 13.5, ProjectileCount = 1, InitialSpeedMps = 600.0, CartridgeWeightKg = 0.022, BulletDiameterMm = 9.55 };
        if (cal.IndexOf("762x39", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "7.62x39 Default", Caliber = cal, BulletMassGrams = 7.9, ProjectileCount = 1, InitialSpeedMps = 715.0, CartridgeWeightKg = 0.016, BulletDiameterMm = 7.92 };
        if (cal.IndexOf("545", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "5.45x39 Default", Caliber = cal, BulletMassGrams = 3.4, ProjectileCount = 1, InitialSpeedMps = 890.0, CartridgeWeightKg = 0.010, BulletDiameterMm = 5.60 };
        if (cal.IndexOf("46x30", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "4.6x30 Default", Caliber = cal, BulletMassGrams = 2.0, ProjectileCount = 1, InitialSpeedMps = 680.0, CartridgeWeightKg = 0.007, BulletDiameterMm = 4.65 };
        if (cal.IndexOf("57x28", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "5.7x28 Default", Caliber = cal, BulletMassGrams = 2.0, ProjectileCount = 1, InitialSpeedMps = 650.0, CartridgeWeightKg = 0.006, BulletDiameterMm = 5.70 };
        if (cal.IndexOf("762x25", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "7.62x25 Default", Caliber = cal, BulletMassGrams = 5.5, ProjectileCount = 1, InitialSpeedMps = 430.0, CartridgeWeightKg = 0.011, BulletDiameterMm = 7.85 };
        if (cal.IndexOf("9x39", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "9x39 Default", Caliber = cal, BulletMassGrams = 16.0, ProjectileCount = 1, InitialSpeedMps = 290.0, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.25 };
        if (cal.IndexOf("9x19", StringComparison.OrdinalIgnoreCase) >= 0 || cal.IndexOf("9x18", StringComparison.OrdinalIgnoreCase) >= 0 || cal.IndexOf("9x21", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "9mm Default", Caliber = cal, BulletMassGrams = 7.5, ProjectileCount = 1, InitialSpeedMps = 380.0, CartridgeWeightKg = 0.011, BulletDiameterMm = 9.02 };
        if (cal.IndexOf("1143", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = ".45 ACP Default", Caliber = cal, BulletMassGrams = 14.9, ProjectileCount = 1, InitialSpeedMps = 270.0, CartridgeWeightKg = 0.021, BulletDiameterMm = 11.43 };

        return new AmmoPhysicsInput { Name = "5.56 Default", Caliber = string.IsNullOrEmpty(cal) ? "Caliber556x45NATO" : cal, BulletMassGrams = 4.0, ProjectileCount = 1, InitialSpeedMps = 900.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
    }

    public static (WeaponArchetype archetype, AmmoPhysicsInput ammo, WeaponModInput mods, SynthesisDiagnostics diag) SynthesizeWeapon(
        Weapon weapon,
        Player.FirearmController? firearmController,
        ProceduralWeaponAnimation? pwa)
    {
        WeaponTemplate? wt = weapon.Template;
        WeaponArchetype arch = WeaponArchetypeDatabase.Resolve(wt);

        AmmoTemplate? chamberAmmo = weapon.CurrentAmmoTemplate;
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

        // Gather installed mods safely
        List<Mod> allMods = new List<Mod>(24);
        try
        {
            foreach (Mod m in weapon.Mods)
            {
                if (m != null) allMods.Add(m);
            }
        }
        catch
        {
            // Safe partial list fallback
        }

        // 1. Barrel inspection
        Barrel? barrelMod = null;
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
                barrelWeight = SafeMath.FiniteClamp(b.Template?.Weight ?? 0.5, 0.08, 5.0, 0.5);
                if (b.Template is BarrelTemplate bt)
                {
                    barrelIsIntegralSilencer = bt.IsSilencer;
                    barrelDurabBurn = SafeMath.FiniteClamp(bt.DurabilityBurnModificator, 0.5, 2.5, 1.0);
                    barrelHeat = SafeMath.FiniteClamp(bt.HeatFactor, 0.5, 2.0, 1.0);
                    barrelDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(bt)} (wt={barrelWeight:F2}kg vel={bt.Velocity:+0.0;-0.0;0}% cells={bt.ExtraSizeLeft}{(bt.IsSilencer ? " SIL" : "")})";
                }
                break;
            }
        }
        mods.BarrelWeightKg = barrelWeight > 0.0 ? barrelWeight : (arch.IsPistol ? 0.14 : 0.52);

        // Estimate barrel length from Barrel ExtraSizeLeft / Weight / Velocity (refined by 3D geometry below!)
        double estBarrelIn = arch.RefBarrelLengthIn;
        if (barrelMod?.Template != null)
        {
            int extraLeft = Math.Max(0, barrelMod.Template.ExtraSizeLeft);
            double velPct = SafeMath.FiniteClamp(barrelMod.Template.Velocity, -35.0, 35.0, 0.0);
            if (!arch.IsPistol)
            {
                // Rough EFT cell scale: each ExtraSizeLeft cell ~ 3.2-3.8" beyond receiver, modulated by Velocity%
                double byCells = 6.5 + extraLeft * 3.4;
                double byVel = arch.RefBarrelLengthIn * Math.Pow(Math.Max(0.5, 1.0 + velPct / 100.0), 1.8);
                estBarrelIn = SafeMath.Clamp(0.55 * byCells + 0.45 * byVel, 4.5, 30.0);
            }
            else
            {
                estBarrelIn = SafeMath.Clamp(4.0 + extraLeft * 1.5, 2.5, 10.0);
            }
        }
        mods.BarrelLengthIn = estBarrelIn;
        mods.PresetBarrelLengthIn = estBarrelIn;

        // 2. Muzzle device tree (OUTERMOST-DEVICE RULE: QD suppressor seals inner brake/comp;
        //    if no suppressor is mounted, prefer an active brake/compensator over a 0% thread collar/adapter!)
        MuzzleMod? outermostMuzzle = null;
        MuzzleMod? innerAdapterMuzzle = null;
        int bestMuzzlePriority = -1;
        int bestMuzzleDepth = -1;
        double totalMuzzleTreeWeight = 0.0;
        int muzzleModCount = 0;

        foreach (Mod m in allMods)
        {
            if (m is MuzzleMod mm)
            {
                muzzleModCount++;
                totalMuzzleTreeWeight += SafeMath.FiniteClamp(mm.Template?.Weight ?? 0.05, 0.0, 2.0, 0.05);
                int depth = ComputeParentDepth(mm, weapon);
                int prio = GetMuzzleDevicePriority(mm);

                if (outermostMuzzle == null
                    || prio > bestMuzzlePriority
                    || (prio == bestMuzzlePriority && depth > bestMuzzleDepth))
                {
                    if (outermostMuzzle != null)
                        innerAdapterMuzzle = outermostMuzzle;
                    outermostMuzzle = mm;
                    bestMuzzlePriority = prio;
                    bestMuzzleDepth = depth;
                }
                else if (innerAdapterMuzzle == null)
                {
                    innerAdapterMuzzle = mm;
                }
            }
        }

        string muzzleLabel = "Bare";
        string muzzleItemName = "Bare Muzzle";
        string muzzleDetail = "None";
        mods.MuzzleWeightKg = totalMuzzleTreeWeight;

        bool outerIsSilencer = outermostMuzzle != null && bestMuzzlePriority >= 3;
        bool barrelIsPortedComp = !barrelIsIntegralSilencer
            && barrelMod?.Template is BarrelTemplate pbt
            && (barrelMod.Slots == null || barrelMod.Slots.Length == 0)
            && pbt.Recoil <= -4.0f
            && (pbt._name?.IndexOf("comp", StringComparison.OrdinalIgnoreCase) >= 0
                || pbt._name?.IndexOf("port", StringComparison.OrdinalIgnoreCase) >= 0);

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
            bool hasSealedInner = muzzleModCount > 1 && outermostMuzzle is Silencer;
            mods.MuzzleSealedAdapterPresent = hasSealedInner;
            mods.MuzzleRecoilPct = SafeMath.FiniteClamp(mmt.Recoil, -35.0, 15.0, 0.0);
            double dburn = SafeMath.FiniteClamp(mmt.DurabilityBurnModificator, 0.5, 2.5, 1.0);
            double heat = SafeMath.FiniteClamp(mmt.HeatFactor, 0.5, 2.0, 1.0);
            string mName = WeaponArchetypeDatabase.GetLocalizedName(mmt);
            muzzleItemName = mName;
            string innerName = innerAdapterMuzzle?.Template != null ? $" over [{WeaponArchetypeDatabase.GetLocalizedName(innerAdapterMuzzle.Template)}]" : "";

            if (outermostMuzzle is Silencer || mmt.muzzleModType == EMuzzleType.silencer || mmt.muzzleModType == EMuzzleType.pms)
            {
                bool isFlow = IsFlowThroughSuppressor(mmt);
                mods.MuzzleType = isFlow ? MuzzleType.FlowSuppressor : MuzzleType.Suppressor;
                double bpFromDb = SafeMath.Clamp((dburn - 1.08) * 0.52 + (heat - 1.02) * 0.70, 0.06, 0.55);
                mods.MuzzleBackpressure = isFlow ? Math.Min(bpFromDb, 0.14) : Math.Max(0.24, bpFromDb);
                muzzleLabel = (isFlow ? "FlowCan" : "Suppressor") + (hasSealedInner ? " (sealed QD)" : "");
            }
            else if (mmt.muzzleModType == EMuzzleType.brake)
            {
                mods.MuzzleType = MuzzleType.MuzzleBrake;
                muzzleLabel = "MuzzleBrake";
            }
            else if (mmt.muzzleModType == EMuzzleType.conpensator) // BSG typo in EMuzzleType!
            {
                mods.MuzzleType = MuzzleType.Compensator;
                muzzleLabel = "Compensator";
            }
            else
            {
                mods.MuzzleType = mmt.Recoil <= -7.5f ? MuzzleType.Compensator : MuzzleType.FlashHider;
                muzzleLabel = mods.MuzzleType == MuzzleType.Compensator ? "ComboComp" : "FlashHider";
            }

            muzzleDetail = $"{mName}{innerName} (type={mmt.muzzleModType} rec={mmt.Recoil:0.#}% wt={totalMuzzleTreeWeight:F2}kg burn={dburn:F2} heat={heat:F2})";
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

        // 3. Stock subtree (buffer tube + buttstock + buttpad ONLY; never swallow barrel/HG/sights mounted on a rifle chassis!)
        double stockWeight = 0.0;
        double stockRecoilSum = 0.0;
        bool hasRealButtstock = false;
        bool hasBufferTubeAdapter = false;
        bool hasWireOrFoldingStock = false;
        List<Mod> stockSubtreeMods = new List<Mod>(4);

        foreach (Mod m in allMods)
        {
            bool isStockPiece = m is Stock;
            bool isStockButtpad = !isStockPiece
                && !(m is Barrel || m is MuzzleMod || m is Handguard || m is Foregrip || m is PistolGrip || m is Gasblock)
                && IsDirectChildOfType<Stock>(m, weapon)
                && IsButtpadOrStockAccessory(m);

            if (!isStockPiece && !isStockButtpad)
                continue;

            stockSubtreeMods.Add(m);
            double pieceWt = SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 3.0, 0.0);
            // Full rifle chassis / heavy full-length stocks (AXMC, M700 Archangel, SV-98 wood, M1A S.A.S.S., M14ALCS)
            // span receiver + forend; cap stock-end weight so chassis body mass stays distributed in coreMassKg.
            if (m is Stock stMod && (IsChassisStock(stMod) || pieceWt > 0.90))
                pieceWt = Math.Min(pieceWt, 0.85);
            stockWeight += pieceWt;
            stockRecoilSum += SafeMath.FiniteClamp(m.Template?.Recoil ?? 0.0, -50.0, 20.0, 0.0);

            if (m is Stock st)
            {
                if (IsRealShoulderButtstock(st))
                    hasRealButtstock = true;

                // Match canonical _name + localized name (immune to BSG's stale copy-pasted Template.Name/ShortName!)
                string sname = GetCanonicalSearchText(st.Template);
                if (sname.Contains("tube") || sname.Contains("ar15") || sname.Contains("m4") || sname.Contains("buffer")
                    || sname.Contains("pt-1") || sname.Contains("pt_1") || sname.Contains("pt-3") || sname.Contains("pt_3")
                    || sname.Contains("zhukov") || sname.Contains("akts") || sname.Contains("lpt"))
                    hasBufferTubeAdapter = true;
                if (sname.Contains("wire") || sname.Contains("triangle") || sname.Contains("akms") || sname.Contains("aks74")
                    || sname.Contains("folding") || sname.Contains("skeleton"))
                    hasWireOrFoldingStock = true;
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
            stockLabel = isFolded ? "Folded" : (arch.IsPistol ? "Pistol" : "NoStock");
        }
        else
        {
            mods.StockWeightKg = stockWeight > 0.0 ? stockWeight : 0.45;
            mods.StockRecoilPct = SafeMath.Clamp(stockRecoilSum, -50.0, 0.0);
            if (arch.IsPistol)
            {
                // Lightweight clip-on pistol stocks (GLR-17, APB wire stock) flex more than a rifle receiver;
                // heavy full carbine conversion chassis (>0.70 kg) get full Inline rigidity.
                bool heavyChassis = stockWeight >= 0.70;
                mods.StockType = heavyChassis ? StockType.Inline : StockType.WireOrFolding;
                stockLabel = heavyChassis ? "Inline (Pistol Chassis)" : "Wire/Clip (Pistol Stock)";
            }
            else if (hasBufferTubeAdapter)
            {
                mods.StockType = StockType.Inline;
                stockLabel = "Inline (AR/Tube)";
            }
            else if (hasWireOrFoldingStock && arch.DefaultStockType != StockType.Inline)
            {
                mods.StockType = StockType.WireOrFolding;
                stockLabel = "Wire/Folder";
            }
            else
            {
                mods.StockType = arch.DefaultStockType == StockType.FoldedOrNone ? StockType.Inline : arch.DefaultStockType;
                stockLabel = mods.StockType.ToString();
            }
        }

        // 4. Foregrip, Handguard, PistolGrip, & Gas Block (with heavy AK gas-tube handguard disambiguation!)
        Foregrip? foregripMod = null;
        Handguard? handguardMod = null;
        PistolGrip? pistolGripMod = null;
        double foregripRec = 0.0;
        double gasBlockRec = 0.0;
        string fgDetail = "None";
        string hgDetail = "None";
        string gbDetail = "None";

        foreach (Mod m in allMods)
        {
            if (m is Foregrip fg)
            {
                foregripMod = fg;
                foregripRec += SafeMath.FiniteClamp(fg.Template?.Recoil ?? 0.0, -15.0, 10.0, 0.0);
                if (fg.Template != null)
                    fgDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(fg.Template)} (rec={fg.Template.Recoil:0.#}% ergo={fg.Template.Ergonomics:+0;-0;0})";
            }
            else if (m is Handguard hg)
            {
                handguardMod = hg;
                if (hg.Template != null)
                    hgDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(hg.Template)} (cells={hg.Template.ExtraSizeLeft} rec={hg.Template.Recoil:0.#}%)";
            }
            else if (m is PistolGrip pg)
            {
                pistolGripMod = pg;
            }
            else if (m is Gasblock gb)
            {
                double gbWt = SafeMath.FiniteClamp(gb.Template?.Weight ?? 0.10, 0.01, 2.0, 0.10);
                bool hasHandguardRailSlots = HasHandguardComboSlots(gb.Slots);
                bool isAdj = gbWt < 0.25 && !hasHandguardRailSlots;
                if (isAdj)
                {
                    gasBlockRec += SafeMath.FiniteClamp(gb.Template?.Recoil ?? 0.0, -10.0, 5.0, 0.0);
                }
                if (gb.Template != null)
                    gbDetail = $"{WeaponArchetypeDatabase.GetLocalizedName(gb.Template)} (wt={gbWt:F2}kg rec={gb.Template.Recoil:0.#}% {(isAdj ? "ADJ" : "HG-Combo")})";
            }
        }

        mods.ForegripRecoilPct = foregripRec;
        mods.GasBlockRecoilPct = gasBlockRec;

        string stockNames = stockSubtreeMods.Count > 0
            ? string.Join(" + ", stockSubtreeMods.ConvertAll(sm => sm.Template != null ? WeaponArchetypeDatabase.GetLocalizedName(sm.Template) : "?"))
            : (hasEffectiveStock ? "Integral" : "None");
        string stockDetail = $"{stockNames} (folded={isFolded} hasButt={hasRealButtstock} rec={stockRecoilSum:0.#}% wt={stockWeight:F2}kg -> {stockLabel})";
        string gripHgGbDetail = $"FG={fgDetail} | HG={hgDetail} | GB={gbDetail}";

        // Default support-hand reach from handguard/barrel before 3D bone measurement
        double fallbackReachM = arch.IsPistol ? 0.14 : SafeMath.Clamp(0.18 + (estBarrelIn / 16.0) * 0.10, 0.18, 0.38);
        if (handguardMod?.Template != null)
        {
            int hgExtra = Math.Max(0, handguardMod.Template.ExtraSizeLeft);
            fallbackReachM = SafeMath.Clamp(0.22 + hgExtra * 0.055, 0.19, 0.42);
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

        try
        {
            PlayerSpring? hc = pwa != null ? pwa.HandsContainer : null;
            Transform? weaponTf = hc != null ? hc.Weapon : null;

            // Explicit Unity != null checks (never use C# ?. or ?? on UnityEngine.Object subclasses!)
            Transform? activeFireport = null;
            if (firearmController != null && firearmController.CurrentFireport != null && firearmController.CurrentFireport.Original != null)
                activeFireport = firearmController.CurrentFireport.Original;
            else if (hc != null && hc.Fireport != null)
                activeFireport = hc.Fireport;

            ContainerCollectionView? ccv = firearmController != null ? firearmController.CCV : null;

            if (weaponTf != null && activeFireport != null
                && TryGetRigidTransformRelativeTo(activeFireport, weaponTf, out Vector3 fireportRigidPos, out Quaternion fireportRigidRot))
            {
                // Verify this is the live weapon prefab (not the empty-hands 34.9cm dummy Fireport!)
                // by confirming at least one real mod bone from this weapon's CCV is a child of weaponTf.
                bool hasLiveModBone = false;
                Vector3 pistolGripRigidPos = Vector3.zero;
                bool hasPistolGripBone = false;

                if (ccv != null)
                {
                    if (pistolGripMod != null && TryFindModBone(ccv, pistolGripMod, out Transform? pgBone)
                        && pgBone != null && TryGetRigidTransformRelativeTo(pgBone, weaponTf, out pistolGripRigidPos, out _))
                    {
                        hasPistolGripBone = true;
                        hasLiveModBone = true;
                    }
                    else
                    {
                        for (int i = 0; i < allMods.Count; i++)
                        {
                            if (TryFindModBone(ccv, allMods[i], out Transform? anyBone)
                                && anyBone != null && anyBone.IsChildOf(weaponTf))
                            {
                                hasLiveModBone = true;
                                break;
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

                    bool unstockedPistol = arch.IsPistol && !hasEffectiveStock;
                    double fpDot = Vector3.Dot(fireportRigidPos, fwdLocal);
                    double measuredMuzzleDist;
                    string originTag;

                    if (hasPistolGripBone)
                    {
                        // Exact physical distance from firing hand (PistolGrip) to Fireport + shoulder-to-grip offset
                        double pgToMuzzle = Vector3.Dot(fireportRigidPos - pistolGripRigidPos, fwdLocal);
                        double shoulderBehindGrip = unstockedPistol ? 0.08 : (hasEffectiveStock ? 0.28 : 0.10);
                        measuredMuzzleDist = pgToMuzzle + shoulderBehindGrip;
                        originTag = $"pgToFp={pgToMuzzle * 100:F1}cm+sh={shoulderBehindGrip * 100:F0}cm";
                    }
                    else
                    {
                        // Fallback when weapon has integral pistol grip (e.g. Glock, MP5, SKS, bolt rifles):
                        // EFT weapon_root already sits near the rear/grip, so only add small rear margin if fpDot < 0.55m
                        double rearMargin = unstockedPistol ? 0.06 : (fpDot > 0.55 ? 0.08 : 0.20);
                        measuredMuzzleDist = fpDot + rearMargin;
                        originTag = $"fpDot={fpDot * 100:F1}cm+rm={rearMargin * 100:F0}cm";
                    }

                    double minValidMuzzle = unstockedPistol ? 0.14 : 0.30;
                    double maxValidMuzzle = unstockedPistol ? 0.55 : 1.50;

                    if (measuredMuzzleDist >= minValidMuzzle && measuredMuzzleDist <= maxValidMuzzle)
                    {
                        mods.MeasuredMuzzleDistM = measuredMuzzleDist;
                        geoSource = "3D-Rigid";
                        string gripGeoInfo = "no-fg";
                        string stockGeoInfo = "std";

                        if (ccv != null)
                        {
                            // A. Live Foregrip rigid reach measured directly from PistolGrip (or weapon_root fallback)
                            if (foregripMod != null && TryFindModBone(ccv, foregripMod, out Transform? gripBone)
                                && gripBone != null
                                && TryGetRigidTransformRelativeTo(gripBone, weaponTf, out Vector3 gripRigidPos, out _))
                            {
                                double gripAheadM;
                                if (hasPistolGripBone)
                                {
                                    // Direct physical hand-to-hand distance along the barrel axis!
                                    gripAheadM = Vector3.Dot(gripRigidPos - pistolGripRigidPos, fwdLocal);
                                }
                                else
                                {
                                    // Estimate firing-hand position ~26cm ahead of buttpad/root when pistol grip is integral
                                    gripAheadM = Vector3.Dot(gripRigidPos, fwdLocal) - (fpDot > 0.55 ? 0.26 : 0.0);
                                }

                                if (gripAheadM >= 0.08 && gripAheadM <= 0.65)
                                {
                                    double maxReach = Math.Max(0.22, Math.Min(0.46, measuredMuzzleDist - 0.10));
                                    double liveReachM = SafeMath.Clamp(gripAheadM, 0.14, maxReach);
                                    mods.HandguardReachM = liveReachM;
                                    // Check both foregrip bone AND parent mod_mount rail ancestors (WeaponCustomizer moves mounts too!)
                                    usedWcGrip = TryGetAnyAncestorWcDelta(gripBone, weaponTf, out Vector3 gripWcLocal);
                                    mods.HasCustomForegripReach = usedWcGrip;
                                    gripGeoInfo = usedWcGrip
                                        ? $"handSpan={gripAheadM * 100:F1}cm (WC d={gripWcLocal.magnitude * 100:F1}cm)"
                                        : $"handSpan={gripAheadM * 100:F1}cm";
                                    if (usedWcGrip)
                                        geoSource += "+WC-Grip";
                                }
                            }

                            // B. WeaponCustomizer Stock unscaled rigid delta projected onto fwdLocal / upLocal
                            if (hasEffectiveStock && stockSubtreeMods.Count > 0)
                            {
                                Vector3 totalStockRigidDelta = Vector3.zero;
                                for (int i = 0; i < stockSubtreeMods.Count; i++)
                                {
                                    if (TryFindModBone(ccv, stockSubtreeMods[i], out Transform? stockBone)
                                        && stockBone != null && stockBone.parent != null
                                        && WeaponCustomizerBridge.TryGetLocalDelta(stockBone, out Vector3 localDeltaInParent)
                                        && TryGetRigidTransformRelativeTo(stockBone.parent, weaponTf, out _, out Quaternion parentRigidRot))
                                    {
                                        totalStockRigidDelta += parentRigidRot * localDeltaInParent;
                                        usedWcStock = true;
                                    }
                                }

                                if (usedWcStock)
                                {
                                    mods.StockAxialDeltaM = -Vector3.Dot(totalStockRigidDelta, fwdLocal);
                                    mods.StockVerticalDeltaM = Vector3.Dot(totalStockRigidDelta, upLocal);
                                    geoSource += "+WC-Stock";
                                    stockGeoInfo = $"WC raw dAx={mods.StockAxialDeltaM * 100:+0.0;-0.0;0.0}cm dVt={mods.StockVerticalDeltaM * 1000:+0.0;-0.0;0.0}mm";
                                }
                            }
                        }

                        rigidGeoDetail = $"{originTag} | grip={gripGeoInfo} | stock={stockGeoInfo}";
                    }
                }
            }
        }
        catch
        {
            geoSource = "Template(Fallback)";
        }

        // 6. Live magazine ammo weight (sums exact mixed-mag cartridge weights with zero LINQ; TotalWeaponWeightKg includes it!)
        try
        {
            Magazine? mag = weapon.GetCurrentMagazine();
            if (mag != null)
            {
                double liveAmmoKg = ComputeLoadedMagAmmoWeightKg(mag, ammo.CartridgeWeightKg);
                mods.AmmoMassKg = SafeMath.Clamp(liveAmmoKg, 0.0, 5.0);
            }
        }
        catch
        {
            mods.AmmoMassKg = 0.0;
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
            hasAdjustableGasBlock: gasBlockRec < -0.1,
            muzzleWeightGrams: (int)Math.Round(totalMuzzleTreeWeight * 1000.0),
            barrelDetail: barrelDetail,
            muzzleDetail: muzzleDetail,
            stockDetail: stockDetail,
            foregripHandguardGasDetail: gripHgGbDetail,
            rigidGeoDetail: rigidGeoDetail);
        return (arch, ammo, mods, diag);
    }

    /// <summary>
    /// Walks localPosition/localRotation from <paramref name="child"/> up to <paramref name="ancestor"/>
    /// strictly ignoring all intermediate localScale transforms (100% immune to EFT RibcageScaleCurrent FOV compression).
    /// </summary>
    private static bool TryGetRigidTransformRelativeTo(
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

    private static string GetCanonicalSearchText(ItemTemplate? tpl)
    {
        if (tpl == null)
            return string.Empty;
        return ((tpl._name ?? "") + " " + WeaponArchetypeDatabase.GetLocalizedName(tpl)).ToLowerInvariant();
    }

    private static bool IsFlowThroughSuppressor(MuzzleModTemplate mmt)
    {
        // Use canonical _name + localized name (not BSG's stale copy-pasted Template.Name/ShortName!)
        string text = GetCanonicalSearchText(mmt);
        for (int i = 0; i < FlowThroughKeywords.Length; i++)
        {
            if (text.Contains(FlowThroughKeywords[i]))
                return true;
        }
        // Automatic fallback for third-party modded low-BP suppressors
        return mmt.DurabilityBurnModificator > 0.5f && mmt.DurabilityBurnModificator <= 1.32f;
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
        if (mm is Silencer)
            return 3;
        if (mm.Template is MuzzleModTemplate mmt)
        {
            if (mmt.muzzleModType == EMuzzleType.silencer || mmt.muzzleModType == EMuzzleType.pms)
                return 3;
            // Demote 0%-recoil thread protectors/adapters/collars to priority 0 so they never override
            // active brakes underneath or grant free gas reduction when mounted bare!
            if (Math.Abs(mmt.Recoil) <= 0.5f)
                return 0;
            if (mmt.muzzleModType == EMuzzleType.brake || mmt.muzzleModType == EMuzzleType.conpensator)
                return 2;
            return 1;
        }
        return 0;
    }

    private static bool IsRealShoulderButtstock(Stock st)
    {
        ModTemplate? tpl = st.Template;
        if (tpl == null || !tpl.HasShoulderContact)
            return false;

        string cname = (tpl._name ?? string.Empty).ToLowerInvariant();
        if (cname.Contains("sling_adapter") || cname.Contains("sawn_off")
            || cname.Contains("_cheek") || cname.Contains("butt_pad") || cname.Contains("buttpad"))
            return false;

        // Reject bare buffer tubes, adapters, and stripped chassis whose child buttstock slot is empty
        // (verified across all 244 vanilla Stock templates; P90/PS90 use mod_stock_000 only for optional buttpad).
        if (tpl.Recoil > -10.0f && !cname.Contains("p90") && st.Slots != null)
        {
            for (int i = 0; i < st.Slots.Length; i++)
            {
                Slot slot = st.Slots[i];
                string sid = slot?.ID ?? string.Empty;
                bool isButtstockChildSlot = sid.Equals("mod_stock", StringComparison.OrdinalIgnoreCase)
                    || sid.Equals("mod_stock_000", StringComparison.OrdinalIgnoreCase)
                    || sid.Equals("mod_stock_axis", StringComparison.OrdinalIgnoreCase);
                if (isButtstockChildSlot && slot!.ContainedItem == null)
                    return false;
            }
        }

        return true;
    }

    private static bool HasHandguardComboSlots(Slot[]? slots)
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

    private static bool TryFindModBone(ContainerCollectionView ccv, Mod mod, out Transform? bone)
    {
        bone = null;
        try
        {
            // Direct dictionary lookup avoids ContainerCollectionView.GetViewForSlot() Debug.Log spam & LINQ allocs!
            if (mod.CurrentAddress?.Container is Slot parentSlot
                && ccv.ContainerBones != null
                && ccv.ContainerBones.TryGetValue(parentSlot, out ContainerCollectionView.SlotView? sv)
                && sv != null && sv.Bone != null)
            {
                bone = sv.Bone;
                return true;
            }
        }
        catch { }
        return false;
    }
}
