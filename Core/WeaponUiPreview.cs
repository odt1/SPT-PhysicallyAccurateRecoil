using System;

namespace PhysicallyAccurateRecoil.Core;

public readonly struct PreviewPoint
{
    public readonly float YawDeg;
    public readonly float PitchDeg;

    public PreviewPoint(float yawDeg, float pitchDeg)
    {
        YawDeg = yawDeg;
        PitchDeg = pitchDeg;
    }
}

public enum PreviewBurstMode
{
    FullAuto10Rd,
    SemiRapid5Rd,
    SingleShot1Rd,
}

/// <summary>
/// Pure-.NET deterministic preview simulation result for Weapon Inspector bars, compact chips,
/// plain-English hover tooltips, and the Weapon Modding / Edit Preset 2D Spray Preview.
/// </summary>
public sealed class WeaponUiPreviewResult
{
    public WeaponPhysicsSnapshot Snapshot { get; }
    public WeaponArchetype Archetype { get; }
    public AmmoPhysicsInput Ammo { get; }
    public WeaponModInput Mods { get; }

    public PreviewBurstMode BurstMode { get; }
    public int BurstShots { get; }
    public double EffectiveRpm { get; }

    // Core vertical & horizontal metrics (degrees)
    public double SingleShotFlipDeg { get; }
    public double BurstClimbDeg { get; }
    public double AvgClimbPerShotDeg { get; }
    public double VerticalHeadlineDeg { get; }
    public double HorizontalBounceDeg { get; }
    public double BurstYawDriftDeg { get; }
    public double PeakKickBackMm { get; }

    // Tarkov-familiar lower-is-better scores (0..~200+) driven 100% by physics simulation
    public double VerticalScore { get; }
    public double HorizontalScore { get; }

    // Option 2 headline metrics
    public double KickEnergyJ { get; }
    public double ControlLockPct { get; }

    // 2D Spray Preview trajectory (deterministic fixed seed)
    public PreviewPoint[] ShotPoints { get; }
    public PreviewPoint[] TracePoints { get; }
    public float EndYawDeg { get; }
    public float EndPitchDeg { get; }
    public float PeakTracePitchDeg { get; }
    public float PeakTraceAbsYawDeg { get; }

    public WeaponUiPreviewResult(
        WeaponPhysicsSnapshot snapshot,
        WeaponArchetype archetype,
        AmmoPhysicsInput ammo,
        WeaponModInput mods,
        PreviewBurstMode burstMode,
        int burstShots,
        double effectiveRpm,
        double singleShotFlipDeg,
        double burstClimbDeg,
        double avgClimbPerShotDeg,
        double verticalHeadlineDeg,
        double horizontalBounceDeg,
        double burstYawDriftDeg,
        double peakKickBackMm,
        double verticalScore,
        double horizontalScore,
        double kickEnergyJ,
        double controlLockPct,
        PreviewPoint[] shotPoints,
        PreviewPoint[] tracePoints,
        float endYawDeg,
        float endPitchDeg,
        float peakTracePitchDeg,
        float peakTraceAbsYawDeg)
    {
        Snapshot = snapshot;
        Archetype = archetype;
        Ammo = ammo;
        Mods = mods;
        BurstMode = burstMode;
        BurstShots = burstShots;
        EffectiveRpm = effectiveRpm;
        SingleShotFlipDeg = singleShotFlipDeg;
        BurstClimbDeg = burstClimbDeg;
        AvgClimbPerShotDeg = avgClimbPerShotDeg;
        VerticalHeadlineDeg = verticalHeadlineDeg;
        HorizontalBounceDeg = horizontalBounceDeg;
        BurstYawDriftDeg = burstYawDriftDeg;
        PeakKickBackMm = peakKickBackMm;
        VerticalScore = verticalScore;
        HorizontalScore = horizontalScore;
        KickEnergyJ = kickEnergyJ;
        ControlLockPct = controlLockPct;
        ShotPoints = shotPoints;
        TracePoints = tracePoints;
        EndYawDeg = endYawDeg;
        EndPitchDeg = endPitchDeg;
        PeakTracePitchDeg = peakTracePitchDeg;
        PeakTraceAbsYawDeg = peakTraceAbsYawDeg;
    }

