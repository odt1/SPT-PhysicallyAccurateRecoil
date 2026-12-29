using System;
using BepInEx.Configuration;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Config;

internal static class RecoilSettings
{
    private static ConfigFile? _config;
    private static bool _suppressPresetCallback;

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
    public static ConfigEntry<bool> EnableRecoilWalkDrag = null!;
    public static ConfigEntry<float> RecoilWalkDragScale = null!;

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
    public static ConfigEntry<float> GripPoseInfluence = null!;
    public static ConfigEntry<float> PistolGripScale = null!;
    public static ConfigEntry<float> HandguardInfluenceScale = null!;
    public static ConfigEntry<float> UpperReceiverScale = null!;
    public static ConfigEntry<float> ButtpadCushionScale = null!;
    public static ConfigEntry<float> BufferTubeScale = null!;
    public static ConfigEntry<float> WeaponCustomizerInfluence = null!;

    // 05. Advanced Tuning (Curves & Clamps - IsAdvanced = true)
    public static ConfigEntry<float> VisualKickBackGain = null!;
    public static ConfigEntry<float> PropellantGasScale = null!;
    public static ConfigEntry<float> HorizontalJitterScale = null!;
    public static ConfigEntry<float> ShoulderDriftScale = null!;
    public static ConfigEntry<float> BcgChatterScale = null!;
    public static ConfigEntry<float> InertiaClimbResist = null!;
    public static ConfigEntry<float> StandingBalanceScale = null!;
    public static ConfigEntry<float> BoreComShiftScale = null!;
    public static ConfigEntry<float> SupportArmBiomechScale = null!;
    public static ConfigEntry<float> FiringStaminaSoftFloor = null!;
    public static ConfigEntry<float> StanceBonusScale = null!;
    public static ConfigEntry<float> HipfirePenaltyScale = null!;
    public static ConfigEntry<float> MovementPenaltyScale = null!;
    public static ConfigEntry<float> ErgoInfluenceHalfSpan = null!;
    public static ConfigEntry<float> MuzzleBrakeMaxGasCut = null!;
    public static ConfigEntry<float> CompensatorMaxPortFrac = null!;
    public static ConfigEntry<float> SuppressorMaxGasCut = null!;
    public static ConfigEntry<float> StockBaseQuality = null!;
    public static ConfigEntry<float> StockBoreTrimGain = null!;
    public static ConfigEntry<float> ForegripRecoilGain = null!;
    public static ConfigEntry<float> ReachInfluenceHalfSpan = null!;
    public static ConfigEntry<float> GasBlockMaxBcgCut = null!;
    public static ConfigEntry<float> TorsoPitchYieldRate = null!;
    public static ConfigEntry<float> TorsoYawYieldRate = null!;
    public static ConfigEntry<float> UnanchoredYawPenalty = null!;
    public static ConfigEntry<float> RapidFireGripShift = null!;
    public static ConfigEntry<float> PistolForearmInertia = null!;
    public static ConfigEntry<float> WcMaxStockAxialCm = null!;
    public static ConfigEntry<float> WcMaxStockVerticalMm = null!;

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
        const string secTune = "07. Advanced Tuning (Curves & Clamps)";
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
            "[Visual Only] Adds the live 2D recoil path plot, mouse pull-down / side-stroke meters, assist pull-back readouts, and active skill / stance modifier panel inside the F8 Debug HUD.",
            null, new ConfigurationManagerAttributes { Order = 75 }));

        DebugHudHotkey = config.Bind(secGen, "Debug HUD Toggle Hotkey", new KeyboardShortcut(KeyCode.F8), new ConfigDescription(
            "Hotkey to toggle the Physics Debug HUD on/off without opening F12.",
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
            "[Physics Overhaul] ON (default) replaces BSG's flat sqrt(weight) ADS drain with shoulder cantilever torque + top-heavy roll holding effort (~30 s standing ADS for a 11.5 kg PKM, ~100 s for a 3.8 kg M4A1, minimal mounted/bipod/prone) plus dynamic firing recoil energy drain.",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        AdsStaminaHoldScale = config.Bind(secHandle, "ADS Holding Stamina Scale", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales static arm stamina drain while holding ADS (1.0 = ~30 s standing on PKM, ~100 s on M4A1; Strength skill, arm injuries, crouch, prone, mount, and bipod still apply natively).",
            new AcceptableValueRange<float>(0.2f, 2.5f), new ConfigurationManagerAttributes { Order = 60 }));

        DynamicFiringStaminaDrain = config.Bind(secHandle, "Dynamic Firing Stamina Drain", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales arm stamina consumed per shot from absorbing recoil energy and torque offhand (tiny on 5.56/9mm, noticeable on mag-dumping heavy LMGs/battle rifles or .338/12g standing; minimal mounted/bipod). Protected by a soft floor so firing never kicks you out of ADS mid-spray; set 0 to disable firing drain.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 50 }));

        EnableRecoilWalkDrag = config.Bind(secHandle, "Recoil Counters Forward Walk", true, new ConfigDescription(
            "[Physics Overhaul] ON (default) models directional walk-and-shoot physics: sustained rearward recoil thrust slows forward walking speed (most noticeable dumping heavy LMGs/battle rifles), backpedaling over heels increases climb, and strafing increases horizontal scatter.",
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

        // 04. Advanced Multipliers
        GlobalRecoilScale = config.Bind(secAdv, "Global Recoil Multiplier", 1.0f, new ConfigDescription(
            "[Magic Number] Master dial scaling all physical recoil impulse up or down proportionally. Tweak this first if the whole mod feels too strong or too mild for your taste.",
            new AcceptableValueRange<float>(0.1f, 3.0f), new ConfigurationManagerAttributes { Order = 120, IsAdvanced = true }));

        VerticalClimbScale = config.Bind(secAdv, "Vertical Climb Multiplier", 1.0f, new ConfigDescription(
            "[Magic Number] Scales vertical muzzle flip and upward climb without changing rearward kick or horizontal drift. Adjust if you want flatter or punchier vertical recoil.",
            new AcceptableValueRange<float>(0.1f, 3.0f), new ConfigurationManagerAttributes { Order = 110, IsAdvanced = true }));

        HorizontalYawScale = config.Bind(secAdv, "Horizontal Yaw Multiplier", 1.0f, new ConfigDescription(
            "[Magic Number] Scales side-to-side recoil bounce and shoulder-pocket push. Lower it for cleaner sprays; raise it for wilder horizontal jump.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 100, IsAdvanced = true }));

        KickBackZScale = config.Bind(secAdv, "Rearward Kickback (Z) Multiplier", 1.0f, new ConfigDescription(
            "[Visual Only] Scales how far the gun visibly punches straight back into your shoulder/optic. Does not change bullet aim or camera punch; set to 0 to disable rearward gun travel.",
            new AcceptableValueRange<float>(0.0f, 3.0f), new ConfigurationManagerAttributes { Order = 90, IsAdvanced = true }));

        CameraPunchScale = config.Bind(secAdv, "Camera Punch (Cheek Shock) Multiplier", 1.0f, new ConfigDescription(
            "[Visual Only] Scales the brief head/view jolt from stock cheek-weld shock and muzzle blast. Unlike BSG's camera recoil, this never drifts your aim; set to 0 for a rock-steady camera.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 80, IsAdvanced = true }));

        BcgImpulseScale = config.Bind(secAdv, "Bolt Carrier (Stage 2/3) Multiplier", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales the heavy bolt carrier slamming back and returning forward (BSG doesn't model this). Makes blowback SMGs and piston AKs feel choppier vs smooth DI/roller guns.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 70, IsAdvanced = true }));

        MuzzleBrakeScale = config.Bind(secAdv, "Muzzle Brake Efficiency Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales how well brakes, comps, and cans redirect propellant gas. Unlike BSG's flat -Recoil%, brakes here only cut gas impulse (huge on 5.56/7.62, tiny on subsonic 9x39/.45).",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 60, IsAdvanced = true }));

        CompensatorScale = config.Bind(secAdv, "Compensator Downforce Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales downward muzzle push from upward-vented compensator ports (gas * barrel lever). Raise if compensators don't flatten flip enough; lower if they feel too strong.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 50, IsAdvanced = true }));

        SuppressorBackpressureScale = config.Bind(secAdv, "Suppressor Backpressure Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales extra bolt-carrier harshness caused by suppressor gas blowback (estimated from EFT's DurabilityBurn & HeatFactor). Set to 0 if you don't want cans to cycle harder.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 40, IsAdvanced = true }));

        StockCouplingScale = config.Bind(secAdv, "Stock Coupling Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales how rigidly a buttstock locks the gun into your shoulder. Lower makes folded/no-stock vs stocked differences smaller; higher makes stocked guns stiffer.",
            new AcceptableValueRange<float>(0.2f, 2.0f), new ConfigurationManagerAttributes { Order = 30, IsAdvanced = true }));

        ForegripLeverageScale = config.Bind(secAdv, "Foregrip & Support-Hand Leverage Multiplier", 1.0f, new ConfigDescription(
            "[Approximation] Scales how much your support hand and foregrip resist muzzle rise and side bounce. Raise if you want foregrips and long handguards to matter more.",
            new AcceptableValueRange<float>(0.2f, 2.5f), new ConfigurationManagerAttributes { Order = 25, IsAdvanced = true }));

        GripPoseInfluence = config.Bind(secAdv, "3D Grip Pose Specialization Multiplier", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales how strongly real 3D hand geometry (Vertical vs Angled wrist tilt, 45-deg Canted B-25U anti-drift/roll, Enclosed CQR wrap) differentiates foregrips. Set to 0 for uniform foregrips; raise for sharper role specialization.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 24, IsAdvanced = true }));

        PistolGripScale = config.Bind(secAdv, "Pistol Grip Influence Multiplier", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales how much trigger-hand pistol grips (Ergonomics and -Recoil% tiers) stabilize vertical and horizontal recoil control. Set to 0 to make pistol grips Ergo-only; raise to make premium grips more impactful.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 23, IsAdvanced = true }));

        HandguardInfluenceScale = config.Bind(secAdv, "Handguard Rigidity Multiplier", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales how much handguard -Recoil% rigidity tiers tighten control (real forward handguard mass & 3D support-hand reach inertia always apply regardless).",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 22, IsAdvanced = true }));

        UpperReceiverScale = config.Bind(secAdv, "Upper Receiver / Slide Multiplier", 1.0f, new ConfigDescription(
            "[Gameplay / Realism] Scales how much billet upper receivers (e.g. Vltor MUR-1S) and custom pistol slides smooth bolt/slide cycling and recoil.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 21, IsAdvanced = true }));

        ButtpadCushionScale = config.Bind(secAdv, "Rubber Buttpad Cushion Multiplier", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales rubber recoil buttpad benefits (cheek shock reduction, anti-slip horizontal steadiness, and rearward shoulder Z damping).",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 20, IsAdvanced = true }));

        BufferTubeScale = config.Bind(secAdv, "Buffer Tube Damping Multiplier", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales Enhanced and Hydraulic buffer tubes' bolt-carrier slam damping and full-auto chatter reduction.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 19, IsAdvanced = true }));

        WeaponCustomizerInfluence = config.Bind(secAdv, "WeaponCustomizer Position Influence", 1.0f, new ConfigDescription(
            "[Physics Scale] How much custom grip/stock placements from Tyfon's WeaponCustomizer affect hand leverage, inertia, and stock comb height. Set to 0 to make custom placements cosmetic-only.",
            new AcceptableValueRange<float>(0.0f, 1.5f), new ConfigurationManagerAttributes { Order = 10, IsAdvanced = true }));

        // 05. Advanced Tuning (Curves & Clamps)
        VisualKickBackGain = config.Bind(secTune, "Visual Rearward Kickback Gain", 1.5f, new ConfigDescription(
            "[Visual Only] Boosts true shoulder compression (auto-compensated for your FOV / FOVFix scale) into screen kickback. 1.0 = exact 1:1 physical cm (~18mm on 5.56); 1.5 = gentle boost so you feel it visually.",
            new AcceptableValueRange<float>(0.5f, 4.0f), new ConfigurationManagerAttributes { Order = 250, IsAdvanced = true }));

        PropellantGasScale = config.Bind(secTune, "Propellant Gas Impulse Scale", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales propellant gas jet momentum relative to bullet momentum. Higher makes high-velocity rifle gas kick and muzzle brakes/suppressors more dramatic; lower shifts recoil toward pure projectile mass.",
            new AcceptableValueRange<float>(0.5f, 1.5f), new ConfigurationManagerAttributes { Order = 240, IsAdvanced = true }));

        HorizontalJitterScale = config.Bind(secTune, "Horizontal Random Scatter Scale", 1.0f, new ConfigDescription(
            "[Magic Number] Scales random shot-to-shot left/right recoil jitter independently of deterministic shoulder-pocket drift. Lower for more predictable CS-like spray patterns; raise for wilder horizontal spread.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 230, IsAdvanced = true }));

        ShoulderDriftScale = config.Bind(secTune, "Shoulder Lateral Drift Scale", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales the consistent rightward pull (leftward in left-shoulder stance) caused by the gun resting off-center in the shoulder pocket. Set to 0 for symmetric center-line sprays.",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 220, IsAdvanced = true }));

        BcgChatterScale = config.Bind(secTune, "Stage 2 Bolt Chatter Scale", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales horizontal spray vibration caused by the reciprocating bolt carrier bottoming out (and how noticeably adjustable gas blocks / hydraulic buffers calm full-auto shake).",
            new AcceptableValueRange<float>(0.0f, 2.5f), new ConfigurationManagerAttributes { Order = 210, IsAdvanced = true }));

        InertiaClimbResist = config.Bind(secTune, "Heavy-Gun Inertia Climb Resistance", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales how strongly adding weapon mass and barrel/rail rotational inertia resists permanent upward torso climb. Raise if you want heavy builds to feel even steadier vs lightweight carbines.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 200, IsAdvanced = true }));

        StandingBalanceScale = config.Bind(secTune, "Standing Balance & Rail Clutter Load", 1.0f, new ConfigDescription(
            "[Physics Scale] Models real-world standing support-arm cantilever gravity torque (nose-heavy 9-12 kg machine guns standing offhand) and off-axis front-rail clutter (stacking multiple flashlights/lasers or huge optics). Halved when Crouched, and ZERO when Prone / Mounted / Bipod. Set to 0 for pure bench-rest Newtonian mass.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 195, IsAdvanced = true }));

        BoreComShiftScale = config.Bind(secTune, "Bore-to-CoM Force Shift Scale", 1.0f, new ConfigDescription(
            "[Physics Scale] Scales true 3D bore-centered force effects: above/below-bore CoM shift (keel stability vs top-heavy flip trim) and asymmetric side-rail CoM yaw pull (bolting heavy lights on one side pulls yaw; balancing L+R cancels it).",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 193, IsAdvanced = true }));

        SupportArmBiomechScale = config.Bind(secTune, "Support-Arm Elbow & Reach Biomechanics", 1.0f, new ConfigDescription(
            "[Physics Scale] Models both EFT PMC arms from skeleton.bundle (29.7 cm upper arm + 32.1 cm forearm-to-palm) across Right ADS, Left-Shoulder Swap, and Hip-Fire: left-arm reach (tucked bicep stamina vs extended braking vs >66.8 cm over-extension) plus right-arm Stock Length of Pull & pistol-grip wrist fit (cramped CQB snap + higher cheek shock vs long precision LOP + lower cheek shock). Set 0 to disable.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 191, IsAdvanced = true }));

        FiringStaminaSoftFloor = config.Bind(secTune, "Firing Stamina Soft Floor", 0.10f, new ConfigDescription(
            "[Gameplay Guard] Minimum arm stamina reserve protected from Dynamic Firing Stamina Drain so spraying a mag fatigues your arms and loosens recoil control without abruptly kicking you out of ADS mid-burst. Holding ADS past empty still drops ADS normally.",
            new AcceptableValueRange<float>(0.0f, 0.30f), new ConfigurationManagerAttributes { Order = 192, IsAdvanced = true, ShowRangeAsPercent = true }));

        StanceBonusScale = config.Bind(secTune, "Stance Bonus Scale (Crouch / Prone / Mount)", 1.0f, new ConfigDescription(
            "[Approximation] Scales the recoil stability bonus gained from Crouching, Prone, Mounting, and Bipods (relative to Standing). 0 = identical recoil in every stance; 1.0 = realistic default; 1.5+ = stronger tactical stance reward.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 190, IsAdvanced = true }));

        HipfirePenaltyScale = config.Bind(secTune, "Point-Fire (Hip-Fire) Penalty Scale", 1.0f, new ConfigDescription(
            "[Approximation] Scales the extra recoil and climb when firing out of ADS (point-firing). 0 = same recoil as ADS; 1.0 = realistic looser shoulder weld.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 180, IsAdvanced = true }));

        MovementPenaltyScale = config.Bind(secTune, "Movement Recoil Penalty Scale", 1.0f, new ConfigDescription(
            "[Approximation] Scales the extra recoil instability while walking or strafing. 0 = no movement recoil penalty; 1.0 = realistic default.",
            new AcceptableValueRange<float>(0.0f, 2.0f), new ConfigurationManagerAttributes { Order = 175, IsAdvanced = true }));

        ErgoInfluenceHalfSpan = config.Bind(secTune, "Ergonomics Influence (+/- Half-Span)", 0.04f, new ConfigDescription(
            "[Magic Number] How much global EFT Ergonomics (0..100) polishes lateral hold steadiness and sight settling. Kept subtle (+/-4% default) so lightweight max-Ergo parts don't beat dedicated heavy recoil furniture. Set to 0 to decouple global Ergo from recoil completely.",
            new AcceptableValueRange<float>(0.0f, 0.40f), new ConfigurationManagerAttributes { Order = 160, IsAdvanced = true }));

        MuzzleBrakeMaxGasCut = config.Bind(secTune, "Muzzle Brake Max Gas Redirection", 0.95f, new ConfigDescription(
            "[Approximation] Ceiling on how much propellant gas the strongest multi-chamber muzzle brake can redirect (never reduces bullet momentum). Rearward-angled baffles can exceed 1.00 (deflecting gas backward) for ~30-45% total rifle impulse reduction.",
            new AcceptableValueRange<float>(0.10f, 1.30f), new ConfigurationManagerAttributes { Order = 150, IsAdvanced = true }));

        CompensatorMaxPortFrac = config.Bind(secTune, "Compensator Max Upward Port Fraction", 0.018f, new ConfigDescription(
            "[Approximation] Ceiling on upward-vented gas fraction for top compensators. Higher lets meta comps push the muzzle down harder; too high can make 5.56 feel like a laser.",
            new AcceptableValueRange<float>(0.002f, 0.050f), new ConfigurationManagerAttributes { Order = 140, IsAdvanced = true }));

        SuppressorMaxGasCut = config.Bind(secTune, "Suppressor Max Gas Reduction", 0.55f, new ConfigDescription(
            "[Approximation] Ceiling on gas slowdown inside a baffled suppressor (conventional baffle cans trap more gas than flow-through cans at the cost of higher bolt backpressure, plus muzzle-tip weight).",
            new AcceptableValueRange<float>(0.05f, 0.80f), new ConfigurationManagerAttributes { Order = 130, IsAdvanced = true }));

        StockBaseQuality = config.Bind(secTune, "Stock Baseline Coupling Quality", 0.79f, new ConfigDescription(
            "[Magic Number] How good a basic unfolded stock already is before meta -Recoil% upgrades. Higher = smaller gap between cheap stocks and meta stocks (more realistic); lower = bigger RPG mod gap.",
            new AcceptableValueRange<float>(0.50f, 1.00f), new ConfigurationManagerAttributes { Order = 120, IsAdvanced = true }));

        StockBoreTrimGain = config.Bind(secTune, "Stock Bore-Offset Trim Gain", 0.28f, new ConfigDescription(
            "[Magic Number] How much a stock's -Recoil% stat reduces the vertical bore-to-shoulder lever arm. Raise if you want high-tier stocks to flatten climb more aggressively.",
            new AcceptableValueRange<float>(0.0f, 0.60f), new ConfigurationManagerAttributes { Order = 110, IsAdvanced = true }));

        ForegripRecoilGain = config.Bind(secTune, "Foregrip -Recoil% Leverage Gain", 1.95f, new ConfigDescription(
            "[Magic Number] Converts a foregrip's EFT -Recoil% stat into vertical/horizontal support-hand leverage (split by Vertical / Angled / Canted 45 style). 0 = foregrips only act through style geometry & hand position.",
            new AcceptableValueRange<float>(0.0f, 3.50f), new ConfigurationManagerAttributes { Order = 100, IsAdvanced = true }));

        ReachInfluenceHalfSpan = config.Bind(secTune, "Support-Hand Reach (+/- Half-Span)", 0.15f, new ConfigDescription(
            "[Approximation] How much placing your support hand farther forward on a longer rail (or via WeaponCustomizer) boosts leverage (+/-15% by default). Set to 0 to ignore grip distance.",
            new AcceptableValueRange<float>(0.0f, 0.40f), new ConfigurationManagerAttributes { Order = 90, IsAdvanced = true }));

        GasBlockMaxBcgCut = config.Bind(secTune, "Adjustable Gas Block Max BCG Cut", 0.32f, new ConfigDescription(
            "[Approximation] Max bolt-carrier impulse reduction from lightweight adjustable gas blocks (like AR-15 JPGS5B / JPGS-6). Heavy AK gas-tube handguards are ignored automatically.",
            new AcceptableValueRange<float>(0.0f, 0.55f), new ConfigurationManagerAttributes { Order = 80, IsAdvanced = true }));

        TorsoPitchYieldRate = config.Bind(secTune, "Torso Pitch Climb Rate (1/s)", 3.6f, new ConfigDescription(
            "[Approximation] Main dial for how fast unmanaged full-auto sprays climb upward. Higher = steeper climb requiring more mouse pull-down; lower = flatter sprays.",
            new AcceptableValueRange<float>(1.0f, 8.0f), new ConfigurationManagerAttributes { Order = 70, IsAdvanced = true }));

        TorsoYawYieldRate = config.Bind(secTune, "Torso Yaw Drift Rate (1/s)", 2.3f, new ConfigDescription(
            "[Approximation] How much horizontal bounce permanently drifts your aim left/right during sprays instead of snapping back.",
            new AcceptableValueRange<float>(0.5f, 6.0f), new ConfigurationManagerAttributes { Order = 60, IsAdvanced = true }));

        UnanchoredYawPenalty = config.Bind(secTune, "Unanchored Horizontal Penalty", 1.15f, new ConfigDescription(
            "[Approximation] Extra horizontal wobble when firing without a stock anchored to your shoulder (bare pistols, folded/stockless guns). Lower if bare pistols feel too erratic.",
            new AcceptableValueRange<float>(0.0f, 2.50f), new ConfigurationManagerAttributes { Order = 50, IsAdvanced = true }));

        RapidFireGripShift = config.Bind(secTune, "Rapid-Fire Grip-Shift Jitter", 0.95f, new ConfigDescription(
            "[Magic Number] Extra horizontal scatter during fast sprays while the muzzle is still kicked up (makes 1200 RPM machine pistols genuinely rowdy while keeping aimed single shots crisp).",
            new AcceptableValueRange<float>(0.0f, 2.50f), new ConfigurationManagerAttributes { Order = 40, IsAdvanced = true }));

        PistolForearmInertia = config.Bind(secTune, "Unstocked Pistol Arm Inertia (kg*m^2)", 0.036f, new ConfigDescription(
            "[Approximation] Combined wrist + hand pitch inertia for bare handguns. Lower gives sharper wrist flip; raise to flatten bare pistol muzzle jump (yaw uses a firmer locked two-hand triangle automatically).",
            new AcceptableValueRange<float>(0.012f, 0.140f), new ConfigurationManagerAttributes { Order = 30, IsAdvanced = true }));

        WcMaxStockAxialCm = config.Bind(secTune, "WeaponCustomizer Max Stock Axial Clamp (cm)", 10.0f, new ConfigDescription(
            "[Safety Clamp] Caps how far back/forward a WeaponCustomizer stock slide can shift inertia so floating meme builds can't break physics.",
            new AcceptableValueRange<float>(0.0f, 20.0f), new ConfigurationManagerAttributes { Order = 20, IsAdvanced = true }));

        WcMaxStockVerticalMm = config.Bind(secTune, "WeaponCustomizer Max Stock Vertical Clamp (mm)", 15.0f, new ConfigDescription(
            "[Safety Clamp] Caps how much raising/lowering a stock in WeaponCustomizer can change vertical bore-axis height so dragging a stock can't create zero-recoil exploits.",
            new AcceptableValueRange<float>(0.0f, 35.0f), new ConfigurationManagerAttributes { Order = 10, IsAdvanced = true }));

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
            "[UI / X-Ray] Projects color-coded forces, 3D Center of Mass, optimal hand/LOP brackets, BCG stroke, and measured part mass bubbles live onto the rotating 3D gun in Inspect, Weapon Modding, and Edit Preset. Toggle anytime with F9 or the preview pill.",
            null, new ConfigurationManagerAttributes { Order = 70 }));

        ShowMainCameraXRay = config.Bind(secUi, "Show 3D X-Ray on Main Camera (FPS)", false, new ConfigDescription(
            "[UI / X-Ray] Projects the live 3D Physics X-Ray Rig directly onto your held weapon in first-person (Hideout shooting range or raid) with real-time recoil, live CoM depletion, shoulder swap, stance, and hip-fire updates. Toggle anytime in-game with F9.",
            null, new ConfigurationManagerAttributes { Order = 65 }));

        XRayShowInspectButton = config.Bind(secUi, "Show 3D X-Ray Button in Inspector", false, new ConfigDescription(
            "[UI / X-Ray] OFF (default) hides the floating 3D X-Ray toggle pill inside the Item Inspector window so it never crowds the preview or weight display (the hotkey still toggles X-Ray anywhere, and the pill stays visible in Weapon Modding and Edit Preset).",
            null, new ConfigurationManagerAttributes { Order = 62 }));

        Toggle3DXRayHotkey = config.Bind(secUi, "3D Physics X-Ray Toggle Hotkey", new KeyboardShortcut(KeyCode.F9), new ConfigDescription(
            "Hotkey to toggle the 3D Physics X-Ray Rig Overlay on/off (toggles Preview X-Ray in Inspect/Modding/Edit Preset, or Live Main-Camera X-Ray while holding a weapon in Hideout/raid).",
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
        Watch(EnableRecoilWalkDrag);
        Watch(RecoilWalkDragScale);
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
        Watch(GripPoseInfluence);
        Watch(PistolGripScale);
        Watch(HandguardInfluenceScale);
        Watch(UpperReceiverScale);
        Watch(ButtpadCushionScale);
        Watch(BufferTubeScale);
        Watch(WeaponCustomizerInfluence);
        Watch(VisualKickBackGain);
        Watch(PropellantGasScale);
        Watch(HorizontalJitterScale);
        Watch(ShoulderDriftScale);
        Watch(BcgChatterScale);
        Watch(InertiaClimbResist);
        Watch(StandingBalanceScale);
        Watch(BoreComShiftScale);
        Watch(SupportArmBiomechScale);
        Watch(FiringStaminaSoftFloor);
        Watch(StanceBonusScale);
        Watch(HipfirePenaltyScale);
        Watch(MovementPenaltyScale);
        Watch(ErgoInfluenceHalfSpan);
        Watch(MuzzleBrakeMaxGasCut);
        Watch(CompensatorMaxPortFrac);
        Watch(SuppressorMaxGasCut);
        Watch(StockBaseQuality);
        Watch(StockBoreTrimGain);
        Watch(ForegripRecoilGain);
        Watch(ReachInfluenceHalfSpan);
        Watch(GasBlockMaxBcgCut);
        Watch(TorsoPitchYieldRate);
        Watch(TorsoYawYieldRate);
        Watch(UnanchoredYawPenalty);
        Watch(RapidFireGripShift);
        Watch(PistolForearmInertia);
        Watch(WcMaxStockAxialCm);
        Watch(WcMaxStockVerticalMm);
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
        sim.Multipliers.GripPoseInfluence = GripPoseInfluence.Value;
        sim.Multipliers.PistolGripScale = PistolGripScale.Value;
        sim.Multipliers.HandguardInfluenceScale = HandguardInfluenceScale.Value;
        sim.Multipliers.UpperReceiverScale = UpperReceiverScale.Value;
        sim.Multipliers.ButtpadCushionScale = ButtpadCushionScale.Value;
        sim.Multipliers.BufferTubeScale = BufferTubeScale.Value;
        sim.Multipliers.WeaponCustomizerInfluence = WeaponCustomizerInfluence.Value;
        sim.Multipliers.PartParityScale = PartParityScale.Value;

        sim.Multipliers.VisualKickBackGain = VisualKickBackGain.Value;
        sim.Multipliers.PropellantGasScale = PropellantGasScale.Value;
        sim.Multipliers.HorizontalJitterScale = HorizontalJitterScale.Value;
        sim.Multipliers.ShoulderDriftScale = ShoulderDriftScale.Value;
        sim.Multipliers.BcgChatterScale = BcgChatterScale.Value;
        sim.Multipliers.InertiaClimbResist = InertiaClimbResist.Value;
        sim.Multipliers.StandingBalanceScale = StandingBalanceScale.Value;
        sim.Multipliers.BoreComShiftScale = BoreComShiftScale.Value;
        sim.Multipliers.SupportArmBiomechScale = SupportArmBiomechScale.Value;
        sim.Multipliers.StanceBonusScale = StanceBonusScale.Value;
        sim.Multipliers.HipfirePenaltyScale = HipfirePenaltyScale.Value;
        sim.Multipliers.MovementPenaltyScale = MovementPenaltyScale.Value;
        sim.Multipliers.ErgoInfluenceHalfSpan = ErgoInfluenceHalfSpan.Value;
        sim.Multipliers.MuzzleBrakeMaxGasCut = MuzzleBrakeMaxGasCut.Value;
        sim.Multipliers.CompensatorMaxPortFrac = CompensatorMaxPortFrac.Value;
        sim.Multipliers.SuppressorMaxGasCut = SuppressorMaxGasCut.Value;
        sim.Multipliers.StockBaseQuality = StockBaseQuality.Value;
        sim.Multipliers.StockBoreTrimGain = StockBoreTrimGain.Value;
        sim.Multipliers.ForegripRecoilGain = ForegripRecoilGain.Value;
        sim.Multipliers.ReachInfluenceHalfSpan = ReachInfluenceHalfSpan.Value;
        sim.Multipliers.GasBlockMaxBcgCut = GasBlockMaxBcgCut.Value;
        sim.Multipliers.TorsoPitchYieldRate = TorsoPitchYieldRate.Value;
        sim.Multipliers.TorsoYawYieldRate = TorsoYawYieldRate.Value;
        sim.Multipliers.UnanchoredYawPenalty = UnanchoredYawPenalty.Value;
        sim.Multipliers.RapidFireGripShift = RapidFireGripShift.Value;
        sim.Multipliers.PistolForearmInertia = PistolForearmInertia.Value;
        sim.Multipliers.WcMaxStockAxialCm = WcMaxStockAxialCm.Value;
        sim.Multipliers.WcMaxStockVerticalMm = WcMaxStockVerticalMm.Value;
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
            CompensatorScale = CompensatorScale.Value,
            SuppressorBackpressureScale = SuppressorBackpressureScale.Value,
            StockCouplingScale = StockCouplingScale.Value,
            ForegripLeverageScale = ForegripLeverageScale.Value,
            GripPoseInfluence = GripPoseInfluence.Value,
            PistolGripScale = PistolGripScale.Value,
            HandguardInfluenceScale = HandguardInfluenceScale.Value,
            UpperReceiverScale = UpperReceiverScale.Value,
            ButtpadCushionScale = ButtpadCushionScale.Value,
            BufferTubeScale = BufferTubeScale.Value,
            WeaponCustomizerInfluence = WeaponCustomizerInfluence.Value,
            PartParityScale = PartParityScale.Value,
            VisualKickBackGain = VisualKickBackGain.Value,
            PropellantGasScale = PropellantGasScale.Value,
            HorizontalJitterScale = HorizontalJitterScale.Value,
            ShoulderDriftScale = ShoulderDriftScale.Value,
            BcgChatterScale = BcgChatterScale.Value,
            InertiaClimbResist = InertiaClimbResist.Value,
            StandingBalanceScale = StandingBalanceScale.Value,
            BoreComShiftScale = BoreComShiftScale.Value,
            SupportArmBiomechScale = SupportArmBiomechScale.Value,
            StanceBonusScale = StanceBonusScale.Value,
            HipfirePenaltyScale = HipfirePenaltyScale.Value,
            MovementPenaltyScale = MovementPenaltyScale.Value,
            ErgoInfluenceHalfSpan = ErgoInfluenceHalfSpan.Value,
            MuzzleBrakeMaxGasCut = MuzzleBrakeMaxGasCut.Value,
            CompensatorMaxPortFrac = CompensatorMaxPortFrac.Value,
            SuppressorMaxGasCut = SuppressorMaxGasCut.Value,
            StockBaseQuality = StockBaseQuality.Value,
            StockBoreTrimGain = StockBoreTrimGain.Value,
            ForegripRecoilGain = ForegripRecoilGain.Value,
            ReachInfluenceHalfSpan = ReachInfluenceHalfSpan.Value,
            GasBlockMaxBcgCut = GasBlockMaxBcgCut.Value,
            TorsoPitchYieldRate = TorsoPitchYieldRate.Value,
            TorsoYawYieldRate = TorsoYawYieldRate.Value,
            UnanchoredYawPenalty = UnanchoredYawPenalty.Value,
            RapidFireGripShift = RapidFireGripShift.Value,
            PistolForearmInertia = PistolForearmInertia.Value,
            WcMaxStockAxialCm = WcMaxStockAxialCm.Value,
            WcMaxStockVerticalMm = WcMaxStockVerticalMm.Value,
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
