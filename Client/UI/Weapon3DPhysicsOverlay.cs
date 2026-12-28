using System;
using System.Collections.Generic;
using EFT.CameraControl;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.WeaponModding;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.UI;

/// <summary>
/// Live 3D "X-Ray Physics Rig" overlay projected directly onto EFT's rotating 3D WeaponPreview
/// inside Weapon Modding, Edit Preset, and Item Inspector (toggleable live via F9 or preview pill).
///
/// Draws color-coded Bullet momentum, Propellant Gas plume/brake deflection, Reciprocating BCG stroke,
/// measured Part Mass bubbles (Above-Bore / Below-Bore Keel / Side-Rail / Barrel / Mag), glowing 3D CoM,
/// bore-to-shoulder lever arm h, gravity cantilever torque, top-heavy roll indicator, asymmetric yaw pull,
/// and live firing-to-support hand reach (updating in real time with WeaponCustomizer drags).
/// </summary>
internal static class Weapon3DPhysicsOverlay
{
    private static Weapon3DPhysicsOverlayBehaviour? _behaviour;
    private static WeaponPreview? _activePreview;
    private static Weapon? _activeWeapon;
    private static EftWeaponSynthesizer.PreviewRigContext? _activeRig;
    private static EftWeaponSynthesizer.RigOverlay3DData? _data;

    // Live first-person Main Camera X-Ray state (Hideout range / raid)
    private static EftWeaponSynthesizer.RigOverlay3DData? _liveData;
    private static int _liveSnapshotVersion = -1;
    private static int _lastLivePostureKey = -1;
    private static float _lastLiveLabelRefresh = -1f;
    private static float _liveBcgPulse = 0f;
    private static float _lastLiveBcgUpdate = -1f;

    // Registry of active CameraImage components (windowed Item Inspector) mapped to their targetCamera
    private static readonly List<CameraImage> ActiveCameraImages = new(8);
    private static readonly Vector3[] WorldCornersBuf = new Vector3[4];

    // Cached summary strings (rebuilt only when weapon/settings change)
    private static string _summaryRibbon = string.Empty;
    private static string _muzzleLabel = string.Empty;
    private static string _bcgLabel = string.Empty;
    private static string _comLabel = string.Empty;
    private static string _leverLabel = string.Empty;
    private static string _handLabel = string.Empty;
    private static string _asymLabel = string.Empty;

    // IMGUI resources
    private static Texture2D? _whiteTex;
    private static GUIStyle? _pillStyle;
    private static GUIStyle? _tagStyle;
    private static GUIStyle? _tagBoldStyle;
    private static GUIStyle? _legendStyle;

    // Distinct color palette matching the standalone 3D WebGL demo
    private static readonly Color ColBoreAxis = new(0.32f, 0.85f, 1.00f, 0.72f);
    private static readonly Color ColBullet = new(1.00f, 0.88f, 0.24f, 0.96f);
    private static readonly Color ColGas = new(1.00f, 0.42f, 0.16f, 0.92f);
    private static readonly Color ColGasCut = new(1.00f, 0.42f, 0.16f, 0.35f);
    private static readonly Color ColComp = new(0.95f, 0.36f, 0.88f, 0.95f);
    private static readonly Color ColBcg = new(0.74f, 0.44f, 1.00f, 0.96f);
    private static readonly Color ColBcgTrack = new(0.74f, 0.44f, 1.00f, 0.34f);
    private static readonly Color ColCom = new(1.00f, 0.78f, 0.14f, 1.00f);
    private static readonly Color ColGravity = new(0.98f, 0.56f, 0.18f, 0.90f);
    private static readonly Color ColTopHeavy = new(0.98f, 0.34f, 0.28f, 0.95f);
    private static readonly Color ColKeel = new(0.24f, 0.90f, 0.56f, 0.95f);
    private static readonly Color ColPivot = new(0.88f, 0.94f, 1.00f, 0.92f);
    private static readonly Color ColLever = new(0.98f, 0.62f, 0.20f, 0.95f);
    private static readonly Color ColHands = new(0.30f, 0.92f, 0.58f, 0.92f);
    private static readonly Color ColAsym = new(1.00f, 0.34f, 0.68f, 0.96f);

    private static readonly Color ColPartAbove = new(0.98f, 0.38f, 0.30f, 0.85f);
    private static readonly Color ColPartKeel = new(0.24f, 0.88f, 0.54f, 0.85f);
    private static readonly Color ColPartSide = new(0.98f, 0.34f, 0.72f, 0.88f);
    private static readonly Color ColPartBarrel = new(0.36f, 0.74f, 1.00f, 0.78f);
    private static readonly Color ColPartMag = new(0.26f, 0.88f, 0.78f, 0.86f);
    private static readonly Color ColPartCore = new(0.68f, 0.76f, 0.86f, 0.68f);

    private static readonly Color BgPill = new(0.04f, 0.055f, 0.085f, 0.88f);
    private static readonly Color BgTag = new(0.03f, 0.045f, 0.072f, 0.82f);
    private static readonly Color BorderSubtle = new(0.42f, 0.56f, 0.76f, 0.42f);

    public static bool HasActivePreview =>
        RecoilSettings.Enabled.Value
        && _activePreview != null
        && _activeWeapon != null
        && _activeRig != null
        && _activeRig.IsValid;

    public static bool HasActiveLiveXRay =>
        RecoilSettings.Enabled.Value
        && RecoilSettings.ShowMainCameraXRay.Value
        && RecoilController.IsActive;

    public static void BindBehaviour(Weapon3DPhysicsOverlayBehaviour behaviour)
    {
        _behaviour = behaviour;
        UpdateBehaviourEnabled();
    }

    public static void OnCameraImageInit(CameraImage? image, Camera? cam)
    {
        if (image == null)
            return;

        ActiveCameraImages.RemoveAll(ci => ci == null);
        if (cam == null)
        {
            ActiveCameraImages.Remove(image);
        }
        else if (!ActiveCameraImages.Contains(image))
        {
            ActiveCameraImages.Add(image);
        }
    }

