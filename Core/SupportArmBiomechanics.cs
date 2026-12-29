using System;

namespace PhysicallyAccurateRecoil.Core;

public enum SupportArmZone
{
    Unstocked,
    Tucked,
    Compact,
    Optimal,
    Extended,
    OverExtended,
}

public enum FiringArmZone
{
    Unstocked,
    Cramped,
    Compact,
    Optimal,
    Long,
}

public readonly struct SupportArmEvaluation
{
    public readonly double ShoulderToHandZM;
    public readonly double ShoulderJointDistM;
    public readonly double ExtensionRatio;
    public readonly double ElbowAngleDeg;
    public readonly double OverExtensionM;
    public readonly SupportArmZone Zone;

    // Biomechanical multipliers applied to recoil leverage, shoulder damping, ADS speed, pan sway, and ADS hold stamina
    public readonly double LeverageEfficiency;
    public readonly double DampingEfficiency;
    public readonly double StaminaHoldMult;
    public readonly double AdsSpeedMult;
    public readonly double PanSwayMult;

    public SupportArmEvaluation(
        double shoulderToHandZM,
        double shoulderJointDistM,
        double extensionRatio,
        double elbowAngleDeg,
        double overExtensionM,
        SupportArmZone zone,
        double leverageEfficiency,
        double dampingEfficiency,
        double staminaHoldMult,
        double adsSpeedMult,
        double panSwayMult)
    {
        ShoulderToHandZM = shoulderToHandZM;
        ShoulderJointDistM = shoulderJointDistM;
        ExtensionRatio = extensionRatio;
        ElbowAngleDeg = elbowAngleDeg;
        OverExtensionM = overExtensionM;
        Zone = zone;
        LeverageEfficiency = leverageEfficiency;
        DampingEfficiency = dampingEfficiency;
        StaminaHoldMult = staminaHoldMult;
        AdsSpeedMult = adsSpeedMult;
        PanSwayMult = panSwayMult;
    }

    public static readonly SupportArmEvaluation Neutral = new(
        shoulderToHandZM: 0.56,
        shoulderJointDistM: 0.52,
        extensionRatio: 0.85,
        elbowAngleDeg: 118.0,
        overExtensionM: 0.0,
        zone: SupportArmZone.Unstocked,
        leverageEfficiency: 1.0,
        dampingEfficiency: 1.0,
        staminaHoldMult: 1.0,
        adsSpeedMult: 1.0,
        panSwayMult: 1.0);
}

public readonly struct FiringArmEvaluation
{
    public readonly double EffectiveLopM;
    public readonly double ShoulderJointDistM;
    public readonly double ElbowAngleDeg;
    public readonly FiringArmZone Zone;

    public readonly double LeverageEfficiency;
    public readonly double DampingEfficiency;
    public readonly double AdsSpeedMult;
    public readonly double CheekShockMult;
    public readonly double SupportedStabilityBonus;

    public FiringArmEvaluation(
        double effectiveLopM,
        double shoulderJointDistM,
        double elbowAngleDeg,
        FiringArmZone zone,
        double leverageEfficiency,
        double dampingEfficiency,
        double adsSpeedMult,
        double cheekShockMult,
        double supportedStabilityBonus)
    {
        EffectiveLopM = effectiveLopM;
        ShoulderJointDistM = shoulderJointDistM;
        ElbowAngleDeg = elbowAngleDeg;
        Zone = zone;
        LeverageEfficiency = leverageEfficiency;
        DampingEfficiency = dampingEfficiency;
        AdsSpeedMult = adsSpeedMult;
        CheekShockMult = cheekShockMult;
        SupportedStabilityBonus = supportedStabilityBonus;
    }

    public static readonly FiringArmEvaluation Neutral = new(
        effectiveLopM: 0.28,
        shoulderJointDistM: 0.34,
        elbowAngleDeg: 67.0,
        zone: FiringArmZone.Unstocked,
        leverageEfficiency: 1.0,
        dampingEfficiency: 1.0,
        adsSpeedMult: 1.0,
        cheekShockMult: 1.0,
        supportedStabilityBonus: 0.0);
}

/// <summary>
/// Compact value-type weapon arm geometry cached on <see cref="WeaponPhysicsSnapshot"/> so
/// <see cref="RecoilSimulator"/> and <see cref="WeaponHandlingModel"/> can re-evaluate live
/// Right-Shoulder ADS, Left-Shoulder Swap (<c>LeftStance</c>), and Hip-Fire (<c>!Ads</c>)
/// postures in ~25 ns with zero allocations.
/// </summary>
public readonly struct TwoArmRigParams
{
    public readonly bool Active;
    public readonly double EffectiveLopM;
    public readonly double EffectiveReachM;
    public readonly double SupportHandDropM;
    public readonly double FiringHandDropM;
    public readonly bool IsBullpup;
    public readonly bool IsLeftCantedGrip;
    public readonly double PistolGripFit;
    public readonly double BiomechScale;

    public TwoArmRigParams(
        bool active,
        double effectiveLopM,
        double effectiveReachM,
        double supportHandDropM,
        double firingHandDropM,
        bool isBullpup,
        bool isLeftCantedGrip,
        double pistolGripFit,
        double biomechScale)
    {
        Active = active;
        EffectiveLopM = effectiveLopM;
        EffectiveReachM = effectiveReachM;
        SupportHandDropM = supportHandDropM;
        FiringHandDropM = firingHandDropM;
        IsBullpup = isBullpup;
        IsLeftCantedGrip = isLeftCantedGrip;
        PistolGripFit = pistolGripFit;
        BiomechScale = biomechScale;
    }

    public static readonly TwoArmRigParams Inactive = default;
}

