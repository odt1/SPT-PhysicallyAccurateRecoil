using System;

namespace PhysicallyAccurateRecoil.Core;

public readonly struct HandlingEvaluation
{
    public readonly double HandlingEffort;
    public readonly double AdsSpeedMult;
    public readonly double SwayPitchMult;
    public readonly double SwayYawMult;
    public readonly double SwayRollMult;
    public readonly double AimInSwayAdd;
    public readonly double SpringDampingMult;
    public readonly double SpringFreqMult;

    public HandlingEvaluation(
        double handlingEffort,
        double adsSpeedMult,
        double swayPitchMult,
        double swayYawMult,
        double swayRollMult,
        double aimInSwayAdd,
        double springDampingMult,
        double springFreqMult)
    {
        HandlingEffort = handlingEffort;
        AdsSpeedMult = adsSpeedMult;
        SwayPitchMult = swayPitchMult;
        SwayYawMult = swayYawMult;
        SwayRollMult = swayRollMult;
        AimInSwayAdd = aimInSwayAdd;
        SpringDampingMult = springDampingMult;
        SpringFreqMult = springFreqMult;
    }

    public static readonly HandlingEvaluation Identity = new(
        handlingEffort: 1.0,
        adsSpeedMult: 1.0,
        swayPitchMult: 1.0,
        swayYawMult: 1.0,
        swayRollMult: 1.0,
        aimInSwayAdd: 0.0,
        springDampingMult: 1.0,
        springFreqMult: 1.0);
}

/// <summary>
/// Pure SI biomechanical model for weapon handling (inertia-driven ADS speed, 3D mass-swinging sway),
/// torque-driven arm stamina holding drain, recoil-energy firing stamina drain, and sustained-thrust
/// forward-walking drag. Pure Core math with zero Unity dependencies for full offline unit testing.
/// </summary>
public static class WeaponHandlingModel
{
    // Reference EFT globals (globals.json -> Stamina): HandsCapacity = 80, AimDrainRate = 1.1 / s.
    public const double DefaultHandsCapacity = 80.0;
    public const double DefaultAimDrainRate = 1.1;