    public static void BindPreview(
        WeaponPreview preview,
        Weapon weapon,
        EftWeaponSynthesizer.PreviewRigContext rig)
    {
        _activePreview = preview;
        _activeWeapon = weapon;
        _activeRig = rig;
        RebuildOverlayDataIfWanted();
        UpdateBehaviourEnabled();
    }

    public static void OnWeaponPreviewHidden(WeaponPreview? preview)
    {
        if (preview == null || ReferenceEquals(_activePreview, preview))
        {
            _activePreview = null;
            _activeWeapon = null;
            _activeRig = null;
            _data = null;
            UpdateBehaviourEnabled();
        }
    }

    public static void RefreshFromWeapon(Weapon? weapon)
    {
        if (_activeWeapon == null || _activeRig == null || !_activeRig.IsValid)
            return;
        if (weapon != null && !ReferenceEquals(weapon, _activeWeapon))
            return;

        RebuildOverlayDataIfWanted();
        UpdateBehaviourEnabled();
    }

    public static void RefreshLiveWeapon()
    {
        _liveData = null;
        _liveSnapshotVersion = -1;
        _lastLivePostureKey = -1;
        _lastLiveLabelRefresh = -1f;
        if (HasActiveLiveXRay)
            RebuildLiveDataIfWanted();
        UpdateBehaviourEnabled();
    }

    public static void ClearLiveWeapon()
    {
        _liveData = null;
        _liveSnapshotVersion = -1;
        _lastLivePostureKey = -1;
        _lastLiveLabelRefresh = -1f;
        _liveBcgPulse = 0f;
        UpdateBehaviourEnabled();
    }

    public static void OnSettingsChanged()
    {
        RebuildOverlayDataIfWanted();
        if (HasActiveLiveXRay)
            RebuildLiveDataIfWanted();
        else
            _liveData = null;
        UpdateBehaviourEnabled();
    }

    public static void Dispose()
    {
        OnWeaponPreviewHidden(null);
        ClearLiveWeapon();
        ActiveCameraImages.Clear();
        if (_whiteTex != null)
        {
            UnityEngine.Object.Destroy(_whiteTex);
            _whiteTex = null;
        }
        _pillStyle = null;
    }

    private static void UpdateBehaviourEnabled()
    {
        if (_behaviour != null)
            _behaviour.enabled = HasActivePreview || HasActiveLiveXRay;
    }

    private static void RebuildLiveDataIfWanted()
    {
        if (!HasActiveLiveXRay)
        {
            _liveData = null;
            return;
        }

        try
        {
            RecoilSimulator sim = RecoilController.Sim;
            _liveData = EftWeaponSynthesizer.CaptureLiveWeaponOverlay3D(
                RecoilController.ActiveWeapon,
                RecoilController.LocalFirearmController,
                RecoilController.LocalPwa,
                sim.Archetype,
                sim.Mods,
                sim.Snapshot);
            _liveSnapshotVersion = RecoilController.SnapshotVersion;
            if (_liveData != null)
            {
                FormatCachedLabels(_liveData, isLiveMainCam: true);
                _lastLiveLabelRefresh = Time.unscaledTime;
            }
        }
        catch
        {
            _liveData = null;
        }
    }

    private static void RebuildOverlayDataIfWanted()
    {
        if (!HasActivePreview || !RecoilSettings.Show3DPhysicsXRay.Value)
        {
            _data = null;
            return;
        }

        try
        {
            WeaponUiPreviewResult eval = WeaponInspectorUi.GetOrEvaluateWeapon(_activeWeapon!, out _, out _);
            _data = EftWeaponSynthesizer.CapturePreviewRigOverlay3D(
                _activeWeapon!, _activeRig!, eval.Archetype, eval.Mods, eval.Snapshot);
            if (_data != null)
                FormatCachedLabels(_data, isLiveMainCam: false);
        }
        catch
        {
            _data = null;
        }
    }