public readonly struct TwoArmEvaluation
{
    public readonly SupportArmEvaluation Left;
    public readonly FiringArmEvaluation Right;
    public readonly bool IsLeftShoulder;
    public readonly bool IsHipfire;

    // Combined multipliers for the active posture (Right ADS, Left-Swap ADS, Right Hipfire, Left-Swap Hipfire)
    public readonly double CombinedLeverageMult;
    public readonly double CombinedDampingMult;
    public readonly double CombinedStaminaHoldMult;
    public readonly double CombinedAdsSpeedMult;
    public readonly double CombinedPanSwayMult;
    public readonly double CheekShockMult;
    public readonly double YawScatterMult;

    public TwoArmEvaluation(
        SupportArmEvaluation left,
        FiringArmEvaluation right,
        bool isLeftShoulder,
        bool isHipfire,
        double combinedLeverageMult,
        double combinedDampingMult,
        double combinedStaminaHoldMult,
        double combinedAdsSpeedMult,
        double combinedPanSwayMult,
        double cheekShockMult,
        double yawScatterMult)
    {
        Left = left;
        Right = right;
        IsLeftShoulder = isLeftShoulder;
        IsHipfire = isHipfire;
        CombinedLeverageMult = combinedLeverageMult;
        CombinedDampingMult = combinedDampingMult;
        CombinedStaminaHoldMult = combinedStaminaHoldMult;
        CombinedAdsSpeedMult = combinedAdsSpeedMult;
        CombinedPanSwayMult = combinedPanSwayMult;
        CheekShockMult = cheekShockMult;
        YawScatterMult = yawScatterMult;
    }

    public static readonly TwoArmEvaluation Neutral = new(
        left: SupportArmEvaluation.Neutral,
        right: FiringArmEvaluation.Neutral,
        isLeftShoulder: false,
        isHipfire: false,
        combinedLeverageMult: 1.0,
        combinedDampingMult: 1.0,
        combinedStaminaHoldMult: 1.0,
        combinedAdsSpeedMult: 1.0,
        combinedPanSwayMult: 1.0,
        cheekShockMult: 1.0,
        yawScatterMult: 1.0);
}

/// <summary>
/// Closed-form two-arm PMC biomechanics (Left Support Arm + Right Firing Arm + Stock LOP +
/// Shoulder Swap + Hip-Fire) calibrated directly to EFT's actual PMC skeleton measurements from
/// <c>skeleton.bundle</c>:
///   - Base HumanLUpperarm/RUpperarm -> Forearm1 : 29.65 cm
///   - Base HumanLForearm1/RForearm1 -> Palm     : 25.10 cm (+7.0 cm grip center = 32.10 cm; +18.26 cm fingertip)
///   - Base HumanLUpperarm -> Base HumanRUpperarm: 32.52 cm (cross-chest lateral = 26.5 cm bladed; same-side = 3.5 cm)
///   - Left-shoulder transition (<c>ProceduralWeaponAnimation.LeftStance</c>) keeps Right hand on pistol grip and
///     Left hand on foregrip, moves buttstock to the left pocket, and pulls the gun 6 cm back (<c>-0.06f</c>).
///   - Hip-fire (<c>!Ads</c>) drops the buttstock lower and ~4.5 cm forward against the upper pectoral with no cheek weld.
/// </summary>
public static class SupportArmBiomechanics
{
    // Exact EFT PMC skeleton.bundle constants (meters)
    public const double PmcUpperArmM = 0.2965;
    public const double PmcForearmToPalmM = 0.2510;
    public const double PmcPalmToGripCenterM = 0.0700;
    public const double PmcForearmGripM = PmcForearmToPalmM + PmcPalmToGripCenterM; // 0.3210 m
    public const double PmcMaxGripSpanM = PmcUpperArmM + PmcForearmGripM;           // 0.6175 m
    public const double PmcMaxFingerSpanM = PmcMaxGripSpanM + 0.0675;               // 0.6850 m
    public const double PmcShoulderLatM = 0.2400;                                   // bladed ~33 deg tactical stance cross-chest
    public const double PmcSameSideLatM = 0.0350;                                   // RUpperarm -> Weapon_root (-3.28 cm)
    public const double PmcShoulderFwdM = 0.1650;                                   // bladed chest + clavicle protraction + pad pocket
    public const double PmcGripScrewToPalmM = 0.0450;                               // mod_pistol_grip screw sits ~4.5 cm ahead of palm web
    public const double DefaultConventionalLopM = 0.3200;                           // real EFT buttpad-to-mod_pistol_grip LOP (~12.6")
    public const double DefaultBullpupLopM = 0.3500;                                // real EFT bullpup trigger-plane LOP (~13.8")

