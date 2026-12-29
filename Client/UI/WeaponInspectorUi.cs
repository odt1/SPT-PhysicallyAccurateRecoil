using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using EFT.AssetsManager;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.WeaponModding;
using HarmonyLib;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Client.Runtime;
using PhysicallyAccurateRecoil.Client.Synthesis;
using PhysicallyAccurateRecoil.Core;
using UnityEngine;

namespace PhysicallyAccurateRecoil.Client.UI;

/// <summary>
/// Unified Weapon Inspector, Mod Card, and Weapon Modding / Edit Preset UI rework.
///
/// Key guarantees:
/// - Keeps EFT's native RecoilUp / RecoilBack attributes alive in item.Attributes (simply hidden via
///   DisplayType = Special while active) so third-party mods querying them never NRE.
/// - Fully reversible live when Enable Mod or Rework Weapon UI is toggled OFF.
/// - Reuses EFT's native StaticIcons sprites via GetAttributeIcon Prefix (zero missing-sprite error spam).
/// - Refreshes CompactCharacteristicPanel._dataForTooltip on every SetValues() so plain-English hover
///   explanations stay accurate after in-place part swaps and never pass null into SimpleTooltip.Show.
/// - Formats exact signed compare deltas with color coding, fixing EFT's integer-rounded compare bug.
/// </summary>
internal static class WeaponInspectorUi
{
    // Custom EItemAttributeId codes well outside EFT's enum range; survive RangedItemAttribute.Clone().
    internal const EItemAttributeId AttrVerticalClimb = (EItemAttributeId)9001;
    internal const EItemAttributeId AttrHorizontalBounce = (EItemAttributeId)9002;
    internal const EItemAttributeId AttrKickEnergyBar = (EItemAttributeId)9003;
    internal const EItemAttributeId AttrControlLockBar = (EItemAttributeId)9004;
    internal const EItemAttributeId AttrKickChip = (EItemAttributeId)9005;
    internal const EItemAttributeId AttrActionChip = (EItemAttributeId)9006;
    internal const EItemAttributeId AttrMuzzleChip = (EItemAttributeId)9007;
    internal const EItemAttributeId AttrModRoleChip = (EItemAttributeId)9008;

    private const int ParIdMin = 9001;
    private const int ParIdMax = 9008;

    private const string HexBetter = "#54C1FF";
    private const string HexWorse = "#E84C4C";
    private const string HexAccent = "#F5BE4C";
    private const string HexMuted = "#9AA8B8";
    private const string HexGood = "#4CE080";
    private const string HexCyan = "#58CCFA";

    // Cached reflection handles (resolved once; zero per-frame allocations)
    private static readonly FieldInfo? SpecPanelItemField = AccessTools.Field(typeof(ItemSpecificationPanel), "_item");
    private static readonly FieldInfo? CharPanelItemField = AccessTools.Field(typeof(CharacteristicsPanel), "_item");
    private static readonly FieldInfo? CharPanelCompareField = AccessTools.Field(typeof(CharacteristicsPanel), "_compareItem");
    private static readonly FieldInfo? CompactAttrField = AccessTools.Field(typeof(CompactCharacteristicPanel), "ItemAttribute");
    private static readonly FieldInfo? CompactCompareAttrField = AccessTools.Field(typeof(CompactCharacteristicPanel), "CompareItemAttribute");
    private static readonly FieldInfo? CompactExaminedField = AccessTools.Field(typeof(CompactCharacteristicPanel), "Examined");
    private static readonly FieldInfo? CompactTooltipDataField = AccessTools.Field(typeof(CompactCharacteristicPanel), "_dataForTooltip");
    private static readonly FieldInfo? PreviewCurrentItemField = AccessTools.Field(typeof(WeaponPreview), "_currentItem");

    private sealed class SavedWeaponVanillaState
    {
        public ItemAttribute? RecoilUp;
        public Func<EItemAttributeDisplayType>? RecoilUpDisplayType;
        public ItemAttribute? RecoilBack;
        public Func<EItemAttributeDisplayType>? RecoilBackDisplayType;
        public ItemAttribute? Ergonomics;
        public Func<string>? ErgonomicsFullString;
        public bool AppliedExpandedBars;
        public RecoilUiFormat AppliedFormat;
        public bool IsPatched;
    }

    private sealed class SavedModVanillaState
    {
        public ItemAttribute? VanillaRecoil;
        public Func<string>? VanillaRecoilFullString;
        public bool IsPatched;
    }

    private sealed class CachedWeaponPreview
    {
        public int SettingsEpoch;
        public bool Dirty;
        public WeaponUiPreviewResult Result = null!;
        public EftWeaponSynthesizer.SynthesisDiagnostics Diag;
        public bool UsedDefaultAmmo;
    }

    private static readonly ConditionalWeakTable<Weapon, SavedWeaponVanillaState> WeaponStates = new();
    private static readonly ConditionalWeakTable<Mod, SavedModVanillaState> ModStates = new();
    private static readonly ConditionalWeakTable<Weapon, CachedWeaponPreview> PreviewCache = new();
    private static readonly ConditionalWeakTable<Weapon, EftWeaponSynthesizer.PreviewRigContext> PreviewRigs = new();
    private static readonly ConditionalWeakTable<Weapon, Weapon> CompareToBaseWeapon = new();
    private static readonly ConditionalWeakTable<Weapon, Weapon> BaseToCompareWeapon = new();

    private static int _settingsEpoch = 1;
    private static bool _initialized;
    private static bool _refreshingFromSettings;
    private static readonly List<WeakReference<ItemSpecificationPanel>> OpenSpecPanels = new(4);

    public static bool IsWeaponUiActive => RecoilSettings.Enabled.Value && RecoilSettings.ReworkWeaponUi.Value;
    public static bool IsModRolesActive => RecoilSettings.Enabled.Value && RecoilSettings.ReworkWeaponUi.Value && RecoilSettings.ShowAttachmentRoles.Value;

    public static void Init()
    {
        if (_initialized)
            return;
        _initialized = true;
        RecoilSettings.OnSettingsChanged += OnSettingsChanged;
    }

    public static void Dispose()
    {
        if (!_initialized)
            return;
        _initialized = false;
        RecoilSettings.OnSettingsChanged -= OnSettingsChanged;
        OpenSpecPanels.Clear();
    }

    private static void RegisterSpecPanel(ItemSpecificationPanel? panel)
    {
        if (panel == null)
            return;

        bool alreadyTracked = false;
        for (int i = OpenSpecPanels.Count - 1; i >= 0; i--)
        {
            if (!OpenSpecPanels[i].TryGetTarget(out ItemSpecificationPanel? existing) || existing == null || existing.gameObject == null)
            {
                OpenSpecPanels.RemoveAt(i);
                continue;
            }
            if (ReferenceEquals(existing, panel))
                alreadyTracked = true;
        }

        if (!alreadyTracked)
            OpenSpecPanels.Add(new WeakReference<ItemSpecificationPanel>(panel));
    }

    private static void RefreshOpenSpecPanelsForWeapon(Weapon? filterWeapon)
    {
        for (int i = OpenSpecPanels.Count - 1; i >= 0; i--)
        {
            if (!OpenSpecPanels[i].TryGetTarget(out ItemSpecificationPanel? sp) || sp == null || sp.gameObject == null)
            {
                OpenSpecPanels.RemoveAt(i);
                continue;
            }
            if (!sp.gameObject.activeInHierarchy)
                continue;
            if (filterWeapon != null && (SpecPanelItemField == null || !ReferenceEquals(SpecPanelItemField.GetValue(sp), filterWeapon)))
                continue;
            sp.RecreateAttributeBars();
        }
    }

    private static void OnSettingsChanged()
    {
        _settingsEpoch++;
        if (_refreshingFromSettings)
            return;
        _refreshingFromSettings = true;
        try
        {
            ModdingSprayPreviewOverlay.OnSettingsChanged();
            Weapon3DPhysicsOverlay.OnSettingsChanged();
            RefreshOpenSpecPanelsForWeapon(filterWeapon: null);
        }
        catch { }
        finally
        {
            _refreshingFromSettings = false;
        }
    }

    public static bool IsParAttributeId(Enum? id)
    {
        if (id is EItemAttributeId attrId)
        {
            int v = (int)attrId;
            return v >= ParIdMin && v <= ParIdMax;
        }
        return false;
    }

