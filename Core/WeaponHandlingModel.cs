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
        bool stocklessCarbine = !isPistol && s.ActiveStockType == StockType.FoldedOrNone;
        StanceProfile stProf = StanceProfile.Get(stance);
        double gravSupport = stProf.HandlingGravitySupport;

        // Combined 3D rotational inertia + cantilever balance effort normalized to a standard 3.6-3.8 kg M4A1
        // baseline (I_p ~ 0.58 kg*m^2, Bal ~ 13.0 N*m; weights sum to exact 1.00 and avoid double-counting raw
        // weapon weight against vanilla EFT's own weight handling curve).
        // Stockless/folded carbines pivot at the pistol grip (~24 cm ahead of the shoulder joint), so reference
        // both gravity cantilever torque and pitch/yaw inertia (Steiner parallel-axis shift) back to the shoulder
        // so folding a stock on a rifle NEVER speeds up ADS or extends standing hold time.
        double shoulderTorqueNm = stocklessCarbine
            ? (s.StandingCantileverNm + 9.81 * s.WeaponMassKg * 0.24)
            : s.StandingCantileverNm;
        double shoulderSteinerAdd = stocklessCarbine
            ? (s.WeaponMassKg * 0.24 * (2.0 * s.ComZMeters + 0.24))
            : 0.0;

        // Smooth C^1 sub-linear effort curve: f(r) = 1 + (r - 1) * r^(p - 1) for r > 1
        // (exact f(1) = 1, f'(1) = 1, strictly < r for all r > 1, zero infinite-slope overshoot in (1, 2)).
        double ipRatio = (s.PitchInertia + shoulderSteinerAdd) / 0.58;
        double ipTerm = ipRatio <= 1.0 ? ipRatio : (1.0 + (ipRatio - 1.0) * Math.Pow(ipRatio, 0.72 - 1.0));
        double balRatio = unstockedPistol ? (s.WeaponMassKg / 3.8) : (shoulderTorqueNm / 13.0);
        double balTerm = balRatio <= 1.0 ? balRatio : (1.0 + (balRatio - 1.0) * Math.Pow(balRatio, 0.78 - 1.0));
        // Tilting a top-heavy optic stack onto a 45-degree canted sight does not reduce its roll mass or wrist load
        // (keep isCantedSight parameter for signature compatibility without an inverted 0.65x discount).
        double effTopHeavy = s.TopHeavyLoad;
        _ = isCantedSight;
        double topTerm = effTopHeavy * (0.35 + 0.65 * gravSupport);
        double clutterTerm = s.RailClutterLoad * (0.30 + 0.70 * gravSupport);

        double effortRaw = ipTerm * 0.52 + balTerm * 0.48 + topTerm * 1.15 + clutterTerm * 0.65;
        // Supported stances (Mounted/Bipod/Prone) offload gravity so shouldering/swinging a resting gun feels lighter
        double handlingEffort = effortRaw > 1.0
            ? (1.0 + (effortRaw - 1.0) * (0.38 + 0.62 * gravSupport))
            : effortRaw;

        // ADS Speed multiplier: light carbines/SMGs stay crisp; heavy 8-12 kg rifles/LMGs and stacked-optic towers
        // genuinely take much longer to hoist onto target standing even if raw Ergo is 40+.
        // - Unstocked pistols already get EFT's maximum lightweight native AimingSpeed -> no lightBonus double-dip.
        // - Unstocked carbines/shotguns (e.g. folded TOZ-106, Obrez, PM-9) lack a shoulder/cheek index point, so
        //   aligning iron sights takes slightly LONGER than a stocked carbine rather than getting a speed bonus!
        double adsSpeedMult;
        if (inertiaScale <= 1e-4)
        {
            adsSpeedMult = 1.0;
        }
        else
        {
            double excess = Math.Max(0.0, handlingEffort - 1.0);
            double lightBonus = (unstockedPistol || stocklessCarbine)
                ? 0.0
                : (Math.Max(0.0, 1.0 - handlingEffort) * 0.09 * inertiaScale);
            double noStockAlignMult = stocklessCarbine
                ? (1.0 - (0.10 + Math.Min(0.08, s.WeaponMassKg * 0.015)) * inertiaScale)
                : 1.0;
            double armAdsRaw = s.ArmRig.Active ? liveArm.CombinedAdsSpeedMult : s.SupportArm.AdsSpeedMult;
            double armAdsMult = 1.0 + (armAdsRaw - 1.0) * (0.45 + 0.55 * gravSupport) * Math.Min(1.0, inertiaScale);
            adsSpeedMult = SafeMath.Clamp(
                ((1.0 + lightBonus) / (1.0 + 0.56 * excess * inertiaScale)) * noStockAlignMult * armAdsMult,
                0.22, 1.15);
        }

        // 3D Mass Swinging & Roll Sway (scales MotionReact.SwayFactors X/Y/Z, SwaySpring damping/freq, and standing ADS idle sway).
        // Unstocked pistols and stockless carbines have no shoulder/cheek anchor so they must never get a -23% sway discount.
        // When MassSwingSwayScale == 0, cleanly bypass all sway/arm/floor tweaks to pure identity.
        double swayPitchMult;
        double swayYawMult;
        double swayRollMult;
        double aimInSwayAdd;
        double springDampingMult;
        double springFreqMult;
        double idleSwayMult;

        if (swingScale <= 1e-4)
        {
            swayPitchMult = 1.0;
            swayYawMult = 1.0;
            swayRollMult = 1.0;
            aimInSwayAdd = 0.0;
            springDampingMult = 1.0;
            springFreqMult = 1.0;
            idleSwayMult = 1.0;
        }
        else
        {
            double swingPosture = stProf.SwingPosture;
            double swingBlend = Math.Min(1.0, swingScale);

            double iyRatio = (s.YawInertia + shoulderSteinerAdd) / 0.62;
            double iyTerm = iyRatio <= 1.0 ? iyRatio : (1.0 + (iyRatio - 1.0) * Math.Pow(iyRatio, 0.74 - 1.0));
            double ipDelta = Math.Max(-0.55, ipTerm - 1.0);
            double iyDelta = Math.Max(-0.55, iyTerm - 1.0);
            double irExcess = Math.Max(0.0, (s.RollInertia / 0.028) - 1.0);

            double rawMinFloor = unstockedPistol ? 0.96 : (stocklessCarbine ? 1.04 : 0.86);
            double minSwayFloor = 1.0 + (rawMinFloor - 1.0) * swingBlend;
            double armPanRaw = s.ArmRig.Active ? liveArm.CombinedPanSwayMult : s.SupportArm.PanSwayMult;
            double armPanMult = 1.0 + (armPanRaw - 1.0) * swingPosture * swingBlend;
            double armPitchMult = 1.0 + (armPanRaw - 1.0) * 0.50 * swingPosture * swingBlend;
            swayPitchMult = SafeMath.Clamp(
                (1.0 + (ipDelta * 0.38 + s.RailClutterLoad * 0.35 + effTopHeavy * 0.30) * swingScale * swingPosture) * armPitchMult,
                minSwayFloor, 2.80);
            swayYawMult = SafeMath.Clamp(
                (1.0 + (iyDelta * 0.42 + s.RailClutterLoad * 0.42 + effTopHeavy * 0.32) * swingScale * swingPosture) * armPanMult,
                minSwayFloor, 3.00);
            swayRollMult = SafeMath.Clamp(
                1.0 + (effTopHeavy * 2.10 + irExcess * 0.45 + s.RailClutterLoad * 0.55 - s.KeelStabilityBonus) * swingScale * swingPosture,
                0.70, 4.20);

            // Aim-in settle sway boost on overloaded / top-heavy builds
            aimInSwayAdd = SafeMath.Clamp(
                (s.StandingOverload * 0.65 + effTopHeavy * 0.68 + s.RailClutterLoad * 0.40) * swingScale * swingPosture,
                0.0, 0.95);

            // Rotational spring overshoot on heavy / top-heavy builds (keeps normal M4/AK/P90 crisp)
            double overshootDrive = Math.Max(0.0, handlingEffort - 1.15) * 0.22 + effTopHeavy * 0.45;
            springDampingMult = SafeMath.Clamp(1.0 - overshootDrive * swingScale * swingPosture, 0.46, 1.04);
            springFreqMult = SafeMath.Clamp(1.0 - overshootDrive * 0.85 * swingScale * swingPosture, 0.50, 1.05);

            // Standing offhand ADS idle sway multiplier (drives Breath.Intensity on overloaded / top-heavy builds;
            // drops cleanly back toward 1.0x on normal carbines and when crouched/prone/mounted/bipod!)
            double idleGrav = stProf.RecoilGravitySupport;
            idleSwayMult = SafeMath.Clamp(
                1.0 + (s.StandingOverload * 1.10 + effTopHeavy * 1.25 + s.RailClutterLoad * 0.75) * swingScale * idleGrav,
                1.0, 2.85);
        }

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
        bool stocklessCarbine = !isPistol && s.ActiveStockType == StockType.FoldedOrNone;

        // Effective holding torque (N*m): real 3D shoulder-referenced gravity torque + top-heavy wrist fighting load.
        // Stockless/folded carbines pivot at the pistol grip (~24 cm ahead of the shoulder joint), so add M*g*0.24 m
        // so folding a stock never falsely cuts isometric holding load in half.
        double shoulderTorqueNm = stocklessCarbine
            ? (s.StandingCantileverNm + 9.81 * s.WeaponMassKg * 0.24)
            : s.StandingCantileverNm;
        double baseTorqueNm = unstockedPistol
            ? Math.Max(1.8, s.WeaponMassKg * 3.0)
            : Math.Max(2.5, shoulderTorqueNm);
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

        StanceProfile stProf = StanceProfile.Get(stance);
        double armLoadFrac = ads ? stProf.FiringArmLoadAds : stProf.FiringArmLoadHip;

        double effShotScale = SafeMath.FiniteClamp(shotScale, 0.1, 3.0, 1.0);
        // Concave biomechanical power-law E_r^0.72: soft tissue and skeletal momentum transfer absorb high-energy
        // single kicks (12ga 32-41 J, .338 LM 42 J) without linear ATP depletion (-3.1..3.8%/rd vs -6.9%/rd),
        // while keeping intermediate rifle bursts (~0.9%/rd) and heavy standing LMG dumps authentically fatiguing.
        double effEnergyJ = Math.Max(0.0, s.FreeRecoilEnergyJ * effShotScale * effShotScale);
        double energyTerm = 0.20 * Math.Pow(effEnergyJ, 0.72);
        // Fighting sustained impulse while holding a high cantilever / top-heavy torque offhand costs extra isometric energy
        double topHeavyBrace = 1.0 + s.TopHeavyLoad * 0.40;
        double braceTorqueTerm = 0.018 * s.TotalImpulseNs * effShotScale * (s.StandingCantileverNm / 20.0) * topHeavyBrace;

        double strMult = SafeMath.Clamp(1.0 - SafeMath.FiniteClamp(strengthBuffAimFatigue, 0.0, 0.60, 0.0), 0.40, 1.0);
        double injuryMult = armInjured ? 1.35 : 1.0;

        double drain = (energyTerm + braceTorqueTerm) * armLoadFrac * strMult * injuryMult * scale;
        return SafeMath.Clamp(drain, 0.0, 12.0);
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

    /// <summary>
    /// Smooth C^1 human neuromuscular sight-acquisition speed ceiling applied to EFT's final <c>AimingSpeed</c>.
    /// Leaves all normal rifles and SMGs (<c>&lt;= 1.75</c>) 100% untouched while preventing 99-ergo Elite-skill
    /// pistols and folded shotguns (vanilla raw ~3.5-4.5) from teleporting into ADS in 2 frames.
    /// </summary>
    public static double ApplyNeuromuscularAimSpeedCap(double rawAimSpeed)
    {
        if (!SafeMath.IsFinite(rawAimSpeed) || rawAimSpeed <= 0.25)
            return 0.25;
        const double knee = 1.75;
        const double headroom = 0.55;
        if (rawAimSpeed <= knee)
            return rawAimSpeed;
        return knee + headroom * Math.Tanh((rawAimSpeed - knee) / headroom);
    }
}
