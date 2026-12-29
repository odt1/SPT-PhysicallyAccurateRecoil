using System;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.UI;

/// <summary>
/// Option 3 (gated by F12 ShowModdingSprayPreview): Docked read-only 2D simulated spray comparison card
/// rendered beside CharacteristicsPanel inside Weapon Modding and Edit Preset screens.
///
/// - Current build is drawn in amber; hovered attachment comparison is drawn in cyan.
/// - Follows CharacteristicsPanel automatically (even if dragged) and hides when collapsed or closed.
/// - Owns a dedicated MonoBehaviour toggle so Unity skips OnGUI dispatch completely outside Modding.
/// </summary>
internal static class ModdingSprayPreviewOverlay
{
    private static readonly FieldInfo? CharPanelItemField = AccessTools.Field(typeof(CharacteristicsPanel), "_item");
    private static readonly FieldInfo? CharPanelCompareField = AccessTools.Field(typeof(CharacteristicsPanel), "_compareItem");
    private static readonly FieldInfo? CharPanelBodyField = AccessTools.Field(typeof(CharacteristicsPanel), "_characteristics");

    private static ModdingSprayPreviewBehaviour? _behaviour;
    private static CharacteristicsPanel? _activePanel;
    private static Weapon? _currentWeapon;
    private static Weapon? _compareWeapon;
    private static string _hoveredPartName = string.Empty;

    private static WeaponUiPreviewResult? _currentPreview;
    private static WeaponUiPreviewResult? _comparePreview;
    private static bool _currentUsedDefaultAmmo;

    // Pre-formatted strings (rebuilt ONLY on weapon/hover/settings change - zero per-frame allocations)
    private static string _badgeText = "10RD AUTO";
    private static string _subLine = string.Empty;
    private static bool _subLineIsCompare;
    private static string _ammoNoteLine = string.Empty;
    private static string _statLine1 = string.Empty;
    private static int _statLine1Tone; // 0=normal, 1=good, 2=bad
    private static string _statLine2 = string.Empty;
    private static int _statLine2Tone; // 0=normal, 1=good, 2=bad
    private static float _scaleMaxUp = 6f;
    private static float _scaleMaxSide = 3f;
    private static string _topScaleLabel = "+6\u00B0";
    private static string _sideScaleLabel = "\u00B13\u00B0";

    private static readonly float[] PitchScales = { 2f, 3f, 5f, 8f, 12f, 18f, 25f, 35f, 50f };
    private static readonly float[] YawScales = { 1f, 2f, 3f, 5f, 8f, 12f, 18f, 25f };
    private static readonly Vector3[] WorldCornersBuf = new Vector3[4];

    // IMGUI resources (disposed cleanly on plugin unload)
    private static Texture2D? _whiteTex;
    private static GUIStyle? _titleStyle;
    private static GUIStyle? _pillStyle;
    private static GUIStyle? _subStyle;
    private static GUIStyle? _subCyanStyle;
    private static GUIStyle? _mutedStyle;
    private static GUIStyle? _statStyle;
    private static GUIStyle? _statGoodStyle;
    private static GUIStyle? _statBadStyle;
    private static GUIStyle? _microStyle;

    private static readonly Color BgPanel = new(0.055f, 0.068f, 0.095f, 0.92f);
    private static readonly Color BgHeader = new(0.032f, 0.042f, 0.064f, 0.96f);
    private static readonly Color BorderColor = new(0.42f, 0.54f, 0.72f, 0.38f);
    private static readonly Color DividerColor = new(1f, 1f, 1f, 0.10f);
    private static readonly Color ScopeBg = new(0.022f, 0.030f, 0.048f, 0.97f);
    private static readonly Color ScopeGrid = new(0.45f, 0.58f, 0.78f, 0.15f);
    private static readonly Color ScopeAxis = new(0.65f, 0.78f, 0.95f, 0.36f);

