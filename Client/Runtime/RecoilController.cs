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
internal static partial class RecoilController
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

    private static readonly RecoilSimulator Simulator = new(seed: 1337);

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

    private readonly struct WeaponStructuralSignature
    {
        public readonly string TemplateId;
        public readonly bool Folded;
        public readonly int ModsHashWithoutMag;
        public readonly string MagazineId;
        public readonly bool IsUnderbarrelActive;
        public readonly int AmmoCount;
        public readonly int AmmoHash;

        public WeaponStructuralSignature(
            string templateId,
            bool folded,
            int modsHashWithoutMag,
            string magazineId,
            bool isUnderbarrelActive,
            int ammoCount,
            int ammoHash)
        {
            TemplateId = templateId;
            Folded = folded;
            ModsHashWithoutMag = modsHashWithoutMag;
            MagazineId = magazineId;
            IsUnderbarrelActive = isUnderbarrelActive;
            AmmoCount = ammoCount;
            AmmoHash = ammoHash;
        }

        public bool StructureEquals(in WeaponStructuralSignature other) =>
            Folded == other.Folded
            && ModsHashWithoutMag == other.ModsHashWithoutMag
            && IsUnderbarrelActive == other.IsUnderbarrelActive
            && string.Equals(MagazineId, other.MagazineId, StringComparison.Ordinal)
            && string.Equals(TemplateId, other.TemplateId, StringComparison.Ordinal);

        public bool AmmoEquals(in WeaponStructuralSignature other) =>
            AmmoCount == other.AmmoCount && AmmoHash == other.AmmoHash;
    }

    private static int _deferredResynthRetries;
    private static int _pendingDeferredResynthFrames;
    private static int _rigidReadyAttempts;
    private static int _lastSubscribeFrame = -1;
    private static bool _hasWeaponSignature;
    private static WeaponStructuralSignature _lastWeaponSignature;

    // Non-external-mag reload completion tracker (tube shotguns, revolvers, internal-mag rifles, break-actions)
    // plus deferred 3D-Rigid resynth flag so magazine swaps mid-reload never bake animated magazine bone positions into 3D CoM!
    private static bool _wasInReloadOp;
    private static bool _resynthedDuringReload;
    private static bool _deferredReloadResynth;
    private static float _deferredReloadSince;

    // Shot handoff from FirearmController.Shot / LauncherShot -> NewRecoilShotEffect.AddRecoilForce
    private static AmmoTemplate? _pendingShotAmmo;
    private static AmmoTemplate? _pendingShotAmmo2;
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

    private static float _lastRibcageScale = 1.0f;

    // True world-space displacement velocity tracker sampled per-frame in OnUnityUpdate (immune to both
    // EFT SimpleCharacterController._velocity staying frozen AND 50 Hz FixedUpdate step aliasing),
    // plus debounced airborne detector so stair/curb micro-hops never trigger the 1.45x airborne penalty.
    private static bool _hasLastPlayerPos;
    private static Vector3 _lastPlayerPos;
    private static double _smoothedFwdSpeedMps;
    private static double _smoothedStrafeSpeedMps;
    private static double _smoothedVertSpeedMps;
    private static int _lastKinematicsSampleFrame = -1;
    private static AirborneDebouncer _airborneDebouncer;
    private static bool _liveWeaponDrawSettled;

    // Cached vanilla handling baselines from ProceduralWeaponAnimation.UpdateWeaponVariables() so live
    // stance transitions and F12 slider tweaks never compound-multiply on top of modified values!
    private static int _inUpdateWeaponVariablesDepth;
    private static bool _hasVanillaHandling;
    private static float _vanillaAimSpeed;
    private static float _vanillaAimSway;
    private static Stance _lastHandlingStance = Stance.Standing;
    private static bool _lastHandlingLeftStance = false;
    private static bool _lastHandlingCanted = false;
    private static double _lastHandlingAmmoMassKg = -1.0;
    private static bool _applyingHandling;
    private static HandlingEvaluation _lastHandlingEval = HandlingEvaluation.Identity;

    // Monotonic cache-invalidation counters for PhysicsDebugHud (zero per-frame static string allocations)
    public static int SnapshotVersion { get; private set; }
    public static int BurstVersion { get; private set; }

    // Public read-only accessors for Debug HUD (uses Unity != null checks on UnityEngine.Object subclasses!)
    // Require live FirstPerson + Alive so FIKA FreeCam, post-extract spectator, join-as-spectator, death fade,
    // and downed states never leave Live X-Ray, F8 HUD, or kinematics running while preserving cached refs for
    // instant resume when returning from mid-raid FreeCam to FirstPerson.
    public static bool IsActive =>
        RecoilSettings.Enabled.Value
        && !_latchedOffByErrors
        && !_bypassActive
        && _localEffect != null
        && _localPlayer != null
        && _localPwa != null
        && _localFirearmController != null
        && ReferenceEquals(_localPlayer.HandsController, _localFirearmController)
        && _localPwa.PointOfView == EPointOfView.FirstPerson
        && _localPlayer.PointOfView == EPointOfView.FirstPerson
        && (_localPlayer.HealthController == null || _localPlayer.HealthController.IsAlive);

    public static bool IsLatchedOff => _latchedOffByErrors;
    public static bool IsBypassed => _bypassActive;
    public static string BypassReason => _bypassReason;
    public static RecoilSimulator Sim => Simulator;
    public static SimOutput LastOutput => _lastOutput;
    public static EftWeaponSynthesizer.SynthesisDiagnostics LastDiag => _lastDiag;
    internal static bool IsPendingRigidResynth =>
        _deferredResynthRetries > 0 && !_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal);
    internal static bool IsLiveRigSettledForOverlay =>
        !IsPendingRigidResynth && _liveWeaponDrawSettled;
    public static AxisMapping Axes => _axes;
    public static float LastRibcageScale => _lastRibcageScale;
    public static double LastRecoilThrustN => Simulator.LastShoulderForceN;
    public static HandlingEvaluation LastHandlingEval => _lastHandlingEval;
    public static string ActiveWeaponName => Simulator.Archetype.Name;
    public static string ActiveAmmoName => Simulator.Ammo.Name;
    internal static Weapon? ActiveWeapon => _activeWeapon;
    internal static Player.FirearmController? LocalFirearmController => _localFirearmController;
    internal static ProceduralWeaponAnimation? LocalPwa => _localPwa;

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

    private static bool IsActiveWeaponStationary()
    {
        if (_activeWeapon != null && _activeWeapon.IsStationaryWeapon)
            return true;
        if (_localPlayer?.MovementContext?.StationaryWeapon != null
            && ReferenceEquals(_localPlayer.MovementContext.StationaryWeapon.Item, _activeWeapon))
            return true;
        return false;
    }

    private static HandlingEvaluation EvaluateCurrentHandling()
    {
        PhysicsOperatorState op = Simulator.Operator;
        return WeaponHandlingModel.EvaluateHandling(
            Simulator.Snapshot,
            Simulator.Mods.TotalErgonomics,
            Simulator.Archetype.IsPistol,
            op.Stance,
            RecoilSettings.HandlingInertiaScale.Value,
            RecoilSettings.MassSwingSwayScale.Value,
            op.LeftStance,
            op.HasLiveSupportHand,
            op.LiveSupportReachM,
            op.LiveSupportDropBelowBoreM,
            isCantedSight: Math.Abs(op.ReceiverCantRad) > 0.35);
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

                if (!_bypassActive && !IsActiveWeaponStationary() && _localPwa.IsAiming
                    && _localPlayer?.Physical != null && _localFirearmController != null)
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
            float liveOverweight = pwa.Overweight;
            float liveErgoWeight = _localFirearmController != null
                ? _localFirearmController.ErgonomicWeight
                : pwa._ergonomicWeight;

            if (IsActive && RecoilSettings.EnablePhysicsHandling.Value)
            {
                HandlingEvaluation eval = EvaluateCurrentHandling();
                _lastHandlingEval = eval;
                float adjAimSpeed = (float)WeaponHandlingModel.ApplyNeuromuscularAimSpeedCap(_vanillaAimSpeed * eval.AdsSpeedMult);
                float adjAimSway = Mathf.Clamp(_vanillaAimSway + (float)eval.AimInSwayAdd, 0f, 1.0f);
                pwa.ManualSetVariables(adjAimSpeed, adjAimSway, liveOverweight, liveErgoWeight);
            }
            else
            {
                _lastHandlingEval = HandlingEvaluation.Identity;
                pwa.ManualSetVariables(_vanillaAimSpeed, _vanillaAimSway, liveOverweight, liveErgoWeight);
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
        _pendingDeferredResynthFrames = 0;
        _rigidReadyAttempts = 0;
        _lastSubscribeFrame = -1;
        _hasWeaponSignature = false;
        _wasInReloadOp = false;
        _resynthedDuringReload = false;
        _deferredReloadResynth = false;
        _deferredReloadSince = 0f;
        _hasPendingShot = false;
        _pendingShotAmmo = null;
        _pendingShotAmmo2 = null;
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
        _smoothedVertSpeedMps = 0.0;
        _lastKinematicsSampleFrame = -1;
        _airborneDebouncer.Reset();
        _liveWeaponDrawSettled = false;
        _inUpdateWeaponVariablesDepth = 0;
        _hasVanillaHandling = false;
        _lastHandlingStance = Stance.Standing;
        _lastHandlingLeftStance = false;
        _lastHandlingCanted = false;
        _lastHandlingAmmoMassKg = -1.0;
        _lastHandlingEval = HandlingEvaluation.Identity;
        Simulator.Operator.ReceiverCantRad = 0.0;
        Simulator.Operator.LeanRollRad = 0.0;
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
        _pendingDeferredResynthFrames = 0;
        _rigidReadyAttempts = 0;
        _hasWeaponSignature = false;
        _wasInReloadOp = false;
        _resynthedDuringReload = false;
        _deferredReloadResynth = false;
        _deferredReloadSince = 0f;
        _hasPendingShot = false;
        _pendingShotAmmo = null;
        _pendingShotAmmo2 = null;
        _pendingShotBypass = false;
        _pendingShotMulti = false;
        _bypassActive = true;
        _bypassReason = "No firearm";
        _lastOutput = default;
        _hasLastPlayerPos = false;
        _smoothedFwdSpeedMps = 0.0;
        _smoothedStrafeSpeedMps = 0.0;
        _smoothedVertSpeedMps = 0.0;
        _lastKinematicsSampleFrame = -1;
        _airborneDebouncer.Reset();
        _liveWeaponDrawSettled = false;
        _hasVanillaHandling = false;
        _lastHandlingCanted = false;
        _lastHandlingAmmoMassKg = -1.0;
        _lastHandlingEval = HandlingEvaluation.Identity;
        Simulator.Operator.ReceiverCantRad = 0.0;
        Simulator.Operator.LeanRollRad = 0.0;
        ClearLatchedPostureHands();
        ClearVisualizerTrace(clearMouseRates: true);
        Simulator.ClearTransientState();
        SnapshotVersion++;
        UI.Weapon3DPhysicsOverlay.ClearLiveWeapon();
    }

    /// <summary>
    /// Called once per Unity Update frame from Plugin.Update to:
    /// 1) Sample true per-frame world-space player displacement velocity (horizontal + vertical) without 50 Hz
    ///    FixedUpdate step aliasing;
    /// 2) Wait until HandsContainer.Fireport is attached to the new HandsContainer.Weapon prefab (plus
    ///    WeaponCustomizer bones), then sample rigid weapon-local 3D geometry cleanly once.
    /// </summary>
    public static void OnUnityUpdate()
    {
        if (IsActive && _localPlayer != null && _localPwa != null)
        {
            try
            {
                SamplePlayerKinematics(_localPlayer, _localPwa, Time.deltaTime);
            }
            catch { /* non-fatal */ }
        }

        if (_pendingDeferredResynthFrames > 0)
        {
            if (_localPlayer == null || _localPwa == null || _localFirearmController == null
                || _activeWeapon == null || _bypassActive
                || !ReferenceEquals(_localPlayer.HandsController, _localFirearmController))
            {
                _pendingDeferredResynthFrames = 0;
            }
            else
            {
                _pendingDeferredResynthFrames--;
                if (_pendingDeferredResynthFrames == 0)
                {
                    try
                    {
                        ResynthesizeActiveWeapon(resetSimState: false);
                    }
                    catch (Exception ex)
                    {
                        HandleSafeError("OnUnityUpdate.FoldResynth", ex);
                    }
                }
            }
        }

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
            // Never capture Weapon A's scaled AimingSpeed/AimSwayStrength before EFT's UpdateWeaponVariables()
            // recomputes clean vanilla values for the newly equipped weapon.
            _hasVanillaHandling = false;
            _pendingDeferredResynthFrames = 0;
            _hasWeaponSignature = false;
            _wasInReloadOp = false;
            _resynthedDuringReload = false;
            _deferredReloadResynth = false;
            _deferredReloadSince = 0f;
            _hasPendingShot = false;
            _pendingShotAmmo = null;
            _pendingShotAmmo2 = null;
            _pendingShotBypass = false;
            _pendingShotMulti = false;

            Weapon? weaponObj = activeWeapon?.Item as Weapon ?? mainWeaponInHands;
            bool isUnderbarrel = activeWeapon != null && activeWeapon.IsUnderbarrelWeapon;
            // Match EFT weapon identity instead of firearms.IsStationaryWeapon so dismounting AGS-30/Utes
            // (before StationaryPlayerState.Exit clears MovementContext.StationaryWeapon) never latches bypass.
            bool isStationary = weaponObj != null && (weaponObj.IsStationaryWeapon
                || (player.MovementContext?.StationaryWeapon != null
                    && ReferenceEquals(player.MovementContext.StationaryWeapon.Item, weaponObj)));
            bool isRocketLauncher = weaponObj?.Template is RocketLauncherTemplate;
            if (weaponObj == null || isStationary || isRocketLauncher
                || WeaponArchetypeDatabase.ShouldBypassToVanilla(weaponObj.Template, isUnderbarrel))
            {
                RestoreVanillaWeaponRecoil();
                _activeWeapon = weaponObj;
                _lastAmmoTemplate = null;
                _deferredResynthRetries = 0;
                _rigidReadyAttempts = 0;
                _liveWeaponDrawSettled = false;
                _lastHandlingEval = HandlingEvaluation.Identity;
                _bypassActive = true;
                _bypassReason = isUnderbarrel
                    ? "Underbarrel GL"
                    : (isStationary ? "Stationary" : (weaponObj?.Template?.weapClass ?? "Special/Bypass"));
                ClearLatchedPostureHands();
                ClearVisualizerTrace(clearMouseRates: false);
                Simulator.ClearTransientState();
                RefreshLocalHipInaccuracy();
                UI.Weapon3DPhysicsOverlay.ClearLiveWeapon();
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
            _liveWeaponDrawSettled = false;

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

            WeaponStructuralSignature sig = ComputeWeaponSignature(_activeWeapon);
            bool foldChanged = false;
            if (_hasWeaponSignature)
            {
                if (sig.StructureEquals(in _lastWeaponSignature))
                {
                    if (sig.AmmoEquals(in _lastWeaponSignature))
                    {
                        // Skip redundant 3D resynth & LiveHandTracker wipe on V-mount, V-unmount,
                        // fire-mode toggle, arm injury, and armor/backpack changes.
                        return;
                    }

                    // Only loaded ammo count/type changed (no attachment, fold, or magazine swap):
                    // update ammo mass in-place without wiping LiveHandTracker or redoing 3D rig synthesis.
                    SyncActiveWeaponAmmoMassInPlace(_activeWeapon, in sig);
                    if (_wasInReloadOp)
                        _resynthedDuringReload = true;
                    return;
                }

                foldChanged = sig.Folded != _lastWeaponSignature.Folded;
            }

            // Defer full 3D-Rigid mesh sampling while a reload operation OR weapon animation is in flight
            // so an animated magazine held in the PMC's left hand never corrupts 3D CoM or pitch/roll inertia
            // (e.g. PL-15 mag swaps). ReloadExternalMagOperation.SwitchToIdlingState() calls InitiateOperation<Idling>()
            // BEFORE WeaponModified(), so IsInReloadOperation() is already false while FirearmsAnimator.IsIdling()
            // is still false mid-clip!
            bool inReloadNow = _localFirearmController != null && _localFirearmController.IsInReloadOperation();
            FirearmsAnimator? fa = _localFirearmController != null ? _localFirearmController.FirearmsAnimator : null;
            bool animBusy = fa != null && !fa.IsIdling();
            bool inReloadOrAnim = inReloadNow || animBusy;
            if (inReloadOrAnim && !foldChanged && _lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal))
            {
                SyncActiveWeaponAmmoMassInPlace(_activeWeapon, in sig);
                if (inReloadNow)
                {
                    _wasInReloadOp = true;
                    _resynthedDuringReload = true;
                }
                _deferredReloadResynth = true;
                _deferredReloadSince = Time.unscaledTime;
                return;
            }

            // e.g. stock folded/unfolded, suppressor attached/detached, mag swapped mid-raid!
            ResynthesizeActiveWeapon(resetSimState: false);
            if (foldChanged)
            {
                // Re-measure 3D buttpad/CoM after Unity finishes applying the stock fold/unfold bone animation.
                _pendingDeferredResynthFrames = 2;
            }
            // Only queue deferred 3D retries if rigid geometry has not resolved yet AND we haven't already tried on this mounted prefab
            if (!_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal) && _rigidReadyAttempts < 2)
                _deferredResynthRetries = 6;
        }
        catch (Exception ex)
        {
            HandleSafeError("OnWeaponParametersChanged", ex);
        }
    }

    private static WeaponStructuralSignature ComputeWeaponSignature(Weapon weapon)
    {
        string tplId = weapon.TemplateId.ToString();
        bool folded = false;
        try { folded = weapon.Folded; } catch { }

        int modsHash = 0;
        try { modsHash = weapon.GetModsHashSumWithoutMag(); } catch { }

        Magazine? mag = null;
        try { mag = weapon.GetCurrentMagazine(); } catch { }
        string magId = mag != null ? (mag.Id ?? string.Empty) : string.Empty;

        bool ubglActive = false;
        try { ubglActive = _localFirearmController != null && _localFirearmController.IsInLauncherMode(); } catch { }

        int ammoCount = 0;
        int ammoHash = 17;
        try
        {
            Slot[]? chambers = weapon.Chambers;
            if (chambers != null)
            {
                for (int i = 0; i < chambers.Length; i++)
                {
                    Item? round = chambers[i]?.ContainedItem;
                    if (round != null && !(round is Ammo chamberAmmo && chamberAmmo.IsUsed))
                    {
                        ammoCount++;
                        ammoHash = unchecked(ammoHash * 31 + round.TemplateId.GetHashCode());
                    }
                }
            }

            if (mag is CylinderMagazine cyl && cyl.Camoras != null)
            {
                for (int i = 0; i < cyl.Camoras.Length; i++)
                {
                    Item? round = cyl.Camoras[i]?.ContainedItem;
                    if (round != null && !(round is Ammo camAmmo && camAmmo.IsUsed))
                    {
                        ammoCount++;
                        ammoHash = unchecked(ammoHash * 31 + round.TemplateId.GetHashCode());
                    }
                }
            }
            else if (mag != null)
            {
                var items = mag.Cartridges?._items;
                if (items != null && items.Count > 0)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        Item? stack = items[i];
                        if (stack != null)
                        {
                            int cnt = Math.Max(0, stack.StackObjectsCount);
                            ammoCount += cnt;
                            ammoHash = unchecked(ammoHash * 31 + stack.TemplateId.GetHashCode() * 17 + cnt);
                        }
                    }
                }
                else
                {
                    int cnt = Math.Max(0, mag.Count);
                    ammoCount += cnt;
                    ammoHash = unchecked(ammoHash * 31 + cnt);
                }
            }
        }
        catch { }

        return new WeaponStructuralSignature(tplId, folded, modsHash, magId, ubglActive, ammoCount, ammoHash);
    }

    private static double ComputeLiveLoadedAmmoWeightKg(Weapon weapon, double fallbackRoundKg)
    {
        double sumKg = 0.0;
        Slot[]? chambers = weapon.Chambers;
        if (chambers != null)
        {
            for (int i = 0; i < chambers.Length; i++)
            {
                Item? round = chambers[i]?.ContainedItem;
                if (round != null && !(round is Ammo chamberAmmo && chamberAmmo.IsUsed))
                    sumKg += SafeMath.FiniteClamp(round.TotalWeight, 0.0, 0.5, fallbackRoundKg);
            }
        }

        Magazine? mag = weapon.GetCurrentMagazine();
        if (mag != null)
        {
            if (mag is CylinderMagazine cyl && cyl.Camoras != null)
            {
                for (int i = 0; i < cyl.Camoras.Length; i++)
                {
                    Item? round = cyl.Camoras[i]?.ContainedItem;
                    if (round != null && !(round is Ammo camAmmo && camAmmo.IsUsed))
                        sumKg += SafeMath.FiniteClamp(round.TotalWeight, 0.0, 0.5, fallbackRoundKg);
                }
            }
            else
            {
                var items = mag.Cartridges?._items;
                if (items != null && items.Count > 0)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        Item? stack = items[i];
                        if (stack?.Template != null)
                        {
                            double perRound = SafeMath.FiniteClamp(stack.Template.Weight, 0.001, 0.400, fallbackRoundKg);
                            sumKg += perRound * Math.Max(0, stack.StackObjectsCount);
                        }
                    }
                }
                else if (mag.Count > 0)
                {
                    sumKg += mag.Count * fallbackRoundKg;
                }
            }
        }

        return SafeMath.Clamp(sumKg, 0.0, 5.0);
    }

    private static void SyncActiveWeaponAmmoMassInPlace(Weapon weapon, in WeaponStructuralSignature sig)
    {
        try
        {
            AmmoTemplate? loadedAmmo = weapon.CurrentAmmoTemplate;
            if (loadedAmmo == null)
            {
                try { loadedAmmo = weapon.GetCurrentMagazine()?.FirstRealAmmo()?.Template as AmmoTemplate; }
                catch { }
            }
            string? weapCal = weapon.Template?.ammoCaliber;
            if (loadedAmmo != null && !string.IsNullOrEmpty(weapCal) && !string.IsNullOrEmpty(loadedAmmo.Caliber)
                && !string.Equals(loadedAmmo.Caliber, weapCal, StringComparison.OrdinalIgnoreCase))
            {
                loadedAmmo = null;
            }

            AmmoPhysicsInput? updatedAmmo = null;
            if (loadedAmmo != null && !ReferenceEquals(loadedAmmo, _lastAmmoTemplate))
            {
                _lastAmmoTemplate = loadedAmmo;
                if (!string.Equals(loadedAmmo._id.ToString(), Simulator.Ammo.TemplateId, StringComparison.OrdinalIgnoreCase))
                {
                    updatedAmmo = EftWeaponSynthesizer.SynthesizeAmmo(loadedAmmo, weapCal);
                }
            }

            double fallbackKg = (updatedAmmo ?? Simulator.Ammo).CartridgeWeightKg;
            double totalKg = SafeMath.FiniteClamp(weapon.TotalWeight, 0.35, 30.0, Simulator.Mods.TotalWeaponWeightKg);
            double ammoKg = Math.Min(ComputeLiveLoadedAmmoWeightKg(weapon, fallbackKg), Math.Max(0.0, totalKg - 0.35));

            Simulator.UpdateAmmoAndWeight(updatedAmmo, totalKg, Simulator.Mods.TotalErgonomics, ammoKg);
            _lastWeaponSignature = sig;
            _hasWeaponSignature = true;
            _lastHandlingAmmoMassKg = ammoKg;

            if (_inUpdateWeaponVariablesDepth == 0)
                RefreshLocalHandlingAndStamina();

            SnapshotVersion++;
            UI.Weapon3DPhysicsOverlay.RefreshLiveWeapon();
        }
        catch { /* non-fatal */ }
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
        _lastWeaponSignature = ComputeWeaponSignature(_activeWeapon);
        _hasWeaponSignature = true;
        if (_wasInReloadOp)
            _resynthedDuringReload = true;
        _lastHandlingAmmoMassKg = Simulator.Mods.AmmoMassKg;
        if (resetSimState)
        {
            ClearVisualizerTrace(clearMouseRates: false);
        }
        // When invoked re-entrantly from inside UpdateWeaponVariables() -> Shootingg.OnWeaponParametersChanged(),
        // defer handling/sway/stamina refresh to OnAfterUpdateWeaponVariables so EFT's clean vanilla baselines
        // are captured once on exit without compounding!
        if (_inUpdateWeaponVariablesDepth == 0)
        {
            RefreshLocalHandlingAndStamina();
        }
        SnapshotVersion++;
        UI.Weapon3DPhysicsOverlay.RefreshLiveWeapon();

        if (RecoilSettings.VerboseLogging.Value)
        {
            WeaponPhysicsSnapshot s = Simulator.Snapshot;
            HandlingEvaluation he = (_inUpdateWeaponVariablesDepth > 0 && IsActive && RecoilSettings.EnablePhysicsHandling.Value)
                ? EvaluateCurrentHandling()
                : _lastHandlingEval;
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
                $"Mults: Glob={Simulator.Multipliers.GlobalRecoilScale:F2} V={Simulator.Multipliers.VerticalClimbScale:F2} H={Simulator.Multipliers.HorizontalYawScale:F2} Z={Simulator.Multipliers.KickBackZScale:F2}x{RecoilSimulator.DefaultVisualKickBackGain:F1} Punch={Simulator.Multipliers.CheekShockScale:F2} | " +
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
                : (weapon?.Template == null || weapon.Template is RocketLauncherTemplate
                    || WeaponArchetypeDatabase.ShouldBypassToVanilla(weapon.Template, isUnderbarrel: false));

            bool bypass = isBypassWeapon || ammo?.AmmoTemplate == null;
            if (multiShot && _hasPendingShot && _pendingShotMulti)
            {
                // Multi-barrel duplet (MP-43) invokes Shot() for chamber 0 then chamber 1 before one AddRecoilForce();
                // preserve chamber 0 in _pendingShotAmmo and record chamber 1 in _pendingShotAmmo2 for mixed-shell physics.
                _pendingShotAmmo2 = ammo?.AmmoTemplate;
                _pendingShotBypass = _pendingShotBypass && bypass;
                return;
            }

            _pendingShotBypass = bypass;
            _pendingShotAmmo = ammo?.AmmoTemplate;
            _pendingShotAmmo2 = null;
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
        _pendingShotAmmo2 = null;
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
            AmmoTemplate? firedAmmo2 = _hasPendingShot ? _pendingShotAmmo2 : null;
            bool isDuplet = _hasPendingShot && _pendingShotMulti;

            _hasPendingShot = false;
            _pendingShotBypass = false;
            _pendingShotMulti = false;
            _pendingShotAmmo = null;
            _pendingShotAmmo2 = null;

            if (bypassThisShot)
                return false;

            double dupletImpulseRatio = 1.0;
            if (_activeWeapon != null)
            {
                AmmoPhysicsInput? updatedAmmo = null;
                double firedCartridgeKg;

                bool isMixedDuplet = isDuplet
                    && firedAmmo != null
                    && firedAmmo2 != null
                    && !ReferenceEquals(firedAmmo, firedAmmo2)
                    && !string.Equals(firedAmmo._id.ToString(), firedAmmo2._id.ToString(), StringComparison.OrdinalIgnoreCase);

                if (isMixedDuplet)
                {
                    // Mixed-shell double-barrel duplet: sum exact weights and combine both shells' physical impulse
                    // cleanly (0.925 * (p1 + p2), reducing to exact 1.85x when both barrels hold identical shells).
                    string? cal = _activeWeapon.Template?.ammoCaliber;
                    AmmoPhysicsInput ammo1 = EftWeaponSynthesizer.SynthesizeAmmo(firedAmmo, cal);
                    AmmoPhysicsInput ammo2 = EftWeaponSynthesizer.SynthesizeAmmo(firedAmmo2, cal);
                    WeaponPhysicsSnapshot s1 = PhysicsSynthesizer.Synthesize(Simulator.Archetype, ammo1, Simulator.Mods, Simulator.Multipliers);
                    WeaponPhysicsSnapshot s2 = PhysicsSynthesizer.Synthesize(Simulator.Archetype, ammo2, Simulator.Mods, Simulator.Multipliers);
                    bool firstStronger = s1.TotalImpulseNs >= s2.TotalImpulseNs;
                    AmmoTemplate strongerTpl = firstStronger ? firedAmmo! : firedAmmo2!;
                    AmmoPhysicsInput strongerAmmo = firstStronger ? ammo1 : ammo2;
                    double baseImp = Math.Max(0.1, firstStronger ? s1.TotalImpulseNs : s2.TotalImpulseNs);
                    dupletImpulseRatio = SafeMath.Clamp((s1.TotalImpulseNs + s2.TotalImpulseNs) / (2.0 * baseImp), 0.50, 1.0);

                    _lastAmmoTemplate = strongerTpl;
                    if (!string.Equals(strongerAmmo.TemplateId, Simulator.Ammo.TemplateId, StringComparison.OrdinalIgnoreCase))
                    {
                        updatedAmmo = strongerAmmo;
                        SnapshotVersion++;
                    }
                    firedCartridgeKg = ammo1.CartridgeWeightKg + ammo2.CartridgeWeightKg;
                }
                else
                {
                    AmmoTemplate? primaryAmmo = firedAmmo ?? firedAmmo2;
                    if (primaryAmmo != null && !ReferenceEquals(primaryAmmo, _lastAmmoTemplate))
                    {
                        _lastAmmoTemplate = primaryAmmo;
                        if (!string.Equals(primaryAmmo._id.ToString(), Simulator.Ammo.TemplateId, StringComparison.OrdinalIgnoreCase))
                        {
                            updatedAmmo = EftWeaponSynthesizer.SynthesizeAmmo(primaryAmmo, _activeWeapon.Template?.ammoCaliber);
                            SnapshotVersion++;
                        }
                    }
                    firedCartridgeKg = (updatedAmmo ?? Simulator.Ammo).CartridgeWeightKg * (isDuplet ? 2.0 : 1.0);
                }

                // Zero-allocation per-shot magazine depletion capped strictly to remaining AmmoMassKg
                // so structural gun weight can never be eaten down below dry mass across reloads.
                double actualDepletedKg = Math.Min(firedCartridgeKg, Math.Max(0.0, Simulator.Mods.AmmoMassKg));
                double nextTotalKg = Math.Max(0.35, Simulator.Mods.TotalWeaponWeightKg - actualDepletedKg);
                double nextAmmoKg = Math.Max(0.0, Simulator.Mods.AmmoMassKg - actualDepletedKg);
                Simulator.UpdateAmmoAndWeight(updatedAmmo, nextTotalKg, Simulator.Mods.TotalErgonomics, nextAmmoKg);

                if (updatedAmmo != null && RecoilSettings.VerboseLogging.Value)
                {
                    WeaponPhysicsSnapshot sNow = Simulator.Snapshot;
                    Plugin.Log.LogInfo(
                        $"[AmmoSwap] {Simulator.Archetype.Name} -> {updatedAmmo.Name} ({updatedAmmo.TemplateId}, {updatedAmmo.Caliber}) | " +
                        $"p_tot={sNow.TotalImpulseNs:F2}N*s (E_r={sNow.FreeRecoilEnergyJ:F1}J)");
                }

                // Refresh live handling, sway, and ADS holding stamina smoothly as heavy boxes/drums burn down
                // (every >= 0.10 kg depleted -> ~4 rounds of 7.62x54R or ~8 rounds of 5.56x45, zero per-shot spam).
                if (_lastHandlingAmmoMassKg < 0.0 || Math.Abs(nextAmmoKg - _lastHandlingAmmoMassKg) >= 0.10)
                {
                    _lastHandlingAmmoMassKg = nextAmmoKg;
                    RefreshLocalHandlingAndStamina();
                }
            }

            // Double-barrel duplet fires both barrels together (~1.85x impulse for identical shells, exact combined
            // 0.925*(p1+p2) for mixed shells); normal shots use pure physics 1.0x.
            // For shifted-pulse hyperburst rifles (e.g. WTT-Armory AN-94), extract the external mod's hyperburst
            // multiplier cleanly by dividing incomingForce by EFT's vanilla baseline (1.0 + ammoRec/100).
            double shotScale = isDuplet ? (1.85 * dupletImpulseRatio) : 1.0;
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
            _liveWeaponDrawSettled = true;
            ApplyDynamicFiringStaminaDrain(shotScale);
            _burstShots += isDuplet ? 2 : 1;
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
            // Bypass if player is dead, in third person / FreeCam, or in buffer zone before suppressing vanilla recoil
            if (pwa.PointOfView != EPointOfView.FirstPerson
                || player.PointOfView != EPointOfView.FirstPerson
                || player.IsInBufferZone
                || (player.HealthController != null && !player.HealthController.IsAlive))
                return false;

            // Suppress EFT's secondary animation-curve WeaponRecoil on the exact live instance
            // and zero any residual curve offsets so live Enable toggles never freeze viewmodel offsets.
            SuppressVanillaWeaponRecoil(effect.WeaponRecoil);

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

            // Apply incremental plastic torso yield to world-horizon MovementContext.Rotation (Pitch < 0 is UP, Yaw > 0 is RIGHT).
            // Rotate the camera delta by Q/E LeanRollRad so world-horizon climb stays 100% aligned with the leaned weapon & camera!
            double leanRad = Simulator.Operator.LeanRollRad;
            LeanFrameRotation.WeaponToWorld(
                output.DeltaCamPitchDeg, output.DeltaCamYawDeg, leanRad,
                out double worldCamP, out double worldCamY);

            double appliedCamP = worldCamP;
            double appliedCamY = worldCamY;
            double clippedP = 0.0;
            double clippedY = 0.0;
            if ((Math.Abs(worldCamP) > 1e-6 || Math.Abs(worldCamY) > 1e-6)
                && player.MovementContext != null)
            {
                Vector2 rotBefore = player.MovementContext.Rotation;
                float newYaw = rotBefore.x + (float)worldCamY;
                float newPitch = rotBefore.y - (float)worldCamP;
                if (!float.IsNaN(newYaw) && !float.IsInfinity(newYaw) && !float.IsNaN(newPitch) && !float.IsInfinity(newPitch))
                {
                    player.MovementContext.Rotation = new Vector2(newYaw, newPitch);
                    Vector2 rotAfter = player.MovementContext.Rotation;
                    appliedCamP = -(rotAfter.y - rotBefore.y);
                    appliedCamY = Mathf.DeltaAngle(rotBefore.x, rotAfter.x);

                    double worldClipP = worldCamP - appliedCamP;
                    double worldClipY = worldCamY - appliedCamY;
                    LeanFrameRotation.WorldToWeapon(worldClipP, worldClipY, leanRad, out clippedP, out clippedY);
                    if (Math.Abs(clippedP) > 1e-4 || Math.Abs(clippedY) > 1e-4)
                    {
                        Simulator.ClipAppliedCameraDelta(clippedP, clippedY);
                    }
                }
            }

            // Smoothly decay live mouse stroke indicator rates toward zero
            float dtClamped = Mathf.Clamp(deltaTime, 0f, 0.1f);
            float mouseRateDecay = Mathf.Exp(-dtClamped / 0.14f);
            _visMouseDownRate *= mouseRateDecay;
            _visMouseRightRate *= mouseRateDecay;
            if (Math.Abs(_visMouseDownRate) < 0.05f) _visMouseDownRate = 0f;
            if (Math.Abs(_visMouseRightRate) < 0.05f) _visMouseRightRate = 0f;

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
    /// Prefix of ProceduralWeaponAnimation.UpdateWeaponVariables: tracks re-entrancy so inner
    /// Shootingg.OnWeaponParametersChanged() calls never overwrite EFT's freshly computed vanilla
    /// AimingSpeed/AimSwayStrength before OnAfterUpdateWeaponVariables captures them.
    /// </summary>
    public static void BeginUpdateWeaponVariables(ProceduralWeaponAnimation pwa)
    {
        if (ReferenceEquals(pwa, _localPwa))
            _inUpdateWeaponVariablesDepth++;
    }

    /// <summary>
    /// Finalizer of ProceduralWeaponAnimation.UpdateWeaponVariables: guarantees balanced depth decrement.
    /// </summary>
    public static void EndUpdateWeaponVariables(ProceduralWeaponAnimation pwa)
    {
        if (ReferenceEquals(pwa, _localPwa) && _inUpdateWeaponVariablesDepth > 0)
            _inUpdateWeaponVariablesDepth--;
    }

    /// <summary>
    /// Postfix of ProceduralWeaponAnimation.UpdateWeaponVariables: captures exact vanilla ADS speed &
    /// aim-in sway baselines, then applies physics-driven rotational inertia / cantilever ADS scaling
    /// without ever mutating Gunsmith ErgonomicsTotal.
    /// </summary>
    public static void OnAfterUpdateWeaponVariables(ProceduralWeaponAnimation pwa)
    {
        if (!ReferenceEquals(pwa, _localPwa) || _inUpdateWeaponVariablesDepth > 1)
            return;

        try
        {
            _vanillaAimSpeed = pwa.AimingSpeed;
            _vanillaAimSway = pwa.AimSwayStrength;
            _hasVanillaHandling = _vanillaAimSpeed > 0.01f;
            ApplyHandlingToLocalPwa(pwa);
            // EFT's UpdateWeaponVariables skips UpdateSwaySettings on normal equip/mod-swap, and calls
            // UpdateSwayFactors before our Postfix refreshes _vanillaAimSpeed. Re-run both once here so
            // heavy/cursed builds immediately get full SwaySpring overshoot and standing idle ADS sway!
            pwa.UpdateSwayFactors();
            pwa.UpdateSwaySettings();

            if (IsActive && !IsActiveWeaponStationary() && pwa.IsAiming
                && _localPlayer?.Physical != null && _localFirearmController != null)
            {
                _localPlayer.Physical.Aim(_localFirearmController.ErgonomicWeight);
            }
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Postfix of ProceduralWeaponAnimation.UpdateSwayFactors: applies true 3D mass-swinging, top-heavy
    /// roll sway, and standing offhand ADS idle sway directly on top of EFT's fresh vanilla baselines (zero compounding).
    /// </summary>
    public static void OnAfterUpdateSwayFactors(ProceduralWeaponAnimation pwa)
    {
        if (!ReferenceEquals(pwa, _localPwa))
            return;

        try
        {
            float baseBreath = pwa.IntensityByPoseLevel * pwa.IntensityByAiming;
            if (!IsActive || !RecoilSettings.EnablePhysicsHandling.Value)
            {
                if (pwa.Breath != null)
                    pwa.Breath.Intensity = baseBreath;
                return;
            }
            if (pwa.MotionReact == null)
                return;

            HandlingEvaluation eval = EvaluateCurrentHandling();
            _lastHandlingEval = eval;
            // EFT MotionReact.SwayFactors axes: X = Pitch, Y = Barrel Roll, Z = Horizontal Yaw pan.
            Vector3 sf = pwa.MotionReact.SwayFactors;
            pwa.MotionReact.SwayFactors = new Vector3(
                sf.x * (float)eval.SwayPitchMult,
                sf.y * (float)eval.SwayRollMult,
                sf.z * (float)eval.SwayYawMult);
            if (pwa.Breath != null)
                pwa.Breath.Intensity = baseBreath * (float)eval.IdleSwayMult;
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Postfix of ProceduralWeaponAnimation.UpdateSwaySettings: subtly tunes SwaySpring damping &amp; frequency
    /// on heavy / top-heavy builds so rapid mouse pans have authentic rotational settle overshoot, and
    /// immediately calls BetterSpring.Cache() so updated spring constants take effect with zero NaN _zb hazard.
    /// </summary>
    public static void OnAfterUpdateSwaySettings(ProceduralWeaponAnimation pwa)
    {
        if (!ReferenceEquals(pwa, _localPwa))
            return;
        if (pwa.HandsContainer == null || pwa.HandsContainer.SwaySpring == null)
            return;

        try
        {
            BetterSpring swaySpring = pwa.HandsContainer.SwaySpring;
            if (!IsActive || !RecoilSettings.EnablePhysicsHandling.Value)
            {
                // EFT's UpdateSwaySettings writes vanilla _dampingRatio/_angularFrequency without calling Cache();
                // re-cache here so restored vanilla spring coefficients take effect cleanly.
                swaySpring.Cache();
                return;
            }

            HandlingEvaluation eval = EvaluateCurrentHandling();
            _lastHandlingEval = eval;
            swaySpring._dampingRatio = Mathf.Clamp(
                swaySpring._dampingRatio * (float)eval.SpringDampingMult, 0.25f, 1.5f);
            swaySpring._angularFrequency = Mathf.Clamp(
                swaySpring._angularFrequency * (float)eval.SpringFreqMult, 2.0f, 30.0f);
            swaySpring.Cache();
        }
        catch { /* non-fatal */ }
    }

    /// <summary>
    /// Prefix of Physical.Aim(float mass): replaces EFT's flat sqrt(ErgonomicWeight) ADS holding mass with
    /// torque-based holding mass (anchored at ~20s PKM standing ADS, ~55s M4A1 at Str 0) while preserving 100% of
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
    /// Prefix of MovementContext.DirectApplyMotion: slows forward walking directly from the simulator's
    /// live rearward shoulder compression force (instant onset on shot 1, ~120 ms clean release when firing
    /// ends, zero lingering lag), without ever reversing velocity into walls or accelerating backpedaling.
    /// </summary>
    public static void OnBeforeDirectApplyMotion(MovementContext mc, ref Vector3 motion, float deltaTime)
    {
        double shoulderPushN = Simulator.LastShoulderForceN;
        if (!IsActive || !RecoilSettings.EnableRecoilWalkDrag.Value
            || RecoilSettings.RecoilWalkDragScale.Value <= 1e-4f
            || shoulderPushN <= 1.0)
            return;
        if (_localPlayer == null || !ReferenceEquals(mc, _localPlayer.MovementContext))
            return;
        if (mc.IsInMountedState || mc.IsInPronePose || !mc.IsGrounded || mc.IsSprintEnabled)
            return;

        try
        {
            Vector3 look = _localPlayer.LookDirection;
            float lx = look.x;
            float lz = look.z;
            float magSq = lx * lx + lz * lz;
            if (magSq < 1e-4f)
                return;
            float horizMag = Mathf.Sqrt(magSq);
            float lookMag = look.magnitude;
            // Project rearward impulse onto the horizontal plane (cos(pitch)) so firing steeply up/down
            // does not apply full horizontal walk drag.
            float cosPitch = lookMag > 1e-4f ? Mathf.Clamp01(horizMag / lookMag) : 1f;
            float invMag = 1f / horizMag;
            float fx = lx * invMag;
            float fz = lz * invMag;

            float fwdComp = motion.x * fx + motion.z * fz;
            if (fwdComp <= 1e-5f)
                return;

            float gearKg = _localPlayer.Physical != null ? Mathf.Clamp(_localPlayer.Physical.PreviousWeight, 0f, 100f) : 12f;
            double pmcMassKg = 78.0 + gearKg;
            double dragFrac = WeaponHandlingModel.ComputeForwardWalkDragFraction(
                shoulderPushN * cosPitch, pmcMassKg, RecoilSettings.RecoilWalkDragScale.Value);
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
            // Check HandsStamina.ForceMode only (not leg Stamina.ForceMode): vanilla Berserk sets both,
            // while FIKA's DisableLegStamina sets leg Stamina.ForceMode independently of DisableArmStamina.
            if (hands.ForceMode)
                return;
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

            // EFT actualYaw = RIGHT (+), actualPitchDown = DOWN (+ -> pitch UP = -actualPitchDown).
            // Rotate world-horizon mouse delta into the leaned weapon frame before CompensationAware unwind,
            // then rotate the filtered camera output back to world horizon so leaned diagonal counter-pulls
            // unwind recoil cleanly along the leaned pitch/yaw axes (at CameraClimbScale == 1.0, diff == 0).
            double leanRad = Simulator.Operator.LeanRollRad;
            LeanFrameRotation.WorldToWeapon(-actualPitchDown, actualYaw, leanRad, out double weapMouseUp, out double weapMouseRight);
            Simulator.FilterExternalMouseInput(weapMouseUp, weapMouseRight, out double weapCamUpDeg, out double weapCamRightDeg);
            LeanFrameRotation.WeaponToWorld(weapCamUpDeg, weapCamRightDeg, leanRad, out double camUpDeg, out double camRightDeg);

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

        // Live canted-sight receiver roll (from EFT's smoothed _scopeRotation Y angle; ~ -45 deg on right-rail RDS)
        // and true camera-up roll around forward axis (+ = CW right). Pitch cheek-shock leaves camUp orthogonal to
        // refRight, so camera-up roll has zero recoil feedback; falls back to SmoothedTilt*PossibleTilt during freelook,
        // blindfire, or near zenith/nadir, and lifts the roll clamp for prone side-roll (Alt+Q/E).
        float cantDeg = Mathf.DeltaAngle(0f, pwa._scopeRotation.eulerAngles.y);
        op.ReceiverCantRad = Math.Abs(cantDeg) >= 2.0f
            ? SafeMath.Clamp(cantDeg * SafeMath.DegToRad, -1.05, 1.05)
            : 0.0;
        bool isFreelookOrBlindfire = player.MouseLookControl
            || Math.Abs(player.HeadRotation.x) > 1.0f
            || Math.Abs(player.HeadRotation.y) > 1.0f
            || Math.Abs(pwa.BlindfireBlender.Value) > 0.1f
            || (mc != null && mc.BlindFire != 0);
        bool isProneSideRoll = mc != null && mc.IsInPronePose && mc.Step != 0;
        double maxRollRad = isProneSideRoll ? LeanFrameRotation.MaxProneRollRad : LeanFrameRotation.MaxLeanRollRad;
        Transform? camTf = pwa.HandsContainer != null && pwa.HandsContainer.CameraTransform != null
            ? pwa.HandsContainer.CameraTransform
            : (Camera.main != null ? Camera.main.transform : null);
        if (!isFreelookOrBlindfire && camTf != null)
        {
            Vector3 cu = camTf.up;
            Vector3 cf = camTf.forward;
            if (LeanFrameRotation.TryComputeCameraRollRad(cu.x, cu.y, cu.z, cf.x, cf.y, cf.z, out double realRollRad, maxRollRad))
            {
                op.LeanRollRad = realRollRad;
            }
            else
            {
                float leanDeg = Mathf.Clamp(pwa.SmoothedTilt * pwa.PossibleTilt * 2.0f, -20.0f, 20.0f);
                op.LeanRollRad = Math.Abs(leanDeg) >= 1.5f ? leanDeg * SafeMath.DegToRad : 0.0;
            }
        }
        else
        {
            float leanDeg = Mathf.Clamp(pwa.SmoothedTilt * pwa.PossibleTilt * 2.0f, -20.0f, 20.0f);
            op.LeanRollRad = Math.Abs(leanDeg) >= 1.5f ? leanDeg * SafeMath.DegToRad : 0.0;
        }

        // Resync live loaded ammo mass once after non-external-mag reloads (tube shotguns, revolvers,
        // internal-mag rifles, double-barrels, single-shots) that never invoke UpdateWeaponVariables().
        bool inReloadNow = _localFirearmController != null && _localFirearmController.IsInReloadOperation();
        FirearmsAnimator? fa = _localFirearmController != null ? _localFirearmController.FirearmsAnimator : null;
        if (inReloadNow)
        {
            if (!_wasInReloadOp)
            {
                _wasInReloadOp = true;
                _resynthedDuringReload = false;
            }
        }
        else if (_wasInReloadOp)
        {
            _wasInReloadOp = false;
            bool alreadySynced = _resynthedDuringReload;
            _resynthedDuringReload = false;
            if (_activeWeapon != null && !_deferredReloadResynth)
            {
                WeaponStructuralSignature reloadSig = ComputeWeaponSignature(_activeWeapon);
                if (!alreadySynced || !_hasWeaponSignature || !reloadSig.AmmoEquals(in _lastWeaponSignature))
                {
                    SyncActiveWeaponAmmoMassInPlace(_activeWeapon, in reloadSig);
                }
            }
        }

        // Drain deferred reload/animation 3D-Rigid resynth independently once both reload operation AND
        // weapon animation have finished (or after a 2.0s safety timeout), so magazine/bolt transforms
        // are seated at their resting idle pose before re-sampling 3D CoM and inertia.
        if (_deferredReloadResynth
            && !inReloadNow
            && (fa == null || fa.IsIdling() || Time.unscaledTime - _deferredReloadSince >= 2.0f))
        {
            _deferredReloadResynth = false;
            _deferredReloadSince = 0f;
            if (_activeWeapon != null)
            {
                _pendingDeferredResynthFrames = Math.Max(_pendingDeferredResynthFrames, 1);
            }
        }

        // Mark initial draw/equip animation settled once rigid 3D geometry is ready and animator enters idle
        if (!_liveWeaponDrawSettled && !IsPendingRigidResynth)
        {
            if (fa != null && fa.IsIdling())
                _liveWeaponDrawSettled = true;
        }

        // Sample & latch rigid HandsHierarchy IK hand target per (Ads, LeftStance) posture when idle & settled
        bool liveHandsChanged = UpdateLivePostureHands(player, pwa, _localFirearmController, op, deltaTime);

        // Refresh posture-gated handling, sway, and ADS stamina whenever Stance, Shoulder Swap, Canted Sight, or Live Hold transitions
        bool stanceChanged = op.Stance != _lastHandlingStance;
        bool shoulderChanged = op.LeftStance != _lastHandlingLeftStance;
        bool isCantedNow = Math.Abs(op.ReceiverCantRad) > 0.35;
        bool cantedChanged = isCantedNow != _lastHandlingCanted;
        if (stanceChanged || shoulderChanged || cantedChanged || liveHandsChanged)
        {
            _lastHandlingStance = op.Stance;
            _lastHandlingLeftStance = op.LeftStance;
            _lastHandlingCanted = isCantedNow;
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

        // Ensure player displacement kinematics are fresh even if FixedUpdate ticks before Unity Update
        if (_lastKinematicsSampleFrame != Time.frameCount)
        {
            SamplePlayerKinematics(player, pwa, deltaTime);
        }

        if (pwa.IsMountedState)
        {
            op.MoveSpeedFactor = 0.0;
            op.MoveForwardFactor = 0.0;
            op.MoveStrafeFactor = 0.0;
            op.IsAirborne = _airborneDebouncer.Update(isGrounded: true, isMounted: true, verticalSpeedMps: 0.0, dtSeconds: deltaTime);
        }
        else
        {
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
            bool grounded = mc == null || mc.IsGrounded;
            op.IsAirborne = _airborneDebouncer.Update(grounded, isMounted: false, _smoothedVertSpeedMps, deltaTime);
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
            else if (hc is OfflineHealthController ohc)
            {
                // Zero-allocation Hideout shooting-range path (avoids BaseHealthController.IsBodyPartBroken LINQ)
                bool broken = false;
                var effects = ohc.Effects;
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
            else if (hc is NetworkHealthController nhc)
            {
                bool broken = false;
                var effects = nhc.Effects;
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

    private static void SamplePlayerKinematics(Player player, ProceduralWeaponAnimation pwa, float rawDt)
    {
        _lastKinematicsSampleFrame = Time.frameCount;
        Vector3 curPos = player.Position;
        if (pwa.IsMountedState)
        {
            _lastPlayerPos = curPos;
            _hasLastPlayerPos = true;
            _smoothedFwdSpeedMps = 0.0;
            _smoothedStrafeSpeedMps = 0.0;
            _smoothedVertSpeedMps = 0.0;
            return;
        }

        float dt = Mathf.Clamp(rawDt, 0.0005f, 0.10f);
        double instFwd = 0.0;
        double instStrafe = 0.0;
        double instVert = 0.0;

        if (_hasLastPlayerPos && dt > 1e-4f)
        {
            float dx = curPos.x - _lastPlayerPos.x;
            float dy = curPos.y - _lastPlayerPos.y;
            float dz = curPos.z - _lastPlayerPos.z;
            // Subtract moving-platform displacement (Armored Train) so standing still on a moving train
            // does not trigger full-speed sprint movement penalties.
            MovementContext? mc = player.MovementContext;
            if (mc != null && (mc.Platform != null || mc.PlatformMotion.sqrMagnitude > 1e-8f))
            {
                Vector3 pm = mc.PlatformMotion;
                dx -= pm.x;
                dy -= pm.y;
                dz -= pm.z;
            }
            float distSq3 = dx * dx + dy * dy + dz * dz;
            // Guard teleports / scene transitions (> 2.5 m in one frame)
            if (distSq3 > 1e-8f && distSq3 < 6.25f)
            {
                double invDt = 1.0 / dt;
                instVert = dy * invDt;
                float horizSq = dx * dx + dz * dz;
                if (horizSq > 1e-8f)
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
                        instFwd = (dx * fx + dz * fz) * invDt;
                        instStrafe = (dx * rx + dz * rz) * invDt;
                    }
                    else
                    {
                        instFwd = Math.Sqrt(horizSq) * invDt;
                    }
                }
            }
        }
        _lastPlayerPos = curPos;
        _hasLastPlayerPos = true;

        double alphaH = 1.0 - Math.Exp(-dt / 0.07);
        double alphaV = 1.0 - Math.Exp(-dt / 0.04);
        _smoothedFwdSpeedMps += (instFwd - _smoothedFwdSpeedMps) * alphaH;
        _smoothedStrafeSpeedMps += (instStrafe - _smoothedStrafeSpeedMps) * alphaH;
        _smoothedVertSpeedMps += (instVert - _smoothedVertSpeedMps) * alphaV;
        if (Math.Abs(_smoothedFwdSpeedMps) < 0.02) _smoothedFwdSpeedMps = 0.0;
        if (Math.Abs(_smoothedStrafeSpeedMps) < 0.02) _smoothedStrafeSpeedMps = 0.0;
        if (Math.Abs(_smoothedVertSpeedMps) < 0.05) _smoothedVertSpeedMps = 0.0;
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
            if (_localPwa != null && _localPwa.HandsContainer != null && _localPwa.HandsContainer.SwaySpring != null)
            {
                BetterSpring swaySpring = _localPwa.HandsContainer.SwaySpring;
                if (EFTHardSettings.Instance != null)
                {
                    float t = _localPwa._swayFactor + _localPwa.Overweight;
                    float vanillaDamp = Mathf.Lerp(
                        EFTHardSettings.Instance.SWAY_DAMPING_NORMAL_DAMAGED.x,
                        EFTHardSettings.Instance.SWAY_DAMPING_NORMAL_DAMAGED.y,
                        t);
                    float vanillaFreq = Mathf.Lerp(
                        EFTHardSettings.Instance.SWAY_FREQ_NORMAL_DAMAGED.x,
                        EFTHardSettings.Instance.SWAY_FREQ_NORMAL_DAMAGED.y,
                        t);
                    if (vanillaFreq > 0.1f && !float.IsNaN(vanillaDamp) && !float.IsNaN(vanillaFreq))
                    {
                        swaySpring._dampingRatio = vanillaDamp;
                        swaySpring._angularFrequency = vanillaFreq;
                    }
                }
                swaySpring.Cache();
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
