using System;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Animations;
using EFT.Animations.NewRecoil;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.WeaponModding;
using HarmonyLib;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.UI;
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

internal sealed class BreathEffectorOnShotPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(BreathEffector), nameof(BreathEffector.OnShot));
    }

    [PatchPrefix]
    private static bool Prefix(BreathEffector __instance)
    {
        return !RecoilController.ShouldSuppressVanillaBreathOnShot(__instance);
    }
}

internal sealed class FirearmUpdateHipInaccuracyPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(Player.FirearmController),
            nameof(Player.FirearmController.UpdateHipInaccuracy));
    }

    [PatchPostfix]
    private static void Postfix(Player.FirearmController __instance)
    {
        RecoilController.OnAfterUpdateHipInaccuracy(__instance);
    }
}

internal sealed class PwaUpdateWeaponVariablesPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(ProceduralWeaponAnimation),
            nameof(ProceduralWeaponAnimation.UpdateWeaponVariables));
    }

    [PatchPrefix]
    private static void Prefix(ProceduralWeaponAnimation __instance)
    {
        RecoilController.BeginUpdateWeaponVariables(__instance);
    }

    [PatchPostfix]
    private static void Postfix(ProceduralWeaponAnimation __instance)
    {
        RecoilController.OnAfterUpdateWeaponVariables(__instance);
    }

    [PatchFinalizer]
    private static void Finalizer(ProceduralWeaponAnimation __instance)
    {
        RecoilController.EndUpdateWeaponVariables(__instance);
    }
}

internal sealed class PwaUpdateSwayFactorsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(ProceduralWeaponAnimation),
            nameof(ProceduralWeaponAnimation.UpdateSwayFactors));
    }

    [PatchPostfix]
    private static void Postfix(ProceduralWeaponAnimation __instance)
    {
        RecoilController.OnAfterUpdateSwayFactors(__instance);
    }
}

internal sealed class PwaUpdateSwaySettingsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(ProceduralWeaponAnimation),
            nameof(ProceduralWeaponAnimation.UpdateSwaySettings));
    }

    [PatchPostfix]
    private static void Postfix(ProceduralWeaponAnimation __instance)
    {
        RecoilController.OnAfterUpdateSwaySettings(__instance);
    }
}

internal sealed class PhysicalAimPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(Physical),
            nameof(Physical.Aim),
            new[] { typeof(float) });
    }

    [PatchPrefix]
    private static void Prefix(Physical __instance, ref float mass)
    {
        RecoilController.OnBeforePhysicalAim(__instance, ref mass);
    }
}

internal sealed class MovementDirectApplyMotionPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(MovementContext),
            nameof(MovementContext.DirectApplyMotion),
            new[] { typeof(Vector3), typeof(float) });
    }

    [PatchPrefix]
    private static void Prefix(MovementContext __instance, ref Vector3 motion, float deltaTime)
    {
        RecoilController.OnBeforeDirectApplyMotion(__instance, ref motion, deltaTime);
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
    private static void Prefix(GameWorld __instance)
    {
        if (Singleton<GameWorld>.Instantiated && !ReferenceEquals(Singleton<GameWorld>.Instance, __instance))
            return;

        RecoilController.ResetSession("Raid/Hideout ended");
        ModdingSprayPreviewOverlay.DetachPanel(null);
        Weapon3DPhysicsOverlay.OnWeaponPreviewHidden(null);
    }
}

// =============================================================================
// IN-GAME WEAPON INSPECTOR, MOD CARD & MODDING 2D SPRAY PREVIEW HOOKS
// =============================================================================

internal sealed class ItemSpecRecreateAttributeBarsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.RecreateAttributeBars));
    }

    [PatchPrefix]
    private static void Prefix(ItemSpecificationPanel __instance)
    {
        WeaponInspectorUi.OnBeforeItemSpecRecreate(__instance);
    }
}

internal sealed class ItemSpecComparePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ItemSpecificationPanel), nameof(ItemSpecificationPanel.Compare), new[] { typeof(Item) });
    }

    [PatchPrefix]
    private static void Prefix(ItemSpecificationPanel __instance, Item compareItem)
    {
        WeaponInspectorUi.OnBeforeItemSpecCompare(__instance, compareItem);
    }
}

internal sealed class CharacteristicsInstantiateFieldsPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(CharacteristicsPanel),
            nameof(CharacteristicsPanel.InstantiateItemFields),
            new[] { typeof(Item), typeof(Item) });
    }

    [PatchPrefix]
    private static void Prefix(Item item, Item compareItem)
    {
        WeaponInspectorUi.OnBeforeCharacteristicsInstantiate(item, compareItem);
    }

    [PatchPostfix]
    private static void Postfix(CharacteristicsPanel __instance, Item item, Item compareItem)
    {
        WeaponInspectorUi.OnAfterCharacteristicsInstantiate(__instance, item, compareItem);
    }
}

