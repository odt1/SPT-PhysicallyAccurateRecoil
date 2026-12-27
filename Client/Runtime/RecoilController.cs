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

    private static readonly RecoilSimulator Simulator = new(seed: 1337, strictSandboxParity: false);

    private static Player? _localPlayer;
    private static ProceduralWeaponAnimation? _localPwa;
    private static Player.FirearmController? _localFirearmController;
    private static NewRecoilShotEffect? _localEffect;
    private static Weapon? _activeWeapon;
    private static bool _bypassActive = true;
    private static string _bypassReason = "No weapon";
    private static bool _savedWeaponRecoilEnable = true;
    private static bool _weaponRecoilSuppressed;
    private static int _deferredResynthRetries;

    // Shot handoff from FirearmController.Shot / InitiateShot -> NewRecoilShotEffect.AddRecoilForce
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
    private static BurstSummary _lastSettledBurst;
    private static BurstSummary _prevSettledBurst;
    private static float _lastRibcageScale = 1.0f;

    // Public read-only accessors for Debug HUD
    public static bool IsActive => RecoilSettings.Enabled.Value && !_latchedOffByErrors && !_bypassActive && _localEffect != null;
    public static bool IsLatchedOff => _latchedOffByErrors;
    public static bool IsBypassed => _bypassActive;
    public static string BypassReason => _bypassReason;
    public static RecoilSimulator Sim => Simulator;
    public static SimOutput LastOutput => _lastOutput;
    public static EftWeaponSynthesizer.SynthesisDiagnostics LastDiag => _lastDiag;
    public static AxisMapping Axes => _axes;
    public static float LastRibcageScale => _lastRibcageScale;
    public static string ActiveWeaponName => Simulator.Archetype.Name;
    public static string ActiveAmmoName => Simulator.Ammo.Name;

    public static BurstSummary CurrentOrLastBurst => _burstShots > 0
        ? new BurstSummary(
            Simulator.Archetype.Name, _burstShots, _burstPeakHandP, _burstPeakHandYAbs,
            _burstPeakZmm, _burstPeakShockDeg, _burstTotalCamP, _burstTotalCamY,
            _burstStance, _burstAds, isLive: true)
        : _lastSettledBurst;

    public static BurstSummary PreviousBurst => _burstShots > 0 ? _lastSettledBurst : _prevSettledBurst;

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
    }

    public static void ResetSession(string reason)
    {
        RestoreVanillaWeaponRecoil();
        _localPlayer = null;
        _localPwa = null;
        _localFirearmController = null;
        _localEffect = null;
        _activeWeapon = null;
        _bypassActive = true;
        _bypassReason = reason;
        _deferredResynthRetries = 0;
        _hasPendingShot = false;
        _pendingShotAmmo = null;
        _pendingShotBypass = false;
        _pendingShotMulti = false;
        _consecutiveErrors = 0;
        _latchedOffByErrors = false;
        _lastOutput = default;
        _lastSettledBurst = default;
        _prevSettledBurst = default;
        _lastRibcageScale = 1.0f;
        ResetBurstStats();
        Simulator.ClearTransientState();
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
            if (_localPlayer == null || _activeWeapon == null || _bypassActive)
            {
                _deferredResynthRetries = 0;
                return;
            }

            Transform? weaponTf = _localPwa?.HandsContainer?.Weapon;
            Transform? fireport = _localFirearmController?.CurrentFireport?.Original ?? _localPwa?.HandsContainer?.Fireport;
            bool rigidReady = weaponTf != null && fireport != null && fireport.IsChildOf(weaponTf);
            _deferredResynthRetries--;

            if (rigidReady)
            {
                ResynthesizeActiveWeapon(resetSimState: false);
                if (_lastDiag.GeometrySource.StartsWith("3D-Rigid", StringComparison.Ordinal))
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

            Player player = firearms._player;
            ProceduralWeaponAnimation? pwa = player.ProceduralWeaponAnimation;
            NewRecoilShotEffect? newEffect = shotEffector.CurrentRecoilEffect as NewRecoilShotEffect
                ?? shotEffector.NewShotRecoil;

            if (pwa == null || newEffect == null)
            {
                _bypassActive = true;
                _bypassReason = "No NewRecoilShotEffect";
                return;
            }

            if (!ReferenceEquals(_localEffect, newEffect))
            {
                RestoreVanillaWeaponRecoil();
                _localEffect = newEffect;
                _savedWeaponRecoilEnable = newEffect.WeaponRecoil != null && newEffect.WeaponRecoil.Enable;
                _weaponRecoilSuppressed = false;
            }

            _localPlayer = player;
            _localPwa = pwa;
            _localFirearmController = firearms;
            _axes = DeriveAxisMapping(newEffect);

            Weapon? weaponObj = activeWeapon?.Item as Weapon ?? mainWeaponInHands;
            bool isUnderbarrel = activeWeapon != null && activeWeapon.IsUnderbarrelWeapon;
            if (weaponObj == null || WeaponArchetypeDatabase.ShouldBypassToVanilla(weaponObj.Template, isUnderbarrel))
            {
                RestoreVanillaWeaponRecoil();
                _activeWeapon = weaponObj;
                _bypassActive = true;
                _bypassReason = isUnderbarrel ? "Underbarrel GL" : (weaponObj?.Template?.weapClass ?? "Special/Bypass");
                Simulator.ClearTransientState();
                return;
            }

            _activeWeapon = weaponObj;
            _bypassActive = false;
            _bypassReason = string.Empty;
            _consecutiveErrors = 0;

            ResynthesizeActiveWeapon(resetSimState: true);
            // Retry up to 15 frames until Fireport is parented under the new Weapon prefab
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

            // e.g. stock folded/unfolded, suppressor attached/detached, mag swapped mid-raid!
            ResynthesizeActiveWeapon(resetSimState: false);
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
        var (arch, ammo, mods, diag) = EftWeaponSynthesizer.SynthesizeWeapon(_activeWeapon, _localFirearmController, _localPwa);
        _lastDiag = diag;
        Simulator.SetWeapon(arch, ammo, mods, resetState: resetSimState);

        if (RecoilSettings.VerboseLogging.Value)
        {
            WeaponPhysicsSnapshot s = Simulator.Snapshot;
            Plugin.Log.LogInfo(
                $"[Synth] {arch.Name} ({diag.WeaponTemplateId}, {diag.WeaponClass}, {arch.Action}{(arch.IsFallbackArchetype ? ", FALLBACK" : "")}, {arch.Rpm:F0} RPM) | " +
                $"M={s.WeaponMassKg:F2}kg (bar={mods.BarrelWeightKg:F2} muz={mods.MuzzleWeightKg:F2} stk={mods.StockWeightKg:F2} mag={mods.AmmoMassKg:F2}) | " +
                $"I_p={s.PitchInertia:F3} I_y={s.YawInertia:F3} | Ergo={mods.TotalErgonomics:F0} Dur={mods.Durability:F0}% SF={mods.DirectSpeedFactor:F3}");
            Plugin.Log.LogInfo(
                $"  [Ammo] {ammo.Name} ({ammo.TemplateId}, {ammo.Caliber}) | BM={ammo.BulletMassGrams:F2}g x{ammo.ProjectileCount} -> Ejecta={ammo.ComputeTotalEjectaKg() * 1000.0:F1}g Powder={ammo.ComputePowderMassKg() * 1000.0:F2}g | " +
                $"v={ammo.InitialSpeedMps:F0}->{s.ActualVelocityMps:F0}m/s | p_b={s.BulletImpulseNs:F2} + p_g={s.RawGasImpulseNs:F2}->{s.EffectiveGasImpulseNs:F2} ({s.GasFraction * 100:F0}%) = p_tot={s.TotalImpulseNs:F2}N*s (E_r={s.FreeRecoilEnergyJ:F1}J)");
            Plugin.Log.LogInfo(
                $"  [Mods] Barrel: {diag.BarrelDetail} | Muzzle: {diag.MuzzleDetail} [cut -{s.BrakeReductionPct:F1}%, comp={s.CompTorqueNms:F4}, bp={s.EffectiveBackpressure:F2}]");
            Plugin.Log.LogInfo(
                $"  [Rig ] Stock: {diag.StockDetail} [coup={s.StockCoupling * 100:F0}%, h={s.BoreOffsetM * 1000:F1}mm] | {diag.ForegripHandguardGasDetail}");
            Plugin.Log.LogInfo(
                $"  [Geo ] {diag.GeometrySource}: {diag.RigidGeoDetail} | L_muz={s.MuzzleDistM * 100:F1}cm reach={s.EffectiveHandguardReachM * 100:F1}cm ({s.HandLeverage:F2}x) | " +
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

            bool isBypassWeapon = weapon?.Template == null
                || WeaponArchetypeDatabase.ShouldBypassToVanilla(weapon.Template, isUnderbarrel: false);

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
        if (!ReferenceEquals(effect, _localEffect))
            return false;

        if (!RecoilSettings.Enabled.Value || _latchedOffByErrors || _bypassActive)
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
                if (firedAmmo != null && !string.Equals(firedAmmo._id.ToString(), Simulator.Ammo.TemplateId, StringComparison.OrdinalIgnoreCase))
                {
                    updatedAmmo = EftWeaponSynthesizer.SynthesizeAmmo(firedAmmo, _activeWeapon.Template?.ammoCaliber);
                }

                // Refresh live TotalWeight (automatic per-shot magazine depletion!) and ErgonomicsTotal
                Simulator.UpdateAmmoAndWeight(updatedAmmo, _activeWeapon.TotalWeight, _activeWeapon.ErgonomicsTotal);
            }

            // Double-barrel duplet fires both barrels together (~1.85x impulse); normal shots use pure physics 1.0x
            double shotScale = isDuplet ? 1.85 : 1.0;
            Simulator.FireShot(shotScale);
            if (_burstShots == 0)
            {
                _burstStance = Simulator.Operator.Stance;
                _burstAds = Simulator.Operator.Ads;
            }
            _burstShots++;
            _burstIdleTimer = 0.0;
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
        if (!ReferenceEquals(effect, _localEffect))
            return false;

        if (!RecoilSettings.Enabled.Value || _latchedOffByErrors || _bypassActive)
            return false;

        Player? player = _localPlayer;
        ProceduralWeaponAnimation? pwa = _localPwa;
        if (player == null || pwa == null || !effect.RecoilEffectOn)
            return false;

        try
        {
            // Suppress EFT's secondary animation-curve WeaponRecoil while our physics engine owns recoil
            if (effect.WeaponRecoil != null && effect.WeaponRecoil.Enable)
            {
                if (!_weaponRecoilSuppressed)
                {
                    _savedWeaponRecoilEnable = true;
                    _weaponRecoilSuppressed = true;
                }
                effect.WeaponRecoil.Enable = false;
            }

            // Bypass if player is dead, in third person, or in buffer zone
            if (pwa.PointOfView != EPointOfView.FirstPerson
                || player.IsInBufferZone
                || (player.HealthController != null && !player.HealthController.IsAlive))
                return false;

            PollOperatorState(player, pwa);

            bool triggerHeld = _localFirearmController != null && _localFirearmController.autoFireOn;
            SimOutput output = Simulator.Step(deltaTime, triggerHeld);
            _lastOutput = output;

            // Track live burst peaks (zero allocations; logs 1 summary line once burst settles when VerboseLogging=ON)
            if (_burstShots > 0)
            {
                if (output.HandPitchDeg > _burstPeakHandP) _burstPeakHandP = output.HandPitchDeg;
                double absY = Math.Abs(output.HandYawDeg);
                if (absY > _burstPeakHandYAbs) _burstPeakHandYAbs = absY;
                double zMm = output.HandPosZMeters * 1000.0;
                if (zMm > _burstPeakZmm) _burstPeakZmm = zMm;
                if (output.CheekShockDeg > _burstPeakShockDeg) _burstPeakShockDeg = output.CheekShockDeg;
                _burstTotalCamP += output.DeltaCamPitchDeg;
                _burstTotalCamY += output.DeltaCamYawDeg;

                if (!triggerHeld)
                    _burstIdleTimer += deltaTime;
                else
                    _burstIdleTimer = 0.0;

                // Wait for heavy low-ergo rifles to finish settling (up to 1.2s) before printing EndSplit
                if (_burstIdleTimer >= 0.35 && (Math.Abs(output.HandPitchDeg) < 0.05 || _burstIdleTimer >= 1.2))
                {
                    if (_lastSettledBurst.Shots > 0)
                        _prevSettledBurst = _lastSettledBurst;

                    _lastSettledBurst = new BurstSummary(
                        Simulator.Archetype.Name, _burstShots, _burstPeakHandP, _burstPeakHandYAbs,
                        _burstPeakZmm, _burstPeakShockDeg, _burstTotalCamP, _burstTotalCamY,
                        _burstStance, _burstAds, isLive: false);

                    if (RecoilSettings.VerboseLogging.Value)
                    {
                        Plugin.Log.LogInfo(
                            $"[Burst] {Simulator.Archetype.Name} | {_burstShots} rd ({_burstStance}, {(_burstAds ? "ADS" : "Hip")}) | " +
                            $"Peak HandP={_burstPeakHandP:+0.00;-0.00}deg HandY=+-{_burstPeakHandYAbs:0.00}deg HandZ={_burstPeakZmm:F1}mm Shock={_burstPeakShockDeg:+0.00;-0.00}deg | " +
                            $"Net CamClimb={_burstTotalCamP:+0.00;-0.00}deg CamYaw={_burstTotalCamY:+0.00;-0.00}deg | EndSplit={output.HandPitchDeg:+0.00;-0.00}deg");
                    }
                    ResetBurstStats();
                }
            }

            // Write straight into NewRecoilShotEffect's Current vectors so ODT-EngineFixes ViewmodelInterpolation
            // seamlessly blends between 50 Hz ticks at 144+ FPS!
            // Normalize rearward HandPositionRecoil by live RibcageScaleCurrent so visual Z kickback is identical
            // across ANY FOV setting (50..75) and third-party FOV mods (like FOVFix).
            float ribcageScale = player.RibcageScaleCurrent;
            _lastRibcageScale = (!float.IsNaN(ribcageScale) && ribcageScale > 0.1f) ? ribcageScale : 1.0f;
            float zScaleComp = 1.0f / Mathf.Clamp(_lastRibcageScale, 0.35f, 2.0f);
            WriteRecoilVectors(effect, in output, zScaleComp);

            // Apply incremental plastic torso yield to MovementContext.Rotation (Pitch < 0 is UP, Yaw > 0 is RIGHT)
            if ((Math.Abs(output.DeltaCamPitchDeg) > 1e-6 || Math.Abs(output.DeltaCamYawDeg) > 1e-6)
                && player.MovementContext != null
                && !player.MouseLookControl)
            {
                Vector2 rot = player.MovementContext.Rotation;
                float newYaw = rot.x + (float)output.DeltaCamYawDeg;
                float newPitch = rot.y - (float)output.DeltaCamPitchDeg;
                if (!float.IsNaN(newYaw) && !float.IsInfinity(newYaw) && !float.IsNaN(newPitch) && !float.IsInfinity(newPitch))
                {
                    player.MovementContext.Rotation = new Vector2(newYaw, newPitch);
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
    /// Compensation-Aware mouse filter hooked on Player.Rotate(Vector2 deltaRotation, bool ignoreClamp).
    /// Measures effective post-sensitivity/armor/scope-zoom rotation degrees so unwinding matches the exact
    /// angle EFT applies at any sensitivity, armor penalty, or optic zoom.
    /// When CameraClimbScale == 1.0 (default Pure Physics / CS), deltaRotation passes through 100% untouched.
    /// </summary>
    public static void FilterLocalPlayerRotate(Player player, ref Vector2 deltaRotation, bool ignoreClamp)
    {
        if (!ReferenceEquals(player, _localPlayer) || !IsActive)
            return;

        if (player.MouseLookControl || !RecoilSettings.CompensationAware.Value)
            return;

        try
        {
            if (deltaRotation.sqrMagnitude < 1e-10f)
                return;

            // Compute exact post-armor/post-scope-zoom degrees that MovementState.Rotate will apply
            Vector2 effDelta = deltaRotation;
            if (!ignoreClamp && player.CurrentManagedState != null)
            {
                Vector3 clamped = player.CurrentManagedState.ClampRotation(deltaRotation);
                if (!float.IsNaN(clamped.x) && !float.IsNaN(clamped.y))
                    effDelta = new Vector2(clamped.x, clamped.y);
            }

            if (effDelta.sqrMagnitude < 1e-10f)
                return;

            // EFT effDelta.x = yaw RIGHT (+), effDelta.y = pitch DOWN (+ -> pitch UP = -y)
            Simulator.FilterExternalMouseInput(-effDelta.y, effDelta.x, out double camUpDeg, out double camRightDeg);

            // Only scale deltaRotation when CameraClimbScale < 1.0 changed the camera share;
            // at CameraClimbScale == 1.0, ratio == 1.0 so deltaRotation stays 100% raw native EFT!
            if (SafeMath.IsFinite(camUpDeg) && Math.Abs(effDelta.y) > 1e-7f)
            {
                double desiredY = -camUpDeg;
                double ratioY = desiredY / effDelta.y;
                if (SafeMath.IsFinite(ratioY) && Math.Abs(ratioY - 1.0) > 1e-5)
                    deltaRotation.y = (float)(deltaRotation.y * SafeMath.Clamp(ratioY, 0.0, 1.0));
            }
            if (SafeMath.IsFinite(camRightDeg) && Math.Abs(effDelta.x) > 1e-7f)
            {
                double ratioX = camRightDeg / effDelta.x;
                if (SafeMath.IsFinite(ratioX) && Math.Abs(ratioX - 1.0) > 1e-5)
                    deltaRotation.x = (float)(deltaRotation.x * SafeMath.Clamp(ratioX, 0.0, 1.0));
            }
        }
        catch (Exception ex)
        {
            HandleSafeError("FilterLocalPlayerRotate", ex);
        }
    }

    private static void PollOperatorState(Player player, ProceduralWeaponAnimation pwa)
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
        op.Moving = mc != null && mc.CharacterMovementSpeed > 0.15f && mc.Velocity.sqrMagnitude > 0.04f;

        // 2. Arm stamina (0..1)
        if (player.Physical?.HandsStamina != null)
            op.Stamina = SafeMath.FiniteClamp(player.Physical.HandsStamina.NormalValue, 0.0, 1.0, 1.0);
        else
            op.Stamina = 1.0;

        // 3. Injured / fractured / blacked arms
        IHealthController? hc = player.HealthController;
        if (hc != null)
        {
            op.ArmInjured = hc.IsBodyPartBroken(EBodyPart.LeftArm)
                || hc.IsBodyPartBroken(EBodyPart.RightArm)
                || hc.IsBodyPartDestroyed(EBodyPart.LeftArm)
                || hc.IsBodyPartDestroyed(EBodyPart.RightArm);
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

    private static int ResolveWeaponSkillLevel(SkillManager skills, Weapon weapon)
    {
        try
        {
            Type type = weapon.GetType();
            if (typeof(BaseAssault).IsAssignableFrom(type))
                type = typeof(BaseAssault);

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
            effect.HandPositionRecoil.Offset = Vector3.zero;
            effect.HandPositionRecoil.Velocity = Vector3.zero;
            effect.HandPositionRecoil.ForceAccumulatorLimitless = Vector3.zero;
            effect.HandPositionRecoil.NeedUpdate = false;
            effect.HandPositionRecoil.UseOffset = false;
        }

        // 2. Hand Rotation (pitch, yaw, roll in degrees around RecoilPivot)
        if (effect.HandRotationRecoil != null)
        {
            Vector3 rot = Vector3.zero;
            rot[_axes.RotPitchAxis] = (float)o.HandPitchDeg * _axes.RotPitchSign;
            rot[_axes.RotYawAxis] = (float)o.HandYawDeg * _axes.RotYawSign;
            rot[_axes.RotRollAxis] = (float)o.HandRollDeg * _axes.RotRollSign;
            effect.HandRotationRecoil.Current = rot;
            effect.HandRotationRecoil.Offset = Vector3.zero;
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
            effect.CameraRotationRecoil.Offset = Vector3.zero;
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

                // In NewRecoilShotEffect.CalculateRecoilDirection (angle=90 deg):
                // FromAxis 0 (X) = -sin(90)*rotPower (NEGATIVE for upward pitch)
                // FromAxis 1 (Y) = +cos(f)*rotPower  (POSITIVE for right-leaning recoil)
                // FromAxis 2 (Z) = +posPower         (POSITIVE for rearward kick)
                if (v.ProcessType == Target.HandsPosition && from == 2 && !foundPos)
                {
                    map.PosKickAxis = to;
                    map.PosKickSign = sign;
                    foundPos = true;
                }
                else if (v.ProcessType == Target.HandsRotation && from == 0 && !foundPitch)
                {
                    map.RotPitchAxis = to;
                    map.RotPitchSign = -sign; // -rotPower * IntensityMultiplicator -> upward pitch sign = -sign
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

            // Pick remaining unused axis of {0, 1, 2} for roll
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

    private static void RestoreVanillaWeaponRecoil()
    {
        try
        {
            if (_weaponRecoilSuppressed && _localEffect?.WeaponRecoil != null)
            {
                _localEffect.WeaponRecoil.Enable = _savedWeaponRecoilEnable;
            }
        }
        catch { }
        _weaponRecoilSuppressed = false;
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
            Plugin.Log.LogError("[Safety] Too many consecutive errors; latched off until next raid/weapon equip to keep shooting unaffected.");
        }
    }
}