    private static readonly Color ColAmber = new(0.96f, 0.60f, 0.22f, 1f);
    private static readonly Color ColAmberLine = new(0.96f, 0.60f, 0.22f, 0.72f);
    private static readonly Color ColCyan = new(0.28f, 0.84f, 1.00f, 1f);
    private static readonly Color ColCyanLine = new(0.28f, 0.84f, 1.00f, 0.85f);
    private static readonly Color ColGood = new(0.32f, 0.86f, 0.52f, 1f);
    private static readonly Color ColBad = new(0.94f, 0.38f, 0.38f, 1f);
    private static readonly Color ColMuted = new(0.62f, 0.70f, 0.78f, 1f);

    public static bool IsOverlayWanted =>
        RecoilSettings.Enabled.Value
        && RecoilSettings.ShowModdingSprayPreview.Value
        && _activePanel != null
        && _currentWeapon != null;

    public static void BindBehaviour(ModdingSprayPreviewBehaviour behaviour)
    {
        _behaviour = behaviour;
        UpdateBehaviourEnabled();
    }

    public static void AttachPanel(CharacteristicsPanel panel, Weapon weapon)
    {
        _activePanel = panel;
        _currentWeapon = weapon;
        _compareWeapon = null;
        _comparePreview = null;
        _hoveredPartName = string.Empty;
        RefreshData();
        UpdateBehaviourEnabled();
    }

    public static void SetCompare(CharacteristicsPanel panel, Weapon baseWeapon, Weapon compareWeapon, string hoveredPartName)
    {
        _activePanel = panel;
        _currentWeapon = baseWeapon;
        _compareWeapon = compareWeapon;
        _hoveredPartName = hoveredPartName ?? string.Empty;
        RefreshData();
        UpdateBehaviourEnabled();
    }

    public static void ClearCompare(CharacteristicsPanel panel)
    {
        if (_activePanel != null && !ReferenceEquals(_activePanel, panel))
            return;
        _compareWeapon = null;
        _comparePreview = null;
        _hoveredPartName = string.Empty;
        RefreshData();
        UpdateBehaviourEnabled();
    }

    public static void DetachPanel(CharacteristicsPanel? panel)
    {
        if (panel == null || ReferenceEquals(_activePanel, panel))
        {
            _activePanel = null;
            _currentWeapon = null;
            _compareWeapon = null;
            _currentPreview = null;
            _comparePreview = null;
            _hoveredPartName = string.Empty;
            UpdateBehaviourEnabled();
        }
    }

    public static void RefreshFromLivePreview(Weapon? weapon)
    {
        if (_activePanel == null || _currentWeapon == null)
            return;
        if (weapon != null && !ReferenceEquals(_currentWeapon, weapon) && !ReferenceEquals(_compareWeapon, weapon))
            return;

        RefreshData();
        UpdateBehaviourEnabled();
    }

    public static void OnSettingsChanged()
    {
        // Live-refresh currently open Modding/Edit Preset CharacteristicsPanel when user flips F12 UI toggles!
        if (_activePanel != null && _activePanel.gameObject != null && _activePanel.gameObject.activeInHierarchy)
        {
            try
            {
                Item? item = CharPanelItemField?.GetValue(_activePanel) as Item;
                Item? cmp = CharPanelCompareField?.GetValue(_activePanel) as Item;
                if (item != null && cmp != null)
                {
                    _activePanel.InstantiateItemFields(item, cmp);
                }
            }
            catch { }
        }

        RefreshData();
        UpdateBehaviourEnabled();
    }

    public static void Dispose()
    {
        DetachPanel(null);
        if (_whiteTex != null)
        {
            UnityEngine.Object.Destroy(_whiteTex);
            _whiteTex = null;
        }
        _titleStyle = null;
    }

    private static void UpdateBehaviourEnabled()
    {
        if (_behaviour != null)
        {
            _behaviour.enabled = IsOverlayWanted;
        }
    }

