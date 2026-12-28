using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Layer 1: Slot-aware SI weapon physics synthesizer.
/// Maps real cartridge ballistics, component masses, rotational inertia tensor, gas-only muzzle
/// devices, stock geometry, WeaponCustomizer bone deltas, ergonomics, and operating action into
/// physically bounded SI parameters with safe fallbacks for any modded/unknown item.
/// </summary>
public static class PhysicsSynthesizer
{
    public static WeaponPhysicsSnapshot Synthesize(
        WeaponArchetype spec,
        AmmoPhysicsInput ammo,
        WeaponModInput mods,
        AdvancedMultipliers? mult = null,
        bool strictSandboxParity = false)
    {
        spec ??= new WeaponArchetype();
        ammo ??= new AmmoPhysicsInput();
        mods ??= new WeaponModInput();
        mult ??= AdvancedMultipliers.Identity;

        double globalScale = SafeMath.FiniteClamp(mult.GlobalRecoilScale, 0.05, 3.0, 1.0);
        double brakeScale = SafeMath.FiniteClamp(mult.MuzzleBrakeScale, 0.0, 2.0, 1.0);
        double compScale = SafeMath.FiniteClamp(mult.CompensatorScale, 0.0, 2.0, 1.0);
        double bpScale = SafeMath.FiniteClamp(mult.SuppressorBackpressureScale, 0.0, 2.0, 1.0);
        double bcgScale = SafeMath.FiniteClamp(mult.BcgImpulseScale, 0.0, 2.5, 1.0);
        double stockScale = SafeMath.FiniteClamp(mult.StockCouplingScale, 0.2, 2.0, 1.0);
        double gripScale = SafeMath.FiniteClamp(mult.ForegripLeverageScale, 0.2, 2.5, 1.0);
        double poseInf = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.GripPoseInfluence, 0.0, 2.0, 1.0);
        double pgScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.PistolGripScale, 0.0, 2.5, 1.0);
        double hgScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.HandguardInfluenceScale, 0.0, 2.5, 1.0);
        double upperScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.UpperReceiverScale, 0.0, 2.5, 1.0);
        double buttpadScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.ButtpadCushionScale, 0.0, 2.5, 1.0);
        double bufTubeScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.BufferTubeScale, 0.0, 2.5, 1.0);
        double gasScale = strictSandboxParity ? 1.0 : SafeMath.FiniteClamp(mult.PropellantGasScale, 0.5, 1.5, 1.0);
        double bcgChatterScale = strictSandboxParity ? 1.0 : SafeMath.FiniteClamp(mult.BcgChatterScale, 0.0, 2.5, 1.0);
        double balanceScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.StandingBalanceScale, 0.0, 2.0, 1.0);
        double boreComScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.BoreComShiftScale, 0.0, 2.0, 1.0);
        double supportArmScale = strictSandboxParity ? 0.0 : SafeMath.FiniteClamp(mult.SupportArmBiomechScale, 0.0, 2.0, 1.0);
        double wcInfluence = SafeMath.FiniteClamp(mult.WeaponCustomizerInfluence, 0.0, 1.5, 1.0);
        double parity = strictSandboxParity
            ? 0.0
            : SafeMath.FiniteClamp(mult.PartParityScale, 0.0, 1.5, 1.0);
        double brakeMaxCut = strictSandboxParity
            ? 0.62
            : SafeMath.FiniteClamp(mult.MuzzleBrakeMaxGasCut, 0.10, 1.30, 0.95);
        double compMaxPort = SafeMath.FiniteClamp(mult.CompensatorMaxPortFrac, 0.002, 0.050, 0.018);
        double suppMaxCut = strictSandboxParity
            ? 0.38
            : SafeMath.FiniteClamp(mult.SuppressorMaxGasCut, 0.05, 0.80, 0.55);
        double stockBaseQ = SafeMath.FiniteClamp(mult.StockBaseQuality, 0.50, 1.00, 0.79);
        double stockBoreTrim = SafeMath.FiniteClamp(mult.StockBoreTrimGain, 0.0, 0.60, 0.28);
        double foregripGain = SafeMath.FiniteClamp(mult.ForegripRecoilGain, 0.0, 3.50, 1.95);
        double reachHalf = SafeMath.FiniteClamp(mult.ReachInfluenceHalfSpan, 0.0, 0.40, 0.15);
        double ergoHalf = SafeMath.FiniteClamp(mult.ErgoInfluenceHalfSpan, 0.0, 0.40, 0.04);
        double gbMaxCut = SafeMath.FiniteClamp(mult.GasBlockMaxBcgCut, 0.0, 0.55, 0.32);
        double wcMaxAxialM = SafeMath.FiniteClamp(mult.WcMaxStockAxialCm, 0.0, 20.0, 10.0) * 0.01;
        double wcMaxVertM = SafeMath.FiniteClamp(mult.WcMaxStockVerticalMm, 0.0, 35.0, 15.0) * 0.001;

        // 1. Mass & Barrel Geometry (strict conservation, safe bounds for any modded item)
        double barrelIn = SafeMath.FiniteClamp(mods.BarrelLengthIn, 2.5, 36.0, 14.5);
        double presetBarrelIn = SafeMath.FiniteClamp(mods.PresetBarrelLengthIn, 2.5, 36.0, barrelIn);
        double refBarrelIn = SafeMath.FiniteClamp(mods.RefBarrelLengthIn, 3.0, 36.0, 16.0);
        double sliderRatio = barrelIn / Math.Max(1.0, presetBarrelIn);
        double uncorkRatio = barrelIn / Math.Max(1.0, refBarrelIn);

        double baseBarrelWt = SafeMath.FiniteClamp(mods.BarrelWeightKg, 0.05, 8.0, 0.50);
        double effBarrelWt = mods.UseDirectLiveTotals
            ? baseBarrelWt
            : Math.Max(0.08, baseBarrelWt * Math.Pow(sliderRatio, 0.85));

        double muzzleWt = SafeMath.FiniteClamp(mods.MuzzleWeightKg, 0.0, 2.5, 0.05);
        bool hasStock = mods.StockType != StockType.FoldedOrNone;
        bool unstockedPistol = spec.IsPistol && !hasStock;
        double stockWt = hasStock ? SafeMath.FiniteClamp(mods.StockWeightKg, 0.0, 4.0, 0.50) : 0.0;
        double handguardWt = (!strictSandboxParity && !unstockedPistol)
            ? SafeMath.FiniteClamp(mods.HandguardWeightKg, 0.0, 3.0, 0.0)
            : 0.0;
        double frontAccWt = (!strictSandboxParity && !unstockedPistol)
            ? SafeMath.FiniteClamp(mods.FrontAccessoryWeightKg, 0.0, 4.0, 0.0)
            : 0.0;
        int frontAccCount = (!strictSandboxParity && !unstockedPistol)
            ? Math.Max(0, mods.FrontAccessoryCount)
            : 0;
        double bipodWt = (!strictSandboxParity && !unstockedPistol)
            ? SafeMath.FiniteClamp(mods.BipodWeightKg, 0.0, 2.5, 0.0)
            : 0.0;
        double opticWt = (!strictSandboxParity && !unstockedPistol)
            ? SafeMath.FiniteClamp(mods.OpticWeightKg, 0.0, 3.5, 0.0)
            : 0.0;
        double ammoMassKg = SafeMath.FiniteClamp(mods.AmmoMassKg, 0.0, 5.0, 0.0);

        double coreMassKg;
        double weaponMassKg;
        if (mods.UseDirectLiveTotals && SafeMath.IsFinite(mods.TotalWeaponWeightKg) && mods.TotalWeaponWeightKg > 0.25)
        {
            weaponMassKg = SafeMath.Clamp(mods.TotalWeaponWeightKg, 0.45, 30.0);
            double nonCore = effBarrelWt + muzzleWt + stockWt + ammoMassKg;
            // Distribute handguard, bipod, front rail accessories, and optics at their true physical moment arms
            // while conserving exact TotalWeaponWeightKg and keeping receiver core >= 0.25 kg.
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

        // 2. Unified Muzzle Velocity
        double baseAmmoVel = SafeMath.FiniteClamp(ammo.InitialSpeedMps, 40.0, 1800.0, 400.0);
        double actualV;
        if (mods.UseDirectLiveTotals)
        {
            double sf = SafeMath.FiniteClamp(mods.DirectSpeedFactor, 0.40, 1.80, 1.0);
            actualV = SafeMath.Clamp(baseAmmoVel * sf, 60.0, 1800.0);
        }
        else
        {
            double baseVelMult = 1.0 + SafeMath.FiniteClamp(mods.BarrelVelocityPct, -50.0, 60.0, 0.0) / 100.0;
            actualV = SafeMath.Clamp(baseAmmoVel * baseVelMult * Math.Pow(sliderRatio, 0.14), 60.0, 1800.0);
        }

        // 3. Bullet + Propellant Gas Momentum (condition-gated sanitizer + smooth gas velocity ramp)
        SanitizedAmmoResult san = ammo.EvaluateSanitized(strictSandboxParity);
        double mB = san.EjectaKg;
        double mP = san.PowderKg;
        double pBullet = mB * actualV;

        double baseVGas;
        if (strictSandboxParity)
        {
            baseVGas = baseAmmoVel > 650.0 ? 1480.0 : (baseAmmoVel > 380.0 ? 1220.0 : 960.0);
        }
        else if (ammo.IsShotgunCaliber() || spec.IsSmoothbore)
        {
            // SAAMI smoothbore shotgun gas exit velocity (~4,000 fps = 1,220 m/s), immune to 320 m/s flechette cliffs.
            baseVGas = 1220.0;
        }
        else
        {
            // Continuous linear gas velocity ramp across 320..850 m/s (zero step discontinuities).
            double velT = SafeMath.Clamp((baseAmmoVel - 320.0) / 530.0, 0.0, 1.0);
            baseVGas = 1080.0 + 400.0 * velT;
        }
        double uncorkMult = SafeMath.Clamp(Math.Pow(uncorkRatio, -0.28), 0.84, 1.38);
        // Short-barrel unspent propellant gas enthalpy: sawing a rifle barrel down (e.g. 220 mm Obrez Mosin)
        // slashes bullet velocity, but the powder charge still burns at high pressure and exits as a violent
        // supersonic muzzle blast jet instead of vanishing.
        double shortBarrelGasBoost = (!strictSandboxParity && uncorkRatio < 0.75 && actualV < baseAmmoVel * 0.92)
            ? SafeMath.Clamp(1.0 + (1.0 - actualV / baseAmmoVel) * 0.45, 1.0, 1.32)
            : 1.0;
        double pGasRaw = mP * baseVGas * uncorkMult * shortBarrelGasBoost * gasScale;
        double pRawTotal = Math.Max(1e-6, pBullet + pGasRaw);

        // 4. Rotational Inertia Tensor I = sum(m_i * r_i^2) + WeaponCustomizer Stock Axial Delta
        double barrelLenM = barrelIn * 0.0254;
        double stockAxialDeltaM = hasStock
            ? SafeMath.FiniteClamp(mods.StockAxialDeltaM, -wcMaxAxialM * 0.8, wcMaxAxialM, 0.0) * wcInfluence
            : 0.0;
        double stockVerticalDeltaM = hasStock
            ? SafeMath.FiniteClamp(mods.StockVerticalDeltaM, -wcMaxVertM * 1.2, wcMaxVertM, 0.0) * wcInfluence
            : 0.0;

        double defaultLopM = strictSandboxParity
            ? (spec.IsBullpup ? 0.33 : 0.28)
            : (spec.IsBullpup ? SupportArmBiomechanics.DefaultBullpupLopM : SupportArmBiomechanics.DefaultConventionalLopM);
        bool usedMeasured3DLop = !strictSandboxParity && hasStock
            && SafeMath.IsFinite(mods.MeasuredLopM) && mods.MeasuredLopM >= 0.16 && mods.MeasuredLopM <= 0.46;
        double baseLopM = usedMeasured3DLop ? mods.MeasuredLopM : defaultLopM;
        double effectiveLopM = hasStock
            ? SafeMath.Clamp(baseLopM + stockAxialDeltaM, 0.16, 0.46)
            : 0.0;
        // Shift shoulder pivot when real 3D stock LOP differs from standard 32/35cm OR when WC slides the stock
        double lopPivotDeltaM = (!strictSandboxParity && hasStock)
            ? SafeMath.Clamp(effectiveLopM - defaultLopM, -0.14, 0.14)
            : stockAxialDeltaM;

        // Align conventional slot-geometry fallback buttpad offset (+4 cm in live mode) to match real 3D buttpad-anchored
        // geometry (bullpups already seat action & mag directly inside the buttstock against the buttpad).
        double slotButtpadShift = (!strictSandboxParity && hasStock && !spec.IsBullpup) ? 0.04 : 0.0;
        double defaultMuzzleDistM = unstockedPistol
            ? (0.12 + barrelLenM)
            : (hasStock ? (0.34 + slotButtpadShift + barrelLenM) : (0.14 + barrelLenM * 0.85));

        double muzzleDistM = (mods.MeasuredMuzzleDistM >= 0.12 && mods.MeasuredMuzzleDistM <= 1.60 && SafeMath.IsFinite(mods.MeasuredMuzzleDistM))
            ? mods.MeasuredMuzzleDistM + stockAxialDeltaM
            : defaultMuzzleDistM + lopPivotDeltaM;
        muzzleDistM = SafeMath.Clamp(muzzleDistM, 0.12, 1.65);

        double iPitch;
        double iYaw;
        double iRoll;
        double standingCantileverNm = 0.0;
        double standingOverload = 0.0;
        double railClutterLoad = 0.0;
        double comXMeters = 0.0;
        double comYMeters = 0.0;
        double comZMeters = 0.0;
        bool usedMeasured3DMass = false;
        double baseInlineOffsetEst = SafeMath.FiniteClamp(spec.BoreOffsetInlineM, 0.005, 0.065, 0.019);
        double yPivotEst = -(unstockedPistol
            ? (baseInlineOffsetEst + 0.020)
            : (hasStock ? baseInlineOffsetEst : (baseInlineOffsetEst + 0.022)));

        if (unstockedPistol)
        {
            double rCore = 0.07;
            double rBarrel = 0.12 + barrelLenM * 0.4;
            iPitch = coreMassKg * (rCore * rCore + 0.004)
                   + effBarrelWt * (rBarrel * rBarrel)
                   + muzzleWt * (muzzleDistM * muzzleDistM)
                   + ammoMassKg * (0.03 * 0.03);
            iYaw = iPitch * 1.05;
            iRoll = Math.Max(0.002, weaponMassKg * 0.0018);

            if (!strictSandboxParity)
            {
                if (mods.Mass3D.HasMeasured3D)
                {
                    usedMeasured3DMass = true;
                    MassDistribution3D m3 = mods.Mass3D;
                    double fixedBudget = Math.Max(0.0, weaponMassKg - ammoMassKg - 0.20);
                    double modScale = m3.FixedModMassKg > fixedBudget && m3.FixedModMassKg > 1e-4
                        ? (fixedBudget / m3.FixedModMassKg)
                        : 1.0;
                    double scaledModMass = m3.FixedModMassKg * modScale;
                    double remCore = Math.Max(0.20, weaponMassKg - scaledModMass - ammoMassKg);
                    double zCore = SafeMath.FiniteClamp(m3.ReceiverZ, 0.04, 0.25, rCore);
                    double yCore = -0.024;

                    double totMx = m3.SumMx * modScale + ammoMassKg * m3.MagX;
                    double totMy = m3.SumMy * modScale + remCore * yCore + ammoMassKg * m3.MagY;
                    double totMz = m3.SumMz * modScale + remCore * zCore + ammoMassKg * m3.MagZ;
                    double totMxx = m3.SumMxx * modScale + ammoMassKg * (m3.MagX * m3.MagX);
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
                }
            }
        }
        else
        {
            // Extending stock rearward (longer real 3D stock LOP or WeaponCustomizer slide) shifts shoulder pivot
            // back by pivotShift, increasing moment arms of receiver, magazine, barrel, and muzzle.
            // Note: when Mass3D was measured directly from the real 3D buttpad face, Mass3D already encodes baseLopM,
            // so Mass3D only shifts by WC stockAxialDeltaM while slot-geometry fallback shifts by full lopPivotDeltaM!
            double pivotShift = (!strictSandboxParity && mods.Mass3D.HasMeasured3D && usedMeasured3DLop)
                ? stockAxialDeltaM
                : lopPivotDeltaM;
            double slotPivot = pivotShift + slotButtpadShift;
            bool bullpupRig = !strictSandboxParity && spec.IsBullpup && hasStock;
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

            if (!strictSandboxParity && mods.Mass3D.HasMeasured3D)
            {
                // True 3D rigid-body Center of Mass & Principal Moments of Inertia around shoulder/wrist pivot
                // measured directly from every mounted WeaponPrefab mod transform relative to the fireport bore axis!
                usedMeasured3DMass = true;
                MassDistribution3D m3 = mods.Mass3D;
                double fixedBudget = Math.Max(0.0, weaponMassKg - ammoMassKg - 0.25);
                double modScale = m3.FixedModMassKg > fixedBudget && m3.FixedModMassKg > 1e-4
                    ? (fixedBudget / m3.FixedModMassKg)
                    : 1.0;
                double scaledModMass = m3.FixedModMassKg * modScale;
                double remCore = Math.Max(0.25, weaponMassKg - scaledModMass - ammoMassKg);

                double zCore = Math.Max(0.08, SafeMath.FiniteClamp(m3.ReceiverZ, 0.08, 0.70, rCore) + pivotShift);
                double yCore = -0.015;
                double zMag = Math.Max(0.06, m3.MagZ + pivotShift);

                // Parallel-axis shift of pre-accumulated mod Z moments when WeaponCustomizer slides the stock
                double modMz = m3.SumMz * modScale + scaledModMass * pivotShift;
                double modMzz = m3.SumMzz * modScale
                    + 2.0 * pivotShift * (m3.SumMz * modScale)
                    + scaledModMass * (pivotShift * pivotShift);

                double totMx = m3.SumMx * modScale + ammoMassKg * m3.MagX;
                double totMy = m3.SumMy * modScale + remCore * yCore + ammoMassKg * m3.MagY;
                double totMz = modMz + remCore * zCore + ammoMassKg * zMag;
                double totMxx = m3.SumMxx * modScale + ammoMassKg * (m3.MagX * m3.MagX);
                double totMyy = m3.SumMyy * modScale + remCore * (yCore * yCore) + ammoMassKg * (m3.MagY * m3.MagY);
                double totMzz = modMzz + remCore * (zCore * zCore + coreDistTerm) + ammoMassKg * (zMag * zMag + 0.002);

                comXMeters = SafeMath.Clamp(totMx / weaponMassKg, -0.15, 0.15);
                comYMeters = SafeMath.Clamp(totMy / weaponMassKg, -0.25, 0.30);
                comZMeters = SafeMath.Clamp(totMz / weaponMassKg, 0.06, 1.35);

                // Parallel-axis vertical inertia around pivot yPivotEst: sum(m_i * (y_i - yPivot)^2)
                double yTerm = Math.Max(0.0, totMyy - 2.0 * yPivotEst * totMy + weaponMassKg * yPivotEst * yPivotEst);
                // Distributed barrel-length rod inertia (m*L^2/12) + receiver/handguard spread
                double rodSpread = effBarrelWt * (barrelLenM * barrelLenM) / 12.0 + handguardWt * 0.008;
                iPitch = totMzz + yTerm + rodSpread;
                iYaw = (totMzz + totMxx + rodSpread) * 1.05;
                iRoll = Math.Max(0.006, totMxx + yTerm + weaponMassKg * 0.0020);
            }
            else if (strictSandboxParity)
            {
                iPitch = stockWt * (rStock * rStock + 0.005)
                       + coreMassKg * (rCore * rCore + coreDistTerm)
                       + opticWt * (rOptic * rOptic + 0.005)
                       + handguardWt * (rHandguard * rHandguard + 0.008)
                       + bipodWt * (rBipod * rBipod + 0.004)
                       + frontAccWt * (rFrontAcc * rFrontAcc + 0.004)
                       + ammoMassKg * (rMag * rMag)
                       + effBarrelWt * (rBarrel * rBarrel + (barrelLenM * barrelLenM) / 12.0)
                       + muzzleWt * (muzzleDistM * muzzleDistM);
                iYaw = iPitch * 1.08;
                iRoll = Math.Max(0.006, weaponMassKg * 0.0038 + opticWt * 0.008 + frontAccWt * 0.006 + bipodWt * 0.003);
            }
            else
            {
                // 3D slot-geometry fallback (used in Stash Inspector when no live 3D WeaponPrefab exists)
                // mirrors the live 3D frame: X = lateral rail offset, Y = vertical height above bore, Z = pivot arm.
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

            // Real-world gravitational shoulder-cantilever torque (N*m = M * g * CoM_z) + off-axis rail clutter load.
            // Every gram still obeys Newton in M and I_p, while standing offhand support-arm isometric torque
            // budget saturates on nose-heavy / >6 kg guns (e.g. 12 kg PKM offhand) and bulky multi-light rails.
            // Posture-gated in RecoilSimulator: full when Standing, halved Crouched, ZERO when Prone/Mounted/Bipod!
            if (balanceScale > 1e-4)
            {
                standingCantileverNm = 9.81 * weaponMassKg * comZMeters;

                // Standard carbines, battle rifles, and DMRs up to ~6.0 kg (~15-30 N*m from buttpad)
                // sit inside a trained operator's comfortable standing isometric torque budget (0% heavy overload).
                // Above ~30 N*m / 6.0 kg (cursed 8 kg M700/M1A ~44 N*m, M249 ~52 N*m, PKM ~61 N*m, PKP ~72 N*m),
                // standing offhand fatigue/instability ramps strongly - halved crouched and ZERO prone/mounted/bipod!
                double excessTorqueNm = Math.Max(0.0, standingCantileverNm - 30.0);
                double torqueOverload = excessTorqueNm / 65.0;
                double massOverload = Math.Max(0.0, weaponMassKg - 6.0) / 16.0;
                standingOverload = SafeMath.Clamp((torqueOverload + massOverload) * balanceScale, 0.0, 0.90);

                // Off-axis front-rail clutter (stacked tacticals/flashlights past 1 standard LAM ~0.30 kg).
                // Top-heavy optic height & roll inertia are now handled directly by true 3D TopHeavyLoad below!
                double effOffAxisKg = usedMeasured3DMass
                    ? Math.Max(frontAccWt, mods.Mass3D.OffAxisMassKg)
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

        // 5. Slot-Aware Muzzle Device Physics (strictly gas-only!)
        double muzzleMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.MuzzleRecoilPct, -45.0, 20.0, 0.0)) / 100.0;
        double brakeGasEff = 0.0;
        double compPortFrac = 0.0;
        double backpressure = SafeMath.FiniteClamp(mods.MuzzleBackpressure, 0.0, 0.80, 0.0);
        double blastConcussion = uncorkMult * (pGasRaw / Math.Max(0.5, pRawTotal));

        if (strictSandboxParity)
        {
            switch (mods.MuzzleType)
            {
                case MuzzleType.FlashHider:
                    brakeGasEff = Math.Min(0.15, muzzleMag * 1.2);
                    blastConcussion *= 0.90;
                    break;
                case MuzzleType.MuzzleBrake:
                    brakeGasEff = Math.Min(brakeMaxCut, 0.22 + muzzleMag * 2.4);
                    compPortFrac = Math.Min(compMaxPort * 0.45, muzzleMag * 0.06);
                    blastConcussion *= 1.45;
                    break;
                case MuzzleType.Compensator:
                    brakeGasEff = Math.Min(Math.Min(0.45, brakeMaxCut * 0.65), 0.12 + muzzleMag * 1.8);
                    compPortFrac = Math.Min(compMaxPort, compMaxPort * 0.28 + muzzleMag * (compMaxPort * 5.5));
                    blastConcussion *= 1.25;
                    break;
                case MuzzleType.Suppressor:
                    brakeGasEff = Math.Min(suppMaxCut, 0.16 + muzzleMag * 1.4);
                    if (mods.MuzzleSealedAdapterPresent)
                        brakeGasEff = Math.Min(suppMaxCut, brakeGasEff + 0.03);
                    backpressure = Math.Max(backpressure, 0.30);
                    blastConcussion *= 0.22;
                    break;
                case MuzzleType.FlowSuppressor:
                    brakeGasEff = Math.Min(suppMaxCut, 0.18 + muzzleMag * 1.5);
                    if (mods.MuzzleSealedAdapterPresent)
                        brakeGasEff = Math.Min(suppMaxCut, brakeGasEff + 0.03);
                    backpressure = Math.Max(backpressure, 0.08);
                    blastConcussion *= 0.28;
                    break;
                case MuzzleType.BlastDiffuser:
                    brakeGasEff = Math.Min(0.18, 0.06 + muzzleMag * 1.2);
                    blastConcussion *= 0.65;
                    break;
                default: // Bare
                    break;
            }

            brakeGasEff = SafeMath.Clamp(brakeGasEff * brakeScale, 0.0, 0.85);
        }
        else
        {
            // Physically calibrated muzzle physics with smooth diminishing-returns tier curves
            // so budget -> mid -> top-tier brakes & suppressors stay cleanly distinct without flatlining early:
            // - Multi-chamber rearward-angled brakes deflect gas past 90 deg (eta up to ~0.95-1.25 -> 25-40% total rifle impulse cut).
            // - Conventional baffle suppressors trap/cool more gas than flow-through cans, at the cost of higher backpressure.
            // - Pure flash hiders have minimal recoil reduction (only modest blast diffusion + tip mass).
            switch (mods.MuzzleType)
            {
                case MuzzleType.FlashHider:
                    brakeGasEff = Math.Min(0.10, muzzleMag * 0.80);
                    blastConcussion *= 0.88;
                    break;
                case MuzzleType.MuzzleBrake:
                    double brakeFloor = Math.Min(0.28, brakeMaxCut);
                    brakeGasEff = brakeFloor + (brakeMaxCut - brakeFloor) * (1.0 - Math.Exp(-muzzleMag / 0.078));
                    compPortFrac = Math.Min(compMaxPort * 0.50, muzzleMag * 0.07);
                    blastConcussion *= 1.45;
                    break;
                case MuzzleType.Compensator:
                    double compGasCap = Math.Min(0.68, brakeMaxCut * 0.72);
                    double compFloor = Math.Min(0.16, compGasCap);
                    brakeGasEff = compFloor + (compGasCap - compFloor) * (1.0 - Math.Exp(-muzzleMag / 0.095));
                    compPortFrac = Math.Min(compMaxPort, compMaxPort * 0.28 + (compMaxPort * 0.72) * (1.0 - Math.Exp(-muzzleMag / 0.085)));
                    blastConcussion *= 1.25;
                    break;
                case MuzzleType.Suppressor:
                    double suppFloor = Math.Min(0.22, suppMaxCut);
                    brakeGasEff = suppFloor + (suppMaxCut - suppFloor) * (1.0 - Math.Exp(-muzzleMag / 0.110));
                    if (mods.MuzzleSealedAdapterPresent)
                        brakeGasEff = Math.Min(suppMaxCut, brakeGasEff + 0.03);
                    backpressure = Math.Max(backpressure, 0.28);
                    blastConcussion *= 0.22;
                    break;
                case MuzzleType.FlowSuppressor:
                    // Flow-through cans vent gas forward faster -> less recoil reduction than baffled cans, much less blowback.
                    double flowCap = suppMaxCut * 0.72;
                    double flowFloor = Math.Min(0.16, flowCap);
                    brakeGasEff = flowFloor + (flowCap - flowFloor) * (1.0 - Math.Exp(-muzzleMag / 0.110));
                    if (mods.MuzzleSealedAdapterPresent)
                        brakeGasEff = Math.Min(flowCap, brakeGasEff + 0.025);
                    backpressure = Math.Max(backpressure, 0.07);
                    blastConcussion *= 0.28;
                    break;
                case MuzzleType.BlastDiffuser:
                    // Outer blast-forwarding shroud (BMD / CRD / Warden) channels side-baffle jets forward:
                    // retains only modest gas expansion damping (~12-24% gas cut -> ~4-8% total impulse cut
                    // vs ~25-35% for an open brake), zero backpressure, and significantly cuts side blast shock.
                    brakeGasEff = Math.Min(0.24, 0.08 + muzzleMag * 1.8);
                    blastConcussion *= 0.65;
                    break;
                default: // Bare
                    break;
            }

            brakeGasEff = SafeMath.Clamp(brakeGasEff * brakeScale, 0.0, 1.30);
        }

        backpressure = SafeMath.Clamp(backpressure * bpScale, 0.0, 0.95);

        double pGasEff = pGasRaw * (1.0 - brakeGasEff);
        double pTotalUnscaled = Math.Max(0.45 * pBullet, pBullet + pGasEff);
        double gasFraction = pGasRaw / pRawTotal;
        double brakeReductionPct = (1.0 - pTotalUnscaled / pRawTotal) * 100.0;

        // Apply GlobalRecoilScale cleanly to total impulse and compensator torque together
        double pTotal = pTotalUnscaled * globalScale;
        double compTorqueNms = compPortFrac * pGasRaw * muzzleDistM * compScale * globalScale;

        // 6. Stock Coupling, Rubber Buttpad Cushioning, & Bore-Axis Shoulder-Pocket Lever Arm h
        double stockMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.StockRecoilPct, -60.0, 20.0, 0.0)) / 100.0;
        double baseInlineOffset = SafeMath.FiniteClamp(spec.BoreOffsetInlineM, 0.005, 0.065, 0.019);
        double stockCoupling;
        double boreOffsetM;
        double shoulderLateralM;
        double cheekShockFactor;
        double buttpadDampingBonus = 0.0;
        double gripYawJitterMult = 1.0;
        double gripRollStabilityMult = 1.0;
        bool activeButtpad = !strictSandboxParity && hasStock && mods.HasButtpad;

        if (unstockedPistol)
        {
            stockCoupling = 0.0;
            // Trained two-hand thumbs-forward pistol hold pivots around the locked wrist (~20mm below web-of-hand HOB).
            boreOffsetM = strictSandboxParity ? baseInlineOffset : (baseInlineOffset + 0.020);
            shoulderLateralM = 0.0;
            // High-impulse magnum hand cannons (.50 AE, .44 Mag, 12.7x55 RSh-12) deliver real blast & wrist jolt;
            // service pistols (9mm, 5.7, .45 <= 5.2 N*s) remain crisp at 0.12.
            double magnumShock = strictSandboxParity ? 0.0 : SafeMath.Clamp((pTotalUnscaled - 5.2) / 5.0, 0.0, 1.0);
            cheekShockFactor = 0.12 + 0.24 * magnumShock;
        }
        else if (mods.StockType == StockType.FoldedOrNone)
        {
            stockCoupling = 0.05;
            // Two-handed stockless/folded carbine push-pull grip keeps effective pivot below bore by ~22mm.
            boreOffsetM = strictSandboxParity ? (baseInlineOffset + 0.028) : (baseInlineOffset + 0.022);
            shoulderLateralM = 0.009;
            // High-impulse stockless cannons (sawed-off 7.62x54R Obrez, sawed-off 12ga MP-43) produce violent
            // close-range muzzle blast & visual jolt; mild intermediate/subsonic folded carbines (SR-3M) stay at 0.28.
            double stocklessBlastShock = strictSandboxParity
                ? 0.0
                : SafeMath.Clamp((pTotalUnscaled - 6.2) / 5.0, 0.0, 1.0) * SafeMath.Clamp(uncorkMult, 1.0, 1.35);
            cheekShockFactor = SafeMath.Clamp(0.28 + 0.44 * stocklessBlastShock, 0.28, 0.80);
        }
        else
        {
            // Stocked pistol / carbine conversion kit drops wrist bore offset toward shoulder-pocket inline level
            double effInlineOffset = spec.IsPistol ? Math.Min(baseInlineOffset, 0.022) : baseInlineOffset;
            // Realistic diminishing returns on buttstock upgrades: at parity=1.0 starts at stockBaseQ (0.78)
            // up to ceiling (0.96) at -36% stock recoil; lowering PartParityScale toward 0% tightens toward Pure Sim.
            double effStockBaseQ = strictSandboxParity
                ? stockBaseQ
                : SafeMath.Clamp(stockBaseQ + (1.0 - parity) * 0.06, 0.50, 0.94);
            double stockCeiling = Math.Max(effStockBaseQ, strictSandboxParity ? 0.95 : 0.96);
            double stockFullSpan = strictSandboxParity ? 0.40 : 0.36;
            stockCoupling = Math.Min(1.0, effStockBaseQ + (stockCeiling - effStockBaseQ) * Math.Min(1.0, stockMag / stockFullSpan));
            double stockQuality = Math.Max(0.5, stockCoupling / 0.84);
            double dropAdd;
            if (mods.StockType == StockType.Inline)
            {
                dropAdd = 0.0;
                cheekShockFactor = 0.65 / Math.Max(0.5, stockQuality);
            }
            else if (mods.StockType == StockType.DropComb)
            {
                dropAdd = 0.007;
                cheekShockFactor = 0.85 / Math.Max(0.5, stockQuality);
            }
            else
            {
                dropAdd = 0.005;
                stockCoupling *= 0.86;
                cheekShockFactor = 1.08 / Math.Max(0.5, stockQuality);
            }

            // Raising the stock comb (+stockVerticalDeltaM) moves shoulder contact closer to bore line -> reduces boreOffsetM.
            double effBoreTrim = strictSandboxParity ? stockBoreTrim : (stockBoreTrim * (0.55 + 0.45 * parity));
            double baseBoreOffset = (effInlineOffset + dropAdd) * (1.04 - effBoreTrim * stockMag);
            // Real 3D buttpad-height refinement when measured directly from stock mesh bounds:
            // deep drop-comb rifle stocks (e.g. Mosin wood stock at 72 mm drop) genuinely have a larger bore-to-shoulder
            // lever arm than inline AR tubes (~30 mm drop), producing authentically stronger muzzle rise.
            if (!strictSandboxParity && SafeMath.IsFinite(mods.MeasuredButtpadDropM)
                && mods.MeasuredButtpadDropM > 0.005 && mods.MeasuredButtpadDropM < 0.14)
            {
                double refDrop = mods.StockType == StockType.Inline ? 0.030 : 0.042;
                double dropTrim = SafeMath.Clamp((mods.MeasuredButtpadDropM - refDrop) * 0.45, -0.006, 0.015);
                baseBoreOffset += dropTrim;
            }
            boreOffsetM = SafeMath.Clamp(baseBoreOffset - stockVerticalDeltaM, 0.006, 0.095);
            shoulderLateralM = mods.StockType == StockType.Inline ? 0.0045 : 0.0065;

            // Rubber recoil buttpad (6G15U, MOE RBP, DD TCS, SCAR pad, Ultima pad, ACE pad):
            // grips shoulder pocket to cut lateral slip & cheek shock and increases linear shoulder Z damping.
            if (activeButtpad && buttpadScale > 1e-4)
            {
                double padMag = Math.Max(0.01, -SafeMath.FiniteClamp(mods.ButtpadRecoilPct, -15.0, 5.0, -1.0)) / 100.0;
                double padStrength = SafeMath.Clamp(0.45 + padMag * 14.0, 0.50, 1.0) * buttpadScale;
                cheekShockFactor *= SafeMath.Clamp(1.0 - 0.24 * padStrength, 0.45, 1.0);
                shoulderLateralM *= SafeMath.Clamp(1.0 - 0.12 * padStrength, 0.60, 1.0);
                gripYawJitterMult *= SafeMath.Clamp(1.0 - 0.05 * padStrength, 0.82, 1.0);
                buttpadDampingBonus += SafeMath.Clamp(0.22 * padStrength, 0.0, 0.55);
                stockCoupling = Math.Min(1.0, stockCoupling + Math.Min(0.06, 0.025 * padStrength));
            }
        }
        stockCoupling = SafeMath.Clamp(stockCoupling * stockScale, 0.0, 1.0);

        // 6B. Bore-Centered Recoil Force Attenuation from Above/Below & Lateral 3D Gear Distribution:
        //   - Recoil force acts rearward along the bore axis (X=0, Y=0).
        //   - Mass ABOVE the bore raises CoM_y toward/above bore -> mild real inertial pitch reduction
        //     (bounded so tall bricks can't zero out climb), massively traded for inverted-pendulum
        //     TopHeavyLoad & high I_roll roll instability!
        //   - Mass BELOW the bore lowers CoM_y -> acts like a boat keel (calmer roll stability), with a
        //     small honest vertical bore-to-CoM lever shift.
        //   - Asymmetric side-rail mass (CoM_x != 0) creates real lateral yaw torque (-CoM_x * F_recoil).
        double topHeavyLoad = 0.0;
        double keelStabilityBonus = 0.0;
        double asymYawLeverM = 0.0;
        if (!strictSandboxParity)
        {
            if (boreComScale > 1e-4)
            {
                double comYRef = unstockedPistol ? -0.025 : -0.020;
                double comYDelta = comYMeters - comYRef;
                double boreComShiftM = SafeMath.Clamp(-comYDelta * 0.10 * boreComScale, -0.0035, 0.0030);
                boreOffsetM = SafeMath.Clamp(boreOffsetM + boreComShiftM, 0.006, 0.095);

                // Lateral CoM asymmetry: heavy gear on +X (right rail) shifts CoM right of bore line ->
                // rearward bore thrust to the left of CoM kicks nose left (-Yaw). Balanced L+R cancels to 0!
                asymYawLeverM = SafeMath.Clamp(-comXMeters * 0.60 * boreComScale, -0.016, 0.016);
            }

            if (!unstockedPistol)
            {
                // Roll cant torque is resisted by the hands cradling the receiver (~20 mm below bore),
                // not pushed artificially upward by a deep drop-comb stock toe.
                double rollAxisDropM = Math.Min(boreOffsetM, 0.020);
                double yAboveSupport = comYMeters + rollAxisDropM;
                if (yAboveSupport > 0.008 && balanceScale > 1e-4)
                {
                    double topHeavyTorqueNm = weaponMassKg * 9.81 * (yAboveSupport - 0.008);
                    double rollRef = 0.012 + weaponMassKg * 0.0038;
                    double rollBulkExcess = Math.Max(0.0, iRoll - rollRef);
                    // Blend roll-bulk excess smoothly from 0 at the 8 mm threshold so crossing it never creates a step cliff
                    double topBlend = SafeMath.Clamp((yAboveSupport - 0.008) / 0.022, 0.0, 1.0);
                    topHeavyLoad = SafeMath.Clamp(
                        (topHeavyTorqueNm / 3.6 + (rollBulkExcess / 0.052) * topBlend) * balanceScale,
                        0.0, 1.0);
                }
                else if (yAboveSupport < -0.004 && boreComScale > 1e-4)
                {
                    // Below-bore keel (heavy mag/underbarrel mass below support axis) calms roll cant wobble
                    keelStabilityBonus = SafeMath.Clamp((-yAboveSupport - 0.004) * 5.0 * boreComScale, 0.0, 0.18);
                }
            }
        }

        // Keep compensator downward torque bounded below upward bore torque so extreme comps/sliders never dive muzzle downward
        compTorqueNms = Math.Min(compTorqueNms, 0.85 * pTotal * boreOffsetM);

        // 7. Handguard Reach, Continuous 3D Foregrip Pose Specialization (cliff-free Vertical <-> Hybrid <-> Angled / 45-deg / Enclosed),
        //    and Tunable BSG Part Stat Bleed-In (Handguard rigidity, Pistol Grip stability, Upper Receiver smoothness)
        double foregripMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.ForegripRecoilPct, -25.0, 15.0, 0.0)) / 100.0;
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
        double minPhysicalReach = strictSandboxParity ? 0.14 : 0.08;
        double effReachM = SafeMath.FiniteClamp(mods.HandguardReachM, minPhysicalReach, maxPhysicalReach, 0.28);
        if (!strictSandboxParity && mods.HasCustomForegripReach && Math.Abs(wcInfluence - 1.0) > 1e-6)
        {
            effReachM = SafeMath.Clamp(0.28 + (effReachM - 0.28) * wcInfluence, minPhysicalReach, maxPhysicalReach);
        }

        // 7B. Two-Arm PMC Biomechanics (Left Support Arm + Right Firing Arm + Stock LOP + Pistol Grip Fit)
        //     Evaluated at baseline Right-Shoulder ADS here for Snapshot / Inspector / X-Ray;
        //     RecoilSimulator & WeaponHandlingModel re-evaluate live (LeftStance, Ads) dynamically!
        double handDropBelowBoreM = activeForegripStyle switch
        {
            ForegripStyle.Vertical or ForegripStyle.Enclosed => 0.065,
            ForegripStyle.Angled => 0.032,
            _ => 0.045,
        };
        double firingHandDropM = (!strictSandboxParity && SafeMath.IsFinite(mods.MeasuredFiringHandDropM)
            && mods.MeasuredFiringHandDropM >= 0.025 && mods.MeasuredFiringHandDropM <= 0.15)
            ? mods.MeasuredFiringHandDropM
            : 0.075;
        double pistolGripFit = 0.5;
        if (!strictSandboxParity && mods.HasPistolGrip)
        {
            double pgErgoN = SafeMath.Clamp((SafeMath.FiniteOr(mods.PistolGripErgonomics, 5.0) - 2.0) / 13.0, 0.0, 1.0);
            double pgRecN = SafeMath.Clamp((-SafeMath.FiniteClamp(mods.PistolGripRecoilPct, -10.0, 10.0, 0.0)) / 4.0, 0.0, 1.0);
            pistolGripFit = SafeMath.Clamp(0.25 + 0.55 * pgErgoN + 0.20 * pgRecN, 0.0, 1.0);
        }
        TwoArmRigParams armRig = (!strictSandboxParity && hasStock && !spec.IsPistol && supportArmScale > 1e-4)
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

        // Tunable BSG stat bleed-in for pistol grip (trigger-hand control), handguard rigidity, and upper receiver/slide.
        // Scales linearly with PartParityScale and each slot's dedicated F12 multiplier (strictly 0.0 in Pure Sim / strictSandboxParity!).
        double pgControl = 0.0;
        double pgYawJitCut = 0.0;
        double hgRigidity = 0.0;
        double hgYawJitCut = 0.0;
        double recControl = 0.0;
        double recBcgCut = 0.0;
        double recYawJitCut = 0.0;

        if (!strictSandboxParity && parity > 1e-4)
        {
            if (mods.HasPistolGrip && pgScale > 1e-4)
            {
                // Calibrated for BOTH vanilla high-Ergo (+5..+15) AND live-rebalanced -Recoil% (-1.5%, +5e) pistol grips
                double pgErgoDelta = SafeMath.Clamp(SafeMath.FiniteOr(mods.PistolGripErgonomics, 5.0) - 5.0, -5.0, 12.0);
                double pgRecMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.PistolGripRecoilPct, -10.0, 10.0, 0.0)) / 100.0;
                pgControl = SafeMath.Clamp((pgErgoDelta * 0.0040 + pgRecMag * 2.4) * parity * pgScale, -0.035, 0.12);
                pgYawJitCut = SafeMath.Clamp((pgErgoDelta * 0.0040 + pgRecMag * 2.2) * parity * pgScale, -0.035, 0.11);
            }

            if (!unstockedPistol && hgScale > 1e-4)
            {
                double hgMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.HandguardRecoilPct, -12.0, 10.0, 0.0)) / 100.0;
                hgRigidity = SafeMath.Clamp(hgMag * 1.65 * parity * hgScale, 0.0, 0.16);
                hgYawJitCut = SafeMath.Clamp(hgMag * 0.95 * parity * hgScale, 0.0, 0.10);
            }

            if (upperScale > 1e-4)
            {
                double recMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.ReceiverRecoilPct, -12.0, 10.0, 0.0)) / 100.0;
                recControl = SafeMath.Clamp(recMag * 1.10 * parity * upperScale, 0.0, 0.12);
                recBcgCut = SafeMath.Clamp(recMag * 1.40 * parity * upperScale, 0.0, 0.16);
                recYawJitCut = SafeMath.Clamp(recMag * 0.70 * parity * upperScale, 0.0, 0.08);
            }
        }

        // 8. Operating Action, Adjustable Gas Block, & Enhanced/Hydraulic Buffer Tube Damping
        //    (Computed before final leverage/jitter so adjustable gas blocks & hydraulic buffers visibly calm
        //    Stage 2 cyclic horizontal chatter and carrier-bottom shock!)
        bool hasAdjGasBlock = mods.HasAdjustableGasBlock || mods.GasBlockRecoilPct < -0.1;
        double gbMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.GasBlockRecoilPct, -20.0, 10.0, 0.0)) / 100.0;
        double gasBlockCut = strictSandboxParity
            ? Math.Min(gbMaxCut, gbMag * 3.5)
            : (hasAdjGasBlock ? Math.Min(gbMaxCut, 0.10 + gbMag * 4.0) : 0.0);

        double bufferTubeBcgCut = 0.0;
        double bufferDurMult = 1.0;
        BufferTubeTier activeBufferTier = (!strictSandboxParity && hasStock) ? mods.BufferTubeTier : BufferTubeTier.None;
        if (activeBufferTier == BufferTubeTier.Hydraulic && bufTubeScale > 1e-4)
        {
            bufferTubeBcgCut = SafeMath.Clamp(0.20 * bufTubeScale, 0.0, 0.40);
            bufferDurMult = 1.0 + SafeMath.Clamp(0.35 * bufTubeScale, 0.0, 0.70);
            buttpadDampingBonus += SafeMath.Clamp(0.12 * bufTubeScale, 0.0, 0.25);
        }
        else if (activeBufferTier == BufferTubeTier.Enhanced && bufTubeScale > 1e-4)
        {
            double enhMag = SafeMath.Clamp(Math.Max(0.015, -SafeMath.FiniteClamp(mods.BufferTubeRecoilPct, -10.0, 5.0, -2.0) / 100.0), 0.015, 0.04);
            bufferTubeBcgCut = SafeMath.Clamp((0.05 + enhMag * 2.5) * bufTubeScale, 0.0, 0.28);
            bufferDurMult = 1.0 + SafeMath.Clamp(0.15 * bufTubeScale, 0.0, 0.35);
        }

        double totalBcgCut = SafeMath.Clamp(1.0 - (1.0 - gasBlockCut) * (1.0 - bufferTubeBcgCut) * (1.0 - recBcgCut), 0.0, 0.55);
        double totalBcgDamp = 1.0 - totalBcgCut;
        double bcgChatterMult = strictSandboxParity
            ? 1.0
            : SafeMath.Clamp((1.0 - totalBcgCut * 0.32) * (1.0 + backpressure * 0.25), 0.70, 1.45);
        // Inline coaxial closed-bolt blowback (e.g. FN P90 dual guide-rod inline receiver) cycles cleanly along
        // the centerline without heavy open-bolt lateral slap.
        if (!strictSandboxParity && spec.Action == ActionType.StraightBlowback
            && mods.StockType == StockType.Inline && spec.BcgHeightOffsetM <= 0.003)
        {
            bcgChatterMult *= 0.58;
        }

        // Softening reciprocating carrier impact visibly calms cyclic horizontal shake, cheek shock, and mid-burst jump
        // on automatic/gas-operated actions (zero effect on BoltAction!).
        bool isCyclingAction = spec.Action != ActionType.BoltAction && spec.BcgMassKg > 0.05;
        double cycleSmoothBonus = (!strictSandboxParity && isCyclingAction && totalBcgCut > 1e-4)
            ? totalBcgCut * 0.06
            : 0.0;
        if (!strictSandboxParity && isCyclingAction && totalBcgCut > 1e-4)
        {
            cheekShockFactor *= SafeMath.Clamp(1.0 - totalBcgCut * 0.20, 0.72, 1.0);
            gripYawJitterMult *= SafeMath.Clamp(1.0 - totalBcgCut * 0.06 * Math.Min(1.6, bcgChatterScale), 0.88, 1.0);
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
        else if (strictSandboxParity)
        {
            double reachFactor = SafeMath.Clamp(effReachM / 0.28, 1.0 - reachHalf, 1.0 + reachHalf);
            handLeverage = reachFactor * (1.0 + foregripMag * foregripGain);
            handLeverageYaw = handLeverage;
        }
        else
        {
            // Normalize support-hand reach against the gun's available forend (strictly 0.28 m for all full-length
            // rifles/carbines/LMGs; smoothly shorter for ultra-compact bullpups/SMGs like P90 whose entire barrel
            // ahead of the trigger is ~18 cm, so holding the built-in front grip isn't penalized like a rear-stock hold).
            double muzzleAheadM = Math.Max(0.14, muzzleDistM - effectiveLopM);
            double refReachM = SafeMath.Clamp(muzzleAheadM * 0.58, 0.10, 0.28);
            double bullpupGripShift = (spec.IsBullpup && hasStock && refReachM > 0.20) ? 0.05 : 0.0;
            double reachFactor = SafeMath.Clamp((effReachM + bullpupGripShift) / refReachM, 1.0 - reachHalf, 1.0 + reachHalf);
            double fgTierScale = foregripGain * (0.35 + 0.65 * parity);

            double fgPitchMult = 1.0;
            double fgYawMult = 1.0;
            double fgYawJit = 1.0;

            if (hasForegrip)
            {
                // Continuous, cliff-free palm-orientation tilt driven by real 3D GripPose geometry:
                //   bias = -1.0 (upright vertical): ~1.24x pitch / 0.72x yaw
                //   bias =  0.0 (stubby / hybrid):  ~1.00x pitch / 1.00x yaw
                //   bias = +1.0 (angled cradle):    ~0.76x pitch / 1.28x yaw
                // No 3x cliffs, so higher-stat grips (e.g. -3.5% BCM Mod 3) never invert below weaker vertical grips!
                double bias = activePose.AngledBias;
                double cant = activePose.Cant45Score;
                double encl = activePose.EnclosedScore;
                double posBias = Math.Max(0.0, bias);

                double tiltPitch = SafeMath.Clamp(1.0 - 0.15 * bias * poseInf, 0.65, 1.35);
                double tiltYaw = SafeMath.Clamp(1.0 + 0.28 * bias * poseInf, 0.55, 1.50);

                double basePitch = Math.Max(0.0, 0.030 + (0.028 * encl + 0.014 * cant) * poseInf);
                double baseYaw = Math.Max(0.0, 0.032 + (0.022 * bias + 0.024 * encl + 0.026 * cant) * poseInf);

                fgPitchMult = 1.0 + basePitch + foregripMag * fgTierScale * tiltPitch;
                fgYawMult = 1.0 + baseYaw + foregripMag * fgTierScale * 0.55 * tiltYaw;

                double jitFromPose = 0.024 + (0.038 * posBias + 0.044 * cant + 0.032 * encl) * poseInf;
                double jitFromStat = foregripMag * (0.48 + 0.45 * posBias * poseInf) * (0.40 + 0.60 * parity);
                fgYawJit = SafeMath.Clamp(1.0 - jitFromPose - jitFromStat, 0.78, 1.0);

                gripRollStabilityMult = SafeMath.Clamp(1.0 - 0.06 - (0.06 * posBias + 0.26 * cant + 0.16 * encl) * poseInf, 0.50, 1.0);
                shoulderLateralM *= SafeMath.Clamp(1.0 - (0.24 * cant + 0.12 * encl) * poseInf, 0.50, 1.0);
            }

            double furnitureStability = 1.0 + hgRigidity + pgControl + recControl + cycleSmoothBonus;
            double furnitureStabilityYaw = 1.0 + (hgRigidity + pgControl + recControl + cycleSmoothBonus) * 0.45;
            // Apply Right-ADS baseline two-arm leverage efficiency here; RecoilSimulator applies live delta for LeftStance/Hipfire!
            handLeverage = reachFactor * fgPitchMult * furnitureStability * baseTwoArm.CombinedLeverageMult;
            handLeverageYaw = reachFactor * fgYawMult * furnitureStabilityYaw * baseTwoArm.CombinedLeverageMult;
            gripYawJitterMult *= SafeMath.Clamp(fgYawJit * (1.0 - hgYawJitCut - pgYawJitCut - recYawJitCut), 0.76, 1.15);
        }
        handLeverage = SafeMath.Clamp(handLeverage * gripScale, 0.35, 2.40);
        handLeverageYaw = SafeMath.Clamp(handLeverageYaw * gripScale, 0.35, 2.40);
        gripYawJitterMult = SafeMath.Clamp(gripYawJitterMult, 0.80, 1.25);

        double ergoClamped = SafeMath.FiniteClamp(mods.TotalErgonomics, 0.0, 100.0, 50.0);
        double ergoFactor = (1.0 - ergoHalf) + (ergoClamped / 100.0) * (2.0 * ergoHalf);

        double bpMult = (1.0 + backpressure * 0.75) * totalBcgDamp;
        double rpm = SafeMath.FiniteClamp(spec.Rpm, 20.0, 2000.0, 650.0);
        double cyclePeriod = 60.0 / Math.Max(180.0, rpm);
        double safeCap = 0.76 * pTotal;
        double bcgMass = SafeMath.FiniteClamp(spec.BcgMassKg, 0.0, 2.5, 0.35);
        double bcgHeight = SafeMath.FiniteClamp(spec.BcgHeightOffsetM, -0.04, 0.05, 0.005);

        // Gently couple BCG velocity to cartridge impulse in live mode so weak/subsonic rounds cycle softer
        // than magnum loads (instead of slamming the rear trunnion at identical fixed speed).
        double pDriveRifle = strictSandboxParity ? 1.0 : SafeMath.Clamp(Math.Sqrt(pTotalUnscaled / 6.0), 0.60, 1.35);
        double pDriveSmg = strictSandboxParity ? 1.0 : SafeMath.Clamp(Math.Sqrt(pTotalUnscaled / 3.2), 0.58, 1.35);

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
                bcgPitchLever = strictSandboxParity ? ((boreOffsetM + bcgHeight) * 0.15) : (boreOffsetM + bcgHeight);
                break;
            case ActionType.DirectImpingement:
                bcgImp = Math.Min(safeCap, bcgMass * 3.4 * pDriveRifle * bpMult * globalScale * bcgScale);
                bcgRet = 0.28 * bcgImp;
                tBottom = Math.Min(0.028, cyclePeriod * 0.38); durBottom = 0.017; tReturn = Math.Min(0.068, cyclePeriod * 0.88);
                bcgPitchLever = strictSandboxParity ? ((boreOffsetM + bcgHeight) * 0.92) : (boreOffsetM + bcgHeight);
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
                // Unlocked breech: ~80% of cartridge impulse accelerates the bolt directly rearward.
                bcgImp = strictSandboxParity
                    ? Math.Min(0.78 * pTotal, bcgMass * 3.4 * (1.0 + 0.55 * backpressure) * globalScale * bcgScale)
                    : SafeMath.Clamp(0.80 * pTotal * (1.0 + 0.15 * backpressure) * totalBcgDamp * globalScale * bcgScale, 0.0, 0.88 * pTotal);
                bcgRet = 0.42 * bcgImp;
                tBottom = Math.Min(0.020, cyclePeriod * 0.28); durBottom = 0.0060; tReturn = Math.Min(0.060, cyclePeriod * 0.80);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.DelayedBlowback:
                bcgImp = Math.Min(0.65 * pTotal, bcgMass * 2.2 * pDriveSmg * (1.0 + 0.45 * backpressure) * totalBcgDamp * globalScale * bcgScale);
                bcgRet = 0.24 * bcgImp;
                tBottom = Math.Min(0.026, cyclePeriod * 0.36); durBottom = 0.016; tReturn = Math.Min(0.066, cyclePeriod * 0.86);
                bcgPitchLever = strictSandboxParity ? ((boreOffsetM + bcgHeight) * 0.82) : (boreOffsetM + bcgHeight);
                break;
            case ActionType.RedirectedBolt:
                bcgImp = Math.Min(0.62 * pTotal, bcgMass * 4.2 * pDriveSmg * totalBcgDamp * globalScale * bcgScale);
                bcgRet = 0.25 * bcgImp;
                tBottom = Math.Min(0.017, cyclePeriod * 0.32); durBottom = 0.010; tReturn = Math.Min(0.046, cyclePeriod * 0.84);
                bcgPitchLever = -0.0055;
                break;
            default: // PistolTiltBarrel
                bcgImp = Math.Min(0.68 * pTotal, bcgMass * 4.3 * pDriveSmg * (1.0 - recBcgCut) * globalScale * bcgScale);
                bcgRet = 0.32 * bcgImp;
                if (strictSandboxParity)
                {
                    tBottom = Math.Min(0.016, cyclePeriod * 0.32); durBottom = 0.007; tReturn = Math.Min(0.052, cyclePeriod * 0.82);
                }
                else
                {
                    // Real 9mm pistol slide bottoms out in ~9-11 ms and returns in ~38-42 ms (not 52 ms from EFT bFirerate=30).
                    double pistolCycle = Math.Min(cyclePeriod, 0.050);
                    tBottom = Math.Min(0.011, pistolCycle * 0.24); durBottom = 0.0065; tReturn = Math.Min(0.042, pistolCycle * 0.84);
                }
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
        }
        if (bcgImp > 0.0 && bufferDurMult > 1.0)
            durBottom = Math.Min(0.032, durBottom * bufferDurMult);

        // 9. Mechanical MOA (diagnostic display only; EFT applies MOA natively on bullet spawn)
        double dur = SafeMath.FiniteClamp(mods.Durability, 30.0, 100.0, 100.0);
        double wear = Math.Max(0.0, (95.0 - dur) / 55.0);
        double effMoa = Math.Max(0.3, SafeMath.FiniteClamp(spec.BaseMoa, 0.2, 40.0, 2.0) * (1.0 + 2.4 * wear * wear));

        // 10. Rifling Spin-Up Roll Torque (strictly 0 for smoothbore shotguns)
        double riflingRollImpulse = 0.0;
        if (!spec.IsSmoothbore && SafeMath.IsFinite(spec.RiflingTwistM) && spec.RiflingTwistM > 0.02)
        {
            double omegaBullet = 2.0 * Math.PI * actualV / spec.RiflingTwistM;
            double rBullet = 0.5 * SafeMath.FiniteClamp(ammo.BulletDiameterMm, 2.0, 25.0, 7.62) * 1e-3;
            double riflingSign = spec.RiflingTwistRight ? -1.0 : 1.0;
            riflingRollImpulse = riflingSign * (0.5 * mB * rBullet * rBullet) * omegaBullet * 14.0 * globalScale;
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
