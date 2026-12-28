using System;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.UI;

/// <summary>
/// Player-friendly toggleable Physics Inspector HUD (F8) designed for testing and comparing
/// weapon builds, ammo, attachments, WeaponCustomizer placements, and live burst behavior.
/// Caches static/burst strings by monotonic version counters to avoid per-frame GC churn,
/// and adds compact raw SI / prefab diagnostics automatically when VerboseLogging is enabled.
/// </summary>
internal static class PhysicsDebugHud
{
    private static Texture2D? _whiteTex;
    private static GUIStyle? _titleStyle;
    private static GUIStyle? _pillStyle;
    private static GUIStyle? _sectionStyle;
    private static GUIStyle? _labelStyle;
    private static GUIStyle? _labelBoldStyle;
    private static GUIStyle? _mutedStyle;
    private static GUIStyle? _cyanStyle;
    private static GUIStyle? _greenStyle;
    private static GUIStyle? _warnStyle;
    private static GUIStyle? _dangerStyle;
    private static GUIStyle? _devStyle;
    private static GUIStyle? _microStyle;
    private static GUIStyle? _microBoldStyle;
    private static GUIStyle? _compactStyle;
    private static GUIStyle? _compactMutedStyle;
    private static GUIStyle? _compactGreenStyle;
    private static GUIStyle? _compactCyanStyle;
    private static GUIStyle? _compactWarnStyle;
    private static GUIStyle? _compactDangerStyle;
    private static GUIStyle? _compactPurpleStyle;

    // Cached static weapon/attachment/config rows (rebuilt ONLY when SnapshotVersion changes!)
    private static int _cachedSnapVersion = -1;
    private static bool _cachedActive;
    private static string _cachedWeaponLine = string.Empty;
    private static string _cachedAmmoLine = string.Empty;
    private static float _cachedKickNorm;
    private static string _cachedKickText = string.Empty;
    private static float _cachedFlipNorm;
    private static string _cachedFlipText = string.Empty;
    private static float _cachedStockNorm;
    private static string _cachedStockText = string.Empty;
    private static float _cachedCtrlNorm;
    private static string _cachedCtrlText = string.Empty;
    private static bool _cachedHasWc;
    private static string _cachedWcLine = string.Empty;
    private static string _cachedMuzzleLine = string.Empty;
    private static string _cachedRigLine = string.Empty;
    private static string _cachedCycleLine = string.Empty;
    private static bool _cachedCustomF12;
    private static string _cachedF12SummaryLine = "F12: All default (1.00x)";
    private static string _cachedDevSiLine = string.Empty;
    private static string _cachedDevRigPrefix = string.Empty;

    // Cached visualizer strings (refreshed at ~15 Hz alongside dynamic cache; zero per-frame allocations)
    private static string _cachedVisCompAwareTag = "CompAware: ON";
    private static bool _cachedVisCompAwareOn = true;
    private static string _cachedVisDownVal = "Idle (pull down)";
    private static string _cachedVisSideVal = "Idle (move L/R)";
    private static string _cachedVisUnwindLine = "CompAware ON (1:1 raw CS input)";
    private static int _cachedVisUnwindSeverity; // 0=muted, 1=cyan, 2=warn
    private static string _cachedVisDelayTag = "Delay 150ms";
    private static bool _cachedVisDelayReady;
    private static string _cachedVisBurstAssistVal = "0% (OFF)";
    private static string _cachedVisRecAssistVal = "0% (OFF)";
    private static string _cachedVisSplitLine = "Cam 100% / Hand 0% | Split +0.0d";
    private static string _cachedVisRcLine = "RC OFF: Yaw 1.00x | Brace 1.00x | 150ms";
    private static bool _cachedVisRcOn;
    private static string _cachedVisWpnLine = "Wpn OFF: Grip 1.00x | Rec 1.00x | +0 Ergo";
    private static bool _cachedVisWpnOn;
    private static string _cachedVisStanceModLine = "Stance: Mass 1.00x | Stiff 1.00x | Yield 1.00x";
    private static int _cachedVisStanceModTone; // 0=normal, 1=good(cyan), 2=warn, 3=danger
    private static float _cachedScopeMaxUp = -1f;
    private static float _cachedScopeMaxSide = -1f;
    private static string _cachedScopeTopLabel = "+6d";
    private static string _cachedScopeSideLabel = "+-3d";
    private static int _cachedScopeBadgeShots = -1;
    private static bool _cachedScopeBadgeLive;
    private static string _cachedScopeBadgeText = "READY";

    private static readonly float[] ScopePitchScales = { 6f, 10f, 15f, 20f, 30f, 45f };
    private static readonly float[] ScopeYawScales = { 3f, 5f, 8f, 12f, 18f, 25f };

    // Cached burst strings (rebuilt on BurstVersion or ~15 Hz while live)
    private static int _cachedBurstVersion = -1;
    private static float _lastLiveBurstFormatTime = -1f;
    private static string _cachedCurBurstLine1 = string.Empty;
    private static string _cachedCurBurstLine2 = string.Empty;
    private static bool _cachedCurBurstLive;
    private static bool _cachedHasCurBurst;
    private static string _cachedPrevBurstLine = string.Empty;
    private static bool _cachedHasPrevBurst;

    // Cached live stance/mode/mini-meter strings (rebuilt only on change / ~15 Hz)
    private static float _lastDynamicFormatTime = -1f;
    private static string _cachedStanceLine = string.Empty;
    private static int _cachedStanceSeverity; // 0=normal, 1=warn, 2=danger
    private static string _cachedModeLine = string.Empty;
    private static string _cachedClimbVal = "0.0d";
    private static string _cachedFlipVal = "0.0d";
    private static string _cachedKickVal = "0mm";
    private static string _cachedDevRigLine = string.Empty;

    private static readonly Color BgPanel = new(0.055f, 0.070f, 0.100f, 0.88f);
    private static readonly Color BgHeader = new(0.035f, 0.045f, 0.070f, 0.94f);
    private static readonly Color BorderColor = new(0.42f, 0.54f, 0.72f, 0.35f);
    private static readonly Color DividerColor = new(1f, 1f, 1f, 0.10f);
    private static readonly Color BarTrackColor = new(1f, 1f, 1f, 0.09f);

    private static readonly Color ColGreen = new(0.30f, 0.86f, 0.50f, 1f);
    private static readonly Color ColYellow = new(0.95f, 0.80f, 0.28f, 1f);
    private static readonly Color ColOrange = new(0.96f, 0.56f, 0.24f, 1f);
    private static readonly Color ColRed = new(0.95f, 0.38f, 0.38f, 1f);
    private static readonly Color ColCyan = new(0.32f, 0.80f, 0.98f, 1f);
    private static readonly Color ColPurple = new(0.76f, 0.50f, 0.98f, 1f);
    private static readonly Color ColMuted = new(0.62f, 0.70f, 0.78f, 1f);
    private static readonly Color ColScopeBg = new(0.024f, 0.033f, 0.052f, 0.96f);
    private static readonly Color ColScopeGrid = new(0.45f, 0.58f, 0.78f, 0.14f);
    private static readonly Color ColScopeAxis = new(0.65f, 0.78f, 0.95f, 0.34f);

    public static void Dispose()
    {
        if (_whiteTex != null)
        {
            UnityEngine.Object.Destroy(_whiteTex);
            _whiteTex = null;
        }
        _titleStyle = null;
        _devStyle = null;
        _microStyle = null;
        _compactStyle = null;
        _cachedSnapVersion = -1;
        _cachedBurstVersion = -1;
        _cachedScopeMaxUp = -1f;
        _cachedScopeMaxSide = -1f;
        _cachedScopeBadgeShots = -1;
    }

    public static void Draw()
    {
        if (!RecoilSettings.ShowDebugHud.Value)
            return;

        // Read-only overlay: skip Layout/Mouse/Key IMGUI passes
        if (Event.current == null || Event.current.type != EventType.Repaint)
            return;

        EnsureStyles();

        float uiScale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 2.0f);
        float virtW = Screen.width / uiScale;
        float virtH = Screen.height / uiScale;

        bool active = RecoilController.IsActive;
        bool showVis = active && RecoilSettings.ShowRecoilVisualizer.Value;
        bool showDev = active && RecoilSettings.VerboseLogging.Value;

        if (active)
        {
            RefreshStaticCacheIfNeeded();
            RefreshBurstCacheIfNeeded();
            RefreshDynamicCacheIfNeeded(showVis, showDev);
        }

        const float boxW = 540f;
        float boxH = active
            ? ComputeActiveHeight(_cachedHasWc, _cachedHasCurBurst, _cachedHasPrevBurst, showVis, showDev)
            : 78f;

