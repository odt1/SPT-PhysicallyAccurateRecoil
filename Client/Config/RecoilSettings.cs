using System;
using BepInEx.Configuration;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Config;

internal static class RecoilSettings
{
    private static ConfigFile? _config;
    private static bool _suppressPresetCallback;
    private static bool _suppressNotify;

    // 01. General
    public static ConfigEntry<bool> Enabled = null!;
    public static ConfigEntry<AssistPreset> AssistMode = null!;
    public static ConfigEntry<float> PartParityScale = null!;
    public static ConfigEntry<bool> ShowDebugHud = null!;
    public static ConfigEntry<bool> ShowRecoilVisualizer = null!;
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
    public static ConfigEntry<bool> DisableVanillaLaserHipfireMagic = null!;
    public static ConfigEntry<bool> EnablePhysicsHandling = null!;
    public static ConfigEntry<float> HandlingInertiaScale = null!;
    public static ConfigEntry<float> MassSwingSwayScale = null!;
    public static ConfigEntry<bool> EnablePhysicsArmStamina = null!;
    public static ConfigEntry<float> AdsStaminaHoldScale = null!;
    public static ConfigEntry<float> DynamicFiringStaminaDrain = null!;
    public static ConfigEntry<float> FiringStaminaSoftFloor = null!;
    public static ConfigEntry<bool> EnableRecoilWalkDrag = null!;
    public static ConfigEntry<float> RecoilWalkDragScale = null!;

    // 06. Advanced Multipliers (IsAdvanced = true, orthogonal physics dials)
    public static ConfigEntry<float> GlobalRecoilScale = null!;
    public static ConfigEntry<float> VerticalClimbScale = null!;
    public static ConfigEntry<float> HorizontalYawScale = null!;
    public static ConfigEntry<float> KickBackZScale = null!;
    public static ConfigEntry<float> CameraPunchScale = null!;
    public static ConfigEntry<float> BcgImpulseScale = null!;
    public static ConfigEntry<float> MuzzleBrakeScale = null!;
    public static ConfigEntry<float> SuppressorBackpressureScale = null!;
    public static ConfigEntry<float> StockCouplingScale = null!;
    public static ConfigEntry<float> ForegripLeverageScale = null!;
    public static ConfigEntry<float> GripPoseInfluence = null!;
    public static ConfigEntry<float> WeaponCustomizerInfluence = null!;
    public static ConfigEntry<float> HorizontalJitterScale = null!;
    public static ConfigEntry<float> ShoulderDriftScale = null!;
    public static ConfigEntry<float> StandingBalanceScale = null!;
    public static ConfigEntry<float> SupportArmBiomechScale = null!;
    public static ConfigEntry<float> StanceBonusScale = null!;
    public static ConfigEntry<float> HipfirePenaltyScale = null!;
    public static ConfigEntry<float> MovementPenaltyScale = null!;

    // 05. In-Game Weapon UI & X-Ray (non-advanced so regular players see it right away)
    public static ConfigEntry<bool> ReworkWeaponUi = null!;
    public static ConfigEntry<RecoilUiFormat> UiRecoilFormat = null!;
    public static ConfigEntry<bool> ShowExpandedPhysicsBars = null!;
    public static ConfigEntry<bool> ShowModdingSprayPreview = null!;
    public static ConfigEntry<bool> ShowAttachmentRoles = null!;
    public static ConfigEntry<bool> Show3DPhysicsXRay = null!;
    public static ConfigEntry<bool> ShowMainCameraXRay = null!;
    public static ConfigEntry<bool> XRayShowInspectButton = null!;
    public static ConfigEntry<KeyboardShortcut> Toggle3DXRayHotkey = null!;
    public static ConfigEntry<float> XRayUiScale = null!;
    public static ConfigEntry<bool> XRayCompactMode = null!;
    public static ConfigEntry<bool> XRayAnimate = null!;
    public static ConfigEntry<bool> XRayShowBoreAxis = null!;
    public static ConfigEntry<bool> XRayShowHandGuides = null!;
    public static ConfigEntry<bool> XRayShowForces = null!;
    public static ConfigEntry<bool> XRayShowBcg = null!;
    public static ConfigEntry<bool> XRayShowCom = null!;
    public static ConfigEntry<bool> XRayShowParts = null!;
    public static ConfigEntry<bool> XRayShowHands = null!;

    // 08. Diagnostics (IsAdvanced = true)
    public static ConfigEntry<float> DebugHudX = null!;
    public static ConfigEntry<float> DebugHudY = null!;
    public static ConfigEntry<bool> VerboseLogging = null!;

    public static event Action? OnSettingsChanged;

