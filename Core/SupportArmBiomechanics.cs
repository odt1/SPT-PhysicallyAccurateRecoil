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

/// <summary>
/// Closed-form left support-arm triangle biomechanics (Left Shoulder -> Left Elbow -> Support Hand)
/// calibrated directly to EFT's actual PMC skeleton measurements from <c>skeleton.bundle</c>:
///   - Base HumanLUpperarm -> Base HumanLForearm1 : 29.65 cm
///   - Base HumanLForearm1 -> Base HumanLPalm     : 25.10 cm (+7.0 cm palm grip center = 32.10 cm; +18.26 cm fingertip)
///   - Base HumanLUpperarm -> Base HumanRUpperarm : 32.52 cm (Weapon_root lateral offset = 29.23 cm -> ~26.5 cm bladed)
///   - Base HumanLCollarbone protraction + ~25 deg bladed rifle stance = ~11.0 cm forward of right buttstock pocket
///   - Max practical buttstock-to-grip-center Z at 180 deg straight arm = ~66.8 cm (~73.9 cm fingertip stretch)
///
/// Captures the real-world inverted-U trade-off between tucked holds (~90-108 deg: peak bicep stamina & nimble ADS),
/// tactical/extended sweet spot (~118-154 deg: peak recoil leverage & crisp pan braking), and hyper-extension
/// (>160 deg / >66.8 cm: straight-arm lock-out loses push-pull shoulder damping and spikes deltoid fatigue).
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
    public const double PmcShoulderLatM = 0.2650;                                   // bladed LUpperarm -> Weapon_root
    public const double PmcShoulderFwdM = 0.1100;                                   // LCollarbone protraction + bladed chest

    // Maximum practical horizontal distance from buttstock pocket to support grip center at 180 deg straight arm (~66.8 cm)
    public static readonly double MaxPracticalButtstockToGripZM =
        PmcShoulderFwdM + Math.Sqrt(PmcMaxGripSpanM * PmcMaxGripSpanM - PmcShoulderLatM * PmcShoulderLatM);

    // Absolute fingertip stretch ceiling from buttstock pocket (~73.9 cm)
    public static readonly double MaxFingertipButtstockToGripZM =
        PmcShoulderFwdM + Math.Sqrt(PmcMaxFingerSpanM * PmcMaxFingerSpanM - PmcShoulderLatM * PmcShoulderLatM);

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

        // Buttstock pocket -> firing grip (~28 cm conventional, ~33 cm bullpup) + Stock LOP shift + support hand span
        double shoulderToPg = (isBullpup ? 0.33 : 0.28) + SafeMath.FiniteClamp(stockAxialDeltaM, -0.16, 0.20, 0.0);
        double reach = SafeMath.FiniteClamp(handguardReachM, 0.12, 0.60, 0.28);
        double zHand = SafeMath.Clamp(shoulderToPg + reach, 0.32, 0.95);

        // Vertical drop from shoulder pocket to support palm (subtle contribution to 3D distance)
        double dy = SafeMath.FiniteClamp(handDropBelowBoreM, -0.05, 0.18, 0.045);
        double dz = Math.Max(0.05, zHand - PmcShoulderFwdM);
        double d = Math.Sqrt(PmcShoulderLatM * PmcShoulderLatM + dz * dz + dy * dy);

        double ext = d / PmcMaxGripSpanM;
        double cosE = SafeMath.Clamp(
            (PmcUpperArmM * PmcUpperArmM + PmcForearmGripM * PmcForearmGripM - d * d)
            / (2.0 * PmcUpperArmM * PmcForearmGripM),
            -1.0, 1.0);
        double elbowDeg = Math.Acos(cosE) * SafeMath.RadToDeg;
        double overExtM = Math.Max(0.0, d - PmcMaxGripSpanM);

        SupportArmZone zone;
        if (ext >= 1.005 || elbowDeg >= 166.0)
            zone = SupportArmZone.OverExtended;
        else if (elbowDeg >= 136.0)
            zone = SupportArmZone.Extended;
        else if (elbowDeg >= 112.0)
            zone = SupportArmZone.Optimal;
        else if (elbowDeg >= 98.0)
            zone = SupportArmZone.Compact;
        else
            zone = SupportArmZone.Tucked;

        // 1. Recoil Leverage Efficiency (inverted-U):
        //    - Tucked..Extended up to ~155 deg (ext <= 0.975): full 1.00x (small +2% peak around 128-148 deg)
        //    - Past ~155 deg (ext > 0.975): elbow nears straight lock-out -> bicep loses rearward pull-into-shoulder
        //      component (sin(bend) -> 0), so leverage rolls over smoothly (-8% at +2cm overreach, up to -24% max).
        double sweetPeak = 1.0 + 0.010 * Math.Exp(-Math.Pow((elbowDeg - 138.0) / 18.0, 2.0));
        double hyperExcess = Math.Max(0.0, ext - 0.975);
        double hyperDrop = Math.Min(0.26, hyperExcess * 1.65 + Math.Max(0.0, overExtM) * 1.40);
        double rawLevEff = SafeMath.Clamp(sweetPeak - hyperDrop, 0.74, 1.02);

        // 2. Shoulder Shock-Absorption Damping Efficiency:
        //    - Bent arm acts like a compliant shock absorber; straight-locked arm (>155 deg) transfers harsher chatter.
        double rawDampEff = SafeMath.Clamp(1.0 - Math.Max(0.0, elbowDeg - 152.0) * 0.0055 - Math.Max(0.0, overExtM) * 0.85, 0.80, 1.0);

        // 3. Standing Isometric Arm Stamina Holding Multiplier:
        //    - Tucked (~88-105 deg, ext 0.70-0.80): peak bicep stack -> ~0.88x - 0.94x drain (+8..13% longer ADS hold!)
        //    - Sweet spot (~115-128 deg, ext ~0.85-0.89): ~1.00x neutral
        //    - Extended (~142-154 deg, ext 0.945-0.975, e.g. Kitted PKP 35cm): ~1.12x - 1.20x drain (honest deltoid load)
        //    - Over-Extended (ext > 1.00): climbs smoothly up to 1.48x drain (fingertip-stretch deltoid burn!)
        double extDelta = ext - 0.86;
        double rawStamMult;
        if (extDelta <= 0.0)
        {
            rawStamMult = 1.0 + extDelta * 0.75; // tucked 0.71 -> ~0.89x
        }
        else
        {
            rawStamMult = 1.0 + extDelta * 1.45 + Math.Max(0.0, ext - 0.97) * 2.20;
        }
        rawStamMult = SafeMath.Clamp(rawStamMult, 0.86, 1.48);

        // 4. ADS Lift Speed Multiplier:
        //    - Tucked/compact arms travel less vertical arc to shoulder (+3..4%); over-extended arms hoist strained (-12%).
        double rawAdsMult = ext <= 0.92
            ? SafeMath.Clamp(1.0 + (0.86 - ext) * 0.22, 0.98, 1.05)
            : SafeMath.Clamp(1.0 - (ext - 0.92) * 0.85 - Math.Max(0.0, overExtM) * 0.80, 0.84, 1.0);

        // 5. Horizontal Pan-Braking Sway Multiplier (lower = crisper braking):
        //    - Extended sweet spot (125-152 deg): best triangular bracing against yaw overshoot (~0.93x sway)
        //    - Tucked (<105 deg): slightly looser horizontal braking (~1.05x)
        //    - Over-extended (>162 deg): straight-arm tremor (~1.16x)
        double rawPanSway;
        if (elbowDeg < 115.0)
            rawPanSway = 1.0 + (115.0 - elbowDeg) * 0.0022;
        else if (elbowDeg <= 154.0)
            rawPanSway = 1.0 - Math.Sin(((elbowDeg - 115.0) / 39.0) * Math.PI) * 0.075;
        else
            rawPanSway = 1.0 + (elbowDeg - 154.0) * 0.0055 + Math.Max(0.0, overExtM) * 1.10;
        rawPanSway = SafeMath.Clamp(rawPanSway, 0.91, 1.20);

        // Blend all effects smoothly by biomechScale (0.0 = 1.0x neutral)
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
}