    public string BurstModeShortLabel => BurstMode switch
    {
        PreviewBurstMode.FullAuto10Rd => $"{BurstShots}rd Auto",
        PreviewBurstMode.SemiRapid5Rd => $"{BurstShots}rd Rapid Semi",
        _ => "1-Shot Impulse",
    };

    public string FormatVerticalBarValue(RecoilUiFormat format)
    {
        if (format == RecoilUiFormat.FamiliarScore)
            return Math.Round(VerticalScore).ToString("0");
        return BurstShots > 1
            ? $"{VerticalHeadlineDeg:0.00}\u00B0/rd"
            : $"{VerticalHeadlineDeg:0.00}\u00B0";
    }

    public string FormatHorizontalBarValue(RecoilUiFormat format)
    {
        if (format == RecoilUiFormat.FamiliarScore)
            return Math.Round(HorizontalScore).ToString("0");
        return $"\u00B1{HorizontalBounceDeg:0.00}\u00B0";
    }

    public float GetVerticalBarNumeric(RecoilUiFormat format)
    {
        return (float)(format == RecoilUiFormat.FamiliarScore ? VerticalScore : VerticalHeadlineDeg);
    }

    public float GetHorizontalBarNumeric(RecoilUiFormat format)
    {
        return (float)(format == RecoilUiFormat.FamiliarScore ? HorizontalScore : HorizontalBounceDeg);
    }
}

/// <summary>
/// Evaluates real simulated weapon recoil stats & 2D spray preview patterns using RecoilSimulator
/// with common random numbers (fixed seeds) so attachment comparisons are deterministic and jitter-free.
/// </summary>
public static class WeaponUiPreviewEvaluator
{
    private const int PrimarySeed = 20260401;
    private const int SecondarySeed = 20260402;
    private const double StepChunkDt = 1.0 / 120.0; // Exact 2x RecoilSimulator.SubstepDt (240 Hz)

    // Calibrated linear weights mapping real physics degrees onto EFT's familiar recoil scale
    // (meta 5.56 ~25-35V / 60-80H, stock 5.56 ~50-60V / 100-120H, 7.62x51 / 12ga ~110-200V).
    private const double VertScoreClimbWeight = 165.0;
    private const double VertScoreFlipWeight = 32.0;
    private const double HorizScoreWeight = 210.0;

