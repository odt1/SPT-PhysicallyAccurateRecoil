using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Layers 2-4: Zero-allocation, FPS-invariant (240 Hz) velocity-space Burgers biomechanical
/// recoil engine + strictly uncoupled gameplay/camera assists.
/// </summary>
public sealed class RecoilSimulator
{
    public const double SubstepDt = 1.0 / 240.0;
    private const int MaxPulses = 64;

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

    // Part A: True Physics transient cheek-weld / blast head shock
    private double _shock;
    private double _vshock;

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
    private double _timeSinceLastShot = 999.0;
    private int _burstShotCount;
    private double _activePitchEffort;
    private double _activeYawEffort;

    // Last diagnostics (zero-allocation per-step / per-filter telemetry for Debug HUD Visualizer)
    public double LastForceZ { get; private set; }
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

    public bool StrictSandboxParity { get; set; }

    public RecoilSimulator(
        WeaponArchetype? archetype = null,
        AmmoPhysicsInput? ammo = null,
        WeaponModInput? mods = null,
        PhysicsOperatorState? op = null,
        GameAssistConfig? assists = null,
        AdvancedMultipliers? multipliers = null,
        int seed = 42,
        bool strictSandboxParity = false)
    {
        Archetype = archetype ?? new WeaponArchetype();
        Ammo = ammo ?? new AmmoPhysicsInput();
        Mods = mods ?? new WeaponModInput();
        Operator = op ?? new PhysicsOperatorState();
        Assists = assists ?? new GameAssistConfig();
        Multipliers = multipliers ?? new AdvancedMultipliers();
        StrictSandboxParity = strictSandboxParity;
        _rng = new Random(seed);
        Snapshot = PhysicsSynthesizer.Synthesize(Archetype, Ammo, Mods, Multipliers, StrictSandboxParity);
        Reset();
    }