    private static void RefreshData()
    {
        if (_currentWeapon == null || !RecoilSettings.Enabled.Value)
        {
            _currentPreview = null;
            _comparePreview = null;
            return;
        }

        EftWeaponSynthesizer.SynthesisDiagnostics curDiag;
        try
        {
            _currentPreview = WeaponInspectorUi.GetOrEvaluateWeapon(_currentWeapon, out curDiag, out _currentUsedDefaultAmmo);
            _comparePreview = _compareWeapon != null
                ? WeaponInspectorUi.GetOrEvaluateWeapon(_compareWeapon, out _, out _)
                : null;
        }
        catch
        {
            _currentPreview = null;
            _comparePreview = null;
            return;
        }

        var cur = _currentPreview;
        var cmp = _comparePreview;

        _badgeText = cur.BurstMode switch
        {
            PreviewBurstMode.FullAuto10Rd => "10RD AUTO",
            PreviewBurstMode.SemiRapid5Rd => "5RD SEMI",
            _ => "1-SHOT",
        };

        string gunName = _currentWeapon.Template != null
            ? WeaponArchetypeDatabase.GetLocalizedName(_currentWeapon.Template)
            : cur.Archetype.Name;

        if (cmp != null && !string.IsNullOrEmpty(_hoveredPartName))
        {
            _subLineIsCompare = true;
            _subLine = $"Hover: {Trunc(_hoveredPartName, 26)}";
        }
        else if (curDiag.UsedWeaponCustomizerGrip || curDiag.UsedWeaponCustomizerStock)
        {
            _subLineIsCompare = true;
            string wcNote = curDiag.UsedWeaponCustomizerGrip && curDiag.UsedWeaponCustomizerStock
                ? $"WC: Grip {cur.Snapshot.EffectiveHandguardReachM * 100.0:0}cm, Stk {cur.Snapshot.AppliedStockVerticalDeltaM * 1000.0:+0;-0;0}mm"
                : (curDiag.UsedWeaponCustomizerGrip
                    ? $"WC: Grip reach {cur.Snapshot.EffectiveHandguardReachM * 100.0:0}cm ({cur.Snapshot.HandLeverage:0.00}x)"
                    : $"WC: Stk {cur.Snapshot.AppliedStockAxialDeltaM * 100.0:+0.0;-0.0;0.0}cm, {cur.Snapshot.AppliedStockVerticalDeltaM * 1000.0:+0;-0;0}mm");
            _subLine = Trunc(wcNote, 32);
        }
        else
        {
            _subLineIsCompare = false;
            _subLine = $"Build: {Trunc(gunName, 27)}";
        }

        _ammoNoteLine = _currentUsedDefaultAmmo
            ? $"Sim: {Trunc(cur.Ammo.Name, 22)} (no mag)"
            : $"Sim: {Trunc(cur.Ammo.Name, 28)}";

        // Auto-fit angular scale cleanly around BOTH Current and Compare traces
        float maxP = cur.PeakTracePitchDeg;
        float maxY = cur.PeakTraceAbsYawDeg;
        if (cmp != null)
        {
            if (cmp.PeakTracePitchDeg > maxP) maxP = cmp.PeakTracePitchDeg;
            if (cmp.PeakTraceAbsYawDeg > maxY) maxY = cmp.PeakTraceAbsYawDeg;
        }
        _scaleMaxUp = PickScale(maxP * 1.18f, PitchScales);
        _scaleMaxSide = PickScale(Math.Max(maxY * 1.35f, _scaleMaxUp * 0.42f), YawScales);
        _topScaleLabel = $"+{_scaleMaxUp:0}\u00B0";
        _sideScaleLabel = $"\u00B1{_scaleMaxSide:0}\u00B0";

        if (cmp != null)
        {
            double curClimb = cur.BurstShots > 1 ? cur.BurstClimbDeg : cur.SingleShotFlipDeg;
            double cmpClimb = cmp.BurstShots > 1 ? cmp.BurstClimbDeg : cmp.SingleShotFlipDeg;
            double climbDelta = cmpClimb - curClimb;
            double climbPct = curClimb > 0.05 ? (climbDelta / curClimb) * 100.0 : 0.0;

            string climbLabel = cur.BurstShots > 1 ? "Climb" : "Flip";
            if (Math.Abs(climbDelta) < 0.03)
            {
                _statLine1 = $"{climbLabel}: {curClimb:0.0}\u00B0 (no change)";
                _statLine1Tone = 0;
            }
            else
            {
                _statLine1 = $"{climbLabel}: {curClimb:0.0}\u00B0 -> {cmpClimb:0.0}\u00B0 ({climbPct:+0;-0;0}%)";
                _statLine1Tone = climbDelta < 0.0 ? 1 : 2;
            }

            double sideDelta = cmp.HorizontalBounceDeg - cur.HorizontalBounceDeg;
            double kickDelta = cmp.KickEnergyJ - cur.KickEnergyJ;
            if (Math.Abs(sideDelta) >= 0.015)
            {
                _statLine2 = $"Side \u00B1{cur.HorizontalBounceDeg:0.00}\u00B0->\u00B1{cmp.HorizontalBounceDeg:0.00}\u00B0 | Kick {cmp.KickEnergyJ:0.0}J";
                _statLine2Tone = sideDelta < 0.0 ? 1 : 2;
            }
            else if (Math.Abs(kickDelta) >= 0.1)
            {
                _statLine2 = $"Kick: {cur.KickEnergyJ:0.0} -> {cmp.KickEnergyJ:0.0} J | Lock {cmp.ControlLockPct:0}%";
                _statLine2Tone = kickDelta < 0.0 ? 1 : 2;
            }
            else
            {
                _statLine2 = $"Side \u00B1{cmp.HorizontalBounceDeg:0.00}\u00B0 | Kick {cmp.KickEnergyJ:0.0}J | Lock {cmp.ControlLockPct:0}%";
                _statLine2Tone = 0;
            }
        }
        else
        {
            _statLine1Tone = 0;
            _statLine2Tone = 0;
            _statLine1 = cur.BurstShots > 1
                ? $"Climb: {cur.BurstClimbDeg:0.0}\u00B0 ({cur.AvgClimbPerShotDeg:0.00}\u00B0/rd) | Side \u00B1{cur.HorizontalBounceDeg:0.00}\u00B0"
                : $"Flip: {cur.SingleShotFlipDeg:0.00}\u00B0 | Side \u00B1{cur.HorizontalBounceDeg:0.00}\u00B0";
            _statLine2 = $"Kick: {cur.KickEnergyJ:0.0} J | Lock: {cur.ControlLockPct:0}% | Stand ADS";
        }
    }