    public static WeaponUiPreviewResult Evaluate(
        WeaponArchetype archetype,
        AmmoPhysicsInput ammo,
        WeaponModInput mods,
        AdvancedMultipliers? multipliers = null,
        PhysicsOperatorState? operatorTemplate = null,
        GameAssistConfig? assistTemplate = null,
        bool hasAutoOrBurst = true)
    {
        WeaponArchetype arch = archetype ?? new WeaponArchetype();
        AmmoPhysicsInput am = ammo ?? new AmmoPhysicsInput();
        WeaponModInput md = mods ?? new WeaponModInput();
        AdvancedMultipliers mult = CloneMultipliers(multipliers);
        PhysicsOperatorState op = CloneNeutralStandingOperator(operatorTemplate);
        GameAssistConfig assists = CloneAssists(assistTemplate);

        PreviewBurstMode mode;
        int shots;
        double rpm;

        if (arch.Action == ActionType.BoltAction || arch.Rpm <= 105.0)
        {
            mode = PreviewBurstMode.SingleShot1Rd;
            shots = 1;
            rpm = Math.Max(30.0, arch.Rpm);
        }
        else if (hasAutoOrBurst)
        {
            mode = PreviewBurstMode.FullAuto10Rd;
            shots = 10;
            rpm = SafeMath.FiniteClamp(arch.Rpm, 120.0, 1800.0, 650.0);
        }
        else
        {
            mode = PreviewBurstMode.SemiRapid5Rd;
            shots = 5;
            double cap = am.IsShotgunCaliber() ? 200.0 : 320.0;
            rpm = SafeMath.FiniteClamp(arch.Rpm, 120.0, cap, 260.0);
        }

        BurstEval primary = RunDeterministicBurst(arch, am, md, mult, op, assists, shots, rpm, PrimarySeed, recordTrace: true);
        BurstEval secondary = RunDeterministicBurst(arch, am, md, mult, op, assists, shots, rpm, SecondarySeed, recordTrace: false);
        BurstEval tertiary = RunDeterministicBurst(arch, am, md, mult, op, assists, shots, rpm, PrimarySeed + 2, recordTrace: false);
        BurstEval quaternary = RunDeterministicBurst(arch, am, md, mult, op, assists, shots, rpm, PrimarySeed + 3, recordTrace: false);

        WeaponPhysicsSnapshot snap = primary.Snapshot;

        double avgClimb = shots > 1 ? primary.BurstClimbDeg / shots : primary.BurstClimbDeg;
        double singleFlip = 0.25 * (primary.SingleShotFlipDeg + secondary.SingleShotFlipDeg + tertiary.SingleShotFlipDeg + quaternary.SingleShotFlipDeg);
        double avgClimbSmooth = 0.25 * (avgClimb
            + (shots > 1 ? secondary.BurstClimbDeg / shots : secondary.BurstClimbDeg)
            + (shots > 1 ? tertiary.BurstClimbDeg / shots : tertiary.BurstClimbDeg)
            + (shots > 1 ? quaternary.BurstClimbDeg / shots : quaternary.BurstClimbDeg));
        double vertHeadline = shots > 1 ? avgClimbSmooth : singleFlip;

        double avgPeakYaw = 0.25 * (primary.PeakAbsYawDeg + secondary.PeakAbsYawDeg + tertiary.PeakAbsYawDeg + quaternary.PeakAbsYawDeg);
        double avgYawSpan = 0.25 * (primary.YawSpanDeg + secondary.YawSpanDeg + tertiary.YawSpanDeg + quaternary.YawSpanDeg);
        double horizBounce = Math.Max(0.02, 0.55 * avgPeakYaw + 0.45 * (avgYawSpan * 0.5));

        double vertScore = Math.Max(1.0, VertScoreClimbWeight * avgClimbSmooth + VertScoreFlipWeight * singleFlip);
        double horizScore = Math.Max(1.0, HorizScoreWeight * horizBounce);

        double controlLockPct = ComputeControlLockPct(snap, arch);

        return new WeaponUiPreviewResult(
            snapshot: snap,
            archetype: arch,
            ammo: am,
            mods: md,
            burstMode: mode,
            burstShots: shots,
            effectiveRpm: rpm,
            singleShotFlipDeg: singleFlip,
            burstClimbDeg: primary.BurstClimbDeg,
            avgClimbPerShotDeg: avgClimbSmooth,
            verticalHeadlineDeg: vertHeadline,
            horizontalBounceDeg: horizBounce,
            burstYawDriftDeg: primary.EndYawDeg,
            peakKickBackMm: primary.PeakKickBackMm,
            verticalScore: vertScore,
            horizontalScore: horizScore,
            kickEnergyJ: snap.FreeRecoilEnergyJ,
            controlLockPct: controlLockPct,
            shotPoints: primary.ShotPoints!,
            tracePoints: primary.TracePoints!,
            endYawDeg: (float)primary.EndYawDeg,
            endPitchDeg: (float)primary.EndPitchDeg,
            peakTracePitchDeg: (float)primary.PeakTracePitchDeg,
            peakTraceAbsYawDeg: (float)primary.PeakTraceAbsYawDeg);
    }

    public static double ComputeControlLockPct(in WeaponPhysicsSnapshot snap, WeaponArchetype arch)
    {
        double stockTerm = SafeMath.Clamp(snap.StockCoupling, 0.0, 1.0);
        double boreTerm = SafeMath.Clamp(1.0 - (snap.BoreOffsetM - 0.015) / 0.065, 0.0, 1.0);
        double avgHandLev = 0.5 * (snap.HandLeverage + snap.HandLeverageYaw);
        double gripTerm = SafeMath.Clamp((avgHandLev * snap.ErgoFactor - 0.70) / 0.72, 0.0, 1.0);

        double raw = arch.IsPistol && snap.ActiveStockType == StockType.FoldedOrNone
            ? (0.18 + 0.27 * boreTerm + 0.35 * gripTerm) // Two-hand pistol lock (distinct from shouldered rifle)
            : (0.50 * stockTerm + 0.20 * boreTerm + 0.30 * gripTerm);

        return SafeMath.Clamp(raw * 100.0, 5.0, 100.0);
    }