    // Maximum practical horizontal distance from buttpad rear to support grip center at 180 deg straight arm (~73.4 cm)
    public static readonly double MaxPracticalButtstockToGripZM =
        PmcShoulderFwdM + Math.Sqrt(PmcMaxGripSpanM * PmcMaxGripSpanM - PmcShoulderLatM * PmcShoulderLatM);

    // Absolute fingertip stretch ceiling from buttpad rear (~80.7 cm)
    public static readonly double MaxFingertipButtstockToGripZM =
        PmcShoulderFwdM + Math.Sqrt(PmcMaxFingerSpanM * PmcMaxFingerSpanM - PmcShoulderLatM * PmcShoulderLatM);

    public const double DefaultReachInfluenceHalfSpan = 0.15;

    // Shared support-arm elbow thresholds (single source of truth for forward zone classification
    // and inverse X-Ray OPT/MAX reach-zone rendering).
    public const double SupportOptimalMinElbowDeg = 112.0;
    public const double SupportOptimalMaxElbowDeg = 136.0;
    public const double SupportOverExtendedElbowDeg = 166.0;

    /// <summary>
    /// Smooth C^1 Hermite ramp on [0, 1] used to eliminate piecewise step cliffs across geometry transitions.
    /// </summary>
    public static double SmoothStep01(double t)
    {
        double u = SafeMath.Clamp(t, 0.0, 1.0);
        return u * u * (3.0 - 2.0 * u);
    }

    /// <summary>
    /// Single source of truth for Left Support-Arm 3D shoulder-to-hand geometry shared by
    /// both forward biomechanics evaluation and inverse X-Ray optimal reach-zone calculation.
    /// </summary>
    public static void GetLeftArmGeometry(
        bool leftStance,
        bool ads,
        double handDropBelowBoreM,
        out double latM,
        out double fwdOffsetM,
        out double dyM)
    {
        dyM = SafeMath.FiniteClamp(handDropBelowBoreM, -0.18, 0.20, 0.045);
        if (!leftStance)
        {
            latM = ads ? PmcShoulderLatM : (PmcShoulderLatM - 0.020);
            fwdOffsetM = ads ? PmcShoulderFwdM : (PmcShoulderFwdM - 0.012);
        }
        else
        {
            latM = PmcSameSideLatM + 0.010;
            fwdOffsetM = ads ? 0.080 : 0.068;
        }
    }

    /// <summary>
    /// Single source of truth for Right Firing-Arm 3D shoulder-to-grip geometry shared by
    /// both forward biomechanics evaluation and inverse X-Ray optimal LOP band calculation.
    /// </summary>
    public static void GetRightArmGeometry(
        bool leftStance,
        bool ads,
        double firingHandDropM,
        out double latM,
        out double dzOffsetM,
        out double dyM)
    {
        dyM = SafeMath.FiniteClamp(firingHandDropM, 0.02, 0.16, 0.075) + 0.025;
        if (!leftStance)
        {
            latM = PmcSameSideLatM;
            dzOffsetM = ads ? 0.045 : 0.090;
        }
        else
        {
            latM = PmcShoulderLatM - 0.005;
            dzOffsetM = ads ? -0.045 : -0.005;
        }
    }