    private static void FormatCachedLabels(EftWeaponSynthesizer.RigOverlay3DData d, bool isLiveMainCam)
    {
        WeaponPhysicsSnapshot s = d.Snapshot;
        Stance stance = isLiveMainCam ? RecoilController.Sim.Operator.Stance : Stance.Standing;
        bool leftStance = isLiveMainCam && RecoilController.Sim.Operator.LeftStance;
        bool ads = !isLiveMainCam || RecoilController.Sim.Operator.Ads;

        RecoilController.LatchedPostureHands liveHands = default;
        bool hasLiveHand = isLiveMainCam
            && RecoilController.TryGetLivePostureHands(ads, leftStance, out liveHands);
        bool allowLiveHands = hasLiveHand && (!d.Archetype.IsPistol || RecoilController.LastDiag.HasMountedForegrip);
        bool unstockedPistol = d.Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        bool applyLiveOverride = allowLiveHands;
        double liveReachM = applyLiveOverride ? liveHands.ReachM : s.EffectiveHandguardReachM;
        double liveDropM = applyLiveOverride ? liveHands.SupportDropBelowBoreM : s.ArmRig.SupportHandDropM;

        TwoArmEvaluation liveArm = s.ArmRig.Active
            ? SupportArmBiomechanics.EvaluatePosture(in s.ArmRig, leftStance, ads, applyLiveOverride, liveReachM, liveDropM)
            : TwoArmEvaluation.Neutral;
        SupportArmEvaluation lArm = s.ArmRig.Active ? liveArm.Left : s.SupportArm;
        FiringArmEvaluation rArm = s.ArmRig.Active ? liveArm.Right : s.FiringArm;

        HandlingEvaluation he = WeaponHandlingModel.EvaluateHandling(
            in s, d.Mods.TotalErgonomics, d.Archetype.IsPistol, stance,
            RecoilSettings.HandlingInertiaScale.Value, RecoilSettings.MassSwingSwayScale.Value,
            leftStance, applyLiveOverride, liveReachM, liveDropM);
        double holdS = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(
            in s, d.Mods.TotalErgonomics, d.Archetype.IsPistol, RecoilSettings.AdsStaminaHoldScale.Value,
            leftStance: leftStance,
            hasLiveSupportOverride: applyLiveOverride,
            liveSupportReachM: liveReachM,
            liveSupportDropBelowBoreM: liveDropM);

        string balanceTag = s.TopHeavyLoad > 0.08
            ? $"Top-Heavy {s.TopHeavyLoad * 100:0}%"
            : (s.KeelStabilityBonus > 0.03 ? $"Keel -{s.KeelStabilityBonus * 100:0}%" : "Balanced");

        string hk = RecoilSettings.Toggle3DXRayHotkey.Value.MainKey != KeyCode.None
            ? RecoilSettings.Toggle3DXRayHotkey.Value.MainKey.ToString()
            : "F9";
        string livePrefix = isLiveMainCam
            ? $"LIVE [{hk}] {(leftStance ? "L-Swap" : "R-Sh")} {(ads ? "ADS" : "Hip")} {stance} | "
            : string.Empty;

        _summaryRibbon =
            $"{livePrefix}M {s.WeaponMassKg:F2}kg | I_p {s.PitchInertia:F2} I_r {s.RollInertia:F3} | {balanceTag} | " +
            $"ADS {he.AdsSpeedMult * 100:0}% Roll {he.SwayRollMult:F2}x | Hold ~{holdS:0}s | Bal {s.StandingCantileverNm:F1}Nm";

        string cutStr = s.BrakeReductionPct > 0.5 ? $" (-{s.BrakeReductionPct:0}%)" : "";
        _muzzleLabel = $"Bullet {s.BulletImpulseNs:F1} + Gas {s.EffectiveGasImpulseNs:F1} = {s.TotalImpulseNs:F1} N*s{cutStr}";
        _bcgLabel = d.HasBcg
            ? $"BCG S2 {s.BcgImpulseNs:F1} N*s @ {s.BcgBottomTimeS * 1000:0}ms{(d.IsRedirectedBolt ? " (DOWN)" : "")}"
            : "Bolt Action (No BCG)";
        _comLabel = $"3D CoM ({s.ComXMeters * 100:+0.0;-0.0;0}, {s.ComYMeters * 100:+0.0;-0.0;0}cm) | Bal {s.StandingCantileverNm:F0}Nm";
        _leverLabel = rArm.Zone != FiringArmZone.Unstocked
            ? $"h={s.BoreOffsetM * 1000:F1}mm ({s.StockCoupling * 100:0}%) | LOP {s.EffectiveLopM * 100:F0}cm R:{rArm.ElbowAngleDeg:F0}d {rArm.Zone}"
            : $"h = {s.BoreOffsetM * 1000:F1}mm ({s.StockCoupling * 100:0}% lock)";

        // Display live effective leverage & over-bore / rear-stock hold annotations when LimbIK hands are latched
        double dispLev = s.HandLeverage;
        if (applyLiveOverride && s.ArmRig.Active)
        {
            double baseComb = Math.Max(0.25, s.SupportArm.LeverageEfficiency * s.FiringArm.LeverageEfficiency);
            double bullpupShift = d.Archetype.IsBullpup ? 0.05 : 0.0;
            double reachHalf = SafeMath.FiniteClamp(RecoilController.Sim.Multipliers.ReachInfluenceHalfSpan, 0.0, 0.40, 0.15);
            double baseRF = SafeMath.Clamp((s.EffectiveHandguardReachM + bullpupShift) / 0.28, 1.0 - reachHalf, 1.0 + reachHalf);
            double rearFloor = Math.Max(0.55, 1.0 - reachHalf * 2.2);
            double liveRF = SafeMath.Clamp((SafeMath.Clamp(liveReachM, 0.04, 0.56) + bullpupShift) / 0.28, rearFloor, 1.0 + reachHalf);
            double reachRatio = SafeMath.Clamp(liveRF / Math.Max(0.40, baseRF), 0.62, 1.38);
            dispLev = SafeMath.Clamp(s.HandLeverage * (liveArm.CombinedLeverageMult / baseComb) * reachRatio, 0.35, 2.40);
        }

        string holdNote = string.Empty;
        if (applyLiveOverride && liveDropM < -0.025)
            holdNote = $" Carry +{-liveDropM * 100:F0}cm";
        else if (applyLiveOverride && liveReachM < 0.08)
            holdNote = " Rear Stock";

        if (lArm.Zone == SupportArmZone.OverExtended)
        {
            _handLabel = $"Reach {liveReachM * 100:F0}cm{holdNote} | L:{lArm.ElbowAngleDeg:F0}d OVER +{lArm.OverExtensionM * 100:F1}cm! ({dispLev:F2}x)";
        }
        else if (lArm.Zone != SupportArmZone.Unstocked)
        {
            _handLabel = $"Reach {liveReachM * 100:F0}cm{holdNote} | L:{lArm.ElbowAngleDeg:F0}d {lArm.Zone} ({dispLev:F2}x)";
        }
        else
        {
            string tag = allowLiveHands ? "Live-IK" : d.SupportHandTag;
            _handLabel = unstockedPistol
                ? $"2H Pistol Grip ({dispLev:F2}x)"
                : $"Reach {liveReachM * 100:F0}cm{holdNote} ({tag}, {dispLev:F2}x)";
        }
        _asymLabel = Math.Abs(s.AsymYawLeverM) > 0.001
            ? $"Side Pull {(s.AsymYawLeverM < 0 ? "L" : "R")} {Math.Abs(s.AsymYawLeverM) * 1000:F1}mm"
            : string.Empty;
    }

    public static void Draw()
    {
        if (HasActivePreview)
        {
            DrawPreviewXRay();
            return;
        }

        if (HasActiveLiveXRay)
        {
            DrawLiveMainCameraXRay();
            return;
        }

        UpdateBehaviourEnabled();
    }

