using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Layers 2-4: Zero-allocation, FPS-invariant (240 Hz) velocity-space Burgers biomechanical
/// recoil engine + strictly uncoupled gameplay/camera assists.
/// </summary>
public sealed class RecoilSimulator
{
    public const double SubstepDt = 1.0 / 240.0;
    public const double DefaultPistolForearmInertia = 0.036;
    public const double DefaultVisualKickBackGain = 1.5;
    private const int MaxPulses = 64;
    private const double BurstResetWindowS = 0.28;
    // Anatomical torso postural rotational viscosity (N*m*s/rad) in exact Lyapunov-passive Maxwell-Bingham
    // viscoelasticity:
    //   I_p * ddtheta_g = tau_recoil - tau_spring(phi) - c_P(dtheta_g) * dtheta_g - tau_active
    //   dtheta_t = f_bingham(tau_spring(phi)) / eta_eff,   dphi = dtheta_g - dtheta_t
    // Exact energy dissipation identity: dE/dt = -c_P * dtheta_g^2 - tau_spring * dtheta_t <= 0 ALWAYS!
    private const double BaseTorsoPitchViscosityNms = 2.15;
    private const double BaseTorsoYawViscosityNms = 5.4;
    private const double UnanchoredYawPenalty = 1.15;
    private const double RapidFireGripShift = 0.95;

    private struct TimedPulse
    {
        public double TStart;
        public double Duration;
        public double FzNs;
        public double TauPitchNms;
        public double TauYawNms;
        public double TauRollNms;
        public int Stage;
    }

    private readonly TimedPulse[] _pulses = new TimedPulse[MaxPulses];
    private int _pulseCount;

    private readonly Random _rng;
    private bool _hasSpareGauss;
    private double _spareGauss;

    public WeaponArchetype Archetype { get; private set; }
    public AmmoPhysicsInput Ammo { get; private set; }
    public WeaponModInput Mods { get; private set; }
    public PhysicsOperatorState Operator { get; }
    public GameAssistConfig Assists { get; }
    public AdvancedMultipliers Multipliers { get; }
    public WeaponPhysicsSnapshot Snapshot { get; private set; }

    public double SimTime { get; private set; }
    private double _accumDt;
    public int ShotCount { get; private set; }

    // Part A: True Physics elastic weapon-on-arms state (SI: m, rad, rad/s)
    private double _z;
    private double _vz;
    private double _pitch;       // Relative elastic pitch deflection (gun - torso)
    private double _vpitch;      // World-frame pitch angular velocity of gun
    private double _yaw;         // Relative elastic yaw deflection (gun - torso)
    private double _vyaw;        // World-frame yaw angular velocity of gun
    private double _roll;
    private double _vroll;

    // Part A: True Physics transient cheek-weld / blast head shock & visual shoulder-shove sight hop
    private double _shock;
    private double _vshock;
    private double _sightHop;
    private double _vsightHop;

    // Part A: True Physics viscoplastic torso yield (rad) + sandbox manual aim offset (rad)
    private double _torsoPitch;
    private double _torsoYaw;
    private double _aimPitch;
    private double _aimYaw;

    // Part B: Uncompensated climb eligible for assists (rad)
    private double _uncompPitch;
    private double _uncompYaw;

    // Clamped neuromuscular readiness state
    private double _firingActiveTime;
    private double _physBraceTime;
    private double _timeSinceLastShot = 999.0;
    private int _burstShotCount;
    private double _activePitchEffort;
    private double _activeYawEffort;
    private double _sustainedShoulderN;

    // Last diagnostics (zero-allocation per-step / per-filter telemetry for Debug HUD Visualizer)
    public double LastForceZ { get; private set; }
    public double LastShoulderForceN { get; private set; }
    public double LastStage1N { get; private set; }
    public double LastStage2N { get; private set; }
    public double LastStage3N { get; private set; }
    public double LastStepPhysYieldPitchDeg { get; private set; }
    public double LastStepPhysYieldYawDeg { get; private set; }
    public double LastStepAutoCompPitchDeg { get; private set; }
    public double LastStepAutoCompYawDeg { get; private set; }
    public double LastStepAutoRecPitchDeg { get; private set; }
    public double LastStepAutoRecYawDeg { get; private set; }
    public double LastMouseUnwoundPitchDeg { get; private set; }
    public double LastMouseUnwoundYawDeg { get; private set; }
    public double LastActiveGain { get; private set; }

    public RecoilSimulator(
        WeaponArchetype? archetype = null,
        AmmoPhysicsInput? ammo = null,
        WeaponModInput? mods = null,
        PhysicsOperatorState? op = null,
        GameAssistConfig? assists = null,
        AdvancedMultipliers? multipliers = null,
        int seed = 42)
    {
        Archetype = archetype ?? new WeaponArchetype();
        Ammo = ammo ?? new AmmoPhysicsInput();
        Mods = mods ?? new WeaponModInput();
        Operator = op ?? new PhysicsOperatorState();
        Assists = assists ?? new GameAssistConfig();
        Multipliers = multipliers ?? new AdvancedMultipliers();
        _rng = new Random(seed);
        Snapshot = PhysicsSynthesizer.Synthesize(Archetype, Ammo, Mods, Multipliers);
        Reset();
    }