    public static void Draw()
    {
        if (!IsOverlayWanted || _currentPreview == null)
            return;

        if (Event.current == null || Event.current.type != EventType.Repaint)
            return;

        // Auto-hide if CharacteristicsPanel was destroyed, deactivated, or collapsed by the user
        if (_activePanel == null || _activePanel.gameObject == null || !_activePanel.gameObject.activeInHierarchy)
        {
            DetachPanel(null);
            return;
        }

        GameObject? charBody = CharPanelBodyField?.GetValue(_activePanel) as GameObject;
        if (charBody != null && !charBody.activeInHierarchy)
            return;

        EnsureStyles();

        float uiScale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 2.0f);
        float virtW = Screen.width / uiScale;
        float virtH = Screen.height / uiScale;

        const float cardW = 248f;
        const float cardH = 266f;

        ComputeDockPosition(charBody ?? _activePanel.gameObject, uiScale, virtW, virtH, cardW, cardH, out float x, out float y);

        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
        try
        {
            DrawCard(x, y, cardW, cardH);
        }
        finally
        {
            GUI.matrix = prevMatrix;
            GUI.color = Color.white;
        }
    }

    private static void ComputeDockPosition(
        GameObject anchorGo,
        float uiScale,
        float virtW,
        float virtH,
        float cardW,
        float cardH,
        out float outX,
        out float outY)
    {
        outX = 360f;
        outY = Math.Max(8f, virtH - cardH - 36f);

        RectTransform? rt = anchorGo.transform as RectTransform;
        if (rt == null)
            return;

        Canvas? canvas = anchorGo.GetComponentInParent<Canvas>();
        Camera? cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera
            : null;

        rt.GetWorldCorners(WorldCornersBuf);
        Vector2 bl = RectTransformUtility.WorldToScreenPoint(cam, WorldCornersBuf[0]);
        Vector2 tr = RectTransformUtility.WorldToScreenPoint(cam, WorldCornersBuf[2]);

        float panelLeft = bl.x / uiScale;
        float panelRight = tr.x / uiScale;
        float panelBottom = (Screen.height - bl.y) / uiScale;
        float panelTop = (Screen.height - tr.y) / uiScale;

        if (panelRight - panelLeft < 40f || panelBottom - panelTop < 40f)
            return;

        const float gap = 10f;
        float rightX = panelRight + gap;
        float leftX = panelLeft - gap - cardW;

        // Prefer right of CharacteristicsPanel; flip left if dragged near right edge
        outX = (rightX + cardW <= virtW - 8f)
            ? rightX
            : (leftX >= 8f ? leftX : virtW - cardW - 8f);

        // Align bottom edge cleanly with CharacteristicsPanel
        outY = panelBottom - cardH;
        outX = Mathf.Clamp(outX, 8f, Math.Max(8f, virtW - cardW - 8f));
        outY = Mathf.Clamp(outY, 8f, Math.Max(8f, virtH - cardH - 8f));
    }

    private static void DrawCard(float x, float y, float w, float h)
    {
        var cur = _currentPreview!;
        var cmp = _comparePreview;

        DrawRect(new Rect(x, y, w, h), BgPanel);
        DrawRect(new Rect(x, y, w, 24f), BgHeader);
        DrawBorder(new Rect(x, y, w, h), BorderColor);

        // Header
        GUI.Label(new Rect(x + 9f, y + 4f, 145f, 16f), "PAR SPRAY PREVIEW", _titleStyle!);
        Rect pill = new Rect(x + w - 74f, y + 4f, 66f, 16f);
        DrawRect(pill, cmp != null ? new Color(0.14f, 0.42f, 0.56f, 0.90f) : new Color(0.28f, 0.34f, 0.44f, 0.85f));
        GUI.Label(pill, _badgeText, _pillStyle!);

        float lx = x + 10f;
        float cw = w - 20f;
        float cy = y + 28f;

        // Subtitle (Active Build vs Hovered Part)
        GUI.Label(new Rect(lx, cy, cw, 15f), _subLine, _subLineIsCompare ? _subCyanStyle! : _subStyle!);
        cy += 15f;

        // 2D Spray Canvas
        const float canvasH = 154f;
        Rect scope = new Rect(lx, cy, cw, canvasH);
        DrawScopeCanvas(scope, cur, cmp);
        cy += canvasH + 5f;

        // Compact legend row
        float legX = lx;
        legX = DrawLegendChip(legX, cy, ColAmber, "Current");
        if (cmp != null)
            legX = DrawLegendChip(legX + 6f, cy, ColCyan, "Hovered");
        GUI.Label(new Rect(lx + cw - 118f, cy, 118f, 13f), _ammoNoteLine, _microStyle!);
        cy += 15f;

        DrawRect(new Rect(lx, cy, cw, 1f), DividerColor);
        cy += 5f;

        // 2-line plain-English summary / delta
        GUIStyle s1 = _statLine1Tone == 1 ? _statGoodStyle! : (_statLine1Tone == 2 ? _statBadStyle! : _statStyle!);
        GUIStyle s2 = _statLine2Tone == 1 ? _statGoodStyle! : (_statLine2Tone == 2 ? _statBadStyle! : _mutedStyle!);
        GUI.Label(new Rect(lx, cy, cw, 15f), _statLine1, s1);
        cy += 15f;
        GUI.Label(new Rect(lx, cy, cw, 15f), _statLine2, s2);
    }

    private readonly struct ScopeMapper
    {
        private readonly float _originX;
        private readonly float _originY;
        private readonly float _halfPlotW;
        private readonly float _plotH;
        private readonly float _maxUp;
        private readonly float _minDown;
        private readonly float _invPitchSpan;
        private readonly float _invMaxSide;

        public ScopeMapper(float originX, float originY, float plotW, float plotH, float maxUp, float minDown, float maxSide)
        {
            _originX = originX;
            _originY = originY;
            _halfPlotW = plotW * 0.5f;
            _plotH = plotH;
            _maxUp = maxUp;
            _minDown = minDown;
            _invPitchSpan = 1f / (maxUp + minDown);
            _invMaxSide = 1f / maxSide;
        }

        public Vector2 Map(float yawDeg, float pitchDeg)
        {
            float nx = Mathf.Clamp(yawDeg * _invMaxSide, -1f, 1f);
            float ny = Mathf.Clamp(pitchDeg, -_minDown, _maxUp);
            return new Vector2(_originX + nx * _halfPlotW, _originY - ny * _invPitchSpan * _plotH);
        }
    }

    private static void DrawScopeCanvas(Rect scope, WeaponUiPreviewResult cur, WeaponUiPreviewResult? cmp)
    {
        DrawRect(scope, ScopeBg);
        DrawBorder(scope, BorderColor);

        float pad = 10f;
        float plotW = scope.width - pad * 2f;
        float plotH = scope.height - pad * 2f;
        float maxUp = _scaleMaxUp;
        float minDown = maxUp * 0.14f;
        float maxSide = _scaleMaxSide;

        float originX = scope.x + scope.width * 0.5f;
        float originY = scope.y + pad + plotH * (maxUp / (maxUp + minDown));
        var mapper = new ScopeMapper(originX, originY, plotW, plotH, maxUp, minDown, maxSide);

        // Subtle gridlines (horizontal every 50% of maxUp, vertical at +/-50% of maxSide)
        DrawRect(new Rect(scope.x + 1f, mapper.Map(0f, maxUp * 0.5f).y, scope.width - 2f, 1f), ScopeGrid);
        DrawRect(new Rect(scope.x + 1f, mapper.Map(0f, maxUp).y, scope.width - 2f, 1f), ScopeGrid);
        DrawRect(new Rect(mapper.Map(-maxSide * 0.5f, 0f).x, scope.y + 1f, 1f, scope.height - 2f), ScopeGrid);
        DrawRect(new Rect(mapper.Map(maxSide * 0.5f, 0f).x, scope.y + 1f, 1f, scope.height - 2f), ScopeGrid);

        // Crosshair axes through (0,0)
        DrawRect(new Rect(scope.x + 1f, originY, scope.width - 2f, 1f), ScopeAxis);
        DrawRect(new Rect(originX, scope.y + 1f, 1f, scope.height - 2f), ScopeAxis);

        // Scale corner labels
        GUI.Label(new Rect(scope.x + 4f, scope.y + 2f, 44f, 13f), _topScaleLabel, _microStyle!);
        GUI.Label(new Rect(scope.xMax - 36f, originY - 12f, 34f, 13f), _sideScaleLabel, _microStyle!);

        // Draw Current trace (amber) first, then Hovered trace (cyan) cleanly on top
        DrawSprayTrace(cur, in mapper, ColAmberLine, ColAmber, isOverlay: false);
        if (cmp != null)
        {
            DrawSprayTrace(cmp, in mapper, ColCyanLine, ColCyan, isOverlay: true);
        }

        // Origin crosshair dot
        DrawRect(new Rect(originX - 2f, originY - 2f, 4f, 4f), Color.white);
    }

    private static void DrawSprayTrace(
        WeaponUiPreviewResult preview,
        in ScopeMapper mapper,
        Color lineCol,
        Color dotCol,
        bool isOverlay)
    {
        PreviewPoint[] trace = preview.TracePoints;
        if (trace != null && trace.Length >= 2)
        {
            float thickness = isOverlay ? 1.7f : 1.5f;
            Vector2 prev = mapper.Map(trace[0].YawDeg, trace[0].PitchDeg);
            for (int i = 1; i < trace.Length; i++)
            {
                Vector2 cur = mapper.Map(trace[i].YawDeg, trace[i].PitchDeg);
                DrawLine(prev, cur, thickness, lineCol);
                prev = cur;
            }
        }

        PreviewPoint[] shots = preview.ShotPoints;
        if (shots != null && shots.Length > 0)
        {
            float sz = isOverlay ? 4.5f : 4f;
            float half = sz * 0.5f;
            for (int i = 0; i < shots.Length; i++)
            {
                Vector2 pt = mapper.Map(shots[i].YawDeg, shots[i].PitchDeg);
                DrawRect(new Rect(pt.x - half, pt.y - half, sz, sz), dotCol);
            }
        }

        // End marker ring
        Vector2 endPt = mapper.Map(preview.EndYawDeg, preview.EndPitchDeg);
        DrawBorder(new Rect(endPt.x - 3.5f, endPt.y - 3.5f, 7f, 7f), dotCol);
    }

    private static float DrawLegendChip(float x, float y, Color col, string text)
    {
        DrawRect(new Rect(x, y + 3f, 7f, 7f), col);
        float tw = text.Length * 5.8f + 4f;
        GUI.Label(new Rect(x + 9f, y, tw, 13f), text, _microStyle!);
        return x + 9f + tw;
    }

    private static float PickScale(float needed, float[] steps)
    {
        for (int i = 0; i < steps.Length; i++)
        {
            if (needed <= steps[i])
                return steps[i];
        }
        return steps[steps.Length - 1];
    }

    private static string Trunc(string? s, int max)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s!.Length <= max ? s : s.Substring(0, max - 2) + "..";
    }

    private static void DrawLine(Vector2 a, Vector2 b, float thickness, Color col)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.35f)
            return;

        float angleDeg = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        Matrix4x4 saved = GUI.matrix;
        GUI.matrix = saved * Matrix4x4.TRS(new Vector3(a.x, a.y, 0f), Quaternion.Euler(0f, 0f, angleDeg), Vector3.one);
        GUI.color = col;
        GUI.DrawTexture(new Rect(0f, -thickness * 0.5f, len, thickness), _whiteTex!);
        GUI.color = Color.white;
        GUI.matrix = saved;
    }

    private static void DrawRect(Rect r, Color col)
    {
        GUI.color = col;
        GUI.DrawTexture(r, _whiteTex!);
        GUI.color = Color.white;
    }

    private static void DrawBorder(Rect r, Color col)
    {
        GUI.color = col;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), _whiteTex!);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), _whiteTex!);
        GUI.DrawTexture(new Rect(r.x, r.y, 1f, r.height), _whiteTex!);
        GUI.DrawTexture(new Rect(r.xMax - 1f, r.y, 1f, r.height), _whiteTex!);
        GUI.color = Color.white;
    }

    private static void EnsureStyles()
    {
        if (_whiteTex != null && _titleStyle != null)
            return;

        if (_whiteTex == null)
        {
            _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
        }

        _titleStyle = MakeStyle(11, FontStyle.Bold, new Color(0.96f, 0.74f, 0.30f, 1f));
        _pillStyle = MakeStyle(9, FontStyle.Bold, Color.white);
        _pillStyle.alignment = TextAnchor.MiddleCenter;
        _subStyle = MakeStyle(10, FontStyle.Bold, new Color(0.92f, 0.95f, 0.98f, 1f));
        _subCyanStyle = MakeStyle(10, FontStyle.Bold, ColCyan);
        _mutedStyle = MakeStyle(10, FontStyle.Normal, ColMuted);
        _statStyle = MakeStyle(10, FontStyle.Normal, new Color(0.92f, 0.95f, 0.98f, 1f));
        _statGoodStyle = MakeStyle(10, FontStyle.Bold, ColGood);
        _statBadStyle = MakeStyle(10, FontStyle.Bold, ColBad);
        _microStyle = MakeStyle(9, FontStyle.Normal, ColMuted);
    }

    private static GUIStyle MakeStyle(int fontSize, FontStyle style, Color color)
    {
        var s = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            fontStyle = style,
            wordWrap = false,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0),
        };
        s.normal.textColor = color;
        return s;
    }
}

/// <summary>
/// Dedicated MonoBehaviour owning OnGUI() for the Modding 2D Spray Preview so Unity skips
/// native->managed OnGUI dispatch completely outside Weapon Modding & Edit Preset screens.
/// </summary>
internal sealed class ModdingSprayPreviewBehaviour : MonoBehaviour
{
    private void OnGUI()
    {
        ModdingSprayPreviewOverlay.Draw();
    }
}
