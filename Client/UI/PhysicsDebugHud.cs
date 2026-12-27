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
/// Adds compact raw SI / prefab diagnostics automatically when VerboseLogging is enabled.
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

    public static void Draw()
    {
        if (!RecoilSettings.ShowDebugHud.Value)
            return;

        // Read-only overlay: skip Layout/Mouse/Key IMGUI passes to keep overhead near zero
        if (Event.current == null || Event.current.type != EventType.Repaint)
            return;

        EnsureStyles();

        float uiScale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 2.0f);
        float virtW = Screen.width / uiScale;
        float virtH = Screen.height / uiScale;

        bool active = RecoilController.IsActive;
        bool hasWc = active && (RecoilController.LastDiag.UsedWeaponCustomizerStock || RecoilController.LastDiag.UsedWeaponCustomizerGrip);
        bool showDev = active && RecoilSettings.VerboseLogging.Value;
        var curBurst = RecoilController.CurrentOrLastBurst;
        var prevBurst = RecoilController.PreviousBurst;
        bool hasPrevBurst = active && prevBurst.Shots > 0;

        const float boxW = 468f;
        float boxH = active
            ? ComputeActiveHeight(hasWc, curBurst.Shots > 0, hasPrevBurst, showDev)
            : 78f;

        float x = Mathf.Clamp(RecoilSettings.DebugHudX.Value / uiScale, 6f, Math.Max(6f, virtW - boxW - 6f));
        float y = Mathf.Clamp(RecoilSettings.DebugHudY.Value / uiScale, 6f, Math.Max(6f, virtH - boxH - 6f));

        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
        try
        {
            DrawCard(x, y, boxW, boxH, active, hasWc, curBurst, prevBurst, showDev);
        }
        finally
        {
            GUI.matrix = prevMatrix;
            GUI.color = Color.white;
        }
    }

    private static float ComputeActiveHeight(bool hasWc, bool hasBurst, bool hasPrevBurst, bool showDev)
    {
        float h = 28f;                  // Header bar
        h += 8f + 18f + 17f;            // Identity (Weapon + Ammo)
        h += 9f + 16f + 4f * 20f;       // BUILD PHYSICS (4 bars)
        if (hasWc) h += 17f;            // WeaponCustomizer highlight line
        h += 9f + 16f + 3f * 17f;       // ATTACHMENTS (3 lines)
        h += 9f + 16f;                  // SHOOTING TELEMETRY header
        h += hasBurst ? (17f + 17f) : 17f; // Last/Live burst readout (or prompt)
        if (hasPrevBurst) h += 16f;     // Previous burst A/B comparison line
        h += 21f;                       // Live bounce mini-bars
        h += 9f + 17f + 17f;            // Footer (Stance + Mode)
        if (showDev) h += 8f + 2f * 15f;// Optional VerboseLogging SI telemetry
        h += 10f;                       // Bottom padding
        return h;
    }

    private static void DrawCard(
        float x, float y, float w, float h,
        bool active, bool hasWc,
        RecoilController.BurstSummary curBurst,
        RecoilController.BurstSummary prevBurst,
        bool showDev)
    {
        // Panel fill + border + header strip
        DrawRect(new Rect(x, y, w, h), BgPanel);
        DrawBorder(new Rect(x, y, w, h), BorderColor);
        DrawRect(new Rect(x + 1f, y + 1f, w - 2f, 26f), BgHeader);

        float pad = 11f;
        float lx = x + pad;
        float cw = w - pad * 2f;

        // Status pill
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
            statusText = $"STANDBY ({Trunc(RecoilController.BypassReason, 18)})";
            statusCol = ColMuted;
        }
        else
        {
            statusText = "ACTIVE";
            statusCol = ColGreen;
        }

        GUI.Label(new Rect(lx, y + 5f, cw - 150f, 18f), "PHYSICALLY ACCURATE RECOIL", _titleStyle!);

        float pillW = Math.Min(156f, Math.Max(64f, statusText.Length * 7.2f + 14f));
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
                $"Preset: {FormatPreset(RecoilSettings.AssistMode.Value)}  |  WeaponCustomizer: {(WeaponCustomizerBridge.IsAvailable ? "Connected" : "Not Installed")}",
                _labelStyle!);
            cy += 18f;
            GUI.Label(new Rect(lx, cy, cw, 17f),
                $"Equip a firearm to inspect live recoil physics.  Toggle HUD: [{RecoilSettings.DebugHudHotkey.Value}]  |  Config: [F12]",
                _mutedStyle!);
            return;
        }

        RecoilSimulator sim = RecoilController.Sim;
        WeaponPhysicsSnapshot s = sim.Snapshot;
        SimOutput o = RecoilController.LastOutput;
        var d = RecoilController.LastDiag;
        var op = sim.Operator;

        // 1. WEAPON & AMMO IDENTITY
        string actionName = FormatAction(sim.Archetype.Action);
        string estTag = sim.Archetype.IsFallbackArchetype ? " (Auto-Est.)" : "";
        GUI.Label(new Rect(lx, cy, cw, 18f),
            $"{Trunc(sim.Archetype.Name, 22)}{estTag}  |  {actionName}  |  {s.WeaponMassKg:F2} kg  |  Ergo {sim.Mods.TotalErgonomics:F0}",
            _labelBoldStyle!);
        cy += 18f;

        double ejectaG = sim.Ammo.ComputeTotalEjectaKg() * 1000.0;
        string pelletTag = sim.Ammo.ProjectileCount > 1 ? $" ({sim.Ammo.ProjectileCount} pellets)" : "";
        GUI.Label(new Rect(lx, cy, cw, 17f),
            $"Ammo: {Trunc(sim.Ammo.Name, 22)}  |  {ejectaG:F1}g{pelletTag} @ {s.ActualVelocityMps:F0} m/s  |  Gas {s.GasFraction * 100:F0}% of kick",
            _mutedStyle!);
        cy += 17f;

        // 2. BUILD PHYSICS (4 COLOR-CODED VISUAL BARS)
        cy = DrawSectionHeader(lx, cy, cw, "BUILD PHYSICS");

        // Bar 1: Kick Energy (Free Recoil Energy in Joules)
        float kickNorm = Mathf.Clamp01((float)(s.FreeRecoilEnergyJ / 22.0));
        string kickRating = s.FreeRecoilEnergyJ switch
        {
            < 2.5 => "Very Light",
            < 6.0 => "Light",
            < 11.5 => "Moderate",
            < 18.0 => "Heavy",
            _ => "Brutal",
        };
        DrawMeterRow(lx, cy, cw, "Kick Energy", kickNorm, HeatColor(kickNorm),
            $"{s.FreeRecoilEnergyJ:F1} J  ({kickRating})");
        cy += 20f;

        // Bar 2: Muzzle Flip Tendency (single-shot pitch angular impulse / pitch inertia)
        double rawFlipRate = Math.Max(0.0,
            (s.TotalImpulseNs * s.BoreOffsetM - s.CompTorqueNms + 0.45 * s.BcgImpulseNs * s.BcgPitchLeverM)
            / Math.Max(0.05, s.PitchInertia));
        float flipNorm = Mathf.Clamp01((float)(rawFlipRate / 1.15));
        string flipRating = flipNorm switch
        {
            < 0.22f => "Very Flat",
            < 0.42f => "Low",
            < 0.65f => "Moderate",
            < 0.85f => "Snappy",
            _ => "High Flip",
        };
        DrawMeterRow(lx, cy, cw, "Muzzle Flip", flipNorm, HeatColor(flipNorm),
            $"{flipRating}  (bore {s.BoreOffsetM * 1000:F0}mm, balance {s.PitchInertia:F2})");
        cy += 20f;

        // Bar 3: Shoulder Lock (Stock Coupling %)
        float stockNorm = Mathf.Clamp01((float)s.StockCoupling);
        DrawMeterRow(lx, cy, cw, "Shoulder Lock", stockNorm, GoodHighColor(stockNorm),
            $"{s.StockCoupling * 100:F0}%  ({FormatStockType(s.ActiveStockType, d.StockLabel)})");
        cy += 20f;

        // Bar 4: Hand Control (Foregrip leverage + reach + ergo feel bonus)
        double controlCombined = s.HandLeverage * s.ErgoFactor;
        float ctrlNorm = Mathf.Clamp01((float)((controlCombined - 0.72) / 0.68));
        double ergoPct = (s.ErgoFactor - 1.0) * 100.0;
        DrawMeterRow(lx, cy, cw, "Hand Control", ctrlNorm, GoodHighColor(ctrlNorm),
            $"{controlCombined:F2}x  (reach {s.EffectiveHandguardReachM * 100:F0}cm, ergo {ergoPct:+0;-0;0}%)");
        cy += 20f;

        if (hasWc)
        {
            string wcParts = string.Empty;
            if (d.UsedWeaponCustomizerGrip)
                wcParts = $"Grip moved (reach {s.EffectiveHandguardReachM * 100:F0}cm)";
            if (d.UsedWeaponCustomizerStock)
            {
                string stPart = $"Stock {s.AppliedStockAxialDeltaM * 100:+0.0;-0.0;0.0}cm, comb {s.AppliedStockVerticalDeltaM * 1000:+0.0;-0.0;0.0}mm";
                wcParts = string.IsNullOrEmpty(wcParts) ? stPart : $"{wcParts}  |  {stPart}";
            }
            GUI.Label(new Rect(lx + 4f, cy, cw - 4f, 17f), $"* WeaponCustomizer active: {wcParts}", _cyanStyle!);
            cy += 17f;
        }

        // 3. ATTACHMENTS (PLAIN ENGLISH)
        cy = DrawSectionHeader(lx, cy, cw, "WHAT YOUR ATTACHMENTS ARE DOING");

        GUI.Label(new Rect(lx, cy, cw, 17f), BuildMuzzleSummary(s, d), _labelStyle!);
        cy += 17f;

        GUI.Label(new Rect(lx, cy, cw, 17f), BuildStockGripSummary(s, d), _labelStyle!);
        cy += 17f;

        GUI.Label(new Rect(lx, cy, cw, 17f), BuildCycleSummary(sim.Archetype, s, d), _labelStyle!);
        cy += 17f;

        // 4. SHOOTING TELEMETRY (PERSISTENT LAST BURST + A/B COMPARISON + LIVE MINI-BARS)
        cy = DrawSectionHeader(lx, cy, cw, "SHOOTING TELEMETRY");

        if (curBurst.Shots > 0)
        {
            string tag = curBurst.IsLive ? "LIVE" : "LAST";
            string stanceShort = $"{FormatStance(curBurst.Stance)} {(curBurst.Ads ? "ADS" : "Hip")}";
            GUI.Label(new Rect(lx, cy, cw, 17f),
                $"{tag} ({curBurst.Shots} rd, {stanceShort}):  Climb {curBurst.TotalClimbDeg:+0.0;-0.0;0.0} deg  |  Peak Flip {curBurst.PeakFlipDeg:+0.0;-0.0;0.0} deg  |  Side +-{curBurst.PeakYawDeg:0.0} deg",
                curBurst.IsLive ? _greenStyle! : _labelBoldStyle!);
            cy += 17f;

            GUI.Label(new Rect(lx, cy, cw, 17f),
                $"Kickback {curBurst.PeakKickBackMm:F0} mm  |  Head Punch {curBurst.PeakPunchDeg:+0.0;-0.0;0.0} deg  |  Side Drift {curBurst.TotalYawDriftDeg:+0.0;-0.0;0.0} deg",
                _labelStyle!);
            cy += 17f;
        }
        else
        {
            GUI.Label(new Rect(lx, cy, cw, 17f),
                "Fire a shot or burst to measure climb, muzzle flip, side bounce, and kickback.",
                _mutedStyle!);
            cy += 17f;
        }

        if (prevBurst.Shots > 0)
        {
            bool sameGun = string.Equals(prevBurst.WeaponName, sim.Archetype.Name, StringComparison.Ordinal);
            string prevWho = sameGun
                ? $"{prevBurst.Shots} rd, {FormatStance(prevBurst.Stance)} {(prevBurst.Ads ? "ADS" : "Hip")}"
                : $"{Trunc(prevBurst.WeaponName, 14)}, {prevBurst.Shots} rd";
            GUI.Label(new Rect(lx, cy, cw, 16f),
                $"Prev ({prevWho}): Climb {prevBurst.TotalClimbDeg:+0.0;-0.0;0.0} deg | Flip {prevBurst.PeakFlipDeg:+0.0;-0.0;0.0} deg | Side +-{prevBurst.PeakYawDeg:0.0} | Kick {prevBurst.PeakKickBackMm:F0}mm",
                _mutedStyle!);
            cy += 16f;
        }

        // 3 Live mini-meters (Climb / Muzzle Flip / Rearward Kick)
        float thirdW = (cw - 16f) / 3f;
        DrawMiniMeter(lx, cy + 2f, thirdW, "Climb", Mathf.Clamp01((float)(Math.Abs(o.TorsoPitchDeg) / 12.0)), ColCyan, $"{o.TorsoPitchDeg:+0.0;-0.0;0.0}d");
        DrawMiniMeter(lx + thirdW + 8f, cy + 2f, thirdW, "Flip", Mathf.Clamp01((float)(Math.Abs(o.HandPitchDeg) / 6.0)), ColOrange, $"{o.HandPitchDeg:+0.0;-0.0;0.0}d");
        DrawMiniMeter(lx + (thirdW + 8f) * 2f, cy + 2f, thirdW, "Kick", Mathf.Clamp01((float)(Math.Max(0.0, o.HandPosZMeters * 1000.0) / 55.0)), ColYellow, $"{o.HandPosZMeters * 1000.0:F0}mm");
        cy += 21f;

        // 5. OPERATOR STATUS & CONTROL MODE FOOTER
        DrawRect(new Rect(lx, cy + 3f, cw, 1f), DividerColor);
        cy += 9f;

        string flags = string.Empty;
        bool hasPenalty = op.Moving || op.ArmInjured || op.Stamina < 0.35;
        if (op.Moving) flags += "  |  MOVING";
        if (op.ArmInjured) flags += "  |  ARM INJURED";
        if (op.Stamina < 0.35) flags += "  |  LOW STAMINA";

        GUIStyle stanceStyle = op.ArmInjured ? _dangerStyle! : (hasPenalty ? _warnStyle! : _labelStyle!);
        GUI.Label(new Rect(lx, cy, cw, 17f),
            $"Stance: {FormatStance(op.Stance)} | {(op.Ads ? "ADS" : "Point-Fire")} | Stamina {op.Stamina * 100:F0}%{flags}",
            stanceStyle);
        cy += 17f;

        string skillsText = (!op.EnableRecoilControl && !op.EnableWeaponSkill)
            ? "Skills: OFF"
            : $"Skills: RC {(op.EnableRecoilControl ? $"Lv{op.RecoilControlLevel}" : "OFF")} / Wpn {(op.EnableWeaponSkill ? $"Lv{op.WeaponSkillLevel}" : "OFF")}";
        bool customMults = HasCustomMultipliers(sim.Multipliers);
        string multTag = customMults ? "  |  [Custom F12 Mults]" : "";
        GUI.Label(new Rect(lx, cy, cw, 17f),
            $"Mode: {FormatPreset(RecoilSettings.AssistMode.Value)}  |  {skillsText}{multTag}",
            customMults ? _warnStyle! : _mutedStyle!);
        cy += 17f;

        // 6. OPTIONAL DEV TELEMETRY (only shown when VerboseLogging = ON in F12)
        if (showDev)
        {
            DrawRect(new Rect(lx, cy + 3f, cw, 1f), DividerColor);
            cy += 8f;
            var ax = RecoilController.Axes;
            GUI.Label(new Rect(lx, cy, cw, 15f),
                $"DEV SI: p_b={s.BulletImpulseNs:F2} + p_g={s.EffectiveGasImpulseNs:F2} = {s.TotalImpulseNs:F2} N*s | I_p={s.PitchInertia:F3} | BCG={s.BcgImpulseNs:F2}@{s.BcgBottomTimeS * 1000:F0}ms",
                _devStyle!);
            cy += 15f;
            GUI.Label(new Rect(lx, cy, cw, 15f),
                $"DEV RIG: Geo={d.GeometrySource} | L_muz={s.MuzzleDistM * 100:F1}cm | FOVScale={RecoilController.LastRibcageScale:F2} | Axes={AxisName(ax.PosKickAxis, ax.PosKickSign)}/{AxisName(ax.RotPitchAxis, ax.RotPitchSign)}/{AxisName(ax.RotYawAxis, ax.RotYawSign)}",
                _devStyle!);
        }
    }

    private static string BuildMuzzleSummary(in WeaponPhysicsSnapshot s, in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        string name = Trunc(d.MuzzleItemName, 20);
        if (s.ActiveMuzzleType == MuzzleType.Bare)
            return "Muzzle: Bare muzzle (no gas redirection)";

        if (s.ActiveMuzzleType == MuzzleType.FlashHider)
            return $"Muzzle: {name} (flash hider - minimal recoil cut)";

        if (s.ActiveMuzzleType == MuzzleType.Suppressor || s.ActiveMuzzleType == MuzzleType.FlowSuppressor)
        {
            string kind = s.ActiveMuzzleType == MuzzleType.FlowSuppressor ? "Flow Can" : "Suppressor";
            string wtNote = d.MuzzleWeightGrams >= 150 ? $", +{d.MuzzleWeightGrams}g front wt" : "";
            string bpNote = s.EffectiveBackpressure >= 0.20 ? ", +bolt snap" : ", low blowback";
            return $"Muzzle: {name} ({kind}: -{s.BrakeReductionPct:F0}% gas{wtNote}{bpNote})";
        }

        string deviceKind = s.ActiveMuzzleType == MuzzleType.MuzzleBrake ? "Brake" : "Comp";
        string compNote = s.CompTorqueNms > 0.004 ? " + downforce" : "";
        string lowGasNote = s.GasFraction < 0.14 ? " (low-gas round)" : "";
        return $"Muzzle: {name} ({deviceKind}: -{s.BrakeReductionPct:F0}% gas{compNote}{lowGasNote})";
    }

    private static string BuildStockGripSummary(in WeaponPhysicsSnapshot s, in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        string stockPart = Trunc(d.StockItemName, 20);
        string gripPart = d.ForegripItemName == "None"
            ? "No Foregrip"
            : Trunc(d.ForegripItemName, 18);
        return $"Rig: Stock [{stockPart}]  |  Grip [{gripPart}]";
    }

    private static string BuildCycleSummary(WeaponArchetype arch, in WeaponPhysicsSnapshot s, in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        if (s.BcgImpulseNs <= 0.05)
            return $"Cycle: {FormatAction(arch.Action)} (no heavy cycling bolt slam)";

        string feel = arch.Action switch
        {
            ActionType.StraightBlowback => "Heavy blowback bolt (snappy bounce)",
            ActionType.LongStrokePiston => "Long-stroke piston (distinct bolt kick)",
            ActionType.ShortStrokePiston => "Short-stroke piston (crisp cycle)",
            ActionType.DirectImpingement => "Lightweight DI bolt (smooth cycle)",
            ActionType.BalancedAction => "Counter-balanced piston (very flat cycle)",
            ActionType.DelayedBlowback => "Delayed blowback (smooth roller/radial cycle)",
            ActionType.RedirectedBolt => "Downward-redirected bolt (low muzzle rise)",
            ActionType.PistolTiltBarrel => "Fast handgun slide cycle",
            _ => "Cycling bolt carrier",
        };

        string modNote = string.Empty;
        if (d.HasAdjustableGasBlock)
            modNote += "  |  Adj. Gas Block";
        if (s.EffectiveBackpressure >= 0.20)
            modNote += $"  |  Can BP +{s.EffectiveBackpressure * 45:F0}%";

        return $"Cycle: {feel}{modNote}";
    }

    private static bool HasCustomMultipliers(AdvancedMultipliers m)
    {
        return Math.Abs(m.GlobalRecoilScale - 1.0) > 0.01
            || Math.Abs(m.VerticalClimbScale - 1.0) > 0.01
            || Math.Abs(m.HorizontalYawScale - 1.0) > 0.01
            || Math.Abs(m.KickBackZScale - 1.0) > 0.01
            || Math.Abs(m.CheekShockScale - 1.0) > 0.01
            || Math.Abs(m.BcgImpulseScale - 1.0) > 0.01
            || Math.Abs(m.MuzzleBrakeScale - 1.0) > 0.01
            || Math.Abs(m.CompensatorScale - 1.0) > 0.01
            || Math.Abs(m.SuppressorBackpressureScale - 1.0) > 0.01
            || Math.Abs(m.StockCouplingScale - 1.0) > 0.01
            || Math.Abs(m.ForegripLeverageScale - 1.0) > 0.01;
    }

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
        const float barW = 112f;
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
        const float lblW = 36f;
        const float valW = 38f;
        float barW = Math.Max(20f, w - lblW - valW - 4f);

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
        ActionType.RedirectedBolt => "Redirected Bolt (V-System)",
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

    private static string FormatPreset(AssistPreset p) => p switch
    {
        AssistPreset.PurePhysicsCS => "PurePhysicsCS (Manual)",
        AssistPreset.Hybrid => "Hybrid Assist",
        AssistPreset.TarkovAssist => "Tarkov Assist",
        _ => "Custom Assists",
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
        if (_whiteTex != null)
            return;

        _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
        };
        _whiteTex.SetPixel(0, 0, Color.white);
        _whiteTex.Apply();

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
