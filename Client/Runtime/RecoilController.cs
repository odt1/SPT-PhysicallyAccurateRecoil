using System;
using EFT;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Runtime;

/// <summary>
/// Local-player-only runtime controller bridging EFT's ShotEffector / ProceduralWeaponAnimation /
/// MovementContext with the pure-C# PhysicallyAccurateRecoil.Core physics simulator.
///
/// Key invariants:
/// - Keeps NewRecoilShotEffect in place so ODT-EngineFixes ViewmodelInterpolation blends our recoil
///   at 144+ FPS automatically and vanilla's unchecked NewRotationRecoilProcess downcast never NREs.
/// - Leaves HandRotationRecoil.Offset owned by BreathEffector / HandShakeEffector (sway, tremor, concussion).
/// - AI bots and non-local players exit in a single ReferenceEquals check (zero allocations).
/// - Safety > correctness: every external boundary catches errors and falls back cleanly to vanilla.
/// </summary>
internal static class RecoilController
{
    public struct AxisMapping
    {
        public int PosKickAxis;     // Default 1 (Y in WeaponRootAnim)
        public float PosKickSign;   // Default -1 (-Y = rearward)
        public int RotPitchAxis;    // Default 0 (X)
        public float RotPitchSign;  // Default -1 (-X = pitch up)
        public int RotYawAxis;      // Default 2 (Z in WeaponRootAnim)
        public float RotYawSign;    // Default +1
        public int RotRollAxis;     // Default 1 (Y in WeaponRootAnim)
        public float RotRollSign;   // Default +1
        public int CamShockAxis;    // Default 0 (X in CameraTransform)
        public float CamShockSign;  // Default -1 (-X = camera kick up)
        public bool DerivedFromPrefab;

        public static AxisMapping CreateDefault() => new()
        {
            PosKickAxis = 1,
            PosKickSign = -1f,
            RotPitchAxis = 0,
            RotPitchSign = -1f,
            RotYawAxis = 2,
            RotYawSign = 1f,
            RotRollAxis = 1,
            RotRollSign = 1f,
            CamShockAxis = 0,
            CamShockSign = -1f,
            DerivedFromPrefab = false,
        };
    }

    public readonly struct BurstSummary
    {
        public readonly string WeaponName;
        public readonly int Shots;
        public readonly double PeakFlipDeg;
        public readonly double PeakYawDeg;
        public readonly double PeakKickBackMm;
        public readonly double PeakPunchDeg;
        public readonly double TotalClimbDeg;
        public readonly double TotalYawDriftDeg;
        public readonly Stance Stance;
        public readonly bool Ads;
        public readonly bool IsLive;

        public BurstSummary(
            string weaponName,
            int shots,
            double peakFlipDeg,
            double peakYawDeg,
            double peakKickBackMm,
            double peakPunchDeg,
            double totalClimbDeg,
            double totalYawDriftDeg,
            Stance stance,
            bool ads,
            bool isLive)
        {
            WeaponName = weaponName;
            Shots = shots;
            PeakFlipDeg = peakFlipDeg;
            PeakYawDeg = peakYawDeg;
            PeakKickBackMm = peakKickBackMm;
            PeakPunchDeg = peakPunchDeg;
            TotalClimbDeg = totalClimbDeg;
            TotalYawDriftDeg = totalYawDriftDeg;
            Stance = stance;
            Ads = ads;
            IsLive = isLive;
        }
    }

    public readonly struct TraceSample
    {
        public readonly float RawPitchDeg;
        public readonly float RawYawDeg;
        public readonly float NetPitchDeg;
        public readonly float NetYawDeg;
        public readonly float CamPitchDeg;
        public readonly float CamYawDeg;

        public TraceSample(float rawPitchDeg, float rawYawDeg, float netPitchDeg, float netYawDeg, float camPitchDeg, float camYawDeg)
        {
            RawPitchDeg = rawPitchDeg;
            RawYawDeg = rawYawDeg;
            NetPitchDeg = netPitchDeg;
            NetYawDeg = netYawDeg;
            CamPitchDeg = camPitchDeg;
            CamYawDeg = camYawDeg;
        }
    }

    public readonly struct ShotSample
    {
        public readonly float RawPitchDeg;
        public readonly float RawYawDeg;
        public readonly float NetPitchDeg;
        public readonly float NetYawDeg;

        public ShotSample(float rawPitchDeg, float rawYawDeg, float netPitchDeg, float netYawDeg)
        {
            RawPitchDeg = rawPitchDeg;
            RawYawDeg = rawYawDeg;
            NetPitchDeg = netPitchDeg;
            NetYawDeg = netYawDeg;
        }
    }

    public readonly struct VisualizerTelemetry
    {
        public readonly bool HasTrace;
        public readonly bool IsLiveBurst;
        public readonly int TraceShots;
        public readonly float RawClimbPitchDeg;
        public readonly float RawClimbYawDeg;
        public readonly float RawMuzzlePitchDeg;
        public readonly float RawMuzzleYawDeg;
        public readonly float NetCamPitchDeg;
        public readonly float NetCamYawDeg;
        public readonly float NetMuzzlePitchDeg;
        public readonly float NetMuzzleYawDeg;
        public readonly float HandSplitPitchDeg;
        public readonly float HandSplitYawDeg;
        public readonly float MouseDownTotalDeg;
        public readonly float MouseSideNetRightDeg;
        public readonly float MouseLeftStrokeDeg;
        public readonly float MouseRightStrokeDeg;
        public readonly float MouseDownRateDegPerS;
        public readonly float MouseRightRateDegPerS;
        public readonly float AssistAutoCompPitchDeg;
        public readonly float AssistAutoCompYawDeg;
        public readonly float AssistAutoRecPitchDeg;
        public readonly float AssistAutoRecYawDeg;
        public readonly float CompAwareUnwoundPitchDeg;
        public readonly float CompAwareUnwoundYawDeg;
        public readonly float UncompRemainPitchDeg;
        public readonly float UncompRemainYawDeg;
        public readonly float ActiveReactionGain;
        public readonly float PeakPitchDeg;
        public readonly float PeakYawDeg;

        public VisualizerTelemetry(
            bool hasTrace,
            bool isLiveBurst,
            int traceShots,
            float rawClimbPitchDeg,
            float rawClimbYawDeg,
            float rawMuzzlePitchDeg,
            float rawMuzzleYawDeg,
            float netCamPitchDeg,
            float netCamYawDeg,
            float netMuzzlePitchDeg,
            float netMuzzleYawDeg,
            float handSplitPitchDeg,
            float handSplitYawDeg,
            float mouseDownTotalDeg,
            float mouseSideNetRightDeg,
            float mouseLeftStrokeDeg,
            float mouseRightStrokeDeg,
            float mouseDownRateDegPerS,
            float mouseRightRateDegPerS,
            float assistAutoCompPitchDeg,
            float assistAutoCompYawDeg,
            float assistAutoRecPitchDeg,
            float assistAutoRecYawDeg,
            float compAwareUnwoundPitchDeg,
            float compAwareUnwoundYawDeg,
            float uncompRemainPitchDeg,
            float uncompRemainYawDeg,
            float activeReactionGain,
            float peakPitchDeg,
            float peakYawDeg)
        {
            HasTrace = hasTrace;
            IsLiveBurst = isLiveBurst;
            TraceShots = traceShots;
            RawClimbPitchDeg = rawClimbPitchDeg;
            RawClimbYawDeg = rawClimbYawDeg;
            RawMuzzlePitchDeg = rawMuzzlePitchDeg;
            RawMuzzleYawDeg = rawMuzzleYawDeg;
            NetCamPitchDeg = netCamPitchDeg;
            NetCamYawDeg = netCamYawDeg;
            NetMuzzlePitchDeg = netMuzzlePitchDeg;
            NetMuzzleYawDeg = netMuzzleYawDeg;
            HandSplitPitchDeg = handSplitPitchDeg;
            HandSplitYawDeg = handSplitYawDeg;
            MouseDownTotalDeg = mouseDownTotalDeg;
            MouseSideNetRightDeg = mouseSideNetRightDeg;
            MouseLeftStrokeDeg = mouseLeftStrokeDeg;
            MouseRightStrokeDeg = mouseRightStrokeDeg;
            MouseDownRateDegPerS = mouseDownRateDegPerS;
            MouseRightRateDegPerS = mouseRightRateDegPerS;
            AssistAutoCompPitchDeg = assistAutoCompPitchDeg;
            AssistAutoCompYawDeg = assistAutoCompYawDeg;
            AssistAutoRecPitchDeg = assistAutoRecPitchDeg;
            AssistAutoRecYawDeg = assistAutoRecYawDeg;
            CompAwareUnwoundPitchDeg = compAwareUnwoundPitchDeg;
            CompAwareUnwoundYawDeg = compAwareUnwoundYawDeg;
            UncompRemainPitchDeg = uncompRemainPitchDeg;
            UncompRemainYawDeg = uncompRemainYawDeg;
            ActiveReactionGain = activeReactionGain;
            PeakPitchDeg = peakPitchDeg;
            PeakYawDeg = peakYawDeg;
        }
    }

    private static readonly RecoilSimulator Simulator = new(seed: 1337, strictSandboxParity: false);

    private static Player? _localPlayer;
    private static ProceduralWeaponAnimation? _localPwa;
    private static Player.FirearmController? _localFirearmController;
    private static NewRecoilShotEffect? _localEffect;
    private static Weapon? _activeWeapon;
    private static AmmoTemplate? _lastAmmoTemplate;
    private static bool _bypassActive = true;
    private static string _bypassReason = "No firearm";

    // Track exact WeaponRecoil instance suppressed so live toggles & weapon swaps never leak stale Enable/Offset
    private static WeaponRecoil? _suppressedWeaponRecoil;
    private static bool _savedWeaponRecoilEnable = true;

    private static int _deferredResynthRetries;
    private static int _rigidReadyAttempts;
    private static int _lastSubscribeFrame = -1;

    // Shot handoff from FirearmController.Shot / LauncherShot -> NewRecoilShotEffect.AddRecoilForce
    private static AmmoTemplate? _pendingShotAmmo;
    private static bool _pendingShotBypass;
    private static bool _pendingShotMulti;
    private static bool _hasPendingShot;

    private static AxisMapping _axes = AxisMapping.CreateDefault();
    private static EftWeaponSynthesizer.SynthesisDiagnostics _lastDiag;
    private static SimOutput _lastOutput;
    private static int _consecutiveErrors;
    private static bool _latchedOffByErrors;
    private const int MaxConsecutiveErrors = 5;

    // Non-ActiveHealthController fallback throttle (zero-alloc path handles real ActiveHealthController directly)
    private static float _fallbackFractureTimer;
    private static bool _cachedFallbackArmBroken;

    // Zero-allocation burst summary telemetry (emits 1 clean [Burst] line after firing settles when VerboseLogging=ON,
    // and keeps the last two bursts readable on the F8 Physics HUD for instant A/B build comparison)
    private static int _burstShots;
    private static double _burstIdleTimer;
    private static double _burstPeakHandP;
    private static double _burstPeakHandYAbs;
    private static double _burstPeakZmm;
    private static double _burstPeakShockDeg;
    private static double _burstTotalCamP;
    private static double _burstTotalCamY;
    private static Stance _burstStance;
    private static bool _burstAds;
    private static double _burstMinStam = 1.0;
    private static double _burstPeakMove;
    private static double _burstPeakMoveFwd;
    private static double _burstPeakMoveStrafe;
    private static double _burstTotalStamDrained;
    private static bool _burstAnyAirborne;
    private static bool _burstAnyBlindfire;
    private static BurstSummary _lastSettledBurst;
    private static BurstSummary _prevSettledBurst;
    private static float _lastRibcageScale = 1.0f;

    // True world-space horizontal displacement velocity tracker (immune to EFT SimpleCharacterController._velocity
    // staying permanently frozen when stationary or mounted!)
    private static bool _hasLastPlayerPos;
    private static Vector3 _lastPlayerPos;
    private static double _smoothedFwdSpeedMps;
    private static double _smoothedStrafeSpeedMps;

    // Sustained rearward firing thrust (N) integrated with tau = 0.18s (exact steady-state F_avg = p_tot * RPM/60)
    private static double _recoilThrustN;

    // Cached vanilla handling baselines from ProceduralWeaponAnimation.UpdateWeaponVariables() so live
    // stance transitions and F12 slider tweaks never compound-multiply on top of modified values!
    private static bool _hasVanillaHandling;
    private static float _vanillaAimSpeed;
    private static float _vanillaAimSway;
    private static float _vanillaOverweight;
    private static float _vanillaErgoWeight;
    private static Stance _lastHandlingStance = Stance.Standing;
    private static bool _lastHandlingLeftStance = false;
    private static bool _applyingHandling;
    private static HandlingEvaluation _lastHandlingEval = HandlingEvaluation.Identity;