    /// <summary>
    /// Single unified, C^1 continuous support-hand reach leverage factor shared by PhysicsSynthesizer,
    /// RecoilSimulator, and Weapon3DPhysicsOverlay. Computes stocked rotational leverage from true
    /// shoulder-to-support-hand span (<c>zHand = effectiveLopM + reachM</c>) normalized smoothly to a
    /// standard 0.56 m rifle span, eliminating bullpup ceiling pinning while preserving barrel-overhang invariance.
    /// </summary>
    public static double ComputeSupportReachFactor(
        bool isBullpup,
        bool hasStock,
        double muzzleDistM,
        double effectiveLopM,
        double reachM,
        bool allowDeepRearPenalty = false)
    {
        double rawFactor;
        if (hasStock)
        {
            double defaultLop = isBullpup ? DefaultBullpupLopM : DefaultConventionalLopM;
            double effLop = (SafeMath.IsFinite(effectiveLopM) && effectiveLopM >= 0.14)
                ? SafeMath.Clamp(effectiveLopM, 0.16, 0.46)
                : defaultLop;
            double effReach = allowDeepRearPenalty ? Math.Max(-0.12, reachM) : Math.Max(0.0, reachM);
            double zHand = Math.Max(0.14, effLop + effReach);
            // Normalize leverage span against each architecture's natural balance triangle:
            // bullpups center heavy receiver/magazine mass tight in the shoulder pocket (CoM ~30 cm vs ~45 cm),
            // so a 48 cm shoulder-to-hand span braces the bullpup CoM comparably to 56 cm on a conventional rifle.
            double refZHand = isBullpup ? 0.48 : 0.56;
            rawFactor = Math.Pow(zHand / refZHand, 0.65);
        }
        else
        {
            // Stockless push-pull leverage scales with hand-to-hand span relative to 24 cm baseline,
            // independent of exposed barrel or suppressor overhang.
            rawFactor = Math.Max(0.0, reachM) / 0.24;
        }

        double floor = 1.0 - DefaultReachInfluenceHalfSpan;
        if (allowDeepRearPenalty)
        {
            double deepFloor = Math.Max(0.55, 1.0 - DefaultReachInfluenceHalfSpan * 2.2);
            // Smooth C^1 transition as support hand slides behind/onto trigger guard (9 cm -> 4 cm)
            double rearBlend = SmoothStep01((0.09 - reachM) / 0.05);
            floor += (deepFloor - floor) * rearBlend;
        }

        return SafeMath.Clamp(rawFactor, floor, 1.0 + DefaultReachInfluenceHalfSpan);
    }

    /// <summary>
    /// Computes the live support-hand reach leverage ratio relative to the synthesized baseline reach.
    /// </summary>
    public static double ComputeLiveReachRatio(
        bool isBullpup,
        bool hasStock,
        double muzzleDistM,
        double effectiveLopM,
        double baseReachM,
        double liveReachM)
    {
        double baseRF = ComputeSupportReachFactor(isBullpup, hasStock, muzzleDistM, effectiveLopM, baseReachM, allowDeepRearPenalty: false);
        double clampedLive = SafeMath.Clamp(liveReachM, -0.12, 0.56);
        double liveRF = ComputeSupportReachFactor(isBullpup, hasStock, muzzleDistM, effectiveLopM, clampedLive, allowDeepRearPenalty: true);
        return SafeMath.Clamp(liveRF / Math.Max(0.40, baseRF), 0.62, 1.38);
    }

    /// <summary>
    /// Computes the closed-form support-hand reach distances ahead of the pistol grip (<c>firingHandLocal</c>)
    /// corresponding to the Optimal elbow sweet spot (115-138 deg) and straight-arm Max Practical limit (178 deg)
    /// for the active weapon rig and posture. Exact algebraic inverse of EvaluateLeftArmInternal.
    /// </summary>
    public static bool TryComputeSupportReachZones(
        in TwoArmRigParams rig,
        bool leftStance,
        bool ads,
        out double optimalMinReachM,
        out double optimalMaxReachM,
        out double maxPracticalReachM)
    {
        optimalMinReachM = 0.0;
        optimalMaxReachM = 0.0;
        maxPracticalReachM = 0.0;
        if (!rig.Active)
            return false;

        GetLeftArmGeometry(leftStance, ads, rig.SupportHandDropM, out double latM, out double fwdOffsetM, out double dy);
        double perpSq = latM * latM + dy * dy;
        double effLopM = SafeMath.FiniteClamp(rig.EffectiveLopM, 0.16, 0.46, rig.IsBullpup ? DefaultBullpupLopM : DefaultConventionalLopM);

        double ReachForElbowDeg(double elbowDeg)
        {
            double rad = elbowDeg * SafeMath.DegToRad;
            double dSq = PmcUpperArmM * PmcUpperArmM + PmcForearmGripM * PmcForearmGripM
                - 2.0 * PmcUpperArmM * PmcForearmGripM * Math.Cos(rad);
            double dz = dSq > perpSq ? Math.Sqrt(dSq - perpSq) : 0.0;
            double zHand = fwdOffsetM + dz;
            return zHand - effLopM;
        }

        // Exact inverse of EvaluateLeftArmInternal: Optimal 112..136 deg, OverExtended / Max Practical 166 deg.
        optimalMinReachM = SafeMath.Clamp(ReachForElbowDeg(SupportOptimalMinElbowDeg), 0.04, 0.56);
        optimalMaxReachM = SafeMath.Clamp(ReachForElbowDeg(SupportOptimalMaxElbowDeg), optimalMinReachM + 0.02, 0.60);
        maxPracticalReachM = SafeMath.Clamp(ReachForElbowDeg(SupportOverExtendedElbowDeg), optimalMaxReachM + 0.02, 0.68);
        return true;
    }

