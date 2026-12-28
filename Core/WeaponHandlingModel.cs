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
    public readonly double IdleSwayMult;

    public HandlingEvaluation(
        double handlingEffort,
        double adsSpeedMult,
        double swayPitchMult,
        double swayYawMult,
        double swayRollMult,
        double aimInSwayAdd,
        double springDampingMult,
        double springFreqMult,
        double idleSwayMult = 1.0)
    {
        HandlingEffort = handlingEffort;
        AdsSpeedMult = adsSpeedMult;
        SwayPitchMult = swayPitchMult;
        SwayYawMult = swayYawMult;
        SwayRollMult = swayRollMult;
        AimInSwayAdd = aimInSwayAdd;
        SpringDampingMult = springDampingMult;
        SpringFreqMult = springFreqMult;
        IdleSwayMult = idleSwayMult;
    }

    public static readonly HandlingEvaluation Identity = new(
        handlingEffort: 1.0,
        adsSpeedMult: 1.0,
        swayPitchMult: 1.0,
        swayYawMult: 1.0,
        swayRollMult: 1.0,
        aimInSwayAdd: 0.0,
        springDampingMult: 1.0,
        springFreqMult: 1.0,
        idleSwayMult: 1.0);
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

        double effortRaw = ipTerm * 0.44 + balTerm * 0.42 + massTerm * 0.20 + topTerm * 1.15 + clutterTerm * 0.65;
        // Supported stances (Mounted/Bipod/Prone) offload gravity so shouldering/swinging a resting gun feels lighter
        double handlingEffort = effortRaw > 1.0
            ? (1.0 + (effortRaw - 1.0) * (0.38 + 0.62 * gravSupport))
            : effortRaw;

        // ADS Speed multiplier: light carbines/SMGs stay crisp; heavy 8-12 kg rifles/LMGs and stacked-optic towers
        // genuinely take much longer to hoist onto target standing even if raw Ergo is 40+.
        double excess = Math.Max(0.0, handlingEffort - 1.0);
        double lightBonus = Math.Max(0.0, 1.0 - handlingEffort) * 0.16 * inertiaScale;
        double armAdsRaw = s.ArmRig.Active ? liveArm.CombinedAdsSpeedMult : s.SupportArm.AdsSpeedMult;
        double armAdsMult = 1.0 + (armAdsRaw - 1.0) * (0.45 + 0.55 * gravSupport);
        double adsSpeedMult = SafeMath.Clamp(
            ((1.0 + lightBonus) / (1.0 + 0.56 * excess * inertiaScale)) * armAdsMult,
            0.22, 1.25);

        // 3D Mass Swinging & Roll Sway (scales MotionReact.SwayFactors X/Y/Z, SwaySpring damping/freq, and standing ADS idle sway).
        // Kept crisp on standard carbines, while heavy front barrels, 10-12 kg MGs, and high top-heavy optic towers
        // feel unmistakably sluggish, nose-heavy, and cant-prone standing offhand.
        double swingPosture = stance switch
        {
            Stance.Standing => 1.0,
            Stance.Crouched => 0.78,
            Stance.Prone => 0.42,
            Stance.Mounted => 0.35,
            Stance.BipodLoaded => 0.25,
            Stance.BipodUnloaded => 0.42,
            _ => 1.0,
        };

        double iyRatio = s.YawInertia / 0.96;
        double iyTerm = iyRatio <= 1.0 ? iyRatio : (1.0 + Math.Pow(iyRatio - 1.0, 0.74));
        double ipDelta = Math.Max(-0.55, ipTerm - 1.0);
        double iyDelta = Math.Max(-0.55, iyTerm - 1.0);
        double irExcess = Math.Max(0.0, (s.RollInertia / 0.028) - 1.0);

        double armPanRaw = s.ArmRig.Active ? liveArm.CombinedPanSwayMult : s.SupportArm.PanSwayMult;
        double armPanMult = 1.0 + (armPanRaw - 1.0) * swingPosture;
        double armPitchMult = 1.0 + (armPanRaw - 1.0) * 0.50 * swingPosture;
        double swayPitchMult = SafeMath.Clamp(
            (1.0 + (ipDelta * 0.38 + s.RailClutterLoad * 0.35 + effTopHeavy * 0.30) * swingScale * swingPosture) * armPitchMult,
            0.76, 2.80);
        double swayYawMult = SafeMath.Clamp(
            (1.0 + (iyDelta * 0.42 + s.RailClutterLoad * 0.42 + effTopHeavy * 0.32) * swingScale * swingPosture) * armPanMult,
            0.76, 3.00);
        double swayRollMult = SafeMath.Clamp(
            1.0 + (effTopHeavy * 2.10 + irExcess * 0.45 + s.RailClutterLoad * 0.55 - s.KeelStabilityBonus) * swingScale * swingPosture,
            0.70, 4.20);

        // Aim-in settle sway boost on overloaded / top-heavy builds
        double aimInSwayAdd = SafeMath.Clamp(
            (s.StandingOverload * 0.65 + effTopHeavy * 0.68 + s.RailClutterLoad * 0.40) * swingScale * swingPosture,
            0.0, 0.95);

        // Rotational spring overshoot on heavy / top-heavy builds (keeps normal M4/AK/P90 crisp)
        double overshootDrive = Math.Max(0.0, handlingEffort - 1.15) * 0.22 + effTopHeavy * 0.45;
        double springDampingMult = SafeMath.Clamp(1.0 - overshootDrive * swingScale * swingPosture, 0.46, 1.04);
        double springFreqMult = SafeMath.Clamp(1.0 - overshootDrive * 0.85 * swingScale * swingPosture, 0.50, 1.05);

        // Standing offhand ADS idle sway multiplier (drives Breath.Intensity on overloaded / top-heavy builds;
        // drops cleanly back toward 1.0x on normal carbines and when crouched/prone/mounted/bipod!)
        double idleGrav = stance switch
        {
            Stance.Standing => 1.0,
            Stance.Crouched => 0.45,
            _ => 0.0,
        };
        double idleSwayMult = SafeMath.Clamp(
            1.0 + (s.StandingOverload * 1.10 + effTopHeavy * 1.25 + s.RailClutterLoad * 0.75) * swingScale * idleGrav,
            1.0, 2.85);

        return new HandlingEvaluation(
            handlingEffort: handlingEffort,
            adsSpeedMult: adsSpeedMult,
            swayPitchMult: swayPitchMult,
            swayYawMult: swayYawMult,
            swayRollMult: swayRollMult,
            aimInSwayAdd: aimInSwayAdd,
            springDampingMult: springDampingMult,
            springFreqMult: springFreqMult,
            idleSwayMult: idleSwayMult);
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

        // Effective holding torque (N*m): real 3D buttpad gravity torque M*g*CoM_z + top-heavy wrist fighting load.
        double baseTorqueNm = unstockedPistol
            ? Math.Max(1.8, s.WeaponMassKg * 3.0)
            : Math.Max(2.5, s.StandingCantileverNm);
        double effTorqueNm = baseTorqueNm + s.TopHeavyLoad * 28.0 + s.RailClutterLoad * 16.0;

        // Rohmert super-linear isometric endurance curve calibrated for both Level 1 (Str 0, 80 cap) and leveled PMCs:
        //   Pistol (~3 Nm)               -> ~0.85/s (~94 s at Str 0)
        //   P90 (~10 Nm)                 -> ~1.12/s (~71 s at Str 0)
        //   M4A1 (~16.5 Nm)              -> ~1.44/s (~55 s at Str 0, near vanilla ~43 s)
        //   SPEAR (~31 Nm)               -> ~2.25/s (~35 s at Str 0)
        //   M700 Tower (~44 Nm + TopH)   -> ~4.35/s (~18 s at Str 0)
        //   Loaded PKM (~61 Nm)          -> ~4.25/s (~19-21 s at Str 0, ~30-35 s at mid Strength)
        //   Kitted PKP (~72 Nm + ext)    -> ~5.80/s (~14 s at Str 0)
        double rawDrain = 0.75 + 2.60 * Math.Pow(effTorqueNm / 48.0, 1.25);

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
        double energyTerm = s.FreeRecoilEnergyJ * effShotScale * effShotScale * 0.13;
        // Fighting sustained impulse while holding a high cantilever / top-heavy torque offhand costs extra isometric energy
        double topHeavyBrace = 1.0 + s.TopHeavyLoad * 0.40;
        double braceTorqueTerm = 0.018 * s.TotalImpulseNs * effShotScale * (s.StandingCantileverNm / 20.0) * topHeavyBrace;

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