    private static void DrawPreviewXRay()
    {
        Camera? cam = _activePreview != null ? _activePreview.WeaponPreviewCamera : null;
        if (cam == null || !cam.enabled || !cam.gameObject.activeInHierarchy)
            return;

        if (!TryGetPreviewScreenRect(cam, out Rect viewRect, out bool isRenderTexture))
            return;
        if (viewRect.width < 120f || viewRect.height < 90f)
            return;

        Event? ev = Event.current;
        if (ev == null)
            return;

        EnsureStyles();
        bool xrayOn = RecoilSettings.Show3DPhysicsXRay.Value;
        float uiScale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 1.8f);

        // Compact clickable toggle pill anchored at the top-right (below FPS counter in Edit Preset / Modding,
        // avoiding any overlap with the top-center weapon title under the header).
        float pillW = (xrayOn ? 168f : 158f) * uiScale;
        float pillH = 22f * uiScale;
        Rect pillRect = new(
            viewRect.xMax - pillW - (isRenderTexture ? 8f : 16f) * uiScale,
            viewRect.y + (isRenderTexture ? 8f : 42f) * uiScale,
            pillW,
            pillH);

        if (ev.type == EventType.MouseDown && ev.button == 0 && pillRect.Contains(ev.mousePosition))
        {
            RecoilSettings.Show3DPhysicsXRay.Value = !xrayOn;
            ev.Use();
            return;
        }

        if (ev.type != EventType.Repaint)
            return;

        if (xrayOn && _data == null)
            RebuildOverlayDataIfWanted();

        // Draw clipped 3D overlay inside preview viewport
        if (xrayOn && _data != null && _data.WeaponRoot != null)
        {
            GUI.BeginGroup(viewRect);
            try
            {
                DrawProjected3DOverlay(cam, viewRect, isRenderTexture, isLiveMainCam: false, _data, uiScale);
            }
            finally
            {
                GUI.EndGroup();
                GUI.color = Color.white;
            }
        }

