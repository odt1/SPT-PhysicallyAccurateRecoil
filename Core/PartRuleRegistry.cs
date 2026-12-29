using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace PhysicallyAccurateRecoil.Core;

public sealed class PartOverrideEntry
{
    public MuzzleType? MuzzleType { get; set; }
    public StockType? StockStyle { get; set; }
    public bool? IsButtpad { get; set; }
    public bool? IsRealButtstock { get; set; }
    public BufferTubeTier? BufferTubeTier { get; set; }
    public bool? GasBlockAdjustable { get; set; }
    public double? ForegripAngledBias { get; set; }
    public double? ForegripCant45 { get; set; }
    public double? ForegripEnclosed { get; set; }
    public bool? IgnoreMod { get; set; }
}

public sealed class WeaponArchetypeOverride
{
    public string? Name { get; set; }
    public ActionType? Action { get; set; }
    public double? BoreOffsetInlineM { get; set; }
    public double? BcgMassKg { get; set; }
    public double? BcgHeightOffsetM { get; set; }
    public double? BcgTravelM { get; set; }
    public bool? IsSmoothbore { get; set; }
    public double? RiflingTwistM { get; set; }
    public StockType? DefaultStock { get; set; }
    public double? RefBarrelIn { get; set; }
    public bool? IsIntegrallySuppressed { get; set; }
    public MuzzleType? IntegralMuzzleType { get; set; }
    public double? IntegralMuzzleRecoilPct { get; set; }
    public bool? HasIntegralStock { get; set; }
    public bool? IsBullpup { get; set; }
    public bool? AllowExternalHyperburstScale { get; set; }
    public bool? BypassToVanilla { get; set; }
}

public sealed class PartRuleSet
{
    public string[] FlowThroughSuppressors { get; internal set; } = Array.Empty<string>();
    public string[] BlastDiffusers { get; internal set; } = Array.Empty<string>();
    public string[] BlastDiffuserExactTokens { get; internal set; } = Array.Empty<string>();
    public string[] ExplicitBrakes { get; internal set; } = Array.Empty<string>();
    public string[] ExplicitCompensators { get; internal set; } = Array.Empty<string>();
    public string[] FlashHiders { get; internal set; } = Array.Empty<string>();
    public string[] FlashHiderExactTokens { get; internal set; } = Array.Empty<string>();
    public string[] ThreadProtectorsAndAdapters { get; internal set; } = Array.Empty<string>();
    public string[] AdjustableGasBlocks { get; internal set; } = Array.Empty<string>();
    public string[] AdjustableGasBlockExclusions { get; internal set; } = Array.Empty<string>();
    public string[] InlineOrPrecisionStocks { get; internal set; } = Array.Empty<string>();
    public string[] PistolBraces { get; internal set; } = Array.Empty<string>();
    public string[] WireOrFoldingStocks { get; internal set; } = Array.Empty<string>();
    public string[] RigidPrecisionFoldingStocks { get; internal set; } = Array.Empty<string>();
    public string[] NonButtstockAccessories { get; internal set; } = Array.Empty<string>();
    public string[] CombinedPistolGripButtstocks { get; internal set; } = Array.Empty<string>();
    public string[] RubberButtpads { get; internal set; } = Array.Empty<string>();
    public string[] HydraulicBufferTubes { get; internal set; } = Array.Empty<string>();
    public string[] EnhancedBufferTubes { get; internal set; } = Array.Empty<string>();
    public string[] StandardBufferTubes { get; internal set; } = Array.Empty<string>();
    public string[] StockAdaptersRequiringButtstockFallback { get; internal set; } = Array.Empty<string>();
    public string[] CarryHandles { get; internal set; } = Array.Empty<string>();
    public string[] Canted45Foregrips { get; internal set; } = Array.Empty<string>();
    public string[] EnclosedForegrips { get; internal set; } = Array.Empty<string>();
    public string[] AngledForegrips { get; internal set; } = Array.Empty<string>();
    public string[] StubbyHybridForegrips { get; internal set; } = Array.Empty<string>();

