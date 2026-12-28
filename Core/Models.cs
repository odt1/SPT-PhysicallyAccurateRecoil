using System;
using System.ComponentModel;

namespace PhysicallyAccurateRecoil.Core;

public enum ActionType
{
    DirectImpingement,
    ShortStrokePiston,
    LongStrokePiston,
    BalancedAction,
    StraightBlowback,
    DelayedBlowback,
    RedirectedBolt,
    BoltAction,
    PistolTiltBarrel,
}

public enum MuzzleType
{
    Bare,
    FlashHider,
    MuzzleBrake,
    Compensator,
    Suppressor,
    FlowSuppressor,
    BlastDiffuser,
}

public enum StockType
{
    Inline,
    DropComb,
    WireOrFolding,
    FoldedOrNone,
}

public enum ForegripStyle
{
    None,
    Vertical,
    Hybrid,
    Angled,
    Canted45,
    Enclosed,
}

public enum BufferTubeTier
{
    None,
    Standard,
    Enhanced,
    Hydraulic,
}

public enum Stance
{
    Standing,
    Crouched,
    Prone,
    Mounted,
    BipodLoaded,
    BipodUnloaded,
}

public enum AssistPreset
{
    [Description("Pure Physics (CS)")]
    PurePhysicsCS,
    [Description("Hybrid")]
    Hybrid,
    [Description("Tarkov Assist")]
    TarkovAssist,
    [Description("Custom")]
    Custom,
}

public enum RecoilUiFormat
{
    [Description("Familiar Score (0-150)")]
    FamiliarScore,
    [Description("Real Degrees (deg)")]
    Degrees,
}

public static class SafeMath
{
    public const double DegToRad = Math.PI / 180.0;
    public const double RadToDeg = 180.0 / Math.PI;

    public static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

    public static double FiniteOr(double v, double fallback) => IsFinite(v) ? v : fallback;

    public static double Clamp(double v, double min, double max)
    {
        if (!IsFinite(v))
            return min;
        if (v < min)
            return min;
        if (v > max)
            return max;
        return v;
    }

    public static double FiniteClamp(double v, double min, double max, double fallback)
    {
        if (!IsFinite(v))
            return Clamp(fallback, min, max);
        if (v < min)
            return min;
        if (v > max)
            return max;
        return v;
    }
}

public sealed class AmmoPhysicsInput
{
    public string TemplateId { get; set; } = string.Empty;
    public string Name { get; set; } = "Default 5.56x45";
    public string Caliber { get; set; } = "Caliber556x45NATO";
    public double BulletMassGrams { get; set; } = 4.0;
    public int ProjectileCount { get; set; } = 1;
    public double InitialSpeedMps { get; set; } = 900.0;
    public double CartridgeWeightKg { get; set; } = 0.012;
    public double BulletDiameterMm { get; set; } = 5.56;
    public double WadMassGrams { get; set; } = 0.0;
    public double? OverrideEjectaGrams { get; set; }