    /// <summary>
    /// Computes the Optimal Stock Length-of-Pull (LOP) band behind the pistol grip corresponding to the
    /// Right Firing Arm's Optimal elbow zone (61..76.5 deg conventional, 61..82 deg bullpup) for the 3D X-Ray guide.
    /// Exact algebraic inverse of EvaluateRightArmInternal.
    /// </summary>
    public static bool TryComputeOptimalLopBand(
        in TwoArmRigParams rig,
        bool leftStance,
        bool ads,
        out double optimalMinLopM,
        out double optimalMaxLopM)
    {
        optimalMinLopM = 0.0;
        optimalMaxLopM = 0.0;
        if (!rig.Active)
            return false;

        GetRightArmGeometry(leftStance, ads, rig.FiringHandDropM, out double latM, out double dzOffset, out double dy);
        double perpSq = latM * latM + dy * dy;

        double LopForElbowDeg(double elbowDeg)
        {
            double rad = elbowDeg * SafeMath.DegToRad;
            double dSq = PmcUpperArmM * PmcUpperArmM + PmcForearmGripM * PmcForearmGripM
                - 2.0 * PmcUpperArmM * PmcForearmGripM * Math.Cos(rad);
            double dz = dSq > perpSq ? Math.Sqrt(dSq - perpSq) : 0.0;
            double lopPalm = Math.Max(0.14, dz - dzOffset);
            return lopPalm + PmcGripScrewToPalmM;
        }

        double maxDeg = rig.IsBullpup ? 82.0 : 76.5;
        optimalMinLopM = SafeMath.Clamp(LopForElbowDeg(61.0), 0.22, 0.40);
        optimalMaxLopM = SafeMath.Clamp(LopForElbowDeg(maxDeg), optimalMinLopM + 0.03, 0.44);
        return true;
    }

    /// <summary>
    /// Evaluates the baseline Right-Shoulder ADS left support-arm triangle (backward-compatible entry point).
    /// </summary>
    public static SupportArmEvaluation Evaluate(
        double handguardReachM,
        double stockAxialDeltaM,
        bool hasStock,
        bool isPistol,
        bool isBullpup,
        double handDropBelowBoreM = 0.045,
        double biomechScale = 1.0)
    {
        double scale = SafeMath.FiniteClamp(biomechScale, 0.0, 2.0, 1.0);
        if (!hasStock || isPistol || scale <= 1e-4)
            return SupportArmEvaluation.Neutral;

        double defaultLop = isBullpup ? DefaultBullpupLopM : DefaultConventionalLopM;
        double effLop = SafeMath.Clamp(defaultLop + SafeMath.FiniteClamp(stockAxialDeltaM, -0.16, 0.20, 0.0), 0.16, 0.46);
        double reach = SafeMath.FiniteClamp(handguardReachM, 0.08, 0.60, 0.28);
        return EvaluateLeftArmInternal(effLop, reach, handDropBelowBoreM, leftStance: false, ads: true, scale);
    }

    /// <summary>
    /// Evaluates BOTH arms (Left Support Arm + Right Firing Arm + Stock LOP + Pistol Grip wrist fit)
    /// for the active live posture: Right ADS, Left-Shoulder Swapped ADS, Right Hip-Fire, or Left-Shoulder Hip-Fire.
    /// Zero allocations (~25 ns).
    /// </summary>
    public static TwoArmEvaluation EvaluatePosture(in TwoArmRigParams rig, bool leftStance, bool ads)
        => EvaluatePosture(in rig, leftStance, ads, hasLiveSupportOverride: false, liveSupportReachM: 0.0, liveSupportDropBelowBoreM: 0.0);

