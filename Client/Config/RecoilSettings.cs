using System;
using BepInEx.Configuration;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Config;

internal static class RecoilSettings
{
    private static bool _suppressPresetCallback;

    // 01. General
    public static ConfigEntry<bool> Enabled = null!;
    public static ConfigEntry<AssistPreset> AssistMode = null!;
    public static ConfigEntry<bool> ShowDebugHud = null!;
    public static ConfigEntry<KeyboardShortcut> DebugHudHotkey = null!;

    // 02. Game Assists (Uncoupled)
    public static ConfigEntry<float> AutoRecovery = null!;
    public static ConfigEntry<float> InBurstAutoComp = null!;
    public static ConfigEntry<float> CameraClimbScale = null!;
    public static ConfigEntry<bool> CompensationAware = null!;

    // 03. Operator & Skills
    public static ConfigEntry<bool> EnableRecoilControlSkill = null!;
    public static ConfigEntry<bool> EnableWeaponSkill = null!;
    public static ConfigEntry<float> TorsoCompliance = null!;

    // 04. Advanced Multipliers (IsAdvanced = true)
    public static ConfigEntry<float> GlobalRecoilScale = null!;
    public static ConfigEntry<float> VerticalClimbScale = null!;
    public static ConfigEntry<float> HorizontalYawScale = null!;
    public static ConfigEntry<float> KickBackZScale = null!;
    public static ConfigEntry<float> CameraPunchScale = null!;
    public static ConfigEntry<float> BcgImpulseScale = null!;
    public static ConfigEntry<float> MuzzleBrakeScale = null!;
    public static ConfigEntry<float> CompensatorScale = null!;
    public static ConfigEntry<float> SuppressorBackpressureScale = null!;
    public static ConfigEntry<float> StockCouplingScale = null!;
    public static ConfigEntry<float> ForegripLeverageScale = null!;
    public static ConfigEntry<float> WeaponCustomizerInfluence = null!;

    // 05. Diagnostics (IsAdvanced = true)
    public static ConfigEntry<float> DebugHudX = null!;
    public static ConfigEntry<float> DebugHudY = null!;
    public static ConfigEntry<bool> VerboseLogging = null!;

    public static event Action? OnSettingsChanged;

