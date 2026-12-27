using System;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.UI;

/// <summary>
/// Lightweight toggleable IMGUI overlay showing synthesized SI physics parameters,
/// attachment attribution (including WeaponCustomizer deltas), and live recoil telemetry.
/// </summary>
internal static class PhysicsDebugHud
{
    private static GUIStyle? _boxStyle;
    private static GUIStyle? _headerStyle;
    private static GUIStyle? _textStyle;
    private static Texture2D? _bgTex;

    public static void Draw()
    {
        if (!RecoilSettings.ShowDebugHud.Value)
            return;

        EnsureStyles();

        float uiScale = Mathf.Clamp(Screen.height / 1080f, 0.85f, 2.0f);
        float virtW = Screen.width / uiScale;
        float virtH = Screen.height / uiScale;

        bool active = RecoilController.IsActive;
        bool hasWc = active && (RecoilController.LastDiag.UsedWeaponCustomizerStock || RecoilController.LastDiag.UsedWeaponCustomizerGrip);
        int lineCount = active ? (hasWc ? 18 : 17) : 2;
        const float lh = 17f;
        const float boxW = 430f;
        float boxH = 18f + lineCount * lh;

        float x = Mathf.Clamp(RecoilSettings.DebugHudX.Value / uiScale, 4f, Math.Max(4f, virtW - boxW - 4f));
        float y = Mathf.Clamp(RecoilSettings.DebugHudY.Value / uiScale, 4f, Math.Max(4f, virtH - boxH - 4f));
        var rect = new Rect(x, y, boxW, boxH);

        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
        try
        {
            DrawContents(rect, active, x, y, boxW, lh);
        }
        finally
        {
            GUI.matrix = prevMatrix;
        }
    }