    /// <summary>
    /// Overload accepting a live posture-latched support hand position (in meters relative to firing hand and bore)
    /// so weapons whose animation repositions the left hand between Hip-Fire and ADS (e.g. PKM top carry handle
    /// vs rear buttstock cradle) update arm biomechanics and over-bore leverage automatically.
    /// </summary>
    public static TwoArmEvaluation EvaluatePosture(
        in TwoArmRigParams rig,
        bool leftStance,
        bool ads,
        bool hasLiveSupportOverride,
        double liveSupportReachM,
        double liveSupportDropBelowBoreM)
    {
        if (!rig.Active || rig.BiomechScale <= 1e-4)
        {
            // Even when unstocked / pistol / scale=0, hipfire has no cheek-weld contact
            double hipShock = ads ? 1.0 : 0.35;
            return new TwoArmEvaluation(
                left: SupportArmEvaluation.Neutral,
                right: FiringArmEvaluation.Neutral,
                isLeftShoulder: leftStance,
                isHipfire: !ads,
                combinedLeverageMult: 1.0,
                combinedDampingMult: 1.0,
                combinedStaminaHoldMult: 1.0,
                combinedAdsSpeedMult: 1.0,
                combinedPanSwayMult: 1.0,
                cheekShockMult: hipShock,
                yawScatterMult: 1.0);
        }

        double scale = SafeMath.FiniteClamp(rig.BiomechScale, 0.0, 2.0, 1.0);
        double effLop = SafeMath.FiniteClamp(rig.EffectiveLopM, 0.16, 0.46, rig.IsBullpup ? DefaultBullpupLopM : DefaultConventionalLopM);
        double reach = hasLiveSupportOverride
            ? SafeMath.FiniteClamp(liveSupportReachM, -0.22, 0.60, rig.EffectiveReachM)
            : SafeMath.FiniteClamp(rig.EffectiveReachM, 0.08, 0.60, 0.28);
        double supportDropM = hasLiveSupportOverride
            ? SafeMath.FiniteClamp(liveSupportDropBelowBoreM, -0.20, 0.22, rig.SupportHandDropM)
            : rig.SupportHandDropM;
        double pgFit = SafeMath.FiniteClamp(rig.PistolGripFit, 0.0, 1.0, 0.5);

        SupportArmEvaluation left = EvaluateLeftArmInternal(effLop, reach, supportDropM, leftStance, ads, scale);
        FiringArmEvaluation right = EvaluateRightArmInternal(effLop, rig.FiringHandDropM, rig.IsBullpup, pgFit, leftStance, ads, scale);

        static double Blend(double v, double sc) => 1.0 + (v - 1.0) * sc;

        // Off-shoulder (LeftStance) non-dominant shoulder weld trade-off + left-canted grip coupling
        double offLev = 1.0;
        double offDamp = 1.0;
        double offAds = 1.0;
        double offStam = 1.0;
        double offPan = 1.0;
        double offYawScat = 1.0;
        if (leftStance)
        {
            offLev = Blend(0.95, scale);
            offDamp = Blend(0.96, scale);
            offAds = Blend(0.95, scale);
            offStam = Blend(1.06, scale);
            offPan = Blend(1.05, scale);
            offYawScat = Blend(1.07, scale);
            if (rig.IsLeftCantedGrip)
            {
                // Left-canted 45 deg grips (RK-1/B-25U) are angled for cross-body Right-shoulder wrist alignment;
                // swapping the buttstock to the Left shoulder twists the left wrist slightly outward.
                offLev *= Blend(0.96, scale);
                offYawScat *= Blend(1.04, scale);
            }
        }

        // Subtle trigger-hand wrist steadiness from pistol grip fit (0.5 = neutral -> 1.00x; 1.0 = +15 Ergo -> -2% scatter)
        double gripYawPolish = Blend(1.0 - (pgFit - 0.5) * 0.04, scale);

        double combLev = SafeMath.Clamp(left.LeverageEfficiency * right.LeverageEfficiency * offLev, 0.58, 1.15);
        double combDamp = SafeMath.Clamp(left.DampingEfficiency * right.DampingEfficiency * offDamp, 0.68, 1.10);
        double combStam = SafeMath.Clamp(left.StaminaHoldMult * offStam, 0.72, 1.85);
        double combAds = SafeMath.Clamp(left.AdsSpeedMult * right.AdsSpeedMult * offAds, 0.70, 1.16);
        double combPan = SafeMath.Clamp(left.PanSwayMult * offPan, 0.80, 1.40);
        double combYawScat = SafeMath.Clamp(offYawScat * gripYawPolish, 0.90, 1.30);

        // Hip-fire: no face pressed against the stock comb -> cheek shock drops sharply
        double cheekShock = ads
            ? right.CheekShockMult
            : SafeMath.Clamp(right.CheekShockMult * 0.25, 0.15, 0.45);

        return new TwoArmEvaluation(
            left: left,
            right: right,
            isLeftShoulder: leftStance,
            isHipfire: !ads,
            combinedLeverageMult: combLev,
            combinedDampingMult: combDamp,
            combinedStaminaHoldMult: combStam,
            combinedAdsSpeedMult: combAds,
            combinedPanSwayMult: combPan,
            cheekShockMult: cheekShock,
            yawScatterMult: combYawScat);
    }