        // Draw clickable toggle pill on top
        DrawRect(pillRect, BgPill);
        Color accent = xrayOn ? ColCom : BorderSubtle;
        DrawBorder(pillRect, accent);
        GUI.color = xrayOn ? ColCom : Color.white;
        string hk = RecoilSettings.Toggle3DXRayHotkey.Value.MainKey != KeyCode.None
            ? RecoilSettings.Toggle3DXRayHotkey.Value.MainKey.ToString()
            : "F9";
        GUI.Label(pillRect, xrayOn ? $"3D Physics X-Ray: ON [{hk}]" : $"3D Physics X-Ray [{hk}]", _pillStyle!);
        GUI.color = Color.white;
    }

    private static void DrawLiveMainCameraXRay()
    {
        Event? ev = Event.current;
        if (ev == null || ev.type != EventType.Repaint)
            return;

        Camera? cam = CameraManager.Instance != null ? CameraManager.Instance.Camera : null;
        if (cam == null)
            cam = Camera.main;
        if (cam == null || !cam.enabled || !cam.gameObject.activeInHierarchy)
            return;

        if (RecoilController.IsPendingRigidResynth)
            return;

        if (_liveData == null || _liveData.WeaponRoot == null || _liveSnapshotVersion != RecoilController.SnapshotVersion)
            RebuildLiveDataIfWanted();
        if (_liveData == null || _liveData.WeaponRoot == null)
            return;

        var op = RecoilController.Sim.Operator;
        bool hasLiveHandNow = RecoilController.TryGetLivePostureHands(op.Ads, op.LeftStance, out _);
        int postureKey = (op.Ads ? 1 : 0) | (op.LeftStance ? 2 : 0) | (hasLiveHandNow ? 4 : 0) | ((int)op.Stance << 3);
        float now = Time.unscaledTime;
        if (postureKey != _lastLivePostureKey || now - _lastLiveLabelRefresh >= 0.10f)
        {
            FormatCachedLabels(_liveData, isLiveMainCam: true);
            _lastLivePostureKey = postureKey;
            _lastLiveLabelRefresh = now;
        }

        // Drive live BCG pulse from actual Stage 2 bolt-carrier impulse during firing!
        float dt = _lastLiveBcgUpdate > 0f ? Mathf.Clamp(now - _lastLiveBcgUpdate, 0f, 0.1f) : 0.016f;
        _lastLiveBcgUpdate = now;
        if (RecoilController.Sim.LastStage2N > 5.0)
            _liveBcgPulse = 1f;
        else
            _liveBcgPulse = Mathf.Max(0f, _liveBcgPulse - dt * 8.5f);

        EnsureStyles();
        float uiScale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 1.8f);
        Rect viewRect = new(0f, 0f, Screen.width, Screen.height);

        GUI.BeginGroup(viewRect);
        try
        {
            DrawProjected3DOverlay(cam, viewRect, isRenderTexture: false, isLiveMainCam: true, _liveData, uiScale);
        }
        finally
        {
            GUI.EndGroup();
            GUI.color = Color.white;
        }
    }

    private static void DrawProjected3DOverlay(
        Camera cam,
        Rect viewRect,
        bool isRenderTexture,
        bool isLiveMainCam,
        EftWeaponSynthesizer.RigOverlay3DData d,
        float uiScale)
    {
        Transform root = d.WeaponRoot;
        WeaponPhysicsSnapshot s = d.Snapshot;
        Transform camTf = cam.transform;
        Vector3 camPos = camTf.position;
        Vector3 camFwd = camTf.forward;
        float nearZ = Mathf.Max(0.03f, cam.nearClipPlane + 0.015f);

        bool leftStance = isLiveMainCam && RecoilController.Sim.Operator.LeftStance;
        bool ads = !isLiveMainCam || RecoilController.Sim.Operator.Ads;
        RecoilController.LatchedPostureHands liveHands = default;
        bool hasLiveHand = isLiveMainCam
            && RecoilController.TryGetLivePostureHands(ads, leftStance, out liveHands);
        bool allowLiveHands = hasLiveHand && (!d.Archetype.IsPistol || RecoilController.LastDiag.HasMountedForegrip);
        bool applyLiveOverride = allowLiveHands;

        // Precompute bottom legend / summary footer rect so all floating 3D callout tags clamp strictly above it.
        float barH = 38f * uiScale;
        Rect footerRect;
        if (isLiveMainCam)
        {
            float fw = Mathf.Min(viewRect.width * 0.54f, 880f * uiScale);
            footerRect = new Rect((viewRect.width - fw) * 0.5f, viewRect.height - barH - 10f * uiScale, fw, barH);
        }
        else if (isRenderTexture)
        {
            footerRect = new Rect(8f * uiScale, viewRect.height - barH - 6f * uiScale, viewRect.width - 16f * uiScale, barH);
        }
        else
        {
            footerRect = new Rect(8f * uiScale, viewRect.height - barH - 46f * uiScale, viewRect.width - 16f * uiScale, barH);
        }
        float tagMaxY = footerRect.y - 4f;

        TwoArmEvaluation liveArm = (isLiveMainCam && s.ArmRig.Active)
            ? SupportArmBiomechanics.EvaluatePosture(
                in s.ArmRig, leftStance, ads, applyLiveOverride,
                applyLiveOverride ? liveHands.ReachM : s.EffectiveHandguardReachM,
                applyLiveOverride ? liveHands.SupportDropBelowBoreM : s.ArmRig.SupportHandDropM)
            : TwoArmEvaluation.Neutral;
        SupportArmZone lZone = (isLiveMainCam && s.ArmRig.Active) ? liveArm.Left.Zone : s.SupportArm.Zone;
        FiringArmZone rZone = (isLiveMainCam && s.ArmRig.Active) ? liveArm.Right.Zone : s.FiringArm.Zone;

        bool ProjectWorld(Vector3 wp, out Vector2 pt)
        {
            float depth = Vector3.Dot(wp - camPos, camFwd);
            if (depth < nearZ)
            {
                pt = Vector2.zero;
                return false;
            }
            Vector3 vp = cam.WorldToViewportPoint(wp);
            if (vp.z <= 0.01f)
            {
                pt = Vector2.zero;
                return false;
            }
            pt = new Vector2(vp.x * viewRect.width, (1f - vp.y) * viewRect.height);
            return true;
        }

        bool Project(Vector3 localPos, out Vector2 pt) => ProjectWorld(root.TransformPoint(localPos), out pt);

        // Near-plane-clipped 3D line projection so bore/hands/BCG lines never flip when the buttstock
        // sits tucked behind the first-person main camera!
        bool ProjectLine(Vector3 localA, Vector3 localB, out Vector2 ptA, out Vector2 ptB)
        {
            Vector3 wpA = root.TransformPoint(localA);
            Vector3 wpB = root.TransformPoint(localB);
            float zA = Vector3.Dot(wpA - camPos, camFwd);
            float zB = Vector3.Dot(wpB - camPos, camFwd);
            if (zA < nearZ && zB < nearZ)
            {
                ptA = ptB = Vector2.zero;
                return false;
            }
            if (zA < nearZ)
                wpA = Vector3.Lerp(wpA, wpB, (nearZ - zA) / Mathf.Max(1e-5f, zB - zA));
            else if (zB < nearZ)
                wpB = Vector3.Lerp(wpB, wpA, (nearZ - zB) / Mathf.Max(1e-5f, zA - zB));

            ptA = Vector2.zero;
            ptB = Vector2.zero;
            return ProjectWorld(wpA, out ptA) && ProjectWorld(wpB, out ptB);
        }

        // Inside weaponTf's own local space, 1.0 local unit IS 1.0 real meter (TransformPoint applies WeaponPreview/Ribcage scale)
        const float lpm = 1f;

        // 1. Bore Axis Line (breech/pivot through fireport, near-plane clipped for FPS main camera)
        if (ProjectLine(d.PivotBoreLocal, d.FireportLocal, out Vector2 pPivotBore, out Vector2 pMuzzle))
        {
            DrawDashedLine(pPivotBore, pMuzzle, 8f * uiScale, 5f * uiScale, 1.6f * uiScale, ColBoreAxis);
        }

        // 2. Shoulder/Wrist Pivot + Bore-to-Shoulder Lever Arm h
        if (Project(d.ShoulderPivotLocal, out Vector2 pShoulder) && Project(d.PivotBoreLocal, out Vector2 pBoreAboveShoulder))
        {
            Color leverCol = rZone == FiringArmZone.Cramped ? ColTopHeavy : ColLever;
            DrawCross(pShoulder, 6f * uiScale, 2f * uiScale, ColPivot);
            DrawLine(pShoulder, pBoreAboveShoulder, 2.5f * uiScale, leverCol);
            Vector2 midLever = (pShoulder + pBoreAboveShoulder) * 0.5f + new Vector2(10f * uiScale, -9f * uiScale);
            DrawTag(midLever, _leverLabel, leverCol, uiScale, viewRect.width, tagMaxY);
        }

        // 3. Firing-Hand <-> Support-Hand Reach Line (rigid HandsHierarchy IK in FPS, WeaponCustomizer in Preview)
        bool drawHands = d.HasHands || allowLiveHands;
        Vector3 firingPosLocal = d.HasHands ? d.FiringHandLocal : liveHands.FiringHandLocal;
        Vector3 supportPosLocal = allowLiveHands ? liveHands.SupportHandLocal : d.SupportHandLocal;
        if (drawHands && ProjectLine(firingPosLocal, supportPosLocal, out Vector2 pRightH, out Vector2 pLeftH))
        {
            bool isOverBoreHold = applyLiveOverride && liveHands.SupportDropBelowBoreM < -0.025;
            Color handCol = lZone == SupportArmZone.OverExtended
                ? ColTopHeavy
                : (isOverBoreHold ? ColLever : ColHands);
            DrawLine(pRightH, pLeftH, 2.2f * uiScale, handCol);
            if (Project(firingPosLocal, out Vector2 pR)) DrawDot(pR, 4.5f * uiScale, handCol);
            if (Project(supportPosLocal, out Vector2 pL)) DrawDot(pL, 5.5f * uiScale, handCol);
            Vector2 midH = (pRightH + pLeftH) * 0.5f + new Vector2(-12f * uiScale, 20f * uiScale);
            DrawTag(midH, _handLabel, handCol, uiScale, viewRect.width, tagMaxY);
        }

        // 4. Reciprocating BCG Mass Stroke (animated preview loop, or live Stage-2 slam in Main Camera!)
        if (d.HasBcg && ProjectLine(d.BcgFrontLocal, d.BcgRearLocal, out Vector2 pBcgF, out Vector2 pBcgR))
        {
            DrawLine(pBcgF, pBcgR, 5.5f * uiScale, ColBcgTrack);
            float t;
            if (isLiveMainCam)
            {
                t = _liveBcgPulse;
            }
            else
            {
                float phase = (Time.unscaledTime * 1.15f) % 1f;
                t = phase < 0.28f
                    ? (phase / 0.28f)
                    : (phase < 0.42f ? 1f : Mathf.Max(0f, 1f - (phase - 0.42f) / 0.58f));
            }
            Vector2 pCarrier = Vector2.Lerp(pBcgF, pBcgR, t);
            DrawLine(pBcgF, pCarrier, 3.2f * uiScale, ColBcg);
            DrawDot(pCarrier, 6.0f * uiScale, ColBcg);
            DrawDot(pBcgR, 4.0f * uiScale, ColBcg);
            DrawTag(pBcgR + new Vector2(-10f * uiScale, -32f * uiScale), _bcgLabel, ColBcg, uiScale, viewRect.width, tagMaxY);
        }

        // 5. Color-Coded Part Mass Bubbles at Measured 3D Centroids
        for (int i = 0; i < d.Parts.Length; i++)
        {
            ref readonly var part = ref d.Parts[i];
            if (!Project(part.LocalPos, out Vector2 pPart))
                continue;

            Color c = part.Category switch
            {
                EftWeaponSynthesizer.RigPartCategory.AboveBore => ColPartAbove,
                EftWeaponSynthesizer.RigPartCategory.BelowBoreKeel => ColPartKeel,
                EftWeaponSynthesizer.RigPartCategory.SideRail => ColPartSide,
                EftWeaponSynthesizer.RigPartCategory.BarrelMuzzle => ColPartBarrel,
                EftWeaponSynthesizer.RigPartCategory.MagazineAmmo => ColPartMag,
                _ => ColPartCore,
            };

            float r = Mathf.Clamp(3.5f + Mathf.Sqrt(part.WeightKg) * 5.2f, 4f, 13.5f) * uiScale;
            DrawRing(pPart, r, 1.8f * uiScale, c);
            DrawDot(pPart, r * 0.48f, new Color(c.r, c.g, c.b, c.a * 0.55f));
            if (part.WeightKg >= 0.30f)
            {
                DrawMicroLabel(pPart + new Vector2(r + 3f, -6f * uiScale), $"{part.WeightKg:F2}kg", c, uiScale);
            }
        }

        // 6. Muzzle Forces: Bullet (Yellow), Propellant Gas + Brake Cut (Orange), Compensator (Magenta), Rearward Recoil
        if (Project(d.FireportLocal, out Vector2 pFp))
        {
            float impulseNorm = Mathf.Clamp((float)(s.TotalImpulseNs / 12.0), 0.35f, 1.5f);
            float bulletLen = (0.14f + 0.09f * impulseNorm) * lpm;
            float gasLen = (0.08f + 0.14f * (float)Math.Max(0.15, s.GasFraction) * impulseNorm) * lpm;

            // Yellow Bullet arrow forward (+animated pulse)
            Vector3 bulletTipLocal = d.FireportLocal + d.FwdLocal * bulletLen;
            if (Project(bulletTipLocal, out Vector2 pBulTip))
            {
                DrawArrow(pFp, pBulTip, 2.8f * uiScale, 8f * uiScale, ColBullet);
                float bPhase = (Time.unscaledTime * 2.2f) % 1f;
                Vector2 bDot = Vector2.Lerp(pFp, pBulTip, bPhase);
                DrawDot(bDot, 4.2f * uiScale, ColBullet);
            }

            // Orange Propellant Gas plume / brake side jets
            Vector3 gasEndLocal = d.FireportLocal + d.FwdLocal * (gasLen * (float)(1.0 - s.BrakeReductionPct / 150.0));
            Vector3 gasUpper = gasEndLocal + d.UpLocal * (0.045f * lpm);
            Vector3 gasLower = gasEndLocal - d.UpLocal * (0.045f * lpm);
            if (Project(gasUpper, out Vector2 pGasU) && Project(gasLower, out Vector2 pGasL))
            {
                DrawLine(pFp, pGasU, 2.0f * uiScale, ColGas);
                DrawLine(pFp, pGasL, 2.0f * uiScale, ColGas);
                DrawLine(pGasU, pGasL, 1.4f * uiScale, ColGasCut);
            }

            // Side-baffle brake deflection jets
            if (s.ActiveMuzzleType == MuzzleType.MuzzleBrake || s.ActiveMuzzleType == MuzzleType.Compensator)
            {
                Vector3 jetR = d.FireportLocal + d.RightLocal * (0.08f * lpm) - d.FwdLocal * (0.025f * lpm);
                Vector3 jetL = d.FireportLocal - d.RightLocal * (0.08f * lpm) - d.FwdLocal * (0.025f * lpm);
                if (Project(jetR, out Vector2 pJr)) DrawArrow(pFp, pJr, 2.0f * uiScale, 6f * uiScale, ColGas);
                if (Project(jetL, out Vector2 pJl)) DrawArrow(pFp, pJl, 2.0f * uiScale, 6f * uiScale, ColGas);
            }

            // Magenta Compensator downforce arrow
            if (s.CompTorqueNms > 0.002)
            {
                Vector3 compUp = d.FireportLocal + d.UpLocal * (0.07f * lpm);
                Vector3 compDown = d.FireportLocal - d.UpLocal * (0.09f * lpm);
                if (Project(compUp, out Vector2 pCu)) DrawArrow(pFp, pCu, 1.8f * uiScale, 5.5f * uiScale, ColGasCut);
                if (Project(compDown, out Vector2 pCd)) DrawArrow(pFp, pCd, 2.4f * uiScale, 7f * uiScale, ColComp);
            }

            // Pink lateral asymmetric yaw pull arrow (when side-rail gear shifts CoM_x off bore)
            if (Math.Abs(s.AsymYawLeverM) > 0.001)
            {
                float dir = s.AsymYawLeverM > 0.0 ? 1f : -1f;
                Vector3 asymEnd = d.FireportLocal + d.RightLocal * (dir * 0.10f * lpm);
                if (Project(asymEnd, out Vector2 pAsym))
                {
                    DrawArrow(pFp, pAsym, 2.6f * uiScale, 7.5f * uiScale, ColAsym);
                    DrawTag(pAsym + new Vector2(6f, -8f * uiScale), _asymLabel, ColAsym, uiScale, viewRect.width, tagMaxY);
                }
            }

            DrawTag(pFp + new Vector2(10f * uiScale, -26f * uiScale), _muzzleLabel, ColBullet, uiScale, viewRect.width, tagMaxY);
        }

        // 7. Glowing Gold 3D Center of Mass (CoM) + Cantilever Gravity Arrow + Top-Heavy / Keel Indicator
        if (Project(d.ComLocal, out Vector2 pCom))
        {
            float gravLen = Mathf.Clamp(0.06f + (float)(s.StandingCantileverNm / 45.0) * 0.10f, 0.06f, 0.18f) * lpm;
            if (Project(d.ComLocal - d.UpLocal * gravLen, out Vector2 pGravEnd))
            {
                DrawArrow(pCom, pGravEnd, 2.5f * uiScale, 7.5f * uiScale, ColGravity);
            }

            // Top-heavy inverted pendulum roll-tipping indicator OR below-bore keel stability arc
            if (s.TopHeavyLoad > 0.08)
            {
                float arcR = (13f + (float)s.TopHeavyLoad * 10f) * uiScale;
                DrawArc(pCom, arcR, -145f, -35f, 2.4f * uiScale, ColTopHeavy);
            }
            else if (s.KeelStabilityBonus > 0.03)
            {
                float arcR = 13f * uiScale;
                DrawArc(pCom, arcR, 35f, 145f, 2.4f * uiScale, ColKeel);
            }

            DrawRing(pCom, 9f * uiScale, 2.4f * uiScale, ColCom);
            DrawCross(pCom, 12f * uiScale, 1.8f * uiScale, ColCom);
            DrawDot(pCom, 4.5f * uiScale, ColCom);
            DrawTag(pCom + new Vector2(14f * uiScale, -10f * uiScale), _comLabel, ColCom, uiScale, viewRect.width, tagMaxY);
        }

        // 8. Bottom Legend + Live Handling / Stamina Ribbon (precomputed above for DrawTag clamping)
        DrawRect(footerRect, BgTag);
        DrawBorder(footerRect, BorderSubtle);

        // Top row of footer: color swatches + legend
        float lx = footerRect.x + 8f * uiScale;
        float ly = footerRect.y + 4f * uiScale;
        lx = DrawLegendChip(lx, ly, "Bullet", ColBullet, uiScale);
        lx = DrawLegendChip(lx, ly, "Gas", ColGas, uiScale);
        lx = DrawLegendChip(lx, ly, "BCG", ColBcg, uiScale);
        lx = DrawLegendChip(lx, ly, "3D CoM", ColCom, uiScale);
        lx = DrawLegendChip(lx, ly, "Above-Bore", ColPartAbove, uiScale);
        lx = DrawLegendChip(lx, ly, "Keel", ColPartKeel, uiScale);
        lx = DrawLegendChip(lx, ly, "Side-Rail", ColPartSide, uiScale);
        DrawLegendChip(lx, ly, "Hands", ColHands, uiScale);

        // Bottom row of footer: live numeric handling/stamina summary
        GUI.color = new Color(0.90f, 0.94f, 1.0f, 0.96f);
        GUI.Label(new Rect(footerRect.x + 8f * uiScale, footerRect.y + 19f * uiScale, footerRect.width - 16f * uiScale, 16f * uiScale),
            _summaryRibbon, _legendStyle!);
        GUI.color = Color.white;
    }

    private static bool TryGetPreviewScreenRect(Camera cam, out Rect screenRect, out bool isRenderTexture)
    {
        if (cam.targetTexture == null)
        {
            // Weapon Modding & Edit Preset render directly to the screen viewport
            isRenderTexture = false;
            Rect pr = cam.pixelRect;
            screenRect = new Rect(pr.x, Screen.height - pr.y - pr.height, pr.width, pr.height);
            return screenRect.width > 10f && screenRect.height > 10f;
        }

        // Item Inspector / Repair / Insurance render into a CameraImage RawImage RectTransform
        isRenderTexture = true;
        for (int i = ActiveCameraImages.Count - 1; i >= 0; i--)
        {
            CameraImage ci = ActiveCameraImages[i];
            if (ci == null)
            {
                ActiveCameraImages.RemoveAt(i);
                continue;
            }
            if (!ReferenceEquals(ci.targetCamera, cam) || !ci.gameObject.activeInHierarchy)
                continue;

            RectTransform? rt = ci.GetComponent<RectTransform>();
            if (rt == null)
                continue;

            Canvas? canvas = ci.GetComponentInParent<Canvas>();
            Camera? uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
            rt.GetWorldCorners(WorldCornersBuf);

            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int c = 0; c < 4; c++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(uiCam, WorldCornersBuf[c]);
                float gx = sp.x;
                float gy = Screen.height - sp.y;
                if (gx < minX) minX = gx;
                if (gx > maxX) maxX = gx;
                if (gy < minY) minY = gy;
                if (gy > maxY) maxY = gy;
            }
            screenRect = new Rect(minX, minY, maxX - minX, maxY - minY);
            return screenRect.width > 10f && screenRect.height > 10f;
        }

        screenRect = default;
        return false;
    }

    private static void EnsureStyles()
    {
        if (_whiteTex == null)
        {
            _whiteTex = new Texture2D(1, 1, TextureFormat.ARGB32, false);
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
        }
        if (_pillStyle != null)
            return;

        _pillStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            normal = { textColor = Color.white },
        };
        _tagStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            normal = { textColor = Color.white },
        };
        _tagBoldStyle = new GUIStyle(_tagStyle) { fontStyle = FontStyle.Bold };
        _legendStyle = new GUIStyle(_tagStyle) { fontSize = 11 };
    }

    private static float DrawLegendChip(float x, float y, string text, Color col, float uiScale)
    {
        float dot = 7f * uiScale;
        DrawRect(new Rect(x, y + 3f * uiScale, dot, dot), col);
        GUI.color = new Color(0.88f, 0.92f, 0.98f, 0.95f);
        float w = (text.Length * 6.4f + 12f) * uiScale;
        GUI.Label(new Rect(x + dot + 4f * uiScale, y, w, 14f * uiScale), text, _tagStyle!);
        GUI.color = Color.white;
        return x + dot + w + 2f * uiScale;
    }

    private static void DrawTag(Vector2 pos, string text, Color col, float uiScale, float viewW, float maxBottomY)
    {
        if (string.IsNullOrEmpty(text)) return;
        float w = Mathf.Min((text.Length * 6.1f + 10f) * uiScale, Mathf.Max(40f, viewW - 8f));
        float h = 15f * uiScale;
        float rx = Mathf.Clamp(pos.x, 4f, Mathf.Max(4f, viewW - w - 4f));
        float ry = Mathf.Clamp(pos.y, 4f, Mathf.Max(4f, maxBottomY - h));
        Rect r = new(rx, ry, w, h);
        DrawRect(r, BgTag);
        DrawBorder(r, new Color(col.r, col.g, col.b, 0.50f));
        GUI.color = col;
        GUI.Label(new Rect(r.x + 4f * uiScale, r.y, r.width - 6f * uiScale, r.height), text, _tagBoldStyle!);
        GUI.color = Color.white;
    }

    private static void DrawMicroLabel(Vector2 pos, string text, Color col, float uiScale)
    {
        GUI.color = col;
        GUI.Label(new Rect(pos.x, pos.y, (text.Length * 6.0f + 8f) * uiScale, 13f * uiScale), text, _tagStyle!);
        GUI.color = Color.white;
    }

    private static void DrawRect(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, _whiteTex!);
        GUI.color = Color.white;
    }

    private static void DrawBorder(Rect r, Color c)
    {
        DrawRect(new Rect(r.x, r.y, r.width, 1f), c);
        DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
        DrawRect(new Rect(r.x, r.y, 1f, r.height), c);
        DrawRect(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
    }

    private static void DrawDot(Vector2 center, float radius, Color c)
    {
        DrawRect(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), c);
    }

    private static void DrawCross(Vector2 c, float arm, float thick, Color col)
    {
        DrawRect(new Rect(c.x - arm, c.y - thick * 0.5f, arm * 2f, thick), col);
        DrawRect(new Rect(c.x - thick * 0.5f, c.y - arm, thick, arm * 2f), col);
    }

    private static void DrawLine(Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.5f) return;

        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        Matrix4x4 prev = GUI.matrix;
        GUI.color = color;
        GUIUtility.RotateAroundPivot(angle, a);
        GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), _whiteTex!);
        GUI.matrix = prev;
        GUI.color = Color.white;
    }

    private static void DrawDashedLine(Vector2 a, Vector2 b, float dashLen, float gapLen, float width, Color color)
    {
        Vector2 d = b - a;
        float total = d.magnitude;
        if (total < 1f) return;
        Vector2 dir = d / total;
        float step = dashLen + gapLen;
        for (float t = 0f; t < total; t += step)
        {
            float end = Mathf.Min(total, t + dashLen);
            DrawLine(a + dir * t, a + dir * end, width, color);
        }
    }

    private static void DrawArrow(Vector2 a, Vector2 b, float width, float headSize, Color color)
    {
        DrawLine(a, b, width, color);
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 2f) return;
        Vector2 dir = d / len;
        Vector2 perp = new(-dir.y, dir.x);
        Vector2 basePt = b - dir * headSize;
        DrawLine(b, basePt + perp * (headSize * 0.55f), width, color);
        DrawLine(b, basePt - perp * (headSize * 0.55f), width, color);
    }

    private static void DrawRing(Vector2 center, float radius, float width, Color color)
    {
        DrawArc(center, radius, 0f, 360f, width, color, segments: 18);
    }

    private static void DrawArc(Vector2 center, float radius, float startDeg, float endDeg, float width, Color color, int segments = 12)
    {
        float step = (endDeg - startDeg) / segments;
        Vector2 prev = center + new Vector2(Mathf.Cos(startDeg * Mathf.Deg2Rad), Mathf.Sin(startDeg * Mathf.Deg2Rad)) * radius;
        for (int i = 1; i <= segments; i++)
        {
            float rad = (startDeg + step * i) * Mathf.Deg2Rad;
            Vector2 cur = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
            DrawLine(prev, cur, width, color);
            prev = cur;
        }
    }
}

/// <summary>
/// Dedicated MonoBehaviour owning OnGUI() for the 3D X-Ray Rig Overlay; disabled whenever no WeaponPreview
/// is open so Unity skips OnGUI dispatch completely during raids and hideout shooting.
/// </summary>
internal sealed class Weapon3DPhysicsOverlayBehaviour : MonoBehaviour
{
    private void OnGUI()
    {
        Weapon3DPhysicsOverlay.Draw();
    }
}