    public static string FormatActionShort(ActionType action) => action switch
    {
        ActionType.DirectImpingement => "DI",
        ActionType.ShortStrokePiston => "SS Piston",
        ActionType.LongStrokePiston => "LS Piston",
        ActionType.BalancedAction => "Balanced",
        ActionType.StraightBlowback => "Blowback",
        ActionType.DelayedBlowback => "Delayed",
        ActionType.RedirectedBolt => "Vector",
        ActionType.BoltAction => "Bolt",
        ActionType.PistolTiltBarrel => "Tilt-Bbl",
        _ => action.ToString(),
    };

    public static string FormatActionFull(ActionType action) => action switch
    {
        ActionType.DirectImpingement => "Direct Impingement (DI)",
        ActionType.ShortStrokePiston => "Short-Stroke Gas Piston",
        ActionType.LongStrokePiston => "Long-Stroke Gas Piston",
        ActionType.BalancedAction => "Balanced Counter-Recoil",
        ActionType.StraightBlowback => "Straight Blowback",
        ActionType.DelayedBlowback => "Delayed Blowback",
        ActionType.RedirectedBolt => "Redirected Bolt (Vector)",
        ActionType.BoltAction => "Manual / Bolt Action",
        ActionType.PistolTiltBarrel => "Tilting-Barrel Short Recoil",
        _ => action.ToString(),
    };

    public static string FormatStockShort(StockType stock) => stock switch
    {
        StockType.Inline => "Inline",
        StockType.DropComb => "Drop",
        StockType.WireOrFolding => "Wire",
        StockType.FoldedOrNone => "No Stock",
        _ => stock.ToString(),
    };

    public static string FormatMuzzleChipValue(in WeaponPhysicsSnapshot snap)
    {
        switch (snap.ActiveMuzzleType)
        {
            case MuzzleType.MuzzleBrake:
                return snap.BrakeReductionPct >= 1.0
                    ? $"Brake -{snap.BrakeReductionPct:0}%"
                    : "Brake";
            case MuzzleType.Compensator:
                return snap.CompTorqueNms > 0.005
                    ? "Comp +Down"
                    : "Comp";
            case MuzzleType.FlowSuppressor:
                return "Flow Can";
            case MuzzleType.Suppressor:
                return snap.EffectiveBackpressure >= 0.22
                    ? "Can +BP"
                    : "Suppressor";
            case MuzzleType.BlastDiffuser:
                return "Shroud";
            case MuzzleType.FlashHider:
                return "Flash Hider";
            default:
                return "Bare";
        }
    }

    private struct BurstEval
    {
        public WeaponPhysicsSnapshot Snapshot;
        public double SingleShotFlipDeg;
        public double BurstClimbDeg;
        public double PeakAbsYawDeg;
        public double YawSpanDeg;
        public double PeakKickBackMm;
        public double EndYawDeg;
        public double EndPitchDeg;
        public double PeakTracePitchDeg;
        public double PeakTraceAbsYawDeg;
        public PreviewPoint[]? ShotPoints;
        public PreviewPoint[]? TracePoints;
    }