    public static bool TryMapParIconId(Enum? id, out EItemAttributeId mapped)
    {
        if (id is EItemAttributeId attrId)
        {
            switch (attrId)
            {
                case AttrVerticalClimb:
                    mapped = EItemAttributeId.RecoilUp;
                    return true;
                case AttrHorizontalBounce:
                    mapped = EItemAttributeId.RecoilBack;
                    return true;
                case AttrKickEnergyBar:
                case AttrKickChip:
                    mapped = EItemAttributeId.Weight;
                    return true;
                case AttrControlLockBar:
                    mapped = EItemAttributeId.Ergonomics;
                    return true;
                case AttrActionChip:
                    mapped = EItemAttributeId.WeaponFireType;
                    return true;
                case AttrMuzzleChip:
                    mapped = EItemAttributeId.CenterOfImpact;
                    return true;
                case AttrModRoleChip:
                    mapped = EItemAttributeId.Recoil;
                    return true;
            }
        }
        mapped = default;
        return false;
    }

    public static void InvalidateItemCache(Item? item)
    {
        if (item == null)
            return;

        if (item is Weapon weapon)
        {
            if (PreviewCache.TryGetValue(weapon, out CachedWeaponPreview cached))
                cached.Dirty = true;
            return;
        }

        try
        {
            if (item.CurrentAddress != null && item.GetRootItem() is Weapon rootWeapon
                && PreviewCache.TryGetValue(rootWeapon, out CachedWeaponPreview rootCached))
            {
                rootCached.Dirty = true;
            }
        }
        catch { }
    }

    private static bool IsWeaponTrackedLocally(Weapon weapon)
    {
        if (ReferenceEquals(weapon, RecoilController.ActiveWeapon))
            return true;
        if (PreviewCache.TryGetValue(weapon, out _)
            || PreviewRigs.TryGetValue(weapon, out _)
            || BaseToCompareWeapon.TryGetValue(weapon, out _)
            || CompareToBaseWeapon.TryGetValue(weapon, out _))
            return true;

        for (int i = OpenSpecPanels.Count - 1; i >= 0; i--)
        {
            if (OpenSpecPanels[i].TryGetTarget(out ItemSpecificationPanel? panel) && panel != null)
            {
                if (SpecPanelItemField?.GetValue(panel) is Weapon panelWeapon && ReferenceEquals(panelWeapon, weapon))
                    return true;
            }
        }

        return false;
    }

    public static void OnAfterFoldableSetFolded(FoldableComponent? foldable)
    {
        Item? item = foldable?.Item;
        if (item == null)
            return;

        try
        {
            Weapon? weapon = item as Weapon;
            if (weapon == null && item.CurrentAddress != null)
                weapon = item.GetRootItem() as Weapon;
            if (weapon == null || !IsWeaponTrackedLocally(weapon))
                return;

            InvalidateItemCache(weapon);

            if (IsWeaponUiActive || ModdingSprayPreviewOverlay.IsOverlayWanted || RecoilSettings.Show3DPhysicsXRay.Value)
            {
                RefreshWeaponAndPairedCompare(weapon);
                if (IsWeaponUiActive)
                    RefreshOpenSpecPanelsForWeapon(weapon);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] Foldable SetFolded refresh skipped: {ex.Message}");
        }
    }

    public static void OnBeforeItemSpecRecreate(ItemSpecificationPanel? panel)
    {
        if (panel == null || SpecPanelItemField == null)
            return;
        RegisterSpecPanel(panel);
        try
        {
            if (SpecPanelItemField.GetValue(panel) is Item item)
            {
                InvalidateItemCache(item);
                SyncItemAttributes(item);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] RecreateAttributeBars sync skipped: {ex.Message}");
        }
    }