    /// <summary>
    /// Computes physics-driven handling modifiers relative to a standard 3.8 kg carbine baseline
    /// (I_p ~ 0.55 kg*m^2, Bal ~ 13 N*m) without ever mutating Gunsmith ErgonomicsTotal.
    /// </summary>
    public static HandlingEvaluation EvaluateHandling(
        in WeaponPhysicsSnapshot s,
        double rawErgonomics,
        bool isPistol,
        Stance stance,
        double handlingInertiaScale,
        double massSwingScale,
        bool leftStance = false,
        bool hasLiveSupportOverride = false,
        double liveSupportReachM = 0.0,
        double liveSupportDropBelowBoreM = 0.0,
        bool isCantedSight = false)
    {
        double inertiaScale = SafeMath.FiniteClamp(handlingInertiaScale, 0.0, 2.5, 1.0);
        double swingScale = SafeMath.FiniteClamp(massSwingScale, 0.0, 2.5, 1.0);
        TwoArmEvaluation liveArm = s.ArmRig.Active
            ? SupportArmBiomechanics.EvaluatePosture(
                in s.ArmRig, leftStance, ads: true,
                hasLiveSupportOverride, liveSupportReachM, liveSupportDropBelowBoreM)
            : TwoArmEvaluation.Neutral;

        bool unstockedPistol = isPistol && s.ActiveStockType == StockType.FoldedOrNone;
        double gravSupport = stance switch
        {
            Stance.Standing => 1.0,
            Stance.Crouched => 0.65,
            Stance.Prone => 0.35,
            Stance.Mounted => 0.35,
            Stance.BipodLoaded => 0.25,
            Stance.BipodUnloaded => 0.35,
            _ => 1.0,
        };

        // Combined rotational + cantilever lift effort normalized to a real 3D buttpad-anchored 3.8 kg M4A1
        // (I_p ~ 0.90 kg*m^2, Bal ~ 16.5 N*m) with smooth sub-linear scaling so 12 kg LMGs don't pin floor clamps.
        double ipRatio = s.PitchInertia / 0.90;
        double ipTerm = ipRatio <= 1.0 ? ipRatio : (1.0 + Math.Pow(ipRatio - 1.0, 0.72));
        double balRatio = unstockedPistol ? (s.WeaponMassKg / 3.8) : (s.StandingCantileverNm / 16.5);
        double balTerm = balRatio <= 1.0 ? balRatio : (1.0 + Math.Pow(balRatio - 1.0, 0.78));
        double massTerm = s.WeaponMassKg / 3.8;
        double effTopHeavy = isCantedSight ? (s.TopHeavyLoad * 0.65) : s.TopHeavyLoad;
        double topTerm = effTopHeavy * (0.35 + 0.65 * gravSupport);
        double clutterTerm = s.RailClutterLoad * (0.30 + 0.70 * gravSupport);

        double effortRaw = ipTerm * 0.44 + balTerm * 0.38 + massTerm * 0.18 + topTerm * 0.62 + clutterTerm * 0.34;
        // Supported stances (Mounted/Bipod/Prone) offload gravity so shouldering/swinging a resting gun feels lighter
        double handlingEffort = effortRaw > 1.0
            ? (1.0 + (effortRaw - 1.0) * (0.45 + 0.55 * gravSupport))
            : effortRaw;

        // ADS Speed multiplier: light carbines/pistols get a subtle crispness boost; heavy 8-12 kg rifles/LMGs
        // and stacked-optic towers genuinely take longer to hoist onto target even if raw Ergo is 40+.
        // Two-arm biomechanics (Stock LOP + Left Reach + Shoulder Swap) adjusts hoist speed naturally.
        double excess = Math.Max(0.0, handlingEffort - 1.0);
        double lightBonus = Math.Max(0.0, 1.0 - handlingEffort) * 0.14 * inertiaScale;
        double armAdsRaw = s.ArmRig.Active ? liveArm.CombinedAdsSpeedMult : s.SupportArm.AdsSpeedMult;
        double armAdsMult = 1.0 + (armAdsRaw - 1.0) * (0.45 + 0.55 * gravSupport);
        double adsSpeedMult = SafeMath.Clamp(
            ((1.0 + lightBonus) / (1.0 + 0.26 * excess * inertiaScale)) * armAdsMult,
            0.38, 1.25);

        // 3D Mass Swinging & Roll Sway (scales MotionReact.SwayFactors X/Y/Z and SwaySpring damping/freq).
        // Kept well-damped on standard carbines so gunplay stays crisp, while heavy front barrels, 12 kg MGs,
        // and high top-heavy optic towers swing and roll noticeably on rapid pans.
        double swingPosture = stance switch
        {
            Stance.Standing => 1.0,
            Stance.Crouched => 0.80,
            Stance.Prone => 0.45,
            Stance.Mounted => 0.40,
            Stance.BipodLoaded => 0.28,
            Stance.BipodUnloaded => 0.45,
            _ => 1.0,
        };

        double iyRatio = s.YawInertia / 0.96;
        double iyTerm = iyRatio <= 1.0 ? iyRatio : (1.0 + Math.Pow(iyRatio - 1.0, 0.72));
        double ipDelta = Math.Max(-0.55, ipTerm - 1.0);
        double iyDelta = Math.Max(-0.55, iyTerm - 1.0);
        double irExcess = Math.Max(0.0, (s.RollInertia / 0.028) - 1.0);

        double armPanRaw = s.ArmRig.Active ? liveArm.CombinedPanSwayMult : s.SupportArm.PanSwayMult;
        double armPanMult = 1.0 + (armPanRaw - 1.0) * swingPosture;
        double armPitchMult = 1.0 + (armPanRaw - 1.0) * 0.50 * swingPosture;
        double swayPitchMult = SafeMath.Clamp(
            (1.0 + (ipDelta * 0.19 + s.RailClutterLoad * 0.18) * swingScale * swingPosture) * armPitchMult,
            0.76, 1.95);
        double swayYawMult = SafeMath.Clamp(
            (1.0 + (iyDelta * 0.21 + s.RailClutterLoad * 0.22) * swingScale * swingPosture) * armPanMult,
            0.76, 2.05);
        double swayRollMult = SafeMath.Clamp(
            1.0 + (effTopHeavy * 0.95 + irExcess * 0.22 + s.RailClutterLoad * 0.28 - s.KeelStabilityBonus) * swingScale * swingPosture,
            0.72, 2.60);

        // Subtle aim-in settle sway boost on overloaded / top-heavy builds (never blocks sight picture)
        double aimInSwayAdd = SafeMath.Clamp(
            (s.StandingOverload * 0.42 + effTopHeavy * 0.36 + s.RailClutterLoad * 0.22) * swingScale * swingPosture,
            0.0, 0.55);

        // Gentle spring overshoot only above standard carbine inertia (keeps M4/AK snappy)
        double overshootDrive = Math.Max(0.0, handlingEffort - 1.25) * 0.10 + effTopHeavy * 0.22;
        double springDampingMult = SafeMath.Clamp(1.0 - overshootDrive * swingScale * swingPosture, 0.74, 1.04);
        double springFreqMult = SafeMath.Clamp(1.0 - overshootDrive * 0.75 * swingScale * swingPosture, 0.76, 1.05);

        return new HandlingEvaluation(
            handlingEffort: handlingEffort,
            adsSpeedMult: adsSpeedMult,
            swayPitchMult: swayPitchMult,
            swayYawMult: swayYawMult,
            swayRollMult: swayRollMult,
            aimInSwayAdd: aimInSwayAdd,
            springDampingMult: springDampingMult,
            springFreqMult: springFreqMult);
    }