    private static BurstEval RunDeterministicBurst(
        WeaponArchetype arch,
        AmmoPhysicsInput ammo,
        WeaponModInput mods,
        AdvancedMultipliers mult,
        PhysicsOperatorState op,
        GameAssistConfig assists,
        int shots,
        double rpm,
        int seed,
        bool recordTrace)
    {
        var sim = new RecoilSimulator(arch, ammo, mods, op, assists, mult, seed, strictSandboxParity: false);
        double intervalS = 60.0 / Math.Max(30.0, rpm);
        double postBurstSettleS = shots == 1 ? 0.28 : 0.14;
        double totalDurationS = (shots - 1) * intervalS + postBurstSettleS;

        PreviewPoint[]? shotPts = recordTrace ? new PreviewPoint[shots] : null;
        int maxTraceSamples = recordTrace ? Math.Min(96, (int)(totalDurationS / StepChunkDt) + shots + 4) : 0;
        PreviewPoint[]? traceBuf = recordTrace ? new PreviewPoint[maxTraceSamples] : null;
        int traceCount = 0;

        double singleShotFlip = 0.0;
        double peakAbsYaw = 0.0;
        double minYaw = 0.0;
        double maxYaw = 0.0;
        double peakKickMm = 0.0;
        double peakTracePitch = 0.0;
        double peakTraceAbsYaw = 0.0;

        if (recordTrace && traceBuf != null)
        {
            traceBuf[traceCount++] = new PreviewPoint(0f, 0f);
        }

        double nextShotTime = 0.0;
        int fired = 0;
        double elapsed = 0.0;
        double burstActiveEndS = (shots - 1) * intervalS + (shots > 1 ? 0.04 : 0.01);
        double peakTorsoPitch = 0.0;
        int traceStride = recordTrace ? Math.Max(1, (int)Math.Ceiling((totalDurationS / StepChunkDt) / 72.0)) : 1;
        int stepIdx = 0;

        SimOutput lastOut = default;

        while (elapsed <= totalDurationS + 1e-6)
        {
            if (fired < shots && elapsed + 1e-6 >= nextShotTime)
            {
                double shotYaw = sim.TotalMuzzleYawRad * SafeMath.RadToDeg;
                double shotPitch = sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
                if (shotPts != null)
                {
                    shotPts[fired] = new PreviewPoint((float)shotYaw, (float)shotPitch);
                }
                if (shotPitch > peakTracePitch) peakTracePitch = shotPitch;
                if (Math.Abs(shotYaw) > peakTraceAbsYaw) peakTraceAbsYaw = Math.Abs(shotYaw);

                sim.FireShot();
                fired++;
                nextShotTime += intervalS;
            }

            bool triggerHeld = elapsed <= burstActiveEndS;
            lastOut = sim.Step(StepChunkDt, triggerHeld);
            elapsed += StepChunkDt;
            stepIdx++;

            double muzPitch = lastOut.TotalMuzzlePitchDeg;
            double muzYaw = lastOut.TotalMuzzleYawDeg;
            double absYaw = Math.Abs(muzYaw);

            if (lastOut.TorsoPitchDeg > peakTorsoPitch)
                peakTorsoPitch = lastOut.TorsoPitchDeg;
            if (fired == 1 && lastOut.TotalMuzzlePitchDeg > singleShotFlip)
                singleShotFlip = lastOut.TotalMuzzlePitchDeg;
            if (absYaw > peakAbsYaw)
                peakAbsYaw = absYaw;
            if (muzYaw < minYaw) minYaw = muzYaw;
            if (muzYaw > maxYaw) maxYaw = muzYaw;

            double kickMm = Math.Max(0.0, lastOut.HandPosZMeters * 1000.0);
            if (kickMm > peakKickMm) peakKickMm = kickMm;

            if (muzPitch > peakTracePitch) peakTracePitch = muzPitch;
            if (absYaw > peakTraceAbsYaw) peakTraceAbsYaw = absYaw;

            if (recordTrace && traceBuf != null && (stepIdx % traceStride == 0) && traceCount < traceBuf.Length - 1)
            {
                traceBuf[traceCount++] = new PreviewPoint((float)muzYaw, (float)muzPitch);
            }
        }

        double endYaw = lastOut.TotalMuzzleYawDeg;
        double endPitch = lastOut.TotalMuzzlePitchDeg;
        double burstClimb = Math.Max(0.0, peakTorsoPitch);
        // For single-shot weapons where torso climb is minimal vs crisp elastic flip, keep a clean positive floor.
        if (shots == 1 && burstClimb < 0.05 && singleShotFlip > 0.05)
        {
            burstClimb = Math.Max(burstClimb, singleShotFlip * 0.25);
        }

        PreviewPoint[]? finalTrace = null;
        if (recordTrace && traceBuf != null)
        {
            if (traceCount < traceBuf.Length)
                traceBuf[traceCount++] = new PreviewPoint((float)endYaw, (float)endPitch);
            finalTrace = new PreviewPoint[traceCount];
            Array.Copy(traceBuf, finalTrace, traceCount);
        }

        return new BurstEval
        {
            Snapshot = sim.Snapshot,
            SingleShotFlipDeg = singleShotFlip,
            BurstClimbDeg = burstClimb,
            PeakAbsYawDeg = peakAbsYaw,
            YawSpanDeg = Math.Max(0.0, maxYaw - minYaw),
            PeakKickBackMm = peakKickMm,
            EndYawDeg = endYaw,
            EndPitchDeg = endPitch,
            PeakTracePitchDeg = peakTracePitch,
            PeakTraceAbsYawDeg = peakTraceAbsYaw,
            ShotPoints = shotPts,
            TracePoints = finalTrace,
        };
    }