    public static void Init(ConfigFile config)
    {
        const string secGen = "01. General";
        const string secAssist = "02. Game Assists (Uncoupled)";
        const string secOp = "03. Operator & Skills";
        const string secAdv = "04. Advanced Multipliers";
        const string secDiag = "05. Diagnostics";

        Enabled = config.Bind(secGen, "Enable Mod", true, new ConfigDescription(
            "Enable Physically Accurate Recoil for the local player (AI bots always use vanilla). Toggle off live in Hideout for instant A/B comparison.",
            null, new ConfigurationManagerAttributes { Order = 100 }));

        AssistMode = config.Bind(secGen, "Control Preset", AssistPreset.PurePhysicsCS, new ConfigDescription(
            "PurePhysicsCS: 0% auto-recovery, 0% in-burst auto-comp, 100% physical climb (manual CS-style control). Hybrid: mild recovery + auto-comp. TarkovAssist: stronger camera stabilization.",
            null, new ConfigurationManagerAttributes { Order = 90 }));

        ShowDebugHud = config.Bind(secGen, "Show Physics Debug HUD", false, new ConfigDescription(
            "Display live synthesized SI weapon telemetry (mass, inertia, bullet/gas impulse, muzzle brake/comp, stock coupling, WeaponCustomizer offsets, live angles).",
            null, new ConfigurationManagerAttributes { Order = 80 }));

        DebugHudHotkey = config.Bind(secGen, "Debug HUD Toggle Hotkey", new KeyboardShortcut(KeyCode.F8), new ConfigDescription(
            "Keybind to toggle the live SI physics Debug HUD on/off in-game.",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        // 02. Game Assists (Uncoupled)
        AutoRecovery = config.Bind(secAssist, "Auto-Recovery", 0.0f, new ConfigDescription(
            "Post-burst camera spring return toward pre-burst aim (0% = Pure CS, never pulls aim back down automatically).",
            new AcceptableValueRange<float>(0.0f, 1.0f), new ConfigurationManagerAttributes { Order = 100, ShowRangeAsPercent = true }));

        InBurstAutoComp = config.Bind(secAssist, "In-Burst Auto-Compensation", 0.0f, new ConfigDescription(
            "Delayed sustained-fire stabilization assist after human reaction delay (0% = pure manual spray; 0% effect on first shot).",
            new AcceptableValueRange<float>(0.0f, 1.0f), new ConfigurationManagerAttributes { Order = 90, ShowRangeAsPercent = true }));

        CameraClimbScale = config.Bind(secAssist, "Camera Climb Transfer", 1.0f, new ConfigDescription(
            "Fraction of physical torso climb that moves the camera vs staying on the weapon model (100% = full physical transfer, 100% raw mouse input).",
            new AcceptableValueRange<float>(0.0f, 1.0f), new ConfigurationManagerAttributes { Order = 80, ShowRangeAsPercent = true }));

        CompensationAware = config.Bind(secAssist, "Compensation-Aware Mouse Control", true, new ConfigDescription(
            "Manual mouse pull-down unwinds torso climb and recovery queue directly, preventing floor-snap and gun-vs-camera split.",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        // 03. Operator & Skills
        EnableRecoilControlSkill = config.Bind(secOp, "Enable RecoilControl Skill", false, new ConfigDescription(
            "OFF (default): locks RecoilControl factors to neutral 1.0x / 150ms baseline. ON: scales horizontal discipline, reaction delay, and torso bracing with your EFT RecoilControl skill level.",
            null, new ConfigurationManagerAttributes { Order = 100 }));

        EnableWeaponSkill = config.Bind(secOp, "Enable Weapon Skill", false, new ConfigDescription(
            "OFF (default): locks Weapon Skill factors to neutral 1.0x / +0 Ergo baseline. ON: scales grip stiffness, bonus ergonomics, and recovery with your EFT weapon class skill level.",
            null, new ConfigurationManagerAttributes { Order = 90 }));

        TorsoCompliance = config.Bind(secOp, "Torso Compliance", 1.0f, new ConfigDescription(
            "Physical upper-body compliance (0.5x = stiff aggressive lean-in, 1.0x = realistic trained baseline, 1.5x = loose upright stance).",
            new AcceptableValueRange<float>(0.5f, 1.5f), new ConfigurationManagerAttributes { Order = 80 }));

        // 04. Advanced Multipliers
        GlobalRecoilScale = config.Bind(secAdv, "Global Recoil Multiplier", 1.0f, new ConfigDescription(
            "Master multiplier on total physical recoil impulse (affects pitch, yaw, kickback, and BCG proportionally).",
            new AcceptableValueRange<float>(0.1f, 3.0f), new ConfigurationManagerAttributes { Order = 120, IsAdvanced = true }));

        VerticalClimbScale = config.Bind(secAdv, "Vertical Climb Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on vertical muzzle rise / pitch torque.",
            new AcceptableValueRange<float>(0.1f, 3.0f), new ConfigurationManagerAttributes { Order = 110, IsAdvanced = true }));

        HorizontalYawScale = config.Bind(secAdv, "Horizontal Yaw Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on horizontal recoil / yaw torque and shoulder lateral bias.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 100, IsAdvanced = true }));

        KickBackZScale = config.Bind(secAdv, "Rearward Kickback (Z) Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on rearward gun push into shoulder and optic eye-relief shift.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 90, IsAdvanced = true }));

        CameraPunchScale = config.Bind(secAdv, "Camera Punch (Cheek Shock) Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on transient cheek-weld / muzzle-blast camera jolt (0.0 = completely disable transient camera punch).",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 80, IsAdvanced = true }));

        BcgImpulseScale = config.Bind(secAdv, "Bolt Carrier (Stage 2/3) Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on reciprocating bolt carrier bottom-out and battery-slam impulse.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 70, IsAdvanced = true }));

        MuzzleBrakeScale = config.Bind(secAdv, "Muzzle Brake Efficiency Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on propellant-gas redirection by muzzle brakes, compensators, and suppressors.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 60, IsAdvanced = true }));

        CompensatorScale = config.Bind(secAdv, "Compensator Downforce Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on upward-venting gas port downward torque for compensators and brakes.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 50, IsAdvanced = true }));

        SuppressorBackpressureScale = config.Bind(secAdv, "Suppressor Backpressure Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on extra BCG cyclic drive caused by suppressor gas backpressure.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 40, IsAdvanced = true }));

        StockCouplingScale = config.Bind(secAdv, "Stock Coupling Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on buttstock-to-shoulder coupling stiffness.",
            new AcceptableValueRange<float>(0.2f, 2.0f), new ConfigurationManagerAttributes { Order = 30, IsAdvanced = true }));

        ForegripLeverageScale = config.Bind(secAdv, "Foregrip & Support-Hand Leverage Multiplier", 1.0f, new ConfigDescription(
            "Multiplier on support-hand reach and foregrip rotational leverage.",
            new AcceptableValueRange<float>(0.2f, 2.5f), new ConfigurationManagerAttributes { Order = 20, IsAdvanced = true }));

        WeaponCustomizerInfluence = config.Bind(secAdv, "WeaponCustomizer Position Influence", 1.0f, new ConfigDescription(
            "How strongly custom foregrip and stock bone positions from com.tyfon.weaponcustomizer affect leverage, inertia, and bore-axis offset (0 = ignore).",
            new AcceptableValueRange<float>(0.0f, 1.5f), new ConfigurationManagerAttributes { Order = 10, IsAdvanced = true }));

        // 05. Diagnostics
        DebugHudX = config.Bind(secDiag, "Debug HUD X Position", 16f, new ConfigDescription(
            "Screen X offset in pixels for the Debug HUD.",
            new AcceptableValueRange<float>(0f, 3840f), new ConfigurationManagerAttributes { Order = 30, IsAdvanced = true }));

        DebugHudY = config.Bind(secDiag, "Debug HUD Y Position", 16f, new ConfigDescription(
            "Screen Y offset in pixels for the Debug HUD.",
            new AcceptableValueRange<float>(0f, 2160f), new ConfigurationManagerAttributes { Order = 20, IsAdvanced = true }));

        VerboseLogging = config.Bind(secDiag, "Verbose Synthesis Logging", false, new ConfigDescription(
            "Log synthesized weapon physics and detected EFT axis mappings to BepInEx LogOutput.log on every weapon equip.",
            null, new ConfigurationManagerAttributes { Order = 10, IsAdvanced = true }));

        WireEvents();
    }

    private static void WireEvents()
    {
        AssistMode.SettingChanged += (_, _) =>
        {
            if (_suppressPresetCallback) return;
            _suppressPresetCallback = true;
            try
            {
                switch (AssistMode.Value)
                {
                    case AssistPreset.PurePhysicsCS:
                        AutoRecovery.Value = 0.0f;
                        InBurstAutoComp.Value = 0.0f;
                        CameraClimbScale.Value = 1.0f;
                        break;
                    case AssistPreset.Hybrid:
                        AutoRecovery.Value = 0.50f;
                        InBurstAutoComp.Value = 0.30f;
                        CameraClimbScale.Value = 1.0f;
                        break;
                    case AssistPreset.TarkovAssist:
                        AutoRecovery.Value = 0.85f;
                        InBurstAutoComp.Value = 0.75f;
                        CameraClimbScale.Value = 0.75f;
                        break;
                }
            }
            finally
            {
                _suppressPresetCallback = false;
            }
            NotifyChanged();
        };

        void OnAssistSliderChanged(object sender, EventArgs e)
        {
            if (!_suppressPresetCallback)
            {
                _suppressPresetCallback = true;
                try { AssistMode.Value = AssistPreset.Custom; }
                finally { _suppressPresetCallback = false; }
            }
            NotifyChanged();
        }

        AutoRecovery.SettingChanged += OnAssistSliderChanged;
        InBurstAutoComp.SettingChanged += OnAssistSliderChanged;
        CameraClimbScale.SettingChanged += OnAssistSliderChanged;

        static void Watch<T>(ConfigEntry<T> entry) => entry.SettingChanged += (_, _) => NotifyChanged();

        Watch(Enabled);
        Watch(CompensationAware);
        Watch(EnableRecoilControlSkill);
        Watch(EnableWeaponSkill);
        Watch(TorsoCompliance);
        Watch(GlobalRecoilScale);
        Watch(VerticalClimbScale);
        Watch(HorizontalYawScale);
        Watch(KickBackZScale);
        Watch(CameraPunchScale);
        Watch(BcgImpulseScale);
        Watch(MuzzleBrakeScale);
        Watch(CompensatorScale);
        Watch(SuppressorBackpressureScale);
        Watch(StockCouplingScale);
        Watch(ForegripLeverageScale);
        Watch(WeaponCustomizerInfluence);
    }

    private static void NotifyChanged()
    {
        try { OnSettingsChanged?.Invoke(); }
        catch { /* never throw from BepInEx settings UI */ }
    }

    public static void SyncTo(RecoilSimulator sim)
    {
        sim.Assists.AutoRecovery = AutoRecovery.Value;
        sim.Assists.InBurstAutoComp = InBurstAutoComp.Value;
        sim.Assists.CameraClimbScale = CameraClimbScale.Value;
        sim.Assists.CompensationAware = CompensationAware.Value;

        sim.Operator.EnableRecoilControl = EnableRecoilControlSkill.Value;
        sim.Operator.EnableWeaponSkill = EnableWeaponSkill.Value;
        sim.Operator.TorsoCompliance = TorsoCompliance.Value;

        sim.Multipliers.GlobalRecoilScale = GlobalRecoilScale.Value;
        sim.Multipliers.VerticalClimbScale = VerticalClimbScale.Value;
        sim.Multipliers.HorizontalYawScale = HorizontalYawScale.Value;
        sim.Multipliers.KickBackZScale = KickBackZScale.Value;
        sim.Multipliers.CheekShockScale = CameraPunchScale.Value;
        sim.Multipliers.BcgImpulseScale = BcgImpulseScale.Value;
        sim.Multipliers.MuzzleBrakeScale = MuzzleBrakeScale.Value;
        sim.Multipliers.CompensatorScale = CompensatorScale.Value;
        sim.Multipliers.SuppressorBackpressureScale = SuppressorBackpressureScale.Value;
        sim.Multipliers.StockCouplingScale = StockCouplingScale.Value;
        sim.Multipliers.ForegripLeverageScale = ForegripLeverageScale.Value;
        sim.Multipliers.WeaponCustomizerInfluence = WeaponCustomizerInfluence.Value;
    }
}