        float x = Mathf.Clamp(RecoilSettings.DebugHudX.Value / uiScale, 6f, Math.Max(6f, virtW - boxW - 6f));
        float y = Mathf.Clamp(RecoilSettings.DebugHudY.Value / uiScale, 6f, Math.Max(6f, virtH - boxH - 6f));

        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
        try
        {
            DrawCard(x, y, boxW, boxH, active, showVis, showDev);
        }
        finally
        {
            GUI.matrix = prevMatrix;
            GUI.color = Color.white;
        }
    }

    private static float ComputeActiveHeight(bool hasWc, bool hasBurst, bool hasPrevBurst, bool showVis, bool showDev)
    {
        float h = 34f;                      // Header + top gap (cy starts at y + 34)
        h += 18f + 17f;                     // Identity (Weapon + Ammo)
        h += 24f + 4f * 20f;                // BUILD PHYSICS (8+16 header + 4 bars)
        if (hasWc) h += 17f;                // WeaponCustomizer highlight line
        h += 24f + 3f * 17f;                // ATTACHMENTS (8+16 header + 3 lines)
        h += 24f;                           // SHOOTING TELEMETRY header
        h += hasBurst ? (17f + 17f) : 17f;  // Last/Live burst readout (or prompt)
        if (hasPrevBurst) h += 16f;         // Previous burst A/B comparison line
        h += 21f;                           // Live bounce mini-bars
        if (showVis) h += 24f + 220f;       // RECOIL & COMPENSATION VISUALIZER (2D scope + mouse/assist/skill panel)
        h += 9f + 17f + 17f;                // Footer (divider + Stance + Mode)
        if (showDev) h += 8f + 2f * 15f;    // Optional VerboseLogging SI telemetry
        h += 10f;                           // Bottom padding
        return h;
    }

    private static void RefreshStaticCacheIfNeeded()
    {
        int ver = RecoilController.SnapshotVersion;
        if (ver == _cachedSnapVersion && _cachedActive)
            return;

        _cachedSnapVersion = ver;
        _cachedActive = true;

        RecoilSimulator sim = RecoilController.Sim;
        WeaponPhysicsSnapshot s = sim.Snapshot;
        var d = RecoilController.LastDiag;

        string actionName = FormatAction(sim.Archetype.Action);
        string estTag = sim.Archetype.IsFallbackArchetype ? " (Auto-Est.)" : "";
        _cachedWeaponLine = $"{Trunc(sim.Archetype.Name, 22)}{estTag} | {actionName} | {s.WeaponMassKg:F2} kg | Ergo {sim.Mods.TotalErgonomics:F0}";

        double ejectaG = sim.Ammo.ComputeTotalEjectaKg() * 1000.0;
        string pelletTag = sim.Ammo.ProjectileCount > 1 ? $" ({sim.Ammo.ProjectileCount}p)" : "";
        _cachedAmmoLine = $"Ammo: {Trunc(sim.Ammo.Name, 24)} | {ejectaG:F1}g{pelletTag} @ {s.ActualVelocityMps:F0} m/s | Gas {s.GasFraction * 100:F0}% of kick";

        // Bar 1: Kick Energy
        _cachedKickNorm = Mathf.Clamp01((float)(s.FreeRecoilEnergyJ / 22.0));
        string kickRating = s.FreeRecoilEnergyJ switch
        {
            < 2.5 => "Very Light",
            < 6.0 => "Light",
            < 11.5 => "Moderate",
            < 18.0 => "Heavy",
            _ => "Brutal",
        };
        _cachedKickText = $"{s.FreeRecoilEnergyJ:F1} J ({kickRating})";

        // Bar 2: Physically faithful single-shot Muzzle Flip tendency (conserved external angular impulse / total inertia)
        bool unstockedPistol = sim.Archetype.IsPistol && s.ActiveStockType == StockType.FoldedOrNone;
        double pistolArmI = SafeMath.FiniteClamp(sim.Multipliers.PistolForearmInertia, 0.012, 0.140, 0.028);
        double armPitchI = unstockedPistol ? pistolArmI : (0.04 + 0.14 * s.StockCoupling);
        double vertScale = SafeMath.FiniteClamp(sim.Multipliers.VerticalClimbScale, 0.05, 3.0, 1.0);
        double flipRate = Math.Max(0.0,
            (s.TotalImpulseNs * s.BoreOffsetM - s.CompTorqueNms) * vertScale
            / Math.Max(0.025, s.PitchInertia + armPitchI));
        double flipScaleRef = unstockedPistol ? 3.2 : 0.85;
        _cachedFlipNorm = Mathf.Clamp01((float)(flipRate / flipScaleRef));
        string flipRating = _cachedFlipNorm switch
        {
            < 0.22f => "Very Flat",
            < 0.42f => "Low",
            < 0.65f => "Moderate",
            < 0.85f => "Snappy",
            _ => "High Flip",
        };
        _cachedFlipText = $"{flipRating} (bore {s.BoreOffsetM * 1000:F0}mm, stability {s.PitchInertia:F2})";

        // Bar 3: Shoulder Lock
        _cachedStockNorm = Mathf.Clamp01((float)s.StockCoupling);
        _cachedStockText = $"{s.StockCoupling * 100:F0}% ({FormatStockType(s.ActiveStockType, d.StockLabel)})";

        // Bar 4: Hand Control
        double avgHandLev = 0.5 * (s.HandLeverage + s.HandLeverageYaw);
        double controlCombined = avgHandLev * s.ErgoFactor;
        _cachedCtrlNorm = Mathf.Clamp01((float)((controlCombined - 0.72) / 0.72));
        double ergoPct = (s.ErgoFactor - 1.0) * 100.0;
        if (Math.Abs(ergoPct) < 0.5) ergoPct = 0.0;
        string gripTag = s.ActiveForegripStyle switch
        {
            ForegripStyle.Canted45 => "45d ",
            ForegripStyle.Enclosed => "Encl ",
            ForegripStyle.Angled => "Ang ",
            ForegripStyle.Hybrid => "Hyb ",
            ForegripStyle.Vertical => "Vert ",
            _ => "",
        };
        if (s.ActiveForegripPose.IsMeasured3D && !string.IsNullOrEmpty(gripTag))
            gripTag = gripTag.TrimEnd() + "* ";
        _cachedCtrlText = unstockedPistol
            ? $"{controlCombined:F2}x (handgun hold, ergo {ergoPct:+0;-0;0}%)"
            : $"{s.HandLeverage:F2}V/{s.HandLeverageYaw:F2}H ({gripTag}{s.EffectiveHandguardReachM * 100:F0}cm, ergo {ergoPct:+0;-0;0}%)";

        // Optional WeaponCustomizer line
        _cachedHasWc = d.UsedWeaponCustomizerStock || d.UsedWeaponCustomizerGrip;
        if (_cachedHasWc)
        {
            string wcParts = string.Empty;
            if (d.UsedWeaponCustomizerGrip)
                wcParts = $"Grip moved (reach {s.EffectiveHandguardReachM * 100:F0}cm)";
            if (d.UsedWeaponCustomizerStock)
            {
                string stPart = $"Stock {CleanZero(s.AppliedStockAxialDeltaM * 100, 0.05):+0.0;-0.0;0.0}cm, comb {CleanZero(s.AppliedStockVerticalDeltaM * 1000, 0.05):+0.0;-0.0;0.0}mm";
                wcParts = string.IsNullOrEmpty(wcParts) ? stPart : $"{wcParts} | {stPart}";
            }
            _cachedWcLine = $"* WeaponCustomizer: {wcParts}";
        }
        else
        {
            _cachedWcLine = string.Empty;
        }

        // Attachment plain-English breakdown
        _cachedMuzzleLine = BuildMuzzleSummary(s, d);
        _cachedRigLine = BuildStockGripSummary(s, d);
        _cachedCycleLine = BuildCycleSummary(sim.Archetype, s, d);

        _cachedCustomF12 = HasCustomF12Settings(sim.Multipliers, sim.Operator);
        _cachedF12SummaryLine = BuildF12SummaryLine(sim.Multipliers, sim.Operator, _cachedCustomF12);

        var ax = RecoilController.Axes;
        string guardNote = !string.IsNullOrEmpty(s.AmmoSanitizerTag) ? $" [{s.AmmoSanitizerTag}]" : "";
        double holdSec = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(
            in s, sim.Mods.TotalErgonomics, sim.Archetype.IsPistol, RecoilSettings.AdsStaminaHoldScale.Value);
        HandlingEvaluation he = RecoilController.LastHandlingEval;
        string comSrc = s.UsedMeasured3DMass ? "3D" : "Slot";
        _cachedDevSiLine = $"DEV SI: p={s.TotalImpulseNs:F2}N*s{guardNote} | I=({s.PitchInertia:F2},{s.RollInertia:F3}) | CoM[{comSrc}] Y{s.ComYMeters * 100:+0.0;-0.0;0} X{s.ComXMeters * 100:+0.0;-0.0;0}cm | TopH {s.TopHeavyLoad * 100:F0}%";
        _cachedDevRigPrefix = $"DEV RIG: {Trunc(d.GeometrySource, 16)} | ADS {he.AdsSpeedMult:F2}x Roll {he.SwayRollMult:F2}x | Hold {holdSec:F0}s | {AxisName(ax.PosKickAxis, ax.PosKickSign)}/{AxisName(ax.RotPitchAxis, ax.RotPitchSign)}/{AxisName(ax.RotYawAxis, ax.RotYawSign)}";
        _lastDynamicFormatTime = -1f; // Force immediate dynamic line refresh
    }

    private static void RefreshBurstCacheIfNeeded()
    {
        var cur = RecoilController.CurrentOrLastBurst;
        int bVer = RecoilController.BurstVersion;
        float now = Time.unscaledTime;

        if (!cur.IsLive && bVer == _cachedBurstVersion)
            return;
        if (cur.IsLive && bVer == _cachedBurstVersion && (now - _lastLiveBurstFormatTime) < 0.06f)
            return;

        _cachedBurstVersion = bVer;
        _lastLiveBurstFormatTime = now;

        string activeGun = RecoilController.ActiveWeaponName;
        _cachedHasCurBurst = cur.Shots > 0;
        _cachedCurBurstLive = cur.IsLive;
        if (_cachedHasCurBurst)
        {
            string tag = cur.IsLive ? "LIVE" : "LAST";
            bool sameGun = cur.IsLive || string.Equals(cur.WeaponName, activeGun, StringComparison.Ordinal);
            string who = sameGun
                ? $"{cur.Shots} rd, {FormatStanceShort(cur.Stance)} {(cur.Ads ? "ADS" : "Hip")}"
                : $"{Trunc(cur.WeaponName, 14)}, {cur.Shots} rd";
            _cachedCurBurstLine1 = $"{tag} ({who}): Climb {CleanZero(cur.TotalClimbDeg, 0.05):+0.0;-0.0;0.0}d | Flip {CleanZero(cur.PeakFlipDeg, 0.05):+0.0;-0.0;0.0}d | Side +-{cur.PeakYawDeg:0.0}d";
            _cachedCurBurstLine2 = $"Kickback {cur.PeakKickBackMm:F0} mm | Head Punch {CleanZero(cur.PeakPunchDeg, 0.05):+0.0;-0.0;0.0}d | Side Drift {CleanZero(cur.TotalYawDriftDeg, 0.05):+0.0;-0.0;0.0}d";
        }

        var prev = RecoilController.PreviousBurst;
        _cachedHasPrevBurst = prev.Shots > 0;
        if (_cachedHasPrevBurst)
        {
            bool samePrev = string.Equals(prev.WeaponName, activeGun, StringComparison.Ordinal);
            string prevWho = samePrev
                ? $"{prev.Shots} rd, {FormatStanceShort(prev.Stance)} {(prev.Ads ? "ADS" : "Hip")}"
                : $"{Trunc(prev.WeaponName, 14)}, {prev.Shots} rd";
            _cachedPrevBurstLine = $"Prev ({prevWho}): Climb {CleanZero(prev.TotalClimbDeg, 0.05):+0.0;-0.0;0.0}d | Flip {CleanZero(prev.PeakFlipDeg, 0.05):+0.0;-0.0;0.0}d | Side +-{prev.PeakYawDeg:0.0}d | Kick {prev.PeakKickBackMm:F0}mm";
        }
    }

    private static void RefreshDynamicCacheIfNeeded(bool showVis, bool showDev)
    {
        float now = Time.unscaledTime;
        if ((now - _lastDynamicFormatTime) < 0.06f && _lastDynamicFormatTime >= 0f)
            return;
        _lastDynamicFormatTime = now;

        RecoilSimulator sim = RecoilController.Sim;
        var op = sim.Operator;
        SimOutput o = RecoilController.LastOutput;

        string flags = string.Empty;
        bool hasPenalty = op.Moving || op.IsAirborne || op.IsBlindfiring || op.ArmInjured || op.Stamina < 0.35;
        if (op.IsAirborne) flags += " | AIRBORNE";
        else if (op.Moving)
        {
            string dirTag = Math.Abs(op.MoveForwardFactor) >= Math.Abs(op.MoveStrafeFactor)
                ? (op.MoveForwardFactor >= 0.0 ? "FWD" : "BACK")
                : (op.MoveStrafeFactor >= 0.0 ? "STR-R" : "STR-L");
            flags += $" | {dirTag} {op.MoveSpeedFactor * 100:F0}%";
        }
        if (op.IsBlindfiring) flags += " | BLINDFIRE";
        if (op.ArmInjured) flags += " | INJURED";
        if (op.Stamina < 0.35) flags += " | LOW STAM";
        double thrustN = RecoilController.LastRecoilThrustN;
        if (thrustN > 12.0 && op.MoveForwardFactor > 0.05 && RecoilSettings.EnableRecoilWalkDrag.Value)
            flags += $" | DRAG {thrustN:F0}N";

        _cachedStanceSeverity = op.ArmInjured ? 2 : (hasPenalty ? 1 : 0);
        _cachedStanceLine = $"Stance: {FormatStance(op.Stance)} | {(op.Ads ? "ADS" : "Point-Fire")} | Stamina {op.Stamina * 100:F0}%{flags}";

        string skillsText = (!op.EnableRecoilControl && !op.EnableWeaponSkill)
            ? "Skills: OFF"
            : $"Skills: RC {(op.EnableRecoilControl ? $"Lv{op.RecoilControlLevel}" : "OFF")} / Wpn {(op.EnableWeaponSkill ? $"Lv{op.WeaponSkillLevel}" : "OFF")}";
        string multTag = _cachedCustomF12 ? " | [Custom F12]" : "";
        _cachedModeLine = $"Mode: {FormatPreset(RecoilSettings.AssistMode.Value)} | {skillsText}{multTag}";

        _cachedClimbVal = $"{CleanZero(o.TorsoPitchDeg, 0.05):+0.0;-0.0;0.0}d";
        _cachedFlipVal = $"{CleanZero(o.HandPitchDeg, 0.05):+0.0;-0.0;0.0}d";
        _cachedKickVal = $"{Math.Max(0.0, o.HandPosZMeters * 1000.0):F0}mm";

        if (showVis)
        {
            RefreshVisualizerStrings(sim, op, o);
        }

        if (showDev)
        {
            _cachedDevRigLine = $"{_cachedDevRigPrefix} | FOV={RecoilController.LastRibcageScale:F2}";
        }
    }

    private static void RefreshVisualizerStrings(RecoilSimulator sim, PhysicsOperatorState op, in SimOutput o)
    {
        var vis = RecoilController.GetVisualizerTelemetry();
        var assists = sim.Assists;

        _cachedVisCompAwareOn = assists.CompensationAware;
        _cachedVisCompAwareTag = assists.CompensationAware ? "CompAware: ON" : "CompAware: OFF";

        // Mouse pull-down readout
        if (vis.HasTrace)
        {
            float rawP = Math.Max(0f, vis.RawClimbPitchDeg);
            float pulled = vis.MouseDownTotalDeg;
            if (rawP > 0.15f)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt((pulled / rawP) * 100f), -99, 199);
                _cachedVisDownVal = $"{CleanZero(-pulled, 0.05):+0.0;-0.0;0.0}d / +{rawP:0.0}d ({pct}%)";
            }
            else
            {
                _cachedVisDownVal = $"Pull {CleanZero(-pulled, 0.05):+0.0;-0.0;0.0}d (net {CleanZero(vis.NetMuzzlePitchDeg, 0.05):+0.0;-0.0;0.0}d)";
            }

            _cachedVisSideVal = $"L {vis.MouseLeftStrokeDeg:0.0}d R {vis.MouseRightStrokeDeg:0.0}d ({CleanZero(vis.MouseSideNetRightDeg, 0.05):+0.0;-0.0;0.0}d)";
        }
        else
        {
            _cachedVisDownVal = Math.Abs(vis.MouseDownRateDegPerS) > 1.5f
                ? $"Live {(vis.MouseDownRateDegPerS >= 0f ? "DOWN" : "UP")} {Math.Abs(vis.MouseDownRateDegPerS):F0}d/s"
                : "Idle (pull mouse down)";
            _cachedVisSideVal = Math.Abs(vis.MouseRightRateDegPerS) > 1.5f
                ? $"Live {(vis.MouseRightRateDegPerS >= 0f ? "RIGHT" : "LEFT")} {Math.Abs(vis.MouseRightRateDegPerS):F0}d/s"
                : "Idle (stroke L / R)";
        }

        // CompAware unwind / assist buffer readout
        bool anyAssistOrSplit = assists.AutoRecovery > 0.001 || assists.InBurstAutoComp > 0.001 || assists.CameraClimbScale < 0.999;
        if (!assists.CompensationAware)
        {
            _cachedVisUnwindSeverity = anyAssistOrSplit ? 2 : 0;
            _cachedVisUnwindLine = anyAssistOrSplit
                ? $"CompAware OFF: Buf P {CleanZero(vis.UncompRemainPitchDeg, 0.05):+0.0;-0.0;0.0}d NOT unwound"
                : "CompAware OFF (no assists active)";
        }
        else if (vis.CompAwareUnwoundPitchDeg > 0.05f || vis.CompAwareUnwoundYawDeg > 0.05f || Math.Abs(vis.UncompRemainPitchDeg) > 0.05f)
        {
            _cachedVisUnwindSeverity = 1;
            _cachedVisUnwindLine = $"Unwound P {vis.CompAwareUnwoundPitchDeg:0.0}d Y {vis.CompAwareUnwoundYawDeg:0.0}d | Buf {CleanZero(vis.UncompRemainPitchDeg, 0.05):+0.0;-0.0;0.0}d";
        }
        else
        {
            _cachedVisUnwindSeverity = 0;
            _cachedVisUnwindLine = anyAssistOrSplit
                ? "CompAware ON: pulls cancel assist buf"
                : "CompAware ON (1:1 raw CS passthrough)";
        }

        // Skills, reaction delay & assists
        sim.GetSkillFactors(out double yawDisc, out double delayS, out double torsoBrace, out double gripLock, out double ergoBonus, out double sightRec);
        sim.GetStanceFactors(out double mM, out double kM, out _, out double yM);

        _cachedVisDelayReady = vis.ActiveReactionGain > 0.05f;
        _cachedVisDelayTag = _cachedVisDelayReady
            ? $"React {vis.ActiveReactionGain * 100f:F0}%"
            : $"Delay {delayS * 1000.0:F0}ms";

        _cachedVisBurstAssistVal = assists.InBurstAutoComp > 0.001
            ? $"{assists.InBurstAutoComp * 100.0:F0}% | pulled -{Math.Max(0f, vis.AssistAutoCompPitchDeg):0.0}d"
            : "0% (OFF)";
        _cachedVisRecAssistVal = assists.AutoRecovery > 0.001
            ? $"{assists.AutoRecovery * 100.0:F0}% | pulled -{Math.Max(0f, vis.AssistAutoRecPitchDeg):0.0}d"
            : "0% (OFF)";

        double camPct = SafeMath.Clamp(assists.CameraClimbScale, 0.0, 1.0) * 100.0;
        double handPct = 100.0 - camPct;
        _cachedVisSplitLine = $"Cam {camPct:F0}% / Hand {handPct:F0}% | Live Split P {CleanZero(o.HandPitchDeg, 0.05):+0.0;-0.0;0.0}d Y {CleanZero(o.HandYawDeg, 0.05):+0.0;-0.0;0.0}d";

        _cachedVisRcOn = op.EnableRecoilControl;
        _cachedVisRcLine = op.EnableRecoilControl
            ? $"RC Lv{op.RecoilControlLevel}: Yaw {yawDisc:F2}x | Brace {torsoBrace:F2}x | {delayS * 1000.0:F0}ms"
            : $"RC OFF: Yaw 1.00x | Brace 1.00x | {delayS * 1000.0:F0}ms";

        _cachedVisWpnOn = op.EnableWeaponSkill;
        _cachedVisWpnLine = op.EnableWeaponSkill
            ? $"Wpn Lv{op.WeaponSkillLevel}: Grip {gripLock:F2}x | Rec {sightRec:F2}x | +{ergoBonus:0.0} Ergo"
            : "Wpn OFF: Grip 1.00x | Rec 1.00x | +0 Ergo";

        _cachedVisStanceModLine = $"Posture: Mass {mM:F2}x | Stiff {kM:F2}x | Yield {yM:F2}x";
        if (op.ArmInjured)
            _cachedVisStanceModTone = 3;
        else if (yM > 1.08)
            _cachedVisStanceModTone = 2;
        else if (yM < 0.85)
            _cachedVisStanceModTone = 1;
        else
            _cachedVisStanceModTone = 0;

        // Scope scale & badge strings (only reallocated when discrete scale tier or shot count changes)
        float maxUp = SnapScale(Math.Max(6f, vis.PeakPitchDeg * 1.15f), ScopePitchScales);
        float maxSide = SnapScale(Math.Max(3f, vis.PeakYawDeg * 1.25f), ScopeYawScales);
        if (Math.Abs(maxUp - _cachedScopeMaxUp) > 0.01f)
        {
            _cachedScopeMaxUp = maxUp;
            _cachedScopeTopLabel = $"+{maxUp:0}d";
        }
        if (Math.Abs(maxSide - _cachedScopeMaxSide) > 0.01f)
        {
            _cachedScopeMaxSide = maxSide;
            _cachedScopeSideLabel = $"+-{maxSide:0}d";
        }
        if (vis.TraceShots != _cachedScopeBadgeShots || vis.IsLiveBurst != _cachedScopeBadgeLive)
        {
            _cachedScopeBadgeShots = vis.TraceShots;
            _cachedScopeBadgeLive = vis.IsLiveBurst;
            _cachedScopeBadgeText = !vis.HasTrace
                ? "READY"
                : (vis.IsLiveBurst ? $"LIVE {vis.TraceShots}rd" : $"LAST {vis.TraceShots}rd");
        }
    }

    private static void DrawCard(float x, float y, float w, float h, bool active, bool showVis, bool showDev)
    {
        DrawRect(new Rect(x, y, w, h), BgPanel);
        DrawBorder(new Rect(x, y, w, h), BorderColor);
        DrawRect(new Rect(x + 1f, y + 1f, w - 2f, 26f), BgHeader);

        float pad = 11f;
        float lx = x + pad;
        float cw = w - pad * 2f;

        string statusText;
        Color statusCol;
        if (!RecoilSettings.Enabled.Value)
        {
            statusText = "DISABLED (Vanilla)";
            statusCol = ColYellow;
        }
        else if (RecoilController.IsLatchedOff)
        {
            statusText = "SAFETY FALLBACK";
            statusCol = ColRed;
        }
        else if (RecoilController.IsBypassed)
        {
            statusText = $"STANDBY ({Trunc(RecoilController.BypassReason, 13)})";
            statusCol = ColMuted;
        }
        else
        {
            statusText = "ACTIVE";
            statusCol = ColGreen;
        }

        float pillW = Math.Min(176f, Math.Max(64f, statusText.Length * 7.1f + 16f));
        GUI.Label(new Rect(lx, y + 5f, cw - pillW - 8f, 18f), "PHYSICALLY ACCURATE RECOIL", _titleStyle!);

        Rect pillRect = new Rect(x + w - pad - pillW, y + 5f, pillW, 18f);
        DrawRect(pillRect, new Color(statusCol.r, statusCol.g, statusCol.b, 0.18f));
        DrawBorder(pillRect, new Color(statusCol.r, statusCol.g, statusCol.b, 0.55f));
        GUI.color = statusCol;
        GUI.Label(pillRect, statusText, _pillStyle!);
        GUI.color = Color.white;

        float cy = y + 34f;

        if (!active)
        {
            GUI.Label(new Rect(lx, cy, cw, 17f),
                $"Preset: {FormatPreset(RecoilSettings.AssistMode.Value)} | WeaponCustomizer: {(WeaponCustomizerBridge.IsAvailable ? "Connected" : "Not Installed")}",
                _labelStyle!);
            cy += 18f;
            GUI.Label(new Rect(lx, cy, cw, 17f),
                $"Equip a firearm to inspect live physics. Toggle HUD: [{RecoilSettings.DebugHudHotkey.Value}] | Config: [F12]",
                _mutedStyle!);
            return;
        }

        SimOutput o = RecoilController.LastOutput;

        // 1. WEAPON & AMMO IDENTITY
        GUI.Label(new Rect(lx, cy, cw, 18f), _cachedWeaponLine, _labelBoldStyle!);
        cy += 18f;
        GUI.Label(new Rect(lx, cy, cw, 17f), _cachedAmmoLine, _mutedStyle!);
        cy += 17f;

        // 2. BUILD PHYSICS (4 COLOR-CODED VISUAL BARS)
        cy = DrawSectionHeader(lx, cy, cw, "BUILD PHYSICS");

        DrawMeterRow(lx, cy, cw, "Kick Energy", _cachedKickNorm, HeatColor(_cachedKickNorm), _cachedKickText);
        cy += 20f;
        DrawMeterRow(lx, cy, cw, "Muzzle Flip", _cachedFlipNorm, HeatColor(_cachedFlipNorm), _cachedFlipText);
        cy += 20f;
        DrawMeterRow(lx, cy, cw, "Shoulder Lock", _cachedStockNorm, GoodHighColor(_cachedStockNorm), _cachedStockText);
        cy += 20f;
        DrawMeterRow(lx, cy, cw, "Hand Control", _cachedCtrlNorm, GoodHighColor(_cachedCtrlNorm), _cachedCtrlText);
        cy += 20f;

        if (_cachedHasWc)
        {
            GUI.Label(new Rect(lx + 4f, cy, cw - 4f, 17f), _cachedWcLine, _cyanStyle!);
            cy += 17f;
        }

        // 3. ATTACHMENTS (PLAIN ENGLISH)
        cy = DrawSectionHeader(lx, cy, cw, "WHAT YOUR ATTACHMENTS ARE DOING");

        GUI.Label(new Rect(lx, cy, cw, 17f), _cachedMuzzleLine, _labelStyle!);
        cy += 17f;
        GUI.Label(new Rect(lx, cy, cw, 17f), _cachedRigLine, _labelStyle!);
        cy += 17f;
        GUI.Label(new Rect(lx, cy, cw, 17f), _cachedCycleLine, _labelStyle!);
        cy += 17f;

        // 4. SHOOTING TELEMETRY (PERSISTENT LAST BURST + A/B COMPARISON + LIVE MINI-BARS)
        cy = DrawSectionHeader(lx, cy, cw, "SHOOTING TELEMETRY");

        if (_cachedHasCurBurst)
        {
            GUI.Label(new Rect(lx, cy, cw, 17f), _cachedCurBurstLine1, _cachedCurBurstLive ? _greenStyle! : _labelBoldStyle!);
            cy += 17f;
            GUI.Label(new Rect(lx, cy, cw, 17f), _cachedCurBurstLine2, _labelStyle!);
            cy += 17f;
        }
        else
        {
            GUI.Label(new Rect(lx, cy, cw, 17f),
                "Fire a shot or burst to measure climb, muzzle flip, side bounce, and kickback.",
                _mutedStyle!);
            cy += 17f;
        }

        if (_cachedHasPrevBurst)
        {
            GUI.Label(new Rect(lx, cy, cw, 16f), _cachedPrevBurstLine, _mutedStyle!);
            cy += 16f;
        }

        float thirdW = (cw - 16f) / 3f;
        DrawMiniMeter(lx, cy + 2f, thirdW, "Climb", Mathf.Clamp01((float)(Math.Abs(o.TorsoPitchDeg) / 12.0)), ColCyan, _cachedClimbVal);
        DrawMiniMeter(lx + thirdW + 8f, cy + 2f, thirdW, "Flip", Mathf.Clamp01((float)(Math.Abs(o.HandPitchDeg) / 6.0)), ColOrange, _cachedFlipVal);
        DrawMiniMeter(lx + (thirdW + 8f) * 2f, cy + 2f, thirdW, "Kick", Mathf.Clamp01((float)(Math.Max(0.0, o.HandPosZMeters * 1000.0) / 55.0)), ColYellow, _cachedKickVal);
        cy += 21f;

        // 4b. LIVE RECOIL & COMPENSATION VISUALIZER (2D XY Scope + Mouse Strokes + Assists + Skills/F12)
        if (showVis)
        {
            cy = DrawSectionHeader(lx, cy, cw, "RECOIL & COMPENSATION VISUALIZER");
            DrawRecoilVisualizer(lx, cy, cw);
            cy += 220f;
        }

        // 5. OPERATOR STATUS & CONTROL MODE FOOTER
        DrawRect(new Rect(lx, cy + 3f, cw, 1f), DividerColor);
        cy += 9f;

        GUIStyle stanceStyle = _cachedStanceSeverity == 2 ? _dangerStyle! : (_cachedStanceSeverity == 1 ? _warnStyle! : _labelStyle!);
        GUI.Label(new Rect(lx, cy, cw, 17f), _cachedStanceLine, stanceStyle);
        cy += 17f;

        GUI.Label(new Rect(lx, cy, cw, 17f), _cachedModeLine, _cachedCustomF12 ? _warnStyle! : _mutedStyle!);
        cy += 17f;

        // 6. OPTIONAL DEV TELEMETRY (only shown when VerboseLogging = ON in F12)
        if (showDev)
        {
            DrawRect(new Rect(lx, cy + 3f, cw, 1f), DividerColor);
            cy += 8f;
            GUI.Label(new Rect(lx, cy, cw, 15f), _cachedDevSiLine, _devStyle!);
            cy += 15f;
            GUI.Label(new Rect(lx, cy, cw, 15f), _cachedDevRigLine, _devStyle!);
        }
    }

    private static string BuildMuzzleSummary(in WeaponPhysicsSnapshot s, in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        string name = Trunc(d.MuzzleItemName, 22);
        if (s.ActiveMuzzleType == MuzzleType.Bare)
            return "Muzzle: Bare muzzle (no gas redirection)";

        if (s.ActiveMuzzleType == MuzzleType.FlashHider)
            return $"Muzzle: {name} (flash hider - minimal recoil cut)";

        if (s.ActiveMuzzleType == MuzzleType.BlastDiffuser)
        {
            string wtNote = d.MuzzleWeightGrams >= 120 ? $", +{d.MuzzleWeightGrams}g tip" : "";
            return $"Muzzle: {name} (Blast Diffuser: -{s.BrakeReductionPct:F0}% kick, softer blast{wtNote})";
        }

        double gasCutPct = s.RawGasImpulseNs > 1e-4
            ? SafeMath.Clamp((1.0 - s.EffectiveGasImpulseNs / s.RawGasImpulseNs) * 100.0, 0.0, 130.0)
            : 0.0;

        if (s.ActiveMuzzleType == MuzzleType.Suppressor || s.ActiveMuzzleType == MuzzleType.FlowSuppressor)
        {
            string kind = s.ActiveMuzzleType == MuzzleType.FlowSuppressor ? "Flow Can" : "Suppressor";
            string wtNote = d.MuzzleWeightGrams >= 150 ? $", +{d.MuzzleWeightGrams}g tip" : "";
            string bpNote = s.EffectiveBackpressure >= 0.20 ? ", +bolt snap" : ", low BP";
            return $"Muzzle: {name} ({kind}: -{s.BrakeReductionPct:F0}% kick{wtNote}{bpNote})";
        }

        string deviceKind = s.ActiveMuzzleType == MuzzleType.MuzzleBrake ? "Brake" : "Comp";
        string compNote = s.CompTorqueNms > 0.004 ? " + downforce" : "";
        string lowGasNote = s.GasFraction < 0.14 ? " (low-gas)" : "";
        return $"Muzzle: {name} ({deviceKind}: -{gasCutPct:F0}% gas / -{s.BrakeReductionPct:F0}% kick{compNote}{lowGasNote})";
    }

    private static string BuildStockGripSummary(in WeaponPhysicsSnapshot s, in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        string stockPart = Trunc(d.StockItemName, 22) + (s.HasButtpad ? " +Pad" : "");
        string gripPart = d.ForegripItemName == "None"
            ? "No Foregrip"
            : Trunc(d.ForegripItemName, 20);
        return $"Rig: Stock [{stockPart}] | Grip [{gripPart}]";
    }

    private static string BuildCycleSummary(WeaponArchetype arch, in WeaponPhysicsSnapshot s, in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        if (s.BcgImpulseNs <= 0.05)
            return $"Cycle: {FormatAction(arch.Action)} (no cycling bolt slam)";

        string feel = arch.Action switch
        {
            ActionType.StraightBlowback => "Heavy blowback bolt (snappy bounce)",
            ActionType.LongStrokePiston => "Long-stroke piston (distinct bolt kick)",
            ActionType.ShortStrokePiston => "Short-stroke piston (crisp cycle)",
            ActionType.DirectImpingement => "Lightweight DI bolt (smooth cycle)",
            ActionType.BalancedAction => "Counter-balanced piston (very flat cycle)",
            ActionType.DelayedBlowback => "Delayed blowback (smooth roller cycle)",
            ActionType.RedirectedBolt => "Downward-redirected bolt (low rise)",
            ActionType.PistolTiltBarrel => "Fast handgun slide cycle",
            _ => "Cycling bolt carrier",
        };

        // Match exact backpressure scaling per action in PhysicsSynthesizer.cs!
        double bpPctScale = arch.Action switch
        {
            ActionType.DirectImpingement or ActionType.ShortStrokePiston or ActionType.LongStrokePiston => 75.0,
            ActionType.StraightBlowback => 55.0,
            ActionType.DelayedBlowback => 45.0,
            _ => 0.0,
        };

        string modNote = string.Empty;
        if (d.HasAdjustableGasBlock)
            modNote += " | Adj. Gas";
        if (s.ActiveBufferTubeTier == BufferTubeTier.Hydraulic)
            modNote += " | Hydr.Buf";
        else if (s.ActiveBufferTubeTier == BufferTubeTier.Enhanced)
            modNote += " | Enh.Buf";
        if (bpPctScale > 0.0 && s.EffectiveBackpressure >= 0.18)
            modNote += $" | Can BP +{s.EffectiveBackpressure * bpPctScale:F0}%";

        return $"Cycle: {feel}{modNote}";
    }

    private static bool HasCustomF12Settings(AdvancedMultipliers m, PhysicsOperatorState op)
    {
        AdvancedMultipliers d = AdvancedMultipliers.Identity;
        return Math.Abs(op.TorsoCompliance - 1.0) > 1e-3
            || Math.Abs(m.GlobalRecoilScale - d.GlobalRecoilScale) > 1e-3
            || Math.Abs(m.VerticalClimbScale - d.VerticalClimbScale) > 1e-3
            || Math.Abs(m.HorizontalYawScale - d.HorizontalYawScale) > 1e-3
            || Math.Abs(m.KickBackZScale - d.KickBackZScale) > 1e-3
            || Math.Abs(m.CheekShockScale - d.CheekShockScale) > 1e-3
            || Math.Abs(m.BcgImpulseScale - d.BcgImpulseScale) > 1e-3
            || Math.Abs(m.MuzzleBrakeScale - d.MuzzleBrakeScale) > 1e-3
            || Math.Abs(m.CompensatorScale - d.CompensatorScale) > 1e-3
            || Math.Abs(m.SuppressorBackpressureScale - d.SuppressorBackpressureScale) > 1e-3
            || Math.Abs(m.StockCouplingScale - d.StockCouplingScale) > 1e-3
            || Math.Abs(m.ForegripLeverageScale - d.ForegripLeverageScale) > 1e-3
            || Math.Abs(m.GripPoseInfluence - d.GripPoseInfluence) > 1e-3
            || Math.Abs(m.PistolGripScale - d.PistolGripScale) > 1e-3
            || Math.Abs(m.HandguardInfluenceScale - d.HandguardInfluenceScale) > 1e-3
            || Math.Abs(m.UpperReceiverScale - d.UpperReceiverScale) > 1e-3
            || Math.Abs(m.ButtpadCushionScale - d.ButtpadCushionScale) > 1e-3
            || Math.Abs(m.BufferTubeScale - d.BufferTubeScale) > 1e-3
            || Math.Abs(m.WeaponCustomizerInfluence - d.WeaponCustomizerInfluence) > 1e-3
            || Math.Abs(m.PartParityScale - d.PartParityScale) > 1e-3
            || Math.Abs(m.VisualKickBackGain - d.VisualKickBackGain) > 1e-3
            || Math.Abs(m.PropellantGasScale - d.PropellantGasScale) > 1e-3
            || Math.Abs(m.HorizontalJitterScale - d.HorizontalJitterScale) > 1e-3
            || Math.Abs(m.ShoulderDriftScale - d.ShoulderDriftScale) > 1e-3
            || Math.Abs(m.BcgChatterScale - d.BcgChatterScale) > 1e-3
            || Math.Abs(m.InertiaClimbResist - d.InertiaClimbResist) > 1e-3
            || Math.Abs(m.StandingBalanceScale - d.StandingBalanceScale) > 1e-3
            || Math.Abs(m.StanceBonusScale - d.StanceBonusScale) > 1e-3
            || Math.Abs(m.HipfirePenaltyScale - d.HipfirePenaltyScale) > 1e-3
            || Math.Abs(m.MovementPenaltyScale - d.MovementPenaltyScale) > 1e-3
            || Math.Abs(m.ErgoInfluenceHalfSpan - d.ErgoInfluenceHalfSpan) > 1e-4
            || Math.Abs(m.MuzzleBrakeMaxGasCut - d.MuzzleBrakeMaxGasCut) > 1e-3
            || Math.Abs(m.CompensatorMaxPortFrac - d.CompensatorMaxPortFrac) > 1e-4
            || Math.Abs(m.SuppressorMaxGasCut - d.SuppressorMaxGasCut) > 1e-3
            || Math.Abs(m.StockBaseQuality - d.StockBaseQuality) > 1e-3
            || Math.Abs(m.StockBoreTrimGain - d.StockBoreTrimGain) > 1e-3
            || Math.Abs(m.ForegripRecoilGain - d.ForegripRecoilGain) > 1e-3
            || Math.Abs(m.ReachInfluenceHalfSpan - d.ReachInfluenceHalfSpan) > 1e-4
            || Math.Abs(m.GasBlockMaxBcgCut - d.GasBlockMaxBcgCut) > 1e-3
            || Math.Abs(m.TorsoPitchYieldRate - d.TorsoPitchYieldRate) > 1e-3
            || Math.Abs(m.TorsoYawYieldRate - d.TorsoYawYieldRate) > 1e-3
            || Math.Abs(m.UnanchoredYawPenalty - d.UnanchoredYawPenalty) > 1e-3
            || Math.Abs(m.RapidFireGripShift - d.RapidFireGripShift) > 1e-3
            || Math.Abs(m.PistolForearmInertia - d.PistolForearmInertia) > 1e-4
            || Math.Abs(m.WcMaxStockAxialCm - d.WcMaxStockAxialCm) > 1e-3
            || Math.Abs(m.WcMaxStockVerticalMm - d.WcMaxStockVerticalMm) > 1e-3;
    }

    private static string BuildF12SummaryLine(AdvancedMultipliers m, PhysicsOperatorState op, bool hasCustom)
    {
        if (!hasCustom)
            return "F12 Dials: All default (1.00x)";

        AdvancedMultipliers d = AdvancedMultipliers.Identity;
        string parts = string.Empty;
        void AddIf(bool diff, string tag)
        {
            if (!diff) return;
            parts = string.IsNullOrEmpty(parts) ? tag : (parts + " " + tag);
        }

        AddIf(Math.Abs(m.GlobalRecoilScale - d.GlobalRecoilScale) > 1e-3, $"Glob {m.GlobalRecoilScale:0.##}x");
        AddIf(Math.Abs(m.PartParityScale - d.PartParityScale) > 1e-3, $"Parity {m.PartParityScale * 100:0}%");
        AddIf(Math.Abs(m.VerticalClimbScale - d.VerticalClimbScale) > 1e-3, $"V {m.VerticalClimbScale:0.##}x");
        AddIf(Math.Abs(m.HorizontalYawScale - d.HorizontalYawScale) > 1e-3, $"H {m.HorizontalYawScale:0.##}x");
        AddIf(Math.Abs(op.TorsoCompliance - 1.0) > 1e-3, $"Comp {op.TorsoCompliance:0.##}x");
        AddIf(Math.Abs(m.KickBackZScale - d.KickBackZScale) > 1e-3, $"Z {m.KickBackZScale:0.##}x");
        AddIf(Math.Abs(m.CheekShockScale - d.CheekShockScale) > 1e-3, $"Punch {m.CheekShockScale:0.##}x");
        AddIf(Math.Abs(m.BcgImpulseScale - d.BcgImpulseScale) > 1e-3, $"BCG {m.BcgImpulseScale:0.##}x");
        AddIf(Math.Abs(m.MuzzleBrakeScale - d.MuzzleBrakeScale) > 1e-3, $"Brk {m.MuzzleBrakeScale:0.##}x");
        AddIf(Math.Abs(m.CompensatorScale - d.CompensatorScale) > 1e-3, $"Cmp {m.CompensatorScale:0.##}x");
        AddIf(Math.Abs(m.StockCouplingScale - d.StockCouplingScale) > 1e-3, $"Stk {m.StockCouplingScale:0.##}x");
        AddIf(Math.Abs(m.ForegripLeverageScale - d.ForegripLeverageScale) > 1e-3, $"Grp {m.ForegripLeverageScale:0.##}x");
        AddIf(Math.Abs(m.GripPoseInfluence - d.GripPoseInfluence) > 1e-3, $"Pose {m.GripPoseInfluence:0.##}x");
        AddIf(Math.Abs(m.PistolGripScale - d.PistolGripScale) > 1e-3, $"PG {m.PistolGripScale:0.##}x");
        AddIf(Math.Abs(m.HandguardInfluenceScale - d.HandguardInfluenceScale) > 1e-3, $"HG {m.HandguardInfluenceScale:0.##}x");
        AddIf(Math.Abs(m.UpperReceiverScale - d.UpperReceiverScale) > 1e-3, $"Upr {m.UpperReceiverScale:0.##}x");
        AddIf(Math.Abs(m.ButtpadCushionScale - d.ButtpadCushionScale) > 1e-3, $"Pad {m.ButtpadCushionScale:0.##}x");
        AddIf(Math.Abs(m.BufferTubeScale - d.BufferTubeScale) > 1e-3, $"Buf {m.BufferTubeScale:0.##}x");
        AddIf(Math.Abs(m.HorizontalJitterScale - d.HorizontalJitterScale) > 1e-3, $"Jit {m.HorizontalJitterScale:0.##}x");
        AddIf(Math.Abs(m.ShoulderDriftScale - d.ShoulderDriftScale) > 1e-3, $"Drf {m.ShoulderDriftScale:0.##}x");
        AddIf(Math.Abs(m.StandingBalanceScale - d.StandingBalanceScale) > 1e-3, $"Bal {m.StandingBalanceScale:0.##}x");

        if (string.IsNullOrEmpty(parts))
            parts = "Custom tuning curves";

        return Trunc("F12: " + parts, 48);
    }

    private static float SnapScale(float value, float[] tiers)
    {
        for (int i = 0; i < tiers.Length; i++)
        {
            if (value <= tiers[i])
                return tiers[i];
        }
        return tiers[tiers.Length - 1];
    }

    private static void DrawRecoilVisualizer(float lx, float cy, float cw)
    {
        var vis = RecoilController.GetVisualizerTelemetry();
        var assists = RecoilController.Sim.Assists;

        const float scopeW = 214f;
        const float scopeCanvasH = 196f;
        const float gap = 10f;
        float rightX = lx + scopeW + gap;
        float rightW = cw - scopeW - gap;

        // =========================================================================
        // LEFT: 2D XY RECOIL & COMPENSATION SCOPE
        // =========================================================================
        Rect scopeRect = new Rect(lx, cy, scopeW, scopeCanvasH);
        DrawRect(scopeRect, ColScopeBg);
        DrawBorder(scopeRect, BorderColor);

        float maxUp = _cachedScopeMaxUp > 0f ? _cachedScopeMaxUp : 6f;
        float minDown = maxUp * 0.28f;
        float maxSide = _cachedScopeMaxSide > 0f ? _cachedScopeMaxSide : 3f;

        const float pad = 8f;
        float plotL = scopeRect.x + pad;
        float plotT = scopeRect.y + pad;
        float plotW = scopeRect.width - pad * 2f;
        float plotH = scopeRect.height - pad * 2f;
        float pitchSpan = maxUp + minDown;

        Vector2 MapPoint(float yawDeg, float pitchDeg)
        {
            float nx = Mathf.Clamp((yawDeg + maxSide) / (2f * maxSide), 0f, 1f);
            float ny = Mathf.Clamp((maxUp - pitchDeg) / pitchSpan, 0f, 1f);
            return new Vector2(plotL + nx * plotW, plotT + ny * plotH);
        }

        Vector2 origin = MapPoint(0f, 0f);

        // Subtle grid lines (+50%, +100% up; +/-50% side)
        float midUpY = MapPoint(0f, maxUp * 0.5f).y;
        float halfLeftX = MapPoint(-maxSide * 0.5f, 0f).x;
        float halfRightX = MapPoint(maxSide * 0.5f, 0f).x;
        DrawRect(new Rect(plotL, plotT, plotW, 1f), ColScopeGrid);
        DrawRect(new Rect(plotL, midUpY, plotW, 1f), ColScopeGrid);
        DrawRect(new Rect(halfLeftX, plotT, 1f, plotH), ColScopeGrid);
        DrawRect(new Rect(halfRightX, plotT, 1f, plotH), ColScopeGrid);

        // Origin crosshair axes + target reticle box
        DrawRect(new Rect(plotL, origin.y, plotW, 1f), ColScopeAxis);
        DrawRect(new Rect(origin.x, plotT, 1f, plotH), ColScopeAxis);
        DrawBorder(new Rect(origin.x - 5f, origin.y - 5f, 10f, 10f), new Color(1f, 1f, 1f, 0.35f));

        // Corner axis scale labels + LIVE/LAST badge
        GUI.Label(new Rect(scopeRect.x + 4f, scopeRect.y + 2f, 44f, 13f), _cachedScopeTopLabel, _microStyle!);
        GUI.Label(new Rect(scopeRect.x + 4f, scopeRect.yMax - 14f, 44f, 13f), _cachedScopeSideLabel, _microStyle!);

        GUI.color = vis.IsLiveBurst ? ColGreen : ColMuted;
        GUI.Label(new Rect(scopeRect.xMax - 62f, scopeRect.y + 2f, 58f, 13f), _cachedScopeBadgeText, _microBoldStyle!);
        GUI.color = Color.white;

        int traceCount = RecoilController.VisTraceCount;
        if (traceCount > 0)
        {
            Color rawLineCol = new Color(ColOrange.r, ColOrange.g, ColOrange.b, 0.65f);
            Color aimLineCol = new Color(ColCyan.r, ColCyan.g, ColCyan.b, 0.92f);

            // 1. Raw recoil climb path (orange) & Actual compensated aim path (cyan)
            var prevSample = RecoilController.GetVisTraceAt(0);
            Vector2 prevRaw = MapPoint(prevSample.RawYawDeg, prevSample.RawPitchDeg);
            Vector2 prevNet = MapPoint(prevSample.NetYawDeg, prevSample.NetPitchDeg);

            for (int i = 1; i < traceCount; i++)
            {
                var cur = RecoilController.GetVisTraceAt(i);
                Vector2 curRaw = MapPoint(cur.RawYawDeg, cur.RawPitchDeg);
                Vector2 curNet = MapPoint(cur.NetYawDeg, cur.NetPitchDeg);
                DrawLine(prevRaw, curRaw, 1.4f, rawLineCol);
                DrawLine(prevNet, curNet, 1.8f, aimLineCol);
                prevRaw = curRaw;
                prevNet = curNet;
            }

            // 2. Per-shot impact markers along Raw (dim orange) and Actual Aim (bright white/cyan)
            int shotCount = RecoilController.VisShotCount;
            Color rawDotCol = new Color(ColOrange.r, ColOrange.g, ColOrange.b, 0.72f);
            for (int i = 0; i < shotCount; i++)
            {
                var sh = RecoilController.GetVisShotAt(i);
                Vector2 rp = MapPoint(sh.RawYawDeg, sh.RawPitchDeg);
                Vector2 np = MapPoint(sh.NetYawDeg, sh.NetPitchDeg);
                DrawRect(new Rect(rp.x - 1.5f, rp.y - 1.5f, 3f, 3f), rawDotCol);
                DrawRect(new Rect(np.x - 2f, np.y - 2f, 4f, 4f), Color.white);
            }

            // 3. Vector decomposition from Raw endpoint -> Mouse compensation (green) -> Assist pull (purple)
            Vector2 rawEndPt = MapPoint(vis.RawMuzzleYawDeg, vis.RawMuzzlePitchDeg);
            float afterMouseYaw = vis.RawMuzzleYawDeg + vis.MouseSideNetRightDeg;
            float afterMousePitch = vis.RawMuzzlePitchDeg - vis.MouseDownTotalDeg;
            Vector2 afterMousePt = MapPoint(afterMouseYaw, afterMousePitch);

            float mouseMagSq = vis.MouseDownTotalDeg * vis.MouseDownTotalDeg + vis.MouseSideNetRightDeg * vis.MouseSideNetRightDeg;
            if (mouseMagSq > 0.04f)
            {
                DrawArrow(rawEndPt, afterMousePt, 1.8f, ColGreen);
            }

            float assistPitch = vis.AssistAutoCompPitchDeg + vis.AssistAutoRecPitchDeg;
            float assistYaw = vis.AssistAutoCompYawDeg + vis.AssistAutoRecYawDeg;
            if (assistPitch * assistPitch + assistYaw * assistYaw > 0.04f)
            {
                Vector2 assistStart = mouseMagSq > 0.04f ? afterMousePt : rawEndPt;
                Vector2 assistEnd = MapPoint(afterMouseYaw - assistYaw, afterMousePitch - assistPitch);
                DrawArrow(assistStart, assistEnd, 1.8f, ColPurple);
            }

            // 4. Current/End markers: Raw (orange ring), Camera (white ring), Muzzle (cyan dot) + Hand Split link (yellow)
            Vector2 camEndPt = MapPoint(vis.NetCamYawDeg, vis.NetCamPitchDeg);
            Vector2 muzEndPt = MapPoint(vis.NetMuzzleYawDeg, vis.NetMuzzlePitchDeg);

            if ((muzEndPt - camEndPt).sqrMagnitude > 4f)
            {
                DrawLine(camEndPt, muzEndPt, 1.6f, ColYellow);
            }

            DrawBorder(new Rect(rawEndPt.x - 3.5f, rawEndPt.y - 3.5f, 7f, 7f), ColOrange);
            DrawBorder(new Rect(camEndPt.x - 3.5f, camEndPt.y - 3.5f, 7f, 7f), Color.white);
            DrawRect(new Rect(muzEndPt.x - 2.5f, muzEndPt.y - 2.5f, 5f, 5f), ColCyan);
        }
        else
        {
            // Idle prompt + live green mouse stroke vector straight from origin so mouse input responds immediately
            GUI.Label(new Rect(scopeRect.x + 14f, scopeRect.y + 42f, scopeW - 28f, 16f),
                "Fire to plot recoil & control", _compactMutedStyle!);

            if (Math.Abs(vis.MouseDownRateDegPerS) > 1.5f || Math.Abs(vis.MouseRightRateDegPerS) > 1.5f)
            {
                float vx = Mathf.Clamp(vis.MouseRightRateDegPerS * 0.08f, -maxSide * 0.85f, maxSide * 0.85f);
                float vy = Mathf.Clamp(-vis.MouseDownRateDegPerS * 0.08f, -minDown * 0.85f, maxUp * 0.85f);
                DrawArrow(origin, MapPoint(vx, vy), 2.0f, ColGreen);
            }
        }

        // Compact 1-line color legend directly under the scope canvas
        float legY = cy + scopeCanvasH + 4f;
        float legX = lx;
        legX = DrawLegendChip(legX, legY, ColOrange, "Raw");
        legX = DrawLegendChip(legX, legY, ColCyan, "Aim");
        legX = DrawLegendChip(legX, legY, ColGreen, "Mouse");
        legX = DrawLegendChip(legX, legY, ColPurple, "Assist");
        DrawLegendChip(legX, legY, ColYellow, "Split");

        // =========================================================================
        // RIGHT: MOUSE STROKES, GAME ASSISTS, SKILLS & ACTIVE MODIFIERS
        // =========================================================================
        float ry = cy;

        // Block A: Mouse Compensation & Strokes
        GUI.Label(new Rect(rightX, ry, rightW - 102f, 14f), "MOUSE COMPENSATION", _sectionStyle!);
        GUI.Label(new Rect(rightX + rightW - 100f, ry, 100f, 14f), _cachedVisCompAwareTag,
            _cachedVisCompAwareOn ? _compactGreenStyle! : _compactWarnStyle!);
        ry += 15f;

        // Pull-Down meter: burst cancellation % when trace exists, live downward velocity flash overlaid
        float pullFill;
        if (vis.HasTrace && vis.RawClimbPitchDeg > 0.15f)
            pullFill = Mathf.Clamp01(vis.MouseDownTotalDeg / vis.RawClimbPitchDeg);
        else
            pullFill = Mathf.Clamp01(vis.MouseDownRateDegPerS / 45f);
        float liveDownPulse = Mathf.Clamp01(vis.MouseDownRateDegPerS / 50f);
        DrawCompactMeterRow(rightX, ry, rightW, "Down", 34f, 88f, pullFill, liveDownPulse, ColGreen, _cachedVisDownVal);
        ry += 17f;

        // Side-Stroke center-zero bidirectional meter (L <-- | --> R)
        float sideSigned;
        if (Math.Abs(vis.MouseRightRateDegPerS) > 1.5f)
            sideSigned = Mathf.Clamp(vis.MouseRightRateDegPerS / 45f, -1f, 1f);
        else if (vis.HasTrace)
            sideSigned = Mathf.Clamp(vis.MouseSideNetRightDeg / Math.Max(2f, maxSide), -1f, 1f);
        else
            sideSigned = 0f;
        DrawBidirMeterRow(rightX, ry, rightW, "Side", 34f, 88f, sideSigned, ColCyan, ColGreen, _cachedVisSideVal);
        ry += 17f;

        GUIStyle unwindStyle = _cachedVisUnwindSeverity == 2
            ? _compactWarnStyle!
            : (_cachedVisUnwindSeverity == 1 ? _compactCyanStyle! : _compactMutedStyle!);
        GUI.Label(new Rect(rightX, ry, rightW, 14f), _cachedVisUnwindLine, unwindStyle);
        ry += 17f;

        // Block B: Game Assists & Camera Split
        DrawRect(new Rect(rightX, ry, rightW, 1f), DividerColor);
        ry += 4f;

        GUI.Label(new Rect(rightX, ry, rightW - 86f, 14f), "GAME ASSISTS & SPLIT", _sectionStyle!);
        GUI.Label(new Rect(rightX + rightW - 84f, ry, 84f, 14f), _cachedVisDelayTag,
            _cachedVisDelayReady ? _compactPurpleStyle! : _compactMutedStyle!);
        ry += 15f;

        float inBurstFill = (float)SafeMath.Clamp(assists.InBurstAutoComp, 0.0, 1.0);
        float inBurstPulse = vis.HasTrace && vis.RawClimbPitchDeg > 0.15f
            ? Mathf.Clamp01(vis.AssistAutoCompPitchDeg / vis.RawClimbPitchDeg)
            : 0f;
        DrawCompactMeterRow(rightX, ry, rightW, "Burst", 34f, 76f, inBurstFill, inBurstPulse, ColPurple, _cachedVisBurstAssistVal);
        ry += 17f;

        float recFill = (float)SafeMath.Clamp(assists.AutoRecovery, 0.0, 1.0);
        float recPulse = vis.HasTrace && vis.RawClimbPitchDeg > 0.15f
            ? Mathf.Clamp01(vis.AssistAutoRecPitchDeg / vis.RawClimbPitchDeg)
            : 0f;
        DrawCompactMeterRow(rightX, ry, rightW, "Recov", 34f, 76f, recFill, recPulse, ColPurple, _cachedVisRecAssistVal);
        ry += 17f;

        GUI.Label(new Rect(rightX, ry, rightW, 14f), _cachedVisSplitLine,
            assists.CameraClimbScale < 0.999 ? _compactWarnStyle! : _compactStyle!);
        ry += 17f;

        // Block C: Active Skills, Posture & F12 Modifiers
        DrawRect(new Rect(rightX, ry, rightW, 1f), DividerColor);
        ry += 4f;

        GUI.Label(new Rect(rightX, ry, rightW, 14f), "ACTIVE SKILLS, POSTURE & F12", _sectionStyle!);
        ry += 15f;

        GUI.Label(new Rect(rightX, ry, rightW, 14f), _cachedVisRcLine, _cachedVisRcOn ? _compactGreenStyle! : _compactMutedStyle!);
        ry += 14f;
        GUI.Label(new Rect(rightX, ry, rightW, 14f), _cachedVisWpnLine, _cachedVisWpnOn ? _compactGreenStyle! : _compactMutedStyle!);
        ry += 14f;

        GUIStyle stTone = _cachedVisStanceModTone switch
        {
            3 => _compactDangerStyle!,
            2 => _compactWarnStyle!,
            1 => _compactCyanStyle!,
            _ => _compactStyle!,
        };
        GUI.Label(new Rect(rightX, ry, rightW, 14f), _cachedVisStanceModLine, stTone);
        ry += 14f;
        GUI.Label(new Rect(rightX, ry, rightW, 14f), _cachedF12SummaryLine, _cachedCustomF12 ? _compactWarnStyle! : _compactMutedStyle!);
    }

    private static float DrawLegendChip(float x, float y, Color col, string text)
    {
        DrawRect(new Rect(x, y + 3f, 6f, 6f), col);
        float tw = text.Length * 5.6f + 6f;
        GUI.Label(new Rect(x + 8f, y, tw, 13f), text, _microStyle!);
        return x + 8f + tw;
    }

    private static void DrawCompactMeterRow(
        float x, float y, float w, string label, float lblW, float barW,
        float fill01, float pulseOverlay01, Color col, string valText)
    {
        GUI.Label(new Rect(x, y, lblW, 15f), label, _compactMutedStyle!);
        Rect track = new Rect(x + lblW, y + 3f, barW, 8f);
        DrawRect(track, BarTrackColor);
        if (fill01 > 0.005f)
        {
            DrawRect(new Rect(track.x, track.y, track.width * Mathf.Clamp01(fill01), track.height),
                new Color(col.r, col.g, col.b, 0.72f));
        }
        if (pulseOverlay01 > 0.01f)
        {
            DrawRect(new Rect(track.x, track.y, track.width * Mathf.Clamp01(pulseOverlay01), 3f), Color.white);
        }
        float vx = x + lblW + barW + 6f;
        GUI.Label(new Rect(vx, y, w - (vx - x), 15f), valText, _compactStyle!);
    }

    private static void DrawBidirMeterRow(
        float x, float y, float w, string label, float lblW, float barW,
        float signedNorm, Color leftCol, Color rightCol, string valText)
    {
        GUI.Label(new Rect(x, y, lblW, 15f), label, _compactMutedStyle!);
        Rect track = new Rect(x + lblW, y + 3f, barW, 8f);
        DrawRect(track, BarTrackColor);

        float midX = track.x + track.width * 0.5f;
        float halfW = track.width * 0.5f;
        if (signedNorm < -0.01f)
        {
            float seg = halfW * Mathf.Clamp01(-signedNorm);
            DrawRect(new Rect(midX - seg, track.y, seg, track.height), leftCol);
        }
        else if (signedNorm > 0.01f)
        {
            float seg = halfW * Mathf.Clamp01(signedNorm);
            DrawRect(new Rect(midX, track.y, seg, track.height), rightCol);
        }
        // Center zero tick
        DrawRect(new Rect(midX - 0.5f, track.y - 1f, 1f, track.height + 2f), new Color(1f, 1f, 1f, 0.55f));

        float vx = x + lblW + barW + 6f;
        GUI.Label(new Rect(vx, y, w - (vx - x), 15f), valText, _compactStyle!);
    }

    /// <summary>
    /// Draws a scale-safe vector line segment in current GUI virtual space using Matrix4x4 composition
    /// (immune to Unity GUIUtility.RotateAroundPivot scaling bugs and zero heap allocations).
    /// </summary>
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

    private static void DrawArrow(Vector2 from, Vector2 to, float thickness, Color col)
    {
        Vector2 d = to - from;
        float len = d.magnitude;
        if (len < 1.5f)
            return;

        DrawLine(from, to, thickness, col);

        float headLen = Math.Min(7f, len * 0.45f);
        float baseAngle = Mathf.Atan2(d.y, d.x);
        float a1 = baseAngle + 2.55f;
        float a2 = baseAngle - 2.55f;
        DrawLine(to, to + new Vector2(Mathf.Cos(a1) * headLen, Mathf.Sin(a1) * headLen), thickness, col);
        DrawLine(to, to + new Vector2(Mathf.Cos(a2) * headLen, Mathf.Sin(a2) * headLen), thickness, col);
    }

    private static double CleanZero(double v, double eps) => Math.Abs(v) < eps ? 0.0 : v;

    private static float DrawSectionHeader(float lx, float cy, float cw, string title)
    {
        DrawRect(new Rect(lx, cy + 3f, cw, 1f), DividerColor);
        cy += 8f;
        GUI.Label(new Rect(lx, cy, cw, 16f), title, _sectionStyle!);
        return cy + 16f;
    }

    private static void DrawMeterRow(float lx, float cy, float cw, string label, float fill01, Color fillColor, string valueText)
    {
        const float labelW = 92f;
        const float barW = 128f;
        const float barH = 10f;

        GUI.Label(new Rect(lx, cy, labelW, 18f), label, _mutedStyle!);

        Rect track = new Rect(lx + labelW, cy + 4f, barW, barH);
        DrawRect(track, BarTrackColor);
        if (fill01 > 0.005f)
        {
            DrawRect(new Rect(track.x, track.y, track.width * Mathf.Clamp01(fill01), track.height), fillColor);
        }

        float vx = lx + labelW + barW + 10f;
        GUI.Label(new Rect(vx, cy, cw - (vx - lx), 18f), valueText, _labelStyle!);
    }

    private static void DrawMiniMeter(float x, float y, float w, string label, float fill01, Color col, string valText)
    {
        const float lblW = 38f;
        const float valW = 42f;
        float barW = Math.Max(24f, w - lblW - valW - 4f);

        GUI.Label(new Rect(x, y, lblW, 16f), label, _mutedStyle!);
        Rect track = new Rect(x + lblW, y + 4f, barW, 8f);
        DrawRect(track, BarTrackColor);
        if (fill01 > 0.005f)
            DrawRect(new Rect(track.x, track.y, track.width * Mathf.Clamp01(fill01), track.height), col);
        GUI.Label(new Rect(x + lblW + barW + 4f, y, valW, 16f), valText, _labelStyle!);
    }

    private static Color HeatColor(float t)
    {
        if (t < 0.35f) return ColGreen;
        if (t < 0.65f) return ColYellow;
        if (t < 0.85f) return ColOrange;
        return ColRed;
    }

    private static Color GoodHighColor(float t)
    {
        if (t >= 0.72f) return ColGreen;
        if (t >= 0.38f) return ColYellow;
        return ColRed;
    }

    private static string FormatAction(ActionType action) => action switch
    {
        ActionType.DirectImpingement => "Direct Impingement",
        ActionType.ShortStrokePiston => "Short-Stroke Piston",
        ActionType.LongStrokePiston => "Long-Stroke Piston",
        ActionType.BalancedAction => "Balanced Counter-Recoil",
        ActionType.StraightBlowback => "Straight Blowback",
        ActionType.DelayedBlowback => "Delayed Blowback",
        ActionType.RedirectedBolt => "Redirected Bolt",
        ActionType.BoltAction => "Manual / Bolt Action",
        ActionType.PistolTiltBarrel => "Tilting-Barrel Recoil",
        _ => action.ToString(),
    };

    private static string FormatStockType(StockType st, string rawLabel) => st switch
    {
        StockType.FoldedOrNone => rawLabel == "Folded" ? "Folded - No Anchor" : "Unstocked - Arm Hold",
        StockType.WireOrFolding => "Light Folding Stock",
        StockType.DropComb => "Drop-Comb Stock",
        StockType.Inline => "Inline Stock",
        _ => rawLabel,
    };

    private static string FormatStance(Stance st) => st switch
    {
        Stance.Standing => "Standing",
        Stance.Crouched => "Crouched",
        Stance.Prone => "Prone",
        Stance.Mounted => "Mounted",
        Stance.BipodLoaded => "Bipod",
        Stance.BipodUnloaded => "Bipod (Light)",
        _ => st.ToString(),
    };

    private static string FormatStanceShort(Stance st) => st switch
    {
        Stance.Standing => "Stand",
        Stance.Crouched => "Crouch",
        Stance.Prone => "Prone",
        Stance.Mounted => "Mount",
        Stance.BipodLoaded => "Bipod",
        Stance.BipodUnloaded => "Bipod",
        _ => st.ToString(),
    };

    private static string FormatPreset(AssistPreset p) => p switch
    {
        AssistPreset.PurePhysicsCS => "Pure Physics (CS)",
        AssistPreset.Hybrid => "Hybrid",
        AssistPreset.TarkovAssist => "Tarkov Assist",
        _ => "Custom",
    };

    private static string Trunc(string? text, int maxLen)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;
        return text!.Length <= maxLen ? text : text.Substring(0, maxLen - 2) + "..";
    }

    private static string AxisName(int axis, float sign)
    {
        char c = axis == 0 ? 'X' : (axis == 1 ? 'Y' : 'Z');
        return (sign < 0f ? "-" : "+") + c;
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
        if (_whiteTex != null && _devStyle != null)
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

        _titleStyle = MakeStyle(12, FontStyle.Bold, new Color(0.96f, 0.74f, 0.30f, 1f));
        _pillStyle = MakeStyle(10, FontStyle.Bold, Color.white);
        _pillStyle.alignment = TextAnchor.MiddleCenter;

        _sectionStyle = MakeStyle(10, FontStyle.Bold, new Color(0.50f, 0.80f, 0.98f, 1f));
        _labelStyle = MakeStyle(11, FontStyle.Normal, new Color(0.90f, 0.94f, 0.98f, 1f));
        _labelBoldStyle = MakeStyle(11, FontStyle.Bold, new Color(0.96f, 0.98f, 1f, 1f));
        _mutedStyle = MakeStyle(11, FontStyle.Normal, ColMuted);
        _cyanStyle = MakeStyle(11, FontStyle.Bold, ColCyan);
        _greenStyle = MakeStyle(11, FontStyle.Bold, ColGreen);
        _warnStyle = MakeStyle(11, FontStyle.Bold, ColYellow);
        _dangerStyle = MakeStyle(11, FontStyle.Bold, ColRed);
        _devStyle = MakeStyle(10, FontStyle.Normal, new Color(0.56f, 0.64f, 0.72f, 1f));
        _microStyle = MakeStyle(9, FontStyle.Normal, ColMuted);
        _microBoldStyle = MakeStyle(9, FontStyle.Bold, Color.white);
        _microBoldStyle.alignment = TextAnchor.UpperRight;
        _compactStyle = MakeStyle(10, FontStyle.Normal, new Color(0.90f, 0.94f, 0.98f, 1f));
        _compactMutedStyle = MakeStyle(10, FontStyle.Normal, ColMuted);
        _compactGreenStyle = MakeStyle(10, FontStyle.Bold, ColGreen);
        _compactCyanStyle = MakeStyle(10, FontStyle.Bold, ColCyan);
        _compactWarnStyle = MakeStyle(10, FontStyle.Bold, ColYellow);
        _compactDangerStyle = MakeStyle(10, FontStyle.Bold, ColRed);
        _compactPurpleStyle = MakeStyle(10, FontStyle.Bold, ColPurple);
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
