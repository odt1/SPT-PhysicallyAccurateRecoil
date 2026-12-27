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
    private static string _cachedDevSiLine = string.Empty;
    private static string _cachedDevRigPrefix = string.Empty;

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
    private static readonly Color ColMuted = new(0.62f, 0.70f, 0.78f, 1f);

    public static void Dispose()
    {
        if (_whiteTex != null)
        {
            UnityEngine.Object.Destroy(_whiteTex);
            _whiteTex = null;
        }
        _titleStyle = null;
        _devStyle = null;
        _cachedSnapVersion = -1;
        _cachedBurstVersion = -1;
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
        bool showDev = active && RecoilSettings.VerboseLogging.Value;

        if (active)
        {
            RefreshStaticCacheIfNeeded();
            RefreshBurstCacheIfNeeded();
            RefreshDynamicCacheIfNeeded(showDev);
        }

        const float boxW = 540f;
        float boxH = active
            ? ComputeActiveHeight(_cachedHasWc, _cachedHasCurBurst, _cachedHasPrevBurst, showDev)
            : 78f;

        float x = Mathf.Clamp(RecoilSettings.DebugHudX.Value / uiScale, 6f, Math.Max(6f, virtW - boxW - 6f));
        float y = Mathf.Clamp(RecoilSettings.DebugHudY.Value / uiScale, 6f, Math.Max(6f, virtH - boxH - 6f));

        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
        try
        {
            DrawCard(x, y, boxW, boxH, active, showDev);
        }
        finally
        {
            GUI.matrix = prevMatrix;
            GUI.color = Color.white;
        }
    }

    private static float ComputeActiveHeight(bool hasWc, bool hasBurst, bool hasPrevBurst, bool showDev)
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
        double controlCombined = s.HandLeverage * s.ErgoFactor;
        _cachedCtrlNorm = Mathf.Clamp01((float)((controlCombined - 0.72) / 0.68));
        double ergoPct = (s.ErgoFactor - 1.0) * 100.0;
        if (Math.Abs(ergoPct) < 0.5) ergoPct = 0.0;
        _cachedCtrlText = unstockedPistol
            ? $"{controlCombined:F2}x (handgun hold, ergo {ergoPct:+0;-0;0}%)"
            : $"{controlCombined:F2}x (reach {s.EffectiveHandguardReachM * 100:F0}cm, ergo {ergoPct:+0;-0;0}%)";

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
        _cachedRigLine = BuildStockGripSummary(d);
        _cachedCycleLine = BuildCycleSummary(sim.Archetype, s, d);

        _cachedCustomF12 = HasCustomF12Settings(sim.Multipliers, sim.Operator);

        var ax = RecoilController.Axes;
        string guardNote = !string.IsNullOrEmpty(s.AmmoSanitizerTag) ? $" [{s.AmmoSanitizerTag}]" : "";
        _cachedDevSiLine = $"DEV SI: p_b={s.BulletImpulseNs:F2} + p_g={s.EffectiveGasImpulseNs:F2} = {s.TotalImpulseNs:F2} N*s{guardNote} | I_p={s.PitchInertia:F3}";
        _cachedDevRigPrefix = $"DEV RIG: Geo={Trunc(d.GeometrySource, 20)} | bbl={sim.Mods.BarrelLengthIn:F1}\" L_muz={s.MuzzleDistM * 100:F1}cm | {AxisName(ax.PosKickAxis, ax.PosKickSign)}/{AxisName(ax.RotPitchAxis, ax.RotPitchSign)}/{AxisName(ax.RotYawAxis, ax.RotYawSign)}";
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

    private static void RefreshDynamicCacheIfNeeded(bool showDev)
    {
        float now = Time.unscaledTime;
        if ((now - _lastDynamicFormatTime) < 0.06f && _lastDynamicFormatTime >= 0f)
            return;
        _lastDynamicFormatTime = now;

        RecoilSimulator sim = RecoilController.Sim;
        var op = sim.Operator;
        SimOutput o = RecoilController.LastOutput;

        string flags = string.Empty;
        bool hasPenalty = op.Moving || op.ArmInjured || op.Stamina < 0.35;
        if (op.Moving) flags += " | MOVING";
        if (op.ArmInjured) flags += " | INJURED";
        if (op.Stamina < 0.35) flags += " | LOW STAM";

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

        if (showDev)
        {
            _cachedDevRigLine = $"{_cachedDevRigPrefix} | FOV={RecoilController.LastRibcageScale:F2}";
        }
    }

    private static void DrawCard(float x, float y, float w, float h, bool active, bool showDev)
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

    private static string BuildStockGripSummary(in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        string stockPart = Trunc(d.StockItemName, 24);
        string gripPart = d.ForegripItemName == "None"
            ? "No Foregrip"
            : Trunc(d.ForegripItemName, 22);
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
            || Math.Abs(m.WeaponCustomizerInfluence - d.WeaponCustomizerInfluence) > 1e-3
            || Math.Abs(m.VisualKickBackGain - d.VisualKickBackGain) > 1e-3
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
