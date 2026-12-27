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
        double wcInfluence = SafeMath.FiniteClamp(mult.WeaponCustomizerInfluence, 0.0, 1.5, 1.0);
        double brakeMaxCut = SafeMath.FiniteClamp(mult.MuzzleBrakeMaxGasCut, 0.10, 0.85, 0.62);
        double compMaxPort = SafeMath.FiniteClamp(mult.CompensatorMaxPortFrac, 0.002, 0.050, 0.018);
        double suppMaxCut = SafeMath.FiniteClamp(mult.SuppressorMaxGasCut, 0.05, 0.70, 0.38);
        double stockBaseQ = SafeMath.FiniteClamp(mult.StockBaseQuality, 0.50, 1.00, 0.84);
        double stockBoreTrim = SafeMath.FiniteClamp(mult.StockBoreTrimGain, 0.0, 0.60, 0.24);
        double foregripGain = SafeMath.FiniteClamp(mult.ForegripRecoilGain, 0.0, 3.50, 1.45);
        double reachHalf = SafeMath.FiniteClamp(mult.ReachInfluenceHalfSpan, 0.0, 0.40, 0.14);
        double ergoHalf = SafeMath.FiniteClamp(mult.ErgoInfluenceHalfSpan, 0.0, 0.40, 0.12);
        double gbMaxCut = SafeMath.FiniteClamp(mult.GasBlockMaxBcgCut, 0.0, 0.55, 0.32);
        double wcMaxAxialM = SafeMath.FiniteClamp(mult.WcMaxStockAxialCm, 0.0, 20.0, 10.0) * 0.01;
        double wcMaxVertM = SafeMath.FiniteClamp(mult.WcMaxStockVerticalMm, 0.0, 35.0, 15.0) * 0.001;

        // 1. Mass & Barrel Geometry (strict conservation, safe bounds for any modded item)
        double barrelIn = SafeMath.FiniteClamp(mods.BarrelLengthIn, 2.5, 36.0, 14.5);
        double presetBarrelIn = SafeMath.FiniteClamp(mods.PresetBarrelLengthIn, 2.5, 36.0, barrelIn);
        double refBarrelIn = SafeMath.FiniteClamp(mods.RefBarrelLengthIn, 3.0, 36.0, 16.0);
        double sliderRatio = barrelIn / Math.Max(1.0, presetBarrelIn);
        double uncorkRatio = barrelIn / Math.Max(1.0, refBarrelIn);

        double baseBarrelWt = SafeMath.FiniteClamp(mods.BarrelWeightKg, 0.05, 6.0, 0.50);
        double effBarrelWt = mods.UseDirectLiveTotals
            ? baseBarrelWt
            : Math.Max(0.08, baseBarrelWt * Math.Pow(sliderRatio, 0.85));

        double muzzleWt = SafeMath.FiniteClamp(mods.MuzzleWeightKg, 0.0, 2.5, 0.05);
        bool hasStock = mods.StockType != StockType.FoldedOrNone;
        bool unstockedPistol = spec.IsPistol && !hasStock;
        double stockWt = hasStock ? SafeMath.FiniteClamp(mods.StockWeightKg, 0.0, 4.0, 0.50) : 0.0;
        double ammoMassKg = SafeMath.FiniteClamp(mods.AmmoMassKg, 0.0, 5.0, 0.0);

        double coreMassKg;
        double weaponMassKg;
        if (mods.UseDirectLiveTotals && SafeMath.IsFinite(mods.TotalWeaponWeightKg) && mods.TotalWeaponWeightKg > 0.25)
        {
            weaponMassKg = SafeMath.Clamp(mods.TotalWeaponWeightKg, 0.45, 30.0);
            coreMassKg = Math.Max(0.25, weaponMassKg - effBarrelWt - muzzleWt - stockWt - ammoMassKg);
        }
        else
        {
            coreMassKg = Math.Max(0.30, SafeMath.FiniteClamp(mods.ChassisMassKg, 0.30, 20.0, 1.50));
            weaponMassKg = Math.Max(0.45, coreMassKg + effBarrelWt + muzzleWt + stockWt + ammoMassKg);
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

        // 3. Bullet + Propellant Gas Momentum
        double mB = ammo.ComputeTotalEjectaKg(strictSandboxParity);
        double mP = ammo.ComputePowderMassKg(strictSandboxParity);
        double pBullet = mB * actualV;

        double baseVGas = baseAmmoVel > 650.0 ? 1480.0 : (baseAmmoVel > 380.0 ? 1220.0 : 960.0);
        double uncorkMult = SafeMath.Clamp(Math.Pow(uncorkRatio, -0.28), 0.84, 1.38);
        double pGasRaw = mP * baseVGas * uncorkMult;
        double pRawTotal = Math.Max(1e-6, pBullet + pGasRaw);

        // 4. Rotational Inertia Tensor I = sum(m_i * r_i^2) + WeaponCustomizer Stock Axial Delta
        double barrelLenM = barrelIn * 0.0254;
        double stockAxialDeltaM = hasStock
            ? SafeMath.FiniteClamp(mods.StockAxialDeltaM, -wcMaxAxialM * 0.8, wcMaxAxialM, 0.0) * wcInfluence
            : 0.0;
        double stockVerticalDeltaM = hasStock
            ? SafeMath.FiniteClamp(mods.StockVerticalDeltaM, -wcMaxVertM * 1.2, wcMaxVertM, 0.0) * wcInfluence
            : 0.0;

        double defaultMuzzleDistM = unstockedPistol
            ? (0.12 + barrelLenM)
            : (hasStock ? (0.34 + barrelLenM) : (0.14 + barrelLenM * 0.85));

        double muzzleDistM = (mods.MeasuredMuzzleDistM >= 0.12 && mods.MeasuredMuzzleDistM <= 1.60 && SafeMath.IsFinite(mods.MeasuredMuzzleDistM))
            ? mods.MeasuredMuzzleDistM + stockAxialDeltaM
            : defaultMuzzleDistM + stockAxialDeltaM;
        muzzleDistM = SafeMath.Clamp(muzzleDistM, 0.12, 1.65);

        double iPitch;
        double iYaw;
        double iRoll;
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
        }
        else
        {
            // Extending stock rearward shifts shoulder pivot back by stockAxialDeltaM,
            // increasing moment arms of receiver, magazine, barrel, and muzzle.
            double pivotShift = stockAxialDeltaM;
            double rStock = Math.Max(0.03, (hasStock ? 0.10 : 0.04) + pivotShift * 0.35);
            double rCore = Math.Max(0.08, (hasStock ? 0.30 : 0.13) + pivotShift);
            double rMag = Math.Max(0.10, (hasStock ? 0.34 : 0.16) + pivotShift);
            double rBarrel = Math.Max(0.12, (hasStock ? (0.36 + barrelLenM * 0.5) : (0.18 + barrelLenM * 0.5)) + pivotShift);
            iPitch = stockWt * (rStock * rStock + 0.005)
                   + coreMassKg * (rCore * rCore + 0.014)
                   + ammoMassKg * (rMag * rMag)
                   + effBarrelWt * (rBarrel * rBarrel + (barrelLenM * barrelLenM) / 12.0)
                   + muzzleWt * (muzzleDistM * muzzleDistM);
            iYaw = iPitch * 1.08;
            iRoll = Math.Max(0.006, weaponMassKg * 0.0038);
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
            default: // Bare
                break;
        }

        brakeGasEff = SafeMath.Clamp(brakeGasEff * brakeScale, 0.0, 0.85);
        backpressure = SafeMath.Clamp(backpressure * bpScale, 0.0, 0.95);

        double pGasEff = pGasRaw * (1.0 - brakeGasEff);
        double pTotalUnscaled = pBullet + pGasEff;
        double gasFraction = pGasRaw / pRawTotal;
        double brakeReductionPct = (1.0 - pTotalUnscaled / pRawTotal) * 100.0;

        // Apply GlobalRecoilScale cleanly to total impulse and compensator torque together
        double pTotal = pTotalUnscaled * globalScale;
        double compTorqueNms = compPortFrac * pGasRaw * muzzleDistM * compScale * globalScale;

        // 6. Stock Coupling & Bore-Axis Shoulder-Pocket Lever Arm h
        double stockMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.StockRecoilPct, -60.0, 20.0, 0.0)) / 100.0;
        double baseInlineOffset = SafeMath.FiniteClamp(spec.BoreOffsetInlineM, 0.005, 0.065, 0.019);
        double stockCoupling;
        double boreOffsetM;
        double shoulderLateralM;
        double cheekShockFactor;

        if (unstockedPistol)
        {
            stockCoupling = 0.0;
            boreOffsetM = baseInlineOffset;
            shoulderLateralM = 0.0;
            cheekShockFactor = 0.12;
        }
        else if (mods.StockType == StockType.FoldedOrNone)
        {
            stockCoupling = 0.05;
            boreOffsetM = baseInlineOffset + 0.028;
            shoulderLateralM = 0.009;
            cheekShockFactor = 0.28;
        }
        else
        {
            // Stocked pistol / carbine conversion kit drops wrist bore offset toward shoulder-pocket inline level
            double effInlineOffset = spec.IsPistol ? Math.Min(baseInlineOffset, 0.022) : baseInlineOffset;
            // Realistic diminishing returns on buttstock upgrades: interpolate linearly from stockBaseQ at 0%
            // up to ceiling (0.95) at -40% stock recoil so lowering StockBaseQuality widens the mod gap cleanly.
            double stockCeiling = Math.Max(stockBaseQ, 0.95);
            stockCoupling = Math.Min(1.0, stockBaseQ + (stockCeiling - stockBaseQ) * Math.Min(1.0, stockMag / 0.40));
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
            double baseBoreOffset = (effInlineOffset + dropAdd) * (1.04 - stockBoreTrim * stockMag);
            boreOffsetM = SafeMath.Clamp(baseBoreOffset - stockVerticalDeltaM, 0.006, 0.095);
            shoulderLateralM = mods.StockType == StockType.Inline ? 0.0045 : 0.0065;
        }
        stockCoupling = SafeMath.Clamp(stockCoupling * stockScale, 0.0, 1.0);

        // Keep compensator downward torque bounded below upward bore torque so extreme comps/sliders never dive muzzle downward
        compTorqueNms = Math.Min(compTorqueNms, 0.85 * pTotal * boreOffsetM);

        // 7. Handguard Reach & Foregrip Leverage (diminishing returns prevents meta builds becoming zero-recoil lasers)
        double foregripMag = Math.Max(0.0, -SafeMath.FiniteClamp(mods.ForegripRecoilPct, -25.0, 15.0, 0.0)) / 100.0;
        double maxPhysicalReach = Math.Max(0.24, Math.Min(0.52, muzzleDistM - 0.05));
        double effReachM = SafeMath.FiniteClamp(mods.HandguardReachM, 0.14, maxPhysicalReach, 0.28);
        if (!strictSandboxParity && mods.HasCustomForegripReach && Math.Abs(wcInfluence - 1.0) > 1e-6)
        {
            effReachM = SafeMath.Clamp(0.28 + (effReachM - 0.28) * wcInfluence, 0.14, maxPhysicalReach);
        }

        double handLeverage;
        if (unstockedPistol)
        {
            handLeverage = 0.82;
        }
        else
        {
            double reachFactor = SafeMath.Clamp(effReachM / 0.28, 1.0 - reachHalf, 1.0 + reachHalf);
            handLeverage = reachFactor * (1.0 + foregripMag * foregripGain);
        }
        handLeverage = SafeMath.Clamp(handLeverage * gripScale, 0.35, 2.20);

        double ergoClamped = SafeMath.FiniteClamp(mods.TotalErgonomics, 0.0, 100.0, 50.0);
        double ergoFactor = (1.0 - ergoHalf) + (ergoClamped / 100.0) * (2.0 * ergoHalf);

        // 8. Operating Action & Reciprocating BCG Profile (shared Stage 2/3 lever arm, zero phantom spring torque)
        double gasBlockCut = Math.Min(gbMaxCut, Math.Max(0.0, -SafeMath.FiniteClamp(mods.GasBlockRecoilPct, -20.0, 10.0, 0.0)) / 100.0 * 3.5);
        double bpMult = (1.0 + backpressure * 0.75) * (1.0 - gasBlockCut);
        double rpm = SafeMath.FiniteClamp(spec.Rpm, 20.0, 2000.0, 650.0);
        double cyclePeriod = 60.0 / Math.Max(180.0, rpm);
        double safeCap = 0.76 * pTotal;
        double bcgMass = SafeMath.FiniteClamp(spec.BcgMassKg, 0.0, 2.5, 0.35);
        double bcgHeight = SafeMath.FiniteClamp(spec.BcgHeightOffsetM, -0.04, 0.05, 0.005);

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
                bcgImp = Math.Min(0.12 * pTotal, bcgMass * 1.0 * globalScale * bcgScale);
                bcgRet = 0.15 * bcgImp;
                tBottom = Math.Min(0.028, cyclePeriod * 0.36); durBottom = 0.014; tReturn = Math.Min(0.068, cyclePeriod * 0.85);
                bcgPitchLever = (boreOffsetM + bcgHeight) * 0.15;
                break;
            case ActionType.DirectImpingement:
                bcgImp = Math.Min(safeCap, bcgMass * 3.4 * bpMult * globalScale * bcgScale);
                bcgRet = 0.28 * bcgImp;
                tBottom = Math.Min(0.028, cyclePeriod * 0.38); durBottom = 0.017; tReturn = Math.Min(0.068, cyclePeriod * 0.88);
                bcgPitchLever = (boreOffsetM + bcgHeight) * 0.92;
                break;
            case ActionType.ShortStrokePiston:
                bcgImp = Math.Min(safeCap, bcgMass * 3.9 * bpMult * globalScale * bcgScale);
                bcgRet = 0.30 * bcgImp;
                tBottom = Math.Min(0.024, cyclePeriod * 0.34); durBottom = 0.011; tReturn = Math.Min(0.062, cyclePeriod * 0.84);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.LongStrokePiston:
                bcgImp = Math.Min(safeCap, bcgMass * 3.9 * bpMult * globalScale * bcgScale);
                bcgRet = 0.34 * bcgImp;
                tBottom = Math.Min(0.030, cyclePeriod * 0.36); durBottom = 0.0085; tReturn = Math.Min(0.078, cyclePeriod * 0.85);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.StraightBlowback:
                bcgImp = Math.Min(0.78 * pTotal, bcgMass * 3.4 * (1.0 + 0.55 * backpressure) * globalScale * bcgScale);
                bcgRet = 0.42 * bcgImp;
                tBottom = Math.Min(0.020, cyclePeriod * 0.28); durBottom = 0.0060; tReturn = Math.Min(0.060, cyclePeriod * 0.80);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
            case ActionType.DelayedBlowback:
                bcgImp = Math.Min(0.65 * pTotal, bcgMass * 2.2 * (1.0 + 0.45 * backpressure) * globalScale * bcgScale);
                bcgRet = 0.24 * bcgImp;
                tBottom = Math.Min(0.026, cyclePeriod * 0.36); durBottom = 0.016; tReturn = Math.Min(0.066, cyclePeriod * 0.86);
                bcgPitchLever = (boreOffsetM + bcgHeight) * 0.82;
                break;
            case ActionType.RedirectedBolt:
                bcgImp = Math.Min(0.62 * pTotal, bcgMass * 4.2 * globalScale * bcgScale);
                bcgRet = 0.25 * bcgImp;
                tBottom = Math.Min(0.017, cyclePeriod * 0.32); durBottom = 0.010; tReturn = Math.Min(0.046, cyclePeriod * 0.84);
                bcgPitchLever = -0.0055;
                break;
            default: // PistolTiltBarrel
                bcgImp = Math.Min(0.68 * pTotal, bcgMass * 4.5 * globalScale * bcgScale);
                bcgRet = 0.32 * bcgImp;
                tBottom = Math.Min(0.016, cyclePeriod * 0.32); durBottom = 0.007; tReturn = Math.Min(0.052, cyclePeriod * 0.82);
                bcgPitchLever = boreOffsetM + bcgHeight;
                break;
        }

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
            appliedStockVerticalDeltaM: stockVerticalDeltaM
        );
    }
}
