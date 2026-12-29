using System;
using System.Reflection;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Soft-reflection integration with com.tyfon.weaponcustomizer (zero hard DLL dependency).
/// Reads exact saved bone position deltas (Position - OriginalPosition) from any CustomizedMod
/// component attached to a weapon slot bone, and optionally hooks DraggableBone.OnDrag/OnEndDrag/Reset
/// so Weapon Modding & Edit Preset stats and 2D spray preview update live while sliding parts.
/// </summary>
internal static class WeaponCustomizerBridge
{
    private static bool _probed;
    private static bool _liveHooksInstalled;
    private static Harmony? _harmony;
    private static Type? _customizedModType;
    private static PropertyInfo? _customizationProp;
    private static FieldInfo? _origPosField;
    private static FieldInfo? _posField;
    private static Type? _draggableBoneType;
    private static FieldInfo? _draggableWeaponField;
    private static Action<Weapon, bool>? _onLiveMoveCallback;
    private static float _lastDragNotifyTime = -1f;

    public static bool IsAvailable
    {
        get
        {
            EnsureProbed();
            return _customizedModType != null && _customizationProp != null && _origPosField != null && _posField != null;
        }
    }

    /// <summary>
    /// Re-runs reflection discovery once all BepInEx plugins have finished loading in Start().
    /// Prevents permanent false-negative latching if our Awake() ran before Tyfon.WeaponCustomizer.
    /// </summary>
    public static void Reprobe()
    {
        if (_customizedModType != null && _customizationProp != null && _origPosField != null && _posField != null)
            return;
        _probed = false;
        EnsureProbed();
    }