    /// <summary>
    /// Computes standing baseline arm stamina drain rate (stamina/sec on EFT's 80-point HandsCapacity bar,
    /// Strength 0, healthy arms) from isometric shoulder-cantilever torque + top-heavy roll holding effort.
    /// Anchored to the user baseline: ~30 seconds standing ADS for an unmodded 11.5 kg PKM (45.4 N*m).
    /// </summary>
    public static double ComputeAdsHoldingDrainPerSec(
        in WeaponPhysicsSnapshot s,
        double rawErgonomics,
        bool isPistol,
        double holdScale,
        bool leftStance = false,
        bool hasLiveSupportOverride = false,
        double liveSupportReachM = 0.0,
        double liveSupportDropBelowBoreM = 0.0)
    {
        double scale = SafeMath.FiniteClamp(holdScale, 0.05, 4.0, 1.0);
        bool unstockedPistol = isPistol && s.ActiveStockType == StockType.FoldedOrNone;

        // Effective holding torque (N*m): real 3D buttpad gravity torque M*g*CoM_z + wrist roll-fighting load.
        double baseTorqueNm = unstockedPistol
            ? Math.Max(1.8, s.WeaponMassKg * 3.0)
            : Math.Max(2.5, s.StandingCantileverNm);
        double effTorqueNm = baseTorqueNm + s.TopHeavyLoad * 18.0 + s.RailClutterLoad * 10.0;

        // Rohmert super-linear isometric endurance curve anchored to real 3D buttpad-measured PKM (~61 N*m -> ~30 s):
        //   Pistol (~3 Nm)         -> ~0.43/s (~185 s)
        //   M4A1   (~16 Nm)        -> ~0.78/s (~102 s)
        //   SPEAR  (~31.6 Nm+4FL)  -> ~1.62/s (~49 s)
        //   M700 Tower (~44 Nm+TH) -> ~2.95/s (~27 s)
        //   Unmodded PKM (~61 Nm, tucked 0.91x) -> ~2.74/s (~29-30 s!)
        //   Kitted PKP (~72.5 Nm, ext 1.15x)    -> ~4.10/s (~19-20 s)
        double rawDrain = 0.38 + 2.48 * Math.Pow(effTorqueNm / 61.0, 1.32);

        // Subtle comfort polish from Ergonomics (+-8%) and live two-arm biomechanics
        // (tucked ~90 deg bicep stack holds longer; extended/straight-locked arm & off-shoulder fatigue faster).
        double ergoNorm = SafeMath.FiniteClamp(rawErgonomics, 0.0, 100.0, 50.0) / 100.0;
        double ergoComfortMult = 1.08 - 0.16 * ergoNorm;
        double armStamMult = s.ArmRig.Active
            ? SupportArmBiomechanics.EvaluatePosture(
                in s.ArmRig, leftStance, ads: true,
                hasLiveSupportOverride, liveSupportReachM, liveSupportDropBelowBoreM).CombinedStaminaHoldMult
            : s.SupportArm.StaminaHoldMult;

        return SafeMath.Clamp(rawDrain * ergoComfortMult * armStamMult * scale, 0.15, 12.0);
    }

    /// <summary>
    /// Converts our target standing base ADS drain rate into the equivalent <c>mass</c> argument
    /// passed to EFT's <c>Physical.Aim(float mass)</c> so EFT's native Strength skill, arm injuries,
    /// painkillers, crouch/prone/mount/bipod multipliers, and stims all continue working 100% natively!
    /// </summary>
    public static float ComputePhysicalAimMass(
        in WeaponPhysicsSnapshot s,
        double rawErgonomics,
        bool isPistol,
        double holdScale,
        double eftAimDrainRate = DefaultAimDrainRate,
        bool leftStance = false,
        bool hasLiveSupportOverride = false,
        double liveSupportReachM = 0.0,
        double liveSupportDropBelowBoreM = 0.0)
    {
        double drainPerSec = ComputeAdsHoldingDrainPerSec(
            in s, rawErgonomics, isPistol, holdScale, leftStance,
            hasLiveSupportOverride, liveSupportReachM, liveSupportDropBelowBoreM);
        double rate = SafeMath.FiniteClamp(eftAimDrainRate, 0.1, 10.0, DefaultAimDrainRate);
        double ratio = drainPerSec / rate;
        return (float)SafeMath.Clamp(ratio * ratio, 0.02, 120.0);
    }

