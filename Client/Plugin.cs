using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Client.UI;
using SPT.Reflection.Patching;

namespace PhysicallyAccurateRecoil.Client;

[BepInPlugin(ModInfo.Guid, "Physically Accurate Recoil", ModInfo.Version)]
[BepInDependency("com.SPT.core", "4.1.0")]
public class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log = null!;

    private void Awake()
    {
        Log = Logger;

        RecoilSettings.Init(Config);
        RecoilController.Init();

        CheckCoexistingMods();

        new PatchManager(this, autoPatch: true).EnablePatches();

        Log.LogInfo($"Physically Accurate Recoil {ModInfo.Version} loaded (Preset={RecoilSettings.AssistMode.Value}, WeaponCustomizer={(WeaponCustomizerBridge.IsAvailable ? "detected" : "not found")})");
    }

    private void Update()
    {
        if (RecoilSettings.DebugHudHotkey.Value.IsDown())
        {
            RecoilSettings.ShowDebugHud.Value = !RecoilSettings.ShowDebugHud.Value;
        }

        RecoilController.OnUnityUpdate();
    }

    private void OnGUI()
    {
        PhysicsDebugHud.Draw();
    }

    private void OnDestroy()
    {
        RecoilController.ResetSession("Plugin unloaded");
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