internal sealed class CharacteristicsComparePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(CharacteristicsPanel),
            nameof(CharacteristicsPanel.OnCompareRequired),
            new[] { typeof(Item), typeof(Slot) });
    }

    [PatchPostfix]
    private static void Postfix(CharacteristicsPanel __instance, Item compareWith)
    {
        WeaponInspectorUi.OnAfterCharacteristicsCompare(__instance, compareWith);
    }
}

internal sealed class CharacteristicsResetComparePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(CharacteristicsPanel),
            nameof(CharacteristicsPanel.ResetCompare),
            new[] { typeof(Slot) });
    }

    [PatchPostfix]
    private static void Postfix(CharacteristicsPanel __instance)
    {
        WeaponInspectorUi.OnAfterCharacteristicsResetCompare(__instance);
    }
}

internal sealed class CharacteristicsClosePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(CharacteristicsPanel), nameof(CharacteristicsPanel.Close));
    }

    [PatchPostfix]
    private static void Postfix(CharacteristicsPanel __instance)
    {
        WeaponInspectorUi.OnAfterCharacteristicsClose(__instance);
    }
}

internal sealed class ItemUpdateAttributesPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(Item), nameof(Item.UpdateAttributes));
    }

    [PatchPrefix]
    private static void Prefix(Item __instance)
    {
        WeaponInspectorUi.InvalidateItemCache(__instance);
    }
}

internal sealed class CompactCharacteristicSetValuesPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(CompactCharacteristicPanel), nameof(CompactCharacteristicPanel.SetValues));
    }

    [PatchPostfix]
    private static void Postfix(CompactCharacteristicPanel __instance)
    {
        WeaponInspectorUi.OnAfterCompactSetValues(__instance);
    }
}

internal sealed class StaticIconsAttributeIconPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(StaticIcons), nameof(StaticIcons.GetAttributeIcon), new[] { typeof(Enum) });
    }

    [PatchPrefix]
    private static void Prefix(ref Enum id)
    {
        if (WeaponInspectorUi.TryMapParIconId(id, out EItemAttributeId mapped))
        {
            id = mapped;
        }
    }
}

internal sealed class WeaponPreviewPositionPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(
            typeof(WeaponPreview),
            nameof(WeaponPreview.PositionGameObject),
            new[] { typeof(GameObject), typeof(Vector3?) });
    }

    [PatchPostfix]
    private static void Postfix(WeaponPreview __instance, GameObject itemGameObject)
    {
        WeaponInspectorUi.OnWeaponPreviewPositioned(__instance, itemGameObject);
    }
}

internal sealed class WeaponPreviewHidePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(WeaponPreview), nameof(WeaponPreview.Hide));
    }

    [PatchPostfix]
    private static void Postfix(WeaponPreview __instance)
    {
        WeaponInspectorUi.OnWeaponPreviewHidden(__instance);
        Weapon3DPhysicsOverlay.OnWeaponPreviewHidden(__instance);
    }
}

internal sealed class FoldableSetFoldedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(FoldableComponent), nameof(FoldableComponent.SetFolded), new[] { typeof(bool) });
    }

    [PatchPostfix]
    private static void Postfix(FoldableComponent __instance)
    {
        WeaponInspectorUi.OnAfterFoldableSetFolded(__instance);
    }
}

internal sealed class CameraImageInitCameraPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(CameraImage), nameof(CameraImage.InitCamera), new[] { typeof(Camera) });
    }

    [PatchPostfix]
    private static void Postfix(CameraImage __instance, Camera cam)
    {
        Weapon3DPhysicsOverlay.OnCameraImageInit(__instance, cam);
    }
}

internal sealed class CameraViewporterOnEnablePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(CameraViewporter), nameof(CameraViewporter.OnEnable));
    }

    [PatchPostfix]
    private static void Postfix(CameraViewporter __instance)
    {
        Weapon3DPhysicsOverlay.OnCameraViewporterState(__instance, active: true);
    }
}

internal sealed class CameraViewporterOnDisablePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(CameraViewporter), nameof(CameraViewporter.OnDisable));
    }

    [PatchPostfix]
    private static void Postfix(CameraViewporter __instance)
    {
        Weapon3DPhysicsOverlay.OnCameraViewporterState(__instance, active: false);
    }
}