    /// <summary>
    /// Computes estimated standing ADS hold duration in seconds (at Strength 0, HandsCapacity = 80)
    /// for HUD and Weapon Inspector display.
    /// </summary>
    public static double EstimateStandingAdsHoldSeconds(
        in WeaponPhysicsSnapshot s,
        double rawErgonomics,
        bool isPistol,
        double holdScale,
        double handsCapacity = DefaultHandsCapacity,
        bool leftStance = false,
        bool hasLiveSupportOverride = false,
        double liveSupportReachM = 0.0,
        double liveSupportDropBelowBoreM = 0.0)
    {
        double drain = ComputeAdsHoldingDrainPerSec(
            in s, rawErgonomics, isPistol, holdScale, leftStance,
            hasLiveSupportOverride, liveSupportReachM, liveSupportDropBelowBoreM);
        double cap = SafeMath.FiniteClamp(handsCapacity, 20.0, 300.0, DefaultHandsCapacity);
        return cap / Math.Max(0.15, drain);
    }

    /// <summary>
    /// Computes per-shot arm stamina drain (stamina points out of 80 HandsCapacity) from absorbing recoil
    /// kinetic energy <c>E_r</c> and impulse torque against gravity. Stance-gated so Prone / Mounted / Bipod
    /// offload 75-88% of shot energy into the ground or cover.
    /// </summary>
    public static double ComputeFiringStaminaDrain(
        in WeaponPhysicsSnapshot s,
        Stance stance,
        bool ads,
        bool armInjured,
        double strengthBuffAimFatigue,
        double firingDrainScale,
        double shotScale = 1.0)
    {
        double scale = SafeMath.FiniteClamp(firingDrainScale, 0.0, 5.0, 1.0);
        if (scale <= 1e-5)
            return 0.0;

        double armLoadFrac = stance switch
        {
            Stance.Standing => ads ? 1.00 : 0.80,
            Stance.Crouched => ads ? 0.68 : 0.56,
            Stance.Prone => 0.25,
            Stance.Mounted => 0.22,
            Stance.BipodLoaded => 0.12,
            Stance.BipodUnloaded => 0.28,
            _ => 1.00,
        };

        double effShotScale = SafeMath.FiniteClamp(shotScale, 0.1, 3.0, 1.0);
        // E_r scales with shotScale^2 (duplet fires 2 barrels -> ~3.4x recoil energy!)
        double energyTerm = s.FreeRecoilEnergyJ * effShotScale * effShotScale * 0.055;
        // Fighting sustained impulse while holding a high cantilever torque offhand costs extra isometric energy
        double braceTorqueTerm = 0.008 * s.TotalImpulseNs * effShotScale * (s.StandingCantileverNm / 20.0);

        double strMult = SafeMath.Clamp(1.0 - SafeMath.FiniteClamp(strengthBuffAimFatigue, 0.0, 0.60, 0.0), 0.40, 1.0);
        double injuryMult = armInjured ? 1.35 : 1.0;

        double drain = (energyTerm + braceTorqueTerm) * armLoadFrac * strMult * injuryMult * scale;
        return SafeMath.Clamp(drain, 0.0, 18.0);
    }

    /// <summary>
    /// Computes the fraction [0..0.55] by which sustained rearward recoil thrust opposes and slows
    /// forward walking velocity along the shooter's aim line. Never pushes backward or speeds up backpedaling.
    /// </summary>
    public static double ComputeForwardWalkDragFraction(
        double sustainedThrustN,
        double pmcMassKg,
        double dragScale)
    {
        double scale = SafeMath.FiniteClamp(dragScale, 0.0, 3.0, 1.0);
        if (scale <= 1e-5 || !SafeMath.IsFinite(sustainedThrustN) || sustainedThrustN <= 1.0)
            return 0.0;

        double mass = SafeMath.FiniteClamp(pmcMassKg, 55.0, 180.0, 90.0);
        // Compare sustained rearward firing thrust against operator weight (~883 N for a 90 kg kitted PMC):
        //   M4A1 800 RPM (~76 N)  -> ~19% forward walk slowdown
        //   SPEAR 800 RPM (~115 N)-> ~29% forward walk slowdown
        //   PKM 650 RPM (~135 N)  -> ~34% forward walk slowdown
        double ratio = sustainedThrustN / (mass * 9.81);
        return SafeMath.Clamp(ratio * 2.2 * scale, 0.0, 0.55);
    }
}