    public double CamPitchViewRad => _aimPitch + _torsoPitch * SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0);
    public double CamYawViewRad => _aimYaw + _torsoYaw * SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0);
    public double HandPitchViewRad => _pitch + _torsoPitch * (1.0 - SafeMath.Clamp(Assists.CameraClimbScale, 0.0, 1.0));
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
        if (SafeMath.IsFinite(clippedPitchUpDeg) && Math.Abs(clippedPitchUpDeg) > 1e-6)
        {
            double rad = clippedPitchUpDeg * SafeMath.DegToRad;
            _torsoPitch = AdjustTowardZero(_torsoPitch, rad);
            _uncompPitch = AdjustTowardZero(_uncompPitch, rad);
        }
        if (SafeMath.IsFinite(clippedYawRightDeg) && Math.Abs(clippedYawRightDeg) > 1e-6)
        {
            double rad = clippedYawRightDeg * SafeMath.DegToRad;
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
        Snapshot = PhysicsSynthesizer.Synthesize(Archetype, Ammo, Mods, Multipliers, StrictSandboxParity);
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

        _torsoPitch = 0.0; _torsoYaw = 0.0;
        _aimPitch = 0.0; _aimYaw = 0.0;
        _uncompPitch = 0.0; _uncompYaw = 0.0;

        _firingActiveTime = 0.0;
        _timeSinceLastShot = 999.0;
        _burstShotCount = 0;
        _activePitchEffort = 0.0;
        _activeYawEffort = 0.0;
        LastForceZ = 0.0;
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
        _torsoPitch = 0.0; _torsoYaw = 0.0;
        _uncompPitch = 0.0; _uncompYaw = 0.0;
        _firingActiveTime = 0.0;
        _timeSinceLastShot = 999.0;
        _burstShotCount = 0;
        _activePitchEffort = 0.0;
        _activeYawEffort = 0.0;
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
        if (StrictSandboxParity)
        {
            switch (Operator.Stance)
            {
                case Stance.Crouched:
                    mM = 1.30; kM = 1.32; cM = 1.24; yM = 0.65;
                    break;
                case Stance.Prone:
                    mM = 1.85; kM = 1.90; cM = 1.62; yM = 0.38;
                    break;
                case Stance.Mounted:
                    mM = 2.60; kM = 2.75; cM = 2.05; yM = 0.25;
                    break;
                case Stance.BipodLoaded:
                    mM = 3.40; kM = 3.50; cM = 2.50; yM = 0.14;
                    break;
                case Stance.BipodUnloaded:
                    mM = 2.20; kM = 2.20; cM = 1.08; yM = 0.36;
                    break;
                default: // Standing
                    mM = 1.00; kM = 1.00; cM = 1.00; yM = 1.00;
                    break;
            }

            if (!Operator.Ads)
            {
                mM *= 0.72; kM *= 0.74; cM *= 0.80; yM *= 1.25;
            }
            if (Operator.Moving)
            {
                mM *= 0.84; kM *= 0.78; cM *= 0.82; yM *= 1.28;
            }
            if (Operator.ArmInjured)
            {
                kM *= 0.64; cM *= 0.66; yM *= 1.35;
            }
            double stP = SafeMath.FiniteClamp(Operator.Stamina, 0.0, 1.0, 1.0);
            kM *= 0.60 + 0.40 * stP;
            cM *= 0.68 + 0.32 * stP;
            yM *= 1.30 - 0.30 * stP;
            return;
        }

        // Live biomechanical stance factors: cM is a pure damping-ratio multiplier (since
        // 2*zeta*sqrt(k*m) ALREADY scales damping with sqrt(kM*mM)), keeping Prone/Mounted/Bipod
        // crisp and critically damped instead of sluggishly overdamped.
        double stanceScale = SafeMath.FiniteClamp(Multipliers.StanceBonusScale, 0.0, 2.0, 1.0);
        double hipScale = SafeMath.FiniteClamp(Multipliers.HipfirePenaltyScale, 0.0, 2.0, 1.0);
        double moveScale = SafeMath.FiniteClamp(Multipliers.MovementPenaltyScale, 0.0, 2.0, 1.0);

        switch (Operator.Stance)
        {
            case Stance.Crouched:
                mM = 1.30; kM = 1.32; cM = 1.05; yM = 0.74;
                break;
            case Stance.Prone:
                mM = 1.85; kM = 1.90; cM = 1.12; yM = 0.42;
                break;
            case Stance.Mounted:
                mM = 2.60; kM = 2.75; cM = 1.18; yM = 0.28;
                break;
            case Stance.BipodLoaded:
                mM = 3.40; kM = 3.50; cM = 1.22; yM = 0.16;
                break;
            case Stance.BipodUnloaded:
                mM = 2.20; kM = 2.20; cM = 0.78; yM = 0.38;
                break;
            default: // Standing
                mM = 1.00; kM = 1.00; cM = 1.00; yM = 1.00;
                break;
        }
        if (Math.Abs(stanceScale - 1.0) > 1e-4 && Operator.Stance != Stance.Standing)
        {
            mM = SafeMath.Clamp(1.0 + (mM - 1.0) * stanceScale, 0.60, 5.0);
            kM = SafeMath.Clamp(1.0 + (kM - 1.0) * stanceScale, 0.60, 5.0);
            cM = SafeMath.Clamp(1.0 + (cM - 1.0) * stanceScale, 0.60, 1.8);
            yM = SafeMath.Clamp(1.0 + (yM - 1.0) * stanceScale, 0.08, 1.6);
        }

        if (!Operator.Ads)
        {
            mM *= SafeMath.Clamp(1.0 - 0.28 * hipScale, 0.45, 1.0);
            kM *= SafeMath.Clamp(1.0 - 0.26 * hipScale, 0.45, 1.0);
            cM *= SafeMath.Clamp(1.0 - 0.10 * hipScale, 0.70, 1.0);
            yM *= SafeMath.Clamp(1.0 + 0.22 * hipScale, 1.0, 1.65);
        }
        double moveFactor = SafeMath.FiniteClamp(Operator.MoveSpeedFactor, 0.0, 1.0, 0.0);
        if (moveFactor > 0.01)
        {
            double mv = moveFactor * moveScale;
            double fwdNorm = SafeMath.FiniteClamp(Operator.MoveForwardFactor, -1.0, 1.0, 0.0);
            double fwdMag = Math.Max(0.0, fwdNorm);
            double backMag = Math.Max(0.0, -fwdNorm);

            // Directional walking biomechanics:
            //   - Advancing forward (fwdMag): forward torso lean slightly improves pitch bracing vs neutral walk.
            //   - Backpedaling (backMag): weight over heels + recoil pushing WITH backward stride increases yield!
            double dirYieldAdj = 1.0 + (0.26 * backMag - 0.12 * fwdMag) * moveScale;
            double dirBraceAdj = 1.0 - 0.10 * backMag * moveScale;

            mM *= SafeMath.Clamp((1.0 - 0.18 * mv) * dirBraceAdj, 0.48, 1.0);
            kM *= SafeMath.Clamp((1.0 - 0.24 * mv) * dirBraceAdj, 0.42, 1.0);
            cM *= SafeMath.Clamp(1.0 - 0.10 * mv, 0.72, 1.0);
            yM *= SafeMath.Clamp((1.0 + 0.28 * mv) * dirYieldAdj, 1.0, 2.05);
        }
        if (Operator.IsAirborne)
        {
            // No ground reaction force while jumping/falling: shoulder & legs cannot brace recoil.
            mM *= SafeMath.Clamp(1.0 - 0.36 * Math.Max(0.5, moveScale), 0.40, 1.0);
            kM *= SafeMath.Clamp(1.0 - 0.40 * Math.Max(0.5, moveScale), 0.38, 1.0);
            cM *= SafeMath.Clamp(1.0 - 0.18 * Math.Max(0.5, moveScale), 0.65, 1.0);
            yM *= SafeMath.Clamp(1.0 + 0.45 * Math.Max(0.5, moveScale), 1.0, 2.00);
        }
        if (Operator.IsBlindfiring)
        {
            // One-handed / extended overhead or around-corner blindfire breaks shoulder anchor completely.
            mM *= 0.58;
            kM *= 0.52;
            cM *= 0.78;
            yM *= 1.42;
        }
        if (Operator.ArmInjured)
        {
            kM *= 0.64; cM *= 0.82; yM *= 1.35;
        }
        double st = SafeMath.FiniteClamp(Operator.Stamina, 0.0, 1.0, 1.0);
        kM *= 0.60 + 0.40 * st;
        cM *= 0.84 + 0.16 * st;
        yM *= 1.30 - 0.30 * st;

        // Posture-gated standing balance, gravitational cantilever load, and off-axis rail clutter:
        //   Standing = 1.0 (full gravity load on support arm)
        //   Crouched = 0.45 (elbow braced against knee/torso)
        //   Prone / Mounted / Bipod = 0.0 (ground/barricade carries gravity -> full Newtonian M & I_p win!)
        double gravSupport = Operator.Stance switch
        {
            Stance.Standing => 1.0,
            Stance.Crouched => 0.45,
            _ => 0.0,
        };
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
            // Even when braced prone/mounted, severe rail crowding still slightly hinders handguard grip wrap.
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
        if (_timeSinceLastShot > 0.22)
            _burstShotCount = 1;
        else
            _burstShotCount++;
        _timeSinceLastShot = 0.0;

        WeaponPhysicsSnapshot s = Snapshot;
        GetSkillFactors(out double yawDisc, out _, out _, out _, out _, out _);

        double vertScale = SafeMath.FiniteClamp(Multipliers.VerticalClimbScale, 0.05, 3.0, 1.0);
        double yawScale = SafeMath.FiniteClamp(Multipliers.HorizontalYawScale, 0.0, 3.0, 1.0);
        double jitterScale = StrictSandboxParity ? 1.0 : SafeMath.FiniteClamp(Multipliers.HorizontalJitterScale, 0.0, 2.5, 1.0);
        double driftScale = StrictSandboxParity ? 1.0 : SafeMath.FiniteClamp(Multipliers.ShoulderDriftScale, 0.0, 2.5, 1.0);
        double bcgChatterScale = StrictSandboxParity ? 1.0 : SafeMath.FiniteClamp(Multipliers.BcgChatterScale, 0.0, 2.5, 1.0);
        double unanchPen = SafeMath.FiniteClamp(Multipliers.UnanchoredYawPenalty, 0.0, 2.5, 1.15);
        double gripShiftMax = SafeMath.FiniteClamp(Multipliers.RapidFireGripShift, 0.0, 2.5, 0.95);

        double shotVar = 1.0 + NextGaussian() * 0.025;
        double pTot = s.TotalImpulseNs * shotVar * strength;

        double pS1;
        double pS2;
        double pS3;
        double pBcgUsed = 0.0;
        if (s.BcgImpulseNs > 0.0)
        {
            double maxBcgFrac = Archetype.Action == ActionType.StraightBlowback && !StrictSandboxParity ? 0.88 : 0.78;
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

        // Left-shoulder stance mirrors shoulder lateral bias cleanly
        double shoulderSign = Operator.LeftStance ? -1.0 : 1.0;

        // Lack of shoulder anchor (bare pistols / folded stocks) and firing while muzzle is still deflected
        // (rapid bursts / 1200 RPM machine pistols) naturally increase horizontal grip-shift dispersion.
        bool unstockedPistol = Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        bool stocklessCarbine = !Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        double unanchoredYawMult;
        double rapidGripShift;
        if (StrictSandboxParity)
        {
            unanchoredYawMult = 1.0 + unanchPen * (1.0 - s.StockCoupling);
            rapidGripShift = 1.0 + Math.Min(gripShiftMax, Math.Abs(_pitch) * 18.0);
        }
        else if (unstockedPistol)
        {
            // Locked two-hand pistol triangle resists sideways scatter far better than an unanchored rifle,
            // and 2-5 deg wrist pitch is normal rather than rapid-fire loss of grip.
            unanchoredYawMult = 1.0 + unanchPen * 0.35;
            rapidGripShift = 1.0 + Math.Min(gripShiftMax * 0.65, Math.Abs(_pitch) * 5.5);
        }
        else if (stocklessCarbine)
        {
            // Two-handed stockless/folded carbines wobble noticeably more laterally without 4x explosion.
            unanchoredYawMult = 1.0 + unanchPen * 0.68;
            rapidGripShift = 1.0 + Math.Min(gripShiftMax * 0.85, Math.Abs(_pitch) * 9.0);
        }
        else
        {
            unanchoredYawMult = 1.0 + unanchPen * (1.0 - s.StockCoupling);
            rapidGripShift = 1.0 + Math.Min(gripShiftMax, Math.Abs(_pitch) * 18.0);
        }
        double effYawDisc = yawDisc * unanchoredYawMult * rapidGripShift * s.GripYawJitterMult;
        if (!StrictSandboxParity)
        {
            TwoArmEvaluation liveArm = SupportArmBiomechanics.EvaluatePosture(
                in s.ArmRig, Operator.LeftStance, Operator.Ads,
                Operator.HasLiveSupportHand, Operator.LiveSupportReachM, Operator.LiveSupportDropBelowBoreM);
            effYawDisc *= liveArm.YawScatterMult;
            double hipScale = SafeMath.FiniteClamp(Multipliers.HipfirePenaltyScale, 0.0, 2.0, 1.0);
            double moveScale = SafeMath.FiniteClamp(Multipliers.MovementPenaltyScale, 0.0, 2.0, 1.0);
            // Clean, laser-independent lateral scatter when firing out of ADS, moving, airborne, blindfiring,
            // or muscling a heavy/front-cluttered rifle standing offhand.
            if (!Operator.Ads)
                effYawDisc *= SafeMath.Clamp(1.0 + 0.24 * hipScale, 1.0, 1.65);
            double mv = SafeMath.FiniteClamp(Operator.MoveSpeedFactor, 0.0, 1.0, 0.0);
            if (mv > 0.01)
            {
                double strafeMag = Math.Abs(SafeMath.FiniteClamp(Operator.MoveStrafeFactor, -1.0, 1.0, 0.0));
                effYawDisc *= SafeMath.Clamp(1.0 + (0.20 * mv + 0.28 * strafeMag) * moveScale, 1.0, 1.75);
            }
            if (Operator.IsAirborne)
                effYawDisc *= 1.45;
            if (Operator.IsBlindfiring)
                effYawDisc *= 1.55;

            double gravSupport = Operator.Stance == Stance.Standing ? 1.0 : (Operator.Stance == Stance.Crouched ? 0.45 : 0.0);
            if (gravSupport > 0.0 && (s.StandingOverload > 1e-4 || s.RailClutterLoad > 1e-4 || s.TopHeavyLoad > 1e-4))
            {
                effYawDisc *= SafeMath.Clamp(
                    1.0 + (s.StandingOverload * 0.65 + s.RailClutterLoad * 0.65 + s.TopHeavyLoad * 0.55) * gravSupport,
                    1.0, 2.35);
            }
        }
        double rollStab = s.GripRollStabilityMult;
        if (!StrictSandboxParity && (s.RailClutterLoad > 1e-4 || s.TopHeavyLoad > 1e-4 || s.KeelStabilityBonus > 1e-4))
        {
            // Top-heavy high-CoM stacks & side-rail bulk whip roll offhand; below-bore keel mass calms roll!
            double rollPosture = Operator.Stance == Stance.Standing ? 1.0 : (Operator.Stance == Stance.Crouched ? 0.5 : 0.2);
            double rollMult = 1.0 + (s.RailClutterLoad * 0.90 + s.TopHeavyLoad * 0.95) * rollPosture - s.KeelStabilityBonus * 0.70;
            rollStab *= SafeMath.Clamp(rollMult, 0.65, 2.50);
        }

        // Receiver cant angle (e.g. -45 deg right-rail canted red dot): EFT applies _scopeRotation AFTER
        // HandRotationRecoil, so rotating bore-plane pitch/yaw torques by ReceiverCantRad keeps both viewmodel
        // flip and camera climb aligned along the canted receiver's actual bore-to-stock plane.
        double cantRad = StrictSandboxParity
            ? 0.0
            : SafeMath.FiniteClamp(Operator.ReceiverCantRad, -1.05, 1.05, 0.0);
        bool hasCant = Math.Abs(cantRad) > 0.03;
        double cantCos = hasCant ? Math.Cos(cantRad) : 1.0;
        double cantSin = hasCant ? Math.Sin(cantRad) : 0.0;

        // Asymmetric side-load roll impulse: off-center mass (e.g. M249 left ammo box, folded side stock,
        // or stacked side-rail lights) resists upward muzzle acceleration off-center, twisting the receiver.
        double asymRollImpulse = (!StrictSandboxParity && Math.Abs(s.ComXMeters) > 0.0005)
            ? (pTot * s.ComXMeters * 0.22)
            : 0.0;

        // Stage 1: Bullet + Propellant Gas (strict angular momentum conservation in live mode!)
        // When an internal carrier/piston accelerates rearward to pBcg at height BcgPitchLeverM,
        // Newton's 3rd Law applies an equal forward reaction -pBcg at BcgPitchLeverM, so
        // Stage 1 + Stage 2 + Stage 3 angular impulse sums identically to pTot * BoreOffsetM - CompTorque!
        double rawTau1 = StrictSandboxParity
            ? (pS1 * s.BoreOffsetM)
            : (pTot * s.BoreOffsetM - pBcgUsed * s.BcgPitchLeverM);
        double gunPitch1 = (rawTau1 - s.CompTorqueNms * shotVar * strength) * vertScale;
        // Conserve lateral shoulder-pocket angular momentum cleanly in live mode (total = 0.55 * pTot * ShoulderLateralM)
        // AND keep Stage 1 grip scatter proportional to total cartridge impulse (not pTot - pBcg) so softening bolt-carrier
        // slam (Adjustable Gas Block, Hydraulic Buffer, Balanced Action, Bolt Action) NEVER shifts phantom drift or scatter into Stage 1!
        double jitRef1 = StrictSandboxParity ? pS1 : (0.76 * pTot);
        double jitCoef1 = StrictSandboxParity ? 0.011 : 0.010;
        double jitCoef2 = StrictSandboxParity ? 0.013 : 0.014;
        double yawBias = StrictSandboxParity
            ? (shoulderSign * pS1 * s.ShoulderLateralM * 0.65 * driftScale)
            : (shoulderSign * pTot * s.ShoulderLateralM * 0.34 * driftScale + pTot * s.AsymYawLeverM);
        double yawJitter = NextGaussian() * jitRef1 * jitCoef1 * effYawDisc * jitterScale;
        double gunYaw1 = (yawBias + yawJitter) * yawScale;
        double tauPitch1 = hasCant ? (gunPitch1 * cantCos - gunYaw1 * cantSin) : gunPitch1;
        double tauYaw1 = hasCant ? (gunPitch1 * cantSin + gunYaw1 * cantCos) : gunYaw1;
        double tauRoll1 = (s.RiflingRollImpulseNms * shotVar * strength + asymRollImpulse
            + NextGaussian() * jitRef1 * 0.0022 * unanchoredYawMult * jitterScale) * rollStab;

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

        // Stage 2 + Stage 3: Reciprocating BCG sharing exact same BcgPitchLeverM (zero phantom spring torque!)
        if (pS2 > 0.0)
        {
            double bcgLever = s.BcgPitchLeverM;
            double chatter = s.BcgChatterMult * bcgChatterScale;
            double gunPitch2 = pS2 * bcgLever * vertScale;
            double yawBias2 = StrictSandboxParity
                ? (shoulderSign * pS2 * s.ShoulderLateralM * 0.40 * driftScale)
                : (shoulderSign * pTot * s.ShoulderLateralM * 0.13 * driftScale);
            double gunYaw2 = (yawBias2 + NextGaussian() * pS2 * jitCoef2 * effYawDisc * jitterScale * chatter) * yawScale;
            double tauPitch2 = hasCant ? (gunPitch2 * cantCos - gunYaw2 * cantSin) : gunPitch2;
            double tauYaw2 = hasCant ? (gunPitch2 * cantSin + gunYaw2 * cantCos) : gunYaw2;
            double tauRoll2 = NextGaussian() * pS2 * 0.0032 * unanchoredYawMult * rollStab * chatter;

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
                double gunYaw3 = NextGaussian() * Math.Abs(pS3) * 0.005 * effYawDisc * jitterScale * chatter * yawScale;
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
        if (!isTriggerHeld && IsIdle() && _firingActiveTime <= 0.0
            && Math.Abs(_activePitchEffort) < 1e-7 && Math.Abs(_activeYawEffort) < 1e-7)
        {
            SimTime += clampedDt;
            _timeSinceLastShot = Math.Min(999.0, _timeSinceLastShot + clampedDt);
            if (_timeSinceLastShot > 0.18)
                _burstShotCount = 0;
            _accumDt = 0.0;
            LastForceZ = 0.0;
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
            || !SafeMath.IsFinite(_torsoPitch) || !SafeMath.IsFinite(_torsoYaw)
            || !SafeMath.IsFinite(_uncompPitch) || !SafeMath.IsFinite(_uncompYaw)
            || !SafeMath.IsFinite(_activePitchEffort) || !SafeMath.IsFinite(_activeYawEffort))
        {
            ClearTransientState();
            return default;
        }

        double deltaCamP = ((_torsoPitch - startTorsoP) * camScale + alignCamP) * SafeMath.RadToDeg;
        double deltaCamY = ((_torsoYaw - startTorsoY) * camScale + alignCamY) * SafeMath.RadToDeg;

        // Safety clamp on per-tick camera delta (never snap camera wildly on extreme modded ammo)
        deltaCamP = SafeMath.Clamp(deltaCamP, -12.0, 12.0);
        deltaCamY = SafeMath.Clamp(deltaCamY, -12.0, 12.0);

        double shockScale = SafeMath.FiniteClamp(Multipliers.CheekShockScale, 0.0, 2.5, 1.0);
        double kickZScale = SafeMath.FiniteClamp(Multipliers.KickBackZScale, 0.0, 3.0, 1.0);
        double visZGain = SafeMath.FiniteClamp(Multipliers.VisualKickBackGain, 0.5, 4.0, 1.5);

        return new SimOutput(
            handPosZMeters: SafeMath.Clamp(_z * visZGain * kickZScale, -0.05, 0.16),
            handPitchDeg: SafeMath.Clamp(HandPitchViewRad * SafeMath.RadToDeg, -25.0, 45.0),
            handYawDeg: SafeMath.Clamp(HandYawViewRad * SafeMath.RadToDeg, -30.0, 30.0),
            handRollDeg: SafeMath.Clamp(_roll * SafeMath.RadToDeg, -25.0, 25.0),
            deltaCamPitchDeg: deltaCamP,
            deltaCamYawDeg: deltaCamY,
            cheekShockDeg: SafeMath.Clamp(_shock * SafeMath.RadToDeg * shockScale, -10.0, 14.0),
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

        // Clamped reaction readiness timer (strictly immune on lone Shot 1 and never leaks across pauses)
        double maxReady = delayS + 0.14;
        if (!isTriggerHeld && _timeSinceLastShot > 0.18)
            _burstShotCount = 0;

        if (isTriggerHeld || (_burstShotCount >= 2 && _timeSinceLastShot < 0.16))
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
        GetStanceFactors(out double mM, out double kM, out double cM, out double yM);

        double ergoHalf = SafeMath.FiniteClamp(Multipliers.ErgoInfluenceHalfSpan, 0.0, 0.40, 0.04);
        double baseErgo = SafeMath.FiniteClamp(Mods.TotalErgonomics, 0.0, 100.0, 50.0);
        double effErgo = SafeMath.Clamp(baseErgo + ergoBonus, 0.0, 100.0);
        double effErgoFactor = (1.0 - ergoHalf) + (effErgo / 100.0) * (2.0 * ergoHalf);

        bool unstockedPistol = Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        bool stocklessCarbine = !Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        double pistolArmI = StrictSandboxParity
            ? 0.085
            : SafeMath.FiniteClamp(Multipliers.PistolForearmInertia, 0.012, 0.140, 0.036);

        double mEff;
        double armPitchInertia;
        double armYawInertia;
        double kZ0;
        double kP0;
        double kY0;

        // Live two-arm biomechanics for current Shoulder (Right / Left Swapped) & Aim (ADS / Hip-Fire):
        // Snapshot.HandLeverage already includes baseline Right-ADS CombinedLeverageMult, so compute exact
        // live ratio when the player switches to LeftStance, Hip-Fire, or a posture-repositioned animated hold
        // (e.g. PKM Hip-Fire top carry handle vs ADS rear-stock cradle).
        TwoArmEvaluation liveArm = StrictSandboxParity
            ? TwoArmEvaluation.Neutral
            : SupportArmBiomechanics.EvaluatePosture(
                in s.ArmRig, Operator.LeftStance, Operator.Ads,
                Operator.HasLiveSupportHand, Operator.LiveSupportReachM, Operator.LiveSupportDropBelowBoreM);
        double baseCombLev = Math.Max(0.25, s.SupportArm.LeverageEfficiency * s.FiringArm.LeverageEfficiency);
        double liveArmLevRatio = StrictSandboxParity ? 1.0 : (liveArm.CombinedLeverageMult / baseCombLev);
        double liveReachRatio = 1.0;
        if (!StrictSandboxParity && Operator.HasLiveSupportHand && !unstockedPistol)
        {
            double muzzleAheadM = Math.Max(0.14, s.MuzzleDistM - s.EffectiveLopM);
            double refReachM = SafeMath.Clamp(muzzleAheadM * 0.58, 0.10, 0.28);
            double bullpupShift = (Archetype.IsBullpup && s.ActiveStockType != StockType.FoldedOrNone && refReachM > 0.20) ? 0.05 : 0.0;
            double reachHalf = SafeMath.FiniteClamp(Multipliers.ReachInfluenceHalfSpan, 0.0, 0.40, 0.15);
            double baseReachFactor = SafeMath.Clamp((s.EffectiveHandguardReachM + bullpupShift) / refReachM, 1.0 - reachHalf, 1.0 + reachHalf);
            double clampedLiveReach = SafeMath.Clamp(Operator.LiveSupportReachM, 0.04, 0.56);
            // Deep rear-stock penalty applies only when the support hand actually moves behind/onto the grip/stock (< 6 cm),
            // never to compact front handholds like a P90 (~10 cm).
            double rearFloor = clampedLiveReach < 0.06
                ? Math.Max(0.55, 1.0 - reachHalf * 2.2)
                : (1.0 - reachHalf);
            double liveReachFactor = SafeMath.Clamp((clampedLiveReach + bullpupShift) / refReachM, rearFloor, 1.0 + reachHalf);
            liveReachRatio = SafeMath.Clamp(liveReachFactor / Math.Max(0.40, baseReachFactor), 0.62, 1.38);
        }
        bool isSupportedStance = Operator.Stance == Stance.Prone
            || Operator.Stance == Stance.Mounted
            || Operator.Stance == Stance.BipodLoaded
            || Operator.Stance == Stance.BipodUnloaded;
        double supportedLopBoost = (!StrictSandboxParity && isSupportedStance)
            ? (1.0 + liveArm.Right.SupportedStabilityBonus)
            : 1.0;

        // Live mode separates vertical pitch leverage (Vertical grips) from horizontal yaw leverage
        // (Angled / Canted45 grips) and keeps global Ergonomics focused on sight settling & lateral steadiness
        // rather than overpowering heavy recoil furniture on vertical climb.
        double ergoPitchFactor = StrictSandboxParity ? effErgoFactor : (1.0 + (effErgoFactor - 1.0) * 0.35);
        double ctrlPitch = s.HandLeverage * liveArmLevRatio * liveReachRatio * supportedLopBoost * ergoPitchFactor * kM * gripLock;
        double ctrlYaw = s.HandLeverageYaw * liveArmLevRatio * liveReachRatio * supportedLopBoost * effErgoFactor * kM * gripLock;

        // Impulse-driven wrist/arm breakaway for high-power hand cannons (>5.2 N*s: .357/.44/.50 AE/RSh-12)
        // and stockless full-power rifles/shotguns (>6.2 N*s: sawed-off 7.62x54R Obrez, sawed-off 12ga MP-43).
        // Service pistols (9mm/5.7/.45) and subsonic stockless carbines (SR-3M 5.6 N*s) remain at 0.0!
        double magnumBreakaway = (unstockedPistol && !StrictSandboxParity)
            ? SafeMath.Clamp((s.TotalImpulseNs - 5.2) / 5.0, 0.0, 1.0)
            : 0.0;
        double stocklessBreakaway = (stocklessCarbine && !StrictSandboxParity)
            ? SafeMath.Clamp((s.TotalImpulseNs - 6.2) / 5.2, 0.0, 1.0)
            : 0.0;
        // Rigid-breech high-energy BoltAction single-shot punch (>7.0 J: 7.62x54R Mosin, .308 M700, .338 AXMC, 12ga pump):
        // zero gas bleed and zero recoil-spring buffer deliver 100% of energy in one rigid 2.5 ms hammer blow.
        double boltEnergyBreakaway = (!unstockedPistol && !stocklessCarbine && !StrictSandboxParity
            && Archetype.Action == ActionType.BoltAction)
            ? SafeMath.Clamp((s.FreeRecoilEnergyJ - 7.0) / 8.5, 0.0, 1.0)
            : 0.0;
        double boltStanceFactor = Operator.Stance switch
        {
            Stance.Standing => 1.0,
            Stance.Crouched => 0.65,
            _ => 0.20,
        };
        double effBoltBreak = boltEnergyBreakaway * boltStanceFactor;

        if (StrictSandboxParity)
        {
            mEff = s.WeaponMassKg + (1.6 + 5.2 * s.StockCoupling) * mM;
            armPitchInertia = unstockedPistol ? pistolArmI : (0.04 + 0.14 * s.StockCoupling);
            armYawInertia = unstockedPistol ? pistolArmI : (0.04 + 0.13 * s.StockCoupling);
            kZ0 = (620.0 + 1150.0 * s.StockCoupling) * kM * torsoBrace;
            kP0 = (26.0 + 50.0 * s.StockCoupling) * ctrlPitch;
            kY0 = (24.0 + 46.0 * s.StockCoupling) * ctrlYaw;
        }
        else if (unstockedPistol)
        {
            // Two-handed thumbs-forward pistol hold: wrist flexes crisply in pitch (pistolArmI),
            // while locked arms resist rearward linear punch (kZ0) and sideways yaw (armYawInertia) much more firmly.
            // Heavy magnum cannons (>5.2 N*s) break through wrist pitch lock cleanly.
            mEff = s.WeaponMassKg + (2.5 - 0.45 * magnumBreakaway) * mM;
            armPitchInertia = pistolArmI * (1.0 - 0.18 * magnumBreakaway);
            armYawInertia = Math.Max(pistolArmI * 2.5, 0.090);
            kZ0 = (2050.0 - 300.0 * magnumBreakaway) * kM * torsoBrace;
            kP0 = (35.5 - 8.5 * magnumBreakaway) * ctrlPitch;
            kY0 = (33.5 - 4.0 * magnumBreakaway) * ctrlYaw;
        }
        else if (stocklessCarbine)
        {
            // Two hands spaced across pistol grip + handguard give push-pull resistance on mild rounds,
            // while full-power stockless cannons (sawed-off 7.62x54R Obrez / 12ga) violently overpower wrist/arm lock.
            mEff = s.WeaponMassKg + (2.6 - 0.65 * stocklessBreakaway) * mM;
            armPitchInertia = 0.080 - 0.028 * stocklessBreakaway;
            armYawInertia = 0.115 - 0.030 * stocklessBreakaway;
            kZ0 = (1550.0 - 420.0 * stocklessBreakaway) * kM * torsoBrace;
            kP0 = (32.0 - 13.5 * stocklessBreakaway) * ctrlPitch;
            kY0 = (30.0 - 8.0 * stocklessBreakaway) * ctrlYaw;
        }
        else
        {
            mEff = s.WeaponMassKg + (1.6 + 5.2 * s.StockCoupling) * (1.0 - 0.18 * effBoltBreak) * mM;
            armPitchInertia = (0.04 + 0.14 * s.StockCoupling) * (1.0 - 0.30 * effBoltBreak);
            armYawInertia = 0.04 + 0.13 * s.StockCoupling;
            kZ0 = (1150.0 + 2250.0 * s.StockCoupling) * (1.0 - 0.22 * effBoltBreak) * kM * torsoBrace;
            kP0 = (26.0 + 50.0 * s.StockCoupling) * (1.0 - 0.48 * effBoltBreak) * ctrlPitch;
            kY0 = (24.0 + 46.0 * s.StockCoupling) * (1.0 - 0.22 * effBoltBreak) * ctrlYaw;
        }

        // Rigid-breech single-shot hammer blows rotate the rifle partially around its own CoM rather than purely
        // around a pinned buttpad hinge, so effective rotational inertia during the initial flip impulse is lower
        // than the pure buttpad parallel-axis bound on long rifles (e.g. 1.05m Mosin Carbine).
        double boltEffectiveIpScale = 1.0 - 0.26 * effBoltBreak;
        double iP = s.PitchInertia * boltEffectiveIpScale + armPitchInertia * mM;
        double iY = s.YawInertia + armYawInertia * mM;
        double iR = s.RollInertia + 0.015 * mM;

        double armDamp = StrictSandboxParity
            ? 1.0
            : (1.0 + (liveArm.CombinedDampingMult - 1.0) * (Operator.Stance == Stance.BipodLoaded ? 0.5 : 1.0));
        double breakMax = Math.Max(magnumBreakaway, stocklessBreakaway);
        double zStiffGain = 3200.0 - 1100.0 * magnumBreakaway - 1700.0 * stocklessBreakaway;
        double kZ = kZ0 * (1.0 + Math.Min(12.0, zStiffGain * _z * _z));
        double cZ = 2.0 * (0.76 - 0.10 * effBoltBreak) * Math.Sqrt(kZ0 * mEff) * cM * (1.0 + s.ButtpadDampingBonus) * armDamp;

        double ergoDampBoost = StrictSandboxParity
            ? (0.88 + 0.12 * effErgoFactor)
            : (0.94 + 0.12 * (effErgo / 100.0));
        double pStiffGain = 18.0 - 12.5 * breakMax;
        double kP = kP0 * (1.0 + Math.Min(15.0, pStiffGain * _pitch * _pitch));
        double cP = 2.0 * (0.68 - 0.12 * breakMax - 0.20 * effBoltBreak) * Math.Sqrt(kP0 * iP) * cM * ergoDampBoost * armDamp;

        double kY = kY0 * (1.0 + Math.Min(15.0, 20.0 * _yaw * _yaw));
        double cY = 2.0 * 0.70 * Math.Sqrt(kY0 * iY) * cM * (StrictSandboxParity ? 1.0 : ergoDampBoost) * armDamp;

        double kR0 = 8.0 * ctrlYaw;
        double cR = 2.0 * 0.65 * Math.Sqrt(kR0 * iR) * cM;

        // Velocity-Space Viscoplastic Burgers Dashpot (energy-consistent torso yield, zero single-shot undershoot).
        // In live mode, a Bingham postural yield threshold keeps small elastic deflections absorbed in the
        // shoulder/wrists so heavier / higher-inertia rifles genuinely produce less permanent camera climb,
        // and unstocked pistols pivot elastically in the wrists instead of pitching the shooter's torso.
        double activeGain = SafeMath.Clamp((_firingActiveTime - delayS) / 0.12, 0.0, 1.0);
        LastActiveGain = activeGain;
        double physBrace = 1.0 - 0.18 * activeGain;
        double ergoNorm = ergoHalf > 1e-6 ? ((effErgoFactor - (1.0 - ergoHalf)) / (2.0 * ergoHalf)) : 0.5;
        // In live mode, global Ergonomics improves sight settling/damping and ADS rather than cutting vertical climb,
        // preventing lightweight max-Ergo parts from beating dedicated heavy recoil furniture.
        double ergoYield = StrictSandboxParity ? (1.0 + ergoHalf * 0.65 - (2.0 * ergoHalf * 0.65) * ergoNorm) : 1.0;
        double compliance = SafeMath.FiniteClamp(Operator.TorsoCompliance, 0.35, 2.0, 1.0);
        double baseYieldP = SafeMath.FiniteClamp(Multipliers.TorsoPitchYieldRate, 1.0, 8.0, 3.6);
        double baseYieldY = SafeMath.FiniteClamp(Multipliers.TorsoYawYieldRate, 0.5, 6.0, 2.3);

        double yieldRateP = baseYieldP * compliance * yM * physBrace * ergoYield / torsoBrace;
        double yieldRateY = baseYieldY * compliance * yM * physBrace * yawDisc / torsoBrace;

        double torsoVelP;
        double torsoVelY;
        if (StrictSandboxParity)
        {
            torsoVelP = _pitch >= 0.0 ? (yieldRateP * _pitch) : (0.35 * yieldRateP * _pitch);
            torsoVelY = yieldRateY * _yaw;
        }
        else
        {
            // Smooth viscoplastic postural yield + rotational inertia / gravitational resistance:
            // - Higher total pitch/yaw inertia (heavy barrel, drum mag, suppressor) reduces impulsive breakaway
            //   velocity (L / I_p) and increases downward gravitational moment (M * g * r_cg) resisting climb.
            // - Without a buttstock anchored to the shoulder (pistols and stockless/folded carbines), recoil goes
            //   primarily into elastic wrist/arm bounce rather than rotating the shooter's torso backward.
            bool unanchored = unstockedPistol || stocklessCarbine;
            double gravSupport = Operator.Stance == Stance.Standing ? 1.0 : (Operator.Stance == Stance.Crouched ? 0.45 : 0.0);
            double overloadThreshCut = SafeMath.Clamp(1.0 - 0.65 * s.StandingOverload * gravSupport - 0.55 * effBoltBreak, 0.25, 1.0);
            double pitchThresh = (unstockedPistol
                ? (0.006 * (1.0 - 0.45 * magnumBreakaway))
                : (stocklessCarbine
                    ? (0.0045 * (1.0 - 0.55 * stocklessBreakaway))
                    : (0.0022 * overloadThreshCut))) * torsoBrace * (0.75 + 0.25 * kM);
            double yawThresh = (unstockedPistol ? 0.006 : (stocklessCarbine ? 0.0040 : 0.0018 * overloadThreshCut)) * torsoBrace * (0.75 + 0.25 * kM);
            double creepFrac = unstockedPistol
                ? (0.26 + 0.28 * magnumBreakaway)
                : (stocklessCarbine
                    ? (0.38 + 0.30 * stocklessBreakaway)
                    : (0.50 + 0.25 * s.StandingOverload * gravSupport + 0.22 * effBoltBreak));
            double stockYieldScale = unstockedPistol
                ? (0.36 + 0.46 * magnumBreakaway)
                : (stocklessCarbine
                    ? (0.68 + 0.65 * stocklessBreakaway)
                    : (1.0 + 0.48 * effBoltBreak));
            double inertiaScale = SafeMath.FiniteClamp(Multipliers.InertiaClimbResist, 0.0, 2.0, 1.0);
            double rawInertiaP = SafeMath.Clamp(Math.Pow(0.66 / Math.Max(0.12, iP), 0.42 * inertiaScale), 0.45, 1.45);
            double rawInertiaY = SafeMath.Clamp(Math.Pow(0.70 / Math.Max(0.12, iY), 0.35 * inertiaScale), 0.50, 1.40);
            // When standing offhand with an overloaded nose-heavy gun (e.g. 10 kg M249 / 12 kg PKM), heavy rail clutter,
            // or a rigid-breech high-energy bolt-action hammer blow, offload the "sandbag inertia discount" back toward 1.0!
            double offloadBlend = SafeMath.Clamp((s.StandingOverload * 1.15 + s.RailClutterLoad * 1.35 + s.TopHeavyLoad * 0.70) * gravSupport + effBoltBreak * 0.85, 0.0, 0.95);
            double inertiaResistP = unanchored ? 1.0 : (rawInertiaP < 1.0 ? (rawInertiaP + (1.0 - rawInertiaP) * offloadBlend) : rawInertiaP);
            double inertiaResistY = unanchored ? 1.0 : (rawInertiaY < 1.0 ? (rawInertiaY + (1.0 - rawInertiaY) * offloadBlend) : rawInertiaY);
            double rifleThreshGain = unanchored ? 1.0 : 1.15;

            double absP = Math.Abs(_pitch);
            double magP = creepFrac * Math.Min(absP, pitchThresh) + Math.Max(0.0, absP - pitchThresh);
            double effP = _pitch >= 0.0 ? magP : -magP;

            double absY = Math.Abs(_yaw);
            double magY = creepFrac * Math.Min(absY, yawThresh) + Math.Max(0.0, absY - yawThresh);
            double effY = _yaw >= 0.0 ? magY : -magY;

            double effYieldP = yieldRateP * rifleThreshGain * inertiaResistP * stockYieldScale;
            double effYieldY = yieldRateY * rifleThreshGain * inertiaResistY * stockYieldScale;
            torsoVelP = effP >= 0.0 ? (effYieldP * effP) : (0.35 * effYieldP * effP);
            torsoVelY = effYieldY * effY;
        }

        double relVp = _vpitch - torsoVelP;
        double relVy = _vyaw - torsoVelY;

        double targetActiveP = (kP0 * 0.30 * _pitch + cP * 0.18 * Math.Max(0.0, relVp)) * activeGain;
        double targetActiveY = (kY0 * 0.25 * _yaw) * activeGain;
        _activePitchEffort += (targetActiveP - _activePitchEffort) * (h / 0.075);
        _activeYawEffort += (targetActiveY - _activeYawEffort) * (h / 0.075);

        double az = (fz - kZ * _z - cZ * _vz) / mEff;
        _vz += az * h;
        _z += _vz * h;

        double ap = (tp - kP * _pitch - cP * relVp - _activePitchEffort) / iP;
        _vpitch += ap * h;
        double dTorsoP = torsoVelP * h;
        _torsoPitch += dTorsoP;
        _uncompPitch += dTorsoP;
        physYieldP += dTorsoP;
        _pitch += (_vpitch - torsoVelP) * h;

        double ay = (ty - kY * _yaw - cY * relVy - _activeYawEffort) / iY;
        _vyaw += ay * h;
        double dTorsoY = torsoVelY * h;
        _torsoYaw += dTorsoY;
        _uncompYaw += dTorsoY;
        physYieldY += dTorsoY;
        _yaw += (_vyaw - torsoVelY) * h;

        double ar = (tr - kR0 * _roll - cR * _vroll) / iR;
        _vroll += ar * h;
        _roll += _vroll * h;

        // Cheek-weld / blast head transient shock (3.2 Hz critically damped, crisp across 50 Hz ticks:
        // ~0.5-0.6 deg on 5.56, ~0.9 deg on 7.62x39, ~1.9 deg on .308, cleanly scalable 0x..2.5x).
        // Scales with Stock LOP face clearance (cramped = higher, long = lower) and drops sharply in hipfire!
        double mountDamp = 1.06 - 0.16 * (sightRec - 0.85) / 0.40;
        double liveCheekMult = StrictSandboxParity ? 1.0 : liveArm.CheekShockMult;
        double shockDrive = ((Math.Max(0.0, az) * 0.0012 * s.CheekShockFactor * liveCheekMult) + (f1 * 0.0000014 * s.BlastConcussion)) * mountDamp;
        const double kSh = 420.0;
        double cSh = 2.0 * 0.80 * Math.Sqrt(kSh);
        double aSh = shockDrive * 1400.0 - kSh * _shock - cSh * _vshock;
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