    public bool IsShotgunCaliber()
    {
        if (string.IsNullOrEmpty(Caliber))
            return false;
        return Caliber.IndexOf("12g", StringComparison.OrdinalIgnoreCase) >= 0
            || Caliber.IndexOf("20g", StringComparison.OrdinalIgnoreCase) >= 0
            || Caliber.IndexOf("23x75", StringComparison.OrdinalIgnoreCase) >= 0
            || Caliber.IndexOf("shotgun", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Runs the decoupled condition-gated AmmoDataSanitizer (see BallisticData.cs).
    /// </summary>
    public SanitizedAmmoResult EvaluateSanitized(bool strictSandboxParity = false)
    {
        return AmmoDataSanitizer.Evaluate(this, strictSandboxParity);
    }

    /// <summary>
    /// Total mass exiting the muzzle (kg), including condition-gated shotgun/caliber DB guards.
    /// </summary>
    public double ComputeTotalEjectaKg(bool strictSandboxParity = false)
    {
        return AmmoDataSanitizer.Evaluate(this, strictSandboxParity).EjectaKg;
    }

    /// <summary>
    /// Thermodynamic estimate of propellant charge mass (kg) bounded by physical case capacity.
    /// </summary>
    public double ComputePowderMassKg(bool strictSandboxParity = false)
    {
        return AmmoDataSanitizer.Evaluate(this, strictSandboxParity).PowderKg;
    }
}

public sealed class WeaponModInput
{
    // If true, TotalWeaponWeightKg and DirectSpeedFactor are taken straight from EFT's live Weapon.
    public bool UseDirectLiveTotals { get; set; } = false;
    public double TotalWeaponWeightKg { get; set; } = 3.29;
    public double DirectSpeedFactor { get; set; } = 1.0;

    // Optional live 3D distance (m) measured from Unity Fireport to RecoilPivot. <= 0 uses geometric fallback.
    public double MeasuredMuzzleDistM { get; set; } = 0.0;

    // Optional live 3D stock & firing-hand measurements (meters) extracted from mounted WeaponPrefab meshes/bones:
    // MeasuredLopM: buttpad rear face -> firing grip center (before WC axial slide scaling; <= 0 uses default 28/33cm).
    // MeasuredButtpadDropM: vertical drop from fireport bore down to buttpad center (<= 0 uses stock-type fallback).
    // MeasuredFiringHandDropM: vertical drop from fireport bore down to firing grip palm (<= 0 uses 7.5 cm default).
    public double MeasuredLopM { get; set; } = 0.0;
    public double MeasuredButtpadDropM { get; set; } = 0.0;
    public double MeasuredFiringHandDropM { get; set; } = 0.0;

    // Barrel parameters
    public double BarrelLengthIn { get; set; } = 14.5;
    public double PresetBarrelLengthIn { get; set; } = 14.5;
    public double RefBarrelLengthIn { get; set; } = 16.0;
    public double BarrelVelocityPct { get; set; } = 0.0;
    public double BarrelWeightKg { get; set; } = 0.509;

    // Outermost active muzzle device
    public MuzzleType MuzzleType { get; set; } = MuzzleType.FlashHider;
    public double MuzzleRecoilPct { get; set; } = -5.0;
    public double MuzzleWeightKg { get; set; } = 0.064;
    public double MuzzleBackpressure { get; set; } = 0.0;
    public bool MuzzleSealedAdapterPresent { get; set; } = false;

    // Stock subtree (buttstock, optional rubber buttpad, and buffer tube tier)
    public StockType StockType { get; set; } = StockType.Inline;
    public double StockRecoilPct { get; set; } = -20.0;
    public double StockWeightKg { get; set; } = 0.857;
    public bool HasButtpad { get; set; } = false;
    public double ButtpadRecoilPct { get; set; } = 0.0;
    public BufferTubeTier BufferTubeTier { get; set; } = BufferTubeTier.None;
    public double BufferTubeRecoilPct { get; set; } = 0.0;

    // Optional com.tyfon.weaponcustomizer bone deltas in weapon-root space (meters)
    // StockAxialDeltaM: positive = extended rearward (longer length of pull), negative = collapsed forward.
    // StockVerticalDeltaM: positive = comb raised upward closer to bore line, negative = lowered below bore.
    public double StockAxialDeltaM { get; set; } = 0.0;
    public double StockVerticalDeltaM { get; set; } = 0.0;
    public bool HasCustomForegripReach { get; set; } = false;

    // Support hand, handguard, pistol grip, receiver/slide, ergonomics, gas block, and mass breakdown
    public ForegripStyle ForegripStyle { get; set; } = ForegripStyle.None;
    public ForegripPoseMetrics ForegripPose { get; set; } = ForegripPoseMetrics.None;
    public double ForegripRecoilPct { get; set; } = 0.0;
    public double HandguardReachM { get; set; } = 0.28;
    public double HandguardWeightKg { get; set; } = 0.0;
    public double HandguardRecoilPct { get; set; } = 0.0;
    public double FrontAccessoryWeightKg { get; set; } = 0.0;
    public int FrontAccessoryCount { get; set; } = 0;
    public double BipodWeightKg { get; set; } = 0.0;
    public double OpticWeightKg { get; set; } = 0.0;
    public bool HasPistolGrip { get; set; } = false;
    public double PistolGripErgonomics { get; set; } = 5.0;
    public double PistolGripRecoilPct { get; set; } = 0.0;
    public double ReceiverRecoilPct { get; set; } = 0.0;
    public bool HasAdjustableGasBlock { get; set; } = false;
    public double GasBlockRecoilPct { get; set; } = 0.0;
    public double TotalErgonomics { get; set; } = 52.0;
    public double ChassisMassKg { get; set; } = 1.500;
    public double AmmoMassKg { get; set; } = 0.360;
    public double Durability { get; set; } = 100.0;

    // Optional live 3D rigid-body mass distribution measured from mounted WeaponPrefab mod transforms
    // relative to the fireport bore centerline (X=right, Y=up) and shoulder/wrist pivot (Z=forward).
    public MassDistribution3D Mass3D { get; set; } = MassDistribution3D.None;
}

/// <summary>
/// Pre-accumulated rigid-body 3D mass moments of all mounted weapon mods (excluding dynamic magazine ammo,
/// which is evaluated at <see cref="MagX"/>/<see cref="MagY"/>/<see cref="MagZ"/> so per-shot ammo depletion
/// updates true 3D Center of Mass and (I_pitch, I_yaw, I_roll) in O(1) with zero allocations).
/// Coordinate frame: X = right of bore (m), Y = above bore (m), Z = forward of shoulder/wrist pivot (m).
/// </summary>
public readonly struct MassDistribution3D
{
    public static readonly MassDistribution3D None = default;

    public readonly bool HasMeasured3D;
    public readonly int MeasuredModCount;
    public readonly double FixedModMassKg;
    public readonly double SumMx;
    public readonly double SumMy;
    public readonly double SumMz;
    public readonly double SumMxx;
    public readonly double SumMyy;
    public readonly double SumMzz;
    public readonly double MagX;
    public readonly double MagY;
    public readonly double MagZ;
    public readonly double ReceiverZ;
    public readonly double AboveBoreMassKg;
    public readonly double BelowBoreMassKg;
    public readonly double OffAxisMassKg;

    public MassDistribution3D(
        int measuredModCount,
        double fixedModMassKg,
        double sumMx,
        double sumMy,
        double sumMz,
        double sumMxx,
        double sumMyy,
        double sumMzz,
        double magX,
        double magY,
        double magZ,
        double receiverZ,
        double aboveBoreMassKg,
        double belowBoreMassKg,
        double offAxisMassKg)
    {
        HasMeasured3D = measuredModCount > 0 && fixedModMassKg > 0.01;
        MeasuredModCount = measuredModCount;
        FixedModMassKg = fixedModMassKg;
        SumMx = sumMx;
        SumMy = sumMy;
        SumMz = sumMz;
        SumMxx = sumMxx;
        SumMyy = sumMyy;
        SumMzz = sumMzz;
        MagX = magX;
        MagY = magY;
        MagZ = magZ;
        ReceiverZ = receiverZ;
        AboveBoreMassKg = aboveBoreMassKg;
        BelowBoreMassKg = belowBoreMassKg;
        OffAxisMassKg = offAxisMassKg;
    }
}

public sealed class WeaponArchetype
{
    public string Name { get; set; } = "Generic Rifle";
    public ActionType Action { get; set; } = ActionType.DirectImpingement;
    public double Rpm { get; set; } = 700.0;
    public bool IsPistol { get; set; } = false;
    public double BoreOffsetInlineM { get; set; } = 0.019;
    public double BcgMassKg { get; set; } = 0.33;
    public double BcgHeightOffsetM { get; set; } = 0.002;
    public double BcgTravelM { get; set; } = 0.095;
    public double BaseMoa { get; set; } = 2.0;
    public bool IsSmoothbore { get; set; } = false;
    public double RiflingTwistM { get; set; } = 0.22;
    public bool RiflingTwistRight { get; set; } = true;
    public StockType DefaultStockType { get; set; } = StockType.Inline;
    public double RefBarrelLengthIn { get; set; } = 16.0;
    public bool IsIntegrallySuppressed { get; set; } = false;
    public bool HasIntegralStock { get; set; } = false;
    public bool IsBullpup { get; set; } = false;
    public bool AllowExternalHyperburstScale { get; set; } = false;
    public bool IsFallbackArchetype { get; set; } = false;
}

public sealed class PhysicsOperatorState
{
    public Stance Stance { get; set; } = Stance.Standing;
    public bool Ads { get; set; } = true;

    // Continuous horizontal movement speed factor (0 = stationary, 1 = full walk/strafe ~2.8 m/s).
    public double MoveSpeedFactor { get; set; } = 0.0;

    // Directional horizontal velocity normalized to [-1, +1] in the shooter's aim frame:
    //   MoveForwardFactor: +1 = walking forward into recoil, -1 = backpedaling over heels.
    //   MoveStrafeFactor:  +1 = strafing right, -1 = strafing left.
    public double MoveForwardFactor { get; set; } = 0.0;
    public double MoveStrafeFactor { get; set; } = 0.0;

    // Compatibility helper: true when MoveSpeedFactor > 0.05; assigning true/false sets 1.0/0.0.
    public bool Moving
    {
        get => MoveSpeedFactor > 0.05;
        set
        {
            if (value)
            {
                if (MoveSpeedFactor <= 0.05)
                    MoveSpeedFactor = 1.0;
            }
            else
            {
                MoveSpeedFactor = 0.0;
                MoveForwardFactor = 0.0;
                MoveStrafeFactor = 0.0;
            }
        }
    }

    public bool IsAirborne { get; set; } = false;
    public bool IsBlindfiring { get; set; } = false;

    // Default OFF: locks skills to neutral 1.0x trained-operator baseline.
    public bool EnableRecoilControl { get; set; } = false;
    public int RecoilControlLevel { get; set; } = 10;
    public bool EnableWeaponSkill { get; set; } = false;
    public int WeaponSkillLevel { get; set; } = 10;

    public double Stamina { get; set; } = 1.0;
    public bool ArmInjured { get; set; } = false;
    public double TorsoCompliance { get; set; } = 1.0;
    public bool LeftStance { get; set; } = false;

    // Live receiver roll relative to the shooter's torso/un-canted hands frame (rad):
    //   > 0 = CW (receiver top tilted right); < 0 = CCW (e.g. -45 deg standard right-rail canted red dot).
    // Rotates bore-axis pitch/yaw recoil into the canted receiver plane cleanly.
    public double ReceiverCantRad { get; set; } = 0.0;

    // Live Q/E lean roll angle (rad; > 0 = lean right / CW, < 0 = lean left / CCW).
    // Rotates world-horizon camera climb to stay aligned with the leaned weapon and camera.
    public double LeanRollRad { get; set; } = 0.0;

    // Optional live first-person animated support-hand hold sampled from EFT HandsHierarchy IK
    // and latched per (Ads, LeftStance) posture (e.g. PKM Hip-Fire top carry handle vs ADS box hold).
    // False by default for static previews, weapon inspector, and headless unit tests.
    public bool HasLiveSupportHand { get; set; } = false;
    public double LiveSupportReachM { get; set; } = 0.28;
    public double LiveSupportDropBelowBoreM { get; set; } = 0.045;
}

public sealed class GameAssistConfig
{
    // Default: Pure Physics / CS (0% auto-recovery, 0% in-burst auto-comp, 100% camera climb transfer).
    public double AutoRecovery { get; set; } = 0.0;
    public double InBurstAutoComp { get; set; } = 0.0;
    public double CameraClimbScale { get; set; } = 1.0;
    public bool CompensationAware { get; set; } = true;
}

public sealed class AdvancedMultipliers
{
    // Master & Per-Channel Output Multipliers
    public double GlobalRecoilScale { get; set; } = 1.0;
    public double VerticalClimbScale { get; set; } = 1.0;
    public double HorizontalYawScale { get; set; } = 1.0;
    public double KickBackZScale { get; set; } = 1.0;
    public double BcgImpulseScale { get; set; } = 1.0;
    public double CheekShockScale { get; set; } = 1.0;
    public double MuzzleBrakeScale { get; set; } = 1.0;
    public double CompensatorScale { get; set; } = 1.0;
    public double SuppressorBackpressureScale { get; set; } = 1.0;
    public double StockCouplingScale { get; set; } = 1.0;
    public double ForegripLeverageScale { get; set; } = 1.0;
    public double GripPoseInfluence { get; set; } = 1.0;
    public double PistolGripScale { get; set; } = 1.0;
    public double HandguardInfluenceScale { get; set; } = 1.0;
    public double UpperReceiverScale { get; set; } = 1.0;
    public double ButtpadCushionScale { get; set; } = 1.0;
    public double BufferTubeScale { get; set; } = 1.0;
    public double WeaponCustomizerInfluence { get; set; } = 1.0;

    // Gameplay-Parity Blend (0.0 = Pure Physical Sim, 1.0 = Balanced Tarkov Parity, 1.5 = Strong RPG)
    public double PartParityScale { get; set; } = 1.0;

    // Tunable Model Parameters ("Judgment Calls" - all exposed in F12 Advanced Settings)
    public double VisualKickBackGain { get; set; } = 1.5;
    public double PropellantGasScale { get; set; } = 1.0;
    public double HorizontalJitterScale { get; set; } = 1.0;
    public double ShoulderDriftScale { get; set; } = 1.0;
    public double BcgChatterScale { get; set; } = 1.0;
    public double InertiaClimbResist { get; set; } = 1.0;
    public double StandingBalanceScale { get; set; } = 1.0;
    public double BoreComShiftScale { get; set; } = 1.0;
    public double SupportArmBiomechScale { get; set; } = 1.0;
    public double StanceBonusScale { get; set; } = 1.0;
    public double HipfirePenaltyScale { get; set; } = 1.0;
    public double MovementPenaltyScale { get; set; } = 1.0;
    public double ErgoInfluenceHalfSpan { get; set; } = 0.04;
    public double MuzzleBrakeMaxGasCut { get; set; } = 0.95;
    public double CompensatorMaxPortFrac { get; set; } = 0.018;
    public double SuppressorMaxGasCut { get; set; } = 0.55;
    public double StockBaseQuality { get; set; } = 0.79;
    public double StockBoreTrimGain { get; set; } = 0.28;
    public double ForegripRecoilGain { get; set; } = 1.95;
    public double ReachInfluenceHalfSpan { get; set; } = 0.15;
    public double GasBlockMaxBcgCut { get; set; } = 0.32;
    public double TorsoPitchYieldRate { get; set; } = 3.6;
    public double TorsoYawYieldRate { get; set; } = 2.3;
    public double UnanchoredYawPenalty { get; set; } = 1.15;
    public double RapidFireGripShift { get; set; } = 0.95;
    public double PistolForearmInertia { get; set; } = 0.036;
    public double WcMaxStockAxialCm { get; set; } = 10.0;
    public double WcMaxStockVerticalMm { get; set; } = 15.0;

    public static readonly AdvancedMultipliers Identity = new();
}

public readonly struct WeaponPhysicsSnapshot
{
    public readonly double WeaponMassKg;
    public readonly double PitchInertia;
    public readonly double YawInertia;
    public readonly double RollInertia;
    public readonly double BoreOffsetM;
    public readonly double ShoulderLateralM;
    public readonly double MuzzleDistM;

    public readonly double ActualVelocityMps;
    public readonly double BulletImpulseNs;
    public readonly double RawGasImpulseNs;
    public readonly double EffectiveGasImpulseNs;
    public readonly double TotalImpulseNs;
    public readonly double GasFraction;
    public readonly double BrakeReductionPct;
    public readonly double CompTorqueNms;

    public readonly double FreeRecoilVelMps;
    public readonly double FreeRecoilEnergyJ;

    public readonly double BcgImpulseNs;
    public readonly double BcgReturnNs;
    public readonly double BcgBottomTimeS;
    public readonly double BcgBottomDurS;
    public readonly double BcgReturnTimeS;
    public readonly double BcgPitchLeverM;

    public readonly double RiflingRollImpulseNms;
    public readonly double StockCoupling;
    public readonly double HandLeverage;
    public readonly double HandLeverageYaw;
    public readonly double GripYawJitterMult;
    public readonly double GripRollStabilityMult;
    public readonly double BcgChatterMult;
    public readonly double ButtpadDampingBonus;
    public readonly double StandingCantileverNm;
    public readonly double StandingOverload;
    public readonly double RailClutterLoad;
    public readonly double ComXMeters;
    public readonly double ComYMeters;
    public readonly double ComZMeters;
    public readonly double TopHeavyLoad;
    public readonly double KeelStabilityBonus;
    public readonly double AsymYawLeverM;
    public readonly bool UsedMeasured3DMass;
    public readonly SupportArmEvaluation SupportArm;
    public readonly FiringArmEvaluation FiringArm;
    public readonly TwoArmRigParams ArmRig;
    public readonly double EffectiveLopM;
    public readonly bool UsedMeasured3DLop;
    public readonly double ErgoFactor;
    public readonly double CheekShockFactor;
    public readonly double BlastConcussion;
    public readonly double EffectiveMoa;

    // Diagnostic mirrors for Debug HUD & Weapon Inspector UI
    public readonly MuzzleType ActiveMuzzleType;
    public readonly StockType ActiveStockType;
    public readonly ForegripStyle ActiveForegripStyle;
    public readonly ForegripPoseMetrics ActiveForegripPose;
    public readonly BufferTubeTier ActiveBufferTubeTier;
    public readonly bool HasButtpad;
    public readonly double EffectiveBackpressure;
    public readonly double EffectiveHandguardReachM;
    public readonly double AppliedStockAxialDeltaM;
    public readonly double AppliedStockVerticalDeltaM;
    public readonly string AmmoSanitizerTag;

    public WeaponPhysicsSnapshot(
        double weaponMassKg,
        double pitchInertia,
        double yawInertia,
        double rollInertia,
        double boreOffsetM,
        double shoulderLateralM,
        double muzzleDistM,
        double actualVelocityMps,
        double bulletImpulseNs,
        double rawGasImpulseNs,
        double effectiveGasImpulseNs,
        double totalImpulseNs,
        double gasFraction,
        double brakeReductionPct,
        double compTorqueNms,
        double freeRecoilVelMps,
        double freeRecoilEnergyJ,
        double bcgImpulseNs,
        double bcgReturnNs,
        double bcgBottomTimeS,
        double bcgBottomDurS,
        double bcgReturnTimeS,
        double bcgPitchLeverM,
        double riflingRollImpulseNms,
        double stockCoupling,
        double handLeverage,
        double ergoFactor,
        double cheekShockFactor,
        double blastConcussion,
        double effectiveMoa,
        MuzzleType activeMuzzleType,
        StockType activeStockType,
        double effectiveBackpressure,
        double effectiveHandguardReachM,
        double appliedStockAxialDeltaM,
        double appliedStockVerticalDeltaM,
        string ammoSanitizerTag = "",
        double handLeverageYaw = -1.0,
        double gripYawJitterMult = 1.0,
        double gripRollStabilityMult = 1.0,
        double buttpadDampingBonus = 0.0,
        ForegripStyle activeForegripStyle = ForegripStyle.None,
        BufferTubeTier activeBufferTubeTier = BufferTubeTier.None,
        bool hasButtpad = false,
        double bcgChatterMult = 1.0,
        ForegripPoseMetrics activeForegripPose = default,
        double standingCantileverNm = 0.0,
        double standingOverload = 0.0,
        double railClutterLoad = 0.0,
        double comXMeters = 0.0,
        double comYMeters = 0.0,
        double comZMeters = 0.0,
        double topHeavyLoad = 0.0,
        double keelStabilityBonus = 0.0,
        double asymYawLeverM = 0.0,
        bool usedMeasured3DMass = false,
        SupportArmEvaluation supportArm = default,
        FiringArmEvaluation firingArm = default,
        TwoArmRigParams armRig = default,
        double effectiveLopM = 0.28,
        bool usedMeasured3DLop = false)
    {
        WeaponMassKg = weaponMassKg;
        PitchInertia = pitchInertia;
        YawInertia = yawInertia;
        RollInertia = rollInertia;
        BoreOffsetM = boreOffsetM;
        ShoulderLateralM = shoulderLateralM;
        MuzzleDistM = muzzleDistM;
        ActualVelocityMps = actualVelocityMps;
        BulletImpulseNs = bulletImpulseNs;
        RawGasImpulseNs = rawGasImpulseNs;
        EffectiveGasImpulseNs = effectiveGasImpulseNs;
        TotalImpulseNs = totalImpulseNs;
        GasFraction = gasFraction;
        BrakeReductionPct = brakeReductionPct;
        CompTorqueNms = compTorqueNms;
        FreeRecoilVelMps = freeRecoilVelMps;
        FreeRecoilEnergyJ = freeRecoilEnergyJ;
        BcgImpulseNs = bcgImpulseNs;
        BcgReturnNs = bcgReturnNs;
        BcgBottomTimeS = bcgBottomTimeS;
        BcgBottomDurS = bcgBottomDurS;
        BcgReturnTimeS = bcgReturnTimeS;
        BcgPitchLeverM = bcgPitchLeverM;
        RiflingRollImpulseNms = riflingRollImpulseNms;
        StockCoupling = stockCoupling;
        HandLeverage = handLeverage;
        HandLeverageYaw = handLeverageYaw > 0.0 ? handLeverageYaw : handLeverage;
        GripYawJitterMult = gripYawJitterMult;
        GripRollStabilityMult = gripRollStabilityMult;
        BcgChatterMult = bcgChatterMult;
        ButtpadDampingBonus = buttpadDampingBonus;
        StandingCantileverNm = standingCantileverNm;
        StandingOverload = standingOverload;
        RailClutterLoad = railClutterLoad;
        ComXMeters = comXMeters;
        ComYMeters = comYMeters;
        ComZMeters = comZMeters;
        TopHeavyLoad = topHeavyLoad;
        KeelStabilityBonus = keelStabilityBonus;
        AsymYawLeverM = asymYawLeverM;
        UsedMeasured3DMass = usedMeasured3DMass;
        SupportArm = supportArm.ElbowAngleDeg > 0.0 ? supportArm : SupportArmEvaluation.Neutral;
        FiringArm = firingArm.ElbowAngleDeg > 0.0 ? firingArm : FiringArmEvaluation.Neutral;
        ArmRig = armRig;
        EffectiveLopM = effectiveLopM > 0.05 ? effectiveLopM : 0.28;
        UsedMeasured3DLop = usedMeasured3DLop;
        ErgoFactor = ergoFactor;
        CheekShockFactor = cheekShockFactor;
        BlastConcussion = blastConcussion;
        EffectiveMoa = effectiveMoa;
        ActiveMuzzleType = activeMuzzleType;
        ActiveStockType = activeStockType;
        ActiveForegripStyle = activeForegripStyle;
        ActiveForegripPose = activeForegripPose;
        ActiveBufferTubeTier = activeBufferTubeTier;
        HasButtpad = hasButtpad;
        EffectiveBackpressure = effectiveBackpressure;
        EffectiveHandguardReachM = effectiveHandguardReachM;
        AppliedStockAxialDeltaM = appliedStockAxialDeltaM;
        AppliedStockVerticalDeltaM = appliedStockVerticalDeltaM;
        AmmoSanitizerTag = ammoSanitizerTag ?? string.Empty;
    }
}

public readonly struct SimOutput
{
    public readonly double HandPosZMeters;       // Positive = rearward into shoulder
    public readonly double HandPitchDeg;         // Positive = muzzle UP relative to camera
    public readonly double HandYawDeg;           // Positive = muzzle RIGHT relative to camera
    public readonly double HandRollDeg;          // Positive = roll
    public readonly double DeltaCamPitchDeg;     // Incremental camera pitch change this Step (positive = UP)
    public readonly double DeltaCamYawDeg;       // Incremental camera yaw change this Step (positive = RIGHT)
    public readonly double CheekShockDeg;        // Brief transient head kick UP (degrees)

    // Diagnostics
    public readonly double TorsoPitchDeg;
    public readonly double TorsoYawDeg;
    public readonly double ElasticPitchDeg;
    public readonly double UncompPitchDeg;
    public readonly double TotalMuzzlePitchDeg;
    public readonly double TotalMuzzleYawDeg;
    public readonly double CamPitchViewDeg;
    public readonly double CamYawViewDeg;
    public readonly double ActiveTorqueNm;

    public SimOutput(
        double handPosZMeters,
        double handPitchDeg,
        double handYawDeg,
        double handRollDeg,
        double deltaCamPitchDeg,
        double deltaCamYawDeg,
        double cheekShockDeg,
        double torsoPitchDeg,
        double torsoYawDeg,
        double elasticPitchDeg,
        double uncompPitchDeg,
        double totalMuzzlePitchDeg,
        double totalMuzzleYawDeg,
        double camPitchViewDeg,
        double camYawViewDeg,
        double activeTorqueNm)
    {
        HandPosZMeters = handPosZMeters;
        HandPitchDeg = handPitchDeg;
        HandYawDeg = handYawDeg;
        HandRollDeg = handRollDeg;
        DeltaCamPitchDeg = deltaCamPitchDeg;
        DeltaCamYawDeg = deltaCamYawDeg;
        CheekShockDeg = cheekShockDeg;
        TorsoPitchDeg = torsoPitchDeg;
        TorsoYawDeg = torsoYawDeg;
        ElasticPitchDeg = elasticPitchDeg;
        UncompPitchDeg = uncompPitchDeg;
        TotalMuzzlePitchDeg = totalMuzzlePitchDeg;
        TotalMuzzleYawDeg = totalMuzzleYawDeg;
        CamPitchViewDeg = camPitchViewDeg;
        CamYawViewDeg = camYawViewDeg;
        ActiveTorqueNm = activeTorqueNm;
    }
}
