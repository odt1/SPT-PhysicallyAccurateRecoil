using System;
using System.Collections.Generic;
using BepInEx.Configuration;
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
/// (Weapon Modding, Edit Preset, and multiple simultaneous Item Inspector windows via native uGUI)
/// AND the live first-person Main Camera (Alt+F9).
///
/// Features:
/// - Native pooled uGUI renderer (<see cref="PreviewXRayUguiHost"/> + <see cref="XRayMeshGraphic"/>)
///   for all 3D weapon previews: respects EFT window Z-order, DropdownMenu, CharacteristicsPanel, and tooltips,
///   with zero per-frame allocations and zero CPU when stationary.
/// - Everyday Compact Mode (clean concise tags) and Full engineering mode, toggleable right on the footer bar.
/// - Clickable layer filters (Bore, Forces, BCG, CoM, Parts, Hands, Guides, Anim, Full) and live UI/text scale (- / + or F12).
/// - 3D Optimal Hand-Positioning &amp; Stock-LOP visual brackets calibrated to EFT's PMC skeleton.
/// - Strict off-screen viewport anchor culling so hidden/off-screen 3D points never pile up at screen edges.
/// </summary>
internal static class Weapon3DPhysicsOverlay
{
    internal const int FilterChipCount = 9;
    private const float CaptureRetryIntervalS = 0.5f;

    private struct TagBox
    {
        public Rect Rect;
        public string Text;
        public Color Color;
    }

    internal struct FooterChipSpec
    {
        public string Label;
        public Color Swatch;
        public ConfigEntry<bool> Entry;
        public bool InvertVisual;
    }

    internal sealed class XRayLabelCache
    {
        public string SummaryRibbon = string.Empty;
        public string MuzzleLabel = string.Empty;
        public string GasCutMicroLabel = string.Empty;
        public string BcgLabel = string.Empty;
        public string ComLabel = string.Empty;
        public string LeverLabel = string.Empty;
        public string HandLabel = string.Empty;
        public string AsymLabel = string.Empty;
    }

    internal sealed class PreviewSession
    {
        public WeaponPreview Preview;
        public Weapon Weapon;
        public EftWeaponSynthesizer.PreviewRigContext Rig;
        public EftWeaponSynthesizer.RigOverlay3DData? Data;
        public PreviewXRayUguiHost? Host;
        public readonly XRayLabelCache Labels = new();
        public int DataVersion = 1;
        public bool DataDirty = true;
        public float NextCaptureRetryTime = -1f;
        public int LastFailedDataVersion = -1;
        public int LastFailedSettingsVersion = -1;

        public PreviewSession(WeaponPreview preview, Weapon weapon, EftWeaponSynthesizer.PreviewRigContext rig)
        {
            Preview = preview;
            Weapon = weapon;
            Rig = rig;
        }
    }

    private sealed class ImguiXRaySink : IXRayRenderSink
    {
        public static readonly ImguiXRaySink Instance = new();

        public float EstimateTagWidth(string text, float uiScale)
        {
            float charW = _tagBoldStyle != null ? _tagBoldStyle.fontSize * 0.61f : (6.1f * uiScale);
            return text.Length * charW + 10f * uiScale;
        }

        public void DrawRect(Rect r, Color c) => Weapon3DPhysicsOverlay.DrawRect(r, c);
        public void DrawBorder(Rect r, Color c) => Weapon3DPhysicsOverlay.DrawBorder(r, c);
        public void DrawDot(Vector2 center, float radius, Color c) => Weapon3DPhysicsOverlay.DrawDot(center, radius, c);
        public void DrawCross(Vector2 c, float arm, float thick, Color col) => Weapon3DPhysicsOverlay.DrawCross(c, arm, thick, col);
        public void DrawLine(Vector2 a, Vector2 b, float width, Color color) => Weapon3DPhysicsOverlay.DrawLine(a, b, width, color);
        public void DrawDashedLine(Vector2 a, Vector2 b, float dashLen, float gapLen, float width, Color color) => Weapon3DPhysicsOverlay.DrawDashedLine(a, b, dashLen, gapLen, width, color);
        public void DrawArrow(Vector2 a, Vector2 b, float width, float headSize, Color color) => Weapon3DPhysicsOverlay.DrawArrow(a, b, width, headSize, color);
        public void DrawRing(Vector2 center, float radius, float width, Color color) => Weapon3DPhysicsOverlay.DrawRing(center, radius, width, color);
        public void DrawArc(Vector2 center, float radius, float startDeg, float endDeg, float width, Color color, int segments = 12) => Weapon3DPhysicsOverlay.DrawArc(center, radius, startDeg, endDeg, width, color, segments);

        public void DrawTagBox(Rect r, string text, Color col, float uiScale)
        {
            Weapon3DPhysicsOverlay.DrawRect(r, BgTag);
            Weapon3DPhysicsOverlay.DrawBorder(r, new Color(col.r, col.g, col.b, 0.52f));
            GUI.color = col;
            GUI.Label(new Rect(r.x + 4f * uiScale, r.y, r.width - 6f * uiScale, r.height), text, _tagBoldStyle!);
            GUI.color = Color.white;
        }

        public void DrawMicroLabel(Vector2 pos, string text, Color col, float uiScale)
        {
            GUI.color = col;
            float charW = _microStyle != null ? _microStyle.fontSize * 0.62f : (5.8f * uiScale);
            GUI.Label(new Rect(pos.x, pos.y, text.Length * charW + 8f * uiScale, 13f * uiScale), text, _microStyle!);
            GUI.color = Color.white;
        }
    }

    private static Weapon3DPhysicsOverlayBehaviour? _behaviour;

    // Multi-preview session registry (supports multiple simultaneous Inspector windows + Edit Preset / Modding)
    private static readonly Dictionary<WeaponPreview, PreviewSession> PreviewSessions = new(8);
    private static readonly List<WeaponPreview> DeadPreviewBuf = new(8);
    private static readonly List<CameraImage> ActiveCameraImages = new(8);
    private static readonly List<CameraViewporter> ActiveViewporters = new(4);
    private static int _settingsVersion = 1;

    // Live first-person Main Camera X-Ray state (Hideout range / raid)
    private static EftWeaponSynthesizer.RigOverlay3DData? _liveData;
    private static readonly XRayLabelCache LiveLabels = new();
    private static int _liveSnapshotVersion = -1;
    private static int _lastLivePostureKey = -1;
    private static float _lastLiveLabelRefresh = -1f;
    private static float _liveBcgPulse = 0f;
    private static float _lastLiveBcgUpdate = -1f;
    private static float _nextLiveCaptureRetryTime = -1f;
    private static int _lastLiveFailedSnapshotVersion = -1;
    private static int _lastLiveFailedSettingsVersion = -1;
    private static Weapon? _lastLiveFailedWeapon;

    // Fixed tag anti-overlap queue (reused per draw call, zero alloc)
    private static readonly TagBox[] TagQueue = new TagBox[8];
    private static int _tagCount;

    // IMGUI resources (used ONLY for Live Main-Camera X-Ray)
    private static Texture2D? _whiteTex;
    private static GUIStyle? _tagStyle;
    private static GUIStyle? _tagBoldStyle;
    private static GUIStyle? _legendStyle;
    private static GUIStyle? _microStyle;
    private static int _lastFontScaleKey = -1;

    // Distinct color palette matching the standalone 3D WebGL demo
    internal static readonly Color ColBoreAxis = new(0.32f, 0.85f, 1.00f, 0.68f);
    internal static readonly Color ColBullet = new(1.00f, 0.88f, 0.24f, 0.96f);
    internal static readonly Color ColGas = new(1.00f, 0.42f, 0.16f, 0.92f);
    internal static readonly Color ColGasCut = new(1.00f, 0.42f, 0.16f, 0.35f);
    internal static readonly Color ColComp = new(0.95f, 0.36f, 0.88f, 0.95f);
    internal static readonly Color ColBcg = new(0.74f, 0.44f, 1.00f, 0.96f);
    internal static readonly Color ColBcgTrack = new(0.74f, 0.44f, 1.00f, 0.34f);
    internal static readonly Color ColCom = new(1.00f, 0.78f, 0.14f, 1.00f);
    internal static readonly Color ColGravity = new(0.98f, 0.56f, 0.18f, 0.90f);
    internal static readonly Color ColTopHeavy = new(0.98f, 0.34f, 0.28f, 0.95f);
    internal static readonly Color ColKeel = new(0.24f, 0.92f, 0.56f, 0.96f);
    internal static readonly Color ColPivot = new(0.88f, 0.94f, 1.00f, 0.92f);
    internal static readonly Color ColLever = new(0.98f, 0.62f, 0.20f, 0.95f);
    internal static readonly Color ColHands = new(0.30f, 0.92f, 0.62f, 0.92f);
    internal static readonly Color ColAsym = new(1.00f, 0.34f, 0.68f, 0.96f);

    internal static readonly Color ColGuideMuted = new(0.62f, 0.72f, 0.86f, 0.38f);
    internal static readonly Color ColGuideOpt = new(0.22f, 0.94f, 0.54f, 0.88f);
    internal static readonly Color ColGuideOptFill = new(0.22f, 0.94f, 0.54f, 0.36f);
    internal static readonly Color ColGuideExt = new(0.34f, 0.84f, 1.00f, 0.62f);
    internal static readonly Color ColGuideMax = new(0.98f, 0.30f, 0.28f, 0.94f);