    private static PhysicsOperatorState CloneNeutralStandingOperator(PhysicsOperatorState? src)
    {
        if (src == null)
            return new PhysicsOperatorState();

        return new PhysicsOperatorState
        {
            Stance = Stance.Standing,
            Ads = true,
            MoveSpeedFactor = 0.0,
            IsAirborne = false,
            IsBlindfiring = false,
            EnableRecoilControl = src.EnableRecoilControl,
            RecoilControlLevel = src.RecoilControlLevel,
            EnableWeaponSkill = src.EnableWeaponSkill,
            WeaponSkillLevel = src.WeaponSkillLevel,
            Stamina = 1.0,
            ArmInjured = false,
            TorsoCompliance = src.TorsoCompliance,
            LeftStance = src.LeftStance,
        };
    }

    private static GameAssistConfig CloneAssists(GameAssistConfig? src)
    {
        if (src == null)
            return new GameAssistConfig();

        return new GameAssistConfig
        {
            AutoRecovery = src.AutoRecovery,
            InBurstAutoComp = src.InBurstAutoComp,
            CameraClimbScale = src.CameraClimbScale,
            CompensationAware = src.CompensationAware,
        };
    }

    private static AdvancedMultipliers CloneMultipliers(AdvancedMultipliers? src)
    {
        if (src == null)
            return new AdvancedMultipliers();

        return new AdvancedMultipliers
        {
            GlobalRecoilScale = src.GlobalRecoilScale,
            VerticalClimbScale = src.VerticalClimbScale,
            HorizontalYawScale = src.HorizontalYawScale,
            KickBackZScale = src.KickBackZScale,
            BcgImpulseScale = src.BcgImpulseScale,
            CheekShockScale = src.CheekShockScale,
            MuzzleBrakeScale = src.MuzzleBrakeScale,
            CompensatorScale = src.CompensatorScale,
            SuppressorBackpressureScale = src.SuppressorBackpressureScale,
            StockCouplingScale = src.StockCouplingScale,
            ForegripLeverageScale = src.ForegripLeverageScale,
            GripPoseInfluence = src.GripPoseInfluence,
            PistolGripScale = src.PistolGripScale,
            HandguardInfluenceScale = src.HandguardInfluenceScale,
            UpperReceiverScale = src.UpperReceiverScale,
            ButtpadCushionScale = src.ButtpadCushionScale,
            BufferTubeScale = src.BufferTubeScale,
            WeaponCustomizerInfluence = src.WeaponCustomizerInfluence,
            PartParityScale = src.PartParityScale,
            VisualKickBackGain = src.VisualKickBackGain,
            PropellantGasScale = src.PropellantGasScale,
            HorizontalJitterScale = src.HorizontalJitterScale,
            ShoulderDriftScale = src.ShoulderDriftScale,
            BcgChatterScale = src.BcgChatterScale,
            InertiaClimbResist = src.InertiaClimbResist,
            StandingBalanceScale = src.StandingBalanceScale,
            StanceBonusScale = src.StanceBonusScale,
            HipfirePenaltyScale = src.HipfirePenaltyScale,
            MovementPenaltyScale = src.MovementPenaltyScale,
            ErgoInfluenceHalfSpan = src.ErgoInfluenceHalfSpan,
            MuzzleBrakeMaxGasCut = src.MuzzleBrakeMaxGasCut,
            CompensatorMaxPortFrac = src.CompensatorMaxPortFrac,
            SuppressorMaxGasCut = src.SuppressorMaxGasCut,
            StockBaseQuality = src.StockBaseQuality,
            StockBoreTrimGain = src.StockBoreTrimGain,
            ForegripRecoilGain = src.ForegripRecoilGain,
            ReachInfluenceHalfSpan = src.ReachInfluenceHalfSpan,
            GasBlockMaxBcgCut = src.GasBlockMaxBcgCut,
            TorsoPitchYieldRate = src.TorsoPitchYieldRate,
            TorsoYawYieldRate = src.TorsoYawYieldRate,
            UnanchoredYawPenalty = src.UnanchoredYawPenalty,
            RapidFireGripShift = src.RapidFireGripShift,
            PistolForearmInertia = src.PistolForearmInertia,
            WcMaxStockAxialCm = src.WcMaxStockAxialCm,
            WcMaxStockVerticalMm = src.WcMaxStockVerticalMm,
        };
    }
}
