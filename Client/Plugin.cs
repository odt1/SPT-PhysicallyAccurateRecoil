using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Client.UI;
using PhysicallyAccurateRecoil.Core;
using SPT.Reflection.Patching;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client;

[BepInPlugin(ModInfo.Guid, "Physically Accurate Recoil", ModInfo.Version)]
[BepInDependency("com.SPT.core", "4.1.0")]
[BepInDependency("com.tyfon.weaponcustomizer", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log = null!;
    private PhysicsDebugHudBehaviour? _hudBehaviour;
    private ModdingSprayPreviewBehaviour? _sprayPreviewBehaviour;
    private Weapon3DPhysicsOverlayBehaviour? _xrayBehaviour;

    private void Awake()
    {
        Log = Logger;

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
        _hudBehaviour.enabled = RecoilSettings.ShowDebugHud.Value;
        RecoilSettings.ShowDebugHud.SettingChanged += (_, _) =>
        {
            if (_hudBehaviour != null)
                _hudBehaviour.enabled = RecoilSettings.ShowDebugHud.Value;
        };

        _sprayPreviewBehaviour = gameObject.AddComponent<ModdingSprayPreviewBehaviour>();
        ModdingSprayPreviewOverlay.BindBehaviour(_sprayPreviewBehaviour);

        _xrayBehaviour = gameObject.AddComponent<Weapon3DPhysicsOverlayBehaviour>();
        Weapon3DPhysicsOverlay.BindBehaviour(_xrayBehaviour);

        new PatchManager(this, autoPatch: true).EnablePatches();
    }

    private void Start()
    {
        // Runs after BepInEx Chainloader has loaded ALL plugins so coexisting mod checks
        // and WeaponCustomizer reflection never miss later-loaded assemblies.
        WeaponCustomizerBridge.Reprobe();
        WeaponCustomizerBridge.InstallLiveEditHooks(WeaponInspectorUi.OnWeaponCustomizerMoved);
        CheckCoexistingMods();

        Log.LogInfo($"Physically Accurate Recoil {ModInfo.DisplayVersion} loaded (Preset={RecoilSettings.AssistMode.Value}, WeaponCustomizer={(WeaponCustomizerBridge.IsAvailable ? "detected" : "not found")})");
    }

    private void Update()
    {
        if (RecoilSettings.DebugHudHotkey.Value.IsDown())
        {
            RecoilSettings.ShowDebugHud.Value = !RecoilSettings.ShowDebugHud.Value;
        }
        if (RecoilSettings.Toggle3DXRayHotkey.Value.IsDown())
        {
            if (Weapon3DPhysicsOverlay.HasActivePreview)
                RecoilSettings.Show3DPhysicsXRay.Value = !RecoilSettings.Show3DPhysicsXRay.Value;
            else if (RecoilController.IsActive)
                RecoilSettings.ShowMainCameraXRay.Value = !RecoilSettings.ShowMainCameraXRay.Value;
        }

        RecoilController.OnUnityUpdate();
    }

    private void OnDestroy()
    {
        RecoilController.ResetSession("Plugin unloaded");
        WeaponCustomizerBridge.Dispose();
        WeaponInspectorUi.Dispose();
        ModdingSprayPreviewOverlay.Dispose();
        Weapon3DPhysicsOverlay.Dispose();
        PhysicsDebugHud.Dispose();
    }

    private static void CheckCoexistingMods()
    {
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
/// whenever the F8 Physics HUD is disabled.
/// </summary>
internal sealed class PhysicsDebugHudBehaviour : MonoBehaviour
{
    private void OnGUI()
    {
        PhysicsDebugHud.Draw();
    }
}
