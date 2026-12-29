using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Client.UI;
using PhysicallyAccurateRecoil.Core;
using SPT.Reflection.Patching;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhysicallyAccurateRecoil.Client;

[BepInPlugin(ModInfo.Guid, "Physically Accurate Recoil", ModInfo.Version)]
[BepInDependency("com.SPT.core", "4.1.0")]
[BepInDependency("com.fika.headless", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.tyfon.weaponcustomizer", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BaseUnityPlugin
{
    private const string FikaHeadlessGuid = "com.fika.headless";
    private const string FikaCoreGuid = "com.fika.core";

    internal static ManualLogSource Log = null!;
    private bool _initialized;
    private bool _wasLiveActive;
    private PatchManager? _patchManager;
    private PhysicsDebugHudBehaviour? _hudBehaviour;
    private ModdingSprayPreviewBehaviour? _sprayPreviewBehaviour;
    private Weapon3DPhysicsOverlayBehaviour? _xrayBehaviour;

    private void Awake()
    {
        Log = Logger;

        // PAR is 100% local-human-player-only. Stay cleanly dormant on FIKA Headless / batchmode hosts
        // (0 Harmony hooks, 0 MonoBehaviours, 0 Update/OnGUI overhead) without throwing so FikaModHandler
        // still sees the plugin registered if a server validates client plugin lists.
        if (Chainloader.PluginInfos.ContainsKey(FikaHeadlessGuid)
            || Application.isBatchMode
            || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Log.LogInfo("FIKA Headless / batchmode detected; Physically Accurate Recoil is local-player-only and will stay dormant (0 patches installed).");
            enabled = false;
            return;
        }

        string? pluginDir = Path.GetDirectoryName(Info.Location);
        string overridesDir = !string.IsNullOrEmpty(pluginDir) ? Path.Combine(pluginDir!, "overrides") : string.Empty;
        PartRuleSet rules = PartRuleRegistry.LoadFromDirectory(overridesDir);
        Log.LogInfo($"Loaded PAR rules: {string.Join(" + ", rules.LoadedFiles)} (partOverrides={rules.PartOverrides.Count}, weapons={rules.Weapons.Count}, calibers={rules.Calibers.Count})");
        for (int i = 0; i < rules.LoadErrors.Count; i++)
        {
            Log.LogWarning($"[Overrides] {rules.LoadErrors[i]}");
        }

        RecoilSettings.Init(Config);
        RecoilController.Init();
        WeaponInspectorUi.Init();

        _hudBehaviour = gameObject.AddComponent<PhysicsDebugHudBehaviour>();
        _hudBehaviour.enabled = RecoilSettings.ShowDebugHud.Value && RecoilController.IsActive;
        RecoilSettings.ShowDebugHud.SettingChanged += (_, _) =>
        {
            if (_hudBehaviour != null)
                _hudBehaviour.enabled = RecoilSettings.ShowDebugHud.Value && RecoilController.IsActive;
        };

        _sprayPreviewBehaviour = gameObject.AddComponent<ModdingSprayPreviewBehaviour>();
        ModdingSprayPreviewOverlay.BindBehaviour(_sprayPreviewBehaviour);

        _xrayBehaviour = gameObject.AddComponent<Weapon3DPhysicsOverlayBehaviour>();
        Weapon3DPhysicsOverlay.BindBehaviour(_xrayBehaviour);

        _patchManager = new PatchManager(this, autoPatch: true);
        _patchManager.EnablePatches();
        _initialized = true;
    }

    private void Start()
    {
        if (!_initialized)
            return;

        // Runs after BepInEx Chainloader has loaded ALL plugins so coexisting mod checks
        // and WeaponCustomizer reflection never miss later-loaded assemblies.
        WeaponCustomizerBridge.Reprobe();
        WeaponCustomizerBridge.InstallLiveEditHooks(WeaponInspectorUi.OnWeaponCustomizerMoved);
        CheckCoexistingMods();

        Log.LogInfo($"Physically Accurate Recoil {ModInfo.DisplayVersion} loaded (Preset={RecoilSettings.AssistMode.Value}, WeaponCustomizer={(WeaponCustomizerBridge.IsAvailable ? "detected" : "not found")})");
    }

    private void Update()
    {
        if (!_initialized)
            return;

        bool liveActive = RecoilController.IsActive;
        if (liveActive != _wasLiveActive)
        {
            _wasLiveActive = liveActive;
            if (_hudBehaviour != null)
                _hudBehaviour.enabled = RecoilSettings.ShowDebugHud.Value && liveActive;
            Weapon3DPhysicsOverlay.UpdateBehaviourEnabled();
        }

        if (RecoilSettings.DebugHudHotkey.Value.IsDown())
        {
            // Only allow turning the HUD ON while live in first-person (always allow closing if open),
            // preventing dead/extracted FIKA players with legacy bare-F8 configs from popping the HUD on raid exit.
            if (RecoilSettings.ShowDebugHud.Value || liveActive)
                RecoilSettings.ShowDebugHud.Value = !RecoilSettings.ShowDebugHud.Value;
        }
        if (RecoilSettings.Toggle3DXRayHotkey.Value.IsDown())
        {
            if (Weapon3DPhysicsOverlay.HasActivePreview)
                RecoilSettings.Show3DPhysicsXRay.Value = !RecoilSettings.Show3DPhysicsXRay.Value;
            else if (RecoilSettings.ShowMainCameraXRay.Value || liveActive)
                RecoilSettings.ShowMainCameraXRay.Value = !RecoilSettings.ShowMainCameraXRay.Value;
        }

        RecoilController.OnUnityUpdate();
    }

    private void OnDestroy()
    {
        if (!_initialized)
            return;
        _initialized = false;

        _patchManager?.DisablePatches();
        _patchManager = null;
        RecoilController.ResetSession("Plugin unloaded");
        WeaponCustomizerBridge.Dispose();
        WeaponInspectorUi.Dispose();
        ModdingSprayPreviewOverlay.Dispose();
        Weapon3DPhysicsOverlay.Dispose();
        PhysicsDebugHud.Dispose();
    }

    private static bool IsBareKey(KeyboardShortcut ks, KeyCode key)
    {
        if (ks.MainKey != key)
            return false;
        foreach (KeyCode _ in ks.Modifiers)
            return false;
        return true;
    }

    private static void CheckCoexistingMods()
    {
        if (Chainloader.PluginInfos.ContainsKey(FikaCoreGuid))
        {
            if (IsBareKey(RecoilSettings.DebugHudHotkey.Value, KeyCode.F8)
                || IsBareKey(RecoilSettings.Toggle3DXRayHotkey.Value, KeyCode.F9))
            {
                Log.LogWarning("FIKA detected with legacy bare F8/F9 PAR hotkeys in your .cfg (collides with FIKA's ExtractKey F8 / FreeCamButton F9). Rebind them in F12 or reset to the Alt+F8 / Alt+F9 defaults.");
            }
        }

        foreach (string guid in Chainloader.PluginInfos.Keys)
        {
            string lower = guid.ToLowerInvariant();
            if (lower == ModInfo.Guid.ToLowerInvariant()
                || lower.Contains("common-lib")
                || lower.EndsWith("-lib")
                || lower.EndsWith(".api"))
                continue;

            if (lower.Contains("recoil") || lower.Contains("realism"))
            {
                Log.LogWarning($"Detected another recoil-modifying plugin ('{guid}'). Disable it or turn off its recoil module to avoid double recoil or hook conflicts.");
            }
        }
    }
}

/// <summary>
/// Dedicated MonoBehaviour owning OnGUI() so Unity skips native->managed OnGUI dispatch completely
/// whenever the Physics Debug HUD is disabled.
/// </summary>
internal sealed class PhysicsDebugHudBehaviour : MonoBehaviour
{
    private void OnGUI()
    {
        PhysicsDebugHud.Draw();
    }
}