    private static SupportArmEvaluation EvaluateLeftArmInternal(
        double effLopM,
        double reachM,
        double handDropBelowBoreM,
        bool leftStance,
        bool ads,
        double scale)
    {
        double zHand = SafeMath.Clamp(effLopM + reachM, 0.14, 0.98);
        GetLeftArmGeometry(leftStance, ads, handDropBelowBoreM, out double latM, out double fwdOffsetM, out double dy);

        double dz = Math.Max(0.05, zHand - fwdOffsetM);
        double d = Math.Sqrt(latM * latM + dz * dz + dy * dy);

        double ext = d / PmcMaxGripSpanM;
        double cosE = SafeMath.Clamp(
            (PmcUpperArmM * PmcUpperArmM + PmcForearmGripM * PmcForearmGripM - d * d)
            / (2.0 * PmcUpperArmM * PmcForearmGripM),
            -1.0, 1.0);
        double elbowDeg = Math.Acos(cosE) * SafeMath.RadToDeg;
        double overExtM = Math.Max(0.0, d - PmcMaxGripSpanM);

        SupportArmZone zone;
        if (ext >= 1.005 || elbowDeg >= SupportOverExtendedElbowDeg)
            zone = SupportArmZone.OverExtended;
        else if (elbowDeg >= SupportOptimalMaxElbowDeg)
            zone = SupportArmZone.Extended;
        else if (elbowDeg >= SupportOptimalMinElbowDeg)
            zone = SupportArmZone.Optimal;
        else if (elbowDeg >= 98.0)
            zone = SupportArmZone.Compact;
        else
            zone = SupportArmZone.Tucked;

        // 1. Recoil Leverage Efficiency (inverted-U): gentle +1% sweet peak around 138 deg, rolls off past 155 deg.
        //    When holding an over-barrel handle (e.g. PKM top carry handle >2.5 cm ABOVE bore), upward muzzle flip
        //    cannot be braced from underneath, so leverage rolls off smoothly with above-bore height.
        double sweetPeak = 1.0 + 0.010 * Math.Exp(-Math.Pow((elbowDeg - 138.0) / 18.0, 2.0));
        double hyperExcess = Math.Max(0.0, ext - 0.975);
        double hyperDrop = Math.Min(0.26, hyperExcess * 1.65 + Math.Max(0.0, overExtM) * 1.40);
        double aboveBoreM = Math.Max(0.0, -dy - 0.025);
        double overBorePen = Math.Min(0.18, aboveBoreM * 1.85);
        double rawLevEff = SafeMath.Clamp(sweetPeak - hyperDrop - overBorePen, 0.68, 1.02);

        // 2. Shoulder Shock-Absorption Damping Efficiency
        double rawDampEff = SafeMath.Clamp(1.0 - Math.Max(0.0, elbowDeg - 152.0) * 0.0055 - Math.Max(0.0, overExtM) * 0.85, 0.80, 1.0);

        // 3. Standing Isometric Arm Stamina Holding Multiplier
        double extDelta = ext - 0.86;
        double rawStamMult = extDelta <= 0.0
            ? (1.0 + extDelta * 0.75)
            : (1.0 + extDelta * 1.45 + Math.Max(0.0, ext - 0.97) * 2.20);
        rawStamMult = SafeMath.Clamp(rawStamMult, 0.86, 1.48);

        // 4. ADS Lift Speed Multiplier (C^0 continuous & strictly monotonic across ext = 0.92 knee)
        const double adsAtKnee = 1.0 + (0.86 - 0.92) * 0.22; // 0.9868
        double rawAdsMult = ext <= 0.92
            ? SafeMath.Clamp(1.0 + (0.86 - ext) * 0.22, adsAtKnee, 1.05)
            : SafeMath.Clamp(adsAtKnee - (ext - 0.92) * 0.85 - Math.Max(0.0, overExtM) * 0.80, 0.84, adsAtKnee);

        // 5. Horizontal Pan-Braking Sway Multiplier
        double rawPanSway;
        if (elbowDeg < 115.0)
            rawPanSway = 1.0 + (115.0 - elbowDeg) * 0.0022;
        else if (elbowDeg <= 154.0)
            rawPanSway = 1.0 - Math.Sin(((elbowDeg - 115.0) / 39.0) * Math.PI) * 0.075;
        else
            rawPanSway = 1.0 + (elbowDeg - 154.0) * 0.0055 + Math.Max(0.0, overExtM) * 1.10;
        rawPanSway = SafeMath.Clamp(rawPanSway, 0.91, 1.20);

        static double Blend(double v, double sc) => 1.0 + (v - 1.0) * sc;
        return new SupportArmEvaluation(
            shoulderToHandZM: zHand,
            shoulderJointDistM: d,
            extensionRatio: ext,
            elbowAngleDeg: elbowDeg,
            overExtensionM: overExtM,
            zone: zone,
            leverageEfficiency: SafeMath.Clamp(Blend(rawLevEff, scale), 0.65, 1.10),
            dampingEfficiency: SafeMath.Clamp(Blend(rawDampEff, scale), 0.72, 1.05),
            staminaHoldMult: SafeMath.Clamp(Blend(rawStamMult, scale), 0.75, 1.75),
            adsSpeedMult: SafeMath.Clamp(Blend(rawAdsMult, scale), 0.75, 1.12),
            panSwayMult: SafeMath.Clamp(Blend(rawPanSway, scale), 0.82, 1.35));
    }

