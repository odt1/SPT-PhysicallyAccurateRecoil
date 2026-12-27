using System.Reflection;
using EFT;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using EFT.InventoryLogic;
using HarmonyLib;
using PhysicallyAccurateRecoil.Client.Runtime;
using SPT.Reflection.Patching;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Patches;

internal sealed class ShotEffectorSubscribePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ShotEffector), nameof(ShotEffector.SubscribeToWeapon));
    }

    [PatchPostfix]
    private static void Postfix(
        ShotEffector __instance,
        IWeapon activeWeapon,
        Weapon mainWeaponInHands,
        Player.FirearmController firearms)
    {
        RecoilController.OnSubscribeToWeapon(__instance, activeWeapon, mainWeaponInHands, firearms);
    }
}

internal sealed class ShotEffectorParamsChangedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ShotEffector), nameof(ShotEffector.OnWeaponParametersChanged));
    }

    [PatchPostfix]
    private static void Postfix(ShotEffector __instance)
    {
        RecoilController.OnWeaponParametersChanged(__instance);
    }
}

internal sealed class FirearmShotPrefixPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(Player.FirearmController),
            nameof(Player.FirearmController.Shot),
            new[] { typeof(Weapon), typeof(Ammo), typeof(int), typeof(bool) });
    }

    [PatchPrefix]
    private static void Prefix(Player.FirearmController __instance, Weapon weapon, Ammo ammo, bool multiShot)
    {
        RecoilController.OnFirearmShot(__instance, weapon, ammo, multiShot);
    }
}

internal sealed class FirearmLauncherShotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(Player.FirearmController),
            nameof(Player.FirearmController.LauncherShot),
            new[] { typeof(Launcher), typeof(Ammo) });
    }

    [PatchPrefix]
    private static void Prefix(Player.FirearmController __instance)
    {
        RecoilController.OnLauncherShot(__instance);
    }
}

internal sealed class NewRecoilAddForcePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(NewRecoilShotEffect),
            nameof(NewRecoilShotEffect.AddRecoilForce),
            new[] { typeof(float) });
    }

    [PatchPrefix]
    private static bool Prefix(NewRecoilShotEffect __instance, float incomingForce)
    {
        return !RecoilController.TryHandleAddRecoilForce(__instance, incomingForce);
    }
}

internal sealed class NewRecoilFixedUpdatePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(NewRecoilShotEffect),
            nameof(NewRecoilShotEffect.FixedUpdate),
            new[] { typeof(float) });
    }

    [PatchPrefix]
    private static bool Prefix(NewRecoilShotEffect __instance, float deltaTime)
    {
        return !RecoilController.TryHandleFixedUpdate(__instance, deltaTime);
    }
}

internal sealed class PwaSuppressCameraFollowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(ProceduralWeaponAnimation),
            nameof(ProceduralWeaponAnimation.AddHandRecoilRotateToCamera),
            new[] { typeof(float) });
    }

    [PatchPrefix]
    private static bool Prefix(ProceduralWeaponAnimation __instance)
    {
        return !RecoilController.ShouldSuppressVanillaCameraFollow(__instance);
    }
}

internal sealed class PwaClearPreviousWeaponPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(ProceduralWeaponAnimation),
            nameof(ProceduralWeaponAnimation.ClearPreviousWeapon));
    }

    [PatchPostfix]
    private static void Postfix(ProceduralWeaponAnimation __instance)
    {
        RecoilController.OnClearPreviousWeapon(__instance);
    }
}

internal sealed class PlayerRotatePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(Player),
            nameof(Player.Rotate),
            new[] { typeof(Vector2), typeof(bool) });
    }

    [PatchPrefix]
    private static void Prefix(Player __instance, out Vector2 __state)
    {
        __state = RecoilController.BeginLocalPlayerRotate(__instance);
    }

    [PatchPostfix]
    private static void Postfix(Player __instance, Vector2 __state)
    {
        RecoilController.EndLocalPlayerRotate(__instance, __state);
    }
}

internal sealed class GameWorldDisposeResetPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(GameWorld), nameof(GameWorld.Dispose));
    }

    [PatchPrefix]
    private static void Prefix()
    {
        RecoilController.ResetSession("Raid/Hideout ended");
    }
}
