using System;
using System.Reflection;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Soft-reflection integration with com.tyfon.weaponcustomizer (zero hard DLL dependency).
/// Reads exact saved bone position deltas (Position - OriginalPosition) from any CustomizedMod
/// component attached to a weapon slot bone, returning safe zeros if the mod is absent or changes.
/// </summary>
internal static class WeaponCustomizerBridge
{
    private static bool _probed;
    private static Type? _customizedModType;
    private static PropertyInfo? _customizationProp;
    private static FieldInfo? _origPosField;
    private static FieldInfo? _posField;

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
        }
        catch
        {
            _customizedModType = null;
        }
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