    public static void OnBeforeItemSpecCompare(ItemSpecificationPanel? panel, Item? compareItem)
    {
        if (panel != null)
            RegisterSpecPanel(panel);
        if (compareItem == null)
            return;
        try
        {
            if (panel != null && SpecPanelItemField?.GetValue(panel) is Weapon baseW
                && compareItem is Weapon cmpW
                && !ReferenceEquals(baseW, cmpW))
            {
                CompareToBaseWeapon.Remove(cmpW);
                CompareToBaseWeapon.Add(cmpW, baseW);
                BaseToCompareWeapon.Remove(baseW);
                BaseToCompareWeapon.Add(baseW, cmpW);
            }
            SyncItemAttributes(compareItem);
            InvalidateItemCache(compareItem);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] ItemSpec Compare sync skipped: {ex.Message}");
        }
    }

    public static void OnBeforeCharacteristicsInstantiate(Item? item, Item? compareItem)
    {
        try
        {
            if (item is Weapon baseW && compareItem is Weapon cmpW && !ReferenceEquals(baseW, cmpW))
            {
                CompareToBaseWeapon.Remove(cmpW);
                CompareToBaseWeapon.Add(cmpW, baseW);
                BaseToCompareWeapon.Remove(baseW);
                BaseToCompareWeapon.Add(baseW, cmpW);
            }
            if (item != null)
            {
                InvalidateItemCache(item);
                SyncItemAttributes(item);
            }
            if (compareItem != null)
            {
                InvalidateItemCache(compareItem);
                SyncItemAttributes(compareItem);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] CharacteristicsPanel sync skipped: {ex.Message}");
        }
    }

    /// <summary>
    /// Called after WeaponPreview.PositionGameObject finishes spawning a 3D preview prefab
    /// (Inspect, Weapon Modding, and Edit Preset). Captures its ContainerCollectionView + Fireport
    /// so PAR stats & 2D Spray Preview reflect exact 3D geometry and WeaponCustomizer bone offsets!
    /// </summary>
    public static void OnWeaponPreviewPositioned(WeaponPreview? preview, GameObject? itemGameObject)
    {
        if (preview == null || PreviewCurrentItemField == null)
            return;

        if (itemGameObject == null)
        {
            Weapon3DPhysicsOverlay.OnWeaponPreviewHidden(preview);
            return;
        }

        try
        {
            if (PreviewCurrentItemField.GetValue(preview) is not Weapon weapon)
            {
                Weapon3DPhysicsOverlay.OnWeaponPreviewHidden(preview);
                return;
            }

            AssetPoolObject? apo = itemGameObject.GetComponent<AssetPoolObject>()
                ?? itemGameObject.GetComponentInChildren<AssetPoolObject>(true);
            ContainerCollectionView? ccv = apo != null ? apo.ContainerCollectionView : null;
            Transform? fireport = FindFireportTransform(itemGameObject.transform);
            if (ccv == null || fireport == null)
            {
                Weapon3DPhysicsOverlay.OnWeaponPreviewHidden(preview);
                return;
            }

            var ctx = new EftWeaponSynthesizer.PreviewRigContext(weapon, itemGameObject.transform, fireport, ccv, apo);
            PreviewRigs.Remove(weapon);
            PreviewRigs.Add(weapon, ctx);
            Weapon3DPhysicsOverlay.BindPreview(preview, weapon, ctx);

            if (IsWeaponUiActive || ModdingSprayPreviewOverlay.IsOverlayWanted || RecoilSettings.Show3DPhysicsXRay.Value)
            {
                RefreshWeaponAndPairedCompare(weapon);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] WeaponPreview rig bind skipped: {ex.Message}");
        }
    }

    /// <summary>
    /// Evicts cached pooled preview rig transforms when EFT hides/returns a WeaponPreview to AssetPoolObject.
    /// </summary>
    public static void OnWeaponPreviewHidden(WeaponPreview? preview)
    {
        if (preview == null || PreviewCurrentItemField == null)
            return;

        try
        {
            if (PreviewCurrentItemField.GetValue(preview) is Weapon weapon)
            {
                PreviewRigs.Remove(weapon);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] WeaponPreview hide evict skipped: {ex.Message}");
        }
    }

    /// <summary>
    /// Invoked live by WeaponCustomizerBridge whenever the user slides, releases, or resets a part
    /// with Tyfon's WeaponCustomizer in Weapon Modding or Edit Preset.
    /// </summary>
    public static void OnWeaponCustomizerMoved(Weapon? weapon, bool isFinalCommit)
    {
        if (weapon == null)
            return;
        if (!IsWeaponUiActive && !ModdingSprayPreviewOverlay.IsOverlayWanted && !RecoilSettings.Show3DPhysicsXRay.Value)
            return;

        try
        {
            RefreshWeaponAndPairedCompare(weapon);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] WeaponCustomizer live refresh skipped: {ex.Message}");
        }
    }

    private static void RefreshWeaponAndPairedCompare(Weapon weapon)
    {
        InvalidateItemCache(weapon);
        Weapon? pairedCmp = null;
        if (BaseToCompareWeapon.TryGetValue(weapon, out Weapon? cmp) && cmp != null)
        {
            pairedCmp = cmp;
            InvalidateItemCache(cmp);
        }

        weapon.UpdateAttributes();
        pairedCmp?.UpdateAttributes();
        ModdingSprayPreviewOverlay.RefreshFromLivePreview(weapon);
        Weapon3DPhysicsOverlay.RefreshFromWeapon(weapon);
    }

    private static Transform? FindFireportTransform(Transform root)
    {
        // Prefer deepest exact "fireport" (e.g. on installed barrel/muzzle) over root fallbacks; also supports fireport_l
        Transform? best = null;
        int bestDepth = -1;
        SearchFireportRecursive(root, 0, ref best, ref bestDepth);
        return best;
    }

    private static void SearchFireportRecursive(Transform cur, int depth, ref Transform? best, ref int bestDepth)
    {
        string name = cur.name;
        if (string.Equals(name, "fireport", StringComparison.OrdinalIgnoreCase))
        {
            if (depth >= bestDepth)
            {
                best = cur;
                bestDepth = depth;
            }
        }
        else if (best == null && string.Equals(name, "fireport_l", StringComparison.OrdinalIgnoreCase))
        {
            best = cur;
            bestDepth = depth;
        }

        int count = cur.childCount;
        for (int i = 0; i < count; i++)
        {
            SearchFireportRecursive(cur.GetChild(i), depth + 1, ref best, ref bestDepth);
        }
    }

    public static void OnAfterCharacteristicsInstantiate(CharacteristicsPanel? panel, Item? item, Item? compareItem)
    {
        try
        {
            if (panel != null && item is Weapon weapon)
                ModdingSprayPreviewOverlay.AttachPanel(panel, weapon);
            else
                ModdingSprayPreviewOverlay.DetachPanel(panel);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] ModdingSprayPreview attach skipped: {ex.Message}");
        }
    }

    public static void OnAfterCharacteristicsCompare(CharacteristicsPanel? panel, Item? compareWith)
    {
        try
        {
            if (panel == null)
                return;
            Weapon? baseWeapon = CharPanelItemField?.GetValue(panel) as Weapon;
            Weapon? cmpWeapon = CharPanelCompareField?.GetValue(panel) as Weapon;
            if (cmpWeapon != null)
            {
                SyncItemAttributes(cmpWeapon);
            }
            if (baseWeapon != null && cmpWeapon != null)
            {
                string hoverLabel = compareWith?.Template != null
                    ? WeaponArchetypeDatabase.GetLocalizedName(compareWith.Template)
                    : "Empty Slot";
                ModdingSprayPreviewOverlay.SetCompare(panel, baseWeapon, cmpWeapon, hoverLabel);
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] CharacteristicsPanel compare hook skipped: {ex.Message}");
        }
    }

    public static void OnAfterCharacteristicsResetCompare(CharacteristicsPanel? panel)
    {
        try
        {
            if (panel == null)
                return;
            ModdingSprayPreviewOverlay.ClearCompare(panel);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] CharacteristicsPanel reset hook skipped: {ex.Message}");
        }
    }

    public static void OnAfterCharacteristicsClose(CharacteristicsPanel? panel)
    {
        try
        {
            ModdingSprayPreviewOverlay.DetachPanel(panel);
        }
        catch { }
    }

    /// <summary>
    /// Syncs a Weapon or Mod's Attributes list to match current F12 UI toggles (or cleanly restores vanilla).
    /// </summary>
    public static void SyncItemAttributes(Item item)
    {
        if (item is Weapon weapon)
        {
            SyncWeaponAttributes(weapon);
        }
        else if (item is Mod mod)
        {
            SyncModAttributes(mod);
        }
    }

    private static void SyncWeaponAttributes(Weapon weapon)
    {
        var state = WeaponStates.GetOrCreateValue(weapon);
        var attrs = weapon.Attributes;
        if (attrs == null)
            return;

        if (!IsWeaponUiActive)
        {
            if (state.IsPatched)
                RestoreWeaponVanilla(weapon, state);
            return;
        }

        // Capture original vanilla attributes once before modifying DisplayType/FullStringValue
        if (state.RecoilUp == null)
        {
            state.RecoilUp = attrs.Find(a => a.Id.Equals(EItemAttributeId.RecoilUp));
            state.RecoilUpDisplayType = state.RecoilUp?.DisplayType;
        }
        if (state.RecoilBack == null)
        {
            state.RecoilBack = attrs.Find(a => a.Id.Equals(EItemAttributeId.RecoilBack));
            state.RecoilBackDisplayType = state.RecoilBack?.DisplayType;
        }
        if (state.Ergonomics == null)
        {
            state.Ergonomics = attrs.Find(a => a.Id.Equals(EItemAttributeId.Ergonomics));
            state.ErgonomicsFullString = state.Ergonomics?.FullStringValue;
        }

        bool wantExpanded = RecoilSettings.ShowExpandedPhysicsBars.Value;
        RecoilUiFormat wantFormat = RecoilSettings.UiRecoilFormat.Value;

        if (state.IsPatched
            && state.AppliedExpandedBars == wantExpanded
            && state.AppliedFormat == wantFormat
            && attrs.Exists(a => a.Id.Equals(AttrVerticalClimb)))
        {
            return;
        }

        // Remove any prior PAR attributes before re-inserting cleanly at exact positions
        RemoveParAttributes(attrs);

        // Hide vanilla RecoilUp/RecoilBack from FullBar lists without removing them from Attributes
        if (state.RecoilUp != null)
            state.RecoilUp.DisplayType = static () => EItemAttributeDisplayType.Special;
        if (state.RecoilBack != null)
            state.RecoilBack.DisplayType = static () => EItemAttributeDisplayType.Special;

        // Enrich native Ergonomics hover tooltip with live PAR handling stability explanation
        if (state.Ergonomics != null)
        {
            state.Ergonomics.FullStringValue = () => BuildErgonomicsTooltip(weapon);
        }

        int insertIdx = state.RecoilUp != null ? attrs.IndexOf(state.RecoilUp) : -1;
        if (insertIdx < 0) insertIdx = Math.Min(3, attrs.Count);

        var verticalRange = wantFormat == RecoilUiFormat.FamiliarScore
            ? new Vector2(0f, 220f)
            : new Vector2(0f, HasAutoOrBurstFireMode(weapon) ? 1.60f : 4.50f);
        var horizontalRange = wantFormat == RecoilUiFormat.FamiliarScore
            ? new Vector2(0f, 450f)
            : new Vector2(0f, 2.50f);

        var parFullBars = new List<ItemAttribute>(4)
        {
            new RangedItemAttribute(AttrVerticalClimb)
            {
                Name = "Vertical Climb",
                DisplayNameFunc = static () => "Vertical Climb",
                Range = verticalRange,
                LessIsGood = true,
                Base = () => GetPreview(weapon).GetVerticalBarNumeric(RecoilSettings.UiRecoilFormat.Value),
                Delta = static () => 0f,
                StringValue = () => GetPreview(weapon).FormatVerticalBarValue(RecoilSettings.UiRecoilFormat.Value),
                FullStringValue = () => BuildVerticalTooltip(weapon),
                DisplayType = static () => EItemAttributeDisplayType.FullBar,
            },
            new RangedItemAttribute(AttrHorizontalBounce)
            {
                Name = "Horizontal Bounce",
                DisplayNameFunc = static () => "Horizontal Bounce",
                Range = horizontalRange,
                LessIsGood = true,
                Base = () => GetPreview(weapon).GetHorizontalBarNumeric(RecoilSettings.UiRecoilFormat.Value),
                Delta = static () => 0f,
                StringValue = () => GetPreview(weapon).FormatHorizontalBarValue(RecoilSettings.UiRecoilFormat.Value),
                FullStringValue = () => BuildHorizontalTooltip(weapon),
                DisplayType = static () => EItemAttributeDisplayType.FullBar,
            },
        };

        if (wantExpanded)
        {
            parFullBars.Add(new RangedItemAttribute(AttrKickEnergyBar)
            {
                Name = "Kick Energy",
                DisplayNameFunc = static () => "Kick Energy",
                Range = new Vector2(0f, 35f),
                LessIsGood = true,
                Base = () => (float)GetPreview(weapon).KickEnergyJ,
                Delta = static () => 0f,
                StringValue = () => $"{GetPreview(weapon).KickEnergyJ:0.0} J",
                FullStringValue = () => BuildKickTooltip(weapon),
                DisplayType = static () => EItemAttributeDisplayType.FullBar,
            });
            parFullBars.Add(new RangedItemAttribute(AttrControlLockBar)
            {
                Name = "Control Lock",
                DisplayNameFunc = static () => "Control Lock",
                Range = new Vector2(0f, 100f),
                LessIsGood = false,
                Base = () => (float)GetPreview(weapon).ControlLockPct,
                Delta = static () => 0f,
                StringValue = () => $"{Math.Round(GetPreview(weapon).ControlLockPct):0}%",
                FullStringValue = () => BuildControlLockTooltip(weapon),
                DisplayType = static () => EItemAttributeDisplayType.FullBar,
            });
        }

        attrs.InsertRange(insertIdx, parFullBars);

        // Compact chips at the bottom of Weapon attributes
        if (!wantExpanded)
        {
            attrs.Add(new ItemAttribute(AttrKickChip)
            {
                Name = "Kick Energy",
                DisplayNameFunc = static () => "Kick",
                LessIsGood = true,
                Base = () => (float)GetPreview(weapon).KickEnergyJ,
                StringValue = () => $"{GetPreview(weapon).KickEnergyJ:0.0} J",
                FullStringValue = () => BuildKickTooltip(weapon),
                DisplayType = static () => EItemAttributeDisplayType.Compact,
            });
        }

        attrs.Add(new ItemAttribute(AttrActionChip)
        {
            Name = "Action & Stock",
            DisplayNameFunc = static () => "Action",
            Base = static () => 0f,
            StringValue = () =>
            {
                var p = GetPreview(weapon);
                return $"{WeaponUiPreviewEvaluator.FormatActionShort(p.Archetype.Action)} / {WeaponUiPreviewEvaluator.FormatStockShort(p.Snapshot.ActiveStockType)}";
            },
            FullStringValue = () => BuildActionStockTooltip(weapon),
            DisplayType = static () => EItemAttributeDisplayType.Compact,
        });

        attrs.Add(new ItemAttribute(AttrMuzzleChip)
        {
            Name = "Muzzle Role",
            DisplayNameFunc = static () => "Muzzle",
            Base = static () => 0f,
            StringValue = () => WeaponUiPreviewEvaluator.FormatMuzzleChipValue(GetPreview(weapon).Snapshot),
            FullStringValue = () => BuildMuzzleTooltip(weapon),
            DisplayType = static () => EItemAttributeDisplayType.Compact,
        });

        state.AppliedExpandedBars = wantExpanded;
        state.AppliedFormat = wantFormat;
        state.IsPatched = true;
    }

    private static void RestoreWeaponVanilla(Weapon weapon, SavedWeaponVanillaState state)
    {
        var attrs = weapon.Attributes;
        if (attrs != null)
            RemoveParAttributes(attrs);

        if (state.RecoilUp != null && state.RecoilUpDisplayType != null)
            state.RecoilUp.DisplayType = state.RecoilUpDisplayType;
        if (state.RecoilBack != null && state.RecoilBackDisplayType != null)
            state.RecoilBack.DisplayType = state.RecoilBackDisplayType;
        if (state.Ergonomics != null && state.ErgonomicsFullString != null)
            state.Ergonomics.FullStringValue = state.ErgonomicsFullString;

        state.IsPatched = false;
    }

    private static void SyncModAttributes(Mod mod)
    {
        var state = ModStates.GetOrCreateValue(mod);
        var attrs = mod.Attributes;
        if (attrs == null)
            return;

        if (!IsModRolesActive)
        {
            if (state.IsPatched)
                RestoreModVanilla(mod, state);
            return;
        }

        if (!TryDescribeModRole(mod, out string chipValue, out string fullTooltip))
        {
            if (state.IsPatched)
                RestoreModVanilla(mod, state);
            return;
        }

        if (state.VanillaRecoil == null)
        {
            state.VanillaRecoil = attrs.Find(a => a.Id.Equals(EItemAttributeId.Recoil));
            state.VanillaRecoilFullString = state.VanillaRecoil?.FullStringValue;
        }

        // Enrich vanilla Recoil % row on Mod cards dynamically so changing BSG Part Stat Influence updates tooltips live
        if (state.VanillaRecoil != null)
        {
            state.VanillaRecoil.FullStringValue = () => TryDescribeModRole(mod, out _, out string tip) ? tip : fullTooltip;
        }

        if (!state.IsPatched || !attrs.Exists(a => a.Id.Equals(AttrModRoleChip)))
        {
            RemoveParAttributes(attrs);
            int insertIdx = state.VanillaRecoil != null ? attrs.IndexOf(state.VanillaRecoil) + 1 : 0;
            if (insertIdx < 0 || insertIdx > attrs.Count) insertIdx = 0;

            attrs.Insert(insertIdx, new ItemAttribute(AttrModRoleChip)
            {
                Name = "PAR Role",
                DisplayNameFunc = static () => "PAR Role",
                Base = static () => 0f,
                StringValue = () => TryDescribeModRole(mod, out string cv, out _) ? cv : chipValue,
                FullStringValue = () => TryDescribeModRole(mod, out _, out string tip) ? tip : fullTooltip,
                DisplayType = static () => EItemAttributeDisplayType.Compact,
            });
        }

        state.IsPatched = true;
    }

    private static void RestoreModVanilla(Mod mod, SavedModVanillaState state)
    {
        var attrs = mod.Attributes;
        if (attrs != null)
            RemoveParAttributes(attrs);

        if (state.VanillaRecoil != null && state.VanillaRecoilFullString != null)
            state.VanillaRecoil.FullStringValue = state.VanillaRecoilFullString;

        state.IsPatched = false;
    }

    private static void RemoveParAttributes(List<ItemAttribute> attrs)
    {
        for (int i = attrs.Count - 1; i >= 0; i--)
        {
            if (IsParAttributeId(attrs[i]?.Id))
                attrs.RemoveAt(i);
        }
    }

    /// <summary>
    /// Postfix on CompactCharacteristicPanel.SetValues() (also invoked via base.SetValues() by CharacteristicPanel).
    /// Refreshes cached hover tooltips and formats exact color-coded compare deltas for PAR stats.
    /// </summary>
    public static void OnAfterCompactSetValues(CompactCharacteristicPanel? panel)
    {
        if (panel == null || !IsWeaponUiActive)
            return;

        try
        {
            bool examined = CompactExaminedField != null && (bool)CompactExaminedField.GetValue(panel);
            if (!examined)
            {
                CompactTooltipDataField?.SetValue(panel, string.Empty);
                return;
            }

            ItemAttribute? attr = CompactAttrField?.GetValue(panel) as ItemAttribute;
            if (attr == null)
                return;

            bool isPar = IsParAttributeId(attr.Id);
            bool isEnrichedNative = !isPar && (attr.Id.Equals(EItemAttributeId.Ergonomics) || attr.Id.Equals(EItemAttributeId.Recoil));

            if (!isPar && !isEnrichedNative)
                return;

            // Always refresh EFT's cached hover text so live part swaps never show stale numbers
            if (CompactTooltipDataField != null)
            {
                string tip = attr.FullStringValue() ?? string.Empty;
                CompactTooltipDataField.SetValue(panel, tip);
            }

            if (!isPar || panel.ValueText == null || !attr.IsTextValueDisplayable)
                return;

            string baseText = attr.StringValue() ?? string.Empty;
            ItemAttribute? cmp = CompactCompareAttrField?.GetValue(panel) as ItemAttribute;

            if (cmp == null || ReferenceEquals(cmp, attr))
            {
                panel.ValueText.text = baseText;
                return;
            }

            EItemAttributeId id = (EItemAttributeId)attr.Id;
            if (id == AttrActionChip || id == AttrMuzzleChip || id == AttrModRoleChip)
            {
                string cmpText = cmp.StringValue() ?? string.Empty;
                panel.ValueText.text = !string.Equals(baseText, cmpText, StringComparison.Ordinal)
                    ? $"{baseText} <color={HexCyan}>-> {cmpText}</color>"
                    : baseText;
                return;
            }

            float curVal = attr.Base();
            float cmpVal = cmp.Base();
            float diff = cmpVal - curVal;

            string? deltaStr = FormatParDelta(id, diff);
            if (string.IsNullOrEmpty(deltaStr))
            {
                panel.ValueText.text = baseText;
                return;
            }

            bool better = attr.LessIsGood ? (diff < 0f) : (diff > 0f);
            string colorHex = better ? HexBetter : HexWorse;
            panel.ValueText.text = $"{baseText} <color={colorHex}>({deltaStr})</color>";
        }
        catch (Exception ex)
        {
            Plugin.Log.LogDebug($"[UI] SetValues postfix skipped: {ex.Message}");
        }
    }

    private static string? FormatParDelta(EItemAttributeId id, float diff)
    {
        if (float.IsNaN(diff) || float.IsInfinity(diff))
            return null;

        float abs = Math.Abs(diff);
        string sign = diff > 0f ? "+" : "-";

        switch (id)
        {
            case AttrVerticalClimb:
            case AttrHorizontalBounce:
                if (RecoilSettings.UiRecoilFormat.Value == RecoilUiFormat.FamiliarScore)
                {
                    if (abs < 0.45f) return null;
                    return abs >= 10f
                        ? $"{sign}{Math.Round(abs):0}"
                        : $"{sign}{abs:0.0}";
                }
                else
                {
                    if (abs < 0.005f) return null;
                    return $"{sign}{abs:0.00}\u00B0";
                }
            case AttrKickEnergyBar:
            case AttrKickChip:
                if (abs < 0.05f) return null;
                return $"{sign}{abs:0.0} J";
            case AttrControlLockBar:
                if (abs < 0.45f) return null;
                return $"{sign}{Math.Round(abs):0}%";
            default:
                return null;
        }
    }

    public static WeaponUiPreviewResult GetOrEvaluateWeapon(
        Weapon weapon,
        out EftWeaponSynthesizer.SynthesisDiagnostics diag,
        out bool usedDefaultAmmo)
    {
        CachedWeaponPreview cached = PreviewCache.GetOrCreateValue(weapon);
        if (!cached.Dirty && cached.SettingsEpoch == _settingsEpoch && cached.Result != null)
        {
            diag = cached.Diag;
            usedDefaultAmmo = cached.UsedDefaultAmmo;
            return cached.Result;
        }

        EftWeaponSynthesizer.PreviewRigContext? rig = null;
        if (PreviewRigs.TryGetValue(weapon, out var ownRig) && ownRig != null && ownRig.IsValid)
        {
            rig = ownRig;
        }
        else if (CompareToBaseWeapon.TryGetValue(weapon, out Weapon? baseW) && baseW != null
            && PreviewRigs.TryGetValue(baseW, out var baseRig) && baseRig != null && baseRig.IsValid)
        {
            rig = baseRig;
        }

        var (arch, ammo, mods, synthDiag) = EftWeaponSynthesizer.SynthesizeWeapon(
            weapon, firearmController: null, pwa: null, previewRig: rig);
        bool hasLoaded = EftWeaponSynthesizer.HasCompatibleLoadedAmmo(weapon);

        // Read active skill levels from RecoilController if available; otherwise neutral Lv10
        int rcLv = RecoilController.Sim.Operator.RecoilControlLevel;
        int wsLv = RecoilController.Sim.Operator.WeaponSkillLevel;
        RecoilSettings.BuildPreviewTemplates(out var mult, out var op, out var assists, rcLv, wsLv);

        bool hasAutoOrBurst = HasAutoOrBurstFireMode(weapon);
        WeaponUiPreviewResult result = WeaponUiPreviewEvaluator.Evaluate(
            arch, ammo, mods, mult, op, assists, hasAutoOrBurst);

        cached.SettingsEpoch = _settingsEpoch;
        cached.Dirty = false;
        cached.Result = result;
        cached.Diag = synthDiag;
        cached.UsedDefaultAmmo = !hasLoaded;

        diag = synthDiag;
        usedDefaultAmmo = !hasLoaded;
        return result;
    }

    private static WeaponUiPreviewResult GetPreview(Weapon weapon)
    {
        return GetOrEvaluateWeapon(weapon, out _, out _);
    }

    private static bool HasAutoOrBurstFireMode(Weapon weapon)
    {
        try
        {
            if (WeaponArchetypeDatabase.Resolve(weapon.Template).Action == ActionType.BoltAction)
                return false;

            Weapon.EFireMode[]? modes = weapon.WeapFireType;
            if (modes == null || modes.Length == 0)
                return false;
            for (int i = 0; i < modes.Length; i++)
            {
                if (modes[i] == Weapon.EFireMode.fullauto
                    || modes[i] == Weapon.EFireMode.burst)
                {
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    // =========================================================================
    // PLAIN-ENGLISH WEAPON HOVER TOOLTIPS
    // =========================================================================

    private static string BuildVerticalTooltip(Weapon weapon)
    {
        WeaponUiPreviewResult p = GetOrEvaluateWeapon(weapon, out var d, out bool usedDefaultAmmo);
        WeaponPhysicsSnapshot s = p.Snapshot;

        var sb = new StringBuilder(420);
        sb.Append($"<b><color={HexAccent}>Vertical Climb (Physics Simulation)</color></b>\n");
        sb.Append("How far the muzzle rises upward when firing without pulling your mouse down.\n\n");

        if (p.BurstShots > 1)
        {
            sb.Append($"- Avg climb per round: <b>{p.AvgClimbPerShotDeg:0.00}\u00B0/rd</b> ({p.BurstClimbDeg:0.0}\u00B0 over {p.BurstShots} rounds)\n");
            sb.Append($"- First-shot muzzle flip: <b>{p.SingleShotFlipDeg:0.00}\u00B0</b> | Score: <b>{Math.Round(p.VerticalScore):0}</b>\n");
        }
        else
        {
            sb.Append($"- Single-shot muzzle flip: <b>{p.SingleShotFlipDeg:0.00}\u00B0</b> | Net rise: <b>{p.BurstClimbDeg:0.00}\u00B0</b>\n");
            sb.Append($"- Familiar score: <b>{Math.Round(p.VerticalScore):0}</b> (lower is flatter)\n");
        }

        sb.Append($"- Drivers: <b>{p.KickEnergyJ:0.0} J</b> kick, <b>{s.WeaponMassKg:0.00} kg</b> weight, <b>{s.BoreOffsetM * 1000.0:0} mm</b> bore offset\n");
        sb.Append($"- Muzzle: <b>{FormatMuzzleInlineNote(s, d)}</b> | Stock: <b>{WeaponUiPreviewEvaluator.FormatStockShort(s.ActiveStockType)}</b> ({s.StockCoupling * 100.0:0}% lock)\n\n");
        sb.Append($"<color={HexGood}>How to lower:</color> Fit a muzzle brake or compensator, use an inline buttstock, add front-end mass, or load lower-impulse ammo.\n");
        AppendSimFooter(sb, p, usedDefaultAmmo);
        return sb.ToString();
    }

    private static string BuildHorizontalTooltip(Weapon weapon)
    {
        WeaponUiPreviewResult p = GetOrEvaluateWeapon(weapon, out var d, out bool usedDefaultAmmo);
        WeaponPhysicsSnapshot s = p.Snapshot;

        var sb = new StringBuilder(420);
        sb.Append($"<b><color={HexAccent}>Horizontal Bounce (Physics Simulation)</color></b>\n");
        sb.Append("Side-to-side shake and aim drift while firing. Harder to counter with your mouse than vertical climb.\n\n");

        sb.Append($"- Peak side bounce: <b>\u00B1{p.HorizontalBounceDeg:0.00}\u00B0</b> | End drift: <b>{p.BurstYawDriftDeg:+0.00;-0.00;0.00}\u00B0</b>\n");
        sb.Append($"- Familiar score: <b>{Math.Round(p.HorizontalScore):0}</b> (lower is tighter)\n");
        sb.Append($"- Action: <b>{WeaponUiPreviewEvaluator.FormatActionFull(p.Archetype.Action)}</b>");
        if (s.BcgImpulseNs > 0.01)
            sb.Append($" ({p.Archetype.BcgMassKg * 1000.0:0}g bolt)");
        sb.Append('\n');
        sb.Append($"- Bracing: <b>{s.StockCoupling * 100.0:0}%</b> shoulder lock | <b>{s.HandLeverageYaw:0.00}x</b> lateral hold");
        if (s.ActiveForegripStyle != ForegripStyle.None)
        {
            string poseTag = s.ActiveForegripPose.IsMeasured3D ? ", 3D Pose" : "";
            sb.Append($" ({FormatForegripStyleShort(s.ActiveForegripStyle)}{poseTag})");
        }
        sb.Append('\n');
        if (s.HasButtpad)
            sb.Append($"- <color={HexGood}>Rubber buttpad:</color> Cushions shock and reduces horizontal shoulder slip\n");
        if (s.ActiveBufferTubeTier == BufferTubeTier.Hydraulic)
            sb.Append($"- <color={HexGood}>Hydraulic buffer tube:</color> Strongly damps bolt-carrier bottom-out slam &amp; full-auto chatter\n");
        else if (s.ActiveBufferTubeTier == BufferTubeTier.Enhanced)
            sb.Append($"- <color={HexGood}>Enhanced buffer tube:</color> Softens automatic bolt-carrier impact &amp; bounce\n");
        if (s.EffectiveBackpressure >= 0.18)
            sb.Append($"- <color={HexWorse}>Suppressor backpressure:</color> +{s.EffectiveBackpressure * 100.0:0}% extra bolt slap\n");
        if (d.HasAdjustableGasBlock)
            sb.Append($"- <color={HexGood}>Adjustable gas block:</color> Bleeds excess gas to cut bolt-carrier impact &amp; horizontal spray chatter\n");

        sb.Append($"\n<color={HexGood}>How to tighten:</color> Unfold/attach a rigid stock + rubber buttpad, fit an Angled / Canted 45\u00B0 (B-25U) / Enclosed (CQR) grip, add an adjustable gas block or hydraulic buffer, or pick a flow-through can.\n");
        AppendSimFooter(sb, p, usedDefaultAmmo);
        return sb.ToString();
    }

    private static string BuildKickTooltip(Weapon weapon)
    {
        WeaponUiPreviewResult p = GetOrEvaluateWeapon(weapon, out _, out bool usedDefaultAmmo);
        WeaponPhysicsSnapshot s = p.Snapshot;

        string rating = p.KickEnergyJ switch
        {
            < 2.5 => "Very Light",
            < 6.0 => "Light",
            < 11.5 => "Moderate",
            < 18.0 => "Heavy",
            _ => "Brutal",
        };

        var sb = new StringBuilder(380);
        sb.Append($"<b><color={HexAccent}>Free Recoil Energy: {p.KickEnergyJ:0.0} J ({rating})</color></b>\n");
        sb.Append("Raw rearward punch delivered into your shoulder on each shot (total momentum squared divided by gun mass).\n\n");
        sb.Append($"- Total impulse: <b>{s.TotalImpulseNs:0.00} N*s</b> (bullet {s.BulletImpulseNs:0.00} + gas {s.EffectiveGasImpulseNs:0.00})\n");
        sb.Append($"- Gas share of recoil: <b>{s.GasFraction * 100.0:0}%</b> | Rearward kickback: <b>{p.PeakKickBackMm:0} mm</b>\n");
        sb.Append($"- Gun weight: <b>{s.WeaponMassKg:0.00} kg</b> | Velocity: <b>{s.ActualVelocityMps:0} m/s</b>\n\n");
        sb.Append($"<color={HexGood}>What changes it:</color> Muzzle brakes redirect the propellant gas share (huge on high-velocity rifles, small on subsonic rounds). Heavier guns and loaded mags absorb more recoil energy.\n");
        AppendSimFooter(sb, p, usedDefaultAmmo);
        return sb.ToString();
    }

    private static string BuildControlLockTooltip(Weapon weapon)
    {
        WeaponUiPreviewResult p = GetOrEvaluateWeapon(weapon, out var d, out _);
        WeaponPhysicsSnapshot s = p.Snapshot;
        double ergoPct = (s.ErgoFactor - 1.0) * 100.0;
        if (Math.Abs(ergoPct) < 0.4) ergoPct = 0.0;

        var sb = new StringBuilder(360);
        sb.Append($"<b><color={HexAccent}>Control / Shoulder Lock: {Math.Round(p.ControlLockPct):0}%</color></b>\n");
        sb.Append("How firmly the weapon is braced between your shoulder pocket and support hand.\n\n");
        sb.Append($"- Stock: <b>{d.StockItemName}</b> ({WeaponUiPreviewEvaluator.FormatStockShort(s.ActiveStockType)}, <b>{s.StockCoupling * 100.0:0}%</b> lock, <b>{s.BoreOffsetM * 1000.0:0} mm</b> bore height)\n");
        string gripStyleNote = s.ActiveForegripStyle != ForegripStyle.None
            ? $", {FormatForegripStyleShort(s.ActiveForegripStyle)}{(s.ActiveForegripPose.IsMeasured3D ? " 3D" : "")}"
            : string.Empty;
        sb.Append($"- Foregrip: <b>{d.ForegripItemName}</b> (<b>{s.HandLeverage:0.00}x</b> V / <b>{s.HandLeverageYaw:0.00}x</b> H at <b>{s.EffectiveHandguardReachM * 100.0:0} cm</b> reach{gripStyleNote})\n");
        if (s.SupportArm.Zone != SupportArmZone.Unstocked)
        {
            SupportArmEvaluation arm = s.SupportArm;
            FiringArmEvaluation rArm = s.FiringArm;
            double maxCm = SupportArmBiomechanics.MaxPracticalButtstockToGripZM * 100.0;
            string armTone = arm.Zone == SupportArmZone.OverExtended ? HexWorse
                : (arm.Zone == SupportArmZone.Optimal || arm.Zone == SupportArmZone.Extended ? HexGood : HexAccent);
            string rTone = rArm.Zone == FiringArmZone.Cramped ? HexWorse
                : (rArm.Zone == FiringArmZone.Optimal ? HexGood : HexAccent);
            sb.Append($"- Left arm: <color={armTone}><b>{arm.ElbowAngleDeg:0} deg ({arm.Zone})</b></color> ({arm.ShoulderToHandZM * 100.0:0.0}/{maxCm:0.0} cm max)");
            if (arm.Zone == SupportArmZone.OverExtended)
            {
                string overStr = arm.OverExtensionM >= 0.002
                    ? $"+{arm.OverExtensionM * 100.0:0.0} cm OVER"
                    : "Over-Ext";
                sb.Append($" <color={HexWorse}>[{overStr} - leverage & damping drop!]</color>");
            }
            sb.Append('\n');
            string lopSrc = s.UsedMeasured3DLop ? " 3D" : "";
            sb.Append($"- Right arm / LOP: <color={rTone}><b>{rArm.ElbowAngleDeg:0} deg ({rArm.Zone})</b></color> ({s.EffectiveLopM * 100.0:0.0} cm{lopSrc})");
            if (rArm.Zone == FiringArmZone.Cramped)
                sb.Append($" <color={HexWorse}>(cramped wrist, +{Math.Max(0.0, (rArm.CheekShockMult - 1.0) * 100.0):0}% cheek shock)</color>");
            else if (rArm.Zone == FiringArmZone.Long)
                sb.Append($" <color={HexGood}>(long precision LOP, -{Math.Max(0.0, (1.0 - rArm.CheekShockMult) * 100.0):0}% cheek shock)</color>");
            sb.Append('\n');
        }
        if (s.HasButtpad || s.ActiveBufferTubeTier >= BufferTubeTier.Enhanced)
        {
            sb.Append("- Stock tuning: ");
            if (s.HasButtpad) sb.Append("<b>Rubber Recoil Pad</b> (anti-slip & shock cushion)");
            if (s.HasButtpad && s.ActiveBufferTubeTier >= BufferTubeTier.Enhanced) sb.Append(" | ");
            if (s.ActiveBufferTubeTier == BufferTubeTier.Hydraulic) sb.Append("<b>Hydraulic Buffer</b> (-20% BCG slam)");
            else if (s.ActiveBufferTubeTier == BufferTubeTier.Enhanced) sb.Append("<b>Enhanced Buffer</b> (-BCG slam)");
            sb.Append('\n');
        }
        sb.Append($"- Ergonomics settle polish: <b>{ergoPct:+0.0;-0.0;0}%</b> (from {p.Mods.TotalErgonomics:0} Ergo)\n");
        if (d.UsedWeaponCustomizerGrip || d.UsedWeaponCustomizerStock)
        {
            sb.Append($"- <color={HexCyan}>WeaponCustomizer active:</color> ");
            if (d.UsedWeaponCustomizerGrip)
                sb.Append($"grip slid to <b>{s.EffectiveHandguardReachM * 100.0:0} cm</b> reach");
            if (d.UsedWeaponCustomizerGrip && d.UsedWeaponCustomizerStock)
                sb.Append(" | ");
            if (d.UsedWeaponCustomizerStock)
                sb.Append($"stock <b>{s.AppliedStockAxialDeltaM * 100.0:+0.0;-0.0;0.0} cm</b>, comb <b>{s.AppliedStockVerticalDeltaM * 1000.0:+0.0;-0.0;0.0} mm</b>");
            sb.Append('\n');
        }
        sb.Append($"\n<color={HexGood}>Tip:</color> Folding or removing a stock drops shoulder lock sharply, letting the gun whip up and sideways. Inline stocks and forward foregrips maximize control.");
        return sb.ToString();
    }

    private static string BuildActionStockTooltip(Weapon weapon)
    {
        WeaponUiPreviewResult p = GetOrEvaluateWeapon(weapon, out var d, out _);
        WeaponPhysicsSnapshot s = p.Snapshot;

        var sb = new StringBuilder(380);
        sb.Append($"<b><color={HexAccent}>Operating Action & Stock Geometry</color></b>\n");
        sb.Append($"- Action: <b>{WeaponUiPreviewEvaluator.FormatActionFull(p.Archetype.Action)}</b>\n");
        sb.Append($"  {DescribeActionPlainEnglish(p.Archetype.Action)}\n");
        if (d.HasAdjustableGasBlock)
            sb.Append($"  <color={HexGood}>Adjustable gas block installed:</color> bleeds excess gas to reduce bolt slam.\n");

        sb.Append($"\n- Stock: <b>{d.StockItemName}</b> ({WeaponUiPreviewEvaluator.FormatStockShort(s.ActiveStockType)}, {s.StockCoupling * 100.0:0}% shoulder lock)\n");
        sb.Append($"  {DescribeStockPlainEnglish(s.ActiveStockType, p.Archetype.IsPistol)}\n");
        sb.Append($"- Bore height above shoulder/pivot: <b>{s.BoreOffsetM * 1000.0:0} mm</b> (lower = flatter flip)");
        return sb.ToString();
    }

    private static string BuildMuzzleTooltip(Weapon weapon)
    {
        WeaponUiPreviewResult p = GetOrEvaluateWeapon(weapon, out var d, out _);
        WeaponPhysicsSnapshot s = p.Snapshot;

        var sb = new StringBuilder(360);
        sb.Append($"<b><color={HexAccent}>Active Muzzle: {d.MuzzleItemName}</color></b>\n");
        sb.Append($"- PAR Classification: <b>{FormatMuzzleTypeName(s.ActiveMuzzleType)}</b>\n");
        sb.Append($"- Gas impulse reduction: <b>{s.BrakeReductionPct:0.0}%</b> of total kick");
        if (s.CompTorqueNms > 0.005)
            sb.Append(" + active downward muzzle push");
        sb.Append('\n');
        sb.Append($"- Muzzle tip weight: <b>{d.MuzzleWeightGrams} g</b> (steadies muzzle inertia at the cost of Ergo)\n");
        if (s.EffectiveBackpressure >= 0.05)
            sb.Append($"- Bolt backpressure: <b>+{s.EffectiveBackpressure * 100.0:0}%</b> extra carrier slam\n");
        if (p.Mods.MuzzleSealedAdapterPresent)
            sb.Append($"- <color={HexMuted}>Note: Outer suppressor seals the inner QD brake/mount underneath.</color>\n");

        sb.Append($"\n{DescribeMuzzleTypePlainEnglish(s.ActiveMuzzleType)}");
        return sb.ToString();
    }

    private static string BuildErgonomicsTooltip(Weapon weapon)
    {
        WeaponUiPreviewResult p = GetOrEvaluateWeapon(weapon, out _, out _);
        WeaponPhysicsSnapshot s = p.Snapshot;
        double ergo = p.Mods.TotalErgonomics;
        double bonusPct = (s.ErgoFactor - 1.0) * 100.0;
        if (Math.Abs(bonusPct) < 0.25) bonusPct = 0.0;
        double halfSpanPct = PhysicsSynthesizer.DefaultErgoInfluenceHalfSpan * 100.0;

        var sb = new StringBuilder(520);
        sb.Append($"<b><color={HexAccent}>Ergonomics: {ergo:0.#}</color></b> (raw interface score; Gunsmith-safe)\n");

        if (RecoilSettings.EnablePhysicsHandling.Value)
        {
            HandlingEvaluation he = WeaponHandlingModel.EvaluateHandling(
                in s, ergo, p.Archetype.IsPistol, Stance.Standing,
                RecoilSettings.HandlingInertiaScale.Value, RecoilSettings.MassSwingSwayScale.Value);
            string adsTone = he.AdsSpeedMult >= 0.96 ? HexGood : (he.AdsSpeedMult <= 0.75 ? HexWorse : HexAccent);
            string rollTone = he.SwayRollMult <= 1.05 ? HexGood : (he.SwayRollMult >= 1.35 ? HexWorse : HexAccent);
            sb.Append($"- <b>3D Physics ADS Speed:</b> <color={adsTone}>{he.AdsSpeedMult * 100.0:0}%</color> (I_p {s.PitchInertia:F2}, Bal {s.StandingCantileverNm:F0} N*m)\n");
            sb.Append($"- <b>3D Mass Swing / Roll Sway:</b> Pan {he.SwayYawMult:F2}x, <color={rollTone}>Roll {he.SwayRollMult:F2}x</color>");
            if (s.TopHeavyLoad > 0.08)
                sb.Append($" <color={HexWorse}>(top-heavy {s.TopHeavyLoad * 100.0:0}%)</color>");
            else if (s.KeelStabilityBonus > 0.03)
                sb.Append($" <color={HexGood}>(below-bore keel -{s.KeelStabilityBonus * 100.0:0}%)</color>");
            sb.Append('\n');
        }

        if (RecoilSettings.EnablePhysicsArmStamina.Value)
        {
            double holdSec = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(
                in s, ergo, p.Archetype.IsPistol, RecoilSettings.AdsStaminaHoldScale.Value);
            double shotDrain = WeaponHandlingModel.ComputeFiringStaminaDrain(
                in s, Stance.Standing, ads: true, armInjured: false, strengthBuffAimFatigue: 0.0,
                RecoilSettings.DynamicFiringStaminaDrain.Value);
            string holdTone = holdSec >= 65.0 ? HexGood : (holdSec <= 38.0 ? HexWorse : HexAccent);
            sb.Append($"- <b>Standing ADS Stamina:</b> <color={holdTone}>~{holdSec:0}s hold</color>");
            if (shotDrain > 0.02)
                sb.Append($" | Fire drain: -{shotDrain:F2}/rd (minimal mounted/bipod)");
            sb.Append('\n');
        }

        if (s.SupportArm.Zone != SupportArmZone.Unstocked)
        {
            SupportArmEvaluation arm = s.SupportArm;
            FiringArmEvaluation rArm = s.FiringArm;
            double maxCm = SupportArmBiomechanics.MaxPracticalButtstockToGripZM * 100.0;
            string armTone = arm.Zone == SupportArmZone.OverExtended ? HexWorse
                : (arm.Zone == SupportArmZone.Optimal || arm.Zone == SupportArmZone.Tucked ? HexGood : HexAccent);
            string armSummary = arm.Zone switch
            {
                SupportArmZone.Tucked => $"bicep stack ({arm.StaminaHoldMult:0.00}x drain)",
                SupportArmZone.Compact => $"compact ({arm.StaminaHoldMult:0.00}x drain)",
                SupportArmZone.Optimal => $"balanced ({arm.PanSwayMult:0.00}x pan)",
                SupportArmZone.Extended => $"crisp braking ({arm.PanSwayMult:0.00}x pan, {arm.StaminaHoldMult:0.00}x drain)",
                SupportArmZone.OverExtended => arm.OverExtensionM >= 0.002
                    ? $"OVER +{arm.OverExtensionM * 100.0:0.0} cm! ({arm.StaminaHoldMult:0.00}x drain, {arm.LeverageEfficiency:0.00}x ctrl)"
                    : $"Over-Ext ({arm.StaminaHoldMult:0.00}x drain, {arm.LeverageEfficiency:0.00}x ctrl)",
                _ => string.Empty,
            };
            string rTone = rArm.Zone == FiringArmZone.Cramped ? HexWorse
                : (rArm.Zone == FiringArmZone.Optimal ? HexGood : HexAccent);
            string rNote = rArm.Zone switch
            {
                FiringArmZone.Cramped => $"cramped (+CQB ADS, +{Math.Max(0.0, (rArm.CheekShockMult - 1.0) * 100.0):0}% cheek)",
                FiringArmZone.Compact => $"compact CQB ({rArm.AdsSpeedMult * 100.0:0}% ADS)",
                FiringArmZone.Optimal => "neutral wrist",
                FiringArmZone.Long => $"long LOP ({rArm.AdsSpeedMult * 100.0:0}% ADS, +prone)",
                _ => string.Empty,
            };
            sb.Append($"- <b>Left Arm:</b> <color={armTone}>{arm.ElbowAngleDeg:0} deg {arm.Zone}</color> ({arm.ShoulderToHandZM * 100.0:0.0}/{maxCm:0.0} cm) - {armSummary}\n");
            sb.Append($"- <b>Right Arm / LOP:</b> <color={rTone}>{rArm.ElbowAngleDeg:0} deg {rArm.Zone}</color> ({s.EffectiveLopM * 100.0:0.0} cm) - {rNote}\n");
        }

        if (Math.Abs(s.AsymYawLeverM) > 0.001)
        {
            string side = s.AsymYawLeverM < 0.0 ? "left" : "right";
            sb.Append($"- <b>Lateral Balance:</b> Off-axis gear pulls recoil slightly {side} ({Math.Abs(s.ComXMeters) * 100.0:F1} cm CoM offset).\n");
        }

        if (halfSpanPct > 0.1)
        {
            string tone = bonusPct >= 0.0 ? HexGood : HexWorse;
            sb.Append($"\n<b>PAR Recoil Settle Polish:</b> <color={tone}>{bonusPct:+0.0;-0.0;0}%</color> (from {ergo:0} Ergo, \u00B1{halfSpanPct:0}% span).\n");
        }
        sb.Append($"<color={HexMuted}>Mass, 3D attachment placement, and barrel balance drive ADS snap, roll sway, and arm stamina - crouch/mount/bipod offloads gravity.</color>");
        return sb.ToString();
    }

    private static void AppendSimFooter(StringBuilder sb, WeaponUiPreviewResult p, bool usedDefaultAmmo)
    {
        string ammoNote = usedDefaultAmmo
            ? $"{p.Ammo.Name} (unloaded - load a mag for exact ammo stats)"
            : p.Ammo.Name;
        string assistNote = RecoilSettings.AssistMode.Value == AssistPreset.PurePhysicsCS
            ? "Pure Physics"
            : RecoilSettings.AssistMode.Value.ToString();
        sb.Append($"<color={HexMuted}>Sim ({p.BurstModeShortLabel}, Standing ADS, {assistNote}): {ammoNote}</color>");
    }

    private static string FormatMuzzleInlineNote(in WeaponPhysicsSnapshot s, in EftWeaponSynthesizer.SynthesisDiagnostics d)
    {
        return s.ActiveMuzzleType switch
        {
            MuzzleType.MuzzleBrake => $"Brake (-{s.BrakeReductionPct:0}% kick)",
            MuzzleType.Compensator => "Compensator (downforce)",
            MuzzleType.FlowSuppressor => $"Flow Can (-{s.BrakeReductionPct:0}%, low BP)",
            MuzzleType.Suppressor => $"Baffled Can (-{s.BrakeReductionPct:0}%, +{s.EffectiveBackpressure * 100.0:0}% BP)",
            MuzzleType.BlastDiffuser => "Blast Shroud (minimal cut)",
            MuzzleType.FlashHider => $"Flash Hider ({d.MuzzleWeightGrams}g weight only)",
            _ => "Bare Muzzle",
        };
    }

    private static string FormatMuzzleTypeName(MuzzleType t) => t switch
    {
        MuzzleType.MuzzleBrake => "Multi-Chamber Muzzle Brake",
        MuzzleType.Compensator => "Ported Compensator",
        MuzzleType.FlowSuppressor => "Flow-Through Suppressor (Low Backpressure)",
        MuzzleType.Suppressor => "Baffled Suppressor",
        MuzzleType.BlastDiffuser => "Forward Blast Diffuser Shroud",
        MuzzleType.FlashHider => "Flash Hider",
        _ => "Bare Muzzle / Thread Cap",
    };

    private static string DescribeMuzzleTypePlainEnglish(MuzzleType t) => t switch
    {
        MuzzleType.MuzzleBrake => "Redirects escaping propellant gas sideways/rearward to cut total kick strongly on high-velocity rifle rounds, with smaller benefit on subsonic pistol/9x39 ammo.",
        MuzzleType.Compensator => "Vents gas upward through top ports to push the muzzle down and flatten vertical flip, with milder total kick reduction than a dedicated side-baffle brake.",
        MuzzleType.FlowSuppressor => "Moderately slows escaping gas while letting pressure vent forward so bolt-carrier slam stays low, plus adds steadying muzzle mass.",
        MuzzleType.Suppressor => "Traps propellant gas inside baffles for stronger gas reduction and sound suppression, plus adds heavy tip mass, at the cost of extra bolt-carrier backpressure.",
        MuzzleType.BlastDiffuser => "Shrouds side ports and funnels blast forward away from teammates, acting like a lightweight forward tube with minimal recoil reduction.",
        MuzzleType.FlashHider => "Open prongs break up muzzle flash but do not redirect propellant gas backward; helps recoil only through its physical weight at the barrel tip.",
        _ => "No active gas-redirecting muzzle device fitted.",
    };

    private static string DescribeActionPlainEnglish(ActionType a) => a switch
    {
        ActionType.DirectImpingement => "Lightweight inline carrier delivers a smooth, crisp recoil impulse with minimal side wobble.",
        ActionType.ShortStrokePiston => "Fast operating rod adds a brisk secondary bolt impulse; smoother than long-stroke AKs but slightly livelier than DI.",
        ActionType.LongStrokePiston => "Heavy piston-and-carrier assembly slamming rearward adds noticeable Stage 2/3 choppiness during full-auto.",
        ActionType.BalancedAction => "Counter-mass cancels bolt-carrier momentum for an unusually flat, smooth spray impulse.",
        ActionType.ShortRecoilBarrel => "Reciprocating barrel and carrier travel together against heavy recoil springs, spreading peak recoil force over a longer cushioned stroke.",
        ActionType.ConstantRecoil => "Long-stroke constant-recoil springs or floating carriage arrest recoil smoothly without a sharp rear metal bottom-out slam.",
        ActionType.StraightBlowback => "Heavy unlocked bolt carries most of the recoil impulse, creating a sharp, bouncy cyclic feel.",
        ActionType.DelayedBlowback => "Mechanical delay slows bolt opening, softening recoil bounce compared to straight blowback.",
        ActionType.RedirectedBolt => "Downward-angled bolt track counteracts upward muzzle climb during rapid fire.",
        ActionType.BoltAction => "Locked manual breech delivers one clean primary recoil impulse with zero automatic bolt slap.",
        ActionType.PistolTiltBarrel => "Short-recoil reciprocating slide gives a quick wrist snap and brisk slide return.",
        _ => "Standard firearm operating cycle.",
    };

    private static string DescribeStockPlainEnglish(StockType st, bool isPistol) => st switch
    {
        StockType.Inline => "Aligns straight behind the barrel bore to minimize upward muzzle flip leverage with firm shoulder coupling.",
        StockType.DropComb => "Sits slightly below the bore line, increasing the vertical lever arm so the muzzle climbs more than an inline stock.",
        StockType.WireOrFolding => "Lightweight wire/clip-on frame flexes more under recoil than a rigid full stock, giving looser shoulder lock.",
        StockType.FoldedOrNone => isPistol
            ? "Two-handed handgun hold pivots around your wrists and forearms rather than a shoulder anchor."
            : "Unanchored gun has no shoulder pocket support, letting recoil whip the muzzle sharply upward and sideways.",
        _ => string.Empty,
    };

    // =========================================================================
    // INDIVIDUAL ATTACHMENT (MOD) PAR ROLE CLASSIFICATION & PLAIN-ENGLISH HOVER
    // Delegated to ModPartClassifier (single source of truth shared with EftWeaponSynthesizer).
    // =========================================================================

    private static bool TryDescribeModRole(Mod mod, out string chipValue, out string tooltip)
        => ModPartClassifier.TryDescribeModRole(mod, out chipValue, out tooltip);

    private static string FormatForegripStyleShort(ForegripStyle style) => style switch
    {
        ForegripStyle.Vertical => "Vertical",
        ForegripStyle.Hybrid => "Hybrid",
        ForegripStyle.Angled => "Angled",
        ForegripStyle.Canted45 => "Canted 45\u00B0",
        ForegripStyle.Enclosed => "Enclosed",
        _ => "None",
    };
}