    public double CamPitchViewRad => _aimPitch + _torsoPitch * SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0);
    public double CamYawViewRad => _aimYaw + _torsoYaw * SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0);
    public double HandPitchViewRad => _pitch + _sightHop + _torsoPitch * (1.0 - SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0));
    public double HandYawViewRad => _yaw + _torsoYaw * (1.0 - SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0));
    public double TotalMuzzlePitchRad => _aimPitch + _torsoPitch + _pitch;
    public double TotalMuzzleYawRad => _aimYaw + _torsoYaw + _yaw;
    public double TorsoPitchRad => _torsoPitch;
    public double TorsoYawRad => _torsoYaw;
    public double ElasticPitchRad => _pitch;
    public double ElasticYawRad => _yaw;
    public double UncompPitchRad => _uncompPitch;
    public double UncompYawRad => _uncompYaw;
    public double FiringActiveTime => _firingActiveTime;
    public int ActivePulseCount => _pulseCount;

    public void SetWeapon(WeaponArchetype archetype, AmmoPhysicsInput ammo, WeaponModInput mods, bool resetState = true)
    {
        Archetype = archetype ?? new WeaponArchetype();
        Ammo = ammo ?? new AmmoPhysicsInput();
        Mods = mods ?? new WeaponModInput();
        RecomputeSnapshot();
        if (resetState)
            Reset();
    }

    public void UpdateAmmoAndWeight(AmmoPhysicsInput? ammo, double liveTotalWeightKg, double liveErgonomics, double liveAmmoMassKg = -1.0)
    {
        if (ammo != null)
            Ammo = ammo;
        if (Mods.UseDirectLiveTotals && SafeMath.IsFinite(liveTotalWeightKg) && liveTotalWeightKg > 0.25)
        {
            double prevWeight = Mods.TotalWeaponWeightKg;
            Mods.TotalWeaponWeightKg = liveTotalWeightKg;
            if (liveAmmoMassKg >= 0.0 && SafeMath.IsFinite(liveAmmoMassKg))
            {
                Mods.AmmoMassKg = SafeMath.Clamp(liveAmmoMassKg, 0.0, 5.0);
            }
            else if (liveTotalWeightKg < prevWeight)
            {
                Mods.AmmoMassKg = Math.Max(0.0, Mods.AmmoMassKg - (prevWeight - liveTotalWeightKg));
            }
        }
        else if (liveAmmoMassKg >= 0.0 && SafeMath.IsFinite(liveAmmoMassKg))
        {
            Mods.AmmoMassKg = SafeMath.Clamp(liveAmmoMassKg, 0.0, 5.0);
        }
        if (SafeMath.IsFinite(liveErgonomics))
            Mods.TotalErgonomics = SafeMath.Clamp(liveErgonomics, 0.0, 100.0);
        RecomputeSnapshot();
    }

    /// <summary>
    /// Removes pitch/yaw climb that EFT's MovementContext.Rotation limits (prone, mounted, vertical pitch cap)
    /// clipped away so phantom climb never causes downward camera dives or eats pull-down input.
    /// </summary>
    public void ClipAppliedCameraDelta(double clippedPitchUpDeg, double clippedYawRightDeg)
    {
        double camScale = SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0);
        if (camScale <= 0.05)
            return;
        double invCamScale = 1.0 / camScale;

        if (SafeMath.IsFinite(clippedPitchUpDeg) && Math.Abs(clippedPitchUpDeg) > 1e-6)
        {
            double rad = clippedPitchUpDeg * SafeMath.DegToRad * invCamScale;
            _torsoPitch = AdjustTowardZero(_torsoPitch, rad);
            _uncompPitch = AdjustTowardZero(_uncompPitch, rad);
        }
        if (SafeMath.IsFinite(clippedYawRightDeg) && Math.Abs(clippedYawRightDeg) > 1e-6)
        {
            double rad = clippedYawRightDeg * SafeMath.DegToRad * invCamScale;
            _torsoYaw = AdjustTowardZero(_torsoYaw, rad);
            _uncompYaw = AdjustTowardZero(_uncompYaw, rad);
        }
    }

    private static double AdjustTowardZero(double state, double clippedDelta)
    {
        if (clippedDelta > 0.0 && state > 0.0)
            return Math.Max(0.0, state - clippedDelta);
        if (clippedDelta < 0.0 && state < 0.0)
            return Math.Min(0.0, state - clippedDelta);
        return state;
    }

    public void RecomputeSnapshot()
    {
        Snapshot = PhysicsSynthesizer.Synthesize(Archetype, Ammo, Mods, Multipliers);
    }

    public void Reset()
    {
        SimTime = 0.0;
        _accumDt = 0.0;
        _pulseCount = 0;
        ShotCount = 0;

        _z = 0.0; _vz = 0.0;
        _pitch = 0.0; _vpitch = 0.0;
        _yaw = 0.0; _vyaw = 0.0;
        _roll = 0.0; _vroll = 0.0;
        _shock = 0.0; _vshock = 0.0;
        _sightHop = 0.0; _vsightHop = 0.0;

        _torsoPitch = 0.0; _torsoYaw = 0.0;
        _aimPitch = 0.0; _aimYaw = 0.0;
        _uncompPitch = 0.0; _uncompYaw = 0.0;

        _firingActiveTime = 0.0;
        _physBraceTime = 0.0;
        _timeSinceLastShot = 999.0;
        _burstShotCount = 0;
        _activePitchEffort = 0.0;
        _activeYawEffort = 0.0;
        _sustainedShoulderN = 0.0;
        LastForceZ = 0.0;
        LastShoulderForceN = 0.0;
        LastStage1N = 0.0;
        LastStage2N = 0.0;
        LastStage3N = 0.0;
        LastStepPhysYieldPitchDeg = 0.0;
        LastStepPhysYieldYawDeg = 0.0;
        LastStepAutoCompPitchDeg = 0.0;
        LastStepAutoCompYawDeg = 0.0;
        LastStepAutoRecPitchDeg = 0.0;
        LastStepAutoRecYawDeg = 0.0;
        LastMouseUnwoundPitchDeg = 0.0;
        LastMouseUnwoundYawDeg = 0.0;
        LastActiveGain = 0.0;

        RecomputeSnapshot();
    }

    /// <summary>
    /// Resets transient recoil impulses/oscillations when switching weapons or ending raid,
    /// without touching the player's camera angle.
    /// </summary>
    public void ClearTransientState()
    {
        _pulseCount = 0;
        _z = 0.0; _vz = 0.0;
        _pitch = 0.0; _vpitch = 0.0;
        _yaw = 0.0; _vyaw = 0.0;
        _roll = 0.0; _vroll = 0.0;
        _shock = 0.0; _vshock = 0.0;
        _sightHop = 0.0; _vsightHop = 0.0;
        _torsoPitch = 0.0; _torsoYaw = 0.0;
        _uncompPitch = 0.0; _uncompYaw = 0.0;
        _firingActiveTime = 0.0;
        _physBraceTime = 0.0;
        _timeSinceLastShot = 999.0;
        _burstShotCount = 0;
        _activePitchEffort = 0.0;
        _activeYawEffort = 0.0;
        _sustainedShoulderN = 0.0;
        LastForceZ = 0.0;
        LastShoulderForceN = 0.0;
        LastStepPhysYieldPitchDeg = 0.0;
        LastStepPhysYieldYawDeg = 0.0;
        LastStepAutoCompPitchDeg = 0.0;
        LastStepAutoCompYawDeg = 0.0;
        LastStepAutoRecPitchDeg = 0.0;
        LastStepAutoRecYawDeg = 0.0;
        LastMouseUnwoundPitchDeg = 0.0;
        LastMouseUnwoundYawDeg = 0.0;
        LastActiveGain = 0.0;
    }

    public bool IsIdle()
    {
        return _pulseCount == 0
            && Math.Abs(_z) < 1e-5 && Math.Abs(_vz) < 1e-4
            && Math.Abs(_pitch) < 1e-5 && Math.Abs(_vpitch) < 1e-4
            && Math.Abs(_yaw) < 1e-5 && Math.Abs(_vyaw) < 1e-4
            && Math.Abs(_roll) < 1e-5 && Math.Abs(_vroll) < 1e-4
            && Math.Abs(_shock) < 1e-5 && Math.Abs(_vshock) < 1e-4
            && Math.Abs(_sightHop) < 1e-5 && Math.Abs(_vsightHop) < 1e-4
            && Math.Abs(_torsoPitch) < 1e-5 && Math.Abs(_torsoYaw) < 1e-5
            && Math.Abs(_uncompPitch) < 1e-5 && Math.Abs(_uncompYaw) < 1e-5;
    }

    private double NextGaussian()
    {
        if (_hasSpareGauss)
        {
            _hasSpareGauss = false;
            return _spareGauss;
        }

        double u1 = Math.Max(1e-12, _rng.NextDouble());
        double u2 = _rng.NextDouble();
        double r = Math.Sqrt(-2.0 * Math.Log(u1));
        double theta = 2.0 * Math.PI * u2;
        _spareGauss = r * Math.Sin(theta);
        _hasSpareGauss = true;
        return r * Math.Cos(theta);
    }

    public void GetStanceFactors(out double mM, out double kM, out double cM, out double yM)
    {
        // Biomechanical stance factors: cM is a pure damping-ratio multiplier (since
        // 2*zeta*sqrt(k*m) ALREADY scales damping with sqrt(kM*mM)), keeping Prone/Mounted/Bipod
        // crisp and critically damped instead of sluggishly overdamped.
        double stanceScale = SafeMath.FiniteClamp(Multipliers.StanceBonusScale, 0.0, 2.0, 1.0);
        double hipScale = SafeMath.FiniteClamp(Multipliers.HipfirePenaltyScale, 0.0, 2.0, 1.0);
        double moveScale = SafeMath.FiniteClamp(Multipliers.MovementPenaltyScale, 0.0, 2.0, 1.0);

        StanceProfile prof = StanceProfile.Get(Operator.Stance);
        mM = prof.MassMult;
        kM = prof.StiffMult;
        cM = prof.DampMult;
        yM = prof.YieldMult;

        if (Math.Abs(stanceScale - 1.0) > 1e-4 && Operator.Stance != Stance.Standing)
        {
            mM = SafeMath.Clamp(1.0 + (mM - 1.0) * stanceScale, 0.60, 5.0);
            kM = SafeMath.Clamp(1.0 + (kM - 1.0) * stanceScale, 0.60, 5.0);
            cM = SafeMath.Clamp(1.0 + (cM - 1.0) * stanceScale, 0.60, 1.8);
            yM = SafeMath.Clamp(Math.Pow(Math.Max(0.05, yM), stanceScale), 0.04, 1.6);
        }

        // Combine everyday standing posture penalties (Hip-fire, Movement, Low Stamina) harmonically
        // instead of raw triple products so individual penalties remain crisp (~0.75-0.78x) while stacked
        // moving hipfire at mid/low stamina never collapses kM to 0.30-0.45x and explodes recoil 3.2x.
        double postM = 0.0;
        double postK = 0.0;
        double postC = 0.0;
        double postY = 0.0;

        if (!Operator.Ads)
        {
            postM += SafeMath.Clamp(0.35 * hipScale, 0.0, 1.0);
            postK += SafeMath.Clamp(0.32 * hipScale, 0.0, 1.0);
            postC += SafeMath.Clamp(0.11 * hipScale, 0.0, 0.40);
            postY += SafeMath.Clamp(0.22 * hipScale, 0.0, 0.65);
        }
        double moveFactor = SafeMath.FiniteClamp(Operator.MoveSpeedFactor, 0.0, 1.0, 0.0);
        if (moveFactor > 0.01)
        {
            double mv = moveFactor * moveScale;
            double fwdNorm = SafeMath.FiniteClamp(Operator.MoveForwardFactor, -1.0, 1.0, 0.0);
            double fwdMag = Math.Max(0.0, fwdNorm);
            double backMag = Math.Max(0.0, -fwdNorm);

            double backAdd = 0.12 * backMag * moveScale;
            postM += SafeMath.Clamp(0.20 * mv + backAdd, 0.0, 0.90);
            postK += SafeMath.Clamp(0.28 * mv + backAdd, 0.0, 1.00);
            postC += SafeMath.Clamp(0.11 * mv, 0.0, 0.38);
            double mvYield = (1.0 + 0.28 * mv) * (1.0 + (0.26 * backMag - 0.12 * fwdMag) * moveScale) - 1.0;
            postY += SafeMath.Clamp(mvYield, 0.0, 0.95);
        }
        double st = SafeMath.FiniteClamp(Operator.Stamina, 0.0, 1.0, 1.0);
        double fatigue = 1.0 - st;
        if (fatigue > 1e-4)
        {
            postK += 0.45 * fatigue;
            postC += 0.18 * fatigue;
            postY += 0.28 * fatigue;
        }

        if (postM > 0.0) mM *= SafeMath.Clamp(1.0 / (1.0 + postM), 0.45, 1.0);
        if (postK > 0.0) kM *= SafeMath.Clamp(1.0 / (1.0 + postK), 0.42, 1.0);
        if (postC > 0.0) cM *= SafeMath.Clamp(1.0 / (1.0 + postC), 0.68, 1.0);
        if (postY > 0.0) yM *= SafeMath.Clamp(1.0 + postY / (1.0 + 0.34 * postY), 1.0, 1.90);

        if (Operator.IsAirborne)
        {
            mM *= SafeMath.Clamp(1.0 - 0.36 * Math.Max(0.5, moveScale), 0.40, 1.0);
            kM *= SafeMath.Clamp(1.0 - 0.40 * Math.Max(0.5, moveScale), 0.38, 1.0);
            cM *= SafeMath.Clamp(1.0 - 0.18 * Math.Max(0.5, moveScale), 0.65, 1.0);
            yM *= SafeMath.Clamp(1.0 + 0.45 * Math.Max(0.5, moveScale), 1.0, 2.00);
        }
        if (Operator.IsBlindfiring)
        {
            mM *= 0.58;
            kM *= 0.52;
            cM *= 0.78;
            yM *= 1.42;
        }
        if (Operator.ArmInjured)
        {
            kM *= 0.64; cM *= 0.82; yM *= 1.35;
        }

        double gravSupport = prof.RecoilGravitySupport;
        if (gravSupport > 0.0)
        {
            double ov = Snapshot.StandingOverload * gravSupport;
            double clutter = Snapshot.RailClutterLoad * (0.25 + 0.75 * gravSupport);
            double topHeavy = Snapshot.TopHeavyLoad * gravSupport;
            if (ov > 1e-4 || clutter > 1e-4 || topHeavy > 1e-4)
            {
                kM *= SafeMath.Clamp(1.0 - ov * 0.36 - clutter * 0.48 - topHeavy * 0.34, 0.38, 1.0);
                cM *= SafeMath.Clamp(1.0 - ov * 0.16 - clutter * 0.16 - topHeavy * 0.16, 0.62, 1.0);
                yM *= SafeMath.Clamp(1.0 + ov * 0.48 + clutter * 0.46 + topHeavy * 0.38, 1.0, 2.05);
            }
        }
        else if (Snapshot.RailClutterLoad > 1e-4)
        {
            double cSupported = Snapshot.RailClutterLoad * 0.20;
            kM *= SafeMath.Clamp(1.0 - cSupported * 0.40, 0.85, 1.0);
        }
    }

    public void GetSkillFactors(
        out double yawDisc,
        out double delayS,
        out double torsoBrace,
        out double gripLock,
        out double ergoBonus,
        out double sightRec)
    {
        double rc = SafeMath.Clamp(Operator.RecoilControlLevel, 0.0, 51.0) / 51.0;
        double ws = SafeMath.Clamp(Operator.WeaponSkillLevel, 0.0, 51.0) / 51.0;

        yawDisc = Operator.EnableRecoilControl ? (1.30 - 0.56 * rc) : 1.0;
        delayS = Operator.EnableRecoilControl ? (0.195 - 0.085 * rc) : 0.150;
        torsoBrace = Operator.EnableRecoilControl ? (0.86 + 0.36 * rc) : 1.0;

        gripLock = Operator.EnableWeaponSkill ? (0.85 + 0.38 * ws) : 1.0;
        ergoBonus = Operator.EnableWeaponSkill ? (10.0 * ws) : 0.0;
        sightRec = Operator.EnableWeaponSkill ? (0.85 + 0.40 * ws) : 1.0;
    }

    /// <summary>
    /// Sandbox-style mouse input (tracks internal aimPitch/aimYaw directly for offline tests).
    /// Positive dPitchDeg = UP, positive dYawDeg = RIGHT.
    /// </summary>
    public void ApplySandboxMouseInput(double dPitchDeg, double dYawDeg)
    {
        double dp = SafeMath.FiniteOr(dPitchDeg, 0.0) * SafeMath.DegToRad;
        double dy = SafeMath.FiniteOr(dYawDeg, 0.0) * SafeMath.DegToRad;

        if (Assists.CompensationAware)
        {
            double remDp = dp;
            if (remDp < 0.0 && _torsoPitch > 0.0)
            {
                double cancel = Math.Min(_torsoPitch, -remDp);
                _torsoPitch -= cancel;
                _uncompPitch = Math.Max(0.0, _uncompPitch - cancel);
                remDp += cancel;
            }
            else if (remDp > 0.0 && _torsoPitch < 0.0)
            {
                double cancel = Math.Min(-_torsoPitch, remDp);
                _torsoPitch += cancel;
                _uncompPitch = Math.Min(0.0, _uncompPitch + cancel);
                remDp -= cancel;
            }
            if (Math.Abs(remDp) > 1e-12)
            {
                double oldAim = _aimPitch;
                _aimPitch = SafeMath.Clamp(_aimPitch + remDp, -35.0 * SafeMath.DegToRad, 45.0 * SafeMath.DegToRad);
                double applied = _aimPitch - oldAim;
                if (applied < 0.0 && _uncompPitch > 0.0)
                    _uncompPitch = Math.Max(0.0, _uncompPitch + applied);
                else if (applied > 0.0 && _uncompPitch < 0.0)
                    _uncompPitch = Math.Min(0.0, _uncompPitch + applied);
            }

            double remDy = dy;
            if (remDy < 0.0 && _torsoYaw > 0.0)
            {
                double cancel = Math.Min(_torsoYaw, -remDy);
                _torsoYaw -= cancel;
                _uncompYaw = Math.Max(0.0, _uncompYaw - cancel);
                remDy += cancel;
            }
            else if (remDy > 0.0 && _torsoYaw < 0.0)
            {
                double cancel = Math.Min(-_torsoYaw, remDy);
                _torsoYaw += cancel;
                _uncompYaw = Math.Min(0.0, _uncompYaw + cancel);
                remDy -= cancel;
            }
            if (Math.Abs(remDy) > 1e-12)
            {
                double oldAimY = _aimYaw;
                _aimYaw = SafeMath.Clamp(_aimYaw + remDy, -45.0 * SafeMath.DegToRad, 45.0 * SafeMath.DegToRad);
                double appliedY = _aimYaw - oldAimY;
                if ((appliedY < 0.0 && _uncompYaw > 0.0) || (appliedY > 0.0 && _uncompYaw < 0.0))
                {
                    if (Math.Abs(appliedY) >= Math.Abs(_uncompYaw))
                        _uncompYaw = 0.0;
                    else
                        _uncompYaw += appliedY;
                }
            }
        }
        else
        {
            _aimPitch = SafeMath.Clamp(_aimPitch + dp, -35.0 * SafeMath.DegToRad, 45.0 * SafeMath.DegToRad);
            _aimYaw = SafeMath.Clamp(_aimYaw + dy, -45.0 * SafeMath.DegToRad, 45.0 * SafeMath.DegToRad);
        }
    }

    /// <summary>
    /// Live EFT Player.Rotate filter. Preserves exact 1:1 total muzzle mouse sensitivity for ANY
    /// CameraClimbScale in [0, 1] while unwinding torsoPitch/torsoYaw so gun and camera never split.
    /// When CameraClimbScale == 1.0 (Pure Physics / CS default), camera deltas pass through 100% unmodified.
    /// </summary>
    public void FilterExternalMouseInput(
        double dPitchUpDeg,
        double dYawRightDeg,
        out double cameraPitchUpDeg,
        out double cameraYawRightDeg)
    {
        double dpDeg = SafeMath.FiniteOr(dPitchUpDeg, 0.0);
        double dyDeg = SafeMath.FiniteOr(dYawRightDeg, 0.0);
        LastMouseUnwoundPitchDeg = 0.0;
        LastMouseUnwoundYawDeg = 0.0;

        if (!Assists.CompensationAware)
        {
            cameraPitchUpDeg = dpDeg;
            cameraYawRightDeg = dyDeg;
            return;
        }

        double uncompBeforeP = _uncompPitch;
        double uncompBeforeY = _uncompYaw;
        double camScale = SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0);
        double dp = dpDeg * SafeMath.DegToRad;
        double dy = dyDeg * SafeMath.DegToRad;

        double cancelP = 0.0;
        if (dp < 0.0 && _torsoPitch > 0.0)
        {
            double c = Math.Min(_torsoPitch, -dp);
            _torsoPitch -= c;
            _uncompPitch = Math.Max(0.0, _uncompPitch - c);
            cancelP = -c;
        }
        else if (dp > 0.0 && _torsoPitch < 0.0)
        {
            double c = Math.Min(-_torsoPitch, dp);
            _torsoPitch += c;
            _uncompPitch = Math.Min(0.0, _uncompPitch + c);
            cancelP = c;
        }
        double remP = dp - cancelP;
        if (Math.Abs(remP) > 1e-12)
        {
            if (remP < 0.0 && _uncompPitch > 0.0)
                _uncompPitch = Math.Max(0.0, _uncompPitch + remP);
            else if (remP > 0.0 && _uncompPitch < 0.0)
                _uncompPitch = Math.Min(0.0, _uncompPitch + remP);
        }
        // Hand view changes by (1 - camScale) * cancelP; camera moves by camScale * cancelP + remP.
        // Sum == dp (exact 1:1 mouse movement!). When camScale == 1.0, output == dpDeg identically.
        cameraPitchUpDeg = (camScale * cancelP + remP) * SafeMath.RadToDeg;

        double cancelY = 0.0;
        if (dy < 0.0 && _torsoYaw > 0.0)
        {
            double c = Math.Min(_torsoYaw, -dy);
            _torsoYaw -= c;
            _uncompYaw = Math.Max(0.0, _uncompYaw - c);
            cancelY = -c;
        }
        else if (dy > 0.0 && _torsoYaw < 0.0)
        {
            double c = Math.Min(-_torsoYaw, dy);
            _torsoYaw += c;
            _uncompYaw = Math.Min(0.0, _uncompYaw + c);
            cancelY = c;
        }
        double remY = dy - cancelY;
        if (Math.Abs(remY) > 1e-12)
        {
            if ((remY < 0.0 && _uncompYaw > 0.0) || (remY > 0.0 && _uncompYaw < 0.0))
            {
                if (Math.Abs(remY) >= Math.Abs(_uncompYaw))
                    _uncompYaw = 0.0;
                else
                    _uncompYaw += remY;
            }
        }
        cameraYawRightDeg = (camScale * cancelY + remY) * SafeMath.RadToDeg;
        LastMouseUnwoundPitchDeg = (uncompBeforeP - _uncompPitch) * SafeMath.RadToDeg;
        LastMouseUnwoundYawDeg = (uncompBeforeY - _uncompYaw) * SafeMath.RadToDeg;
    }

    private void EnqueuePulse(in TimedPulse pulse)
    {
        if (_pulseCount < MaxPulses)
        {
            _pulses[_pulseCount++] = pulse;
            return;
        }

        // Ring fallback: overwrite oldest pulse if saturated (prevents allocations or crashes on extreme RPM mods).
        int oldestIdx = 0;
        double oldestEnd = _pulses[0].TStart + _pulses[0].Duration;
        for (int i = 1; i < MaxPulses; i++)
        {
            double end = _pulses[i].TStart + _pulses[i].Duration;
            if (end < oldestEnd)
            {
                oldestEnd = end;
                oldestIdx = i;
            }
        }
        _pulses[oldestIdx] = pulse;
    }

    public void FireShot(double externalStrengthScale = 1.0)
    {
        double strength = SafeMath.FiniteClamp(externalStrengthScale, 0.1, 3.0, 1.0);
        ShotCount++;
        if (_timeSinceLastShot > BurstResetWindowS)
            _burstShotCount = 1;
        else
            _burstShotCount++;
        _timeSinceLastShot = 0.0;

        WeaponPhysicsSnapshot s = Snapshot;
        GetSkillFactors(out double yawDisc, out _, out _, out _, out _, out _);
        StanceProfile prof = StanceProfile.Get(Operator.Stance);

        double vertScale = SafeMath.FiniteClamp(Multipliers.VerticalClimbScale, 0.05, 3.0, 1.0);
        double yawScale = SafeMath.FiniteClamp(Multipliers.HorizontalYawScale, 0.0, 3.0, 1.0);
        double jitterScale = SafeMath.FiniteClamp(Multipliers.HorizontalJitterScale, 0.0, 2.5, 1.0);
        double driftScale = SafeMath.FiniteClamp(Multipliers.ShoulderDriftScale, 0.0, 2.5, 1.0);

        double shotVar = 1.0 + NextGaussian() * 0.025;
        double pTot = s.TotalImpulseNs * shotVar * strength;

        double pS1;
        double pS2;
        double pS3;
        double pBcgUsed = 0.0;
        if (s.BcgImpulseNs > 0.0)
        {
            double maxBcgFrac = Archetype.Action == ActionType.StraightBlowback ? 0.88 : 0.78;
            pBcgUsed = Math.Min(maxBcgFrac * pTot, s.BcgImpulseNs * shotVar * strength);
            double pRet = s.BcgReturnNs * shotVar * strength;
            pS1 = pTot - pBcgUsed;
            pS2 = pBcgUsed + pRet;
            pS3 = -pRet;
        }
        else
        {
            pS1 = pTot;
            pS2 = 0.0;
            pS3 = 0.0;
        }

        double shoulderSign = Operator.LeftStance ? -1.0 : 1.0;

        bool unstockedPistol = Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        bool stocklessCarbine = !Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        double unanchoredYawMult;
        double rapidGripShift;
        if (unstockedPistol)
        {
            unanchoredYawMult = 1.0 + UnanchoredYawPenalty * 0.35;
            rapidGripShift = 1.0 + Math.Min(RapidFireGripShift * 0.65, Math.Abs(_pitch) * 5.5);
        }
        else if (stocklessCarbine)
        {
            unanchoredYawMult = 1.0 + UnanchoredYawPenalty * 0.68;
            rapidGripShift = 1.0 + Math.Min(RapidFireGripShift * 0.85, Math.Abs(_pitch) * 9.0);
        }
        else
        {
            unanchoredYawMult = 1.0 + UnanchoredYawPenalty * (1.0 - s.StockCoupling);
            rapidGripShift = 1.0 + Math.Min(RapidFireGripShift, Math.Abs(_pitch) * 18.0);
        }
        double effYawDisc = yawDisc * unanchoredYawMult * rapidGripShift * s.GripYawJitterMult;

        TwoArmEvaluation liveArm = SupportArmBiomechanics.EvaluatePosture(
            in s.ArmRig, Operator.LeftStance, Operator.Ads,
            Operator.HasLiveSupportHand, Operator.LiveSupportReachM, Operator.LiveSupportDropBelowBoreM);
        effYawDisc *= liveArm.YawScatterMult;
        double hipScale = SafeMath.FiniteClamp(Multipliers.HipfirePenaltyScale, 0.0, 2.0, 1.0);
        double moveScale = SafeMath.FiniteClamp(Multipliers.MovementPenaltyScale, 0.0, 2.0, 1.0);
        double yawPostureAdd = 0.0;
        if (!Operator.Ads)
            yawPostureAdd += 0.14 * hipScale;
        double mv = SafeMath.FiniteClamp(Operator.MoveSpeedFactor, 0.0, 1.0, 0.0);
        if (mv > 0.01)
        {
            double strafeMag = Math.Abs(SafeMath.FiniteClamp(Operator.MoveStrafeFactor, -1.0, 1.0, 0.0));
            yawPostureAdd += (0.11 * mv + 0.15 * strafeMag) * moveScale;
        }
        if (yawPostureAdd > 0.0)
            effYawDisc *= SafeMath.Clamp(1.0 + yawPostureAdd, 1.0, 1.60);
        if (Operator.IsAirborne)
            effYawDisc *= 1.45;
        if (Operator.IsBlindfiring)
            effYawDisc *= 1.55;

        double gravSupport = prof.RecoilGravitySupport;
        if (gravSupport > 0.0 && (s.StandingOverload > 1e-4 || s.RailClutterLoad > 1e-4 || s.TopHeavyLoad > 1e-4))
        {
            // Gravity overload already reduces kM/cM and increases yM in GetStanceFactors; keep horizontal
            // jitter amplification focused on asymmetric rail clutter + roll-coupled top-heavy wobble.
            effYawDisc *= SafeMath.Clamp(
                1.0 + (s.StandingOverload * 0.25 + s.RailClutterLoad * 0.65 + s.TopHeavyLoad * 0.35) * gravSupport,
                1.0, 1.85);
        }

        double rollStab = s.GripRollStabilityMult;
        if (s.RailClutterLoad > 1e-4 || s.TopHeavyLoad > 1e-4 || s.KeelStabilityBonus > 1e-4)
        {
            double rollMult = 1.0 + (s.RailClutterLoad * 0.90 + s.TopHeavyLoad * 0.95) * prof.RollRecoilPosture - s.KeelStabilityBonus * 0.70;
            rollStab *= SafeMath.Clamp(rollMult, 0.65, 2.50);
        }

        double cantRad = SafeMath.FiniteClamp(Operator.ReceiverCantRad, -1.05, 1.05, 0.0);
        bool hasCant = Math.Abs(cantRad) > 0.03;
        double cantCos = hasCant ? Math.Cos(cantRad) : 1.0;
        double cantSin = hasCant ? Math.Sin(cantRad) : 0.0;

        double asymRollImpulse = Math.Abs(s.AsymYawLeverM) > 0.0002 ? (-pTot * s.AsymYawLeverM * 0.36) : 0.0;

        // Stage 1: Bullet + Propellant Gas (strict angular momentum & lateral shoulder-drift conservation across Stages 1+2+3!)
        double rawTau1 = pTot * s.BoreOffsetM - pBcgUsed * s.BcgPitchLeverM;
        double gunPitch1 = (rawTau1 - s.CompTorqueNms * shotVar * strength) * vertScale;
        // Concave lateral-jitter impulse ceiling above 12 N*s keeps .338 LM / .50 BMG / 25x59mm straight-back
        // kick realistic without throwing 14-21 deg random sideways spins on a single hipfire shot while staying
        // 100% linear across every SMG, 5.56, 7.62x39, .308, and 7.62x54R rifle.
        double yawImpScale = pTot <= 12.0 ? pTot : (12.0 + 2.6 * Math.Tanh((pTot - 12.0) / 10.0));
        double jitRef1 = 0.76 * yawImpScale;
        const double jitCoef1 = 0.010;
        const double jitCoef2 = 0.014;
        double lateralLever = shoulderSign * s.ShoulderLateralM * 0.44 * driftScale;
        double yawBias1 = pS1 * lateralLever + pTot * s.AsymYawLeverM;
        double yawJitter = SafeMath.Clamp(NextGaussian(), -2.6, 2.6) * jitRef1 * jitCoef1 * effYawDisc * jitterScale;
        double gunYaw1 = (yawBias1 + yawJitter) * yawScale;
        double tauPitch1 = hasCant ? (gunPitch1 * cantCos - gunYaw1 * cantSin) : gunPitch1;
        double tauYaw1 = hasCant ? (gunPitch1 * cantSin + gunYaw1 * cantCos) : gunYaw1;
        double tauRoll1 = (s.RiflingRollImpulseNms * shotVar * strength + asymRollImpulse
            + SafeMath.Clamp(NextGaussian(), -2.6, 2.6) * jitRef1 * 0.0022 * unanchoredYawMult * jitterScale) * rollStab;

        EnqueuePulse(new TimedPulse
        {
            TStart = SimTime,
            Duration = 0.0025,
            FzNs = pS1,
            TauPitchNms = tauPitch1,
            TauYawNms = tauYaw1,
            TauRollNms = tauRoll1,
            Stage = 1,
        });

        // Stage 2 + Stage 3: Reciprocating BCG sharing exact same BcgPitchLeverM and conserved lateral shoulder lever.
        // Random lateral chatter caps Stage-2 impulse at 0.56 * yawImpScale so DI/piston gas-block & buffer-tube
        // tuning stays 100% sensitive while heavy StraightBlowback SMGs (pS2 ~ 1.14 * pTot) stop whipping 2.7x
        // harder sideways than a 5.56 rifle.
        if (pS2 > 0.0)
        {
            double bcgLever = s.BcgPitchLeverM;
            double chatter = s.BcgChatterMult;
            double pBcgJit = Math.Min(pS2, 0.56 * yawImpScale);
            double gunPitch2 = pS2 * bcgLever * vertScale;
            double yawBias2 = pS2 * lateralLever;
            double gunYaw2 = (yawBias2 + SafeMath.Clamp(NextGaussian(), -2.6, 2.6) * pBcgJit * jitCoef2 * effYawDisc * jitterScale * chatter) * yawScale;
            double tauPitch2 = hasCant ? (gunPitch2 * cantCos - gunYaw2 * cantSin) : gunPitch2;
            double tauYaw2 = hasCant ? (gunPitch2 * cantSin + gunYaw2 * cantCos) : gunYaw2;
            double tauRoll2 = SafeMath.Clamp(NextGaussian(), -2.6, 2.6) * pBcgJit * 0.0032 * unanchoredYawMult * rollStab * chatter * jitterScale;

            EnqueuePulse(new TimedPulse
            {
                TStart = SimTime + s.BcgBottomTimeS,
                Duration = Math.Max(0.004, s.BcgBottomDurS),
                FzNs = pS2,
                TauPitchNms = tauPitch2,
                TauYawNms = tauYaw2,
                TauRollNms = tauRoll2,
                Stage = 2,
            });

            if (Math.Abs(pS3) > 1e-6)
            {
                double gunPitch3 = pS3 * bcgLever * vertScale;
                double yawBias3 = pS3 * lateralLever;
                double gunYaw3 = (yawBias3 + SafeMath.Clamp(NextGaussian(), -2.6, 2.6) * Math.Min(Math.Abs(pS3), 0.25 * yawImpScale) * 0.005 * effYawDisc * jitterScale * chatter) * yawScale;
                double tauPitch3 = hasCant ? (gunPitch3 * cantCos - gunYaw3 * cantSin) : gunPitch3;
                double tauYaw3 = hasCant ? (gunPitch3 * cantSin + gunYaw3 * cantCos) : gunYaw3;
                EnqueuePulse(new TimedPulse
                {
                    TStart = SimTime + s.BcgReturnTimeS,
                    Duration = 0.009,
                    FzNs = pS3,
                    TauPitchNms = tauPitch3,
                    TauYawNms = tauYaw3,
                    TauRollNms = 0.0,
                    Stage = 3,
                });
            }
        }
    }

    private static double RaisedCosineCdf(double u)
    {
        if (u <= 0.0) return 0.0;
        if (u >= 1.0) return 1.0;
        return u - Math.Sin(2.0 * Math.PI * u) / (2.0 * Math.PI);
    }

    public SimOutput Step(double dt, bool isTriggerHeld)
    {
        double clampedDt = SafeMath.FiniteClamp(dt, 0.0, 0.10, 0.0);

        // Zero-work fast exit when completely settled and idle
        if (!isTriggerHeld && IsIdle() && _firingActiveTime <= 0.0 && _physBraceTime <= 0.0
            && Math.Abs(_activePitchEffort) < 1e-7 && Math.Abs(_activeYawEffort) < 1e-7)
        {
            SimTime += clampedDt;
            _timeSinceLastShot = Math.Min(999.0, _timeSinceLastShot + clampedDt);
            if (_timeSinceLastShot > BurstResetWindowS)
                _burstShotCount = 0;
            _accumDt = 0.0;
            LastForceZ = 0.0;
        LastShoulderForceN = 0.0;
            LastStage1N = 0.0;
            LastStage2N = 0.0;
            LastStage3N = 0.0;
            LastStepPhysYieldPitchDeg = 0.0;
            LastStepPhysYieldYawDeg = 0.0;
            LastStepAutoCompPitchDeg = 0.0;
            LastStepAutoCompYawDeg = 0.0;
            LastStepAutoRecPitchDeg = 0.0;
            LastStepAutoRecYawDeg = 0.0;
            LastActiveGain = 0.0;
            return new SimOutput(
                handPosZMeters: 0.0,
                handPitchDeg: 0.0,
                handYawDeg: 0.0,
                handRollDeg: 0.0,
                deltaCamPitchDeg: 0.0,
                deltaCamYawDeg: 0.0,
                cheekShockDeg: 0.0,
                torsoPitchDeg: 0.0,
                torsoYawDeg: 0.0,
                elasticPitchDeg: 0.0,
                uncompPitchDeg: 0.0,
                totalMuzzlePitchDeg: _aimPitch * SafeMath.RadToDeg,
                totalMuzzleYawDeg: _aimYaw * SafeMath.RadToDeg,
                camPitchViewDeg: _aimPitch * SafeMath.RadToDeg,
                camYawViewDeg: _aimYaw * SafeMath.RadToDeg,
                activeTorqueNm: 0.0);
        }

        _accumDt += clampedDt;

        double camScale = SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0);
        double startTorsoP = _torsoPitch;
        double startTorsoY = _torsoYaw;
        double alignCamP = 0.0;
        double alignCamY = 0.0;
        double physYieldP = 0.0;
        double physYieldY = 0.0;
        double autoCompP = 0.0;
        double autoCompY = 0.0;
        double autoRecP = 0.0;
        double autoRecY = 0.0;

        int steps = 0;
        while (_accumDt >= SubstepDt - 1e-12 && steps < 48)
        {
            Substep(SubstepDt, isTriggerHeld, ref alignCamP, ref alignCamY,
                ref physYieldP, ref physYieldY, ref autoCompP, ref autoCompY, ref autoRecP, ref autoRecY);
            _accumDt -= SubstepDt;
            steps++;
        }

        LastStepPhysYieldPitchDeg = physYieldP * SafeMath.RadToDeg;
        LastStepPhysYieldYawDeg = physYieldY * SafeMath.RadToDeg;
        LastStepAutoCompPitchDeg = autoCompP * SafeMath.RadToDeg;
        LastStepAutoCompYawDeg = autoCompY * SafeMath.RadToDeg;
        LastStepAutoRecPitchDeg = autoRecP * SafeMath.RadToDeg;
        LastStepAutoRecYawDeg = autoRecY * SafeMath.RadToDeg;

        // Guard against any pathological numeric overflow across ALL dynamic state variables
        if (!SafeMath.IsFinite(_z) || !SafeMath.IsFinite(_vz)
            || !SafeMath.IsFinite(_pitch) || !SafeMath.IsFinite(_vpitch)
            || !SafeMath.IsFinite(_yaw) || !SafeMath.IsFinite(_vyaw)
            || !SafeMath.IsFinite(_roll) || !SafeMath.IsFinite(_vroll)
            || !SafeMath.IsFinite(_shock) || !SafeMath.IsFinite(_vshock)
            || !SafeMath.IsFinite(_sightHop) || !SafeMath.IsFinite(_vsightHop)
            || !SafeMath.IsFinite(_torsoPitch) || !SafeMath.IsFinite(_torsoYaw)
            || !SafeMath.IsFinite(_uncompPitch) || !SafeMath.IsFinite(_uncompYaw)
            || !SafeMath.IsFinite(_activePitchEffort) || !SafeMath.IsFinite(_activeYawEffort))
        {
            ClearTransientState();
            return default;
        }

        double rawDeltaCamP = ((_torsoPitch - startTorsoP) * camScale + alignCamP) * SafeMath.RadToDeg;
        double rawDeltaCamY = ((_torsoYaw - startTorsoY) * camScale + alignCamY) * SafeMath.RadToDeg;

        // Safety clamp on per-tick camera delta (never snap camera wildly on extreme modded ammo or severe dt=0.10s hitches);
        // feed any clipped excess right back through ClipAppliedCameraDelta so _torsoPitch/_uncompPitch stay exact.
        double deltaCamP = SafeMath.Clamp(rawDeltaCamP, -12.0, 12.0);
        double deltaCamY = SafeMath.Clamp(rawDeltaCamY, -12.0, 12.0);
        double clippedCamP = rawDeltaCamP - deltaCamP;
        double clippedCamY = rawDeltaCamY - deltaCamY;
        if (Math.Abs(clippedCamP) > 1e-6 || Math.Abs(clippedCamY) > 1e-6)
        {
            ClipAppliedCameraDelta(clippedCamP, clippedCamY);
        }

        double shockScale = SafeMath.FiniteClamp(Multipliers.CheekShockScale, 0.0, 2.5, 1.0);
        double kickZScale = SafeMath.FiniteClamp(Multipliers.KickBackZScale, 0.0, 3.0, 1.0);

        double rawShDeg = _shock * SafeMath.RadToDeg * shockScale;
        // Soft anatomical cervical shock saturation (~5.6 deg ceiling): preserves normal 0.1..3.0 deg shock
        // accurately while preventing extreme duplet sawed-off shots from snapping the camera 14+ deg.
        double satShDeg = Math.Sign(rawShDeg) * 5.6 * Math.Tanh(Math.Abs(rawShDeg) / 5.6);

        return new SimOutput(
            handPosZMeters: SafeMath.Clamp(_z * DefaultVisualKickBackGain * kickZScale, -0.05, 0.105),
            handPitchDeg: SafeMath.Clamp(HandPitchViewRad * SafeMath.RadToDeg, -25.0, 32.0),
            handYawDeg: SafeMath.Clamp(HandYawViewRad * SafeMath.RadToDeg, -30.0, 30.0),
            handRollDeg: SafeMath.Clamp(_roll * SafeMath.RadToDeg, -25.0, 25.0),
            deltaCamPitchDeg: deltaCamP,
            deltaCamYawDeg: deltaCamY,
            cheekShockDeg: satShDeg,
            torsoPitchDeg: _torsoPitch * SafeMath.RadToDeg,
            torsoYawDeg: _torsoYaw * SafeMath.RadToDeg,
            elasticPitchDeg: _pitch * SafeMath.RadToDeg,
            uncompPitchDeg: _uncompPitch * SafeMath.RadToDeg,
            totalMuzzlePitchDeg: TotalMuzzlePitchRad * SafeMath.RadToDeg,
            totalMuzzleYawDeg: TotalMuzzleYawRad * SafeMath.RadToDeg,
            camPitchViewDeg: CamPitchViewRad * SafeMath.RadToDeg,
            camYawViewDeg: CamYawViewRad * SafeMath.RadToDeg,
            activeTorqueNm: _activePitchEffort
        );
    }

    private void Substep(
        double h,
        bool isTriggerHeld,
        ref double alignCamP,
        ref double alignCamY,
        ref double physYieldP,
        ref double physYieldY,
        ref double autoCompP,
        ref double autoCompY,
        ref double autoRecP,
        ref double autoRecY)
    {
        double t0 = SimTime;
        double t1 = t0 + h;
        SimTime = t1;
        _timeSinceLastShot += h;

        GetSkillFactors(out double yawDisc, out double delayS, out double torsoBrace, out double gripLock, out double ergoBonus, out double sightRec);

        // Clamped reaction readiness timer (strictly immune on lone Shot 1 and consistent across semi-auto taps)
        double maxReady = delayS + 0.14;
        if (!isTriggerHeld && _timeSinceLastShot > BurstResetWindowS)
            _burstShotCount = 0;

        if (isTriggerHeld || (_burstShotCount >= 2 && _timeSinceLastShot <= BurstResetWindowS))
            _firingActiveTime = Math.Min(maxReady, _firingActiveTime + h);
        else
            _firingActiveTime = Math.Max(0.0, _firingActiveTime - h * 2.5);

        // 1. Exact analytical raised-cosine substep averaging over [t0, t1] (zero aliasing!)
        double fz = 0.0, tp = 0.0, ty = 0.0, tr = 0.0;
        double f1 = 0.0, f2 = 0.0, f3 = 0.0;
        int writeIdx = 0;
        for (int i = 0; i < _pulseCount; i++)
        {
            ref readonly TimedPulse p = ref _pulses[i];
            double tEnd = p.TStart + p.Duration;
            if (t1 > p.TStart && t0 < tEnd)
            {
                double u0 = (t0 - p.TStart) / p.Duration;
                double u1 = (t1 - p.TStart) / p.Duration;
                double frac = RaisedCosineCdf(u1) - RaisedCosineCdf(u0);
                double invDt = frac / h;
                double pfz = p.FzNs * invDt;
                fz += pfz;
                tp += p.TauPitchNms * invDt;
                ty += p.TauYawNms * invDt;
                tr += p.TauRollNms * invDt;
                if (p.Stage == 1) f1 += pfz;
                else if (p.Stage == 2) f2 += pfz;
                else f3 += pfz;
            }
            if (tEnd > t1 - 1e-6)
            {
                if (writeIdx != i)
                    _pulses[writeIdx] = p;
                writeIdx++;
            }
        }
        _pulseCount = writeIdx;
        LastForceZ = fz;
        LastStage1N = f1;
        LastStage2N = f2;
        LastStage3N = f3;

        // =========================================================================
        // PART A: TRUE BIOMECHANICAL PHYSICS (100% independent of Game Assists!)
        // =========================================================================
        WeaponPhysicsSnapshot s = Snapshot;
        StanceProfile prof = StanceProfile.Get(Operator.Stance);
        GetStanceFactors(out double mM, out double kM, out double cM, out double yM);

        const double ergoHalf = PhysicsSynthesizer.DefaultErgoInfluenceHalfSpan;
        double baseErgo = SafeMath.FiniteClamp(Mods.TotalErgonomics, 0.0, 100.0, 50.0);
        double effErgo = SafeMath.Clamp(baseErgo + ergoBonus, 0.0, 100.0);
        double effErgoFactor = (1.0 - ergoHalf) + (effErgo / 100.0) * (2.0 * ergoHalf);

        bool unstockedPistol = Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        bool stocklessCarbine = !Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;

        TwoArmEvaluation liveArm = SupportArmBiomechanics.EvaluatePosture(
            in s.ArmRig, Operator.LeftStance, Operator.Ads,
            Operator.HasLiveSupportHand, Operator.LiveSupportReachM, Operator.LiveSupportDropBelowBoreM);
        double baseCombLev = Math.Max(0.25, s.SupportArm.LeverageEfficiency * s.FiringArm.LeverageEfficiency);
        double liveArmLevRatio = liveArm.CombinedLeverageMult / baseCombLev;
        double liveReachRatio = 1.0;
        if (Operator.HasLiveSupportHand && !unstockedPistol)
        {
            liveReachRatio = SupportArmBiomechanics.ComputeLiveReachRatio(
                Archetype.IsBullpup, s.ActiveStockType != StockType.FoldedOrNone,
                s.MuzzleDistM, s.EffectiveLopM, s.EffectiveHandguardReachM, Operator.LiveSupportReachM);
        }
        double supportedLopBoost = prof.IsSupported ? (1.0 + liveArm.Right.SupportedStabilityBonus) : 1.0;

        double ergoPitchFactor = 1.0 + (effErgoFactor - 1.0) * 0.35;
        double ctrlPitch = s.HandLeverage * liveArmLevRatio * liveReachRatio * supportedLopBoost * ergoPitchFactor * kM * gripLock;
        double ctrlYaw = s.HandLeverageYaw * liveArmLevRatio * liveReachRatio * supportedLopBoost * effErgoFactor * kM * gripLock;

        // =========================================================================
        // CO-M COUPLED 2-DOF RIGID BODY + HILL ACTIVE/PASSIVE MUSCLE TORQUE CAPACITY
        // + LYAPUNOV-PASSIVE MAXWELL-BINGHAM VISCOELASTICITY (dE/dt <= 0 ALWAYS!)
        // (zero per-class breakaway/inertia hacks; guaranteed zero EndSplit for ALL I_p!)
        // =========================================================================
        double gravSupport = prof.RecoilGravitySupport;
        // Static-equilibrium brace margin: standing offhand gravity torque + top-heavy roll + front clutter
        // consume part of the human arm's finite torque budget; Prone/Mounted/Bipod offload gravity to 0.
        double braceMargin = SafeMath.Clamp(
            1.0 - gravSupport * (0.45 * s.StandingOverload + 0.34 * s.TopHeavyLoad + 0.32 * s.RailClutterLoad),
            0.46, 1.0);

        double mShoulder;
        double armPitchInertia;
        double armYawInertia;
        double kZ0;
        double kP0;
        double kY0;
        double tauCapP;
        double tauCapY;

        if (unstockedPistol)
        {
            mShoulder = 2.4 * mM;
            armPitchInertia = DefaultPistolForearmInertia;
            armYawInertia = Math.Max(DefaultPistolForearmInertia * 2.5, 0.090);
            kZ0 = 2050.0 * kM * torsoBrace;
            kP0 = 33.5 * ctrlPitch;
            kY0 = 32.5 * ctrlYaw;
            // Finite two-hand wrist pitch torque ceiling (~2.5 N*m): 9mm stays linear, .45 bends mildly,
            // .50 AE / RSh-12 naturally saturate wrists and break away without any magnumBreakaway hack!
            tauCapP = 2.5 * ctrlPitch;
            tauCapY = 3.8 * ctrlYaw;
        }
        else if (stocklessCarbine)
        {
            mShoulder = 2.6 * mM;
            armPitchInertia = 0.085;
            armYawInertia = 0.115;
            kZ0 = 1650.0 * kM * torsoBrace;
            // Two hands spaced along a forend provide stiffer push-pull rotational bracing than wrists-together pistol grip,
            // while remaining far below a shouldered stock (60+ N*m/rad).
            kP0 = 50.0 * ctrlPitch;
            kY0 = 40.0 * ctrlYaw;
            // Unstocked push-pull arm torque ceiling (~1.72 N*m): 9mm/5.56/.45/9x39 saturate naturally, while
            // high-blast sawed-off rifle fireballs (e.g. 8.7" 7.62x54R Obrez) break wrist lock cleanly.
            double blastPenalty = 1.0 + Math.Max(0.0, s.BlastConcussion - 0.38) * 2.50;
            tauCapP = (1.72 / blastPenalty) * ctrlPitch * braceMargin;
            tauCapY = (2.80 / Math.Sqrt(blastPenalty)) * ctrlYaw * braceMargin;
        }
        else
        {
            mShoulder = (1.6 + 5.2 * s.StockCoupling) * mM;
            armPitchInertia = 0.04 + 0.14 * s.StockCoupling;
            armYawInertia = 0.04 + 0.13 * s.StockCoupling;
            kZ0 = (1150.0 + 2250.0 * s.StockCoupling) * kM * torsoBrace;
            kP0 = (22.0 + 44.0 * s.StockCoupling) * ctrlPitch;
            kY0 = (22.0 + 44.0 * s.StockCoupling) * ctrlYaw;
            // Real shoulder-pocket + two-hand active muscle torque ceiling (~1.2..1.5 N*m * braceMargin):
            // 5.56/5.45/5.7 stay cleanly inside linear lock, battle rifles feel weighty,
            // and 7.62x54R/12ga/.338/standing PKM smoothly saturate active muscle torque!
            tauCapP = (0.50 + 0.88 * s.StockCoupling) * ctrlPitch * braceMargin;
            tauCapY = (1.10 + 1.60 * s.StockCoupling) * ctrlYaw * braceMargin;
        }

        // Exact Newtonian 2-DOF reduced-mass coupling between weapon mass M and compliant shoulder/upper-torso mass:
        //   I_eff = I_cm + (M * M_torso_eff / (M + M_torso_eff)) * z_cm^2
        // Linear compression (mEff) couples to soft shoulder pocket mass (~6 kg), while rotational inertia couples to
        // upper-torso/shoulder-girdle pivot mass (~8.5 kg) -> preserves full mass advantage on 6.2 kg vs 2.6 kg rifles
        // while preventing 12-16 kg rifles (PKM / CT M200) from acting like an infinite-mass pinned pendulum!
        double mEff = s.WeaponMassKg + mShoulder;
        double mPivotCoupled = mShoulder * (unstockedPistol || stocklessCarbine ? 1.0 : 1.45);
        double zCm = SafeMath.Clamp(s.ComZMeters, 0.04, 1.20);
        double parallelTerm = s.WeaponMassKg * zCm * zCm;
        double reducedMass = (s.WeaponMassKg * mPivotCoupled) / Math.Max(0.2, s.WeaponMassKg + mPivotCoupled);
        double iCmP = Math.Max(0.20 * s.PitchInertia, s.PitchInertia - parallelTerm);
        double iCmY = Math.Max(0.20 * s.YawInertia, s.YawInertia - parallelTerm);
        double iGunP = iCmP + reducedMass * zCm * zCm;
        double iGunY = iCmY + reducedMass * zCm * zCm;

        double iP = iGunP + armPitchInertia * mM;
        double iY = iGunY + armYawInertia * mM;
        double iR = s.RollInertia + 0.015 * mM;

        // Postural neuromuscular return stiffness boost for ultra-heavy rifles (I_p > 1.35 kg*m^2):
        // applied STRICTLY on downward/concentric return (returnBlendP / returnBlendY) with a C^1 SmoothStep
        // blend across iP in [1.35..2.00] so upward kick Peak HandP stays authentically free to jump on heavy
        // .338 LM / .308 / .50 BMG rifles with zero step cliff at I_p = 1.35, while recovery settles cleanly
        // even during low-stamina moving hipfire (EndSplit <= 0.06 deg)!
        double heavyReturnBlend = (!unstockedPistol && !stocklessCarbine)
            ? SupportArmBiomechanics.SmoothStep01((iP - 1.35) / 0.65)
            : 0.0;
        double lowKReturnComp = (heavyReturnBlend > 0.0 && kM < 0.85)
            ? (1.0 + ((0.85 / Math.Max(0.35, kM)) - 1.0) * heavyReturnBlend)
            : 1.0;
        double heavyReturnScale = (!unstockedPistol && !stocklessCarbine && iP > 1.35)
            ? (1.0 + (iP / 1.35 - 1.0) * 0.96) * lowKReturnComp
            : 1.0;

        double armDamp = 1.0 + (liveArm.CombinedDampingMult - 1.0) * (Operator.Stance == Stance.BipodLoaded ? 0.5 : 1.0);
        double ergoDampBoost = 0.94 + 0.12 * (effErgo / 100.0);

        // Linear shoulder compression with anatomical collarbone soft-tissue progression + skeletal bottom-out wall
        // above 56 mm physical compression (~84 mm visual) so extreme duplet sawed-offs never clip 16 cm into the camera.
        // Scale cZ with bounded sqrt(kZ/kZ0) so zStopTerm stays properly damped instead of rebounding like a trampoline.
        double zStopExcess = Math.Max(0.0, Math.Abs(_z) - 0.056);
        double zStopTerm = zStopExcess > 0.0 ? Math.Min(32.0, 22000.0 * zStopExcess * zStopExcess) : 0.0;
        double kZSoft = kZ0 * (1.0 + Math.Min(8.0, 2900.0 * _z * _z));
        double kZ = kZSoft + kZ0 * zStopTerm;
        double cZSoft = 2.0 * 0.78 * Math.Sqrt(kZ0 * mEff) * cM * (1.0 + s.ButtpadDampingBonus) * armDamp;
        double kZRatioCapped = Math.Min(12.0, kZ / Math.Max(1.0, kZ0));
        double cZ = 2.0 * 0.78 * Math.Sqrt(kZ0 * kZRatioCapped * mEff) * cM * (1.0 + s.ButtpadDampingBonus) * armDamp;

        // Strictly position-only Hill-type elastic arm torque (guarantees Lyapunov passivity dE/dt <= 0 ALWAYS!):
        //   tauElastic(phi) = (1 - alpha_pass) * tau_cap * tanh(k0 * phi / tau_cap) + alpha_pass * k0 * phi
        // Concentric return assist (tauReturn) applies STRICTLY to gun angular acceleration (ap/ay), NEVER to
        // Maxwell-Bingham torso yield (torsoVelP/torsoVelY), eliminating secondary downward-stroke camera lurches!
        double alphaPassBaseP = unstockedPistol ? 0.28 : (stocklessCarbine ? 0.28 : 0.34);
        double alphaPassBaseY = 0.44;
        double safeTauCapP = Math.Max(0.35, tauCapP);
        double safeTauCapY = Math.Max(0.40, tauCapY);
        double uP = (kP0 * _pitch) / safeTauCapP;
        double uY = (kY0 * _yaw) / safeTauCapY;
        double tanhP = Math.Tanh(uP);
        double tanhY = Math.Tanh(uY);
        double tauElasticP = (1.0 - alphaPassBaseP) * safeTauCapP * tanhP + alphaPassBaseP * kP0 * _pitch;
        double tauElasticY = (1.0 - alphaPassBaseY) * safeTauCapY * tanhY + alphaPassBaseY * kY0 * _yaw;

        double vOutP = Math.Tanh(_pitch / 0.0015) * _vpitch;
        double vOutY = Math.Tanh(_yaw / 0.0015) * _vyaw;
        double returnBlendP = 0.5 * (1.0 - Math.Tanh(vOutP / 0.015));
        double returnBlendY = 0.5 * (1.0 - Math.Tanh(vOutY / 0.015));
        double outwardBlendP = 1.0 - returnBlendP;

        double kConcP = kP0 * 1.22 * heavyReturnScale;
        double kConcY = kY0 * 1.15 * heavyReturnScale;
        double tauConcentricFullP = 0.06 * safeTauCapP * Math.Tanh((kConcP * _pitch) / safeTauCapP) + 0.94 * kConcP * _pitch;
        double tauConcentricFullY = 0.06 * safeTauCapY * Math.Tanh((kConcY * _yaw) / safeTauCapY) + 0.94 * kConcY * _yaw;
        double tauReturnP = (tauConcentricFullP - tauElasticP) * returnBlendP;
        double tauReturnY = (tauConcentricFullY - tauElasticY) * returnBlendY;

        // Asymmetric eccentric-kick vs concentric-settle muscular damping based on returnBlendP (vOutP) so both
        // positive and negative deflections damp cleanly on return. Sustained physical shoulder bracing
        // (_physBraceTime -> physActiveGain) engages ONLY during continuous shouldered full-auto fire
        // (never unstocked pistols, stockless carbines, or semi-auto rapid taps) and decays smoothly on trigger
        // release with zero step cliff.
        if (isTriggerHeld && !unstockedPistol && !stocklessCarbine)
            _physBraceTime = Math.Min(maxReady, _physBraceTime + h);
        else
            _physBraceTime = Math.Max(0.0, _physBraceTime - 2.5 * h);

        double activeGain = SafeMath.Clamp((_firingActiveTime - delayS) / 0.12, 0.0, 1.0);
        double physActiveGain = SafeMath.Clamp((_physBraceTime - delayS) / 0.12, 0.0, 1.0);
        LastActiveGain = physActiveGain;
        double burstArmBrace = 1.0 + 0.28 * physActiveGain;

        double sech2P = 1.0 - tanhP * tanhP;
        double effStiffFracP = (1.0 - alphaPassBaseP) * sech2P + alphaPassBaseP;
        double zetaUpBase = (unstockedPistol
            ? (0.46 + 0.16 * effStiffFracP)
            : (stocklessCarbine ? (0.36 + 0.14 * effStiffFracP) : (0.50 + 0.18 * effStiffFracP) * (0.65 + 0.35 * braceMargin))) * burstArmBrace;
        double kDampP = kP0 * (outwardBlendP + heavyReturnScale * returnBlendP);
        double kDampY = kY0 * ((1.0 - returnBlendY) + heavyReturnScale * returnBlendY);
        double zetaP = zetaUpBase * outwardBlendP + 0.80 * returnBlendP;
        double zetaY = 0.58 * (1.0 - returnBlendY) + 0.82 * returnBlendY;
        double cP = 2.0 * zetaP * Math.Sqrt(kDampP * iP) * cM * ergoDampBoost * armDamp;
        double cY = 2.0 * zetaY * Math.Sqrt(kDampY * iY) * cM * ergoDampBoost * armDamp;

        double kR0 = 8.0 * ctrlYaw;
        double cR = 2.0 * 0.65 * Math.Sqrt(kR0 * iR) * cM;

        // Lyapunov-Passive Maxwell-Bingham Viscoplastic Torso Yield (dE/dt = -c*v^2 - tauElastic*dtheta_t <= 0):
        //   Torso yield is driven purely by position-only elastic arm torque tauElastic(phi) exceeding static
        //   postural hold torque tau_yield, while concentric return assist and viscous damping act solely on gun motion.
        double physBrace = 1.0 - 0.14 * physActiveGain;
        double compliance = SafeMath.FiniteClamp(Operator.TorsoCompliance, 0.35, 2.0, 1.0);
        double stanceYieldMult = Math.Max(0.05, compliance * yM * physBrace / torsoBrace);

        // Avoid double-counting posture degradations (kM < 1) inside torso viscosity etaP/etaY,
        // because stanceYieldMult (yM) already carries the full posture torso-yield penalty.
        double kMEta = kM >= 1.0 ? kM : Math.Pow(Math.Max(0.25, kM), 0.35);
        double etaCtrlPitch = (ctrlPitch / Math.Max(0.25, kM)) * kMEta;
        double etaCtrlYaw = (ctrlYaw / Math.Max(0.25, kM)) * kMEta;
        double ctrlEtaScaleP = Math.Pow(Math.Max(0.30, etaCtrlPitch), 0.58);
        double ctrlEtaScaleY = Math.Pow(Math.Max(0.30, etaCtrlYaw), 0.52);
        double ctrlYieldScaleP = 0.46 + 0.54 * SafeMath.Clamp(etaCtrlPitch, 0.35, 2.40);
        double ctrlYieldScaleY = 0.50 + 0.50 * SafeMath.Clamp(etaCtrlYaw, 0.35, 2.40);

        double braceEtaScale = 0.65 + 0.35 * braceMargin;
        double yawBraceMargin = Math.Max(0.68, braceMargin);
        double yawBraceEtaScale = 0.65 + 0.35 * yawBraceMargin;
        double stocklessBlastYield = stocklessCarbine
            ? (1.0 + Math.Max(0.0, s.BlastConcussion - 0.38) * 7.60)
            : 1.0;
        double etaBaseP = (unstockedPistol
            ? (BaseTorsoPitchViscosityNms * 1.52)
            : (stocklessCarbine ? (BaseTorsoPitchViscosityNms * (2.62 / Math.Sqrt(stocklessBlastYield)) * braceEtaScale) : (BaseTorsoPitchViscosityNms * braceEtaScale))) * ctrlEtaScaleP;
        double etaBaseY = (unstockedPistol
            ? (BaseTorsoYawViscosityNms * 1.12)
            : (stocklessCarbine ? (BaseTorsoYawViscosityNms * 0.95 * yawBraceEtaScale) : (BaseTorsoYawViscosityNms * yawBraceEtaScale))) * ctrlEtaScaleY;

        double etaP = etaBaseP / stanceYieldMult;
        double etaY = etaBaseY / (stanceYieldMult * Math.Max(0.2, yawDisc));

        double tauYieldP = (unstockedPistol ? 1.05 : (stocklessCarbine ? (0.60 / stocklessBlastYield) * braceMargin : 0.56 * braceMargin))
            * torsoBrace * (0.75 + 0.25 * kM) * ctrlYieldScaleP;
        double tauYieldY = (unstockedPistol ? 1.70 : (stocklessCarbine ? 0.95 * yawBraceMargin : 0.38 * yawBraceMargin))
            * torsoBrace * (0.75 + 0.25 * kM) * ctrlYieldScaleY;
        // Without a rigid clavicle/shoulder stop, floating stockless two-hand arms show higher sub-yield creep
        // (0.64 vs 0.32 stocked) so even light 9mm SMGs climb strictly more folded than stocked on long bursts.
        double creepFracP = unstockedPistol
            ? 0.24
            : (stocklessCarbine ? (0.64 + 0.14 * (1.0 - braceMargin)) : (0.32 + 0.18 * (1.0 - braceMargin)));
        double creepFracY = unstockedPistol ? 0.20 : (stocklessCarbine ? 0.24 : 0.32);

        // Eccentric vs concentric postural viscosity: pitch yields crisply during eccentric upward kick
        // (0.12 + 0.88 * outwardBlendP) and yaw resists passive return drift on heavy rifles (0.50 + 0.50 * outwardBlendY),
        // preserving strict Lyapunov passivity (-tauElastic * torsoVel <= 0 everywhere) and gas-block yaw sensitivity.
        double eccentricYieldFracP = 0.12 + 0.88 * outwardBlendP;
        double absTauP = Math.Abs(tauElasticP);
        double effTauP = creepFracP * Math.Min(absTauP, tauYieldP) + Math.Max(0.0, absTauP - tauYieldP);
        double torsoVelP = (tauElasticP >= 0.0
            ? (effTauP / etaP)
            : -(effTauP / (etaP * 2.8))) * eccentricYieldFracP;

        double outwardBlendY = 1.0 - returnBlendY;
        double eccentricYieldFracY = 0.50 + 0.50 * outwardBlendY;
        double absTauY = Math.Abs(tauElasticY);
        double effTauY = creepFracY * Math.Min(absTauY, tauYieldY) + Math.Max(0.0, absTauY - tauYieldY);
        double torsoVelY = (tauElasticY >= 0.0
            ? (effTauY / etaY)
            : -(effTauY / etaY)) * eccentricYieldFracY;

        // Rigid-body rearward shoulder-thrust torso rocking + soft-tissue standing shoulder-shove knockback:
        // - Shove force uses soft-tissue stiffness + signed damping (kZSoft*_z + 0.50*cZSoft*_vz, clamped >= 0),
        //   excluding the zStopTerm anti-clipping wall and eliminating rebound-stroke leaks.
        // - fBrace (~230 N ~ 23.5 kgf standing lean-in brace) scales with sqrt(kM) and supported ground-offload so
        //   5.56/.308/standard 12ga stay cleanly near brace margin while .338 LM/.408/.50 BMG/25x59mm shove hard.
        // - Visual cheek-weld optic hop drives its own critically damped transient (_sightHop) added ONLY to
        //   HandPitchViewRad, with zero injection into elastic _pitch or _torsoPitch.
        // - Both torsoRockVelP and sightHopDrive scale cleanly with VerticalClimbScale.
        double vertScale = SafeMath.FiniteClamp(Multipliers.VerticalClimbScale, 0.05, 3.0, 1.0);
        // Unshouldered weapons (pistols & stockless carbines) have ~22 mm of bent-elbow compliance before linear
        // recoil rocks the torso back, keeping 9mm/.45/5.56 smooth while 7.62x54R/12ga Obrez (>45 mm) slam hard.
        double zRockThresh = (unstockedPistol || stocklessCarbine ? 0.022 : 0.0145) * torsoBrace;
        double zRockRaw = Math.Max(0.0, (_z - zRockThresh) / 0.018);
        double zRockFrac = Math.Min(unstockedPistol || stocklessCarbine ? 2.15 : 1.15, zRockRaw);

        double stocklessBlastRock = stocklessCarbine ? (1.0 + Math.Max(0.0, s.BlastConcussion - 0.38) * 7.50) : 1.0;
        double stanceRockScale = SafeMath.Clamp(stanceYieldMult, 0.08, 1.85);
        double torsoRockVelP = (_vz > 0.0 && zRockFrac > 0.0)
            ? (_vz * zRockFrac * (unstockedPistol ? 0.42 : (stocklessCarbine ? 0.92 * stocklessBlastRock : 0.56)) * stanceRockScale)
            : 0.0;

        double sightHopDrive = 0.0;
        // Unified rearward arm/shoulder-shove law across ALL weapon classes (monotonic human anatomy:
        // 230 N shouldered breakaway > 155 N two-hand push-pull carbine > 140 N outstretched pistol grip)
        // plus sustained standing torso-sway lean-in rockback on shouldered rifles:
        // By Newton's 2nd law, time-averaged shoulder force <kZ*z> = p * RPM/60 (conservation of momentum,
        // invariant to front suppressor mass/I_p). Filtering through standing torso sway inertia (tau = 0.14 s)
        // keeps single-shot bolts (Mosin/12ga) and all intermediate rifles/SMGs (<= 80 N) at 0% drift while
        // sustained full-auto .308 / 6.8x51 / 7.62x54R (115-136 N continuous thrust) rocks the standing torso
        // back past the ~92 N forward-lean equilibrium (and vanishes when prone/bipod groundBraceMult >= 2.0).
        double fRearwardStatic = Math.Max(0.0, kZSoft * _z);
        LastShoulderForceN = fRearwardStatic;
        _sustainedShoulderN += (fRearwardStatic - _sustainedShoulderN) * (h / 0.14);

        double groundBraceMult = prof.IsSupported ? (1.0 / Math.Max(0.40, Math.Sqrt(Math.Max(0.05, yM)))) : 1.0;
        double postureBrace = torsoBrace * groundBraceMult * (0.60 + 0.40 * braceMargin) * Math.Sqrt(Math.Max(0.35, kM));

        if (!unstockedPistol && !stocklessCarbine && _sustainedShoulderN > 1.0)
        {
            double fLean = 92.0 * postureBrace;
            double fLeanExcess = Math.Max(0.0, _sustainedShoulderN - fLean);
            if (fLeanExcess > 0.0)
            {
                double fLeanEff = 75.0 * Math.Tanh(fLeanExcess / 75.0);
                torsoRockVelP += (fLeanEff / 350.0) * stanceRockScale;
            }
        }

        if (_z > 0.0 && (!unstockedPistol || _vz > 0.0))
        {
            double fShoulder = Math.Max(0.0, kZSoft * _z + 0.50 * cZSoft * _vz);
            double fBraceBase = unstockedPistol
                ? 140.0
                : (stocklessCarbine ? (_vz > 0.0 ? 155.0 : 205.0) : 230.0);
            double fBrace = fBraceBase * postureBrace;
            double fExcess = Math.Max(0.0, fShoulder - fBrace);
            if (fExcess > 0.0)
            {
                // Smooth concave whole-body shove saturation keeps standing .50 BMG / 25x59mm physically plausible
                // while preserving crisp standing knockback on .338 LM / .408 CheyTac, Obrez, and 12.7mm hand-cannons
                // (250/145 + 75/350 lean = 1.94 rad/s asymptotic ceiling, matching the calibrated 280/145 = 1.93 rad/s).
                double shoveCap = (!unstockedPistol && !stocklessCarbine) ? 250.0 : 280.0;
                double fShoveEff = shoveCap * Math.Tanh(fExcess / shoveCap);
                torsoRockVelP += (fShoveEff / 145.0) * stanceRockScale;
                if (!unstockedPistol && !stocklessCarbine && _vz > 0.0)
                {
                    sightHopDrive = Math.Min(0.11, (fShoveEff / shoveCap) * 0.070 * SafeMath.Clamp(stanceYieldMult, 0.12, 1.65)) * vertScale;
                }
            }
        }
        torsoRockVelP *= vertScale;

        // Anticipatory sustained-burst shoulder effort resists positive muzzle rise and relaxes cleanly on trigger release
        // (unified across stocked and stockless builds; driven by position-only tauElasticP/tauElasticY).
        const double activeSpringGain = 0.20;
        const double activeDampGain = 0.10;
        double targetActiveP = (Math.Max(0.0, tauElasticP) * activeSpringGain + cP * activeDampGain * Math.Max(0.0, _vpitch)) * physActiveGain;
        double targetActiveY = (tauElasticY * 0.24) * physActiveGain;
        double effortTau = targetActiveP >= _activePitchEffort ? 0.075 : 0.032;
        _activePitchEffort += (targetActiveP - _activePitchEffort) * (h / effortTau);
        _activeYawEffort += (targetActiveY - _activeYawEffort) * (h / 0.055);

        double az = (fz - kZ * _z - cZ * _vz) / mEff;
        _vz += az * h;
        _z += _vz * h;

        const double maxTorsoRateRadPerS = 8.0; // FPS-invariant anatomical torso angular velocity ceiling (~458 deg/s)
        double ap = (tp - tauElasticP - tauReturnP - cP * _vpitch - _activePitchEffort) / iP;
        _vpitch += ap * h;
        double netTorsoVelP = SafeMath.Clamp(torsoVelP + torsoRockVelP, -maxTorsoRateRadPerS, maxTorsoRateRadPerS);
        double dTorsoP = netTorsoVelP * h;
        _torsoPitch += dTorsoP;
        _uncompPitch += dTorsoP;
        physYieldP += dTorsoP;
        _pitch += (_vpitch - torsoVelP) * h;

        // Critically damped cheek-weld optic sight-hop transient (omega_n = 20 rad/s, zeta = 1.0 -> zero ringing/leak)
        const double kHop = 400.0;
        const double cHop = 2.0 * 1.0 * 20.0;
        double aHop = sightHopDrive * kHop - kHop * _sightHop - cHop * _vsightHop;
        _vsightHop += aHop * h;
        _sightHop += _vsightHop * h;

        double ay = (ty - tauElasticY - tauReturnY - cY * _vyaw - _activeYawEffort) / iY;
        _vyaw += ay * h;
        double netTorsoVelY = SafeMath.Clamp(torsoVelY, -maxTorsoRateRadPerS, maxTorsoRateRadPerS);
        double dTorsoY = netTorsoVelY * h;
        _torsoYaw += dTorsoY;
        _uncompYaw += dTorsoY;
        physYieldY += dTorsoY;
        _yaw += (_vyaw - torsoVelY) * h;

        double ar = (tr - kR0 * _roll - cR * _vroll) / iR;
        _vroll += ar * h;
        _roll += _vroll * h;

        // First-principles critically-damped viscoelastic cheek-weld + muzzle-blast head transient shock:
        // Driven by rearward stock velocity into the cheekbone (nonlinear viscoelastic soft-tissue impact, zero-mean
        // on sustained auto bursts -> immune to 1075 RPM blowback resonant stacking!) + Stage-1 gas blast overpressure.
        double mountDamp = 1.06 - 0.16 * (sightRec - 0.85) / 0.40;
        double vzPos = Math.Max(0.0, _vz);
        double stockVelDrive = vzPos * (1.0 + 0.55 * vzPos) * 0.068 * s.CheekShockFactor * liveArm.CheekShockMult;
        double blastDrive = (f1 * s.GasFraction * s.BlastConcussion) * 0.0000145;
        double shockDrive = (stockVelDrive + blastDrive) * mountDamp;
        const double kSh = 784.0;
        const double cSh = 2.0 * 1.0 * 28.0; // Critically damped (zeta = 1.0, zero ringing/stacking!)
        double aSh = shockDrive * 960.0 - kSh * _shock - cSh * _vshock;
        _vshock += aSh * h;
        _shock += _vshock * h;

        // =========================================================================
        // PART B: STRICTLY UNCOUPLED GAMEPLAY / CONTROL ASSISTS
        // =========================================================================
        double autoComp = SafeMath.Clamp(Assists.InBurstAutoComp, 0.0, 1.0);
        bool inActiveBurst = isTriggerHeld || (_burstShotCount >= 2 && _timeSinceLastShot <= 0.12);
        if (inActiveBurst && activeGain > 0.0 && autoComp > 0.001)
        {
            double compRate = 4.2 * autoComp * activeGain * torsoBrace * effErgoFactor;
            double decayP = 1.0 - Math.Exp(-compRate * h);
            double decayY = 1.0 - Math.Exp(-compRate * 0.45 * h);
            if (_uncompPitch > 0.0)
            {
                double sp = _uncompPitch * decayP;
                _torsoPitch -= sp;
                _uncompPitch -= sp;
                autoCompP += sp;
            }
            if (Math.Abs(_uncompYaw) > 1e-6)
            {
                double sy = _uncompYaw * decayY;
                _torsoYaw -= sy;
                _uncompYaw -= sy;
                autoCompY += sy;
            }
        }

        double autoRec = SafeMath.Clamp(Assists.AutoRecovery, 0.0, 1.0);
        if (!isTriggerHeld && _timeSinceLastShot > 0.12)
        {
            if (autoRec > 0.001)
            {
                double recRate = (7.2 * autoRec) * effErgoFactor * sightRec * (0.75 + 0.25 * kM);
                double decayP = 1.0 - Math.Exp(-recRate * h);
                double decayY = 1.0 - Math.Exp(-recRate * 0.85 * h);
                if (Math.Abs(_uncompPitch) > 1e-6)
                {
                    double sp = _uncompPitch * decayP;
                    _torsoPitch -= sp;
                    _uncompPitch -= sp;
                    autoRecP += sp;
                }
                if (Math.Abs(_uncompYaw) > 1e-6)
                {
                    double sy = _uncompYaw * decayY;
                    _torsoYaw -= sy;
                    _uncompYaw -= sy;
                    autoRecY += sy;
                }
            }
            else
            {
                // Pure CS mode (AutoRecovery == 0): absorb settled torso climb into _aimPitch/_aimYaw
                // while keeping _torsoPitch == _uncompPitch invariant. At CamScale == 1.0, camera delta is
                // identically (-fp)*1.0 + fp == 0.0 (zero camera motion, zero hand motion), while cleanly
                // returning _torsoPitch/_uncompPitch to 0 so live preset switches never yank aim.
                double alignDecay = 1.0 - Math.Exp(-6.0 * h);
                double fp = _torsoPitch * alignDecay;
                double fy = _torsoYaw * alignDecay;
                _aimPitch += fp;
                _torsoPitch -= fp;
                _uncompPitch -= _uncompPitch * alignDecay;
                alignCamP += fp;
                _aimYaw += fy;
                _torsoYaw -= fy;
                _uncompYaw -= _uncompYaw * alignDecay;
                alignCamY += fy;
            }
        }
    }
}