    internal static readonly Color ColPartAbove = new(0.98f, 0.38f, 0.30f, 0.85f);
    internal static readonly Color ColPartKeel = new(0.24f, 0.88f, 0.54f, 0.85f);
    internal static readonly Color ColPartSide = new(0.98f, 0.34f, 0.72f, 0.88f);
    internal static readonly Color ColPartBarrel = new(0.36f, 0.74f, 1.00f, 0.78f);
    internal static readonly Color ColPartMag = new(0.26f, 0.88f, 0.78f, 0.86f);
    internal static readonly Color ColPartCore = new(0.68f, 0.76f, 0.86f, 0.68f);

    internal static readonly Color BgPill = new(0.04f, 0.055f, 0.085f, 0.88f);
    internal static readonly Color BgTag = new(0.03f, 0.045f, 0.072f, 0.84f);
    internal static readonly Color BgChipOff = new(0.04f, 0.05f, 0.07f, 0.45f);
    internal static readonly Color BorderSubtle = new(0.42f, 0.56f, 0.76f, 0.42f);

    private static readonly FooterChipSpec[] FilterChips = new FooterChipSpec[FilterChipCount];
    private static bool _chipsInitialized;

    internal static int SettingsVersion => _settingsVersion;

    private static void EnsureFilterChips()
    {
        if (_chipsInitialized)
            return;
        _chipsInitialized = true;
        FilterChips[0] = new FooterChipSpec { Label = "Bore", Swatch = ColBoreAxis, Entry = RecoilSettings.XRayShowBoreAxis };
        FilterChips[1] = new FooterChipSpec { Label = "Forces", Swatch = ColBullet, Entry = RecoilSettings.XRayShowForces };
        FilterChips[2] = new FooterChipSpec { Label = "BCG", Swatch = ColBcg, Entry = RecoilSettings.XRayShowBcg };
        FilterChips[3] = new FooterChipSpec { Label = "CoM", Swatch = ColCom, Entry = RecoilSettings.XRayShowCom };
        FilterChips[4] = new FooterChipSpec { Label = "Parts", Swatch = ColPartAbove, Entry = RecoilSettings.XRayShowParts };
        FilterChips[5] = new FooterChipSpec { Label = "Hands", Swatch = ColHands, Entry = RecoilSettings.XRayShowHands };
        FilterChips[6] = new FooterChipSpec { Label = "Guides", Swatch = ColGuideOpt, Entry = RecoilSettings.XRayShowHandGuides };
        FilterChips[7] = new FooterChipSpec { Label = "Anim", Swatch = ColGas, Entry = RecoilSettings.XRayAnimate };
        FilterChips[8] = new FooterChipSpec { Label = "Full", Swatch = ColPivot, Entry = RecoilSettings.XRayCompactMode, InvertVisual = true };
    }

    internal static FooterChipSpec GetFilterChip(int index)
    {
        EnsureFilterChips();
        return FilterChips[index];
    }

    internal static void ToggleFilterChip(int index)
    {
        EnsureFilterChips();
        if (index < 0 || index >= FilterChips.Length)
            return;
        ConfigEntry<bool> entry = FilterChips[index].Entry;
        if (entry != null)
            entry.Value = !entry.Value;
    }

    // Cached hotkey strings (rebuilt only when Toggle3DXRayHotkey changes - zero per-frame allocations)
    private static bool _hotkeySubscribed;
    private static bool _hotkeyDirty = true;
    private static KeyCode _cachedHotkeyMainKey = KeyCode.None;
    private static string _cachedHotkeyLabel = "A+F9";
    private static string _cachedPillOnText = "3D X-Ray: ON [A+F9]";
    private static string _cachedPillOffText = "3D X-Ray [A+F9]";

    private static void OnHotkeySettingChanged(object? sender, EventArgs e)
    {
        _hotkeyDirty = true;
        _settingsVersion++;
        _lastLivePostureKey = -1;
        NotifyAllSessionsStateChanged(markDataDirty: false);
    }

    private static void EnsureHotkeyCache()
    {
        if (!_hotkeySubscribed && RecoilSettings.Toggle3DXRayHotkey != null)
        {
            RecoilSettings.Toggle3DXRayHotkey.SettingChanged += OnHotkeySettingChanged;
            _hotkeySubscribed = true;
            _hotkeyDirty = true;
        }

        KeyboardShortcut ks = RecoilSettings.Toggle3DXRayHotkey != null
            ? RecoilSettings.Toggle3DXRayHotkey.Value
            : default;
        if (!_hotkeyDirty && ks.MainKey == _cachedHotkeyMainKey)
            return;

        _cachedHotkeyMainKey = ks.MainKey;
        _cachedHotkeyLabel = FormatHotkeyLabel(ks);
        _cachedPillOnText = $"3D X-Ray: ON [{_cachedHotkeyLabel}]";
        _cachedPillOffText = $"3D X-Ray [{_cachedHotkeyLabel}]";
        _hotkeyDirty = false;
    }

    internal static string GetPillText(bool xrayOn)
    {
        EnsureHotkeyCache();
        return xrayOn ? _cachedPillOnText : _cachedPillOffText;
    }

    private static string FormatHotkeyLabel(KeyboardShortcut ks)
    {
        if (ks.MainKey == KeyCode.None)
            return "A+F9";
        bool ctrl = false, alt = false, shift = false;
        foreach (KeyCode mod in ks.Modifiers)
        {
            if (mod == KeyCode.LeftControl || mod == KeyCode.RightControl) ctrl = true;
            else if (mod == KeyCode.LeftAlt || mod == KeyCode.RightAlt) alt = true;
            else if (mod == KeyCode.LeftShift || mod == KeyCode.RightShift) shift = true;
        }
        if (!ctrl && !alt && !shift)
            return ks.MainKey.ToString();
        string prefix = (ctrl ? "C+" : "") + (alt ? "A+" : "") + (shift ? "S+" : "");
        return prefix + ks.MainKey;
    }