    private static void EnsureProbed()
    {
        if (_probed)
            return;
        _probed = true;

        try
        {
            _customizedModType = Type.GetType("WeaponCustomizer.CustomizedMod, Tyfon.WeaponCustomizer", throwOnError: false);
            if (_customizedModType == null)
            {
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type? t = asm.GetType("WeaponCustomizer.CustomizedMod", throwOnError: false);
                    if (t != null)
                    {
                        _customizedModType = t;
                        break;
                    }
                }
            }

            if (_customizedModType == null)
                return;

            _customizationProp = _customizedModType.GetProperty("Customization", BindingFlags.Public | BindingFlags.Instance);
            if (_customizationProp == null)
                return;

            Type custType = _customizationProp.PropertyType;
            _origPosField = custType.GetField("OriginalPosition", BindingFlags.Public | BindingFlags.Instance);
            _posField = custType.GetField("Position", BindingFlags.Public | BindingFlags.Instance);

            _draggableBoneType = _customizedModType.Assembly.GetType("WeaponCustomizer.DraggableBone", throwOnError: false);
            _draggableWeaponField = _draggableBoneType?.GetField("_weapon", BindingFlags.NonPublic | BindingFlags.Instance);
        }
        catch
        {
            _customizedModType = null;
        }
    }

    /// <summary>
    /// Installs optional runtime Harmony postfixes on WeaponCustomizer.DraggableBone so sliding
    /// or resetting a grip/stock in Weapon Modding or Edit Preset updates PAR UI stats & 2D preview live.
    /// </summary>
    public static void InstallLiveEditHooks(Action<Weapon, bool> onWeaponMoved)
    {
        _onLiveMoveCallback = onWeaponMoved;
        if (_liveHooksInstalled)
            return;

        Reprobe();
        if (_draggableBoneType == null || _draggableWeaponField == null)
            return;

        try
        {
            var harmony = new Harmony(ModInfo.Guid + ".weaponcustomizer");
            MethodInfo? onDrag = AccessTools.Method(_draggableBoneType, "OnDrag");
            MethodInfo? onEndDrag = AccessTools.Method(_draggableBoneType, "OnEndDrag");
            MethodInfo? reset = AccessTools.Method(_draggableBoneType, "Reset");

            int patched = 0;
            if (onDrag != null)
            {
                harmony.Patch(onDrag, postfix: new HarmonyMethod(typeof(WeaponCustomizerBridge), nameof(OnDraggableDragPostfix)));
                patched++;
            }
            if (onEndDrag != null)
            {
                harmony.Patch(onEndDrag, postfix: new HarmonyMethod(typeof(WeaponCustomizerBridge), nameof(OnDraggableCommitPostfix)));
                patched++;
            }
            if (reset != null)
            {
                harmony.Patch(reset, postfix: new HarmonyMethod(typeof(WeaponCustomizerBridge), nameof(OnDraggableCommitPostfix)));
                patched++;
            }

            _liveHooksInstalled = patched > 0;
            if (_liveHooksInstalled)
            {
                _harmony = harmony;
                Plugin.Log.LogInfo($"WeaponCustomizer live UI hooks active ({patched} hooks)");
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"WeaponCustomizer live UI hook skipped: {ex.Message}");
        }
    }

    /// <summary>
    /// Unpatches the WeaponCustomizer live-edit Harmony instance cleanly on plugin unload.
    /// </summary>
    public static void Dispose()
    {
        _onLiveMoveCallback = null;
        if (_harmony != null)
        {
            try { _harmony.UnpatchSelf(); } catch { }
            _harmony = null;
        }
        _liveHooksInstalled = false;
    }

    private static void OnDraggableDragPostfix(object __instance)
    {
        float now = Time.unscaledTime;
        if (now - _lastDragNotifyTime < 0.075f)
            return;
        _lastDragNotifyTime = now;
        DispatchMove(__instance, isFinalCommit: false);
    }

    private static void OnDraggableCommitPostfix(object __instance)
    {
        _lastDragNotifyTime = Time.unscaledTime;
        DispatchMove(__instance, isFinalCommit: true);
    }

    private static void DispatchMove(object draggableBone, bool isFinalCommit)
    {
        if (_onLiveMoveCallback == null || _draggableWeaponField == null || draggableBone == null)
            return;
        try
        {
            if (_draggableWeaponField.GetValue(draggableBone) is Weapon weapon)
            {
                _onLiveMoveCallback(weapon, isFinalCommit);
            }
        }
        catch { }
    }

    /// <summary>
    /// Returns the unscaled parent-local position delta (Position - OriginalPosition) applied by
    /// WeaponCustomizer to <paramref name="bone"/>. Staying in parent-local space avoids EFT's
    /// RibcageScaleCurrent FOV scaling completely.
    /// </summary>
    public static bool TryGetLocalDelta(Transform? bone, out Vector3 localDeltaInParent)
    {
        localDeltaInParent = Vector3.zero;
        if (bone == null || bone.parent == null || !IsAvailable)
            return false;

        try
        {
            Component? comp = bone.GetComponent(_customizedModType!);
            if (comp == null)
                return false;

            object? custObj = _customizationProp!.GetValue(comp);
            if (custObj == null)
                return false;

            Vector3? orig = _origPosField!.GetValue(custObj) as Vector3?;
            Vector3? cur = _posField!.GetValue(custObj) as Vector3?;
            if (!orig.HasValue || !cur.HasValue)
                return false;

            Vector3 localDelta = cur.Value - orig.Value;
            if (localDelta.sqrMagnitude < 1e-8f
                || float.IsNaN(localDelta.x) || float.IsNaN(localDelta.y) || float.IsNaN(localDelta.z)
                || float.IsInfinity(localDelta.x) || float.IsInfinity(localDelta.y) || float.IsInfinity(localDelta.z))
                return false;

            localDeltaInParent = localDelta;
            return true;
        }
        catch
        {
            localDeltaInParent = Vector3.zero;
            return false;
        }
    }

    public static bool TryGetWorldDelta(Transform? bone, out Vector3 worldDelta)
    {
        worldDelta = Vector3.zero;
        if (!TryGetLocalDelta(bone, out Vector3 localDelta) || bone == null || bone.parent == null)
            return false;
        worldDelta = bone.parent.TransformVector(localDelta);
        return true;
    }
}