    public static void Init(ConfigFile config)
    {
        _config = config;
        const string secGen = "01. General";
        const string secAssist = "02. Game Assists (Uncoupled)";
        const string secHandle = "03. Handling, Stamina & Movement";
        const string secOp = "04. Operator & Skills";
        const string secUi = "05. In-Game Weapon UI & X-Ray";
        const string secAdv = "06. Advanced Multipliers";
        const string secDiag = "08. Diagnostics";

        // 01. General
        Enabled = config.Bind(secGen, "Enable Mod", true, new ConfigDescription(
            "Turns the physics recoil system on/off for you only (AI bots stay vanilla). Toggle live in the Hideout to compare against BSG recoil immediately.",
            null, new ConfigurationManagerAttributes { Order = 100 }));

        AssistMode = config.Bind(secGen, "Control Preset", AssistPreset.PurePhysicsCS, new ConfigDescription(
            "[Gameplay Assist] Quick presets for the camera/input helpers below. PurePhysicsCS = 100% manual mouse pull-down like CS (no game-driven recovery). Hybrid = mild help. TarkovAssist = closer to BSG's automatic stabilization.",
            null, new ConfigurationManagerAttributes { Order = 90 }));

        PartParityScale = config.Bind(secGen, "BSG Part Stat Influence", 1.0f, new ConfigDescription(
            "[Gameplay / Realism Blend] Controls how much BSG attachment stat tiers (stocks, foregrips, handguards, pistol grips, upper receivers) bleed into the physics simulation for gunbuilding diversity. 0% = Pure Physical Sim (mass, inertia, geometry, gas, buttpads, hydraulic buffers, grip style only). 100% = Balanced Tarkov Parity (default). 150% = Strong RPG progression.",
            new AcceptableValueRange<float>(0.0f, 1.5f), new ConfigurationManagerAttributes { Order = 85, ShowRangeAsPercent = true }));

        ShowDebugHud = config.Bind(secGen, "Show Physics Debug HUD", false, new ConfigDescription(
            "[Visual Only] Shows a live gun-physics card on screen (kick energy, muzzle flip, stock lock, attachment effects, WeaponCustomizer offsets, and A/B last-burst comparison). Handy in the Hideout.",
            null, new ConfigurationManagerAttributes { Order = 80 }));

        ShowRecoilVisualizer = config.Bind(secGen, "Show Recoil Visualizer in HUD", true, new ConfigDescription(
            "[Visual Only] Adds the live 2D recoil path plot, mouse pull-down / side-stroke meters, assist pull-back readouts, and active skill / stance modifier panel inside the Alt+F8 Debug HUD.",
            null, new ConfigurationManagerAttributes { Order = 75 }));

        DebugHudHotkey = config.Bind(secGen, "Debug HUD Toggle Hotkey", new KeyboardShortcut(KeyCode.F8, KeyCode.LeftAlt), new ConfigDescription(
            "Hotkey to toggle the Physics Debug HUD on/off without opening F12 (default Alt+F8 so it never collides with FIKA's F8 ExtractKey).",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        config.Bind(secGen, "Reset All Settings", string.Empty, new ConfigDescription(
            "Restores every Physically Accurate Recoil slider, toggle, and filter back to its shipped default.",
            null, new ConfigurationManagerAttributes
            {
                Order = 10,
                HideDefaultButton = true,
                CustomDrawer = _ =>
                {
                    if (GUILayout.Button("Reset All PAR Settings to Defaults", GUILayout.ExpandWidth(true)))
                    {
                        ResetAllToDefaults();
                    }
                },
            }));

        // 02. Game Assists (Uncoupled)
        AutoRecovery = config.Bind(secAssist, "Auto-Recovery", 0.0f, new ConfigDescription(
            "[Gameplay Assist] Pulls your aim back down after you stop firing. BSG always does this; we default to 0% so your aim stays where the recoil actually pushed it. Raise this if you prefer Tarkov's automatic re-centering.",
            new AcceptableValueRange<float>(0.0f, 1.0f), new ConfigurationManagerAttributes { Order = 100, ShowRangeAsPercent = true }));

        InBurstAutoComp = config.Bind(secAssist, "In-Burst Auto-Compensation", 0.0f, new ConfigDescription(
            "[Gameplay Assist] Simulates your PMC automatically pulling down during sustained full-auto (after human reaction delay; never touches Shot 1). BSG heavily auto-compensates sprays; we default to 0% for pure manual control.",
            new AcceptableValueRange<float>(0.0f, 1.0f), new ConfigurationManagerAttributes { Order = 90, ShowRangeAsPercent = true }));

        CameraClimbScale = config.Bind(secAssist, "Camera Climb Transfer", 1.0f, new ConfigDescription(
            "[Visual / Input Split] Splits climb between moving your camera vs tilting the gun model in your hands (bullets always go where the muzzle points either way). 100% = full camera climb and 100% raw mouse input. Lower it if camera movement feels too bumpy.",
            new AcceptableValueRange<float>(0.0f, 1.0f), new ConfigurationManagerAttributes { Order = 80, ShowRangeAsPercent = true }));

        CompensationAware = config.Bind(secAssist, "Compensation-Aware Mouse Control", true, new ConfigDescription(
            "[Gameplay Assist] When you manually pull down, this cancels the auto-recovery buffer so letting go of the trigger never yanks your aim into the floor (and keeps gun & camera aligned when Camera Climb Transfer < 100%). Leave ON.",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        // 03. Handling, Stamina & Movement
        EnablePhysicsHandling = config.Bind(secHandle, "Enable Physics Handling & 3D Sway", true, new ConfigDescription(
            "[Physics Overhaul] ON (default) drives ADS speed, aim-in sway, and pan/roll overshoot from true 3D rotational inertia, shoulder cantilever torque, and top-heavy CoM (e.g. an 8 kg sniper with stacked optics handles far heavier than a 3.8 kg carbine at the same Ergo). Leaves raw Gunsmith Ergonomics untouched.",
            null, new ConfigurationManagerAttributes { Order = 100 }));

        HandlingInertiaScale = config.Bind(secHandle, "Handling Inertia Scale (ADS Speed)", 1.0f, new ConfigDescription(
            "[Physics Scale] How strongly weapon mass, rotational inertia, and front balance slow down ADS snap speed on heavy/nose-heavy builds (1.0 = realistic default; 0.0 = vanilla ADS speed).",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 90 }));

        MassSwingSwayScale = config.Bind(secHandle, "3D Mass Swing & Roll Sway Scale", 1.0f, new ConfigDescription(
            "[Physics Scale] How strongly 3D attachment mass placement (high optic stacks, heavy suppressors, side lights) increases turn swing, roll cant overshoot, and aim-in settle sway. Lower below-bore mass acts as a keel to calm roll.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 80 }));

        EnablePhysicsArmStamina = config.Bind(secHandle, "Enable Physics Arm Stamina", true, new ConfigDescription(
            "[Physics Overhaul] ON (default) replaces BSG's flat sqrt(weight) ADS drain with shoulder cantilever torque + top-heavy roll holding effort (~20 s standing ADS for an 11.5 kg PKM, ~55 s for a 3.8 kg M4A1 at Strength 0, minimal mounted/bipod/prone) plus dynamic firing recoil energy drain.",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        AdsStaminaHoldScale = config.Bind(secHandle, "ADS Holding Stamina Scale", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales static arm stamina drain while holding ADS (1.0 = ~20 s standing on PKM, ~55 s on M4A1 at Strength 0; Strength skill, arm injuries, crouch, prone, mount, and bipod still apply natively).",
            new AcceptableValueRange<float>(0.2f, 2.5f), new ConfigurationManagerAttributes { Order = 60 }));

        DynamicFiringStaminaDrain = config.Bind(secHandle, "Dynamic Firing Stamina Drain", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales arm stamina consumed per shot from absorbing recoil energy and torque offhand (tiny on 5.56/9mm, noticeable on mag-dumping heavy LMGs/battle rifles or .338/12g standing; minimal mounted/bipod). Protected by a soft floor so firing never kicks you out of ADS mid-spray; set 0 to disable firing drain.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 50 }));

        FiringStaminaSoftFloor = config.Bind(secHandle, "Firing Stamina Soft Floor", 0.10f, new ConfigDescription(
            "[Gameplay Guard] Minimum arm stamina reserve protected from Dynamic Firing Stamina Drain so spraying a mag fatigues your arms without abruptly kicking you out of ADS mid-burst.",
            new AcceptableValueRange<float>(0.0f, 0.30f), new ConfigurationManagerAttributes { Order = 45, IsAdvanced = true, ShowRangeAsPercent = true }));

        EnableRecoilWalkDrag = config.Bind(secHandle, "Recoil Counters Forward Walk", true, new ConfigDescription(
            "[Physics Overhaul] ON (default) applies physical rearward recoil impulse pushback against forward walking velocity while firing (most noticeable dumping heavy LMGs and battle rifles; never pushes stationary players into walls or speeds up backpedaling). Backpedal and strafe recoil penalties are controlled separately by Movement Recoil Penalty Scale.",
            null, new ConfigurationManagerAttributes { Order = 40 }));

        RecoilWalkDragScale = config.Bind(secHandle, "Recoil Forward-Walk Drag Scale", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales how strongly sustained firing thrust slows forward walking along your aim direction (never pushes stationary players into walls or speeds up backpedaling; 0 = disable slowdown while keeping directional recoil).",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 30 }));

        // 04. Operator & Skills
        EnableRecoilControlSkill = config.Bind(secOp, "Enable RecoilControl Skill", false, new ConfigDescription(
            "[Gameplay / RPG] OFF (default) locks everyone to a trained neutral baseline so guns behave consistently from Lv 1 to Lv 51. Turn ON if you want your EFT RecoilControl skill to tighten horizontal spread, reaction time, and torso bracing.",
            null, new ConfigurationManagerAttributes { Order = 100 }));

        EnableWeaponSkill = config.Bind(secOp, "Enable Weapon Skill", false, new ConfigDescription(
            "[Gameplay / RPG] OFF (default) keeps weapon-class skill neutral. Turn ON if you want EFT's weapon-class level (Assault/SMG/etc.) to boost grip stiffness, bonus ergonomics, and recovery.",
            null, new ConfigurationManagerAttributes { Order = 90 }));

        TorsoCompliance = config.Bind(secOp, "Torso Compliance", 1.0f, new ConfigDescription(
            "[Approximation] How much your upper body gives backward under recoil. 0.5x = aggressive stiff lean-in (less climb), 1.0x = realistic trained shooter, 1.5x = relaxed upright stance (more climb).",
            new AcceptableValueRange<float>(0.5f, 1.5f), new ConfigurationManagerAttributes { Order = 80 }));

        DisableVanillaLaserHipfireMagic = config.Bind(secOp, "Disable Vanilla Laser Hipfire Magic", true, new ConfigDescription(
            "[Realism] ON (default) removes BSG's hidden 6x hipfire recoil/sway reduction from toggling on a laser or flashlight (and suppresses BSG's double-dipped BreathEffector hipfire bloom so lasers give you a real aiming dot without magical stability buffs). Turn OFF to restore BSG's laser hipfire bonus.",
            null, new ConfigurationManagerAttributes { Order = 75 }));

        // 06. Advanced Multipliers
        GlobalRecoilScale = config.Bind(secAdv, "Global Recoil Multiplier", 1.0f, new ConfigDescription(
            "[Magic Number] Master dial scaling all physical recoil impulse up or down proportionally. Tweak this first if the whole mod feels too strong or too mild for your taste.",
            new AcceptableValueRange<float>(0.1f, 3.0f), new ConfigurationManagerAttributes { Order = 200, IsAdvanced = true }));

        VerticalClimbScale = config.Bind(secAdv, "Vertical Climb Multiplier", 1.0f, new ConfigDescription(
            "[Magic Number] Scales vertical muzzle flip and upward climb without changing rearward kick or horizontal drift.",
            new AcceptableValueRange<float>(0.1f, 3.0f), new ConfigurationManagerAttributes { Order = 190, IsAdvanced = true }));

        HorizontalYawScale = config.Bind(secAdv, "Horizontal Yaw Multiplier", 1.0f, new ConfigDescription(
            "[Magic Number] Scales side-to-side recoil bounce and shoulder-pocket push.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 180, IsAdvanced = true }));

        KickBackZScale = config.Bind(secAdv, "Rearward Kickback (Z) Multiplier", 1.0f, new ConfigDescription(
            "[Visual Only] Scales how far the gun visibly punches straight back into your shoulder/optic. Set to 0 to disable rearward gun travel.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 170, IsAdvanced = true }));

        CameraPunchScale = config.Bind(secAdv, "Camera Punch (Cheek Shock) Multiplier", 1.0f, new ConfigDescription(
            "[Visual Only] Scales the brief head/view jolt from stock cheek-weld shock and muzzle blast without ever drifting aim. Set to 0 for a rock-steady camera.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 160, IsAdvanced = true }));

        BcgImpulseScale = config.Bind(secAdv, "Bolt Carrier (Stage 2/3) Multiplier", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales the heavy bolt carrier slamming back and returning forward.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 150, IsAdvanced = true }));

        MuzzleBrakeScale = config.Bind(secAdv, "Muzzle Brake Efficiency Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales how strongly brakes, comps, and cans redirect propellant gas (gas-only; huge on 5.56/7.62, tiny on subsonic 9x39/.45).",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 140, IsAdvanced = true }));

        SuppressorBackpressureScale = config.Bind(secAdv, "Suppressor Backpressure Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales extra bolt-carrier harshness caused by baffled suppressor gas blowback. Set to 0 if you don't want cans to cycle harder.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 130, IsAdvanced = true }));

        StockCouplingScale = config.Bind(secAdv, "Stock Coupling Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales how rigidly a buttstock locks the gun into your shoulder.",
            new AcceptableValueRange<float>(0.2f, 2.0f), new ConfigurationManagerAttributes { Order = 120, IsAdvanced = true }));

        ForegripLeverageScale = config.Bind(secAdv, "Foregrip & Support-Hand Leverage Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales how much your support hand and foregrip resist muzzle rise and side bounce.",
            new AcceptableValueRange<float>(0.2f, 2.5f), new ConfigurationManagerAttributes { Order = 110, IsAdvanced = true }));

        GripPoseInfluence = config.Bind(secAdv, "3D Grip Pose Specialization Multiplier", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales how strongly real 3D hand geometry (Vertical vs Angled wrist tilt, 45-deg Canted B-25U anti-drift/roll, Enclosed CQR wrap) differentiates foregrips.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 100, IsAdvanced = true }));

        WeaponCustomizerInfluence = config.Bind(secAdv, "WeaponCustomizer Position Influence", 1.0f, new ConfigDescription(
            "[Physics Scale] How much custom grip/stock placements from Tyfon's WeaponCustomizer affect hand leverage, inertia, and stock comb height. Set to 0 to make custom placements cosmetic-only.",
            new AcceptableValueRange<float>(0.0f, 1.5f), new ConfigurationManagerAttributes { Order = 90, IsAdvanced = true }));

        HorizontalJitterScale = config.Bind(secAdv, "Horizontal Random Scatter Scale", 1.0f, new ConfigDescription(
            "[Magic Number] Scales random shot-to-shot left/right recoil jitter and bolt chatter independently of deterministic shoulder-pocket drift.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 80, IsAdvanced = true }));

        ShoulderDriftScale = config.Bind(secAdv, "Shoulder Lateral Drift Scale", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales the consistent rightward pull (leftward in left-shoulder stance) from the off-center shoulder pocket. Set to 0 for symmetric sprays.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 70, IsAdvanced = true }));

        StandingBalanceScale = config.Bind(secAdv, "Standing Balance, CoM & Rail Clutter Scale", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales standing support-arm cantilever gravity load, above/below-bore CoM force shift, asymmetric side-rail yaw pull, and off-axis front-rail clutter. Zero gravity overload when Prone/Mounted/Bipod.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 60, IsAdvanced = true }));

        SupportArmBiomechScale = config.Bind(secAdv, "Support-Arm Elbow & Reach Biomechanics", 1.0f, new ConfigDescription(
            "[Physics Scale] Models both EFT PMC arms from skeleton.bundle across Right ADS, Left-Shoulder Swap, and Hip-Fire (reach sweet spot, over-extension, Stock LOP cheek shock and ADS speed). Set 0 to disable.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 50, IsAdvanced = true }));

        StanceBonusScale = config.Bind(secAdv, "Stance Bonus Scale (Crouch / Prone / Mount)", 1.0f, new ConfigDescription(
            "[Approximation] Scales the recoil stability bonus gained from Crouching, Prone, Mounting, and Bipods relative to Standing.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 40, IsAdvanced = true }));

        HipfirePenaltyScale = config.Bind(secAdv, "Point-Fire (Hip-Fire) Penalty Scale", 1.0f, new ConfigDescription(
            "[Approximation] Scales extra recoil and climb when firing out of ADS (point-firing).",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 30, IsAdvanced = true }));

        MovementPenaltyScale = config.Bind(secAdv, "Movement Recoil Penalty Scale", 1.0f, new ConfigDescription(
            "[Approximation] Scales extra recoil instability while walking or strafing.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 20, IsAdvanced = true }));

        // 08. Diagnostics
        DebugHudX = config.Bind(secDiag, "Debug HUD X Position", 16f, new ConfigDescription(
            "[Visual Only] Horizontal pixel offset for the Physics Debug HUD (auto-clamped to your screen width).",
            new AcceptableValueRange<float>(0f, 7680f), new ConfigurationManagerAttributes { Order = 30, IsAdvanced = true }));

        DebugHudY = config.Bind(secDiag, "Debug HUD Y Position", 16f, new ConfigDescription(
            "[Visual Only] Vertical pixel offset for the Physics Debug HUD (auto-clamped to your screen height).",
            new AcceptableValueRange<float>(0f, 4320f), new ConfigurationManagerAttributes { Order = 20, IsAdvanced = true }));

#if DEBUG
        const bool defaultVerboseLogging = true;
#else
        const bool defaultVerboseLogging = false;
#endif
        VerboseLogging = config.Bind(secDiag, "Verbose Synthesis Logging", defaultVerboseLogging, new ConfigDescription(
            "[Diagnostics] Logs full weapon build breakdowns on equip and a 1-line summary after each burst to BepInEx LogOutput.log. Defaults ON in Debug dev builds and OFF in Release builds.",
            null, new ConfigurationManagerAttributes { Order = 10, IsAdvanced = true }));

        // 05. In-Game Weapon UI & X-Ray
        ReworkWeaponUi = config.Bind(secUi, "Rework Weapon Inspector & Modding UI", true, new ConfigDescription(
            "[UI] Replaces the two misleading vanilla recoil bars with real physics-driven Vertical Climb & Horizontal Bounce bars, adds Kick / Action / Muzzle chips, enriches Ergonomics hover info, and fixes Modding compare deltas. Turn OFF (or disable the mod) to restore 100% vanilla UI.",
            null, new ConfigurationManagerAttributes { Order = 100 }));

        UiRecoilFormat = config.Bind(secUi, "Recoil Bar Format", RecoilUiFormat.FamiliarScore, new ConfigDescription(
            "[UI] Choose how Vertical Climb and Horizontal Bounce are displayed on the main weapon bars: Familiar Score (Tarkov-like lower-is-better numbers) or Real Degrees (deg/rd & side bounce). Hover tooltips always show exact degrees, Joules, and plain-English breakdowns either way.",
            null, new ConfigurationManagerAttributes { Order = 95 }));

        ShowExpandedPhysicsBars = config.Bind(secUi, "Show Expanded Physics Bars", true, new ConfigDescription(
            "[UI] Adds two extra full progress bars below Horizontal Bounce: Kick Energy (Joules, lower is gentler) and Control / Shoulder Lock (%, higher is better). Turn OFF for a compact vanilla-height panel.",
            null, new ConfigurationManagerAttributes { Order = 90 }));

        ShowModdingSprayPreview = config.Bind(secUi, "Show Modding 2D Spray Preview", true, new ConfigDescription(
            "[UI] Inside Weapon Modding and Edit Preset, docks a compact live 2D simulated spray plot next to the stats panel (amber = current build, cyan = hovered attachment).",
            null, new ConfigurationManagerAttributes { Order = 85 }));

        ShowAttachmentRoles = config.Bind(secUi, "Show Attachment PAR Roles", true, new ConfigDescription(
            "[UI] Adds a PAR Role chip and plain-English hover explanation on individual attachment inspect cards (muzzles, suppressors, barrels, stocks, foregrips, adjustable gas blocks) so you can see what each part really does under physics recoil.",
            null, new ConfigurationManagerAttributes { Order = 80 }));

        Show3DPhysicsXRay = config.Bind(secUi, "Show 3D Physics X-Ray Overlay", false, new ConfigDescription(
            "[UI / X-Ray] Projects color-coded forces, 3D Center of Mass, optimal hand/LOP brackets, BCG stroke, and measured part mass bubbles live onto the rotating 3D gun in Inspect, Weapon Modding, and Edit Preset. Toggle anytime with Alt+F9 or the preview pill.",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        ShowMainCameraXRay = config.Bind(secUi, "Show 3D X-Ray on Main Camera (FPS)", false, new ConfigDescription(
            "[UI / X-Ray] Projects the live 3D Physics X-Ray Rig directly onto your held weapon in first-person (Hideout shooting range or raid) with real-time recoil, live CoM depletion, shoulder swap, stance, and hip-fire updates. Toggle anytime in-game with Alt+F9.",
            null, new ConfigurationManagerAttributes { Order = 65 }));

        XRayShowInspectButton = config.Bind(secUi, "Show 3D X-Ray Button in Inspector", false, new ConfigDescription(
            "[UI / X-Ray] OFF (default) hides the floating 3D X-Ray toggle pill inside the Item Inspector window so it never crowds the preview or weight display (the hotkey still toggles X-Ray anywhere, and the pill stays visible in Weapon Modding and Edit Preset).",
            null, new ConfigurationManagerAttributes { Order = 62 }));

        Toggle3DXRayHotkey = config.Bind(secUi, "3D Physics X-Ray Toggle Hotkey", new KeyboardShortcut(KeyCode.F9, KeyCode.LeftAlt), new ConfigDescription(
            "Hotkey to toggle the 3D Physics X-Ray Rig Overlay on/off (default Alt+F9 so it never collides with FIKA's F9 FreeCamButton; toggles Preview X-Ray in Inspect/Modding/Edit Preset, or Live Main-Camera X-Ray while holding a weapon in Hideout/raid).",
            null, new ConfigurationManagerAttributes { Order = 60 }));

        XRayUiScale = config.Bind(secUi, "X-Ray UI & Text Scale", 1.0f, new ConfigDescription(
            "[UI / X-Ray] Scales X-Ray callout tags, legend bar, and micro-labels (0.6x = ultra-compact, 1.0x = standard, 1.8x = large / 4K). Also adjustable with - / + next to the preview pill.",
            new AcceptableValueRange<float>(0.6f, 1.8f), new ConfigurationManagerAttributes { Order = 55 }));

        XRayCompactMode = config.Bind(secUi, "X-Ray Compact Mode (Everyday)", true, new ConfigDescription(
            "[UI / X-Ray] ON (default) keeps callout tags short and uncluttered and hides noisy per-part kg labels for everyday gunbuilding. Turn OFF (or click Full on the X-Ray bar) for full engineering telemetry.",
            null, new ConfigurationManagerAttributes { Order = 50 }));

        XRayAnimate = config.Bind(secUi, "X-Ray Animate BCG Stroke", false, new ConfigDescription(
            "[UI / X-Ray] OFF (default) keeps the 3D X-Ray completely static and distraction-free. Turn ON (or click Anim on the X-Ray bar) to animate the reciprocating bolt-carrier travel cycle.",
            null, new ConfigurationManagerAttributes { Order = 48 }));

        XRayShowBoreAxis = config.Bind(secUi, "X-Ray Layer: Bore Axis Guide", true, new ConfigDescription(
            "[UI / X-Ray] Shows the dashed cyan bore-axis centerline connecting the shoulder pivot to the muzzle.",
            null, new ConfigurationManagerAttributes { Order = 46 }));

        XRayShowHandGuides = config.Bind(secUi, "X-Ray Show Optimal Hand & LOP Guides", true, new ConfigDescription(
            "[UI / X-Ray] Draws green 3D Optimal sweet-spot brackets along the forend (support-hand elbow zone + red 180 deg max-reach cap) and stock (optimal Length of Pull zone) independently of the Hands layer.",
            null, new ConfigurationManagerAttributes { Order = 45 }));

        XRayShowForces = config.Bind(secUi, "X-Ray Layer: Muzzle Forces", true, new ConfigDescription(
            "[UI / X-Ray] Shows bullet momentum, propellant gas plume, brake deflection jets, compensator downforce, and asymmetric side-rail yaw pull.",
            null, new ConfigurationManagerAttributes { Order = 40 }));

        XRayShowBcg = config.Bind(secUi, "X-Ray Layer: Bolt Carrier (BCG)", true, new ConfigDescription(
            "[UI / X-Ray] Shows the reciprocating Stage-2 bolt carrier travel track inside the receiver.",
            null, new ConfigurationManagerAttributes { Order = 35 }));

        XRayShowCom = config.Bind(secUi, "X-Ray Layer: 3D Center of Mass", true, new ConfigDescription(
            "[UI / X-Ray] Shows the glowing gold 3D Center of Mass, gravity cantilever arrow, and top-heavy / keel stability arc.",
            null, new ConfigurationManagerAttributes { Order = 30 }));

        XRayShowParts = config.Bind(secUi, "X-Ray Layer: Part Mass Bubbles", true, new ConfigDescription(
            "[UI / X-Ray] Shows color-coded attachment mass rings at each part's measured 3D mesh center.",
            null, new ConfigurationManagerAttributes { Order = 25 }));

        XRayShowHands = config.Bind(secUi, "X-Ray Layer: Hands & Shoulder Lever", true, new ConfigDescription(
            "[UI / X-Ray] Shows the firing-to-support hand reach line, shoulder/buttpad pivot, and bore-to-shoulder lever arm h.",
            null, new ConfigurationManagerAttributes { Order = 20 }));

        ReconcileStartupPreset();
        WireEvents();
    }

    public static void ResetAllToDefaults()
    {
        if (_config == null)
            return;

        _suppressPresetCallback = true;
        _suppressNotify = true;
        bool prevSave = _config.SaveOnConfigSet;
        _config.SaveOnConfigSet = false;
        try
        {
            foreach (var kv in _config)
            {
                ConfigEntryBase? entry = kv.Value;
                if (entry != null && entry.DefaultValue != null)
                    entry.BoxedValue = entry.DefaultValue;
            }
        }
        finally
        {
            _config.SaveOnConfigSet = prevSave;
            if (prevSave) _config.Save();
            _suppressNotify = false;
            _suppressPresetCallback = false;
        }
        NotifyChanged();
    }

    private static AssistPreset MatchPreset(float autoRec, float autoComp, float camScale)
    {
        if (Math.Abs(autoRec - 0.0f) < 1e-3f && Math.Abs(autoComp - 0.0f) < 1e-3f && Math.Abs(camScale - 1.0f) < 1e-3f)
            return AssistPreset.PurePhysicsCS;
        if (Math.Abs(autoRec - 0.50f) < 1e-3f && Math.Abs(autoComp - 0.30f) < 1e-3f && Math.Abs(camScale - 1.0f) < 1e-3f)
            return AssistPreset.Hybrid;
        if (Math.Abs(autoRec - 0.85f) < 1e-3f && Math.Abs(autoComp - 0.75f) < 1e-3f && Math.Abs(camScale - 0.75f) < 1e-3f)
            return AssistPreset.TarkovAssist;
        return AssistPreset.Custom;
    }

    private static void ApplyPresetToSliders(AssistPreset preset)
    {
        bool prevSave = _config != null && _config.SaveOnConfigSet;
        if (_config != null) _config.SaveOnConfigSet = false;
        try
        {
            switch (preset)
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
            if (_config != null)
            {
                _config.SaveOnConfigSet = prevSave;
                if (prevSave) _config.Save();
            }
        }
    }

    /// <summary>
    /// Ensures disk-edited .cfg presets and sliders stay consistent on boot:
    /// if the user changed Control Preset on disk while leaving default sliders untouched, apply that preset;
    /// if the user edited custom sliders on disk, update Control Preset to match so F12 and HUD never lie.
    /// </summary>
    private static void ReconcileStartupPreset()
    {
        AssistPreset sliderMatch = MatchPreset(AutoRecovery.Value, InBurstAutoComp.Value, CameraClimbScale.Value);
        if (AssistMode.Value == sliderMatch)
            return;

        _suppressPresetCallback = true;
        try
        {
            if (AssistMode.Value != AssistPreset.Custom && sliderMatch == AssistPreset.PurePhysicsCS)
                ApplyPresetToSliders(AssistMode.Value);
            else
                AssistMode.Value = sliderMatch;
        }
        finally
        {
            _suppressPresetCallback = false;
        }
    }

    private static void WireEvents()
    {
        AssistMode.SettingChanged += (_, _) =>
        {
            if (_suppressPresetCallback) return;
            _suppressPresetCallback = true;
            try
            {
                ApplyPresetToSliders(AssistMode.Value);
            }
            finally
            {
                _suppressPresetCallback = false;
            }
            NotifyChanged();
        };

        void OnAssistSliderChanged(object sender, EventArgs e)
        {
            if (_suppressPresetCallback) return;
            _suppressPresetCallback = true;
            try
            {
                AssistMode.Value = MatchPreset(AutoRecovery.Value, InBurstAutoComp.Value, CameraClimbScale.Value);
            }
            finally
            {
                _suppressPresetCallback = false;
            }
            NotifyChanged();
        }

        AutoRecovery.SettingChanged += OnAssistSliderChanged;
        InBurstAutoComp.SettingChanged += OnAssistSliderChanged;
        CameraClimbScale.SettingChanged += OnAssistSliderChanged;

        static void Watch<T>(ConfigEntry<T> entry) => entry.SettingChanged += (_, _) => NotifyChanged();

        Watch(Enabled);
        Watch(PartParityScale);
        Watch(CompensationAware);
        Watch(EnableRecoilControlSkill);
        Watch(EnableWeaponSkill);
        Watch(TorsoCompliance);
        Watch(DisableVanillaLaserHipfireMagic);
        Watch(EnablePhysicsHandling);
        Watch(HandlingInertiaScale);
        Watch(MassSwingSwayScale);
        Watch(EnablePhysicsArmStamina);
        Watch(AdsStaminaHoldScale);
        Watch(DynamicFiringStaminaDrain);
        Watch(FiringStaminaSoftFloor);
        Watch(EnableRecoilWalkDrag);
        Watch(RecoilWalkDragScale);
        Watch(GlobalRecoilScale);
        Watch(VerticalClimbScale);
        Watch(HorizontalYawScale);
        Watch(KickBackZScale);
        Watch(CameraPunchScale);
        Watch(BcgImpulseScale);
        Watch(MuzzleBrakeScale);
        Watch(SuppressorBackpressureScale);
        Watch(StockCouplingScale);
        Watch(ForegripLeverageScale);
        Watch(GripPoseInfluence);
        Watch(WeaponCustomizerInfluence);
        Watch(HorizontalJitterScale);
        Watch(ShoulderDriftScale);
        Watch(StandingBalanceScale);
        Watch(SupportArmBiomechScale);
        Watch(StanceBonusScale);
        Watch(HipfirePenaltyScale);
        Watch(MovementPenaltyScale);
        Watch(ReworkWeaponUi);
        Watch(UiRecoilFormat);
        Watch(ShowExpandedPhysicsBars);
        Watch(ShowModdingSprayPreview);
        Watch(ShowAttachmentRoles);
        Watch(Show3DPhysicsXRay);
        Watch(ShowMainCameraXRay);
        Watch(XRayShowInspectButton);
        Watch(XRayUiScale);
        Watch(XRayCompactMode);
        Watch(XRayAnimate);
        Watch(XRayShowBoreAxis);
        Watch(XRayShowHandGuides);
        Watch(XRayShowForces);
        Watch(XRayShowBcg);
        Watch(XRayShowCom);
        Watch(XRayShowParts);
        Watch(XRayShowHands);
    }

    private static void NotifyChanged()
    {
        if (_suppressNotify)
            return;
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
        sim.Multipliers.SuppressorBackpressureScale = SuppressorBackpressureScale.Value;
        sim.Multipliers.StockCouplingScale = StockCouplingScale.Value;
        sim.Multipliers.ForegripLeverageScale = ForegripLeverageScale.Value;
        sim.Multipliers.GripPoseInfluence = GripPoseInfluence.Value;
        sim.Multipliers.WeaponCustomizerInfluence = WeaponCustomizerInfluence.Value;
        sim.Multipliers.PartParityScale = PartParityScale.Value;
        sim.Multipliers.HorizontalJitterScale = HorizontalJitterScale.Value;
        sim.Multipliers.ShoulderDriftScale = ShoulderDriftScale.Value;
        sim.Multipliers.StandingBalanceScale = StandingBalanceScale.Value;
        sim.Multipliers.SupportArmBiomechScale = SupportArmBiomechScale.Value;
        sim.Multipliers.StanceBonusScale = StanceBonusScale.Value;
        sim.Multipliers.HipfirePenaltyScale = HipfirePenaltyScale.Value;
        sim.Multipliers.MovementPenaltyScale = MovementPenaltyScale.Value;
    }

    public static void BuildPreviewTemplates(
        out AdvancedMultipliers mult,
        out PhysicsOperatorState op,
        out GameAssistConfig assists,
        int recoilControlLevel = 10,
        int weaponSkillLevel = 10)
    {
        mult = new AdvancedMultipliers
        {
            GlobalRecoilScale = GlobalRecoilScale.Value,
            VerticalClimbScale = VerticalClimbScale.Value,
            HorizontalYawScale = HorizontalYawScale.Value,
            KickBackZScale = KickBackZScale.Value,
            CheekShockScale = CameraPunchScale.Value,
            BcgImpulseScale = BcgImpulseScale.Value,
            MuzzleBrakeScale = MuzzleBrakeScale.Value,
            SuppressorBackpressureScale = SuppressorBackpressureScale.Value,
            StockCouplingScale = StockCouplingScale.Value,
            ForegripLeverageScale = ForegripLeverageScale.Value,
            GripPoseInfluence = GripPoseInfluence.Value,
            WeaponCustomizerInfluence = WeaponCustomizerInfluence.Value,
            PartParityScale = PartParityScale.Value,
            HorizontalJitterScale = HorizontalJitterScale.Value,
            ShoulderDriftScale = ShoulderDriftScale.Value,
            StandingBalanceScale = StandingBalanceScale.Value,
            SupportArmBiomechScale = SupportArmBiomechScale.Value,
            StanceBonusScale = StanceBonusScale.Value,
            HipfirePenaltyScale = HipfirePenaltyScale.Value,
            MovementPenaltyScale = MovementPenaltyScale.Value,
        };

        op = new PhysicsOperatorState
        {
            Stance = Stance.Standing,
            Ads = true,
            Moving = false,
            EnableRecoilControl = EnableRecoilControlSkill.Value,
            RecoilControlLevel = recoilControlLevel,
            EnableWeaponSkill = EnableWeaponSkill.Value,
            WeaponSkillLevel = weaponSkillLevel,
            Stamina = 1.0,
            ArmInjured = false,
            TorsoCompliance = TorsoCompliance.Value,
            LeftStance = false,
        };

        assists = new GameAssistConfig
        {
            AutoRecovery = AutoRecovery.Value,
            InBurstAutoComp = InBurstAutoComp.Value,
            CameraClimbScale = CameraClimbScale.Value,
            CompensationAware = CompensationAware.Value,
        };
    }
}