    private static void DrawContents(Rect rect, bool active, float x, float y, float boxW, float lh)
    {
        GUI.Box(rect, GUIContent.none, _boxStyle!);

        float cy = y + 8f;
        float lx = x + 10f;
        float w = boxW - 20f;

        string status = !RecoilSettings.Enabled.Value
            ? "DISABLED (Vanilla Recoil)"
            : (RecoilController.IsLatchedOff
                ? "SAFETY LATCHED OFF (Vanilla)"
                : (RecoilController.IsBypassed ? $"BYPASS ({RecoilController.BypassReason})" : "ACTIVE"));

        GUI.Label(new Rect(lx, cy, w, lh + 2f), $"Physically Accurate Recoil  [{status}]", _headerStyle!);
        cy += lh + 4f;

        if (!RecoilController.IsActive)
        {
            GUI.Label(new Rect(lx, cy, w, lh), $"Preset: {RecoilSettings.AssistMode.Value} | WC Bridge: {(WeaponCustomizerBridge.IsAvailable ? "Detected" : "Not found")}", _textStyle!);
            return;
        }

        RecoilSimulator sim = RecoilController.Sim;
        WeaponPhysicsSnapshot s = sim.Snapshot;
        SimOutput o = RecoilController.LastOutput;
        var d = RecoilController.LastDiag;
        var op = sim.Operator;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Weapon: {sim.Archetype.Name} | {sim.Archetype.Action}{(sim.Archetype.IsFallbackArchetype ? " (FALLBACK)" : "")}", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Ammo: {sim.Ammo.Name} | Ejecta: {sim.Ammo.ComputeTotalEjectaKg() * 1000.0:F1}g @ {s.ActualVelocityMps:F0} m/s", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Mass M(t): {s.WeaponMassKg:F2} kg | I_pitch: {s.PitchInertia:F3} kg*m^2 | Ergo: {sim.Mods.TotalErgonomics:F0}", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Impulse: p_b={s.BulletImpulseNs:F2} + p_g={s.EffectiveGasImpulseNs:F2} ({s.GasFraction * 100:F0}%) = {s.TotalImpulseNs:F2} N*s", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Muzzle: {d.MuzzleLabel} | Brake -{s.BrakeReductionPct:F1}% | Comp {s.CompTorqueNms:F4} N*m*s | BP {s.EffectiveBackpressure:F2}", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"BCG S2: {s.BcgImpulseNs:F2} N*s @ {s.BcgBottomTimeS * 1000:F0}ms | Free E_r: {s.FreeRecoilEnergyJ:F1} J", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Stock: {d.StockLabel} | Coup: {s.StockCoupling * 100:F0}% | Bore Lever h: {s.BoreOffsetM * 1000:F1} mm", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Geo: {d.GeometrySource} | L_muz: {s.MuzzleDistM * 100:F1}cm | Reach: {s.EffectiveHandguardReachM * 100:F1}cm ({s.HandLeverage:F2}x)", _textStyle!);
        cy += lh;

        if (d.UsedWeaponCustomizerStock || d.UsedWeaponCustomizerGrip)
        {
            GUI.Label(new Rect(lx, cy, w, lh),
                $"WC Deltas: Stock dAxial={s.AppliedStockAxialDeltaM * 100:+0.0;-0.0;0.0}cm dVert={s.AppliedStockVerticalDeltaM * 1000:+0.0;-0.0;0.0}mm | Grip={(d.UsedWeaponCustomizerGrip ? "Custom" : "Std")}", _textStyle!);
            cy += lh;
        }

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Stance: {op.Stance} | ADS:{(op.Ads ? "Y" : "N")} Move:{(op.Moving ? "Y" : "N")} Inj:{(op.ArmInjured ? "Y" : "N")} Stam:{op.Stamina * 100:F0}%", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Skills: RC={(op.EnableRecoilControl ? $"Lv{op.RecoilControlLevel}" : "OFF")} | WS={(op.EnableWeaponSkill ? $"Lv{op.WeaponSkillLevel}" : "OFF")} | Preset: {RecoilSettings.AssistMode.Value}", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Assists: Rec={sim.Assists.AutoRecovery * 100:F0}% AutoComp={sim.Assists.InBurstAutoComp * 100:F0}% CamScale={sim.Assists.CameraClimbScale * 100:F0}%", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Mults: Glob={sim.Multipliers.GlobalRecoilScale:F2}x V={sim.Multipliers.VerticalClimbScale:F2}x H={sim.Multipliers.HorizontalYawScale:F2}x Punch={sim.Multipliers.CheekShockScale:F2}x", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Hand: P={o.HandPitchDeg:+0.00;-0.00} Y={o.HandYawDeg:+0.00;-0.00} R={o.HandRollDeg:+0.00;-0.00} Z={o.HandPosZMeters * 1000:F1}mm", _textStyle!);
        cy += lh;

        GUI.Label(new Rect(lx, cy, w, lh),
            $"Torso: P={o.TorsoPitchDeg:+0.00;-0.00} Uncomp={o.UncompPitchDeg:+0.00;-0.00} Shock={o.CheekShockDeg:+0.00;-0.00} Pulses={sim.ActivePulseCount}", _textStyle!);
        cy += lh;

        var ax = RecoilController.Axes;
        GUI.Label(new Rect(lx, cy, w, lh),
            $"Axes({(ax.DerivedFromPrefab ? "Prefab" : "Def")}): Pos={AxisName(ax.PosKickAxis, ax.PosKickSign)} P={AxisName(ax.RotPitchAxis, ax.RotPitchSign)} Y={AxisName(ax.RotYawAxis, ax.RotYawSign)} Cam={AxisName(ax.CamShockAxis, ax.CamShockSign)}", _textStyle!);
    }

    private static string AxisName(int axis, float sign)
    {
        char c = axis == 0 ? 'X' : (axis == 1 ? 'Y' : 'Z');
        return (sign < 0f ? "-" : "+") + c;
    }

    private static void EnsureStyles()
    {
        if (_boxStyle != null)
            return;

        _bgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        _bgTex.SetPixel(0, 0, new Color(0.06f, 0.08f, 0.12f, 0.84f));
        _bgTex.Apply();

        _boxStyle = new GUIStyle(GUI.skin.box);
        _boxStyle.normal.background = _bgTex;

        _headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
        };
        _headerStyle.normal.textColor = new Color(0.95f, 0.72f, 0.25f, 1f);

        _textStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
        };
        _textStyle.normal.textColor = new Color(0.88f, 0.93f, 0.98f, 1f);
    }
}