    public static bool HasActivePreview
    {
        get
        {
            if (!RecoilSettings.Enabled.Value || PreviewSessions.Count == 0)
                return false;

            foreach (PreviewSession session in PreviewSessions.Values)
            {
                if (session.Preview != null
                    && session.Weapon != null
                    && session.Rig != null
                    && session.Rig.IsValid
                    && session.Preview.WeaponPreviewCamera != null
                    && session.Preview.WeaponPreviewCamera.gameObject.activeInHierarchy)
                {
                    return true;
                }
            }
            return false;
        }
    }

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
            UnbindHostForParent(image.transform);
        }
        else
        {
            if (!ActiveCameraImages.Contains(image))
                ActiveCameraImages.Add(image);
            ReconcileUnboundSessions();
        }
    }

    public static void OnCameraViewporterState(CameraViewporter? viewporter, bool active)
    {
        if (viewporter == null)
            return;

        ActiveViewporters.RemoveAll(vp => vp == null);
        if (!active)
        {
            ActiveViewporters.Remove(viewporter);
            UnbindHostForParent(viewporter.transform);
        }
        else
        {
            if (!ActiveViewporters.Contains(viewporter))
                ActiveViewporters.Add(viewporter);
            ReconcileUnboundSessions();
        }
    }

    public static void BindPreview(
        WeaponPreview preview,
        Weapon weapon,
        EftWeaponSynthesizer.PreviewRigContext rig)
    {
        if (preview == null || weapon == null || rig == null)
            return;

        PruneDeadSessions();

        if (!PreviewSessions.TryGetValue(preview, out PreviewSession? session))
        {
            session = new PreviewSession(preview, weapon, rig);
            PreviewSessions[preview] = session;
        }
        else
        {
            session.Weapon = weapon;
            session.Rig = rig;
            session.Data = null;
            session.DataVersion++;
            session.DataDirty = true;
            session.NextCaptureRetryTime = -1f;
            session.LastFailedDataVersion = -1;
        }

        TryAttachHost(session);
        if (RecoilSettings.Show3DPhysicsXRay.Value)
            TryEnsurePreviewData(session);
        session.Host?.SyncStateFromOverlay();
        UpdateBehaviourEnabled();
    }

    public static void OnWeaponPreviewHidden(WeaponPreview? preview)
    {
        if (preview == null)
        {
            foreach (PreviewSession session in PreviewSessions.Values)
                session.Host?.Unbind();
            PreviewSessions.Clear();
            PreviewXRayUguiHost.HideAllHosts();
            ActiveCameraImages.RemoveAll(ci => ci == null);
            ActiveViewporters.RemoveAll(vp => vp == null);
            UpdateBehaviourEnabled();
            return;
        }

        if (PreviewSessions.TryGetValue(preview, out PreviewSession? removed))
        {
            removed.Host?.Unbind();
            removed.Host = null;
            PreviewSessions.Remove(preview);
        }
        UpdateBehaviourEnabled();
    }

    public static void RefreshFromWeapon(Weapon? weapon)
    {
        if (PreviewSessions.Count == 0)
            return;

        PruneDeadSessions();
        foreach (PreviewSession session in PreviewSessions.Values)
        {
            if (session.Rig == null || !session.Rig.IsValid)
                continue;
            if (weapon != null && !ReferenceEquals(weapon, session.Weapon))
                continue;

            session.Data = null;
            session.DataVersion++;
            session.DataDirty = true;
            session.NextCaptureRetryTime = -1f;
            session.LastFailedDataVersion = -1;

            if (session.Host == null)
                TryAttachHost(session);
            if (RecoilSettings.Show3DPhysicsXRay.Value)
                TryEnsurePreviewData(session);
            session.Host?.SyncStateFromOverlay();
        }
        UpdateBehaviourEnabled();
    }

    public static void RefreshLiveWeapon()
    {
        _liveData = null;
        _liveSnapshotVersion = -1;
        _lastLivePostureKey = -1;
        _lastLiveLabelRefresh = -1f;
        _nextLiveCaptureRetryTime = -1f;
        _lastLiveFailedSnapshotVersion = -1;
        _lastLiveFailedWeapon = null;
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
        _nextLiveCaptureRetryTime = -1f;
        _lastLiveFailedSnapshotVersion = -1;
        _lastLiveFailedWeapon = null;
        UpdateBehaviourEnabled();
    }

    public static void OnSettingsChanged()
    {
        _settingsVersion++;
        NotifyAllSessionsStateChanged(markDataDirty: true);

        _nextLiveCaptureRetryTime = -1f;
        _lastLiveFailedSnapshotVersion = -1;
        _lastLiveFailedWeapon = null;
        if (HasActiveLiveXRay)
            RebuildLiveDataIfWanted();
        else
            _liveData = null;
        _lastLivePostureKey = -1;
        UpdateBehaviourEnabled();
    }

    public static void Dispose()
    {
        if (_hotkeySubscribed && RecoilSettings.Toggle3DXRayHotkey != null)
        {
            RecoilSettings.Toggle3DXRayHotkey.SettingChanged -= OnHotkeySettingChanged;
            _hotkeySubscribed = false;
        }
        _hotkeyDirty = true;
        PreviewSessions.Clear();
        ActiveCameraImages.Clear();
        ActiveViewporters.Clear();
        PreviewXRayUguiHost.DisposeAllHosts();
        ClearLiveWeapon();
        if (_whiteTex != null)
        {
            UnityEngine.Object.Destroy(_whiteTex);
            _whiteTex = null;
        }
        _tagStyle = null;
        _tagBoldStyle = null;
        _legendStyle = null;
        _microStyle = null;
        _lastFontScaleKey = -1;
    }

    /// <summary>
    /// IMGUI OnGUI() is strictly reserved for Live Main-Camera X-Ray in raid/Hideout.
    /// Preview X-Ray runs via native uGUI (<see cref="PreviewXRayUguiHost"/>) with zero OnGUI dispatch in menus.
    /// </summary>
    internal static void UpdateBehaviourEnabled()
    {
        if (_behaviour != null)
            _behaviour.enabled = HasActiveLiveXRay;
    }

    private static void PruneDeadSessions()
    {
        if (PreviewSessions.Count == 0)
            return;

        DeadPreviewBuf.Clear();
        foreach (KeyValuePair<WeaponPreview, PreviewSession> kv in PreviewSessions)
        {
            if (kv.Key == null || kv.Value.Weapon == null)
            {
                kv.Value.Host?.Unbind();
                DeadPreviewBuf.Add(kv.Key!);
            }
        }
        for (int i = 0; i < DeadPreviewBuf.Count; i++)
            PreviewSessions.Remove(DeadPreviewBuf[i]);
        DeadPreviewBuf.Clear();
    }

    private static void UnbindHostForParent(Transform? hostParent)
    {
        if (hostParent == null)
            return;

        PreviewXRayUguiHost? host = PreviewXRayUguiHost.TryGet(hostParent);
        host?.Unbind();

        foreach (PreviewSession session in PreviewSessions.Values)
        {
            if (session.Host != null && (ReferenceEquals(session.Host, host) || session.Host.HostParent == hostParent))
                session.Host = null;
        }
    }

    private static void ReconcileUnboundSessions()
    {
        if (PreviewSessions.Count == 0)
            return;

        PruneDeadSessions();
        foreach (PreviewSession session in PreviewSessions.Values)
        {
            if (session.Host == null)
            {
                TryAttachHost(session);
                if (session.Host != null)
                {
                    if (RecoilSettings.Show3DPhysicsXRay.Value)
                        TryEnsurePreviewData(session);
                    session.Host.SyncStateFromOverlay();
                }
            }
        }
    }

    private static void TryAttachHost(PreviewSession session)
    {
        Transform? targetParent = null;
        bool isRenderTexture = false;

        // 1. Prefer CameraViewporter ("Preview Panel" in Edit Preset / Weapon Modding) via direct WeaponPreview reference
        for (int i = ActiveViewporters.Count - 1; i >= 0; i--)
        {
            CameraViewporter vp = ActiveViewporters[i];
            if (vp == null)
            {
                ActiveViewporters.RemoveAt(i);
                continue;
            }
            if (ReferenceEquals(vp._weaponPreview, session.Preview))
            {
                targetParent = vp.transform;
                isRenderTexture = false;
                break;
            }
        }

        // 2. Otherwise match CameraImage (Item Inspector window) via WeaponPreviewCamera
        if (targetParent == null)
        {
            Camera? cam = session.Preview != null ? session.Preview.WeaponPreviewCamera : null;
            if (cam != null)
            {
                for (int i = ActiveCameraImages.Count - 1; i >= 0; i--)
                {
                    CameraImage ci = ActiveCameraImages[i];
                    if (ci == null)
                    {
                        ActiveCameraImages.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(ci.targetCamera, cam))
                    {
                        targetParent = ci.transform;
                        isRenderTexture = true;
                        break;
                    }
                }
            }
        }

        if (targetParent == null)
            return;

        if (session.Host != null && session.Host.HostParent != targetParent)
        {
            session.Host.Unbind();
            session.Host = null;
        }

        if (session.Host == null)
        {
            PreviewXRayUguiHost? host = PreviewXRayUguiHost.GetOrCreate(targetParent, isRenderTexture);
            if (host != null)
            {
                session.Host = host;
                host.Bind(session);
            }
        }
    }

    private static void NotifyAllSessionsStateChanged(bool markDataDirty)
    {
        PruneDeadSessions();
        foreach (PreviewSession session in PreviewSessions.Values)
        {
            if (markDataDirty)
            {
                session.Data = null;
                session.DataDirty = true;
                session.NextCaptureRetryTime = -1f;
                session.LastFailedDataVersion = -1;
            }

            if (session.Host == null)
                TryAttachHost(session);

            if (RecoilSettings.Enabled.Value && RecoilSettings.Show3DPhysicsXRay.Value)
                TryEnsurePreviewData(session);

            session.Host?.SyncStateFromOverlay();
        }
    }

    internal static bool TryEnsurePreviewData(PreviewSession session)
    {
        if (!RecoilSettings.Enabled.Value || !RecoilSettings.Show3DPhysicsXRay.Value)
        {
            session.Data = null;
            return false;
        }

        if (session.Weapon == null || session.Rig == null || !session.Rig.IsValid)
        {
            session.Data = null;
            return false;
        }

        if (!session.DataDirty && session.Data != null && session.Data.WeaponRoot != null)
            return true;

        // Capture-failure throttle: avoid 60-144 Hz retry spam if capture returned null for current version
        float now = Time.unscaledTime;
        if (session.Data == null
            && session.LastFailedDataVersion == session.DataVersion
            && session.LastFailedSettingsVersion == _settingsVersion
            && now < session.NextCaptureRetryTime)
        {
            return false;
        }

        try
        {
            WeaponUiPreviewResult eval = WeaponInspectorUi.GetOrEvaluateWeapon(session.Weapon, out _, out _);
            EftWeaponSynthesizer.RigOverlay3DData? captured = EftWeaponSynthesizer.CapturePreviewRigOverlay3D(
                session.Weapon, session.Rig, eval.Archetype, eval.Mods, eval.Snapshot);
            if (captured != null)
            {
                session.Data = captured;
                session.DataDirty = false;
                session.LastFailedDataVersion = -1;
                session.NextCaptureRetryTime = -1f;
                FormatCachedLabels(captured, isLiveMainCam: false, session.Labels);
                return true;
            }
        }
        catch
        {
            // Fall through to throttle state below
        }

        session.Data = null;
        session.LastFailedDataVersion = session.DataVersion;
        session.LastFailedSettingsVersion = _settingsVersion;
        session.NextCaptureRetryTime = now + CaptureRetryIntervalS;
        return false;
    }

    private static void RebuildLiveDataIfWanted()
    {
        if (!HasActiveLiveXRay)
        {
            _liveData = null;
            return;
        }

        int snapVer = RecoilController.SnapshotVersion;
        Weapon? activeWeapon = RecoilController.ActiveWeapon;
        float now = Time.unscaledTime;
        if (_liveData == null
            && _lastLiveFailedSnapshotVersion == snapVer
            && _lastLiveFailedSettingsVersion == _settingsVersion
            && ReferenceEquals(_lastLiveFailedWeapon, activeWeapon)
            && now < _nextLiveCaptureRetryTime)
        {
            return;
        }

        try
        {
            RecoilSimulator sim = RecoilController.Sim;
            EftWeaponSynthesizer.RigOverlay3DData? captured = EftWeaponSynthesizer.CaptureLiveWeaponOverlay3D(
                activeWeapon,
                RecoilController.LocalFirearmController,
                RecoilController.LocalPwa,
                sim.Archetype,
                sim.Mods,
                sim.Snapshot);
            if (captured != null)
            {
                _liveData = captured;
                _liveSnapshotVersion = snapVer;
                _lastLiveFailedSnapshotVersion = -1;
                _lastLiveFailedWeapon = null;
                _nextLiveCaptureRetryTime = -1f;
                FormatCachedLabels(captured, isLiveMainCam: true, LiveLabels);
                _lastLiveLabelRefresh = now;
                return;
            }
        }
        catch
        {
            // Fall through to throttle state below
        }

        _liveData = null;
        _lastLiveFailedSnapshotVersion = snapVer;
        _lastLiveFailedSettingsVersion = _settingsVersion;
        _lastLiveFailedWeapon = activeWeapon;
        _nextLiveCaptureRetryTime = now + CaptureRetryIntervalS;
    }

    private static void FormatCachedLabels(
        EftWeaponSynthesizer.RigOverlay3DData d,
        bool isLiveMainCam,
        XRayLabelCache labels)
    {
        WeaponPhysicsSnapshot s = isLiveMainCam ? RecoilController.Sim.Snapshot : d.Snapshot;
        bool compact = RecoilSettings.XRayCompactMode.Value;
        Stance stance = isLiveMainCam ? RecoilController.Sim.Operator.Stance : Stance.Standing;
        bool leftStance = isLiveMainCam && RecoilController.Sim.Operator.LeftStance;
        bool ads = !isLiveMainCam || RecoilController.Sim.Operator.Ads;
        bool isCanted = isLiveMainCam && Math.Abs(RecoilController.Sim.Operator.ReceiverCantRad) > 0.35;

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

        string handlingSeg = string.Empty;
        if (RecoilSettings.EnablePhysicsHandling.Value)
        {
            HandlingEvaluation he = WeaponHandlingModel.EvaluateHandling(
                in s, d.Mods.TotalErgonomics, d.Archetype.IsPistol, stance,
                RecoilSettings.HandlingInertiaScale.Value, RecoilSettings.MassSwingSwayScale.Value,
                leftStance, applyLiveOverride, liveReachM, liveDropM, isCanted);
            handlingSeg = $" | ADS {he.AdsSpeedMult * 100:0}% Roll {he.SwayRollMult:F2}x";
        }

        string holdSeg = string.Empty;
        if (RecoilSettings.EnablePhysicsArmStamina.Value)
        {
            double holdS = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(
                in s, d.Mods.TotalErgonomics, d.Archetype.IsPistol, RecoilSettings.AdsStaminaHoldScale.Value,
                leftStance: leftStance,
                hasLiveSupportOverride: applyLiveOverride,
                liveSupportReachM: liveReachM,
                liveSupportDropBelowBoreM: liveDropM);
            holdSeg = $" | Hold ~{holdS:0}s";
        }

        string balanceTag = s.TopHeavyLoad > 0.08
            ? $"TopH {s.TopHeavyLoad * 100:0}%"
            : (s.KeelStabilityBonus > 0.03 ? $"Keel -{s.KeelStabilityBonus * 100:0}%" : "Balanced");

        EnsureHotkeyCache();
        string hk = _cachedHotkeyLabel;
        string cantNote = isCanted ? " Cant" : string.Empty;
        string livePrefix = isLiveMainCam
            ? $"LIVE [{hk}] {(leftStance ? "L-Swap" : "R-Sh")} {(ads ? "ADS" : "Hip")}{cantNote} {stance} | "
            : string.Empty;

        labels.SummaryRibbon = compact
            ? $"{livePrefix}M {s.WeaponMassKg:F2}kg | {balanceTag}{handlingSeg}{holdSeg} | Bal {s.StandingCantileverNm:F0}Nm"
            : $"{livePrefix}M {s.WeaponMassKg:F2}kg | I_p {s.PitchInertia:F2} I_r {s.RollInertia:F3} | {balanceTag}{handlingSeg}{holdSeg} | Bal {s.StandingCantileverNm:F1}Nm";

        string cutStr = s.BrakeReductionPct > 0.5 ? $" (-{s.BrakeReductionPct:0}%)" : "";
        labels.GasCutMicroLabel = s.BrakeReductionPct > 1.5 ? $"-{s.BrakeReductionPct:0}% cut" : string.Empty;
        labels.MuzzleLabel = compact
            ? $"{s.TotalImpulseNs:F1} N*s{cutStr}"
            : $"Bullet {s.BulletImpulseNs:F1} + Gas {s.EffectiveGasImpulseNs:F1} = {s.TotalImpulseNs:F1} N*s{cutStr}";

        labels.BcgLabel = d.HasBcg
            ? (compact
                ? $"BCG {s.BcgImpulseNs:F1} N*s{(d.IsRedirectedBolt ? " (DOWN)" : "")}"
                : $"BCG S2 {s.BcgImpulseNs:F1} N*s @ {s.BcgBottomTimeS * 1000:0}ms{(d.IsRedirectedBolt ? " (DOWN)" : "")}")
            : "Bolt Action";

        labels.ComLabel = compact
            ? (s.TopHeavyLoad > 0.08
                ? $"CoM TopH {s.TopHeavyLoad * 100:0}% | {s.StandingCantileverNm:F0}Nm"
                : $"3D CoM | Bal {s.StandingCantileverNm:F0}Nm")
            : $"3D CoM ({s.ComXMeters * 100:+0.0;-0.0;0}, {s.ComYMeters * 100:+0.0;-0.0;0}cm) | Bal {s.StandingCantileverNm:F0}Nm";

        labels.LeverLabel = rArm.Zone != FiringArmZone.Unstocked
            ? (compact
                ? $"LOP {s.EffectiveLopM * 100:F0}cm {rArm.Zone} | h {s.BoreOffsetM * 1000:F0}mm"
                : $"h={s.BoreOffsetM * 1000:F1}mm ({s.StockCoupling * 100:0}%) | LOP {s.EffectiveLopM * 100:F0}cm R:{rArm.ElbowAngleDeg:F0}d {rArm.Zone}")
            : $"h {s.BoreOffsetM * 1000:F0}mm ({s.StockCoupling * 100:0}% lock)";

        double dispLev = s.HandLeverage;
        if (applyLiveOverride && s.ArmRig.Active)
        {
            double baseComb = Math.Max(0.25, s.SupportArm.LeverageEfficiency * s.FiringArm.LeverageEfficiency);
            double reachRatio = SupportArmBiomechanics.ComputeLiveReachRatio(
                d.Archetype.IsBullpup, s.ActiveStockType != StockType.FoldedOrNone,
                s.MuzzleDistM, s.EffectiveLopM, s.EffectiveHandguardReachM, liveReachM);
            dispLev = SafeMath.Clamp(s.HandLeverage * (liveArm.CombinedLeverageMult / baseComb) * reachRatio, 0.35, 2.40);
        }

        string holdNote = string.Empty;
        if (applyLiveOverride && liveDropM < -0.025)
            holdNote = $" Carry +{-liveDropM * 100:F0}cm";
        else if (applyLiveOverride && liveReachM < 0.08)
            holdNote = " Rear Stock";

        if (lArm.Zone == SupportArmZone.OverExtended)
        {
            string overTag = lArm.OverExtensionM >= 0.002
                ? $"OVER +{lArm.OverExtensionM * 100:F1}cm!"
                : "Over-Ext";
            labels.HandLabel = compact
                ? $"{overTag} ({dispLev:F2}x)"
                : $"Reach {liveReachM * 100:F0}cm{holdNote} | L:{lArm.ElbowAngleDeg:F0}d {overTag} ({dispLev:F2}x)";
        }
        else if (lArm.Zone != SupportArmZone.Unstocked)
        {
            labels.HandLabel = compact
                ? $"L:{lArm.ElbowAngleDeg:F0}d {lArm.Zone}{holdNote} ({dispLev:F2}x)"
                : $"Reach {liveReachM * 100:F0}cm{holdNote} | L:{lArm.ElbowAngleDeg:F0}d {lArm.Zone} ({dispLev:F2}x)";
        }
        else
        {
            string tag = allowLiveHands ? "Live-IK" : d.SupportHandTag;
            labels.HandLabel = unstockedPistol
                ? $"2H Pistol ({dispLev:F2}x)"
                : (compact ? $"Reach {liveReachM * 100:F0}cm{holdNote} ({dispLev:F2}x)" : $"Reach {liveReachM * 100:F0}cm{holdNote} ({tag}, {dispLev:F2}x)");
        }

        labels.AsymLabel = Math.Abs(s.AsymYawLeverM) > 0.001
            ? $"Side Pull {(s.AsymYawLeverM < 0 ? "L" : "R")} {Math.Abs(s.AsymYawLeverM) * 1000:F1}mm"
            : string.Empty;
    }

    public static void Draw()
    {
        if (HasActiveLiveXRay)
        {
            DrawLiveMainCameraXRay();
            return;
        }

        UpdateBehaviourEnabled();
    }

    internal static Rect ComputeFooterRect(Rect viewRect, bool isRenderTexture, bool isLiveMainCam, float uiScale)
    {
        float barH = 42f * uiScale;
        if (isLiveMainCam)
        {
            float fw = Mathf.Min(viewRect.width * 0.56f, 920f * uiScale);
            return new Rect((viewRect.width - fw) * 0.5f, viewRect.height - barH - 10f * uiScale, fw, barH);
        }
        if (isRenderTexture)
        {
            return new Rect(8f * uiScale, viewRect.height - barH - 6f * uiScale, viewRect.width - 16f * uiScale, barH);
        }
        return new Rect(8f * uiScale, viewRect.height - barH - 46f * uiScale, viewRect.width - 16f * uiScale, barH);
    }

    internal static float ComputeChipWidthForFont(string text, float fontSize, float uiScale)
    {
        float charW = fontSize * 0.62f;
        return text.Length * charW + 18f * uiScale;
    }

    internal static bool IsAnchorOnScreen(Vector2 pt, float viewW, float viewH, float margin)
    {
        return !float.IsNaN(pt.x) && !float.IsNaN(pt.y)
            && pt.x >= -margin && pt.x <= viewW + margin
            && pt.y >= -margin && pt.y <= viewH + margin;
    }

    /// <summary>
    /// Fast zero-alloc Liang-Barsky 2D segment clip against the padded viewport so dashed lines
    /// with near-plane-projected extreme off-screen endpoints never emit thousands of off-screen dashes.
    /// </summary>
    private static bool TryClipSegmentToViewport(
        Vector2 a,
        Vector2 b,
        float viewW,
        float viewH,
        float pad,
        out Vector2 outA,
        out Vector2 outB)
    {
        float xMin = -pad;
        float xMax = viewW + pad;
        float yMin = -pad;
        float yMax = viewH + pad;

        float dx = b.x - a.x;
        float dy = b.y - a.y;
        float t0 = 0f;
        float t1 = 1f;

        static bool ClipTest(float p, float q, ref float u0, ref float u1)
        {
            if (Mathf.Abs(p) < 1e-6f)
                return q >= 0f;
            float r = q / p;
            if (p < 0f)
            {
                if (r > u1) return false;
                if (r > u0) u0 = r;
            }
            else
            {
                if (r < u0) return false;
                if (r < u1) u1 = r;
            }
            return true;
        }

        if (!ClipTest(-dx, a.x - xMin, ref t0, ref t1)
            || !ClipTest(dx, xMax - a.x, ref t0, ref t1)
            || !ClipTest(-dy, a.y - yMin, ref t0, ref t1)
            || !ClipTest(dy, yMax - a.y, ref t0, ref t1))
        {
            outA = outB = Vector2.zero;
            return false;
        }

        outA = new Vector2(a.x + dx * t0, a.y + dy * t0);
        outB = new Vector2(a.x + dx * t1, a.y + dy * t1);
        return true;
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

        if (!RecoilController.IsLiveRigSettledForOverlay)
            return;

        if (_liveData == null || _liveData.WeaponRoot == null || _liveSnapshotVersion != RecoilController.SnapshotVersion)
            RebuildLiveDataIfWanted();
        if (_liveData == null || _liveData.WeaponRoot == null)
            return;

        var op = RecoilController.Sim.Operator;
        bool hasLiveHandNow = RecoilController.TryGetLivePostureHands(op.Ads, op.LeftStance, out _);
        bool isCantedNow = Math.Abs(op.ReceiverCantRad) > 0.35;
        int postureKey = (op.Ads ? 1 : 0)
            | (op.LeftStance ? 2 : 0)
            | (hasLiveHandNow ? 4 : 0)
            | (isCantedNow ? 8 : 0)
            | (RecoilSettings.XRayCompactMode.Value ? 16 : 0)
            | ((int)op.Stance << 5);
        float now = Time.unscaledTime;
        if (postureKey != _lastLivePostureKey || now - _lastLiveLabelRefresh >= 0.10f)
        {
            FormatCachedLabels(_liveData, isLiveMainCam: true, LiveLabels);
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

        float baseScale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 1.8f);
        float uiScale = baseScale * Mathf.Clamp(RecoilSettings.XRayUiScale.Value, 0.6f, 1.8f);
        EnsureStyles(uiScale);
        EnsureFilterChips();
        Rect viewRect = new(0f, 0f, Screen.width, Screen.height);

        GUI.BeginGroup(viewRect);
        try
        {
            EmitProjected3DOverlay(
                ImguiXRaySink.Instance,
                cam,
                viewRect,
                isRenderTexture: false,
                isLiveMainCam: true,
                _liveData,
                LiveLabels,
                uiScale,
                baseScale);

            // Live Main-Camera IMGUI footer summary ribbon
            Rect footerRect = ComputeFooterRect(new Rect(0f, 0f, viewRect.width, viewRect.height), isRenderTexture: false, isLiveMainCam: true, uiScale);
            DrawImguiFooter(footerRect, LiveLabels.SummaryRibbon, uiScale);
        }
        finally
        {
            GUI.EndGroup();
            GUI.color = Color.white;
        }
    }

    internal static void EmitProjected3DOverlay(
        IXRayRenderSink sink,
        Camera cam,
        Rect viewRect,
        bool isRenderTexture,
        bool isLiveMainCam,
        EftWeaponSynthesizer.RigOverlay3DData d,
        XRayLabelCache labels,
        float uiScale,
        float baseScale)
    {
        _tagCount = 0;
        Transform root = d.WeaponRoot;
        WeaponPhysicsSnapshot s = isLiveMainCam ? RecoilController.Sim.Snapshot : d.Snapshot;
        Transform camTf = cam.transform;
        Vector3 camPos = camTf.position;
        Vector3 camFwd = camTf.forward;
        float nearZ = Mathf.Max(0.03f, cam.nearClipPlane + 0.015f);
        float viewW = viewRect.width;
        float viewH = viewRect.height;
        float anchorMargin = isLiveMainCam ? 0f : 4f;

        bool compact = RecoilSettings.XRayCompactMode.Value;
        bool animate = RecoilSettings.XRayAnimate.Value;
        bool showBore = RecoilSettings.XRayShowBoreAxis.Value;
        bool showForces = RecoilSettings.XRayShowForces.Value;
        bool showBcg = RecoilSettings.XRayShowBcg.Value;
        bool showCom = RecoilSettings.XRayShowCom.Value;
        bool showParts = RecoilSettings.XRayShowParts.Value;
        bool showHands = RecoilSettings.XRayShowHands.Value;
        // Decoupled from Hands so players can hide hand dots/labels while keeping Optimal/LOP guides on screen
        bool showGuides = RecoilSettings.XRayShowHandGuides.Value;

        bool leftStance = isLiveMainCam && RecoilController.Sim.Operator.LeftStance;
        bool ads = !isLiveMainCam || RecoilController.Sim.Operator.Ads;
        RecoilController.LatchedPostureHands liveHands = default;
        bool hasLiveHand = isLiveMainCam
            && RecoilController.TryGetLivePostureHands(ads, leftStance, out liveHands);
        bool allowLiveHands = hasLiveHand && (!d.Archetype.IsPistol || RecoilController.LastDiag.HasMountedForegrip);
        bool applyLiveOverride = allowLiveHands;

        Rect localView = new(0f, 0f, viewW, viewH);
        Rect footerRect = ComputeFooterRect(localView, isRenderTexture, isLiveMainCam, uiScale);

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
            pt = new Vector2(vp.x * viewW, (1f - vp.y) * viewH);
            return true;
        }

        bool Project(Vector3 localPos, out Vector2 pt) => ProjectWorld(root.TransformPoint(localPos), out pt);

        bool ProjectLineClipped(Vector3 localA, Vector3 localB, out Vector2 ptA, out Vector2 ptB, out bool clippedA, out bool clippedB)
        {
            Vector3 wpA = root.TransformPoint(localA);
            Vector3 wpB = root.TransformPoint(localB);
            float zA = Vector3.Dot(wpA - camPos, camFwd);
            float zB = Vector3.Dot(wpB - camPos, camFwd);
            clippedA = zA < nearZ;
            clippedB = zB < nearZ;
            if (clippedA && clippedB)
            {
                ptA = ptB = Vector2.zero;
                return false;
            }
            if (clippedA)
                wpA = Vector3.Lerp(wpA, wpB, (nearZ - zA) / Mathf.Max(1e-5f, zB - zA));
            else if (clippedB)
                wpB = Vector3.Lerp(wpB, wpA, (nearZ - zB) / Mathf.Max(1e-5f, zA - zB));

            ptA = Vector2.zero;
            ptB = Vector2.zero;
            return ProjectWorld(wpA, out ptA) && ProjectWorld(wpB, out ptB);
        }

        bool ProjectLine(Vector3 localA, Vector3 localB, out Vector2 ptA, out Vector2 ptB)
            => ProjectLineClipped(localA, localB, out ptA, out ptB, out _, out _);

        void TryDrawMicro(Vector2 anchorPt, Vector2 offset, string text, Color col)
        {
            if (string.IsNullOrEmpty(text) || !IsAnchorOnScreen(anchorPt, viewW, viewH, anchorMargin))
                return;
            sink.DrawMicroLabel(anchorPt + offset, text, col, uiScale);
        }

        const float lpm = 1f;

        // 1. Bore Axis Line (filterable via Bore chip / F12)
        if (showBore
            && ProjectLine(d.PivotBoreLocal, d.FireportLocal, out Vector2 pPivotBore, out Vector2 pMuzzle)
            && TryClipSegmentToViewport(pPivotBore, pMuzzle, viewW, viewH, 32f * uiScale, out Vector2 cBoreA, out Vector2 cBoreB))
        {
            sink.DrawDashedLine(cBoreA, cBoreB, 8f * uiScale, 5f * uiScale, 1.5f * uiScale, ColBoreAxis);
        }

        // 2. Optimal 3D Hand-Positioning & Stock-LOP Biomechanical Brackets (decoupled from Hands layer, strictly clipped to gun forend!)
        bool suppressEstLiveHand = isLiveMainCam && !allowLiveHands && d.SupportHandTag == "est-hold";
        bool drawHands = showHands && ((d.HasHands && !suppressEstLiveHand) || allowLiveHands);
        Vector3 firingPosLocal = d.HasHands ? d.FiringHandLocal : liveHands.FiringHandLocal;
        Vector3 supportPosLocal = allowLiveHands ? liveHands.SupportHandLocal : d.SupportHandLocal;

        if (showGuides && s.ArmRig.Active && (d.HasHands || allowLiveHands))
        {
            // A. Support-Hand Reach Sweet-Spot Rail along forend (strictly clipped behind muzzle so short SMGs/bullpups never float in mid-air!)
            if (SupportArmBiomechanics.TryComputeSupportReachZones(
                in s.ArmRig, leftStance, ads,
                out double optMinM, out double optMaxM, out double maxPractM))
            {
                float railDrop = Vector3.Dot(supportPosLocal - d.FireportLocal, d.UpLocal);
                railDrop = Mathf.Clamp(railDrop, -0.14f, -0.025f);
                Vector3 railBase = firingPosLocal + d.UpLocal * (railDrop - Vector3.Dot(firingPosLocal - d.FireportLocal, d.UpLocal));
                float muzzleSpan = Vector3.Dot(d.FireportLocal - firingPosLocal, d.FwdLocal);
                float muzzleClearance = muzzleSpan > 0.24f ? 0.055f : 0.025f;
                float barrelFrontReach = Mathf.Max(0.06f, muzzleSpan - muzzleClearance);
                float tickH = 0.013f;
                float optMinF = (float)optMinM;
                float optMaxF = (float)optMaxM;
                float maxPractF = (float)maxPractM;

                if (barrelFrontReach < optMinF + 0.01f)
                {
                    float cStart = Mathf.Min(0.06f, barrelFrontReach * 0.4f);
                    Vector3 cA = railBase + d.FwdLocal * cStart;
                    Vector3 cB = railBase + d.FwdLocal * barrelFrontReach;
                    if (ProjectLine(cA, cB, out Vector2 pC0, out Vector2 pC1))
                    {
                        sink.DrawLine(pC0, pC1, 5.0f * uiScale, ColGuideOptFill);
                        sink.DrawLine(pC0, pC1, 2.0f * uiScale, ColGuideOpt);
                        if (ProjectLine(cA - d.UpLocal * tickH, cA + d.UpLocal * tickH, out Vector2 ctA0, out Vector2 ctA1))
                            sink.DrawLine(ctA0, ctA1, 1.8f * uiScale, ColGuideOpt);
                        if (ProjectLine(cB - d.UpLocal * tickH, cB + d.UpLocal * tickH, out Vector2 ctB0, out Vector2 ctB1))
                            sink.DrawLine(ctB0, ctB1, 1.8f * uiScale, ColGuideOpt);
                        if (Project((cA + cB) * 0.5f, out Vector2 pCMid))
                            TryDrawMicro(pCMid, new Vector2(-18f * uiScale, -14f * uiScale), "COMPACT", ColGuideOpt);
                    }
                }
                else
                {
                    float startR = 0.12f;
                    float optEndF = Mathf.Min(optMaxF, barrelFrontReach);

                    // Tucked / Compact pre-band
                    if (optMinF > startR + 0.01f && ProjectLine(railBase + d.FwdLocal * startR, railBase + d.FwdLocal * optMinF, out Vector2 pT0, out Vector2 pT1))
                    {
                        sink.DrawLine(pT0, pT1, 2.0f * uiScale, ColGuideMuted);
                    }
                    // Glowing Optimal sweet-spot bracket + end ticks
                    Vector3 optA = railBase + d.FwdLocal * optMinF;
                    Vector3 optB = railBase + d.FwdLocal * optEndF;
                    if (ProjectLine(optA, optB, out Vector2 pO0, out Vector2 pO1))
                    {
                        sink.DrawLine(pO0, pO1, 6.0f * uiScale, ColGuideOptFill);
                        sink.DrawLine(pO0, pO1, 2.4f * uiScale, ColGuideOpt);
                        if (ProjectLine(optA - d.UpLocal * tickH, optA + d.UpLocal * tickH, out Vector2 tA0, out Vector2 tA1))
                            sink.DrawLine(tA0, tA1, 1.8f * uiScale, ColGuideOpt);
                        if (ProjectLine(optB - d.UpLocal * tickH, optB + d.UpLocal * tickH, out Vector2 tB0, out Vector2 tB1))
                            sink.DrawLine(tB0, tB1, 1.8f * uiScale, ColGuideOpt);
                        if (Project((optA + optB) * 0.5f, out Vector2 pOptMid))
                            TryDrawMicro(pOptMid, new Vector2(-11f * uiScale, -14f * uiScale), "OPT", ColGuideOpt);
                    }
                    // Extended band clipped strictly to the physical barrel/forend
                    float extEndF = Mathf.Min(maxPractF, barrelFrontReach);
                    if (extEndF > optEndF + 0.01f && ProjectLine(optB, railBase + d.FwdLocal * extEndF, out Vector2 pE0, out Vector2 pE1))
                    {
                        sink.DrawLine(pE0, pE1, 2.0f * uiScale, ColGuideExt);
                    }
                    // Straight-arm 180 deg Max Practical tick + red over-extension cap ONLY when the gun is actually long enough to reach it!
                    if (maxPractF <= barrelFrontReach + 0.03f)
                    {
                        Vector3 maxPt = railBase + d.FwdLocal * maxPractF;
                        if (ProjectLineClipped(
                            maxPt - d.UpLocal * (tickH * 1.25f),
                            maxPt + d.UpLocal * (tickH * 1.25f),
                            out Vector2 pM0, out Vector2 pM1, out _, out bool clippedM1))
                        {
                            sink.DrawLine(pM0, pM1, 2.4f * uiScale, ColGuideMax);
                            if (!clippedM1)
                                TryDrawMicro(pM1, new Vector2(3f * uiScale, -6f * uiScale), "MAX", ColGuideMax);
                        }
                        if (barrelFrontReach > maxPractF + 0.01f
                            && ProjectLine(maxPt, railBase + d.FwdLocal * Mathf.Min(barrelFrontReach, maxPractF + 0.10f), out Vector2 pOv0, out Vector2 pOv1))
                        {
                            sink.DrawLine(pOv0, pOv1, 2.8f * uiScale, ColGuideMax);
                        }
                    }
                }
            }

            // B. Stock Optimal LOP Bracket behind pistol grip (line up the + buttpad pivot inside green LOP band!)
            if (SupportArmBiomechanics.TryComputeOptimalLopBand(
                in s.ArmRig, leftStance, ads,
                out double lopMinM, out double lopMaxM))
            {
                float pivotDrop = Vector3.Dot(d.ShoulderPivotLocal - d.FireportLocal, d.UpLocal);
                Vector3 lopBase = firingPosLocal + d.UpLocal * (pivotDrop - Vector3.Dot(firingPosLocal - d.FireportLocal, d.UpLocal));
                Vector3 lopA = lopBase - d.FwdLocal * (float)lopMinM;
                Vector3 lopB = lopBase - d.FwdLocal * (float)lopMaxM;
                float tickH = 0.014f;
                if (ProjectLine(lopA, lopB, out Vector2 pL0, out Vector2 pL1))
                {
                    sink.DrawLine(pL0, pL1, 5.5f * uiScale, ColGuideOptFill);
                    sink.DrawLine(pL0, pL1, 2.2f * uiScale, ColGuideOpt);
                    if (ProjectLine(lopA - d.UpLocal * tickH, lopA + d.UpLocal * tickH, out Vector2 ltA0, out Vector2 ltA1))
                        sink.DrawLine(ltA0, ltA1, 1.8f * uiScale, ColGuideOpt);
                    if (ProjectLine(lopB - d.UpLocal * tickH, lopB + d.UpLocal * tickH, out Vector2 ltB0, out Vector2 ltB1))
                        sink.DrawLine(ltB0, ltB1, 1.8f * uiScale, ColGuideOpt);
                    if (Project((lopA + lopB) * 0.5f, out Vector2 pLopMid))
                        TryDrawMicro(pLopMid, new Vector2(-11f * uiScale, 6f * uiScale), "LOP", ColGuideOpt);
                }
            }
        }

        // 3. Shoulder/Wrist Pivot + Bore-to-Shoulder Lever Arm h
        if (showHands && Project(d.ShoulderPivotLocal, out Vector2 pShoulder) && Project(d.PivotBoreLocal, out Vector2 pBoreAboveShoulder))
        {
            Color pivotCol = rZone == FiringArmZone.Optimal ? ColKeel : (rZone == FiringArmZone.Cramped ? ColTopHeavy : ColPivot);
            Color leverCol = rZone == FiringArmZone.Cramped ? ColTopHeavy : (rZone == FiringArmZone.Optimal ? ColKeel : ColLever);
            if (IsAnchorOnScreen(pShoulder, viewW, viewH, 16f * uiScale))
                sink.DrawCross(pShoulder, 6.5f * uiScale, 2.2f * uiScale, pivotCol);
            sink.DrawLine(pShoulder, pBoreAboveShoulder, 2.4f * uiScale, leverCol);
            Vector2 anchorLever = (pShoulder + pBoreAboveShoulder) * 0.5f;
            QueueTag(sink, anchorLever, new Vector2(10f * uiScale, -9f * uiScale), labels.LeverLabel, leverCol, uiScale, viewW, viewH, anchorMargin);
        }

        // 4. Firing-Hand <-> Support-Hand Reach Line
        if (drawHands && ProjectLineClipped(firingPosLocal, supportPosLocal, out Vector2 pRightH, out Vector2 pLeftH, out bool clippedRH, out bool clippedLH))
        {
            bool isOverBoreHold = applyLiveOverride && liveHands.SupportDropBelowBoreM < -0.025;
            Color handCol = lZone == SupportArmZone.OverExtended
                ? ColTopHeavy
                : (isOverBoreHold ? ColLever : (lZone == SupportArmZone.Optimal ? ColKeel : ColHands));
            sink.DrawLine(pRightH, pLeftH, 2.2f * uiScale, handCol);
            if (Project(firingPosLocal, out Vector2 pR) && IsAnchorOnScreen(pR, viewW, viewH, 12f * uiScale))
                sink.DrawDot(pR, 4.5f * uiScale, handCol);
            if (Project(supportPosLocal, out Vector2 pL) && IsAnchorOnScreen(pL, viewW, viewH, 16f * uiScale))
            {
                sink.DrawRing(pL, 8.0f * uiScale, 1.6f * uiScale, handCol);
                sink.DrawDot(pL, 5.0f * uiScale, handCol);
            }

            // Use exact 3D midpoint when either endpoint was near-plane clipped so clipped endpoints never synthesize a fake on-screen anchor
            Vector2 anchorHands;
            bool hasHandsAnchor;
            if (!clippedRH && !clippedLH)
            {
                anchorHands = (pRightH + pLeftH) * 0.5f;
                hasHandsAnchor = true;
            }
            else
            {
                hasHandsAnchor = Project((firingPosLocal + supportPosLocal) * 0.5f, out anchorHands);
            }
            if (hasHandsAnchor)
                QueueTag(sink, anchorHands, new Vector2(-12f * uiScale, 20f * uiScale), labels.HandLabel, handCol, uiScale, viewW, viewH, anchorMargin);
        }

        // 5. Reciprocating BCG Mass Stroke (static by default; animates only when Anim chip / F12 toggle is ON)
        if (showBcg && d.HasBcg && ProjectLineClipped(d.BcgFrontLocal, d.BcgRearLocal, out Vector2 pBcgF, out Vector2 pBcgR, out _, out bool clippedBcgRear))
        {
            sink.DrawLine(pBcgF, pBcgR, 5.5f * uiScale, ColBcgTrack);
            float t = 0f;
            if (animate)
            {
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
            }
            Vector3 carrierLocal = Vector3.Lerp(d.BcgFrontLocal, d.BcgRearLocal, t);
            if (t > 0.01f && ProjectLine(d.BcgFrontLocal, carrierLocal, out Vector2 pCarryA, out Vector2 pCarryB))
                sink.DrawLine(pCarryA, pCarryB, 3.2f * uiScale, ColBcg);
            if (Project(carrierLocal, out Vector2 pCarrier) && IsAnchorOnScreen(pCarrier, viewW, viewH, 12f * uiScale))
                sink.DrawDot(pCarrier, 5.5f * uiScale, ColBcg);
            if (!clippedBcgRear && IsAnchorOnScreen(pBcgR, viewW, viewH, 12f * uiScale))
                sink.DrawDot(pBcgR, 4.0f * uiScale, ColBcg);
            if (!clippedBcgRear)
                QueueTag(sink, pBcgR, new Vector2(-10f * uiScale, -32f * uiScale), labels.BcgLabel, ColBcg, uiScale, viewW, viewH, anchorMargin);
        }

        // 6. Color-Coded Part Mass Bubbles at Measured 3D Centroids (zero-alloc WeightLabel!)
        if (showParts)
        {
            float bubbleCullMargin = 24f * uiScale;
            for (int i = 0; i < d.Parts.Length; i++)
            {
                ref readonly var part = ref d.Parts[i];
                if (!Project(part.LocalPos, out Vector2 pPart))
                    continue;
                if (!IsAnchorOnScreen(pPart, viewW, viewH, bubbleCullMargin))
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

                float r = Mathf.Clamp(3.5f + Mathf.Sqrt(part.WeightKg) * 5.0f, 4f, 13.0f) * uiScale;
                sink.DrawRing(pPart, r, 1.7f * uiScale, c);
                sink.DrawDot(pPart, r * 0.45f, new Color(c.r, c.g, c.b, c.a * 0.50f));
                if (!compact && part.WeightLabel.Length > 0)
                {
                    TryDrawMicro(pPart, new Vector2(r + 3f, -6f * uiScale), part.WeightLabel, c);
                }
            }
        }

        // 7. Muzzle Forces: Clean segmented axial momentum bar + brake vents + comp downforce + side pull
        if (showForces && Project(d.FireportLocal, out Vector2 pFp))
        {
            double rawTotal = Math.Max(0.25, s.BulletImpulseNs + s.RawGasImpulseNs);
            float totalBarLen = Mathf.Clamp((float)(rawTotal / 12.0), 0.35f, 1.45f) * 0.24f * lpm;
            float bulletFrac = Mathf.Clamp01((float)(s.BulletImpulseNs / rawTotal));
            float gasEffFrac = Mathf.Clamp01((float)(s.EffectiveGasImpulseNs / rawTotal));

            float lenBullet = totalBarLen * bulletFrac;
            float lenActive = totalBarLen * Mathf.Clamp01(bulletFrac + gasEffFrac);

            Vector3 pBulLocal = d.FireportLocal + d.FwdLocal * lenBullet;
            Vector3 pActLocal = d.FireportLocal + d.FwdLocal * lenActive;
            Vector3 pRawLocal = d.FireportLocal + d.FwdLocal * totalBarLen;

            // A. Solid Yellow Bullet Momentum Segment
            if (Project(pBulLocal, out Vector2 pBulEnd))
            {
                sink.DrawLine(pFp, pBulEnd, 3.2f * uiScale, ColBullet);
                if (lenActive <= lenBullet + 0.004f)
                    sink.DrawArrow(pFp, pBulEnd, 3.2f * uiScale, 8f * uiScale, ColBullet);
            }

            // B. Solid Orange Uncorked Gas Segment + Arrowhead at net recoil tip
            if (lenActive > lenBullet + 0.004f && Project(pBulLocal, out Vector2 pGStart) && Project(pActLocal, out Vector2 pGEnd))
            {
                sink.DrawArrow(pGStart, pGEnd, 3.2f * uiScale, 8f * uiScale, ColGas);
            }

            // C. Dashed Translucent Mitigated Gas Cut Segment
            if (s.BrakeReductionPct > 1.5 && totalBarLen > lenActive + 0.006f
                && Project(pActLocal, out Vector2 pCutA) && Project(pRawLocal, out Vector2 pCutB))
            {
                if (TryClipSegmentToViewport(pCutA, pCutB, viewW, viewH, 32f * uiScale, out Vector2 cCutA, out Vector2 cCutB))
                    sink.DrawDashedLine(cCutA, cCutB, 5f * uiScale, 4f * uiScale, 2.4f * uiScale, ColGasCut);
                Vector3 cutTickA = pRawLocal - d.UpLocal * (0.011f * lpm);
                Vector3 cutTickB = pRawLocal + d.UpLocal * (0.011f * lpm);
                if (ProjectLine(cutTickA, cutTickB, out Vector2 ct0, out Vector2 ct1))
                    sink.DrawLine(ct0, ct1, 2.0f * uiScale, ColGas);
                if (labels.GasCutMicroLabel.Length > 0)
                    TryDrawMicro((pCutA + pCutB) * 0.5f, new Vector2(-14f * uiScale, 7f * uiScale), labels.GasCutMicroLabel, ColGas);
            }

            // D. Short crisp rearward brake baffle ticks
            if (s.ActiveMuzzleType == MuzzleType.MuzzleBrake || s.ActiveMuzzleType == MuzzleType.Compensator)
            {
                Vector3 jetR = d.FireportLocal + d.RightLocal * (0.036f * lpm) - d.FwdLocal * (0.018f * lpm);
                Vector3 jetL = d.FireportLocal - d.RightLocal * (0.036f * lpm) - d.FwdLocal * (0.018f * lpm);
                if (Project(jetR, out Vector2 pJr)) sink.DrawArrow(pFp, pJr, 1.8f * uiScale, 5f * uiScale, ColGas);
                if (Project(jetL, out Vector2 pJl)) sink.DrawArrow(pFp, pJl, 1.8f * uiScale, 5f * uiScale, ColGas);
            }

            // E. Single clean downward Compensator downforce vector
            if (s.CompTorqueNms > 0.002)
            {
                Vector3 compDown = d.FireportLocal - d.UpLocal * (0.085f * lpm);
                if (Project(compDown, out Vector2 pCd)) sink.DrawArrow(pFp, pCd, 2.4f * uiScale, 7f * uiScale, ColComp);
            }

            // F. Asymmetric side-rail yaw pull vector
            if (Math.Abs(s.AsymYawLeverM) > 0.001)
            {
                float dir = s.AsymYawLeverM > 0.0 ? 1f : -1f;
                Vector3 asymEnd = d.FireportLocal + d.RightLocal * (dir * 0.095f * lpm);
                if (Project(asymEnd, out Vector2 pAsym))
                {
                    sink.DrawArrow(pFp, pAsym, 2.4f * uiScale, 7f * uiScale, ColAsym);
                    QueueTag(sink, pAsym, new Vector2(6f * uiScale, -8f * uiScale), labels.AsymLabel, ColAsym, uiScale, viewW, viewH, anchorMargin);
                }
            }

            QueueTag(sink, pFp, new Vector2(10f * uiScale, -26f * uiScale), labels.MuzzleLabel, ColBullet, uiScale, viewW, viewH, anchorMargin);
        }

        // 8. Glowing Gold 3D Center of Mass (updates LIVE during ammo depletion on Main Camera!)
        Vector3 comLocal = isLiveMainCam
            ? (d.PivotBoreLocal + d.RightLocal * (float)s.ComXMeters + d.UpLocal * (float)s.ComYMeters + d.FwdLocal * (float)s.ComZMeters)
            : d.ComLocal;
        if (showCom && Project(comLocal, out Vector2 pCom))
        {
            float gravLen = Mathf.Clamp(0.06f + (float)(s.StandingCantileverNm / 45.0) * 0.10f, 0.06f, 0.18f) * lpm;
            if (Project(comLocal - d.UpLocal * gravLen, out Vector2 pGravEnd))
            {
                sink.DrawArrow(pCom, pGravEnd, 2.5f * uiScale, 7.5f * uiScale, ColGravity);
            }

            if (IsAnchorOnScreen(pCom, viewW, viewH, 28f * uiScale))
            {
                if (s.TopHeavyLoad > 0.08)
                {
                    float arcR = (13f + (float)s.TopHeavyLoad * 10f) * uiScale;
                    sink.DrawArc(pCom, arcR, -145f, -35f, 2.4f * uiScale, ColTopHeavy);
                }
                else if (s.KeelStabilityBonus > 0.03)
                {
                    float arcR = 13f * uiScale;
                    sink.DrawArc(pCom, arcR, 35f, 145f, 2.4f * uiScale, ColKeel);
                }

                sink.DrawRing(pCom, 9f * uiScale, 2.4f * uiScale, ColCom);
                sink.DrawCross(pCom, 12f * uiScale, 1.8f * uiScale, ColCom);
                sink.DrawDot(pCom, 4.5f * uiScale, ColCom);
            }

            QueueTag(sink, pCom, new Vector2(14f * uiScale, -10f * uiScale), labels.ComLabel, ColCom, uiScale, viewW, viewH, anchorMargin);
        }

        // 9. Flush all queued callout tags with anti-overlap separation & HUD safe-zone clamping
        FlushQueuedTags(sink, localView, footerRect, isLiveMainCam, uiScale, baseScale);
    }

    private static void QueueTag(
        IXRayRenderSink sink,
        Vector2 anchorPt,
        Vector2 offset,
        string text,
        Color col,
        float uiScale,
        float viewW,
        float viewH,
        float anchorMargin)
    {
        if (string.IsNullOrEmpty(text) || _tagCount >= TagQueue.Length)
            return;
        if (!IsAnchorOnScreen(anchorPt, viewW, viewH, anchorMargin))
            return;

        Vector2 pos = anchorPt + offset;
        float w = Mathf.Min(sink.EstimateTagWidth(text, uiScale), Mathf.Max(40f, viewW - 8f));
        float h = 16f * uiScale;
        float rx = Mathf.Clamp(pos.x, 4f, Mathf.Max(4f, viewW - w - 4f));
        TagQueue[_tagCount++] = new TagBox
        {
            Rect = new Rect(rx, pos.y, w, h),
            Text = text,
            Color = col,
        };
    }

    private static void FlushQueuedTags(
        IXRayRenderSink sink,
        Rect viewRect,
        Rect footerRect,
        bool isLiveMainCam,
        float uiScale,
        float baseScale)
    {
        if (_tagCount <= 0)
            return;

        float maxBottomY = footerRect.y - 4f;
        float pad = 3f * uiScale;

        // Clamp visible tags into viewport & keep clear of EFT's Main-Camera bottom-left health and bottom-right ammo HUDs
        for (int i = 0; i < _tagCount; i++)
        {
            Rect r = TagQueue[i].Rect;
            r.y = Mathf.Clamp(r.y, 4f, Mathf.Max(4f, maxBottomY - r.height));

            if (isLiveMainCam)
            {
                float leftHudW = 310f * baseScale;
                float leftHudTop = viewRect.height - 225f * baseScale;
                if (r.x < leftHudW && r.yMax > leftHudTop)
                    r.y = Mathf.Max(4f, leftHudTop - r.height - pad);

                float rightHudLeft = viewRect.width - 275f * baseScale;
                float rightHudTop = viewRect.height - 145f * baseScale;
                if (r.xMax > rightHudLeft && r.yMax > rightHudTop)
                    r.y = Mathf.Max(4f, rightHudTop - r.height - pad);
            }

            TagQueue[i].Rect = r;
        }

        // Two-pass zero-alloc pairwise vertical anti-overlap sweep
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < _tagCount; i++)
            {
                for (int j = i + 1; j < _tagCount; j++)
                {
                    Rect a = TagQueue[i].Rect;
                    Rect b = TagQueue[j].Rect;
                    if (a.xMax + pad <= b.x || b.xMax + pad <= a.x)
                        continue;
                    if (a.yMax + pad <= b.y || b.yMax + pad <= a.y)
                        continue;

                    float overlap = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.y, b.y) + pad;
                    float shift = overlap * 0.5f;
                    if (a.y <= b.y)
                    {
                        a.y -= shift;
                        b.y += shift;
                    }
                    else
                    {
                        a.y += shift;
                        b.y -= shift;
                    }
                    a.y = Mathf.Clamp(a.y, 4f, Mathf.Max(4f, maxBottomY - a.height));
                    b.y = Mathf.Clamp(b.y, 4f, Mathf.Max(4f, maxBottomY - b.height));
                    TagQueue[i].Rect = a;
                    TagQueue[j].Rect = b;
                }
            }
        }

        // Emit all resolved tags cleanly on top of 3D lines
        for (int i = 0; i < _tagCount; i++)
        {
            ref readonly TagBox t = ref TagQueue[i];
            sink.DrawTagBox(t.Rect, t.Text, t.Color, uiScale);
        }
    }

    // =========================================================================
    // IMGUI Helpers (used ONLY for Live Main-Camera X-Ray in raid / Hideout)
    // =========================================================================

    private static void DrawImguiFooter(Rect footerRect, string summaryRibbon, float uiScale)
    {
        DrawRect(footerRect, BgTag);
        DrawBorder(footerRect, BorderSubtle);

        float cx = footerRect.x + 6f * uiScale;
        float cy = footerRect.y + 3f * uiScale;
        float ch = 16f * uiScale;
        for (int i = 0; i < FilterChips.Length; i++)
        {
            ref readonly FooterChipSpec spec = ref FilterChips[i];
            float cw = ComputeChipWidth(spec.Label, uiScale);
            if (cx + cw > footerRect.xMax - 4f * uiScale)
                break;
            bool on = spec.InvertVisual ? !spec.Entry.Value : spec.Entry.Value;
            DrawFilterChip(new Rect(cx, cy, cw, ch), spec.Label, spec.Swatch, on, uiScale);
            cx += cw + 4f * uiScale;
        }

        GUI.color = new Color(0.90f, 0.94f, 1.0f, 0.96f);
        GUI.Label(new Rect(footerRect.x + 8f * uiScale, footerRect.y + 22f * uiScale, footerRect.width - 16f * uiScale, 17f * uiScale),
            summaryRibbon, _legendStyle!);
        GUI.color = Color.white;
    }

    private static void EnsureStyles(float uiScale)
    {
        if (_whiteTex == null)
        {
            _whiteTex = new Texture2D(1, 1, TextureFormat.ARGB32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
        }
        if (_tagStyle == null)
        {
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
            _microStyle = new GUIStyle(_tagBoldStyle) { fontSize = 9 };
            _lastFontScaleKey = -1;
        }

        int scaleKey = Mathf.RoundToInt(uiScale * 20f);
        if (scaleKey != _lastFontScaleKey)
        {
            _lastFontScaleKey = scaleKey;
            _tagStyle!.fontSize = Mathf.Clamp(Mathf.RoundToInt(10f * uiScale), 8, 20);
            _tagBoldStyle!.fontSize = Mathf.Clamp(Mathf.RoundToInt(10f * uiScale), 8, 20);
            _legendStyle!.fontSize = Mathf.Clamp(Mathf.RoundToInt(11f * uiScale), 8, 22);
            _microStyle!.fontSize = Mathf.Clamp(Mathf.RoundToInt(9f * uiScale), 7, 18);
        }
    }

    private static float ComputeChipWidth(string text, float uiScale)
    {
        float charW = _tagStyle != null ? _tagStyle.fontSize * 0.62f : (6.2f * uiScale);
        return text.Length * charW + 18f * uiScale;
    }

    private static void DrawFilterChip(Rect r, string text, Color swatch, bool enabled, float uiScale)
    {
        DrawRect(r, enabled ? BgPill : BgChipOff);
        DrawBorder(r, enabled ? new Color(swatch.r, swatch.g, swatch.b, 0.55f) : new Color(0.45f, 0.52f, 0.62f, 0.22f));
        float dot = 6.5f * uiScale;
        DrawRect(new Rect(r.x + 4f * uiScale, r.y + (r.height - dot) * 0.5f, dot, dot),
            enabled ? swatch : new Color(swatch.r, swatch.g, swatch.b, 0.25f));
        GUI.color = enabled ? new Color(0.92f, 0.96f, 1.0f, 0.96f) : new Color(0.62f, 0.68f, 0.76f, 0.48f);
        GUI.Label(new Rect(r.x + dot + 7f * uiScale, r.y, r.width - dot - 8f * uiScale, r.height), text, _tagStyle!);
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
/// Dedicated MonoBehaviour owning OnGUI() strictly for the Live Main-Camera 3D X-Ray Rig Overlay;
/// disabled in all menu / Inspect / Modding / Edit Preset screens and whenever Main-Camera X-Ray is off
/// so Unity skips OnGUI dispatch completely.
/// </summary>
internal sealed class Weapon3DPhysicsOverlayBehaviour : MonoBehaviour
{
    private void OnGUI()
    {
        Weapon3DPhysicsOverlay.Draw();
    }
}
