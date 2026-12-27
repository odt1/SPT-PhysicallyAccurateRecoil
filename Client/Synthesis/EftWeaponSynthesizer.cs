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
        public readonly string MuzzleLabel;
        public readonly string StockLabel;
        public readonly string GeometrySource;
        public readonly bool UsedWeaponCustomizerStock;
        public readonly bool UsedWeaponCustomizerGrip;

        public SynthesisDiagnostics(
            string muzzleLabel,
            string stockLabel,
            string geometrySource,
            bool usedWcStock,
            bool usedWcGrip)
        {
            MuzzleLabel = muzzleLabel;
            StockLabel = stockLabel;
            GeometrySource = geometrySource;
            UsedWeaponCustomizerStock = usedWcStock;
            UsedWeaponCustomizerGrip = usedWcGrip;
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
        if (cal.IndexOf("762x39", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "7.62x39 Default", Caliber = cal, BulletMassGrams = 7.9, ProjectileCount = 1, InitialSpeedMps = 715.0, CartridgeWeightKg = 0.016, BulletDiameterMm = 7.92 };
        if (cal.IndexOf("545", StringComparison.OrdinalIgnoreCase) >= 0)
            return new AmmoPhysicsInput { Name = "5.45x39 Default", Caliber = cal, BulletMassGrams = 3.4, ProjectileCount = 1, InitialSpeedMps = 890.0, CartridgeWeightKg = 0.010, BulletDiameterMm = 5.60 };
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

        // 2. Muzzle device tree (OUTERMOST-DEVICE RULE: QD suppressor seals inner brake/comp!)
        MuzzleMod? outermostMuzzle = null;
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
                // Prefer Silencer at same or greater depth; otherwise deepest child in muzzle chain
                bool isSilencer = mm is Silencer;
                bool bestIsSilencer = outermostMuzzle is Silencer;
                if (outermostMuzzle == null
                    || (isSilencer && !bestIsSilencer)
                    || (isSilencer == bestIsSilencer && depth > bestMuzzleDepth))
                {
                    outermostMuzzle = mm;
                    bestMuzzleDepth = depth;
                }
            }
        }

        string muzzleLabel = "Bare";
        mods.MuzzleWeightKg = totalMuzzleTreeWeight;

        if (outermostMuzzle != null && outermostMuzzle.Template is MuzzleModTemplate mmt)
        {
            bool hasSealedInner = muzzleModCount > 1 && outermostMuzzle is Silencer;
            mods.MuzzleSealedAdapterPresent = hasSealedInner;
            mods.MuzzleRecoilPct = SafeMath.FiniteClamp(mmt.Recoil, -35.0, 15.0, 0.0);
            double dburn = SafeMath.FiniteClamp(mmt.DurabilityBurnModificator, 0.5, 2.5, 1.0);
            double heat = SafeMath.FiniteClamp(mmt.HeatFactor, 0.5, 2.0, 1.0);

            if (outermostMuzzle is Silencer || mmt.muzzleModType == EMuzzleType.silencer || mmt.muzzleModType == EMuzzleType.pms)
            {
                bool isFlow = IsFlowThroughSuppressor(mmt);
                mods.MuzzleType = isFlow ? MuzzleType.FlowSuppressor : MuzzleType.Suppressor;
                // Continuous backpressure estimate from EFT DurabilityBurnModificator (1.15..1.80) & HeatFactor (1.03..1.18)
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
                // muzzleCombo (Flash hider / QD mount without suppressor mounted on top)
                mods.MuzzleType = mmt.Recoil <= -7.5f ? MuzzleType.Compensator : MuzzleType.FlashHider;
                muzzleLabel = mods.MuzzleType == MuzzleType.Compensator ? "ComboComp" : "FlashHider";
            }
        }
        else if (barrelIsIntegralSilencer)
        {
            mods.MuzzleType = MuzzleType.Suppressor;
            mods.MuzzleRecoilPct = -12.0;
            mods.MuzzleBackpressure = SafeMath.Clamp((barrelDurabBurn - 1.05) * 0.45 + (barrelHeat - 1.0) * 0.5, 0.12, 0.40);
            muzzleLabel = "IntegralSuppressor";
        }
        else
        {
            mods.MuzzleType = MuzzleType.Bare;
            mods.MuzzleRecoilPct = 0.0;
        }

        // 3. Stock subtree (buffer tube + buttstock + rubber buttpad + Weapon.Folded + HasShoulderContact)
        double stockWeight = 0.0;
        double stockRecoilSum = 0.0;
        bool hasShoulderContactStock = false;
        bool hasBufferTubeAdapter = false;
        bool hasWireOrFoldingStock = false;
        List<Mod> stockSubtreeMods = new List<Mod>(4);

        foreach (Mod m in allMods)
        {
            bool inStockChain = m is Stock || IsUnderParentType<Stock>(m, weapon);
            if (!inStockChain)
                continue;

            stockSubtreeMods.Add(m);
            stockWeight += SafeMath.FiniteClamp(m.Template?.Weight ?? 0.0, 0.0, 3.0, 0.0);
            stockRecoilSum += SafeMath.FiniteClamp(m.Template?.Recoil ?? 0.0, -50.0, 20.0, 0.0);

            if (m.Template != null && m.Template.HasShoulderContact)
                hasShoulderContactStock = true;

            if (m is Stock st)
            {
                string sname = ((st.Template?.Name ?? "") + " " + (st.Template?.ShortName ?? "")).ToLowerInvariant();
                if (sname.Contains("tube") || sname.Contains("ar15") || sname.Contains("m4") || sname.Contains("buffer") || sname.Contains("pt-1") || sname.Contains("pt-3") || sname.Contains("zhukov"))
                    hasBufferTubeAdapter = true;
                if (sname.Contains("wire") || sname.Contains("triangle") || sname.Contains("akms") || sname.Contains("aks74") || sname.Contains("folding") || sname.Contains("skeleton"))
                    hasWireOrFoldingStock = true;
            }
        }

        bool isFolded = false;
        try { isFolded = weapon.Folded; } catch { isFolded = false; }

        // Check for integral-stock rifles (bullpups AUG/MDR/RFB/P90, SKS, Mosin, M700 chassis, VSS, etc.)
        bool hasIntegralStockSlot = HasSlotMatching(weapon, "mod_stock");
        bool hasEffectiveStock;
        if (arch.IsPistol)
        {
            // Stocked pistol (e.g. APB / Glock stock / MP9-like) counts if stock attached and unfolded!
            hasEffectiveStock = !isFolded && stockSubtreeMods.Count > 0 && (hasShoulderContactStock || stockRecoilSum <= -5.0);
        }
        else if (isFolded)
        {
            hasEffectiveStock = false;
        }
        else if (stockSubtreeMods.Count > 0)
        {
            // Reject bare buffer tube with no buttstock (Colt tube alone has Recoil=-1%)
            hasEffectiveStock = (hasShoulderContactStock && stockRecoilSum <= -4.0) || stockRecoilSum <= -6.0;
        }
        else
        {
            // If weapon has NO mod_stock slot at all (integral bullpup/chassis), it has an integral stock!
            hasEffectiveStock = !hasIntegralStockSlot;
            if (hasEffectiveStock)
                stockRecoilSum = -22.0;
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

        // 4. Foregrip, Handguard, & Gas Block (with heavy AK gas-tube handguard disambiguation!)
        Foregrip? foregripMod = null;
        Handguard? handguardMod = null;
        double foregripRec = 0.0;
        double gasBlockRec = 0.0;

        foreach (Mod m in allMods)
        {
            if (m is Foregrip fg)
            {
                foregripMod = fg;
                foregripRec += SafeMath.FiniteClamp(fg.Template?.Recoil ?? 0.0, -15.0, 10.0, 0.0);
            }
            else if (m is Handguard hg)
            {
                handguardMod = hg;
            }
            else if (m is Gasblock gb)
            {
                double gbWt = SafeMath.FiniteClamp(gb.Template?.Weight ?? 0.10, 0.01, 2.0, 0.10);
                bool hasChildModSlots = gb.Slots != null && gb.Slots.Length > 0;
                // Only lightweight true gas blocks (e.g. AR-15 JPGS5B 0.064 kg) cut BCG gas drive;
                // heavy AK handguard+gas-tube combos (VS-33c 0.385 kg, Troy 0.55 kg) are handguards, not gas regulators!
                if (gbWt < 0.20 && !hasChildModSlots)
                {
                    gasBlockRec += SafeMath.FiniteClamp(gb.Template?.Recoil ?? 0.0, -10.0, 5.0, 0.0);
                }
            }
        }

        mods.ForegripRecoilPct = foregripRec;
        mods.GasBlockRecoilPct = gasBlockRec;

        // Default support-hand reach from handguard/barrel before 3D bone measurement
        double fallbackReachM = arch.IsPistol ? 0.14 : SafeMath.Clamp(0.18 + (estBarrelIn / 16.0) * 0.10, 0.18, 0.38);
        if (handguardMod?.Template != null)
        {
            int hgExtra = Math.Max(0, handguardMod.Template.ExtraSizeLeft);
            fallbackReachM = SafeMath.Clamp(0.22 + hgExtra * 0.055, 0.19, 0.42);
        }
        mods.HandguardReachM = fallbackReachM;

        // 5. Live Rigid-Body 3D Geometry + com.tyfon.weaponcustomizer Grip & Stock Bone Integration!
        // Measure strictly in HandsContainer.Weapon local space (rigid gun mesh), NOT WeaponRootAnim,
        // so draw/holster animations and RibcageScale FOV adjustments never corrupt lengths!
        string geoSource = "Template";
        bool usedWcStock = false;
        bool usedWcGrip = false;

        try
        {
            Transform? weaponTf = pwa?.HandsContainer?.Weapon;
            Transform? fireport = pwa?.HandsContainer?.Fireport;
            ContainerCollectionView? ccv = firearmController?.CCV;

            if (weaponTf != null && fireport != null && fireport.IsChildOf(weaponTf))
            {
                // Derive rigid forward & up axes inside weaponTf local space from Fireport
                Vector3 fwdLocal = weaponTf.InverseTransformDirection(-fireport.up);
                if (fwdLocal.sqrMagnitude < 1e-4f) fwdLocal = new Vector3(0f, -1f, 0f);
                else fwdLocal.Normalize();

                Vector3 upLocal = weaponTf.InverseTransformDirection(fireport.forward);
                if (upLocal.sqrMagnitude < 1e-4f) upLocal = new Vector3(0f, 0f, 1f);
                else upLocal.Normalize();

                Vector3 fireportLocal = weaponTf.InverseTransformPoint(fireport.position);
                double muzzleAheadOfRoot = Vector3.Dot(fireportLocal, fwdLocal);

                bool unstockedPistol = arch.IsPistol && !hasEffectiveStock;
                double pivotBehindRoot = unstockedPistol
                    ? 0.08
                    : (hasEffectiveStock
                        ? SafeMath.Clamp(Math.Abs(pwa!.HandsContainer.RecoilPivot.y), 0.16, 0.34)
                        : 0.10);

                double measuredMuzzleDist = muzzleAheadOfRoot + pivotBehindRoot;
                double minValidMuzzle = unstockedPistol ? 0.14 : 0.28;
                double maxValidMuzzle = unstockedPistol ? 0.55 : 1.55;

                if (muzzleAheadOfRoot > 0.05 && measuredMuzzleDist >= minValidMuzzle && measuredMuzzleDist <= maxValidMuzzle)
                {
                    mods.MeasuredMuzzleDistM = measuredMuzzleDist;
                    geoSource = "3D-Weapon";

                    if (ccv != null)
                    {
                        // A. Live Foregrip 3D reach in rigid weaponTf space (includes WeaponCustomizer rail slide!)
                        if (foregripMod != null && TryFindModBone(ccv, foregripMod, out Transform? gripBone)
                            && gripBone != null && gripBone.IsChildOf(weaponTf))
                        {
                            Vector3 gripLocal = weaponTf.InverseTransformPoint(gripBone.position);
                            double axialGripM = Vector3.Dot(gripLocal, fwdLocal);
                            if (axialGripM > -0.05 && axialGripM < muzzleAheadOfRoot + 0.05)
                            {
                                double maxReach = Math.Max(0.20, Math.Min(0.48, measuredMuzzleDist - 0.08));
                                double liveReachM = SafeMath.Clamp(axialGripM + 0.14, 0.14, maxReach);
                                mods.HandguardReachM = liveReachM;
                                usedWcGrip = WeaponCustomizerBridge.TryGetWorldDelta(gripBone, out _);
                                mods.HasCustomForegripReach = usedWcGrip;
                                if (usedWcGrip)
                                    geoSource += "+WC-Grip";
                            }
                        }

                        // B. WeaponCustomizer Stock bone delta projected into rigid weaponTf space
                        if (hasEffectiveStock && stockSubtreeMods.Count > 0)
                        {
                            Vector3 totalStockLocalDelta = Vector3.zero;
                            for (int i = 0; i < stockSubtreeMods.Count; i++)
                            {
                                if (TryFindModBone(ccv, stockSubtreeMods[i], out Transform? stockBone)
                                    && stockBone != null && stockBone.IsChildOf(weaponTf)
                                    && WeaponCustomizerBridge.TryGetWorldDelta(stockBone, out Vector3 worldDelta))
                                {
                                    totalStockLocalDelta += weaponTf.InverseTransformVector(worldDelta);
                                    usedWcStock = true;
                                }
                            }

                            if (usedWcStock)
                            {
                                // Rearward extension = -Dot(delta, fwdLocal) > 0; upward comb raise = +Dot(delta, upLocal) > 0
                                mods.StockAxialDeltaM = SafeMath.Clamp(-Vector3.Dot(totalStockLocalDelta, fwdLocal), -0.08, 0.10);
                                mods.StockVerticalDeltaM = SafeMath.Clamp(Vector3.Dot(totalStockLocalDelta, upLocal), -0.018, 0.015);
                                geoSource += "+WC-Stock";
                            }
                        }
                    }
                }
            }
        }
        catch
        {
            geoSource = "Template(Fallback)";
        }

        // 6. Live magazine ammo weight (optional inertia split; TotalWeaponWeightKg already includes it!)
        try
        {
            Magazine? mag = weapon.GetCurrentMagazine();
            if (mag != null)
            {
                int rounds = mag.Count;
                mods.AmmoMassKg = SafeMath.Clamp(rounds * ammo.CartridgeWeightKg, 0.0, 4.5);
            }
        }
        catch
        {
            mods.AmmoMassKg = 0.0;
        }

        var diag = new SynthesisDiagnostics(muzzleLabel, stockLabel, geoSource, usedWcStock, usedWcGrip);
        return (arch, ammo, mods, diag);
    }

    private static bool IsFlowThroughSuppressor(MuzzleModTemplate mmt)
    {
        string text = ((mmt.Name ?? "") + " " + (mmt.ShortName ?? "")).ToLowerInvariant();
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

    private static bool IsUnderParentType<T>(Item item, Weapon rootWeapon) where T : Item
    {
        int guard = 0;
        Item? cur = item;
        while (guard < 12 && cur != null && !ReferenceEquals(cur, rootWeapon))
        {
            ItemAddress? addr = cur.CurrentAddress;
            if (addr == null)
                break;
            Item? parent = addr.Container?.ParentItem;
            if (parent == null)
                break;
            if (parent is T)
                return true;
            cur = parent;
            guard++;
        }
        return false;
    }

    private static bool HasSlotMatching(Weapon weapon, string slotSubstr)
    {
        try
        {
            Slot[]? slots = weapon.Slots;
            if (slots == null) return false;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i]?.ID != null && slots[i].ID.IndexOf(slotSubstr, StringComparison.OrdinalIgnoreCase) >= 0)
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
            if (mod.CurrentAddress?.Container is Slot parentSlot)
            {
                ContainerCollectionView.SlotView? sv = ccv.GetViewForSlot(parentSlot);
                if (sv != null && sv.Bone != null)
                {
                    bone = sv.Bone;
                    return true;
                }
            }
        }
        catch { }
        return false;
    }
}