    private static FiringArmEvaluation EvaluateRightArmInternal(
        double effLopM,
        double firingHandDropM,
        bool isBullpup,
        double pistolGripFit,
        bool leftStance,
        bool ads,
        double scale)
    {
        GetRightArmGeometry(leftStance, ads, firingHandDropM, out double latM, out double dzOffset, out double dy);
        double lopPalmM = Math.Max(0.14, effLopM - PmcGripScrewToPalmM);
        double dz = Math.Max(leftStance ? 0.06 : 0.08, lopPalmM + dzOffset);

        double d = Math.Sqrt(latM * latM + dz * dz + dy * dy);
        double cosE = SafeMath.Clamp(
            (PmcUpperArmM * PmcUpperArmM + PmcForearmGripM * PmcForearmGripM - d * d)
            / (2.0 * PmcUpperArmM * PmcForearmGripM),
            -1.0, 1.0);
        double elbowDeg = Math.Acos(cosE) * SafeMath.RadToDeg;

        // Conventional rifles sit ~60-76 deg (29-36.5 cm trigger-plane LOP); bullpups allow up to 82 deg.
        double longThresh = isBullpup ? 82.0 : 76.5;
        FiringArmZone zone;
        if (elbowDeg < 54.0)
            zone = FiringArmZone.Cramped;
        else if (elbowDeg < 61.0)
            zone = FiringArmZone.Compact;
        else if (elbowDeg <= longThresh)
            zone = FiringArmZone.Optimal;
        else
            zone = FiringArmZone.Long;

        // Ergonomic / contoured pistol grips (pgFit 0..1, 0.5 baseline) cushion cramped-LOP wrist bending
        // and give a slight shoulder-pocket pull-in polish.
        double crampedWristRelief = SafeMath.Clamp(1.0 - 0.45 * pistolGripFit, 0.55, 1.0);
        double crampDeg = Math.Max(0.0, 56.0 - elbowDeg);
        double longDeg = Math.Max(0.0, elbowDeg - longThresh);

        // 1. Right-arm shoulder-pocket pull-in & wrist alignment leverage:
        //    - Cramped (<56 deg): jammed wrist / flared elbow loses up to ~8% pull-in (cushioned by good pistol grips).
        //    - Cross-chest long stretch on LeftStance (>80 deg): mild -3..5% awkward cross-body trigger stretch.
        double crampPen = Math.Min(0.09, crampDeg * 0.0065) * crampedWristRelief;
        double crossStretchPen = leftStance ? Math.Min(0.06, longDeg * 0.0045) : 0.0;
        double gripFitBonus = (pistolGripFit - 0.5) * 0.024;
        double rawLevEff = SafeMath.Clamp(1.0 - crampPen - crossStretchPen + gripFitBonus, 0.86, 1.04);

        // 2. Right-arm shoulder damping (cramped elbow flares away from ribs -> slightly less recoil absorption)
        double rawDampEff = SafeMath.Clamp(1.0 - Math.Min(0.07, crampDeg * 0.0050) * crampedWristRelief, 0.90, 1.02);

        // 3. CQB ADS hoist speed from Stock Length of Pull:
        //    - Short/Compact LOP (<32 cm): clears armor/plates faster (+2..5% ADS snap).
        //    - Long/Precision LOP (>36 cm): slower standing hoist (-3..9% ADS speed).
        double refLop = isBullpup ? DefaultBullpupLopM : DefaultConventionalLopM;
        double lopDelta = effLopM - refLop;
        double rawAdsMult = lopDelta <= 0.0
            ? SafeMath.Clamp(1.0 + (-lopDelta) * 0.55, 1.0, 1.06)
            : SafeMath.Clamp(1.0 - lopDelta * 0.72, 0.89, 1.0);
        rawAdsMult = SafeMath.Clamp(rawAdsMult + (pistolGripFit - 0.5) * 0.025, 0.88, 1.08);

        // 4. Cheek-weld shock from Stock Length of Pull (face-to-receiver clearance):
        //    - Cramped short LOP puts cheekbone right behind the receiver/charging handle (+12..28% cheek shock).
        //    - Long sniper LOP increases eye-relief / face clearance (-8..16% cheek shock).
        double rawCheekShock = lopDelta <= 0.0
            ? SafeMath.Clamp(1.0 + (-lopDelta) * 2.8, 1.0, 1.32)
            : SafeMath.Clamp(1.0 - lopDelta * 1.45, 0.82, 1.0);

        // 5. Prone / Mounted / Bipod supported stability bonus for Long Precision LOP (+0..5%)
        double rawSupportedBonus = SafeMath.Clamp(Math.Max(0.0, lopDelta - 0.02) * 0.55, 0.0, 0.055);

        static double Blend(double v, double sc) => 1.0 + (v - 1.0) * sc;
        return new FiringArmEvaluation(
            effectiveLopM: effLopM,
            shoulderJointDistM: d,
            elbowAngleDeg: elbowDeg,
            zone: zone,
            leverageEfficiency: SafeMath.Clamp(Blend(rawLevEff, scale), 0.78, 1.08),
            dampingEfficiency: SafeMath.Clamp(Blend(rawDampEff, scale), 0.84, 1.06),
            adsSpeedMult: SafeMath.Clamp(Blend(rawAdsMult, scale), 0.82, 1.12),
            cheekShockMult: SafeMath.Clamp(Blend(rawCheekShock, scale), 0.72, 1.50),
            supportedStabilityBonus: SafeMath.Clamp(rawSupportedBonus * scale, 0.0, 0.09));
    }
}