    public Dictionary<string, PartOverrideEntry> PartOverrides { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, WeaponArchetypeOverride> Weapons { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, CaliberSpec> Calibers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> LoadedFiles { get; } = new();
    public List<string> LoadErrors { get; } = new();

    public bool TryGetPartOverride(string? templateId, out PartOverrideEntry entry)
    {
        if (!string.IsNullOrEmpty(templateId) && PartOverrides.TryGetValue(templateId!, out PartOverrideEntry? found))
        {
            entry = found;
            return true;
        }
        entry = null!;
        return false;
    }

    public bool TryGetWeaponOverride(string? templateId, out WeaponArchetypeOverride entry)
    {
        if (!string.IsNullOrEmpty(templateId) && Weapons.TryGetValue(templateId!, out WeaponArchetypeOverride? found))
        {
            entry = found;
            return true;
        }
        entry = null!;
        return false;
    }

    public bool TryGetCaliberOverride(string? caliber, out CaliberSpec spec)
    {
        if (!string.IsNullOrEmpty(caliber) && Calibers.Count > 0)
        {
            if (Calibers.TryGetValue(caliber!, out spec))
                return true;
            foreach (var kv in Calibers)
            {
                CaliberSpec c = kv.Value;
                if (c.MatchTokens != null)
                {
                    for (int i = 0; i < c.MatchTokens.Length; i++)
                    {
                        if (caliber!.IndexOf(c.MatchTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            spec = c;
                            return true;
                        }
                    }
                }
            }
        }
        spec = default;
        return false;
    }
}

/// <summary>
/// Loads embedded 00-base.json and merges any drop-in *.json extension files from the overrides/ directory
/// in sorted filename order. Pure .NET (zero Unity/EFT dependencies).
/// </summary>
public static class PartRuleRegistry
{
    private const string EmbeddedBaseResourceSuffix = "Rules.00-base.jsonc";
    private static PartRuleSet _current = BuildFromEmbedded();

    public static PartRuleSet Current => _current;

    /// <summary>
    /// Reloads the active rule set from embedded 00-base.jsonc plus every *.jsonc / *.json file in
    /// <paramref name="overridesDirectory"/> sorted ascending by filename. If overrides/00-base.jsonc
    /// (or 00-base.json) exists on disk, it replaces the embedded base; all subsequent *.jsonc/*.json
    /// files merge additively on top.
    /// </summary>
    public static PartRuleSet LoadFromDirectory(string? overridesDirectory)
    {
        var builder = new RuleBuilder();
        string? embeddedJson = ReadEmbeddedBaseJson();
        string? diskBasePath = null;
        string diskBaseName = "00-base.jsonc";

        if (!string.IsNullOrEmpty(overridesDirectory))
        {
            string jsoncBase = Path.Combine(overridesDirectory!, "00-base.jsonc");
            string jsonBase = Path.Combine(overridesDirectory!, "00-base.json");
            if (File.Exists(jsoncBase))
            {
                diskBasePath = jsoncBase;
                diskBaseName = "00-base.jsonc";
            }
            else if (File.Exists(jsonBase))
            {
                diskBasePath = jsonBase;
                diskBaseName = "00-base.json";
            }
        }

        bool loadedDiskBase = false;
        if (diskBasePath != null)
        {
            try
            {
                builder.MergeJson(diskBaseName, File.ReadAllText(diskBasePath));
                loadedDiskBase = true;
            }
            catch (Exception ex)
            {
                builder.Errors.Add($"{diskBaseName}: {ex.Message} (falling back to embedded base)");
            }
        }

        if (!loadedDiskBase && !string.IsNullOrEmpty(embeddedJson))
        {
            try
            {
                builder.MergeJson("00-base.jsonc (embedded)", embeddedJson!);
            }
            catch (Exception ex)
            {
                builder.Errors.Add($"embedded 00-base.jsonc: {ex.Message}");
            }
        }

        if (!string.IsNullOrEmpty(overridesDirectory) && Directory.Exists(overridesDirectory))
        {
            // Enumerate all files and filter exact .json / .jsonc extensions so Windows 8.3 wildcard
            // quirks (*.json matching *.jsonc) never cause duplicate loads.
            string[] allFiles = Directory.GetFiles(overridesDirectory!, "*", SearchOption.TopDirectoryOnly);
            var extFiles = new List<string>(allFiles.Length);
            for (int i = 0; i < allFiles.Length; i++)
            {
                string ext = Path.GetExtension(allFiles[i]);
                if (!ext.Equals(".jsonc", StringComparison.OrdinalIgnoreCase)
                    && !ext.Equals(".json", StringComparison.OrdinalIgnoreCase))
                    continue;

                string fileName = Path.GetFileName(allFiles[i]);
                if (string.Equals(fileName, "00-base.jsonc", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "00-base.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                extFiles.Add(allFiles[i]);
            }

            extFiles.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(a), Path.GetFileName(b)));

            for (int i = 0; i < extFiles.Count; i++)
            {
                string fileName = Path.GetFileName(extFiles[i]);
                try
                {
                    builder.MergeJson(fileName, File.ReadAllText(extFiles[i]));
                }
                catch (Exception ex)
                {
                    builder.Errors.Add($"{fileName}: {ex.Message}");
                }
            }
        }

        _current = builder.Build();
        return _current;
    }

    /// <summary>
    /// Builds and activates a rule set from in-memory JSON layers (used by unit tests to verify merge/override precedence).
    /// </summary>
    public static PartRuleSet LoadFromJsonLayers(params (string name, string json)[] layers)
    {
        var builder = new RuleBuilder();
        string? embedded = ReadEmbeddedBaseJson();
        if (!string.IsNullOrEmpty(embedded))
            builder.MergeJson("00-base.jsonc (embedded)", embedded!);

        if (layers != null)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                try
                {
                    builder.MergeJson(layers[i].name, layers[i].json);
                }
                catch (Exception ex)
                {
                    builder.Errors.Add($"{layers[i].name}: {ex.Message}");
                }
            }
        }

        _current = builder.Build();
        return _current;
    }

    public static PartRuleSet ResetToEmbedded()
    {
        _current = BuildFromEmbedded();
        return _current;
    }

    private static PartRuleSet BuildFromEmbedded()
    {
        var builder = new RuleBuilder();
        string? embedded = ReadEmbeddedBaseJson();
        if (!string.IsNullOrEmpty(embedded))
        {
            try
            {
                builder.MergeJson("00-base.jsonc (embedded)", embedded!);
            }
            catch (Exception ex)
            {
                builder.Errors.Add($"embedded 00-base.jsonc: {ex.Message}");
            }
        }
        return builder.Build();
    }

    private static string? ReadEmbeddedBaseJson()
    {
        Assembly asm = typeof(PartRuleRegistry).Assembly;
        string[] names = asm.GetManifestResourceNames();
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i].EndsWith(EmbeddedBaseResourceSuffix, StringComparison.OrdinalIgnoreCase))
            {
                using Stream? stream = asm.GetManifestResourceStream(names[i]);
                if (stream == null) return null;
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
        }
        return null;
    }

    private sealed class RuleBuilder
    {
        private static readonly HashSet<string> KnownRootKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "schemaVersion", "description", "rules", "partOverrides", "weapons", "calibers", "$schema", "comment",
        };

        private static readonly HashSet<string> KnownRuleListKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "flowThroughSuppressors", "blastDiffusers", "blastDiffuserExactTokens",
            "explicitBrakes", "explicitCompensators", "flashHiders", "flashHiderExactTokens",
            "threadProtectorsAndAdapters", "adjustableGasBlocks", "adjustableGasBlockExclusions",
            "inlineOrPrecisionStocks", "pistolBraces", "wireOrFoldingStocks", "rigidPrecisionFoldingStocks",
            "nonButtstockAccessories", "combinedPistolGripButtstocks", "rubberButtpads",
            "hydraulicBufferTubes", "enhancedBufferTubes", "standardBufferTubes",
            "stockAdaptersRequiringButtstockFallback", "carryHandles", "canted45Foregrips",
            "enclosedForegrips", "angledForegrips", "stubbyHybridForegrips",
        };

        private static readonly HashSet<string> KnownPartOverrideKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "muzzleType", "stockStyle", "bufferTubeTier", "isButtpad", "isRealButtstock",
            "gasBlockAdjustable", "foregripAngledBias", "foregripCant45", "foregripEnclosed", "ignoreMod",
        };

        private static readonly HashSet<string> KnownWeaponOverrideKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "name", "action", "boreOffsetMm", "bcgMassKg", "bcgHeightOffsetMm", "bcgTravelMm",
            "isSmoothbore", "riflingTwistM", "defaultStock", "refBarrelIn",
            "isIntegrallySuppressed", "integralMuzzleType", "integralMuzzleRecoilPct",
            "hasIntegralStock", "isBullpup",
            "allowExternalHyperburstScale", "bypassToVanilla",
        };

        private static readonly HashSet<string> KnownCaliberOverrideKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "displayName", "matchTokens", "defaultBulletMassG", "defaultVelocityMps",
            "defaultCartridgeWeightKg", "defaultDiameterMm", "isSmoothbore", "isPistolCaliber",
            "maxCaseEnergyJ", "maxPowderMassG", "energyCapMinMassG", "maxProjectileMassG",
            "minPlausibleDiameterMm", "testBarrelIn",
        };

        private readonly Dictionary<string, List<string>> _lists = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, PartOverrideEntry> _partOverrides = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, WeaponArchetypeOverride> _weapons = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CaliberSpec> _calibers = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Loaded = new();
        public readonly List<string> Errors = new();

        public void MergeJson(string sourceName, string jsonText)
        {
            JsonValue root = JsonValue.Parse(jsonText);
            if (root.Kind != JsonKind.Object || root.ObjectValue == null)
                throw new FormatException("Root JSON value must be an object.");

            foreach (string rk in root.ObjectValue.Keys)
            {
                if (!KnownRootKeys.Contains(rk))
                    Errors.Add($"{sourceName}: unknown top-level key '{rk}'.");
            }

            if (root.TryGetProperty("rules", out JsonValue rulesObj) && rulesObj.Kind == JsonKind.Object && rulesObj.ObjectValue != null)
            {
                foreach (var kv in rulesObj.ObjectValue)
                {
                    if (!KnownRuleListKeys.Contains(kv.Key))
                        Errors.Add($"{sourceName}: unknown rules list '{kv.Key}'.");
                    MergeTokenList(kv.Key, kv.Value);
                }
            }

            if (root.TryGetProperty("partOverrides", out JsonValue partsObj) && partsObj.Kind == JsonKind.Object && partsObj.ObjectValue != null)
            {
                foreach (var kv in partsObj.ObjectValue)
                {
                    if (kv.Value.Kind != JsonKind.Object) continue;
                    MergePartOverride(sourceName, kv.Key.Trim(), kv.Value);
                }
            }

            if (root.TryGetProperty("weapons", out JsonValue weaponsObj) && weaponsObj.Kind == JsonKind.Object && weaponsObj.ObjectValue != null)
            {
                foreach (var kv in weaponsObj.ObjectValue)
                {
                    if (kv.Value.Kind != JsonKind.Object) continue;
                    MergeWeaponOverride(sourceName, kv.Key.Trim(), kv.Value);
                }
            }

            if (root.TryGetProperty("calibers", out JsonValue calsObj) && calsObj.Kind == JsonKind.Object && calsObj.ObjectValue != null)
            {
                foreach (var kv in calsObj.ObjectValue)
                {
                    if (kv.Value.Kind != JsonKind.Object) continue;
                    MergeCaliberOverride(sourceName, kv.Key.Trim(), kv.Value);
                }
            }

            Loaded.Add(sourceName);
        }

        private void MergeTokenList(string key, JsonValue val)
        {
            if (!_lists.TryGetValue(key, out List<string>? list))
            {
                list = new List<string>();
                _lists[key] = list;
            }

            if (val.Kind == JsonKind.Array && val.ArrayValue != null)
            {
                AddTokens(list, val.ArrayValue);
            }
            else if (val.Kind == JsonKind.Object)
            {
                if (val.TryGetProperty("replace", out JsonValue rep) && rep.Kind == JsonKind.Array && rep.ArrayValue != null)
                {
                    list.Clear();
                    AddTokens(list, rep.ArrayValue);
                }
                if (val.TryGetProperty("remove", out JsonValue rem) && rem.Kind == JsonKind.Array && rem.ArrayValue != null)
                {
                    RemoveTokens(list, rem.ArrayValue);
                }
                if (val.TryGetProperty("add", out JsonValue add) && add.Kind == JsonKind.Array && add.ArrayValue != null)
                {
                    AddTokens(list, add.ArrayValue);
                }
            }
        }

        private static void AddTokens(List<string> target, List<JsonValue> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind != JsonKind.String || string.IsNullOrEmpty(items[i].StringValue))
                    continue;
                string norm = items[i].StringValue!.ToLowerInvariant();
                if (!target.Contains(norm))
                    target.Add(norm);
            }
        }

        private static void RemoveTokens(List<string> target, List<JsonValue> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind != JsonKind.String || string.IsNullOrEmpty(items[i].StringValue))
                    continue;
                string norm = items[i].StringValue!.ToLowerInvariant();
                target.Remove(norm);
            }
        }

        private void MergePartOverride(string sourceName, string id, JsonValue obj)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (obj.ObjectValue != null)
            {
                foreach (string k in obj.ObjectValue.Keys)
                {
                    if (!KnownPartOverrideKeys.Contains(k))
                        Errors.Add($"{sourceName}: partOverrides['{id}'] unknown key '{k}'.");
                }
            }

            if (!_partOverrides.TryGetValue(id, out PartOverrideEntry? entry))
            {
                entry = new PartOverrideEntry();
                _partOverrides[id] = entry;
            }

            string? mt = obj.GetString("muzzleType");
            if (!string.IsNullOrEmpty(mt))
            {
                if (Enum.TryParse(mt, ignoreCase: true, out MuzzleType parsedMt))
                    entry.MuzzleType = parsedMt;
                else
                    Errors.Add($"{sourceName}: partOverrides['{id}'] unrecognized muzzleType '{mt}'.");
            }

            string? st = obj.GetString("stockStyle");
            if (!string.IsNullOrEmpty(st))
            {
                if (Enum.TryParse(st, ignoreCase: true, out StockType parsedSt))
                    entry.StockStyle = parsedSt;
                else
                    Errors.Add($"{sourceName}: partOverrides['{id}'] unrecognized stockStyle '{st}'.");
            }

            string? bt = obj.GetString("bufferTubeTier");
            if (!string.IsNullOrEmpty(bt))
            {
                if (Enum.TryParse(bt, ignoreCase: true, out BufferTubeTier parsedBt))
                    entry.BufferTubeTier = parsedBt;
                else
                    Errors.Add($"{sourceName}: partOverrides['{id}'] unrecognized bufferTubeTier '{bt}'.");
            }

            bool? isPad = obj.GetBool("isButtpad");
            if (isPad.HasValue) entry.IsButtpad = isPad.Value;

            bool? isRealButt = obj.GetBool("isRealButtstock");
            if (isRealButt.HasValue) entry.IsRealButtstock = isRealButt.Value;

            bool? adjGb = obj.GetBool("gasBlockAdjustable");
            if (adjGb.HasValue) entry.GasBlockAdjustable = adjGb.Value;

            double? fgBias = obj.GetDouble("foregripAngledBias");
            if (fgBias.HasValue) entry.ForegripAngledBias = SafeMath.Clamp(fgBias.Value, -1.0, 1.0);

            double? fgCant = obj.GetDouble("foregripCant45");
            if (fgCant.HasValue) entry.ForegripCant45 = SafeMath.Clamp(fgCant.Value, 0.0, 1.0);

            double? fgEncl = obj.GetDouble("foregripEnclosed");
            if (fgEncl.HasValue) entry.ForegripEnclosed = SafeMath.Clamp(fgEncl.Value, 0.0, 1.0);

            bool? ignore = obj.GetBool("ignoreMod");
            if (ignore.HasValue) entry.IgnoreMod = ignore.Value;
        }

        private void MergeWeaponOverride(string sourceName, string id, JsonValue obj)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (obj.ObjectValue != null)
            {
                foreach (string k in obj.ObjectValue.Keys)
                {
                    if (!KnownWeaponOverrideKeys.Contains(k))
                        Errors.Add($"{sourceName}: weapons['{id}'] unknown key '{k}'.");
                }
            }

            if (!_weapons.TryGetValue(id, out WeaponArchetypeOverride? entry))
            {
                entry = new WeaponArchetypeOverride();
                _weapons[id] = entry;
            }

            string? nm = obj.GetString("name");
            if (!string.IsNullOrEmpty(nm)) entry.Name = nm;

            string? act = obj.GetString("action");
            if (!string.IsNullOrEmpty(act))
            {
                if (Enum.TryParse(act, ignoreCase: true, out ActionType parsedAct))
                    entry.Action = parsedAct;
                else
                    Errors.Add($"{sourceName}: weapons['{id}'] unrecognized action '{act}'.");
            }

            double? boreMm = obj.GetDouble("boreOffsetMm");
            if (boreMm.HasValue) entry.BoreOffsetInlineM = SafeMath.Clamp(boreMm.Value * 0.001, 0.005, 0.065);

            double? bcgKg = obj.GetDouble("bcgMassKg");
            if (bcgKg.HasValue) entry.BcgMassKg = SafeMath.Clamp(bcgKg.Value, 0.0, 3.0);

            double? bcgHMm = obj.GetDouble("bcgHeightOffsetMm");
            if (bcgHMm.HasValue) entry.BcgHeightOffsetM = SafeMath.Clamp(bcgHMm.Value * 0.001, -0.04, 0.05);

            double? bcgTravMm = obj.GetDouble("bcgTravelMm");
            if (bcgTravMm.HasValue) entry.BcgTravelM = SafeMath.Clamp(bcgTravMm.Value * 0.001, 0.0, 0.25);

            bool? smooth = obj.GetBool("isSmoothbore");
            if (smooth.HasValue) entry.IsSmoothbore = smooth.Value;

            double? twist = obj.GetDouble("riflingTwistM");
            if (twist.HasValue) entry.RiflingTwistM = SafeMath.Clamp(twist.Value, 0.0, 1.0);

            string? stock = obj.GetString("defaultStock");
            if (!string.IsNullOrEmpty(stock))
            {
                if (Enum.TryParse(stock, ignoreCase: true, out StockType parsedStock))
                    entry.DefaultStock = parsedStock;
                else
                    Errors.Add($"{sourceName}: weapons['{id}'] unrecognized defaultStock '{stock}'.");
            }

            double? refBbl = obj.GetDouble("refBarrelIn");
            if (refBbl.HasValue) entry.RefBarrelIn = SafeMath.Clamp(refBbl.Value, 1.8, 36.0);

            bool? intSupp = obj.GetBool("isIntegrallySuppressed");
            if (intSupp.HasValue) entry.IsIntegrallySuppressed = intSupp.Value;

            string? intMuz = obj.GetString("integralMuzzleType");
            if (!string.IsNullOrEmpty(intMuz))
            {
                if (Enum.TryParse(intMuz, ignoreCase: true, out MuzzleType parsedIntMuz))
                    entry.IntegralMuzzleType = parsedIntMuz;
                else
                    Errors.Add($"{sourceName}: weapons['{id}'] unrecognized integralMuzzleType '{intMuz}'.");
            }

            double? intMuzRec = obj.GetDouble("integralMuzzleRecoilPct");
            if (intMuzRec.HasValue) entry.IntegralMuzzleRecoilPct = SafeMath.Clamp(intMuzRec.Value, -35.0, 0.0);

            bool? intStock = obj.GetBool("hasIntegralStock");
            if (intStock.HasValue) entry.HasIntegralStock = intStock.Value;

            bool? bullpup = obj.GetBool("isBullpup");
            if (bullpup.HasValue) entry.IsBullpup = bullpup.Value;

            bool? hyper = obj.GetBool("allowExternalHyperburstScale");
            if (hyper.HasValue) entry.AllowExternalHyperburstScale = hyper.Value;

            bool? bypass = obj.GetBool("bypassToVanilla");
            if (bypass.HasValue) entry.BypassToVanilla = bypass.Value;
        }

        private void MergeCaliberOverride(string sourceName, string key, JsonValue obj)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (obj.ObjectValue != null)
            {
                foreach (string k in obj.ObjectValue.Keys)
                {
                    if (!KnownCaliberOverrideKeys.Contains(k))
                        Errors.Add($"{sourceName}: calibers['{key}'] unknown key '{k}'.");
                }
            }

            bool hasPrev = _calibers.TryGetValue(key, out CaliberSpec prev);
            string displayName = obj.GetString("displayName") ?? (hasPrev ? prev.DisplayName : key);
            string[] matchTokens;
            if (obj.TryGetProperty("matchTokens", out JsonValue tokVal) && tokVal.Kind == JsonKind.Array && tokVal.ArrayValue != null)
            {
                var tokens = new List<string>();
                AddTokens(tokens, tokVal.ArrayValue);
                matchTokens = tokens.Count > 0 ? tokens.ToArray() : new[] { key.ToLowerInvariant() };
            }
            else if (hasPrev && prev.MatchTokens != null && prev.MatchTokens.Length > 0)
            {
                matchTokens = prev.MatchTokens;
            }
            else
            {
                matchTokens = new[] { key.ToLowerInvariant() };
            }

            double defMass = SafeMath.Clamp(obj.GetDouble("defaultBulletMassG") ?? (hasPrev ? prev.DefaultBulletMassG : 4.0), 0.1, 300.0);
            double defVel = SafeMath.Clamp(obj.GetDouble("defaultVelocityMps") ?? (hasPrev ? prev.DefaultVelocityMps : 800.0), 40.0, 1800.0);
            double defCart = SafeMath.Clamp(obj.GetDouble("defaultCartridgeWeightKg") ?? (hasPrev ? prev.DefaultCartridgeWeightKg : 0.015), 0.001, 0.500);
            double defDia = SafeMath.Clamp(obj.GetDouble("defaultDiameterMm") ?? (hasPrev ? prev.DefaultDiameterMm : 7.62), 2.0, 40.0);
            bool smooth = obj.GetBool("isSmoothbore") ?? (hasPrev && prev.IsSmoothbore);
            bool pistol = obj.GetBool("isPistolCaliber") ?? (hasPrev && prev.IsPistolCaliber);
            double maxE = SafeMath.Clamp(obj.GetDouble("maxCaseEnergyJ") ?? (hasPrev ? prev.MaxCaseEnergyJ : 0.0), 0.0, 50000.0);
            double maxPow = SafeMath.Clamp(obj.GetDouble("maxPowderMassG") ?? (hasPrev ? prev.MaxPowderMassG : 5.0), 0.1, 40.0);
            double minEcap = SafeMath.Clamp(obj.GetDouble("energyCapMinMassG") ?? (hasPrev ? prev.EnergyCapMinMassG : 0.0), 0.0, 300.0);
            double maxProj = SafeMath.Clamp(obj.GetDouble("maxProjectileMassG") ?? (hasPrev ? prev.MaxProjectileMassG : 0.0), 0.0, 500.0);
            double minDia = SafeMath.Clamp(obj.GetDouble("minPlausibleDiameterMm") ?? (hasPrev ? prev.MinPlausibleDiameterMm : 0.0), 0.0, 40.0);
            double testBbl = SafeMath.Clamp(obj.GetDouble("testBarrelIn") ?? (hasPrev ? prev.TestBarrelIn : 16.0), 1.8, 36.0);

            _calibers[key] = new CaliberSpec(
                canonicalKey: key,
                displayName: displayName,
                matchTokens: matchTokens,
                defaultBulletMassG: defMass,
                defaultVelocityMps: defVel,
                defaultCartridgeWeightKg: defCart,
                defaultDiameterMm: defDia,
                isSmoothbore: smooth,
                isPistolCaliber: pistol,
                maxCaseEnergyJ: maxE,
                maxPowderMassG: maxPow,
                energyCapMinMassG: minEcap,
                maxProjectileMassG: maxProj,
                minPlausibleDiameterMm: minDia,
                testBarrelIn: testBbl);
        }

        private string[] GetList(string key)
        {
            return _lists.TryGetValue(key, out List<string>? list) ? list.ToArray() : Array.Empty<string>();
        }

        public PartRuleSet Build()
        {
            var rs = new PartRuleSet
            {
                FlowThroughSuppressors = GetList("flowThroughSuppressors"),
                BlastDiffusers = GetList("blastDiffusers"),
                BlastDiffuserExactTokens = GetList("blastDiffuserExactTokens"),
                ExplicitBrakes = GetList("explicitBrakes"),
                ExplicitCompensators = GetList("explicitCompensators"),
                FlashHiders = GetList("flashHiders"),
                FlashHiderExactTokens = GetList("flashHiderExactTokens"),
                ThreadProtectorsAndAdapters = GetList("threadProtectorsAndAdapters"),
                AdjustableGasBlocks = GetList("adjustableGasBlocks"),
                AdjustableGasBlockExclusions = GetList("adjustableGasBlockExclusions"),
                InlineOrPrecisionStocks = GetList("inlineOrPrecisionStocks"),
                PistolBraces = GetList("pistolBraces"),
                WireOrFoldingStocks = GetList("wireOrFoldingStocks"),
                RigidPrecisionFoldingStocks = GetList("rigidPrecisionFoldingStocks"),
                NonButtstockAccessories = GetList("nonButtstockAccessories"),
                CombinedPistolGripButtstocks = GetList("combinedPistolGripButtstocks"),
                RubberButtpads = GetList("rubberButtpads"),
                HydraulicBufferTubes = GetList("hydraulicBufferTubes"),
                EnhancedBufferTubes = GetList("enhancedBufferTubes"),
                StandardBufferTubes = GetList("standardBufferTubes"),
                StockAdaptersRequiringButtstockFallback = GetList("stockAdaptersRequiringButtstockFallback"),
                CarryHandles = GetList("carryHandles"),
                Canted45Foregrips = GetList("canted45Foregrips"),
                EnclosedForegrips = GetList("enclosedForegrips"),
                AngledForegrips = GetList("angledForegrips"),
                StubbyHybridForegrips = GetList("stubbyHybridForegrips"),
            };

            foreach (var kv in _partOverrides) rs.PartOverrides[kv.Key] = kv.Value;
            foreach (var kv in _weapons) rs.Weapons[kv.Key] = kv.Value;
            foreach (var kv in _calibers) rs.Calibers[kv.Key] = kv.Value;
            rs.LoadedFiles.AddRange(Loaded);
            rs.LoadErrors.AddRange(Errors);
            return rs;
        }
    }
}