    // Live first-person LimbIK palm latch per (Ads, LeftStance) posture (4 slots, zero allocations).
    // Automatically tracks posture-changing hand animations (e.g. unmodded PKM Hip-Fire top carry handle
    // vs ADS rear-stock cradle, integral-grip weapons, and any modded weapon) without per-weapon hardcoding.
    internal readonly struct LatchedPostureHands
    {
        public readonly bool Valid;
        public readonly Vector3 FiringHandLocal;
        public readonly Vector3 SupportHandLocal;
        public readonly double ReachM;
        public readonly double SupportDropBelowBoreM;

        public LatchedPostureHands(Vector3 firingHandLocal, Vector3 supportHandLocal, double reachM, double supportDropBelowBoreM)
        {
            Valid = true;
            FiringHandLocal = firingHandLocal;
            SupportHandLocal = supportHandLocal;
            ReachM = reachM;
            SupportDropBelowBoreM = supportDropBelowBoreM;
        }
    }

    private static readonly LatchedPostureHands[] _postureHands = new LatchedPostureHands[4];
    private static int _lastPostureSlot = -1;
    private static float _postureStableTime;
    private static bool _hasPrevPalmSample;
    private static Vector3 _prevLeftPalmLocal;
    private static Transform? _cachedLeftGripPose;

    // Zero-allocation Recoil & Compensation Visualizer ring buffers (fixed capacity, zero per-frame GC)
    private const int MaxTraceSamples = 240;
    private const int MaxShotSamples = 100;
    private static readonly TraceSample[] _visTrace = new TraceSample[MaxTraceSamples];
    private static readonly ShotSample[] _visShots = new ShotSample[MaxShotSamples];
    private static int _visTraceHead;
    private static int _visTraceCount;
    private static int _visShotHead;
    private static int _visShotCount;
    private static int _visTotalShots;
    private static bool _visHasStartRot;
    private static float _visStartCamYaw;
    private static float _visStartCamPitchDown;
    private static float _visRawTorsoP;
    private static float _visRawTorsoY;
    private static float _visLastRawMuzP;
    private static float _visLastRawMuzY;
    private static float _visLastCamP;
    private static float _visLastCamY;
    private static float _visLastMuzP;
    private static float _visLastMuzY;
    private static float _visMouseDownTotal;
    private static float _visMouseSideNetRight;
    private static float _visMouseLeftStroke;
    private static float _visMouseRightStroke;
    private static float _visMouseDownRate;
    private static float _visMouseRightRate;
    private static float _visAssistCompP;
    private static float _visAssistCompY;
    private static float _visAssistRecP;
    private static float _visAssistRecY;
    private static float _visCompAwareUnwoundP;
    private static float _visCompAwareUnwoundY;
    private static float _visPeakPitch = 4.0f;
    private static float _visPeakYaw = 2.5f;

    // Monotonic cache-invalidation counters for PhysicsDebugHud (zero per-frame static string allocations)
    public static int SnapshotVersion { get; private set; }
    public static int BurstVersion { get; private set; }

    // Public read-only accessors for Debug HUD (uses Unity != null checks on UnityEngine.Object subclasses!)
    public static bool IsActive =>
        RecoilSettings.Enabled.Value
        && !_latchedOffByErrors
        && !_bypassActive
        && _localEffect != null
        && _localPlayer != null
        && _localPwa != null
        && _localFirearmController != null
        && ReferenceEquals(_localPlayer.HandsController, _localFirearmController);

