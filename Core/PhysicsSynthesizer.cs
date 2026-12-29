using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Layer 1: Slot-aware SI weapon physics synthesizer.
/// Maps real cartridge ballistics, component masses, 3D rotational inertia tensor, gas-only muzzle
/// devices, stock geometry, WeaponCustomizer bone deltas, ergonomics, and operating action into
/// physically bounded SI parameters with safe fallbacks for any modded/unknown item.
/// </summary>
public static class PhysicsSynthesizer
{
    public const double DefaultErgoInfluenceHalfSpan = 0.04;
    private const double MuzzleBrakeMaxGasCut = 0.87;
    private const double CompensatorMaxPortFrac = 0.014;
    private const double SuppressorMaxGasCut = 0.50;
    private const double StockBaseQuality = 0.79;
    private const double StockBoreTrimGain = 0.28;
    private const double ForegripRecoilGain = 1.95;
    private const double GasBlockMaxBcgCut = 0.32;
    private const double WcMaxStockAxialM = 0.10;
    private const double WcMaxStockVerticalM = 0.015;

    public static WeaponPhysicsSnapshot Synthesize(
        WeaponArchetype spec,
        AmmoPhysicsInput ammo,
        WeaponModInput mods,
        AdvancedMultipliers? mult = null)
    {
        spec ??= new WeaponArchetype();
        ammo ??= new AmmoPhysicsInput();
        mods ??= new WeaponModInput();
        mult ??= AdvancedMultipliers.Identity;

        double globalScale = SafeMath.FiniteClamp(mult.GlobalRecoilScale, 0.05, 3.0, 1.0);
        double brakeScale = SafeMath.FiniteClamp(mult.MuzzleBrakeScale, 0.0, 2.0, 1.0);
        double compScale = brakeScale;
        double bpScale = SafeMath.FiniteClamp(mult.SuppressorBackpressureScale, 0.0, 2.0, 1.0);
        double bcgScale = SafeMath.FiniteClamp(mult.BcgImpulseScale, 0.0, 2.5, 1.0);
        double stockScale = SafeMath.FiniteClamp(mult.StockCouplingScale, 0.2, 2.0, 1.0);
        double gripScale = SafeMath.FiniteClamp(mult.ForegripLeverageScale, 0.2, 2.5, 1.0);
        double poseInf = SafeMath.FiniteClamp(mult.GripPoseInfluence, 0.0, 2.0, 1.0);
        double balanceScale = SafeMath.FiniteClamp(mult.StandingBalanceScale, 0.0, 2.0, 1.0);
        double boreComScale = balanceScale;
        double supportArmScale = SafeMath.FiniteClamp(mult.SupportArmBiomechScale, 0.0, 2.0, 1.0);
        double wcInfluence = SafeMath.FiniteClamp(mult.WeaponCustomizerInfluence, 0.0, 1.5, 1.0);
        double parity = SafeMath.FiniteClamp(mult.PartParityScale, 0.0, 1.5, 1.0);

        // 1. Mass & Barrel Geometry (strict conservation, safe bounds for any modded item; 1.8" floor preserves 2.0" Rhino 200DS)
        double barrelIn = SafeMath.FiniteClamp(mods.BarrelLengthIn, 1.8, 36.0, 14.5);
        double presetBarrelIn = SafeMath.FiniteClamp(mods.PresetBarrelLengthIn, 1.8, 36.0, barrelIn);
        double refBarrelIn = SafeMath.FiniteClamp(mods.RefBarrelLengthIn, 1.8, 36.0, 16.0);
        double sliderRatio = barrelIn / Math.Max(1.0, presetBarrelIn);

        double baseBarrelWt = SafeMath.FiniteClamp(mods.BarrelWeightKg, 0.05, 8.0, 0.50);
        double effBarrelWt = mods.UseDirectLiveTotals
            ? baseBarrelWt
            : Math.Max(0.08, baseBarrelWt * Math.Pow(sliderRatio, 0.85));

        double muzzleWt = SafeMath.FiniteClamp(mods.MuzzleWeightKg, 0.0, 2.5, 0.05);
        bool hasStock = mods.StockType != StockType.FoldedOrNone;
        bool unstockedPistol = spec.IsPistol && !hasStock;
        double stockWt = hasStock ? SafeMath.FiniteClamp(mods.StockWeightKg, 0.0, 4.0, 0.50) : 0.0;
        double handguardWt = !unstockedPistol ? SafeMath.FiniteClamp(mods.HandguardWeightKg, 0.0, 3.0, 0.0) : 0.0;
        double frontAccWt = !unstockedPistol ? SafeMath.FiniteClamp(mods.FrontAccessoryWeightKg, 0.0, 4.0, 0.0) : 0.0;
        int frontAccCount = !unstockedPistol ? Math.Max(0, mods.FrontAccessoryCount) : 0;
        double bipodWt = !unstockedPistol ? SafeMath.FiniteClamp(mods.BipodWeightKg, 0.0, 2.5, 0.0) : 0.0;
        double opticWt = !unstockedPistol ? SafeMath.FiniteClamp(mods.OpticWeightKg, 0.0, 3.5, 0.0) : 0.0;
        double ammoMassKg = SafeMath.FiniteClamp(mods.AmmoMassKg, 0.0, 5.0, 0.0);

        double coreMassKg;
        double weaponMassKg;
        if (mods.UseDirectLiveTotals && SafeMath.IsFinite(mods.TotalWeaponWeightKg) && mods.TotalWeaponWeightKg > 0.25)
        {
            weaponMassKg = SafeMath.Clamp(mods.TotalWeaponWeightKg, 0.45, 30.0);
            double nonCore = effBarrelWt + muzzleWt + stockWt + ammoMassKg;
            double avail = Math.Max(0.0, weaponMassKg - nonCore - 0.25);
            handguardWt = Math.Min(handguardWt, avail);
            avail = Math.Max(0.0, avail - handguardWt);
            bipodWt = Math.Min(bipodWt, avail);
            avail = Math.Max(0.0, avail - bipodWt);
            frontAccWt = Math.Min(frontAccWt, avail);
            avail = Math.Max(0.0, avail - frontAccWt);
            opticWt = Math.Min(opticWt, avail);
            coreMassKg = Math.Max(0.25, weaponMassKg - nonCore - handguardWt - bipodWt - frontAccWt - opticWt);
        }
        else
        {
            coreMassKg = Math.Max(0.30, SafeMath.FiniteClamp(mods.ChassisMassKg, 0.30, 20.0, 1.50));
            double removable = Math.Max(0.0, coreMassKg - 0.25);
            double takeHg = Math.Min(handguardWt, removable);
            coreMassKg -= takeHg;
            removable = Math.Max(0.0, coreMassKg - 0.25);
            double takeBip = Math.Min(bipodWt, removable);
            coreMassKg -= takeBip;
            removable = Math.Max(0.0, coreMassKg - 0.25);
            double takeAcc = Math.Min(frontAccWt, removable);
            coreMassKg -= takeAcc;
            removable = Math.Max(0.0, coreMassKg - 0.25);
            double takeOpt = Math.Min(opticWt, removable);
            coreMassKg -= takeOpt;
            weaponMassKg = Math.Max(0.45, coreMassKg + handguardWt + bipodWt + frontAccWt + opticWt + effBarrelWt + muzzleWt + stockWt + ammoMassKg);
        }

        // 2. Condition-Gated Ammo Sanitizer & First-Principles Interior-Ballistics Muzzle Velocity
        // Derived from cartridge baseline velocity and actual barrel length relative to the caliber's SAAMI/CIP
        // test barrel (100% immune to arbitrary BSG/ItemPropertyBackport/mod barrel Velocity% RPG buffs & nerfs).
        SanitizedAmmoResult san = ammo.EvaluateSanitized();
        double rawAmmoVel = SafeMath.FiniteClamp(ammo.InitialSpeedMps, 40.0, 1800.0, 400.0);
        double baseAmmoVel = san.EffectiveVelocityMps > 0.0 ? san.EffectiveVelocityMps : rawAmmoVel;
        bool hasCalSpec = BallisticCatalog.TryGetSpec(ammo.Caliber, out CaliberSpec calSpec);
        bool isSmoothbore = ammo.IsShotgunCaliber() || spec.IsSmoothbore;
        double actualV = BallisticCatalog.ComputePhysicalMuzzleVelocity(
            baseAmmoVel, barrelIn, refBarrelIn, isSmoothbore, hasCalSpec, in calSpec);

        double testBarrelIn = (hasCalSpec && calSpec.TestBarrelIn > 1.0)
            ? calSpec.TestBarrelIn
            : refBarrelIn;
        double uncorkRatio = barrelIn / Math.Max(1.0, testBarrelIn);

        // 3. Bullet + Propellant Gas Momentum (decoupled axial gas impulse vs isotropic blast concussion)
        double mB = san.EjectaKg;
        double mP = san.PowderKg;
        double pBullet = mB * actualV;

        double baseVGas;
        if (isSmoothbore)
        {
            baseVGas = 1220.0;
        }
        else
        {
            double velT = SafeMath.Clamp((baseAmmoVel - 320.0) / 530.0, 0.0, 1.0);
            baseVGas = 1080.0 + 400.0 * velT;
        }

        // Axial propellant gas momentum rises modestly on shorter barrels (higher uncorking pressure) without
        // ever making a sawed-down barrel exceed a full-length barrel in total bullet+gas recoil momentum,
        // while isotropic muzzle blast concussion intensifies sharply as uncorkRatio drops below TestBarrelIn.
        double gasAxialMult = SafeMath.Clamp(Math.Pow(uncorkRatio, -0.14), 0.88, 1.15);
        double blastUncorkMult = SafeMath.Clamp(Math.Pow(uncorkRatio, -0.32), 0.82, 1.48);

        double pGasRaw = mP * baseVGas * gasAxialMult;
        double pRawTotal = Math.Max(1e-6, pBullet + pGasRaw);

        // 4. Rotational Inertia Tensor I = sum(m_i * r_i^2) + WeaponCustomizer Stock Axial Delta
        double barrelLenM = barrelIn * 0.0254;
        double stockAxialDeltaM = hasStock
            ? SafeMath.FiniteClamp(mods.StockAxialDeltaM, -WcMaxStockAxialM * 0.8, WcMaxStockAxialM, 0.0) * wcInfluence
            : 0.0;
        double stockVerticalDeltaM = hasStock
            ? SafeMath.FiniteClamp(mods.StockVerticalDeltaM, -WcMaxStockVerticalM * 1.2, WcMaxStockVerticalM, 0.0) * wcInfluence
            : 0.0;

        double defaultLopM = spec.IsBullpup
            ? SupportArmBiomechanics.DefaultBullpupLopM
            : SupportArmBiomechanics.DefaultConventionalLopM;
        bool usedMeasured3DLop = hasStock
            && SafeMath.IsFinite(mods.MeasuredLopM) && mods.MeasuredLopM >= 0.16 && mods.MeasuredLopM <= 0.46;
        double baseLopM = usedMeasured3DLop ? mods.MeasuredLopM : defaultLopM;
        double effectiveLopM = hasStock
            ? SafeMath.Clamp(baseLopM + stockAxialDeltaM, 0.16, 0.46)
            : 0.0;
        double lopPivotDeltaM = hasStock
            ? SafeMath.Clamp(effectiveLopM - defaultLopM, -0.14, 0.14)
            : 0.0;

        double slotButtpadShift = (hasStock && !spec.IsBullpup) ? 0.04 : 0.0;
        double defaultMuzzleDistM = unstockedPistol
            ? (0.12 + barrelLenM)
            : (hasStock ? (0.34 + slotButtpadShift + barrelLenM) : (0.14 + barrelLenM * 0.85));

        double muzzleDistM = (mods.MeasuredMuzzleDistM >= 0.12 && mods.MeasuredMuzzleDistM <= 1.90 && SafeMath.IsFinite(mods.MeasuredMuzzleDistM))
            ? mods.MeasuredMuzzleDistM + stockAxialDeltaM
            : defaultMuzzleDistM + lopPivotDeltaM;
        muzzleDistM = SafeMath.Clamp(muzzleDistM, 0.12, 1.90);

        double iPitch;
        double iYaw;
        double iRoll;
        double standingCantileverNm = 0.0;
        double standingOverload = 0.0;
        double railClutterLoad = 0.0;
        double comXMeters = 0.0;
        double comYMeters = 0.0;
        double comZMeters = 0.0;
        double scaledAboveBoreMy = 0.0;
        double scaledAboveBoreMyy = 0.0;
        double scaledAboveBoreMassKg = 0.0;
        double scaledOffAxisMassKg = 0.0;
        double scaledSideRailMx = 0.0;
        bool usedMeasured3DMass = false;
        double baseInlineOffsetEst = SafeMath.FiniteClamp(spec.BoreOffsetInlineM, 0.005, 0.065, 0.019);
        double yPivotEst = -(unstockedPistol
            ? (baseInlineOffsetEst + 0.020)
            : (hasStock ? baseInlineOffsetEst : (baseInlineOffsetEst + 0.022)));

        if (unstockedPistol)
        {
            double rCore = 0.07;
            double rBarrel = 0.12 + barrelLenM * 0.4;
            if (mods.Mass3D.HasMeasured3D)
            {
                usedMeasured3DMass = true;
                MassDistribution3D m3 = mods.Mass3D;
                double fixedBudget = Math.Max(0.0, weaponMassKg - ammoMassKg - 0.20);
                double modScale = m3.FixedModMassKg > fixedBudget && m3.FixedModMassKg > 1e-4
                    ? (fixedBudget / m3.FixedModMassKg)
                    : 1.0;
                double scaledModMass = m3.FixedModMassKg * modScale;
                scaledSideRailMx = m3.SideRailMx * modScale;
                double remCore = Math.Max(0.20, weaponMassKg - scaledModMass - ammoMassKg);
                double xCore = m3.HasMeasuredReceiver ? SafeMath.FiniteClamp(m3.ReceiverX, -0.06, 0.06, 0.0) : 0.0;
                double yCore = m3.HasMeasuredReceiver ? SafeMath.FiniteClamp(m3.ReceiverY, -0.10, 0.10, -0.024) : -0.024;
                double zCore = SafeMath.FiniteClamp(m3.ReceiverZ, 0.04, 0.16, rCore);

                double totMx = m3.SumMx * modScale + remCore * xCore + ammoMassKg * m3.MagX;
                double totMy = m3.SumMy * modScale + remCore * yCore + ammoMassKg * m3.MagY;
                double totMz = m3.SumMz * modScale + remCore * zCore + ammoMassKg * m3.MagZ;
                double totMxx = m3.SumMxx * modScale + remCore * (xCore * xCore) + ammoMassKg * (m3.MagX * m3.MagX);
                double totMyy = m3.SumMyy * modScale + remCore * (yCore * yCore) + ammoMassKg * (m3.MagY * m3.MagY);
                double totMzz = m3.SumMzz * modScale + remCore * (zCore * zCore + 0.003) + ammoMassKg * (m3.MagZ * m3.MagZ);

                comXMeters = SafeMath.Clamp(totMx / weaponMassKg, -0.10, 0.10);
                comYMeters = SafeMath.Clamp(totMy / weaponMassKg, -0.15, 0.20);
                comZMeters = SafeMath.Clamp(totMz / weaponMassKg, 0.02, 0.45);
                double yTerm = Math.Max(0.0, totMyy - 2.0 * yPivotEst * totMy + weaponMassKg * yPivotEst * yPivotEst);
                iPitch = SafeMath.Clamp(totMzz + yTerm, 0.004, 2.0);
                iYaw = SafeMath.Clamp((totMzz + totMxx) * 1.04, 0.004, 2.0);
                iRoll = SafeMath.Clamp(totMxx + yTerm + weaponMassKg * 0.0012, 0.0015, 0.5);
            }
            else
            {
                comYMeters = (coreMassKg * -0.024 + ammoMassKg * -0.055) / weaponMassKg;
                comZMeters = (coreMassKg * rCore + effBarrelWt * rBarrel + muzzleWt * muzzleDistM + ammoMassKg * 0.03) / weaponMassKg;
                iPitch = coreMassKg * (rCore * rCore + 0.004)
                       + effBarrelWt * (rBarrel * rBarrel)
                       + muzzleWt * (muzzleDistM * muzzleDistM)
                       + ammoMassKg * (0.03 * 0.03);
                iYaw = iPitch * 1.05;
                iRoll = Math.Max(0.002, weaponMassKg * 0.0018);
            }
        }
        else
        {
            double pivotShift = (mods.Mass3D.HasMeasured3D && usedMeasured3DLop)
                ? stockAxialDeltaM
                : lopPivotDeltaM;
            double slotPivot = pivotShift + slotButtpadShift;
            bool bullpupRig = spec.IsBullpup && hasStock;
            double rStock = Math.Max(0.03, (hasStock ? 0.12 : 0.04) + pivotShift * 0.35);
            double rCore = Math.Max(0.08, (bullpupRig ? 0.245 : (hasStock ? 0.30 : 0.15)) + slotPivot);
            double coreDistTerm = bullpupRig ? 0.032 : 0.014;
            double rOptic = Math.Max(0.09, rCore + 0.02);
            double rMag = Math.Max(0.08, (bullpupRig ? 0.17 : (hasStock ? 0.34 : 0.16)) + slotPivot);
            double maxPhysReachPre = Math.Max(0.24, Math.Min(0.52, muzzleDistM - 0.05));
            double hgReachEst = SafeMath.FiniteClamp(mods.HandguardReachM, 0.14, maxPhysReachPre, 0.28);
            double rHandguard = Math.Max(0.14, (bullpupRig ? (0.28 + 0.45 * hgReachEst) : (hasStock ? (0.35 + 0.55 * hgReachEst) : (0.16 + 0.50 * hgReachEst))) + slotPivot);
            double rFrontAcc = SafeMath.Clamp(rHandguard + 0.10, rCore + 0.14, muzzleDistM);
            double rBarrel = Math.Max(0.12, (bullpupRig ? (0.28 + barrelLenM * 0.48) : (hasStock ? (0.36 + barrelLenM * 0.5) : (0.18 + barrelLenM * 0.5))) + slotPivot);
            double rBipod = SafeMath.Clamp(rBarrel + 0.08, rHandguard + 0.08, muzzleDistM);

            if (mods.Mass3D.HasMeasured3D)
            {
                usedMeasured3DMass = true;
                MassDistribution3D m3 = mods.Mass3D;
                double fixedBudget = Math.Max(0.0, weaponMassKg - ammoMassKg - 0.25);
                double modScale = m3.FixedModMassKg > fixedBudget && m3.FixedModMassKg > 1e-4
                    ? (fixedBudget / m3.FixedModMassKg)
                    : 1.0;
                double scaledModMass = m3.FixedModMassKg * modScale;
                scaledAboveBoreMy = m3.AboveBoreMy * modScale;
                scaledAboveBoreMassKg = m3.AboveBoreMassKg * modScale;
                scaledOffAxisMassKg = m3.OffAxisMassKg * modScale;
                scaledSideRailMx = m3.SideRailMx * modScale;
                scaledAboveBoreMyy = m3.AboveBoreMyy > 0.0
                    ? (m3.AboveBoreMyy * modScale)
                    : ((scaledAboveBoreMassKg > 0.05 && scaledAboveBoreMy > 0.0)
                        ? ((scaledAboveBoreMy * scaledAboveBoreMy) / scaledAboveBoreMassKg)
                        : 0.0);
                double remCore = Math.Max(0.25, weaponMassKg - scaledModMass - ammoMassKg);

                double xCore = m3.HasMeasuredReceiver ? SafeMath.FiniteClamp(m3.ReceiverX, -0.08, 0.08, 0.0) : 0.0;
                double yCore = m3.HasMeasuredReceiver ? SafeMath.FiniteClamp(m3.ReceiverY, -0.12, 0.12, -0.015) : -0.015;
                double zCore = Math.Max(0.08, SafeMath.FiniteClamp(m3.ReceiverZ, 0.08, 0.70, rCore) + pivotShift);
                double zMag = Math.Max(0.06, m3.MagZ + pivotShift);

                double modMz = m3.SumMz * modScale + scaledModMass * pivotShift;
                double modMzz = m3.SumMzz * modScale
                    + 2.0 * pivotShift * (m3.SumMz * modScale)
                    + scaledModMass * (pivotShift * pivotShift);

                double totMx = m3.SumMx * modScale + remCore * xCore + ammoMassKg * m3.MagX;
                double totMy = m3.SumMy * modScale + remCore * yCore + ammoMassKg * m3.MagY;
                double totMz = modMz + remCore * zCore + ammoMassKg * zMag;
                double totMxx = m3.SumMxx * modScale + remCore * (xCore * xCore) + ammoMassKg * (m3.MagX * m3.MagX);
                double totMyy = m3.SumMyy * modScale + remCore * (yCore * yCore) + ammoMassKg * (m3.MagY * m3.MagY);
                double totMzz = modMzz + remCore * (zCore * zCore + coreDistTerm) + ammoMassKg * (zMag * zMag + 0.002);

                comXMeters = SafeMath.Clamp(totMx / weaponMassKg, -0.15, 0.15);
                comYMeters = SafeMath.Clamp(totMy / weaponMassKg, -0.25, 0.30);
                comZMeters = SafeMath.Clamp(totMz / weaponMassKg, 0.06, 1.35);

                double yTerm = Math.Max(0.0, totMyy - 2.0 * yPivotEst * totMy + weaponMassKg * yPivotEst * yPivotEst);
                double rodSpread = effBarrelWt * (barrelLenM * barrelLenM) / 12.0 + handguardWt * 0.008;
                iPitch = totMzz + yTerm + rodSpread;
                iYaw = (totMzz + totMxx + rodSpread) * 1.05;
                iRoll = Math.Max(0.006, totMxx + yTerm + weaponMassKg * 0.0020 + opticWt * 0.0035 + frontAccWt * 0.0035);
            }
            else
            {
                double yOptic = 0.072 + Math.Min(0.075, Math.Max(0.0, opticWt - 0.70) * 0.032);
                double yStock = -0.020;
                double yCore = -0.015;
                double yHg = -0.008;
                double yMag = -0.085;
                double yBipod = -0.055;
                double yFrontAcc = 0.005;
                double xFrontAcc = 0.044;

                double totMy = stockWt * yStock + coreMassKg * yCore + opticWt * yOptic
                    + handguardWt * yHg + bipodWt * yBipod + frontAccWt * yFrontAcc + ammoMassKg * yMag;
                double totMz = stockWt * rStock + coreMassKg * rCore + opticWt * rOptic
                    + handguardWt * rHandguard + bipodWt * rBipod + frontAccWt * rFrontAcc
                    + ammoMassKg * rMag + effBarrelWt * rBarrel + muzzleWt * muzzleDistM;
                double totMyy = stockWt * (yStock * yStock) + coreMassKg * (yCore * yCore) + opticWt * (yOptic * yOptic)
                    + handguardWt * (yHg * yHg) + bipodWt * (yBipod * yBipod) + frontAccWt * (yFrontAcc * yFrontAcc)
                    + ammoMassKg * (yMag * yMag);
                double totMxx = frontAccWt * (xFrontAcc * xFrontAcc);

                comXMeters = 0.0;
                comYMeters = SafeMath.Clamp(totMy / weaponMassKg, -0.25, 0.30);
                comZMeters = SafeMath.Clamp(totMz / weaponMassKg, 0.06, 1.35);

                double yTerm = Math.Max(0.0, totMyy - 2.0 * yPivotEst * totMy + weaponMassKg * yPivotEst * yPivotEst);
                iPitch = stockWt * (rStock * rStock + 0.005)
                       + coreMassKg * (rCore * rCore + coreDistTerm)
                       + opticWt * (rOptic * rOptic + 0.005)
                       + handguardWt * (rHandguard * rHandguard + 0.008)
                       + bipodWt * (rBipod * rBipod + 0.004)
                       + frontAccWt * (rFrontAcc * rFrontAcc + 0.004)
                       + ammoMassKg * (rMag * rMag)
                       + effBarrelWt * (rBarrel * rBarrel + (barrelLenM * barrelLenM) / 12.0)
                       + muzzleWt * (muzzleDistM * muzzleDistM)
                       + yTerm;
                iYaw = iPitch * 1.07 + totMxx;
                iRoll = Math.Max(0.006, totMxx + yTerm + weaponMassKg * 0.0022 + opticWt * 0.004 + frontAccWt * 0.004);
            }

            // Always compute real physical standing gravity cantilever torque (N*m) for stamina & diagnostics,
            // even when StandingBalanceScale == 0 disables offhand recoil overload penalties.
            standingCantileverNm = 9.81 * weaponMassKg * comZMeters;

            if (balanceScale > 1e-4)
            {
                double excessTorqueNm = Math.Max(0.0, standingCantileverNm - 30.0);
                double torqueOverload = excessTorqueNm / 65.0;
                double massOverload = Math.Max(0.0, weaponMassKg - 6.0) / 16.0;
                standingOverload = SafeMath.Clamp((torqueOverload + massOverload) * balanceScale, 0.0, 0.90);

                double effOffAxisKg = usedMeasured3DMass
                    ? Math.Max(frontAccWt, scaledOffAxisMassKg)
                    : frontAccWt;
                double excessFrontKg = Math.Max(0.0, effOffAxisKg - 0.30);
                int excessFrontCnt = Math.Max(0, frontAccCount - 1);
                railClutterLoad = SafeMath.Clamp(
                    (excessFrontKg * 0.38 + excessFrontCnt * 0.036) * balanceScale,
                    0.0, 0.42);
            }
        }
        iPitch = SafeMath.Clamp(iPitch, 0.004, 15.0);
        iYaw = SafeMath.Clamp(iYaw, 0.004, 15.0);
        iRoll = SafeMath.Clamp(iRoll, 0.0015, 2.0);

        // 5. Slot-Aware Muzzle Device Physics (strictly gas-only; Pure Sim parity=0 uses physical class baseline!)
        double rawMuzzleMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.MuzzleRecoilPct, -45.0, 20.0, 0.0)) / 100.0;
        double pureMuzzleRef = mods.MuzzleType switch
        {
            MuzzleType.FlashHider => 0.02,
            MuzzleType.MuzzleBrake => 0.09,
            MuzzleType.Compensator => 0.07,
            MuzzleType.Suppressor => 0.09,
            MuzzleType.FlowSuppressor => 0.09,
            MuzzleType.BlastDiffuser => 0.04,
            _ => 0.0,
        };
        double muzzleMag = parity * rawMuzzleMag + Math.Max(0.0, 1.0 - parity) * pureMuzzleRef;

        double brakeGasEff = 0.0;
        double compPortFrac = 0.0;
        double backpressure = SafeMath.FiniteClamp(mods.MuzzleBackpressure, 0.0, 0.80, 0.0);
        double blastConcussion = blastUncorkMult * (pGasRaw / Math.Max(0.5, pRawTotal));

        switch (mods.MuzzleType)
        {
            case MuzzleType.FlashHider:
                brakeGasEff = Math.Min(0.10, muzzleMag * 0.80);
                blastConcussion *= 0.88;
                break;
            case MuzzleType.MuzzleBrake:
                // Massive swept-back anti-materiel brakes (.408 CT, .50 BMG, 25x59mm: pGasRaw >= 10 N*s, >= 200 g)
                // redirect high-pressure propellant gas >110 deg rearward, achieving higher net gas momentum
                // cancellation than compact 90-deg carbine side-baffle brakes.
                double amrBrakeBlend = SupportArmBiomechanics.SmoothStep01((pGasRaw - 8.0) / 8.0)
                    * SupportArmBiomechanics.SmoothStep01((muzzleWt - 0.16) / 0.16);
                double effBrakeMaxCut = MuzzleBrakeMaxGasCut + 0.13 * amrBrakeBlend;
                // Smooth Hill ramp keeps MuzzleBrake axial gas deflection strictly >= Compensator and Suppressor
                // across -4%..-15% while separating modest OEM/WWII slotted brakes (-5% ~29%, -7% ~37%, e.g.
                // SVT-40 / AVT-40 / AK-74M) from multi-baffle competition tank brakes (-11.5%..14% ~65-75%,
                // e.g. DTK-1 / JP Tactical / RRD-4C) and massive swept-back AMR brakes (via amrBrakeBlend).
                double brakeFloor = Math.Min(0.250 + 0.130 * amrBrakeBlend, effBrakeMaxCut);
                double brakeRatio = Math.Max(0.0, muzzleMag) / 0.099;
                double brakePow = Math.Pow(brakeRatio, 4.0);
                double brakeHill = brakePow / (1.0 + brakePow);
                double amrCurve = 1.0 - Math.Exp(-muzzleMag / 0.078);
                double effBrakeCurve = brakeHill + (amrCurve - brakeHill) * amrBrakeBlend;
                brakeGasEff = brakeFloor + (effBrakeMaxCut - brakeFloor) * effBrakeCurve;
                // Pure side-baffle brakes vent symmetrically left/right with minimal vertical jetting compared to
                // dedicated top-port Compensators, avoiding phantom anti-climb downforce on long WWII rifles.
                compPortFrac = Math.Min(CompensatorMaxPortFrac * 0.22, muzzleMag * 0.025);
                blastConcussion *= 1.45;
                break;
            case MuzzleType.Compensator:
                // Dedicated top-port compensators derive their primary identity from downward muzzle-climb torque
                // (compPortFrac), with lower axial gas cancellation than open side-baffle MuzzleBrakes.
                double compGasCap = 0.45;
                double compFloor = Math.Min(0.12, compGasCap);
                brakeGasEff = compFloor + (compGasCap - compFloor) * (1.0 - Math.Exp(-muzzleMag / 0.095));
                compPortFrac = Math.Min(CompensatorMaxPortFrac, CompensatorMaxPortFrac * 0.28 + (CompensatorMaxPortFrac * 0.72) * (1.0 - Math.Exp(-muzzleMag / 0.085)));
                blastConcussion *= 1.25;
                break;
            case MuzzleType.Suppressor:
                double suppFloor = Math.Min(0.14, SuppressorMaxGasCut);
                brakeGasEff = suppFloor + (SuppressorMaxGasCut - suppFloor) * (1.0 - Math.Exp(-muzzleMag / 0.110));
                if (mods.MuzzleSealedAdapterPresent)
                    brakeGasEff = Math.Min(SuppressorMaxGasCut, brakeGasEff + 0.03);
                backpressure = Math.Max(backpressure, 0.28);
                blastConcussion *= 0.22;
                break;
            case MuzzleType.FlowSuppressor:
                double flowCap = SuppressorMaxGasCut * 0.72;
                double flowFloor = Math.Min(0.10, flowCap);
                brakeGasEff = flowFloor + (flowCap - flowFloor) * (1.0 - Math.Exp(-muzzleMag / 0.110));
                if (mods.MuzzleSealedAdapterPresent)
                    brakeGasEff = Math.Min(flowCap, brakeGasEff + 0.025);
                backpressure = Math.Max(backpressure, 0.07);
                blastConcussion *= 0.28;
                break;
            case MuzzleType.BlastDiffuser:
                brakeGasEff = Math.Min(0.24, 0.08 + muzzleMag * 1.8);
                blastConcussion *= 0.65;
                break;
            default: // Bare
                break;
        }

        brakeGasEff = SafeMath.Clamp(brakeGasEff * brakeScale, 0.0, 1.30);
        backpressure = SafeMath.Clamp(backpressure * bpScale, 0.0, 0.95);

        double pGasEff = pGasRaw * (1.0 - brakeGasEff);
        double pTotalUnscaled = Math.Max(0.45 * pBullet, pBullet + pGasEff);
        double gasFraction = pGasRaw / pRawTotal;
        double brakeReductionPct = (1.0 - pTotalUnscaled / pRawTotal) * 100.0;

        // Apply GlobalRecoilScale cleanly to total impulse and compensator torque together
        double pTotal = pTotalUnscaled * globalScale;
        double compTorqueNms = compPortFrac * pGasRaw * muzzleDistM * compScale * globalScale;

        // 6. Stock Coupling, Rubber Buttpad Cushioning, & Bore-Axis Shoulder-Pocket Lever Arm h
        double effStockRecoilPct = PartClassificationRules.ApplyOemFullStockRecoilFloor(mods.StockRecoilPct, mods.StockType);
        double rawStockMag = Math.Max(0.0, -SafeMath.FiniteClamp(effStockRecoilPct, -60.0, 20.0, 0.0)) / 100.0;
        double stockMag = parity * rawStockMag + Math.Max(0.0, 1.0 - parity) * 0.22;
        double baseInlineOffset = SafeMath.FiniteClamp(spec.BoreOffsetInlineM, 0.005, 0.065, 0.019);
        double stockCoupling;
        double boreOffsetM;
        double shoulderLateralM;
        double cheekShockFactor;
        double buttpadDampingBonus = 0.0;
        double gripYawJitterMult = 1.0;
        double gripRollStabilityMult = 1.0;
        bool activeButtpad = hasStock && mods.HasButtpad;

        if (unstockedPistol)
        {
            stockCoupling = 0.0;
            boreOffsetM = baseInlineOffset + 0.020;
            shoulderLateralM = 0.0;
            double magnumShock = SafeMath.Clamp((pTotalUnscaled - 5.2) / 5.0, 0.0, 1.0);
            cheekShockFactor = 0.12 + 0.24 * magnumShock;
        }
        else if (mods.StockType == StockType.FoldedOrNone)
        {
            stockCoupling = 0.05;
            // Two hands spaced across grip + forend create a push-pull couple with slightly less vertical wrist drop
            // than a single-point unstocked pistol (+20 mm), while still losing the rear shoulder anchor.
            boreOffsetM = baseInlineOffset + 0.018;
            shoulderLateralM = 0.009;
            double stocklessBlastShock = SafeMath.Clamp((pTotalUnscaled - 5.8) / 5.0, 0.0, 1.0)
                * SafeMath.Clamp(blastUncorkMult * (0.85 + 0.55 * blastConcussion), 0.95, 1.65);
            cheekShockFactor = SafeMath.Clamp(0.28 + 0.48 * stocklessBlastShock, 0.28, 0.95);
        }
        else
        {
            double effInlineOffset = spec.IsPistol ? Math.Min(baseInlineOffset, 0.022) : baseInlineOffset;
            double effStockBaseQ = SafeMath.Clamp(StockBaseQuality + (1.0 - Math.Min(1.0, parity)) * 0.06, 0.50, 0.94);
            double stockCeiling = Math.Max(effStockBaseQ, 0.96);
            stockCoupling = Math.Min(1.0, effStockBaseQ + (stockCeiling - effStockBaseQ) * Math.Min(1.0, stockMag / 0.36));
            double stockQuality = Math.Max(0.5, stockCoupling / 0.84);
            double dropAdd;
            if (mods.StockType == StockType.Inline)
            {
                dropAdd = 0.0;
                cheekShockFactor = 0.65 / Math.Max(0.5, stockQuality);
            }
            else if (mods.StockType == StockType.DropComb)
            {
                dropAdd = 0.0115;
                cheekShockFactor = 0.85 / Math.Max(0.5, stockQuality);
            }
            else
            {
                // Rifle wire/underfolder/triangle struts sit nearly as low in the shoulder pocket as a solid
                // drop-comb wood stock (with weaker shoulder weld and zero cheek weld), while clip-on pistol
                // stocks (GLR-17 / APS) extend straight off the rear grip tang.
                dropAdd = spec.IsPistol ? 0.0055 : 0.0110;
                stockCoupling *= 0.86;
                cheekShockFactor = 0.90 / Math.Max(0.5, stockQuality);
            }

            double effBoreTrim = StockBoreTrimGain * (0.55 + 0.45 * parity);
            double baseBoreOffset = (effInlineOffset + dropAdd) * (1.04 - effBoreTrim * stockMag);
            // Real 3D buttpad upper-pocket height refinement when measured from a modular rear buttstock or
            // dedicated buttpad (<= 45 cm span): Inline buffer-tube stocks read ~24-30 mm below bore, while genuine
            // drop-comb / wire stocks read ~45-75 mm below bore. One-piece full-length stocks skip vertical AABB
            // slicing (MeasuredButtpadDropM == 0) and stay cleanly anchored on the calibrated DropComb baseline (~31 mm).
            if (SafeMath.IsFinite(mods.MeasuredButtpadDropM)
                && mods.MeasuredButtpadDropM > 0.005 && mods.MeasuredButtpadDropM < 0.14)
            {
                double dropTrim = mods.StockType switch
                {
                    StockType.Inline => SafeMath.Clamp((mods.MeasuredButtpadDropM - 0.028) * 0.22, -0.0015, 0.003),
                    StockType.WireOrFolding => SafeMath.Clamp((mods.MeasuredButtpadDropM - 0.045) * 0.28, -0.006, 0.004),
                    _ => SafeMath.Clamp((mods.MeasuredButtpadDropM - 0.048) * 0.25, -0.005, 0.0025),
                };
                baseBoreOffset += dropTrim;
            }
            boreOffsetM = SafeMath.Clamp(baseBoreOffset - stockVerticalDeltaM, 0.006, 0.095);
            shoulderLateralM = mods.StockType switch
            {
                StockType.Inline => 0.0045,
                StockType.DropComb => 0.0065,
                _ => 0.0075,
            };

            if (activeButtpad)
            {
                double rawPadMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.ButtpadRecoilPct, -15.0, 5.0, -1.0)) / 100.0;
                double padMag = parity * rawPadMag + Math.Max(0.0, 1.0 - parity) * 0.02;
                // Continuous buttpad softness ramp: -1% thin OEM endplates (P90 std, DD 12mm) ~27%,
                // -2% thicker aftermarket pads (P90 Damage Ind., DD 20mm) ~54%, -4%..-5% thick rubber GP-25 ~100%.
                double padStrength = SafeMath.Clamp(padMag * 27.0, 0.08, 1.0);
                cheekShockFactor *= SafeMath.Clamp(1.0 - 0.24 * padStrength, 0.45, 1.0);
                shoulderLateralM *= SafeMath.Clamp(1.0 - 0.12 * padStrength, 0.60, 1.0);
                gripYawJitterMult *= SafeMath.Clamp(1.0 - 0.05 * padStrength, 0.82, 1.0);
                buttpadDampingBonus += SafeMath.Clamp(0.22 * padStrength, 0.0, 0.55);
                stockCoupling = Math.Min(1.0, stockCoupling + Math.Min(0.06, 0.025 * padStrength));
            }
        }
        stockCoupling = SafeMath.Clamp(stockCoupling * stockScale, 0.0, 1.0);

        // 6B. Bore-Centered Recoil Force Attenuation from Above/Below & Lateral 3D Gear Distribution
        double topHeavyLoad = 0.0;
        double keelStabilityBonus = 0.0;
        double asymYawLeverM = 0.0;
        if (boreComScale > 1e-4)
        {
            double comYRef = unstockedPistol ? -0.025 : -0.020;
            double comYDelta = comYMeters - comYRef;
            double boreComShiftM = SafeMath.Clamp(-comYDelta * 0.10 * boreComScale, -0.0035, 0.0030);
            // Stockless weapons never gain bore-axis flip reduction from stacking heavy optics on top!
            if (mods.StockType == StockType.FoldedOrNone)
                boreComShiftM = Math.Max(0.0, boreComShiftM);
            boreOffsetM = SafeMath.Clamp(boreOffsetM + boreComShiftM, 0.006, 0.095);

            // Lateral recoil drift comes from unbalanced off-axis side-rail attachments (when measured separately
            // by 3D-Rigid) rather than native belt-fed LMG ammo boxes (M249/RPD) or double-barrel fireport offsets.
            double asymComX = (usedMeasured3DMass && mods.Mass3D.HasSideRailMx)
                ? SafeMath.Clamp(scaledSideRailMx / weaponMassKg, -0.08, 0.08)
                : comXMeters;
            asymYawLeverM = SafeMath.Clamp(-asymComX * 0.60 * boreComScale, -0.016, 0.016);
        }

        if (!unstockedPistol)
        {
            double rollAxisDropM = Math.Min(boreOffsetM, 0.020);
            double yAboveSupport = comYMeters + rollAxisDropM;
            double aboveMassKg = usedMeasured3DMass
                ? Math.Max(opticWt, scaledAboveBoreMassKg)
                : opticWt;
            double excessAboveKg = Math.Max(0.0, aboveMassKg - 0.70);
            // Only weapons carrying actual above-bore gear (>150 g) can be top-heavy from whole-gun CoM Y;
            // bare iron-sight weapons never hallucinate top-heavy roll sway from receiver geometry.
            double aboveGearBlend = SupportArmBiomechanics.SmoothStep01((aboveMassKg - 0.15) / 0.35);
            bool hasAboveStackTorque = usedMeasured3DMass && scaledAboveBoreMy * 9.81 > 0.55 && aboveGearBlend > 1e-4;

            if (((yAboveSupport > 0.008 && aboveGearBlend > 1e-4) || excessAboveKg > 1e-4 || hasAboveStackTorque) && balanceScale > 1e-4)
            {
                double topRefNm = 3.6 + Math.Max(0.0, weaponMassKg - 8.5) * 0.55;
                double comTopLoad = (weaponMassKg * 9.81 * Math.Max(0.0, yAboveSupport - 0.008) / topRefNm) * aboveGearBlend;
                // Measure dedicated above-bore gear torque separately so a heavy lower chassis (e.g. Pro700)
                // cannot mask a multi-kilogram optic tower perched 8-12 cm above the bore centerline, while
                // normalizing by mass-scaled topRefNm and blending smoothly via aboveGearBlend (zero 0.70 kg cliff).
                double aboveStackLoad = (usedMeasured3DMass && scaledAboveBoreMy > 0.0)
                    ? ((Math.Max(0.0, scaledAboveBoreMy * 9.81 - 0.55) / topRefNm) * aboveGearBlend)
                    : 0.0;
                double topTorqueLoad = Math.Max(comTopLoad, aboveStackLoad);
                // Measure roll-bulk strictly from above-bore mass inertia (never whole-gun iRoll, which includes
                // stabilizing below-bore magazines & bipods such as a 2.1 kg .50 BMG box mag!).
                double yOptFallback = 0.072 + Math.Min(0.075, Math.Max(0.0, aboveMassKg - 0.70) * 0.032);
                double effAboveMyy = scaledAboveBoreMyy > 0.0
                    ? scaledAboveBoreMyy
                    : (aboveMassKg * yOptFallback * yOptFallback);
                double aboveRollI = usedMeasured3DMass
                    ? (effAboveMyy + opticWt * 0.0035)
                    : (opticWt * (yOptFallback * yOptFallback + 0.004));
                double aboveRollRef = 0.010 + Math.Max(0.0, weaponMassKg - 8.5) * 0.0012;
                double rollBulkExcess = Math.Max(0.0, aboveRollI - aboveRollRef);
                double topBlend = Math.Max(
                    SafeMath.Clamp((yAboveSupport - 0.008) / 0.022, 0.0, 1.0) * aboveGearBlend,
                    SafeMath.Clamp(excessAboveKg / 0.80, 0.0, 1.0));
                double opticStackLoad = excessAboveKg * 0.42;
                topHeavyLoad = SafeMath.Clamp(
                    (topTorqueLoad + opticStackLoad + (rollBulkExcess / 0.042) * topBlend) * balanceScale,
                    0.0, 1.0);
            }

            if (yAboveSupport < -0.004 && boreComScale > 1e-4)
            {
                keelStabilityBonus = SafeMath.Clamp((-yAboveSupport - 0.004) * 5.0 * boreComScale * (1.0 - topHeavyLoad), 0.0, 0.18);
            }
        }

        compTorqueNms = Math.Min(compTorqueNms, 0.85 * pTotal * boreOffsetM);

        // 7. Handguard Reach, Continuous 3D Foregrip Pose Specialization, & Tunable BSG Part Stat Bleed-In
        double rawForegripMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.ForegripRecoilPct, -25.0, 15.0, 0.0)) / 100.0;
        double foregripMag = rawForegripMag * parity;
        bool hasForegrip = mods.ForegripPose.IsMeasured3D
            || mods.ForegripStyle != ForegripStyle.None
            || foregripMag > 1e-4
            || Math.Abs(mods.ForegripPose.AngledBias) > 1e-4
            || mods.ForegripPose.Cant45Score > 1e-4
            || mods.ForegripPose.EnclosedScore > 1e-4;

        ForegripPoseMetrics activePose = ForegripPoseMetrics.None;
        ForegripStyle activeForegripStyle = ForegripStyle.None;
        if (hasForegrip && !unstockedPistol)
        {
            if (mods.ForegripPose.IsMeasured3D
                || Math.Abs(mods.ForegripPose.AngledBias) > 1e-4
                || mods.ForegripPose.Cant45Score > 1e-4
                || mods.ForegripPose.EnclosedScore > 1e-4)
            {
                activePose = mods.ForegripPose;
            }
            else
            {
                activePose = mods.ForegripStyle switch
                {
                    ForegripStyle.Canted45 => new ForegripPoseMetrics(0.0, 1.0, 0.0, false),
                    ForegripStyle.Enclosed => new ForegripPoseMetrics(-0.55, 0.0, 0.85, false),
                    ForegripStyle.Angled => new ForegripPoseMetrics(0.85, 0.0, 0.0, false),
                    ForegripStyle.Hybrid => new ForegripPoseMetrics(0.15, 0.0, 0.0, false),
                    _ => new ForegripPoseMetrics(-0.85, 0.0, 0.0, false),
                };
            }
            activeForegripStyle = mods.ForegripStyle != ForegripStyle.None
                ? mods.ForegripStyle
                : activePose.ToDisplayStyle();
        }

        double maxReachCeiling = mods.HasCustomForegripReach ? 0.56 : 0.52;
        double maxPhysicalReach = Math.Max(0.14, Math.Min(maxReachCeiling, muzzleDistM - 0.05));
        const double minPhysicalReach = 0.08;
        double effReachM = SafeMath.FiniteClamp(mods.HandguardReachM, minPhysicalReach, maxPhysicalReach, 0.28);
        if (mods.HasCustomForegripReach && Math.Abs(wcInfluence - 1.0) > 1e-6)
        {
            // Scale only the WeaponCustomizer foregrip axial slide delta instead of teleporting bare reach to 28 cm.
            double fgDeltaM = SafeMath.FiniteClamp(mods.ForegripAxialDeltaM, -0.35, 0.35, 0.0);
            if (Math.Abs(fgDeltaM) > 1e-5)
            {
                effReachM = SafeMath.Clamp((effReachM - fgDeltaM) + fgDeltaM * wcInfluence, minPhysicalReach, maxPhysicalReach);
            }
        }

        // 7B. Two-Arm PMC Biomechanics (baseline Right-Shoulder ADS for Snapshot / Inspector / X-Ray)
        double handDropBelowBoreM = activeForegripStyle switch
        {
            ForegripStyle.Vertical or ForegripStyle.Enclosed => 0.065,
            ForegripStyle.Angled => 0.032,
            _ => 0.045,
        };
        double firingHandDropM = (SafeMath.IsFinite(mods.MeasuredFiringHandDropM)
            && mods.MeasuredFiringHandDropM >= 0.025 && mods.MeasuredFiringHandDropM <= 0.15)
            ? mods.MeasuredFiringHandDropM
            : 0.075;
        double pistolGripFit = 0.5;
        if (mods.HasPistolGrip)
        {
            double pgErgoN = SafeMath.Clamp((SafeMath.FiniteOr(mods.PistolGripErgonomics, 5.0) - 2.0) / 13.0, 0.0, 1.0);
            double rawPgRecN = SafeMath.Clamp((-SafeMath.FiniteClamp(mods.PistolGripRecoilPct, -10.0, 10.0, 0.0)) / 4.0, 0.0, 1.0);
            double pClamp = Math.Min(1.0, parity);
            double pgRecN = SafeMath.Clamp(parity * rawPgRecN + (1.0 - pClamp) * 0.50, 0.0, 1.0);
            pistolGripFit = SafeMath.Clamp(0.25 + 0.55 * pgErgoN + 0.20 * pgRecN, 0.0, 1.0);
        }
        TwoArmRigParams armRig = (hasStock && !spec.IsPistol && supportArmScale > 1e-4)
            ? new TwoArmRigParams(
                active: true,
                effectiveLopM: effectiveLopM,
                effectiveReachM: effReachM,
                supportHandDropM: handDropBelowBoreM,
                firingHandDropM: firingHandDropM,
                isBullpup: spec.IsBullpup,
                isLeftCantedGrip: activeForegripStyle == ForegripStyle.Canted45,
                pistolGripFit: pistolGripFit,
                biomechScale: supportArmScale)
            : TwoArmRigParams.Inactive;
        TwoArmEvaluation baseTwoArm = SupportArmBiomechanics.EvaluatePosture(in armRig, leftStance: false, ads: true);
        SupportArmEvaluation supportArm = baseTwoArm.Left;
        FiringArmEvaluation firingArm = baseTwoArm.Right;

        // Tunable BSG stat bleed-in (strictly 0.0 when PartParityScale == 0.0!)
        double pgControl = 0.0;
        double pgYawJitCut = 0.0;
        double hgRigidity = 0.0;
        double hgYawJitCut = 0.0;
        double recControl = 0.0;
        double recBcgCut = 0.0;
        double recYawJitCut = 0.0;

        if (parity > 1e-4)
        {
            if (mods.HasPistolGrip)
            {
                double pgErgoDelta = SafeMath.Clamp(SafeMath.FiniteOr(mods.PistolGripErgonomics, 5.0) - 5.0, -5.0, 12.0);
                double pgRecMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.PistolGripRecoilPct, -10.0, 10.0, 0.0)) / 100.0;
                pgControl = SafeMath.Clamp((pgErgoDelta * 0.0040 + pgRecMag * 2.4) * parity, -0.035, 0.12);
                pgYawJitCut = SafeMath.Clamp((pgErgoDelta * 0.0040 + pgRecMag * 2.2) * parity, -0.035, 0.11);
            }

            if (!unstockedPistol)
            {
                double hgMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.HandguardRecoilPct, -12.0, 10.0, 0.0)) / 100.0;
                hgRigidity = SafeMath.Clamp(hgMag * 1.65 * parity, 0.0, 0.16);
                hgYawJitCut = SafeMath.Clamp(hgMag * 0.95 * parity, 0.0, 0.10);
            }

            double recMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.ReceiverRecoilPct, -12.0, 10.0, 0.0)) / 100.0;
            recControl = SafeMath.Clamp(recMag * 1.10 * parity, 0.0, 0.12);
            recBcgCut = SafeMath.Clamp(recMag * 1.40 * parity, 0.0, 0.16);
            recYawJitCut = SafeMath.Clamp(recMag * 0.70 * parity, 0.0, 0.08);
        }

        // 8. Operating Action, Adjustable Gas Block, & Enhanced/Hydraulic Buffer Tube Damping
        bool hasAdjGasBlock = mods.HasAdjustableGasBlock || (parity > 1e-4 && mods.GasBlockRecoilPct < -0.1);
        double rawGbMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.GasBlockRecoilPct, -20.0, 10.0, 0.0)) / 100.0;
        double gbMag = parity * rawGbMag + Math.Max(0.0, 1.0 - parity) * 0.025;
        double gasBlockCut = hasAdjGasBlock ? Math.Min(GasBlockMaxBcgCut, 0.10 + gbMag * 4.0) : 0.0;

        double bufferTubeBcgCut = 0.0;
        double bufferDurMult = 1.0;
        BufferTubeTier activeBufferTier = hasStock ? mods.BufferTubeTier : BufferTubeTier.None;
        if (activeBufferTier == BufferTubeTier.Hydraulic)
        {
            bufferTubeBcgCut = 0.20;
            bufferDurMult = 1.35;
            buttpadDampingBonus += 0.12;
        }
        else if (activeBufferTier == BufferTubeTier.Enhanced)
        {
            double rawEnhMag = SafeMath.Clamp(Math.Max(0.015, -SafeMath.FiniteClamp(mods.BufferTubeRecoilPct, -10.0, 5.0, -2.0) / 100.0), 0.015, 0.04);
            double enhMag = parity * rawEnhMag + Math.Max(0.0, 1.0 - parity) * 0.02;
            bufferTubeBcgCut = SafeMath.Clamp(0.05 + enhMag * 2.5, 0.0, 0.28);
            bufferDurMult = 1.15;
        }

        double totalBcgCut = SafeMath.Clamp(1.0 - (1.0 - gasBlockCut) * (1.0 - bufferTubeBcgCut) * (1.0 - recBcgCut), 0.0, 0.55);
        double totalBcgDamp = 1.0 - totalBcgCut;
        double bcgChatterMult = SafeMath.Clamp((1.0 - totalBcgCut * 0.32) * (1.0 + backpressure * 0.25), 0.70, 1.45);
        if (spec.Action == ActionType.StraightBlowback
            && mods.StockType == StockType.Inline && spec.BcgHeightOffsetM <= 0.003)
        {
            bcgChatterMult *= 0.58;
        }
        else if (spec.Action == ActionType.RedirectedBolt)
        {
            // Downward-redirected bolt track (KRISS Super V) vents reciprocating momentum vertically
            // instead of slamming rearward into the shoulder/cheek, sharply cutting lateral chatter and cheek shock.
            bcgChatterMult *= 0.42;
            cheekShockFactor *= 0.55;
        }
        else if (spec.Action == ActionType.ShortRecoilBarrel)
        {
            // Reciprocating barrel + carrier (Barrett M107A1/XM109, Browning Auto-5, ASh-12) stretches peak
            // breech impulse across a long spring-cushioned stroke, cutting harsh metal-on-metal shock spikes.
            bcgChatterMult *= 0.72;
            cheekShockFactor *= 0.78;
        }
        else if (spec.Action == ActionType.ConstantRecoil)
        {
            // Constant-recoil / floating-carriage actions (AA-12 API blowback, AN-94 shifted-pulse pulley)
            // never slam a bolt violently into a rigid rear trunnion, eliminating cyclic impact chatter.
            bcgChatterMult *= 0.48;
            cheekShockFactor *= 0.65;
        }

        bool isCyclingAction = spec.Action != ActionType.BoltAction && spec.BcgMassKg > 0.05;
        double cycleSmoothBonus = (isCyclingAction && totalBcgCut > 1e-4) ? totalBcgCut * 0.11 : 0.0;
        if (isCyclingAction && totalBcgCut > 1e-4)
        {
            cheekShockFactor *= SafeMath.Clamp(1.0 - totalBcgCut * 0.20, 0.72, 1.0);
            gripYawJitterMult *= SafeMath.Clamp(1.0 - totalBcgCut * 0.06, 0.88, 1.0);
        }

        double handLeverage;
        double handLeverageYaw;
        if (unstockedPistol)
        {
            double pistolPartBonus = 1.0 + pgControl + recControl + cycleSmoothBonus;
            handLeverage = 0.82 * pistolPartBonus;
            handLeverageYaw = 0.82 * pistolPartBonus;
            gripYawJitterMult *= SafeMath.Clamp(1.0 - pgYawJitCut - recYawJitCut, 0.70, 1.15);
        }
        else
        {
            double reachFactor = SupportArmBiomechanics.ComputeSupportReachFactor(
                spec.IsBullpup, hasStock, muzzleDistM, effectiveLopM, effReachM, allowDeepRearPenalty: false);

            double fgPitchMult = 1.0;
            double fgYawMult = 1.0;
            double fgYawJit = 1.0;

            if (hasForegrip)
            {
                double bias = activePose.AngledBias;
                double cant = activePose.Cant45Score;
                double encl = activePose.EnclosedScore;
                double posBias = Math.Max(0.0, bias);

                double tiltPitch = SafeMath.Clamp(1.0 - 0.15 * bias * poseInf, 0.65, 1.35);
                double tiltYaw = SafeMath.Clamp(1.0 + 0.28 * bias * poseInf, 0.55, 1.50);

                double basePitch = Math.Max(0.0, 0.030 + (0.028 * encl + 0.014 * cant) * poseInf);
                double baseYaw = Math.Max(0.0, 0.032 + (0.022 * bias + 0.024 * encl + 0.026 * cant) * poseInf);

                fgPitchMult = 1.0 + basePitch + foregripMag * ForegripRecoilGain * tiltPitch;
                fgYawMult = 1.0 + baseYaw + foregripMag * ForegripRecoilGain * 0.55 * tiltYaw;

                double jitFromPose = 0.024 + (0.038 * posBias + 0.044 * cant + 0.032 * encl) * poseInf;
                double jitFromStat = foregripMag * (0.48 + 0.45 * posBias * poseInf);
                fgYawJit = SafeMath.Clamp(1.0 - jitFromPose - jitFromStat, 0.78, 1.0);

                gripRollStabilityMult = SafeMath.Clamp(1.0 - 0.06 - (0.06 * posBias + 0.26 * cant + 0.16 * encl) * poseInf, 0.50, 1.0);
                shoulderLateralM *= SafeMath.Clamp(1.0 - (0.24 * cant + 0.12 * encl) * poseInf, 0.50, 1.0);
            }

            double furnitureStability = 1.0 + hgRigidity + pgControl + recControl + cycleSmoothBonus;
            double furnitureStabilityYaw = 1.0 + (hgRigidity + pgControl + recControl + cycleSmoothBonus) * 0.45;
            handLeverage = reachFactor * fgPitchMult * furnitureStability * baseTwoArm.CombinedLeverageMult;
            handLeverageYaw = reachFactor * fgYawMult * furnitureStabilityYaw * baseTwoArm.CombinedLeverageMult;
            gripYawJitterMult *= SafeMath.Clamp(fgYawJit * (1.0 - hgYawJitCut - pgYawJitCut - recYawJitCut), 0.76, 1.15);
        }
        handLeverage = SafeMath.Clamp(handLeverage * gripScale, 0.35, 2.40);
        handLeverageYaw = SafeMath.Clamp(handLeverageYaw * gripScale, 0.35, 2.40);
        gripYawJitterMult = SafeMath.Clamp(gripYawJitterMult, 0.80, 1.25);

        double ergoClamped = SafeMath.FiniteClamp(mods.TotalErgonomics, 0.0, 100.0, 50.0);
        double ergoFactor = (1.0 - DefaultErgoInfluenceHalfSpan) + (ergoClamped / 100.0) * (2.0 * DefaultErgoInfluenceHalfSpan);

        double bpMult = (1.0 + backpressure * 0.75) * totalBcgDamp;
        double rpm = SafeMath.FiniteClamp(spec.Rpm, 20.0, 2000.0, 650.0);
        double cyclePeriod = 60.0 / Math.Max(180.0, rpm);
        double safeCap = 0.76 * pTotal;
        double bcgMass = SafeMath.FiniteClamp(spec.BcgMassKg, 0.0, 2.5, 0.35);
        double bcgHeight = SafeMath.FiniteClamp(spec.BcgHeightOffsetM, -0.04, 0.05, 0.005);

        double pDriveRifle = SafeMath.Clamp(Math.Sqrt(pTotalUnscaled / 6.0), 0.60, 1.85);
        double pDriveSmg = SafeMath.Clamp(Math.Sqrt(pTotalUnscaled / 3.2), 0.58, 1.35);

        double bcgImp;
        double bcgRet;
        double tBottom;
        double durBottom;
        double tReturn;
        double bcgPitchLever;

        switch (spec.Action)
        {
            case ActionType.BoltAction:
                bcgImp = 0.0; bcgRet = 0.0; tBottom = 0.0; durBottom = 0.010; tReturn = 0.0;
                bcgPitchLever = 0.0;
                break;
            case ActionType.BalancedAction:
                bcgImp = Math.Min(0.10 * pTotal, bcgMass * 0.9 * pDriveRifle * globalScale * bcgScale);
                bcgRet = 0.15 * bcgImp;
                tBottom = Math.Min(0.028, cyclePeriod * 0.36); durBottom = 0.014; tReturn = Math.Min(0.068, cyclePeriod * 0.85);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.ShortRecoilBarrel:
                // Heavy reciprocating barrel+bolt absorbs ~50% of impulse and decelerates across a long dual-spring
                // stroke (28 ms), conserving 100% of total momentum while cutting peak shoulder-slam force.
                bcgImp = SafeMath.Clamp(0.50 * pTotal * totalBcgDamp * bcgScale, 0.0, 0.62 * pTotal);
                bcgRet = 0.22 * bcgImp;
                tBottom = Math.Min(0.032, cyclePeriod * 0.36); durBottom = 0.028; tReturn = Math.Min(0.090, cyclePeriod * 0.85);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.ConstantRecoil:
                // API constant-recoil / floating-carriage action (AA-12, AN-94): dual springs or pulley carriage
                // arrest ~60% of impulse over a wide 40 ms stroke with minimal rear rebound (zero trunnion slam).
                bcgImp = SafeMath.Clamp(0.60 * pTotal * totalBcgDamp * bcgScale, 0.0, 0.68 * pTotal);
                bcgRet = 0.12 * bcgImp;
                tBottom = Math.Min(0.034, cyclePeriod * 0.34); durBottom = 0.040; tReturn = Math.Min(0.095, cyclePeriod * 0.86);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.DirectImpingement:
                bcgImp = Math.Min(safeCap, bcgMass * 3.4 * pDriveRifle * bpMult * globalScale * bcgScale);
                bcgRet = 0.28 * bcgImp;
                tBottom = Math.Min(0.028, cyclePeriod * 0.38); durBottom = 0.017; tReturn = Math.Min(0.068, cyclePeriod * 0.88);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.ShortStrokePiston:
                bcgImp = Math.Min(safeCap, bcgMass * 3.9 * pDriveRifle * bpMult * globalScale * bcgScale);
                bcgRet = 0.30 * bcgImp;
                tBottom = Math.Min(0.024, cyclePeriod * 0.34); durBottom = 0.011; tReturn = Math.Min(0.062, cyclePeriod * 0.84);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.LongStrokePiston:
                bcgImp = Math.Min(safeCap, bcgMass * 3.9 * pDriveRifle * bpMult * globalScale * bcgScale);
                bcgRet = 0.34 * bcgImp;
                tBottom = Math.Min(0.030, cyclePeriod * 0.36); durBottom = 0.0085; tReturn = Math.Min(0.078, cyclePeriod * 0.85);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.StraightBlowback:
                // Unlocked breech: ~80% of cartridge impulse (already scaled by globalScale!) accelerates the bolt rearward.
                bcgImp = SafeMath.Clamp(0.80 * pTotal * (1.0 + 0.15 * backpressure) * totalBcgDamp * bcgScale, 0.0, 0.88 * pTotal);
                bcgRet = 0.42 * bcgImp;
                tBottom = Math.Min(0.020, cyclePeriod * 0.28); durBottom = 0.0060; tReturn = Math.Min(0.060, cyclePeriod * 0.80);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.DelayedBlowback:
                bcgImp = Math.Min(0.65 * pTotal, bcgMass * 2.2 * pDriveSmg * (1.0 + 0.45 * backpressure) * totalBcgDamp * globalScale * bcgScale);
                bcgRet = 0.24 * bcgImp;
                tBottom = Math.Min(0.026, cyclePeriod * 0.36); durBottom = 0.016; tReturn = Math.Min(0.066, cyclePeriod * 0.86);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.RedirectedBolt:
                bcgImp = Math.Min(0.62 * pTotal, bcgMass * 4.2 * pDriveSmg * totalBcgDamp * globalScale * bcgScale);
                bcgRet = 0.25 * bcgImp;
                tBottom = Math.Min(0.017, cyclePeriod * 0.32); durBottom = 0.010; tReturn = Math.Min(0.046, cyclePeriod * 0.84);
                // The Super-V downward V-track directs carrier momentum relative to the receiver/grip axis
                // even when stockless/folded (never let unstocked shoulder-offset +22mm invert its sign positive!).
                bcgPitchLever = Math.Min(boreOffsetM, baseInlineOffset + 0.004) + bcgHeight;
                break;
            default: // PistolTiltBarrel
                bcgImp = Math.Min(0.68 * pTotal, bcgMass * 4.3 * pDriveSmg * (1.0 - recBcgCut) * globalScale * bcgScale);
                bcgRet = 0.32 * bcgImp;
                double pistolCycle = Math.Min(cyclePeriod, 0.050);
                tBottom = Math.Min(0.011, pistolCycle * 0.24); durBottom = 0.0065; tReturn = Math.Min(0.042, pistolCycle * 0.84);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
        }
        if (bcgImp > 0.0 && bufferDurMult > 1.0)
            durBottom = Math.Min(0.032, durBottom * bufferDurMult);

        // 9. Mechanical MOA (diagnostic display only; EFT applies MOA natively on bullet spawn)
        double dur = SafeMath.FiniteClamp(mods.Durability, 30.0, 100.0, 100.0);
        double wear = Math.Max(0.0, (95.0 - dur) / 55.0);
        double effMoa = Math.Max(0.3, SafeMath.FiniteClamp(spec.BaseMoa, 0.2, 40.0, 2.0) * (1.0 + 2.4 * wear * wear));

        // 10. Rifling Spin-Up Roll Torque (strictly 0 for smoothbore shotguns; 1.0x physical spin-up + smooth
        //     saturating perceptual cue so large-diameter 25x59mm / .50 BMG never scale unphysically as 14x d^5)
        double riflingRollImpulse = 0.0;
        if (!isSmoothbore && SafeMath.IsFinite(spec.RiflingTwistM) && spec.RiflingTwistM > 0.02)
        {
            double omegaBullet = 2.0 * Math.PI * actualV / spec.RiflingTwistM;
            double defaultDiaMm = hasCalSpec ? calSpec.DefaultDiameterMm : 7.62;
            double rawDiaMm = (SafeMath.IsFinite(ammo.BulletDiameterMm) && ammo.BulletDiameterMm > 0.5)
                ? ammo.BulletDiameterMm
                : defaultDiaMm;
            double rBullet = 0.5 * SafeMath.Clamp(rawDiaMm, 2.0, 30.0) * 1e-3;
            double riflingSign = spec.RiflingTwistRight ? -1.0 : 1.0;
            double lSpin = (0.5 * mB * rBullet * rBullet) * omegaBullet;
            double perceptualCue = 0.018 * Math.Tanh(lSpin / 0.0015);
            riflingRollImpulse = riflingSign * (lSpin + perceptualCue) * globalScale;
        }

        double freeVel = pTotal / weaponMassKg;
        double freeEnergy = 0.5 * weaponMassKg * freeVel * freeVel;

        return new WeaponPhysicsSnapshot(
            weaponMassKg: weaponMassKg,
            pitchInertia: iPitch,
            yawInertia: iYaw,
            rollInertia: iRoll,
            boreOffsetM: boreOffsetM,
            shoulderLateralM: shoulderLateralM,
            muzzleDistM: muzzleDistM,
            actualVelocityMps: actualV,
            bulletImpulseNs: pBullet,
            rawGasImpulseNs: pGasRaw,
            effectiveGasImpulseNs: pGasEff,
            totalImpulseNs: pTotal,
            gasFraction: gasFraction,
            brakeReductionPct: brakeReductionPct,
            compTorqueNms: compTorqueNms,
            freeRecoilVelMps: freeVel,
            freeRecoilEnergyJ: freeEnergy,
            bcgImpulseNs: bcgImp,
            bcgReturnNs: bcgRet,
            bcgBottomTimeS: tBottom,
            bcgBottomDurS: durBottom,
            bcgReturnTimeS: tReturn,
            bcgPitchLeverM: bcgPitchLever,
            riflingRollImpulseNms: riflingRollImpulse,
            stockCoupling: stockCoupling,
            handLeverage: handLeverage,
            ergoFactor: ergoFactor,
            cheekShockFactor: cheekShockFactor,
            blastConcussion: blastConcussion,
            effectiveMoa: effMoa,
            activeMuzzleType: mods.MuzzleType,
            activeStockType: mods.StockType,
            effectiveBackpressure: backpressure,
            effectiveHandguardReachM: effReachM,
            appliedStockAxialDeltaM: stockAxialDeltaM,
            appliedStockVerticalDeltaM: stockVerticalDeltaM,
            ammoSanitizerTag: san.RuleTag,
            handLeverageYaw: handLeverageYaw,
            gripYawJitterMult: gripYawJitterMult,
            gripRollStabilityMult: gripRollStabilityMult,
            buttpadDampingBonus: buttpadDampingBonus,
            activeForegripStyle: unstockedPistol ? ForegripStyle.None : activeForegripStyle,
            activeBufferTubeTier: activeBufferTier,
            hasButtpad: activeButtpad,
            bcgChatterMult: bcgChatterMult,
            activeForegripPose: unstockedPistol ? ForegripPoseMetrics.None : activePose,
            standingCantileverNm: standingCantileverNm,
            standingOverload: standingOverload,
            railClutterLoad: railClutterLoad,
            comXMeters: comXMeters,
            comYMeters: comYMeters,
            comZMeters: comZMeters,
            topHeavyLoad: topHeavyLoad,
            keelStabilityBonus: keelStabilityBonus,
            asymYawLeverM: asymYawLeverM,
            usedMeasured3DMass: usedMeasured3DMass,
            supportArm: supportArm,
            firingArm: firingArm,
            armRig: armRig,
            effectiveLopM: effectiveLopM,
            usedMeasured3DLop: usedMeasured3DLop
        );
    }
}