    public static bool IsLatchedOff => _latchedOffByErrors;
    public static bool IsBypassed => _bypassActive;
    public static string BypassReason => _bypassReason;
    public static RecoilSimulator Sim => Simulator;
    public static SimOutput LastOutput => _lastOutput;
    public static EftWeaponSynthesizer.SynthesisDiagnostics LastDiag => _lastDiag;
    internal static bool IsPendingRigidResynth =>
        _deferredResynthRetries > 0 && !_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal);
    public static AxisMapping Axes => _axes;
    public static float LastRibcageScale => _lastRibcageScale;
    public static double LastRecoilThrustN => _recoilThrustN;
    public static HandlingEvaluation LastHandlingEval => _lastHandlingEval;
    public static string ActiveWeaponName => Simulator.Archetype.Name;
    public static string ActiveAmmoName => Simulator.Ammo.Name;
    internal static Weapon? ActiveWeapon => _activeWeapon;
    internal static Player.FirearmController? LocalFirearmController => _localFirearmController;
    internal static ProceduralWeaponAnimation? LocalPwa => _localPwa;

    internal static bool TryGetLivePostureHands(bool ads, bool leftStance, out LatchedPostureHands hands)
    {
        int slot = (ads ? 2 : 0) | (leftStance ? 1 : 0);
        hands = _postureHands[slot];
        return hands.Valid;
    }

    private static void ClearLatchedPostureHands()
    {
        for (int i = 0; i < _postureHands.Length; i++)
            _postureHands[i] = default;
        _lastPostureSlot = -1;
        _postureStableTime = 0f;
        _hasPrevPalmSample = false;
        _cachedLeftGripPose = null;
        Simulator.Operator.HasLiveSupportHand = false;
    }

    public static BurstSummary CurrentOrLastBurst => _burstShots > 0
        ? new BurstSummary(
            Simulator.Archetype.Name, _burstShots, _burstPeakHandP, _burstPeakHandYAbs,
            _burstPeakZmm, _burstPeakShockDeg, _burstTotalCamP, _burstTotalCamY,
            _burstStance, _burstAds, isLive: true)
        : _lastSettledBurst;

    public static BurstSummary PreviousBurst => _burstShots > 0 ? _lastSettledBurst : _prevSettledBurst;

    public static int VisTraceCount => _visTraceCount;
    public static int VisShotCount => _visShotCount;

    public static TraceSample GetVisTraceAt(int chronologicalIndex)
    {
        if (_visTraceCount <= 0 || chronologicalIndex < 0 || chronologicalIndex >= _visTraceCount)
            return default;
        int start = (_visTraceHead - _visTraceCount + MaxTraceSamples) % MaxTraceSamples;
        return _visTrace[(start + chronologicalIndex) % MaxTraceSamples];
    }

    public static ShotSample GetVisShotAt(int chronologicalIndex)
    {
        if (_visShotCount <= 0 || chronologicalIndex < 0 || chronologicalIndex >= _visShotCount)
            return default;
        int start = (_visShotHead - _visShotCount + MaxShotSamples) % MaxShotSamples;
        return _visShots[(start + chronologicalIndex) % MaxShotSamples];
    }

    public static VisualizerTelemetry GetVisualizerTelemetry()
    {
        return new VisualizerTelemetry(
            hasTrace: _visTraceCount > 0,
            isLiveBurst: _burstShots > 0,
            traceShots: _visTotalShots,
            rawClimbPitchDeg: _visRawTorsoP,
            rawClimbYawDeg: _visRawTorsoY,
            rawMuzzlePitchDeg: _visLastRawMuzP,
            rawMuzzleYawDeg: _visLastRawMuzY,
            netCamPitchDeg: _visLastCamP,
            netCamYawDeg: _visLastCamY,
            netMuzzlePitchDeg: _visLastMuzP,
            netMuzzleYawDeg: _visLastMuzY,
            handSplitPitchDeg: (float)_lastOutput.HandPitchDeg,
            handSplitYawDeg: (float)_lastOutput.HandYawDeg,
            mouseDownTotalDeg: _visMouseDownTotal,
            mouseSideNetRightDeg: _visMouseSideNetRight,
            mouseLeftStrokeDeg: _visMouseLeftStroke,
            mouseRightStrokeDeg: _visMouseRightStroke,
            mouseDownRateDegPerS: _visMouseDownRate,
            mouseRightRateDegPerS: _visMouseRightRate,
            assistAutoCompPitchDeg: _visAssistCompP,
            assistAutoCompYawDeg: _visAssistCompY,
            assistAutoRecPitchDeg: _visAssistRecP,
            assistAutoRecYawDeg: _visAssistRecY,
            compAwareUnwoundPitchDeg: _visCompAwareUnwoundP,
            compAwareUnwoundYawDeg: _visCompAwareUnwoundY,
            uncompRemainPitchDeg: (float)(Simulator.UncompPitchRad * SafeMath.RadToDeg),
            uncompRemainYawDeg: (float)(Simulator.UncompYawRad * SafeMath.RadToDeg),
            activeReactionGain: (float)Simulator.LastActiveGain,
            peakPitchDeg: _visPeakPitch,
            peakYawDeg: _visPeakYaw);
    }

    public static void Init()
    {
        RecoilSettings.SyncTo(Simulator);
        RecoilSettings.OnSettingsChanged += OnConfigChanged;
    }

    private static void OnConfigChanged()
    {
        RecoilSettings.SyncTo(Simulator);
        Simulator.RecomputeSnapshot();

        if (!RecoilSettings.Enabled.Value)
        {
            RestoreVanillaWeaponRecoil();
            Simulator.ClearTransientState();
        }
        else if (Simulator.ActivePulseCount == 0 && _burstShots == 0)
        {
            // Clear any residual settled assist state when tweaking F12 presets/sliders while idle
            Simulator.ClearTransientState();
        }

        RefreshLocalHipInaccuracy();
        RefreshLocalHandlingAndStamina();
        SnapshotVersion++;
        UI.Weapon3DPhysicsOverlay.RefreshLiveWeapon();
    }

    private static void RefreshLocalHipInaccuracy()
    {
        try
        {
            if (_localFirearmController != null)
                _localFirearmController.UpdateHipInaccuracy();
        }
        catch { /* never throw from live F12 toggle */ }
    }

    private static void RefreshLocalHandlingAndStamina()
    {
        try
        {
            if (_localPwa != null)
            {
                ApplyHandlingToLocalPwa(_localPwa);
                _localPwa.UpdateSwayFactors();
                _localPwa.UpdateSwaySettings();

                if (_localPwa.IsAiming && _localPlayer?.Physical != null && _localFirearmController != null)
                {
                    _localPlayer.Physical.Aim(_localFirearmController.ErgonomicWeight);
                }
            }
        }
        catch { /* never throw from live F12 toggle */ }
    }

    private static void ApplyHandlingToLocalPwa(ProceduralWeaponAnimation pwa)
    {
        if (!_hasVanillaHandling || _applyingHandling)
            return;

        _applyingHandling = true;
        try
        {
            if (IsActive && RecoilSettings.EnablePhysicsHandling.Value)
            {
                PhysicsOperatorState op = Simulator.Operator;
                HandlingEvaluation eval = WeaponHandlingModel.EvaluateHandling(
                    Simulator.Snapshot,
                    Simulator.Mods.TotalErgonomics,
                    Simulator.Archetype.IsPistol,
                    op.Stance,
                    RecoilSettings.HandlingInertiaScale.Value,
                    RecoilSettings.MassSwingSwayScale.Value,
                    op.LeftStance,
                    op.HasLiveSupportHand,
                    op.LiveSupportReachM,
                    op.LiveSupportDropBelowBoreM);
                _lastHandlingEval = eval;
                float adjAimSpeed = Mathf.Clamp(_vanillaAimSpeed * (float)eval.AdsSpeedMult, 0.45f, 8.0f);
                float adjAimSway = Mathf.Clamp(_vanillaAimSway + (float)eval.AimInSwayAdd, 0f, 1.0f);
                pwa.ManualSetVariables(adjAimSpeed, adjAimSway, _vanillaOverweight, _vanillaErgoWeight);
            }
            else
            {
                _lastHandlingEval = HandlingEvaluation.Identity;
                pwa.ManualSetVariables(_vanillaAimSpeed, _vanillaAimSway, _vanillaOverweight, _vanillaErgoWeight);
            }
        }
        finally
        {
            _applyingHandling = false;
        }
    }

    public static void ResetSession(string reason)
    {
        RestoreVanillaWeaponRecoil();
        _localPlayer = null;
        _localPwa = null;
        _localFirearmController = null;
        _localEffect = null;
        _activeWeapon = null;
        _lastAmmoTemplate = null;
        _bypassActive = true;
        _bypassReason = reason;
        _deferredResynthRetries = 0;
        _rigidReadyAttempts = 0;
        _lastSubscribeFrame = -1;
        _hasPendingShot = false;
        _pendingShotAmmo = null;
        _pendingShotBypass = false;
        _pendingShotMulti = false;
        _consecutiveErrors = 0;
        _latchedOffByErrors = false;
        _fallbackFractureTimer = 0f;
        _cachedFallbackArmBroken = false;
        _lastOutput = default;
        _lastSettledBurst = default;
        _prevSettledBurst = default;
        _lastRibcageScale = 1.0f;
        _hasLastPlayerPos = false;
        _smoothedFwdSpeedMps = 0.0;
        _smoothedStrafeSpeedMps = 0.0;
        _recoilThrustN = 0.0;
        _hasVanillaHandling = false;
        _lastHandlingStance = Stance.Standing;
        _lastHandlingLeftStance = false;
        _lastHandlingEval = HandlingEvaluation.Identity;
        ClearLatchedPostureHands();
        ResetBurstStats();
        ClearVisualizerTrace(clearMouseRates: true);
        Simulator.ClearTransientState();
        SnapshotVersion++;
        BurstVersion++;
        UI.Weapon3DPhysicsOverlay.ClearLiveWeapon();
    }

    /// <summary>
    /// Called on ProceduralWeaponAnimation.ClearPreviousWeapon() when switching from a firearm
    /// to melee, grenades, meds, empty hands, or leaving the Hideout Shooting Range.
    /// </summary>
    public static void OnClearPreviousWeapon(ProceduralWeaponAnimation pwa)
    {
        if (!ReferenceEquals(pwa, _localPwa))
            return;

        FlushActiveBurstIfAny(emitLog: false);
        RestoreVanillaWeaponRecoil();
        _localFirearmController = null;
        _activeWeapon = null;
        _lastAmmoTemplate = null;
        _deferredResynthRetries = 0;
        _rigidReadyAttempts = 0;
        _hasPendingShot = false;
        _pendingShotAmmo = null;
        _pendingShotBypass = false;
        _pendingShotMulti = false;
        _bypassActive = true;
        _bypassReason = "No firearm";
        _lastOutput = default;
        _recoilThrustN = 0.0;
        _hasVanillaHandling = false;
        _lastHandlingEval = HandlingEvaluation.Identity;
        ClearLatchedPostureHands();
        ClearVisualizerTrace(clearMouseRates: true);
        Simulator.ClearTransientState();
        SnapshotVersion++;
        UI.Weapon3DPhysicsOverlay.ClearLiveWeapon();
    }

    private static void ResetBurstStats()
    {
        _burstShots = 0;
        _burstIdleTimer = 0.0;
        _burstPeakHandP = 0.0;
        _burstPeakHandYAbs = 0.0;
        _burstPeakZmm = 0.0;
        _burstPeakShockDeg = 0.0;
        _burstTotalCamP = 0.0;
        _burstTotalCamY = 0.0;
        _burstMinStam = 1.0;
        _burstPeakMove = 0.0;
        _burstPeakMoveFwd = 0.0;
        _burstPeakMoveStrafe = 0.0;
        _burstTotalStamDrained = 0.0;
        _burstAnyAirborne = false;
        _burstAnyBlindfire = false;
    }

    private static void ClearVisualizerTrace(bool clearMouseRates)
    {
        _visTraceHead = 0;
        _visTraceCount = 0;
        _visShotHead = 0;
        _visShotCount = 0;
        _visTotalShots = 0;
        _visHasStartRot = false;
        _visRawTorsoP = 0f;
        _visRawTorsoY = 0f;
        _visLastRawMuzP = 0f;
        _visLastRawMuzY = 0f;
        _visLastCamP = 0f;
        _visLastCamY = 0f;
        _visLastMuzP = 0f;
        _visLastMuzY = 0f;
        _visMouseDownTotal = 0f;
        _visMouseSideNetRight = 0f;
        _visMouseLeftStroke = 0f;
        _visMouseRightStroke = 0f;
        _visAssistCompP = 0f;
        _visAssistCompY = 0f;
        _visAssistRecP = 0f;
        _visAssistRecY = 0f;
        _visCompAwareUnwoundP = 0f;
        _visCompAwareUnwoundY = 0f;
        _visPeakPitch = 4.0f;
        _visPeakYaw = 2.5f;
        if (clearMouseRates)
        {
            _visMouseDownRate = 0f;
            _visMouseRightRate = 0f;
        }
    }

    private static void StartVisualizerBurst()
    {
        ClearVisualizerTrace(clearMouseRates: false);
        if (_localPlayer != null && _localPlayer.MovementContext != null)
        {
            Vector2 rot = _localPlayer.MovementContext.Rotation;
            _visStartCamYaw = rot.x;
            _visStartCamPitchDown = rot.y;
            _visHasStartRot = true;
        }
        PushVisualizerTrace(0f, 0f, 0f, 0f, 0f, 0f);
    }

    private static void PushVisualizerTrace(float rawP, float rawY, float netP, float netY, float camP, float camY)
    {
        _visTrace[_visTraceHead] = new TraceSample(rawP, rawY, netP, netY, camP, camY);
        _visTraceHead = (_visTraceHead + 1) % MaxTraceSamples;
        if (_visTraceCount < MaxTraceSamples)
            _visTraceCount++;

        float maxP = Math.Max(Math.Abs(rawP), Math.Max(Math.Abs(netP), Math.Abs(camP)));
        float maxY = Math.Max(Math.Abs(rawY), Math.Max(Math.Abs(netY), Math.Abs(camY)));
        if (maxP > _visPeakPitch) _visPeakPitch = maxP;
        if (maxY > _visPeakYaw) _visPeakYaw = maxY;
    }

    private static void PushVisualizerShot(float rawP, float rawY, float netP, float netY)
    {
        _visShots[_visShotHead] = new ShotSample(rawP, rawY, netP, netY);
        _visShotHead = (_visShotHead + 1) % MaxShotSamples;
        if (_visShotCount < MaxShotSamples)
            _visShotCount++;
        _visTotalShots++;
    }

    private static void FlushActiveBurstIfAny(bool emitLog)
    {
        if (_burstShots <= 0)
            return;

        if (_lastSettledBurst.Shots > 0)
            _prevSettledBurst = _lastSettledBurst;

        _lastSettledBurst = new BurstSummary(
            Simulator.Archetype.Name, _burstShots, _burstPeakHandP, _burstPeakHandYAbs,
            _burstPeakZmm, _burstPeakShockDeg, _burstTotalCamP, _burstTotalCamY,
            _burstStance, _burstAds, isLive: false);

        if (emitLog && RecoilSettings.VerboseLogging.Value)
        {
            string opFlags = $"Stam={_burstMinStam * 100:F0}%";
            if (_burstTotalStamDrained > 0.05) opFlags += $" (-{_burstTotalStamDrained:F1})";
            if (_burstPeakMove > 0.05) opFlags += $", Move={_burstPeakMove:F2}(F{_burstPeakMoveFwd:+0.00;-0.00;0} S{_burstPeakMoveStrafe:+0.00;-0.00;0})";
            if (_burstAnyAirborne) opFlags += ", Air";
            if (_burstAnyBlindfire) opFlags += ", Blind";
            Plugin.Log.LogInfo(
                $"[Burst] {Simulator.Archetype.Name} | {_burstShots} rd ({_burstStance}, {(_burstAds ? "ADS" : "Hip")}, {opFlags}) | " +
                $"Peak HandP={_burstPeakHandP:+0.00;-0.00}deg HandY=+-{_burstPeakHandYAbs:0.00}deg HandZ={_burstPeakZmm:F1}mm Shock={_burstPeakShockDeg:+0.00;-0.00}deg | " +
                $"Net CamClimb={_burstTotalCamP:+0.00;-0.00}deg CamYaw={_burstTotalCamY:+0.00;-0.00}deg | EndSplit={_lastOutput.HandPitchDeg:+0.00;-0.00}deg");
        }

        ResetBurstStats();
        BurstVersion++;
    }

    /// <summary>
    /// Called once per Unity Update frame from Plugin.Update to wait until HandsContainer.Fireport
    /// is attached to the new HandsContainer.Weapon prefab (plus WeaponCustomizer bones), then
    /// sample rigid weapon-local 3D geometry cleanly once.
    /// </summary>
    public static void OnUnityUpdate()
    {
        if (_deferredResynthRetries <= 0)
            return;

        try
        {
            if (_localPlayer == null || _localPwa == null || _localFirearmController == null
                || _activeWeapon == null || _bypassActive
                || !ReferenceEquals(_localPlayer.HandsController, _localFirearmController))
            {
                _deferredResynthRetries = 0;
                return;
            }

            PlayerSpring? hc = _localPwa.HandsContainer;
            Transform? weaponTf = hc != null ? hc.Weapon : null;

            Transform? fireport = null;
            if (_localFirearmController.CurrentFireport != null && _localFirearmController.CurrentFireport.Original != null)
                fireport = _localFirearmController.CurrentFireport.Original;
            else if (hc != null && hc.Fireport != null)
                fireport = hc.Fireport;

            bool rigidReady = weaponTf != null && fireport != null && fireport.IsChildOf(weaponTf);
            _deferredResynthRetries--;

            if (rigidReady)
            {
                ResynthesizeActiveWeapon(resetSimState: false);
                _rigidReadyAttempts++;
                // Stop immediately once 3D-Rigid resolves, OR after at most 2 mounted frames so integral-grip
                // pistols that legitimately stay on Template never spam 15 consecutive resynths.
                if (_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal) || _rigidReadyAttempts >= 2)
                    _deferredResynthRetries = 0;
            }
        }
        catch (Exception ex)
        {
            _deferredResynthRetries = 0;
            HandleSafeError("OnUnityUpdate.Resynth", ex);
        }
    }

    public static void OnSubscribeToWeapon(
        ShotEffector shotEffector,
        IWeapon? activeWeapon,
        Weapon? mainWeaponInHands,
        Player.FirearmController? firearms)
    {
        try
        {
            if (firearms == null || firearms._player == null || !firearms._player.IsYourPlayer)
                return;

            // Flush any in-flight burst from the previous gun before switching Simulator.Archetype
            FlushActiveBurstIfAny(emitLog: false);

            Player player = firearms._player;
            ProceduralWeaponAnimation? pwa = player.ProceduralWeaponAnimation;
            NewRecoilShotEffect? newEffect = shotEffector.CurrentRecoilEffect as NewRecoilShotEffect
                ?? shotEffector.NewShotRecoil;

            if (pwa == null || newEffect == null)
            {
                RestoreVanillaWeaponRecoil();
                _bypassActive = true;
                _bypassReason = "No NewRecoilShotEffect";
                SnapshotVersion++;
                return;
            }

            if (!ReferenceEquals(_localEffect, newEffect))
            {
                RestoreVanillaWeaponRecoil();
                _localEffect = newEffect;
            }

            _localPlayer = player;
            _localPwa = pwa;
            _localFirearmController = firearms;
            _axes = DeriveAxisMapping(newEffect);
            _lastSubscribeFrame = Time.frameCount;
            if (!_hasVanillaHandling && pwa.AimingSpeed > 0.01f)
            {
                _vanillaAimSpeed = pwa.AimingSpeed;
                _vanillaAimSway = pwa.AimSwayStrength;
                _vanillaOverweight = pwa.Overweight;
                _vanillaErgoWeight = firearms.ErgonomicWeight;
                _hasVanillaHandling = true;
            }

            Weapon? weaponObj = activeWeapon?.Item as Weapon ?? mainWeaponInHands;
            bool isUnderbarrel = activeWeapon != null && activeWeapon.IsUnderbarrelWeapon;
            bool isStationary = firearms.IsStationaryWeapon;
            if (weaponObj == null || isStationary || WeaponArchetypeDatabase.ShouldBypassToVanilla(weaponObj.Template, isUnderbarrel))
            {
                RestoreVanillaWeaponRecoil();
                _activeWeapon = weaponObj;
                _lastAmmoTemplate = null;
                _bypassActive = true;
                _bypassReason = isUnderbarrel
                    ? "Underbarrel GL"
                    : (isStationary ? "Stationary" : (weaponObj?.Template?.weapClass ?? "Special/Bypass"));
                Simulator.ClearTransientState();
                SnapshotVersion++;
                return;
            }

            // Recover from a previous safety latch when switching to a genuinely different weapon
            if (_latchedOffByErrors && !ReferenceEquals(weaponObj, _activeWeapon))
            {
                _latchedOffByErrors = false;
            }

            _activeWeapon = weaponObj;
            _bypassActive = false;
            _bypassReason = string.Empty;
            _consecutiveErrors = 0;

            ResynthesizeActiveWeapon(resetSimState: true);
            RefreshLocalHipInaccuracy();
            // Retry up to 15 frames until Fireport is parented under the new Weapon prefab
            _rigidReadyAttempts = 0;
            _deferredResynthRetries = 15;
        }
        catch (Exception ex)
        {
            HandleSafeError("OnSubscribeToWeapon", ex);
        }
    }

    public static void OnWeaponParametersChanged(ShotEffector shotEffector)
    {
        try
        {
            if (_localEffect == null || _activeWeapon == null || _bypassActive)
                return;

            if (!ReferenceEquals(shotEffector.CurrentRecoilEffect, _localEffect)
                && !ReferenceEquals(shotEffector.NewShotRecoil, _localEffect))
                return;

            // Ignore callbacks fired for a different weapon (e.g. UpdateAttributes inside SubscribeToWeapon before Postfix)
            // and skip duplicate resynthesis during the initial equip frame.
            Weapon? effWeapon = shotEffector._weapon?.Item as Weapon ?? shotEffector._mainWeaponInHands;
            if (effWeapon != null && !ReferenceEquals(effWeapon, _activeWeapon))
                return;

            if (Time.frameCount == _lastSubscribeFrame)
                return;

            // e.g. stock folded/unfolded, suppressor attached/detached, mag swapped mid-raid!
            ResynthesizeActiveWeapon(resetSimState: false);
            // Only queue deferred 3D retries if rigid geometry has not resolved yet AND we haven't already tried on this mounted prefab
            if (!_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal) && _rigidReadyAttempts < 2)
                _deferredResynthRetries = 6;
        }
        catch (Exception ex)
        {
            HandleSafeError("OnWeaponParametersChanged", ex);
        }
    }

    private static void ResynthesizeActiveWeapon(bool resetSimState)
    {
        if (_activeWeapon == null)
            return;

        RecoilSettings.SyncTo(Simulator);
        ClearLatchedPostureHands();
        var (arch, ammo, mods, diag) = EftWeaponSynthesizer.SynthesizeWeapon(_activeWeapon, _localFirearmController, _localPwa);
        _lastDiag = diag;
        _lastAmmoTemplate = _activeWeapon.CurrentAmmoTemplate;
        Transform? liveWeaponTf = _localPwa != null && _localPwa.HandsContainer != null ? _localPwa.HandsContainer.Weapon : null;
        if (liveWeaponTf != null && diag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal))
        {
            GripPoseAnalyzer.TryFindDeepestHandPose(liveWeaponTf, GripPose.EHand.Left, excludeSubtree: null, out _cachedLeftGripPose);
        }
        Simulator.SetWeapon(arch, ammo, mods, resetState: resetSimState);
        if (resetSimState)
        {
            _recoilThrustN = 0.0;
            ClearVisualizerTrace(clearMouseRates: false);
        }
        RefreshLocalHandlingAndStamina();
        SnapshotVersion++;
        UI.Weapon3DPhysicsOverlay.RefreshLiveWeapon();

        if (RecoilSettings.VerboseLogging.Value)
        {
            WeaponPhysicsSnapshot s = Simulator.Snapshot;
            HandlingEvaluation he = _lastHandlingEval;
            double estHoldS = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(
                in s, mods.TotalErgonomics, arch.IsPistol, RecoilSettings.AdsStaminaHoldScale.Value,
                leftStance: Simulator.Operator.LeftStance);
            string guardTag = !string.IsNullOrEmpty(s.AmmoSanitizerTag) ? $" [guard:{s.AmmoSanitizerTag}]" : "";
            string comSrc = s.UsedMeasured3DMass ? "3D" : "Slot";
            Plugin.Log.LogInfo(
                $"[Synth] {arch.Name} ({diag.WeaponTemplateId}, {diag.WeaponClass}, {arch.Action}{(arch.IsBullpup ? ", Bullpup" : "")}{(arch.IsFallbackArchetype ? ", FALLBACK" : "")}, {arch.Rpm:F0} RPM) | " +
                $"M={s.WeaponMassKg:F2}kg (bar={mods.BarrelWeightKg:F2} muz={mods.MuzzleWeightKg:F2} stk={mods.StockWeightKg:F2} mag={mods.AmmoMassKg:F2}) | " +
                $"I_p={s.PitchInertia:F3} I_y={s.YawInertia:F3} I_r={s.RollInertia:F3} | Ergo={mods.TotalErgonomics:F0} Dur={mods.Durability:F0}% SF={mods.DirectSpeedFactor:F3}");
            Plugin.Log.LogInfo(
                $"  [Ammo] {ammo.Name} ({ammo.TemplateId}, {ammo.Caliber}) | BM={ammo.BulletMassGrams:F2}g x{ammo.ProjectileCount} -> Ejecta={ammo.ComputeTotalEjectaKg() * 1000.0:F1}g Powder={ammo.ComputePowderMassKg() * 1000.0:F2}g{guardTag} | " +
                $"v={ammo.InitialSpeedMps:F0}->{s.ActualVelocityMps:F0}m/s | p_b={s.BulletImpulseNs:F2} + p_g={s.RawGasImpulseNs:F2}->{s.EffectiveGasImpulseNs:F2} ({s.GasFraction * 100:F0}%) = p_tot={s.TotalImpulseNs:F2}N*s (E_r={s.FreeRecoilEnergyJ:F1}J)");
            Plugin.Log.LogInfo(
                $"  [Mods] Barrel: {diag.BarrelDetail} | Muzzle: {diag.MuzzleDetail} [cut -{s.BrakeReductionPct:F1}%, comp={s.CompTorqueNms:F4}, bp={s.EffectiveBackpressure:F2}]");
            Plugin.Log.LogInfo(
                $"  [Rig ] Stock: {diag.StockDetail} [coup={s.StockCoupling * 100:F0}%, h={s.BoreOffsetM * 1000:F1}mm] | {diag.ForegripHandguardGasDetail}");
            Plugin.Log.LogInfo(
                $"  [Geo ] {diag.GeometrySource}: {diag.RigidGeoDetail} | bbl={mods.BarrelLengthIn:F1}\" L_muz={s.MuzzleDistM * 100:F1}cm reach={s.EffectiveHandguardReachM * 100:F1}cm ({s.HandLeverage:F2}x) | " +
                $"ArmL={s.SupportArm.ElbowAngleDeg:F0}d({s.SupportArm.Zone},Z={s.SupportArm.ShoulderToHandZM * 100:F1}cm) ArmR={s.FiringArm.ElbowAngleDeg:F0}d({s.FiringArm.Zone},LOP={s.EffectiveLopM * 100:F1}cm{(s.UsedMeasured3DLop ? " 3D" : "")}) | " +
                $"CoM[{comSrc}]=({s.ComXMeters * 100:+0.0;-0.0;0.0},{s.ComYMeters * 100:+0.0;-0.0;0.0},{s.ComZMeters * 100:F1})cm TopH={s.TopHeavyLoad * 100:F0}% Keel={s.KeelStabilityBonus * 100:F0}% AsymY={s.AsymYawLeverM * 1000:+0.0;-0.0;0.0}mm | " +
                $"Bal={s.StandingCantileverNm:F1}Nm (ov={s.StandingOverload * 100:F0}% clt={s.RailClutterLoad * 100:F0}%) | " +
                $"Hndl: ADS={he.AdsSpeedMult:F2}x Sway=({he.SwayPitchMult:F2},{he.SwayYawMult:F2},{he.SwayRollMult:F2})x Hold={estHoldS:F0}s | " +
                $"BCG S2={s.BcgImpulseNs:F2}N*s@{s.BcgBottomTimeS * 1000:F0}ms (lev={s.BcgPitchLeverM * 1000:F1}mm) | " +
                $"Mults: Glob={Simulator.Multipliers.GlobalRecoilScale:F2} V={Simulator.Multipliers.VerticalClimbScale:F2} H={Simulator.Multipliers.HorizontalYawScale:F2} Z={Simulator.Multipliers.KickBackZScale:F2}x{Simulator.Multipliers.VisualKickBackGain:F1} Punch={Simulator.Multipliers.CheekShockScale:F2} | " +
                $"Axes: pos=({_axes.PosKickAxis},{_axes.PosKickSign:+0;-0}) pitch=({_axes.RotPitchAxis},{_axes.RotPitchSign:+0;-0}) yaw=({_axes.RotYawAxis},{_axes.RotYawSign:+0;-0}) cam=({_axes.CamShockAxis},{_axes.CamShockSign:+0;-0})");
        }
    }

    public static void OnFirearmShot(Player.FirearmController controller, Weapon? weapon, Ammo? ammo, bool multiShot)
    {
        try
        {
            if (!ReferenceEquals(controller, _localFirearmController))
                return;

            // Zero-alloc fast path when firing the active verified weapon (avoids Mono OrdinalIgnoreCase scans per shot)
            bool isBypassWeapon = ReferenceEquals(weapon, _activeWeapon)
                ? _bypassActive
                : (weapon?.Template == null || WeaponArchetypeDatabase.ShouldBypassToVanilla(weapon.Template, isUnderbarrel: false));

            _pendingShotBypass = isBypassWeapon || ammo?.AmmoTemplate == null;
            _pendingShotAmmo = ammo?.AmmoTemplate;
            _pendingShotMulti = multiShot;
            _hasPendingShot = true;
        }
        catch (Exception ex)
        {
            HandleSafeError("OnFirearmShot", ex);
        }
    }

    public static void OnLauncherShot(Player.FirearmController controller)
    {
        if (!ReferenceEquals(controller, _localFirearmController))
            return;

        _pendingShotBypass = true;
        _pendingShotAmmo = null;
        _pendingShotMulti = false;
        _hasPendingShot = true;
    }

    /// <summary>
    /// Returns true if handled by PhysicallyAccurateRecoil (skip vanilla AddRecoilForce);
    /// returns false to let vanilla run untouched.
    /// </summary>
    public static bool TryHandleAddRecoilForce(NewRecoilShotEffect effect, float incomingForce)
    {
        if (!ReferenceEquals(effect, _localEffect) || !IsActive)
            return false;

        try
        {
            bool bypassThisShot = _hasPendingShot && _pendingShotBypass;
            AmmoTemplate? firedAmmo = _hasPendingShot ? _pendingShotAmmo : null;
            bool isDuplet = _hasPendingShot && _pendingShotMulti;

            _hasPendingShot = false;
            _pendingShotBypass = false;
            _pendingShotMulti = false;
            _pendingShotAmmo = null;

            if (bypassThisShot)
                return false;

            if (_activeWeapon != null)
            {
                AmmoPhysicsInput? updatedAmmo = null;
                if (firedAmmo != null && !ReferenceEquals(firedAmmo, _lastAmmoTemplate))
                {
                    _lastAmmoTemplate = firedAmmo;
                    if (!string.Equals(firedAmmo._id.ToString(), Simulator.Ammo.TemplateId, StringComparison.OrdinalIgnoreCase))
                    {
                        updatedAmmo = EftWeaponSynthesizer.SynthesizeAmmo(firedAmmo, _activeWeapon.Template?.ammoCaliber);
                        SnapshotVersion++;
                    }
                }

                // Zero-allocation per-shot magazine depletion (avoids EFT's LINQ ErgonomicsTotal/TotalWeight tree walk
                // on every shot; equip/reload/mod swaps resync exact live weights via OnWeaponParametersChanged).
                double firedCartridgeKg = (updatedAmmo ?? Simulator.Ammo).CartridgeWeightKg * (isDuplet ? 2.0 : 1.0);
                double nextTotalKg = Math.Max(0.35, Simulator.Mods.TotalWeaponWeightKg - firedCartridgeKg);
                double nextAmmoKg = Math.Max(0.0, Simulator.Mods.AmmoMassKg - firedCartridgeKg);
                Simulator.UpdateAmmoAndWeight(updatedAmmo, nextTotalKg, Simulator.Mods.TotalErgonomics, nextAmmoKg);
            }

            // Double-barrel duplet fires both barrels together (~1.85x impulse); normal shots use pure physics 1.0x.
            // For shifted-pulse hyperburst rifles (e.g. WTT-Armory AN-94), extract the external mod's hyperburst
            // multiplier cleanly by dividing incomingForce by EFT's vanilla baseline (1.0 + ammoRec/100).
            double shotScale = isDuplet ? 1.85 : 1.0;
            if (Simulator.Archetype.AllowExternalHyperburstScale && incomingForce > 0.05f && SafeMath.IsFinite(incomingForce))
            {
                double expectedBase = (isDuplet ? 1.5 : 1.0) + (firedAmmo != null ? firedAmmo.ammoRec / 100.0 : 0.0);
                if (expectedBase > 0.1)
                {
                    double extRatio = SafeMath.Clamp(incomingForce / expectedBase, 0.20, 1.50);
                    if (Math.Abs(extRatio - 1.0) > 0.04)
                        shotScale *= extRatio;
                }
            }
            if (_burstShots == 0)
            {
                _burstStance = Simulator.Operator.Stance;
                _burstAds = Simulator.Operator.Ads;
                _burstMinStam = Simulator.Operator.Stamina;
                _burstPeakMove = Simulator.Operator.MoveSpeedFactor;
                _burstPeakMoveFwd = Simulator.Operator.MoveForwardFactor;
                _burstPeakMoveStrafe = Simulator.Operator.MoveStrafeFactor;
                _burstTotalStamDrained = 0.0;
                _burstAnyAirborne = Simulator.Operator.IsAirborne;
                _burstAnyBlindfire = Simulator.Operator.IsBlindfiring;
                StartVisualizerBurst();
                PushVisualizerShot(0f, 0f, 0f, 0f);
            }
            else
            {
                if (Simulator.Operator.Stamina < _burstMinStam) _burstMinStam = Simulator.Operator.Stamina;
                if (Simulator.Operator.MoveSpeedFactor > _burstPeakMove)
                {
                    _burstPeakMove = Simulator.Operator.MoveSpeedFactor;
                    _burstPeakMoveFwd = Simulator.Operator.MoveForwardFactor;
                    _burstPeakMoveStrafe = Simulator.Operator.MoveStrafeFactor;
                }
                if (Simulator.Operator.IsAirborne) _burstAnyAirborne = true;
                if (Simulator.Operator.IsBlindfiring) _burstAnyBlindfire = true;

                float curCamP = _visLastCamP;
                float curCamY = _visLastCamY;
                if (_visHasStartRot && _localPlayer != null && _localPlayer.MovementContext != null)
                {
                    Vector2 rotNow = _localPlayer.MovementContext.Rotation;
                    curCamP = -(rotNow.y - _visStartCamPitchDown);
                    curCamY = Mathf.DeltaAngle(_visStartCamYaw, rotNow.x);
                }
                float shotNetP = curCamP + (float)_lastOutput.HandPitchDeg;
                float shotNetY = curCamY + (float)_lastOutput.HandYawDeg;
                float shotRawP = _visRawTorsoP + (float)(Simulator.ElasticPitchRad * SafeMath.RadToDeg);
                float shotRawY = _visRawTorsoY + (float)(Simulator.ElasticYawRad * SafeMath.RadToDeg);
                PushVisualizerShot(shotRawP, shotRawY, shotNetP, shotNetY);
            }
            Simulator.FireShot(shotScale);
            // Integrate shot impulse into sustained rearward firing thrust (tau = 0.18s -> steady-state F_avg = p_tot * f)
            _recoilThrustN = Math.Min(320.0, _recoilThrustN + Simulator.Snapshot.TotalImpulseNs * shotScale / 0.18);
            ApplyDynamicFiringStaminaDrain(shotScale);
            _burstShots++;
            _burstIdleTimer = 0.0;
            BurstVersion++;
            _consecutiveErrors = 0;
            return true;
        }
        catch (Exception ex)
        {
            HandleSafeError("TryHandleAddRecoilForce", ex);
            return false;
        }
    }

    /// <summary>
    /// Returns true if handled by PhysicallyAccurateRecoil (skip vanilla FixedUpdate);
    /// returns false to let vanilla run untouched.
    /// </summary>
    public static bool TryHandleFixedUpdate(NewRecoilShotEffect effect, float deltaTime)
    {
        if (!ReferenceEquals(effect, _localEffect) || !IsActive)
            return false;

        Player? player = _localPlayer;
        ProceduralWeaponAnimation? pwa = _localPwa;
        if (player == null || pwa == null || !effect.RecoilEffectOn)
            return false;

        try
        {
            // Suppress EFT's secondary animation-curve WeaponRecoil on the exact live instance
            // and zero any residual curve offsets so live Enable toggles never freeze viewmodel offsets.
            SuppressVanillaWeaponRecoil(effect.WeaponRecoil);

            // Bypass if player is dead, in third person, or in buffer zone
            if (pwa.PointOfView != EPointOfView.FirstPerson
                || player.IsInBufferZone
                || (player.HealthController != null && !player.HealthController.IsAlive))
                return false;

            PollOperatorState(player, pwa, deltaTime);

            bool triggerHeld = _localFirearmController != null && _localFirearmController.autoFireOn;
            SimOutput output = Simulator.Step(deltaTime, triggerHeld);
            _lastOutput = output;

            // Write straight into NewRecoilShotEffect's Current vectors so ODT-EngineFixes ViewmodelInterpolation
            // seamlessly blends between 50 Hz ticks at 144+ FPS!
            // Normalize rearward HandPositionRecoil by live RibcageScaleCurrent so visual Z kickback is identical
            // across ANY FOV setting (50..75) and third-party FOV mods (like FOVFix).
            float ribcageScale = player.RibcageScaleCurrent;
            _lastRibcageScale = (!float.IsNaN(ribcageScale) && ribcageScale > 0.1f) ? ribcageScale : 1.0f;
            float zScaleComp = 1.0f / Mathf.Clamp(_lastRibcageScale, 0.35f, 2.0f);
            WriteRecoilVectors(effect, in output, zScaleComp);

            // Apply incremental plastic torso yield to MovementContext.Rotation (Pitch < 0 is UP, Yaw > 0 is RIGHT)
            // and feed back any prone/mounted/vertical-pitch clamp excess so phantom climb never causes dive-back.
            double appliedCamP = output.DeltaCamPitchDeg;
            double appliedCamY = output.DeltaCamYawDeg;
            double clippedP = 0.0;
            double clippedY = 0.0;
            if ((Math.Abs(output.DeltaCamPitchDeg) > 1e-6 || Math.Abs(output.DeltaCamYawDeg) > 1e-6)
                && player.MovementContext != null)
            {
                Vector2 rotBefore = player.MovementContext.Rotation;
                float newYaw = rotBefore.x + (float)output.DeltaCamYawDeg;
                float newPitch = rotBefore.y - (float)output.DeltaCamPitchDeg;
                if (!float.IsNaN(newYaw) && !float.IsInfinity(newYaw) && !float.IsNaN(newPitch) && !float.IsInfinity(newPitch))
                {
                    player.MovementContext.Rotation = new Vector2(newYaw, newPitch);
                    Vector2 rotAfter = player.MovementContext.Rotation;
                    appliedCamP = -(rotAfter.y - rotBefore.y);
                    appliedCamY = Mathf.DeltaAngle(rotBefore.x, rotAfter.x);

                    clippedP = output.DeltaCamPitchDeg - appliedCamP;
                    clippedY = output.DeltaCamYawDeg - appliedCamY;
                    if (Math.Abs(clippedP) > 1e-4 || Math.Abs(clippedY) > 1e-4)
                    {
                        Simulator.ClipAppliedCameraDelta(clippedP, clippedY);
                    }
                }
            }

            // Smoothly decay live mouse stroke indicator rates & sustained firing thrust toward zero
            float dtClamped = Mathf.Clamp(deltaTime, 0f, 0.1f);
            float mouseRateDecay = Mathf.Exp(-dtClamped / 0.14f);
            _visMouseDownRate *= mouseRateDecay;
            _visMouseRightRate *= mouseRateDecay;
            if (Math.Abs(_visMouseDownRate) < 0.05f) _visMouseDownRate = 0f;
            if (Math.Abs(_visMouseRightRate) < 0.05f) _visMouseRightRate = 0f;

            if (_recoilThrustN > 0.0)
            {
                _recoilThrustN *= Math.Exp(-dtClamped / 0.18);
                if (_recoilThrustN < 0.25) _recoilThrustN = 0.0;
            }

            // Track live burst peaks + 2D recoil visualizer samples (zero allocations)
            if (_burstShots > 0)
            {
                if (output.HandPitchDeg > _burstPeakHandP) _burstPeakHandP = output.HandPitchDeg;
                double absY = Math.Abs(output.HandYawDeg);
                if (absY > _burstPeakHandYAbs) _burstPeakHandYAbs = absY;
                double zMm = output.HandPosZMeters * 1000.0;
                if (zMm > _burstPeakZmm) _burstPeakZmm = zMm;
                if (output.CheekShockDeg > _burstPeakShockDeg) _burstPeakShockDeg = output.CheekShockDeg;
                _burstTotalCamP += appliedCamP;
                _burstTotalCamY += appliedCamY;
                // Only track Move/Air/Blind while actively firing (or on shot fire above), NEVER during
                // the post-burst 0.35-1.25s settle tail when the player steps away from the shooting bench!
                if (triggerHeld)
                {
                    if (Simulator.Operator.Stamina < _burstMinStam) _burstMinStam = Simulator.Operator.Stamina;
                    if (Simulator.Operator.MoveSpeedFactor > _burstPeakMove)
                    {
                        _burstPeakMove = Simulator.Operator.MoveSpeedFactor;
                        _burstPeakMoveFwd = Simulator.Operator.MoveForwardFactor;
                        _burstPeakMoveStrafe = Simulator.Operator.MoveStrafeFactor;
                    }
                    if (Simulator.Operator.IsAirborne) _burstAnyAirborne = true;
                    if (Simulator.Operator.IsBlindfiring) _burstAnyBlindfire = true;
                }

                // Accumulate pure physics raw climb vs assist pull-back + live burst-relative aim path
                _visRawTorsoP += (float)(Simulator.LastStepPhysYieldPitchDeg - clippedP);
                _visRawTorsoY += (float)(Simulator.LastStepPhysYieldYawDeg - clippedY);
                _visAssistCompP += (float)Simulator.LastStepAutoCompPitchDeg;
                _visAssistCompY += (float)Simulator.LastStepAutoCompYawDeg;
                _visAssistRecP += (float)Simulator.LastStepAutoRecPitchDeg;
                _visAssistRecY += (float)Simulator.LastStepAutoRecYawDeg;

                float curCamP = (float)_burstTotalCamP;
                float curCamY = (float)_burstTotalCamY;
                if (_visHasStartRot && player.MovementContext != null)
                {
                    Vector2 curRot = player.MovementContext.Rotation;
                    curCamP = -(curRot.y - _visStartCamPitchDown);
                    curCamY = Mathf.DeltaAngle(_visStartCamYaw, curRot.x);
                }
                float rawMuzP = _visRawTorsoP + (float)(Simulator.ElasticPitchRad * SafeMath.RadToDeg);
                float rawMuzY = _visRawTorsoY + (float)(Simulator.ElasticYawRad * SafeMath.RadToDeg);
                float netMuzP = curCamP + (float)output.HandPitchDeg;
                float netMuzY = curCamY + (float)output.HandYawDeg;

                _visLastRawMuzP = rawMuzP;
                _visLastRawMuzY = rawMuzY;
                _visLastCamP = curCamP;
                _visLastCamY = curCamY;
                _visLastMuzP = netMuzP;
                _visLastMuzY = netMuzY;
                PushVisualizerTrace(rawMuzP, rawMuzY, netMuzP, netMuzY, curCamP, curCamY);

                if (!triggerHeld)
                    _burstIdleTimer += deltaTime;
                else
                    _burstIdleTimer = 0.0;

                // Wait for heavy rifles (and active AutoRecovery sweeps) to finish settling before flushing burst
                bool autoRecSettled = RecoilSettings.AutoRecovery.Value <= 0.001f || Math.Abs(output.UncompPitchDeg) < 0.08;
                if (_burstIdleTimer >= 0.35 && ((Math.Abs(output.HandPitchDeg) < 0.05 && autoRecSettled) || _burstIdleTimer >= 1.25))
                {
                    FlushActiveBurstIfAny(emitLog: true);
                }
            }

            _consecutiveErrors = 0;
            return true;
        }
        catch (Exception ex)
        {
            HandleSafeError("TryHandleFixedUpdate", ex);
            return false;
        }
    }

    /// <summary>
    /// Suppress vanilla ProceduralWeaponAnimation.AddHandRecoilRotateToCamera for the local player
    /// so ADS camera does not double-rotate from HandRotationRecoil.Current.
    /// </summary>
    public static bool ShouldSuppressVanillaCameraFollow(ProceduralWeaponAnimation pwa)
    {
        return ReferenceEquals(pwa, _localPwa) && IsActive;
    }

    /// <summary>
    /// Suppress BSG's hidden per-shot hipfire bloom inside BreathEffector.OnShot() for the local player
    /// so hipfire never double-dips PAR's physics with BSG's random circle-bloom (and toggling a laser
    /// stops magically slashing hipfire recoil by 6x). Breathing sway, fractures, and concussion stay untouched.
    /// </summary>
    public static bool ShouldSuppressVanillaBreathOnShot(BreathEffector breath)
    {
        if (!IsActive || _localPwa == null || !ReferenceEquals(breath, _localPwa.Breath))
            return false;
        return RecoilSettings.DisableVanillaLaserHipfireMagic.Value;
    }

    /// <summary>
    /// Postfix of Player.FirearmController.UpdateHipInaccuracy: removes BSG's Light.IsActive magic
    /// 6x reduction on Breath.HipPenalty, leaving a clean, laser-independent ergonomic point-fire sway baseline.
    /// </summary>
    public static void OnAfterUpdateHipInaccuracy(Player.FirearmController controller)
    {
        if (!ReferenceEquals(controller, _localFirearmController) || !IsActive)
            return;
        if (!RecoilSettings.DisableVanillaLaserHipfireMagic.Value)
            return;

        try
        {
            float ergo = (float)SafeMath.FiniteClamp(Simulator.Mods.TotalErgonomics, 0.0, 100.0, 50.0);
            float cleanHip = Mathf.Clamp(0.35f - ergo / 500f, 0.14f, 0.40f);
            controller.HipInaccuracy = cleanHip;
            if (_localPwa != null && _localPwa.Breath != null)
                _localPwa.Breath.HipPenalty = cleanHip;
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Postfix of ProceduralWeaponAnimation.UpdateWeaponVariables: captures exact vanilla ADS speed &
    /// aim-in sway baselines, then applies physics-driven rotational inertia / cantilever ADS scaling
    /// without ever mutating Gunsmith ErgonomicsTotal.
    /// </summary>
    public static void OnAfterUpdateWeaponVariables(ProceduralWeaponAnimation pwa)
    {
        if (!ReferenceEquals(pwa, _localPwa))
            return;

        try
        {
            _vanillaAimSpeed = pwa.AimingSpeed;
            _vanillaAimSway = pwa.AimSwayStrength;
            _vanillaOverweight = pwa.Overweight;
            _vanillaErgoWeight = _localFirearmController != null ? _localFirearmController.ErgonomicWeight : 3.0f;
            _hasVanillaHandling = _vanillaAimSpeed > 0.01f;
            ApplyHandlingToLocalPwa(pwa);
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Postfix of ProceduralWeaponAnimation.UpdateSwayFactors: applies true 3D mass-swinging & top-heavy
    /// roll sway multipliers directly on top of EFT's fresh vanilla MotionReact.SwayFactors (zero compounding).
    /// </summary>
    public static void OnAfterUpdateSwayFactors(ProceduralWeaponAnimation pwa)
    {
        if (!ReferenceEquals(pwa, _localPwa) || !IsActive || !RecoilSettings.EnablePhysicsHandling.Value)
            return;
        if (pwa.MotionReact == null)
            return;

        try
        {
            PhysicsOperatorState op = Simulator.Operator;
            HandlingEvaluation eval = WeaponHandlingModel.EvaluateHandling(
                Simulator.Snapshot,
                Simulator.Mods.TotalErgonomics,
                Simulator.Archetype.IsPistol,
                op.Stance,
                RecoilSettings.HandlingInertiaScale.Value,
                RecoilSettings.MassSwingSwayScale.Value,
                op.LeftStance,
                op.HasLiveSupportHand,
                op.LiveSupportReachM,
                op.LiveSupportDropBelowBoreM);
            _lastHandlingEval = eval;
            Vector3 sf = pwa.MotionReact.SwayFactors;
            pwa.MotionReact.SwayFactors = new Vector3(
                sf.x * (float)eval.SwayPitchMult,
                sf.y * (float)eval.SwayYawMult,
                sf.z * (float)eval.SwayRollMult);
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Postfix of ProceduralWeaponAnimation.UpdateSwaySettings: subtly tunes SwaySpring damping & frequency
    /// on heavy / top-heavy builds so rapid mouse pans have authentic rotational settle overshoot.
    /// </summary>
    public static void OnAfterUpdateSwaySettings(ProceduralWeaponAnimation pwa)
    {
        if (!ReferenceEquals(pwa, _localPwa) || !IsActive || !RecoilSettings.EnablePhysicsHandling.Value)
            return;
        if (pwa.HandsContainer?.SwaySpring == null)
            return;

        try
        {
            PhysicsOperatorState op = Simulator.Operator;
            HandlingEvaluation eval = WeaponHandlingModel.EvaluateHandling(
                Simulator.Snapshot,
                Simulator.Mods.TotalErgonomics,
                Simulator.Archetype.IsPistol,
                op.Stance,
                RecoilSettings.HandlingInertiaScale.Value,
                RecoilSettings.MassSwingSwayScale.Value,
                op.LeftStance,
                op.HasLiveSupportHand,
                op.LiveSupportReachM,
                op.LiveSupportDropBelowBoreM);
            _lastHandlingEval = eval;
            pwa.HandsContainer.SwaySpring._dampingRatio = Mathf.Clamp(
                pwa.HandsContainer.SwaySpring._dampingRatio * (float)eval.SpringDampingMult, 0.25f, 1.5f);
            pwa.HandsContainer.SwaySpring._angularFrequency = Mathf.Clamp(
                pwa.HandsContainer.SwaySpring._angularFrequency * (float)eval.SpringFreqMult, 2.0f, 30.0f);
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Prefix of Physical.Aim(float mass): replaces EFT's flat sqrt(ErgonomicWeight) ADS holding mass with
    /// torque-based holding mass (anchored at ~30s PKM standing ADS, ~100s M4A1) while preserving 100% of
    /// EFT's native Strength skill, arm injuries, painkillers, crouch/prone/mount/bipod, and stim multipliers.
    /// </summary>
    public static void OnBeforePhysicalAim(Physical physical, ref float mass)
    {
        if (mass <= 0f || !IsActive || !RecoilSettings.EnablePhysicsArmStamina.Value)
            return;
        if (_localPlayer == null || !ReferenceEquals(physical, _localPlayer.Physical))
            return;

        try
        {
            double aimDrainRate = physical.StaminaParameters != null
                ? physical.StaminaParameters.AimDrainRate
                : WeaponHandlingModel.DefaultAimDrainRate;
            PhysicsOperatorState op = Simulator.Operator;
            mass = WeaponHandlingModel.ComputePhysicalAimMass(
                Simulator.Snapshot,
                Simulator.Mods.TotalErgonomics,
                Simulator.Archetype.IsPistol,
                RecoilSettings.AdsStaminaHoldScale.Value,
                aimDrainRate,
                op.LeftStance,
                op.HasLiveSupportHand,
                op.LiveSupportReachM,
                op.LiveSupportDropBelowBoreM);
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Prefix of MovementContext.DirectApplyMotion: slows forward walking slightly against sustained
    /// rearward firing thrust (e.g. advancing while firing a 7.62x54R PKM full-auto), without ever
    /// reversing velocity into walls or accelerating backpedaling.
    /// </summary>
    public static void OnBeforeDirectApplyMotion(MovementContext mc, ref Vector3 motion, float deltaTime)
    {
        if (!IsActive || !RecoilSettings.EnableRecoilWalkDrag.Value
            || RecoilSettings.RecoilWalkDragScale.Value <= 1e-4f
            || _recoilThrustN <= 1.0)
            return;
        if (_localPlayer == null || !ReferenceEquals(mc, _localPlayer.MovementContext))
            return;
        if (mc.IsInMountedState || mc.IsInPronePose || !mc.IsGrounded)
            return;

        try
        {
            Vector3 look = _localPlayer.LookDirection;
            float lx = look.x;
            float lz = look.z;
            float magSq = lx * lx + lz * lz;
            if (magSq < 1e-4f)
                return;
            float invMag = 1f / Mathf.Sqrt(magSq);
            float fx = lx * invMag;
            float fz = lz * invMag;

            float fwdComp = motion.x * fx + motion.z * fz;
            if (fwdComp <= 1e-5f)
                return;

            float gearKg = _localPlayer.Physical != null ? Mathf.Clamp(_localPlayer.Physical.PreviousWeight, 0f, 100f) : 12f;
            double pmcMassKg = 78.0 + gearKg;
            double dragFrac = WeaponHandlingModel.ComputeForwardWalkDragFraction(
                _recoilThrustN, pmcMassKg, RecoilSettings.RecoilWalkDragScale.Value);
            if (dragFrac > 1e-4)
            {
                float cut = fwdComp * (float)dragFrac;
                motion.x -= fx * cut;
                motion.z -= fz * cut;
            }
        }
        catch { /* non-fatal */ }
    }

    private static void ApplyDynamicFiringStaminaDrain(double shotScale)
    {
        if (!RecoilSettings.EnablePhysicsArmStamina.Value || RecoilSettings.DynamicFiringStaminaDrain.Value <= 1e-4f)
            return;
        if (_localPlayer?.Physical?.HandsStamina == null)
            return;

        try
        {
            Stamina hands = _localPlayer.Physical.HandsStamina;
            float cap = hands.TotalCapacity.Value;
            if (cap <= 1f) cap = (float)WeaponHandlingModel.DefaultHandsCapacity;
            float strBuff = _localPlayer.Skills != null ? (float)_localPlayer.Skills.StrengthBuffAimFatigue : 0f;

            double rawDrain = WeaponHandlingModel.ComputeFiringStaminaDrain(
                Simulator.Snapshot,
                Simulator.Operator.Stance,
                Simulator.Operator.Ads,
                Simulator.Operator.ArmInjured,
                strBuff,
                RecoilSettings.DynamicFiringStaminaDrain.Value,
                shotScale);
            if (rawDrain <= 1e-4)
                return;

            // Soft floor protects a reserve of HandsStamina so mag-dumping fatigues arms & loosens recoil
            // control without abruptly yanking the player out of ADS mid-burst.
            float softFloor = cap * Mathf.Clamp(RecoilSettings.FiringStaminaSoftFloor.Value, 0f, 0.30f);
            float avail = Math.Max(0f, hands.Current - softFloor);
            float applied = Math.Min((float)rawDrain, avail);
            if (applied > 1e-4f)
            {
                hands.Current = Math.Max(softFloor, hands.Current - applied);
                hands.DisableRestoration = Math.Max(hands.DisableRestoration, Time.time + 0.45f);
                hands.InvokeChangedAction();
                _burstTotalStamDrained += applied;
            }
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Prefix of Player.Rotate: records exact pre-rotation angle while leaving deltaRotation 100% raw.
    /// Also samples mouse motion when Debug HUD + Visualizer are visible so mouse strokes show even if CompensationAware is OFF.
    /// </summary>
    public static Vector2 BeginLocalPlayerRotate(Player player)
    {
        if (!ReferenceEquals(player, _localPlayer) || !IsActive)
            return new Vector2(float.NaN, float.NaN);

        bool needSample = RecoilSettings.CompensationAware.Value
            || (RecoilSettings.ShowDebugHud.Value && RecoilSettings.ShowRecoilVisualizer.Value);
        if (player.MouseLookControl || !needSample || player.MovementContext == null)
            return new Vector2(float.NaN, float.NaN);

        return player.MovementContext.Rotation;
    }

    /// <summary>
    /// Postfix of Player.Rotate: measures exact applied camera delta after EFT sensitivity, armor penalties,
    /// FOVFix optic zoom sens, RotationSpeedClamp, and movement-state blocks (pickup/vault/prone/mount).
    /// At CameraClimbScale == 1.0 (default PurePhysicsCS), MovementContext.Rotation is never touched!
    /// </summary>
    public static void EndLocalPlayerRotate(Player player, Vector2 rotBefore)
    {
        if (float.IsNaN(rotBefore.x))
            return;

        if (!ReferenceEquals(player, _localPlayer) || !IsActive || player.MovementContext == null)
            return;

        try
        {
            Vector2 rotAfter = player.MovementContext.Rotation;
            float actualYaw = Mathf.DeltaAngle(rotBefore.x, rotAfter.x);
            float actualPitchDown = rotAfter.y - rotBefore.y;

            if (actualYaw * actualYaw + actualPitchDown * actualPitchDown < 1e-10f)
                return;

            // Update live mouse pull-down & side-stroke velocity telemetry (zero allocations)
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.004f, 0.05f);
            float instDownRate = Mathf.Clamp(actualPitchDown / dt, -180f, 180f);
            float instRightRate = Mathf.Clamp(actualYaw / dt, -180f, 180f);
            _visMouseDownRate = Mathf.Lerp(_visMouseDownRate, instDownRate, 0.45f);
            _visMouseRightRate = Mathf.Lerp(_visMouseRightRate, instRightRate, 0.45f);

            if (_burstShots > 0)
            {
                _visMouseDownTotal += actualPitchDown;
                _visMouseSideNetRight += actualYaw;
                if (actualYaw < 0f)
                    _visMouseLeftStroke += -actualYaw;
                else
                    _visMouseRightStroke += actualYaw;
            }

            if (!RecoilSettings.CompensationAware.Value)
                return;

            // EFT actualYaw = RIGHT (+), actualPitchDown = DOWN (+ -> pitch UP = -actualPitchDown)
            Simulator.FilterExternalMouseInput(-actualPitchDown, actualYaw, out double camUpDeg, out double camRightDeg);

            if (_burstShots > 0)
            {
                _visCompAwareUnwoundP += (float)Math.Abs(Simulator.LastMouseUnwoundPitchDeg);
                _visCompAwareUnwoundY += (float)Math.Abs(Simulator.LastMouseUnwoundYawDeg);
            }

            // At CameraClimbScale == 1.0, camUpDeg == -actualPitchDown and camRightDeg == actualYaw,
            // so diff == 0 and EFT's native rotation stays 100% untouched.
            // At CameraClimbScale < 1.0, adjust camera by the exact difference transferred to hand unwind.
            double diffPitchDown = (-camUpDeg) - actualPitchDown;
            double diffYaw = camRightDeg - actualYaw;
            if (SafeMath.IsFinite(diffPitchDown) && SafeMath.IsFinite(diffYaw)
                && (Math.Abs(diffPitchDown) > 1e-5 || Math.Abs(diffYaw) > 1e-5))
            {
                player.MovementContext.Rotation = new Vector2(
                    rotAfter.x + (float)diffYaw,
                    rotAfter.y + (float)diffPitchDown);
            }
        }
        catch (Exception ex)
        {
            HandleSafeError("EndLocalPlayerRotate", ex);
        }
    }

    private static void PollOperatorState(Player player, ProceduralWeaponAnimation pwa, float deltaTime)
    {
        PhysicsOperatorState op = Simulator.Operator;
        MovementContext? mc = player.MovementContext;

        // 1. Stance (Mounted / Bipod / Prone / Crouch / Standing)
        if (pwa.IsMountedState)
        {
            op.Stance = (pwa.IsBipodUsed && !pwa.IsVerticalMounting) ? Stance.BipodLoaded : Stance.Mounted;
        }
        else if (mc != null && mc.IsInPronePose)
        {
            op.Stance = Stance.Prone;
        }
        else if (mc != null && mc.PoseLevel < 0.5f)
        {
            op.Stance = Stance.Crouched;
        }
        else
        {
            op.Stance = Stance.Standing;
        }

        op.Ads = pwa.IsAiming;
        op.LeftStance = pwa.LeftStance;

        // Sample & latch real LimbIK LeftPalm/RightPalm per (Ads, LeftStance) posture when idle & settled
        bool liveHandsChanged = UpdateLivePostureHands(player, pwa, _localFirearmController, op, deltaTime);

        // Refresh posture-gated handling, sway, and ADS stamina whenever Stance, Shoulder Swap, or Live Hold transitions
        bool stanceChanged = op.Stance != _lastHandlingStance;
        bool shoulderChanged = op.LeftStance != _lastHandlingLeftStance;
        if (stanceChanged || shoulderChanged || liveHandsChanged)
        {
            _lastHandlingStance = op.Stance;
            _lastHandlingLeftStance = op.LeftStance;
            if (RecoilSettings.EnablePhysicsHandling.Value)
            {
                ApplyHandlingToLocalPwa(pwa);
                pwa.UpdateSwayFactors();
                pwa.UpdateSwaySettings();
            }
            if ((shoulderChanged || liveHandsChanged) && RecoilSettings.EnablePhysicsArmStamina.Value
                && pwa.IsAiming && player.Physical != null && _localFirearmController != null)
            {
                player.Physical.Aim(_localFirearmController.ErgonomicWeight);
            }
        }

        // Measure TRUE world-space horizontal displacement velocity relative to the shooter's aim frame.
        // EFT's SimpleCharacterController.Move() skips CalculateVelocity() when motion == 0 or IsMoveIgnored,
        // leaving MovementContext.Velocity permanently frozen at the last non-zero step (even while Mounted!).
        Vector3 curPos = player.Position;
        if (pwa.IsMountedState)
        {
            _lastPlayerPos = curPos;
            _hasLastPlayerPos = true;
            _smoothedFwdSpeedMps = 0.0;
            _smoothedStrafeSpeedMps = 0.0;
            op.MoveSpeedFactor = 0.0;
            op.MoveForwardFactor = 0.0;
            op.MoveStrafeFactor = 0.0;
            op.IsAirborne = false;
        }
        else
        {
            double instFwd = 0.0;
            double instStrafe = 0.0;
            if (_hasLastPlayerPos && deltaTime > 1e-4f)
            {
                float dx = curPos.x - _lastPlayerPos.x;
                float dz = curPos.z - _lastPlayerPos.z;
                float distSq = dx * dx + dz * dz;
                // Guard teleports / scene transitions (> 2.5 m in one tick)
                if (distSq > 1e-8f && distSq < 6.25f)
                {
                    Vector3 look = player.LookDirection;
                    float lx = look.x;
                    float lz = look.z;
                    float lMagSq = lx * lx + lz * lz;
                    if (lMagSq > 1e-4f)
                    {
                        float invL = 1f / Mathf.Sqrt(lMagSq);
                        float fx = lx * invL;
                        float fz = lz * invL;
                        // Unity left-handed right vector = Cross(Up=(0,1,0), Fwd=(fx,0,fz)) = (fz, 0, -fx)
                        float rx = fz;
                        float rz = -fx;
                        double invDt = 1.0 / deltaTime;
                        instFwd = (dx * fx + dz * fz) * invDt;
                        instStrafe = (dx * rx + dz * rz) * invDt;
                    }
                    else
                    {
                        instFwd = Math.Sqrt(distSq) / deltaTime;
                    }
                }
            }
            _lastPlayerPos = curPos;
            _hasLastPlayerPos = true;

            double alpha = 1.0 - Math.Exp(-Mathf.Clamp(deltaTime, 0f, 0.1f) / 0.07);
            _smoothedFwdSpeedMps += (instFwd - _smoothedFwdSpeedMps) * alpha;
            _smoothedStrafeSpeedMps += (instStrafe - _smoothedStrafeSpeedMps) * alpha;
            if (Math.Abs(_smoothedFwdSpeedMps) < 0.02) _smoothedFwdSpeedMps = 0.0;
            if (Math.Abs(_smoothedStrafeSpeedMps) < 0.02) _smoothedStrafeSpeedMps = 0.0;

            double horizSpeed = Math.Sqrt(_smoothedFwdSpeedMps * _smoothedFwdSpeedMps + _smoothedStrafeSpeedMps * _smoothedStrafeSpeedMps);
            op.MoveSpeedFactor = SafeMath.Clamp((horizSpeed - 0.15) / 2.65, 0.0, 1.0);
            if (op.MoveSpeedFactor > 0.0)
            {
                op.MoveForwardFactor = SafeMath.Clamp(_smoothedFwdSpeedMps / 2.80, -1.0, 1.0);
                op.MoveStrafeFactor = SafeMath.Clamp(_smoothedStrafeSpeedMps / 2.80, -1.0, 1.0);
            }
            else
            {
                op.MoveForwardFactor = 0.0;
                op.MoveStrafeFactor = 0.0;
            }
            op.IsAirborne = mc != null && !mc.IsGrounded;
        }
        op.IsBlindfiring = Math.Abs(pwa.BlindfireBlender.Value) > 0.25f;

        // 2. Arm stamina (0..1)
        if (player.Physical?.HandsStamina != null)
            op.Stamina = SafeMath.FiniteClamp(player.Physical.HandsStamina.NormalValue, 0.0, 1.0, 1.0);
        else
            op.Stamina = 1.0;

        // 3. Injured / fractured / blacked arms (zero-allocation scan on ActiveHealthController.Effects;
        // avoids EFT's BaseHealthController.IsBodyPartBroken LINQ closure storm at 50 Hz!)
        IHealthController? hc = player.HealthController;
        if (hc != null)
        {
            bool destroyed = hc.IsBodyPartDestroyed(EBodyPart.LeftArm)
                || hc.IsBodyPartDestroyed(EBodyPart.RightArm);
            if (destroyed)
            {
                op.ArmInjured = true;
            }
            else if (hc is ActiveHealthController ahc)
            {
                bool broken = false;
                var effects = ahc.Effects;
                int count = effects.Count;
                for (int i = 0; i < count; i++)
                {
                    var eff = effects[i];
                    if (eff is IFracture && eff.Active
                        && (eff.BodyPart == EBodyPart.LeftArm || eff.BodyPart == EBodyPart.RightArm))
                    {
                        broken = true;
                        break;
                    }
                }
                op.ArmInjured = broken;
            }
            else
            {
                // Throttled 4 Hz fallback for any custom non-ActiveHealthController implementation
                _fallbackFractureTimer += deltaTime;
                if (_fallbackFractureTimer >= 0.25f)
                {
                    _fallbackFractureTimer = 0f;
                    _cachedFallbackArmBroken = hc.IsBodyPartBroken(EBodyPart.LeftArm)
                        || hc.IsBodyPartBroken(EBodyPart.RightArm);
                }
                op.ArmInjured = _cachedFallbackArmBroken;
            }
        }
        else
        {
            op.ArmInjured = false;
        }

        // 4. EFT Skills (only read when user explicitly enables them; default OFF = neutral 1.0x)
        if (op.EnableRecoilControl && player.Skills?.RecoilControl != null)
        {
            op.RecoilControlLevel = Math.Max(0, Math.Min(51, player.Skills.RecoilControl.Level));
        }

        if (op.EnableWeaponSkill && player.Skills != null && _activeWeapon != null)
        {
            op.WeaponSkillLevel = ResolveWeaponSkillLevel(player.Skills, _activeWeapon);
        }
    }

    /// <summary>
    /// Samples EFT's first-person support-hand IK target rigidly inside <c>HandsHierarchy.Self</c>
    /// (exact scale-free mirror of <c>Player.IkProcess</c>, blending <c>weapon_L_IK_marker</c> toward the deepest
    /// Left <c>GripPose</c> and shifting from the radiocarpal wrist joint to palm center) and latches it per
    /// <c>(Ads, LeftStance)</c> posture once the weapon animator is idle and stationary for 60 ms.
    /// 100% immune to <c>RibcageScaleCurrent</c> FOV scaling and <c>BodyAnimator</c> execution order; zero heap
    /// allocations; tracks posture-changing holds (e.g. bare PKM Hip-Fire carry handle vs ADS rear-stock cradle).
    /// </summary>
    private static bool UpdateLivePostureHands(
        Player player,
        ProceduralWeaponAnimation pwa,
        Player.FirearmController? fc,
        PhysicsOperatorState op,
        float deltaTime)
    {
        bool prevHas = op.HasLiveSupportHand;
        double prevReach = op.LiveSupportReachM;
        double prevDrop = op.LiveSupportDropBelowBoreM;

        // Pistols without a mounted foregrip are always held two-handed around the firing grip; never latch a rifle reach line.
        if (Simulator.Archetype.IsPistol && !_lastDiag.HasMountedForegrip)
        {
            op.HasLiveSupportHand = false;
            return prevHas;
        }

        // Wait for 3D-Rigid weapon mount synthesis to settle so weapon-swap frames never latch transient prefab data.
        if (!_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal))
        {
            op.HasLiveSupportHand = false;
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return prevHas;
        }

        int slot = (op.Ads ? 2 : 0) | (op.LeftStance ? 1 : 0);
        if (slot != _lastPostureSlot)
        {
            _lastPostureSlot = slot;
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
        }

        if (_postureHands[slot].Valid)
        {
            LatchedPostureHands h = _postureHands[slot];
            op.HasLiveSupportHand = true;
            op.LiveSupportReachM = h.ReachM;
            op.LiveSupportDropBelowBoreM = h.SupportDropBelowBoreM;
            return prevHas != op.HasLiveSupportHand
                || Math.Abs(prevReach - op.LiveSupportReachM) > 0.015
                || Math.Abs(prevDrop - op.LiveSupportDropBelowBoreM) > 0.015;
        }

        // Not latched yet for this posture: keep static rig active while waiting for idle settle
        op.HasLiveSupportHand = false;
        bool changedFromPrev = prevHas;

        if (fc == null || _burstShots > 0 || player.IsSprintEnabled || player.LeftHandInteractionTarget != null)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }
        if (Mathf.Abs(pwa.BlindfireBlender.Value) > 0.25f)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }
        MovementContext? mc = player.MovementContext;
        if (mc != null && !mc.IsGrounded)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }
        if (fc.IsInReloadOperation() || fc.IsInventoryOpen())
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }
        FirearmsAnimator? anim = fc.FirearmsAnimator;
        if (anim == null || !anim.IsIdling())
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }

        TransformLinks? hier = fc.HandsHierarchy;
        Transform? hierRoot = hier != null ? hier.Self : null;
        Transform? lMarker = hier != null ? hier.GetTransformOutOfRangeSafe(ECharacterWeaponBones.weapon_L_IK_marker) : null;
        Transform? lGripRef = hier != null ? hier.GetTransformOutOfRangeSafe(ECharacterWeaponBones.weapon_L_hand_marker) : null;
        PlayerSpring? hc = pwa.HandsContainer;
        Transform? weaponTf = hc != null ? hc.Weapon : null;
        Transform? fp = (fc.CurrentFireport != null && fc.CurrentFireport.Original != null)
            ? fc.CurrentFireport.Original
            : (hc != null ? hc.Fireport : null);
        if (hierRoot == null || lMarker == null || weaponTf == null || fp == null)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }

        if (!EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(fp, weaponTf, out Vector3 fpLocal, out Quaternion fpRot)
            || !EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(weaponTf, hierRoot, out Vector3 weaponPosHier, out Quaternion weaponRotHier)
            || !EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(lMarker, hierRoot, out Vector3 lMarkerPosHier, out Quaternion lMarkerRotHier))
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }

        Vector3 fwdLocal = fpRot * Vector3.down;
        if (fwdLocal.sqrMagnitude < 1e-4f) fwdLocal = new Vector3(0f, -1f, 0f);
        else fwdLocal.Normalize();

        Vector3 upLocal = fpRot * Vector3.forward;
        if (upLocal.sqrMagnitude < 1e-4f) upLocal = new Vector3(0f, 0f, 1f);
        else upLocal.Normalize();

        Vector3 rightLocal = Vector3.Cross(upLocal, fwdLocal);
        if (rightLocal.sqrMagnitude < 1e-4f) rightLocal = fpRot * Vector3.right;
        else rightLocal.Normalize();

        // Mirror Player.IkProcess rigidly in HandsHierarchy.Self space (scale-invariant 1:1 meters)
        Vector3 wristPosHier = lMarkerPosHier;
        Quaternion wristRotHier = lMarkerRotHier;
        if (_cachedLeftGripPose != null && lGripRef != null
            && EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(lGripRef, hierRoot, out Vector3 lGripRefPosHier, out _)
            && EftWeaponSynthesizer.TryGetRigidTransformRelativeTo(_cachedLeftGripPose, hierRoot, out Vector3 gripPosHier, out Quaternion gripRotHier))
        {
            float markerDist = Vector3.Distance(lMarkerPosHier, lGripRefPosHier);
            float gripWeight = Mathf.InverseLerp(0.10f, 0f, markerDist);
            // Reject mid-blend hand transitions (0.05..0.90); allow both full GripPose hold (>=0.90) and
            // intentional alternate idle holds where the animator moves weapon_L_IK_marker off the grip (<=0.05).
            if (gripWeight > 0.05f && gripWeight < 0.90f)
            {
                _postureStableTime = 0f;
                _hasPrevPalmSample = false;
                return changedFromPrev;
            }
            wristPosHier = Vector3.Lerp(lMarkerPosHier, gripPosHier, gripWeight);
            wristRotHier = Quaternion.Slerp(lMarkerRotHier, gripRotHier, gripWeight);
        }

        Vector3 palmPosHier = GripPoseAnalyzer.WristToLeftPalmCenter(wristPosHier, wristRotHier);
        Vector3 leftLocal = Quaternion.Inverse(weaponRotHier) * (palmPosHier - weaponPosHier);

        // Sanity-check bounds relative to fireport (rejects mid-equip / holster / off-weapon poses / NaN)
        float lX = Vector3.Dot(leftLocal - fpLocal, rightLocal);
        float lY = Vector3.Dot(leftLocal - fpLocal, upLocal);
        float lBehind = Vector3.Dot(fpLocal - leftLocal, fwdLocal);

        if (float.IsNaN(lX) || float.IsNaN(lY) || float.IsNaN(lBehind)
            || Mathf.Abs(lX) > 0.22f || lY < -0.24f || lY > 0.24f || lBehind < -0.02f || lBehind > 1.45f)
        {
            _postureStableTime = 0f;
            _hasPrevPalmSample = false;
            return changedFromPrev;
        }

        if (!_hasPrevPalmSample)
        {
            _prevLeftPalmLocal = leftLocal;
            _hasPrevPalmSample = true;
            _postureStableTime = 0f;
            return changedFromPrev;
        }

        float dt = Mathf.Clamp(deltaTime, 0.001f, 0.1f);
        float maxMove = Mathf.Max(0.004f, 0.045f * dt);
        if (Vector3.Distance(leftLocal, _prevLeftPalmLocal) > maxMove)
        {
            _prevLeftPalmLocal = leftLocal;
            _postureStableTime = 0f;
            return changedFromPrev;
        }

        _prevLeftPalmLocal = leftLocal;
        _postureStableTime += dt;
        if (_postureStableTime < 0.06f)
            return changedFromPrev;

        WeaponPhysicsSnapshot s = Simulator.Snapshot;
        Vector3 pivotBoreLocal = fpLocal - fwdLocal * (float)s.MuzzleDistM;
        Vector3 firingHandLocal = _lastDiag.HasFiringHandAnchor
            ? _lastDiag.FiringHandLocal
            : (pivotBoreLocal + fwdLocal * (float)(s.ArmRig.Active ? s.EffectiveLopM : 0.10));

        double reachM = SafeMath.Clamp(Vector3.Dot(leftLocal - firingHandLocal, fwdLocal), -0.22, 0.60);
        double dropBelowBoreM = SafeMath.Clamp(-Vector3.Dot(leftLocal - fpLocal, upLocal), -0.20, 0.22);

        _postureHands[slot] = new LatchedPostureHands(firingHandLocal, leftLocal, reachM, dropBelowBoreM);
        op.HasLiveSupportHand = true;
        op.LiveSupportReachM = reachM;
        op.LiveSupportDropBelowBoreM = dropBelowBoreM;

        if (RecoilSettings.VerboseLogging.Value)
        {
            string modeTag = $"{(op.LeftStance ? "L-Swap" : "R-Sh")} {(op.Ads ? "ADS" : "Hip")}";
            string holdKind = dropBelowBoreM < -0.025
                ? $"OVER-BORE +{-dropBelowBoreM * 100:F1}cm"
                : (reachM < 0.08 ? "REAR-STOCK" : "UNDER-BORE");
            string srcTag = _cachedLeftGripPose != null ? "GripPose" : "IKMarker";
            Plugin.Log.LogInfo(
                $"[Hands] Latched {Simulator.Archetype.Name} ({modeTag}, {srcTag}): reach={reachM * 100:+0.0;-0.0;0.0}cm " +
                $"drop={dropBelowBoreM * 100:+0.0;-0.0;0.0}cm ({holdKind}) | L=({lX * 100:+0.0;-0.0;0.0},{lY * 100:+0.0;-0.0;0.0}cm)");
        }

        return true;
    }

    private static int ResolveWeaponSkillLevel(SkillManager skills, Weapon weapon)
    {
        try
        {
            Type type = weapon.GetType();
            if (typeof(AssaultRifle).IsAssignableFrom(type))
                type = typeof(AssaultRifle);

            if (skills.WeaponSkills != null && skills.WeaponSkills.TryGetValue(type, out WeaponSkill? ws) && ws != null)
                return Math.Max(0, Math.Min(51, ws.Level));

            // Fallback by weapClass string for custom/modded weapon types
            string wc = weapon.Template?.weapClass ?? string.Empty;
            WeaponSkill? byClass = wc switch
            {
                "assaultRifle" or "assaultCarbine" => skills.Assault,
                "smg" => skills.SMG,
                "shotgun" => skills.Shotgun,
                "sniperRifle" => skills.Sniper,
                "marksmanRifle" => skills.DMR,
                "machinegun" => skills.LMG,
                "pistol" => skills.Pistol,
                "revolver" => skills.Revolver,
                _ => null,
            };
            if (byClass != null)
                return Math.Max(0, Math.Min(51, byClass.Level));
        }
        catch { }

        return 10;
    }

    private static void WriteRecoilVectors(NewRecoilShotEffect effect, in SimOutput o, float zScaleComp)
    {
        // 1. Hand Position (rearward kick into shoulder, FOV-normalized via live RibcageScaleCurrent)
        if (effect.HandPositionRecoil != null)
        {
            Vector3 pos = Vector3.zero;
            float scaledZ = Mathf.Clamp((float)o.HandPosZMeters * zScaleComp, -0.06f, 0.22f);
            pos[_axes.PosKickAxis] = scaledZ * _axes.PosKickSign;
            effect.HandPositionRecoil.Current = pos;
            effect.HandPositionRecoil.Velocity = Vector3.zero;
            effect.HandPositionRecoil.ForceAccumulatorLimitless = Vector3.zero;
            effect.HandPositionRecoil.NeedUpdate = false;
            effect.HandPositionRecoil.UseOffset = false;
        }

        // 2. Hand Rotation (pitch, yaw, roll in degrees around RecoilPivot)
        // NOTE: Intentionally do NOT zero HandRotationRecoil.Offset - EFT's BreathEffector and
        // HandShakeEffector write hip-fire sway, fracture tremor, and concussion shake into Offset!
        if (effect.HandRotationRecoil != null)
        {
            Vector3 rot = Vector3.zero;
            rot[_axes.RotPitchAxis] = (float)o.HandPitchDeg * _axes.RotPitchSign;
            rot[_axes.RotYawAxis] = (float)o.HandYawDeg * _axes.RotYawSign;
            rot[_axes.RotRollAxis] = (float)o.HandRollDeg * _axes.RotRollSign;
            effect.HandRotationRecoil.Current = rot;
            effect.HandRotationRecoil.Velocity = Vector3.zero;
            effect.HandRotationRecoil.ForceAccumulatorLimitless = Vector3.zero;
            effect.HandRotationRecoil.NeedUpdate = false;
            effect.HandRotationRecoil.AutoFireOn = false;
            effect.HandRotationRecoil.StableOn = false;
        }

        // 3. Camera Rotation (brief transient cheek-weld / muzzle blast head jolt only)
        if (effect.CameraRotationRecoil != null)
        {
            Vector3 cam = Vector3.zero;
            cam[_axes.CamShockAxis] = (float)o.CheekShockDeg * _axes.CamShockSign;
            effect.CameraRotationRecoil.Current = cam;
            effect.CameraRotationRecoil.Velocity = Vector3.zero;
            effect.CameraRotationRecoil.ForceAccumulatorLimitless = Vector3.zero;
            effect.CameraRotationRecoil.NeedUpdate = false;
            effect.CameraRotationRecoil.UseOffset = false;
        }
    }

    /// <summary>
    /// Reads EFT's own ShotRecoilProcessValues table on the live NewRecoilShotEffect to guarantee
    /// 100% matching Unity axis indices and sign conventions (falls back to verified defaults).
    /// </summary>
    private static AxisMapping DeriveAxisMapping(NewRecoilShotEffect effect)
    {
        AxisMapping map = AxisMapping.CreateDefault();
        try
        {
            ShotEffector.RecoilShotVal[]? vals = effect.ShotRecoilProcessValues;
            if (vals == null || vals.Length == 0)
                return map;

            bool foundPos = false;
            bool foundPitch = false;
            bool foundYaw = false;
            bool foundCam = false;

            for (int i = 0; i < vals.Length; i++)
            {
                ShotEffector.RecoilShotVal v = vals[i];
                if (v == null || Math.Abs(v.IntensityMultiplicator) < 1e-6f)
                    continue;

                int from = (int)v.FromAxis;
                int to = (int)v.ToAxis;
                if (to < 0 || to > 2)
                    continue;

                float sign = Math.Sign(v.IntensityMultiplicator);

                if (v.ProcessType == Target.HandsPosition && from == 2 && !foundPos)
                {
                    map.PosKickAxis = to;
                    map.PosKickSign = sign;
                    foundPos = true;
                }
                else if (v.ProcessType == Target.HandsRotation && from == 0 && !foundPitch)
                {
                    map.RotPitchAxis = to;
                    map.RotPitchSign = -sign;
                    foundPitch = true;
                }
                else if (v.ProcessType == Target.HandsRotation && from == 1 && !foundYaw)
                {
                    map.RotYawAxis = to;
                    map.RotYawSign = sign;
                    foundYaw = true;
                }
                else if (v.ProcessType == Target.CameraRotation && from == 0 && !foundCam)
                {
                    map.CamShockAxis = to;
                    map.CamShockSign = -sign;
                    foundCam = true;
                }
            }

            if (foundPitch && foundYaw && map.RotPitchAxis != map.RotYawAxis)
            {
                map.RotRollAxis = 3 - map.RotPitchAxis - map.RotYawAxis;
            }
            map.DerivedFromPrefab = foundPos || foundPitch || foundCam;
        }
        catch
        {
            return AxisMapping.CreateDefault();
        }
        return map;
    }

    private static void SuppressVanillaWeaponRecoil(WeaponRecoil? wr)
    {
        if (wr == null)
            return;

        if (!ReferenceEquals(_suppressedWeaponRecoil, wr))
        {
            RestoreVanillaWeaponRecoil();
            _suppressedWeaponRecoil = wr;
            _savedWeaponRecoilEnable = wr.Enable;
            ZeroWeaponRecoilOffsets(wr);
            wr.Enable = false;
        }
        else if (wr.Enable)
        {
            ZeroWeaponRecoilOffsets(wr);
            wr.Enable = false;
        }
    }

    private static void ZeroWeaponRecoilOffsets(WeaponRecoil wr)
    {
        WeaponRecoilValue[]? vals = wr.Values;
        if (vals == null)
            return;

        for (int i = 0; i < vals.Length; i++)
        {
            WeaponRecoilProcessBase? proc = vals[i]?.Process;
            if (proc != null)
            {
                proc._current = Vector3.zero;
                proc._curveTime = 0f;
            }
        }
    }

    private static void RestoreVanillaWeaponRecoil()
    {
        try
        {
            if (_suppressedWeaponRecoil != null)
            {
                _suppressedWeaponRecoil.Enable = _savedWeaponRecoilEnable;
            }
        }
        catch { }
        _suppressedWeaponRecoil = null;
    }

    private static void HandleSafeError(string context, Exception ex)
    {
        _consecutiveErrors++;
        if (_consecutiveErrors <= 3 || _consecutiveErrors == MaxConsecutiveErrors)
        {
            Plugin.Log.LogWarning($"[{context}] Falling back to vanilla ({_consecutiveErrors}/{MaxConsecutiveErrors}): {ex.GetType().Name}: {ex.Message}");
        }

        if (_consecutiveErrors >= MaxConsecutiveErrors && !_latchedOffByErrors)
        {
            _latchedOffByErrors = true;
            RestoreVanillaWeaponRecoil();
            Simulator.ClearTransientState();
            SnapshotVersion++;
            Plugin.Log.LogError("[Safety] Too many consecutive errors; latched off until next raid/weapon equip to keep shooting unaffected.");
        }
    }
}
