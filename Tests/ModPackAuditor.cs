using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Tests;

/// <summary>
/// Third-party SPT server mod pack auditor (v2).
/// Resolves full itemTplToClone chains against vanilla SPT items.json + chained custom items,
/// catching all custom weapons (including WTT-Armory / ContentBackport clones that inherit
/// weapClass/ammoCaliber from their clone target), stock HasShoulderContact bugs, pistol-grip
/// stock subtrees (SVD), extreme receiver weights, unparseable barrels, ammo sanitizer hits,
/// and unknown calibers.
/// Usage: dotnet run --project Tests -- --audit-mods [modsDir] [--data sptDbDir] [--verbose] [--strict]
/// </summary>
internal static class ModPackAuditor
{
    public const string DefaultModsDir = @"C:\Games\SPT\SPT_Runtime\user\mods";

    private const string ParentWeapon = "5422acb9af1c889c16000029";
    private const string ParentAmmo = "5485a8684bdc2da71d8b4567";
    private const string ParentBarrel = "555ef6e44bdc2de9068b457e";
    private const string ParentStock = "55818a594bdc2db9688b456a";
    private const string ParentMuzzle = "5448fe394bdc2d0d028b456c";
    private const string ParentSilencer = "550aa4cd4bdc2dd8348b456c";
    private const string ParentFlashHider = "550aa4bf4bdc2dd6348b456b";
    private const string ParentMuzzleCombo = "550aa4dd4bdc2dc9348b4569";
    private const string ParentForegrip = "55818af64bdc2d5b648b4570";

    private sealed class ItemRecord
    {
        public string Id = string.Empty;
        public string ModName = "vanilla";
        public bool IsModded;
        public string? ParentId;
        public string? CloneId;
        public string Name = string.Empty;
        public string RawName = string.Empty;
        public string? WeapClass;
        public string? AmmoCaliber;
        public string? Caliber;
        public double? Rpm;
        public double? Weight;
        public double? Recoil;
        public double? Ergonomics;
        public double? Loudness;
        public string? MuzzleModType;
        public double? Velocity;
        public double? CenterOfImpact;
        public double? BulletMassGram;
        public double? InitialSpeed;
        public int? ProjectileCount;
        public double? BulletDiameterMm;
        public bool? HasShoulderContact;
        public bool? BoltAction;
        public List<string>? SlotNames;
        public List<string>? PistolGripSlotFilters;
    }

    private sealed class ResolvedItem
    {
        public ItemRecord Raw = null!;
        public string EffectiveParent = string.Empty;
        public string WeapClass = string.Empty;
        public string AmmoCaliber = string.Empty;
        public string Caliber = string.Empty;
        public double Rpm;
        public double Weight;
        public double Recoil;
        public double Ergonomics;
        public double Loudness;
        public string MuzzleModType = string.Empty;
        public bool HasVelocityOrCoi;
        public double BulletMassGram = -1.0;
        public double InitialSpeed = -1.0;
        public int ProjectileCount = 1;
        public double BulletDiameterMm = 7.62;
        public bool HasShoulderContact;
        public bool BoltAction;
        public List<string> SlotNames = new();
        public List<string> PistolGripSlotFilters = new();
    }

    public static int Run(string[] args)
    {
        bool verbose = Array.Exists(args, a => a.Equals("--verbose", StringComparison.OrdinalIgnoreCase));
        bool strict = Array.Exists(args, a => a.Equals("--strict", StringComparison.OrdinalIgnoreCase));
        string modsDir = DefaultModsDir;
        string sptDataDir = PhysicsMatrixAuditor.DefaultSptDataDir;

        for (int i = 1; i < args.Length; i++)
        {
            string a = args[i];
            if (a.Equals("--data", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                sptDataDir = args[++i];
            else if (!a.StartsWith("--", StringComparison.Ordinal) && modsDir == DefaultModsDir)
                modsDir = a;
        }

        if (!Directory.Exists(modsDir))
        {
            Console.Error.WriteLine($"ERROR: Mods directory not found at '{modsDir}'");
            return 1;
        }

        string rulesDir = Path.Combine(AppContext.BaseDirectory, "Rules");
        if (!Directory.Exists(rulesDir))
            rulesDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Core", "Rules"));
        PartRuleSet rules = PartRuleRegistry.LoadFromDirectory(rulesDir);

        var items = new Dictionary<string, ItemRecord>(StringComparer.Ordinal);
        var vanillaParentMap = new Dictionary<string, string>(StringComparer.Ordinal);

        // 1. Load vanilla items.json for full clone-chain & parent-hierarchy resolution
        string vanillaItemsPath = Path.Combine(sptDataDir, "templates", "items.json");
        int vanillaLoaded = 0;
        if (File.Exists(vanillaItemsPath))
        {
            using JsonDocument vdoc = JsonDocument.Parse(File.ReadAllBytes(vanillaItemsPath));
            foreach (var kv in vdoc.RootElement.EnumerateObject())
            {
                if (kv.Value.ValueKind != JsonValueKind.Object) continue;
                string? parent = GetStrNull(kv.Value, "_parent");
                if (!string.IsNullOrEmpty(parent))
                    vanillaParentMap[kv.Name] = parent;
                var rec = ExtractRecord(kv.Name, "vanilla", isModded: false, kv.Value);
                if (rec != null)
                {
                    items[kv.Name] = rec;
                    vanillaLoaded++;
                }
            }
        }

        // 2. Scan all server mod JSON/JSONC files
        var docOpts = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        int filesScanned = 0;
        int moddedItemsSeen = 0;
        var moddedIds = new List<string>();

        foreach (string modFolder in Directory.GetDirectories(modsDir))
        {
            string modName = Path.GetFileName(modFolder);
            IEnumerable<string> jsonFiles;
            try { jsonFiles = Directory.EnumerateFiles(modFolder, "*.json*", SearchOption.AllDirectories); }
            catch { continue; }

            foreach (string file in jsonFiles)
            {
                string ext = Path.GetExtension(file);
                if (!ext.Equals(".json", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".jsonc", StringComparison.OrdinalIgnoreCase))
                    continue;
                string lowerPath = file.ToLowerInvariant();
                if (lowerPath.Contains("locales") || lowerPath.Contains("node_modules")
                    || lowerPath.Contains("package.json") || lowerPath.Contains("\\.git\\"))
                    continue;

                filesScanned++;
                JsonDocument doc;
                try { doc = JsonDocument.Parse(File.ReadAllBytes(file), docOpts); }
                catch { continue; }

                using (doc)
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                        continue;

                    foreach (var kv in doc.RootElement.EnumerateObject())
                    {
                        if (kv.Value.ValueKind != JsonValueKind.Object) continue;
                        string id = kv.Name;
                        if (id.Length < 16 || id.Length > 32) continue;

                        var rec = ExtractRecord(id, modName, isModded: true, kv.Value);
                        if (rec == null) continue;
                        if (!items.ContainsKey(id) || !items[id].IsModded)
                            moddedIds.Add(id);
                        items[id] = rec;
                        moddedItemsSeen++;
                    }
                }
            }
        }

        // Helper: check parent hierarchy through vanillaParentMap + items
        bool IsDescendant(string? idOrParent, string ancestor)
        {
            string? cur = idOrParent;
            for (int depth = 0; depth < 14 && !string.IsNullOrEmpty(cur); depth++)
            {
                if (cur == ancestor) return true;
                if (vanillaParentMap.TryGetValue(cur, out string? vp))
                {
                    cur = vp;
                    continue;
                }
                if (items.TryGetValue(cur, out ItemRecord? rec))
                {
                    if (!string.IsNullOrEmpty(rec.ParentId)) { cur = rec.ParentId; continue; }
                    if (!string.IsNullOrEmpty(rec.CloneId)) { cur = rec.CloneId; continue; }
                }
                break;
            }
            return false;
        }

        // Helper: resolve chained itemTplToClone inheritance
        ResolvedItem Resolve(ItemRecord raw)
        {
            var chain = new List<ItemRecord> { raw };
            var visited = new HashSet<string>(StringComparer.Ordinal) { raw.Id };
            string? next = raw.CloneId;
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(next); depth++)
            {
                if (!visited.Add(next)) break;
                if (!items.TryGetValue(next, out ItemRecord? parentRec)) break;
                chain.Add(parentRec);
                next = parentRec.CloneId;
            }

            // First non-null value wins along chain (child overrides clone target)
            string effParent = chain.Select(c => c.ParentId).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? string.Empty;
            if (string.IsNullOrEmpty(effParent) && !string.IsNullOrEmpty(raw.CloneId) && vanillaParentMap.TryGetValue(raw.CloneId, out string? vp))
                effParent = vp;

            return new ResolvedItem
            {
                Raw = raw,
                EffectiveParent = effParent,
                WeapClass = chain.Select(c => c.WeapClass).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? string.Empty,
                AmmoCaliber = chain.Select(c => c.AmmoCaliber).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? string.Empty,
                Caliber = chain.Select(c => c.Caliber).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? string.Empty,
                Rpm = chain.Select(c => c.Rpm).FirstOrDefault(v => v.HasValue) ?? 0.0,
                Weight = chain.Select(c => c.Weight).FirstOrDefault(v => v.HasValue) ?? 0.0,
                Recoil = chain.Select(c => c.Recoil).FirstOrDefault(v => v.HasValue) ?? 0.0,
                Ergonomics = chain.Select(c => c.Ergonomics).FirstOrDefault(v => v.HasValue) ?? 0.0,
                Loudness = chain.Select(c => c.Loudness).FirstOrDefault(v => v.HasValue) ?? 0.0,
                MuzzleModType = chain.Select(c => c.MuzzleModType).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? string.Empty,
                HasVelocityOrCoi = chain.Any(c => c.Velocity.HasValue || c.CenterOfImpact.HasValue),
                BulletMassGram = chain.Select(c => c.BulletMassGram).FirstOrDefault(v => v.HasValue) ?? -1.0,
                InitialSpeed = chain.Select(c => c.InitialSpeed).FirstOrDefault(v => v.HasValue) ?? -1.0,
                ProjectileCount = chain.Select(c => c.ProjectileCount).FirstOrDefault(v => v.HasValue) ?? 1,
                BulletDiameterMm = chain.Select(c => c.BulletDiameterMm).FirstOrDefault(v => v.HasValue) ?? 7.62,
                HasShoulderContact = chain.Select(c => c.HasShoulderContact).FirstOrDefault(v => v.HasValue) ?? false,
                BoltAction = chain.Select(c => c.BoltAction).FirstOrDefault(v => v.HasValue) ?? false,
                SlotNames = chain.Select(c => c.SlotNames).FirstOrDefault(s => s != null && s.Count > 0) ?? new List<string>(),
                PistolGripSlotFilters = chain.Select(c => c.PistolGripSlotFilters).FirstOrDefault(s => s != null && s.Count > 0) ?? new List<string>(),
            };
        }

        // 3. Audit every modded item
        int weaponsFound = 0, weaponsWithRule = 0;
        int stocksFound = 0, stocksGuarded = 0, barrelsFound = 0, barrelsParsed = 0, ammoFound = 0, ammoSanitized = 0;
        int muzzlesFound = 0, foregripsFound = 0;

        var unknownCalibers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var weaponAnomalies = new List<string>();
        var stockAnomalies = new List<string>();
        var muzzleCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var muzzleDetails = new List<string>();
        var foregripCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var foregripDetails = new List<string>();
        var unparsedBarrels = new List<string>();
        var sanitizedAmmo = new List<string>();
        var weaponsWithoutRule = new List<string>();

        foreach (string id in moddedIds)
        {
            ItemRecord raw = items[id];
            ResolvedItem res = Resolve(raw);
            string displayName = string.IsNullOrWhiteSpace(raw.Name) ? id : raw.Name;
            string searchText = $"{raw.RawName} {raw.Name}".Trim();

            // A. Modded Weapons
            bool isWeapon = IsDescendant(res.EffectiveParent, ParentWeapon)
                || !string.IsNullOrEmpty(res.WeapClass);
            if (isWeapon)
            {
                weaponsFound++;
                bool hasRule = rules.Weapons.ContainsKey(id);
                if (hasRule) weaponsWithRule++;
                else weaponsWithoutRule.Add($"[{raw.ModName}] {id} | {displayName} | class={res.WeapClass} cal={res.AmmoCaliber} rpm={res.Rpm:0} wt={res.Weight:F2}kg");

                if (!string.IsNullOrEmpty(res.AmmoCaliber) && !BallisticCatalog.TryGetSpec(res.AmmoCaliber, out _))
                    unknownCalibers.Add($"{res.AmmoCaliber} (weapon {displayName} in {raw.ModName})");

                bool isPistol = res.WeapClass.Equals("pistol", StringComparison.OrdinalIgnoreCase)
                    || res.WeapClass.Equals("revolver", StringComparison.OrdinalIgnoreCase);
                bool hasStockSlot = res.SlotNames.Any(s => s.Contains("stock", StringComparison.OrdinalIgnoreCase));
                bool hasBarrelSlot = res.SlotNames.Any(s => s.Contains("barrel", StringComparison.OrdinalIgnoreCase));

                // Check if any mod_pistol_grip filter item is an unguarded PistolGrip-parented stock
                bool hasUnguardedPgStock = false;
                foreach (string fid in res.PistolGripSlotFilters)
                {
                    if (!items.TryGetValue(fid, out ItemRecord? fRec)) continue;
                    ResolvedItem fRes = Resolve(fRec);
                    if (IsDescendant(fRes.EffectiveParent, ParentStock))
                        continue; // Stock-parented Hera CQR / AXMC grip chassis handled directly by Stock walk
                    string fText = $"{fRec.RawName} {fRec.Name}".Trim();
                    bool looksLikeStock = fText.Contains("stock", StringComparison.OrdinalIgnoreCase)
                        && !fText.Contains("adapter", StringComparison.OrdinalIgnoreCase)
                        && !fText.Contains("tube", StringComparison.OrdinalIgnoreCase);
                    if (looksLikeStock
                        && !PartClassificationRules.IsPistolGripThumbholeStock(fRes.HasShoulderContact, fText, hasEmptyChildStockSlot: false, fRes.Recoil))
                    {
                        hasUnguardedPgStock = true;
                        break;
                    }
                }

                var flags = new List<string>();
                if (res.WeapClass.Equals("smg", StringComparison.OrdinalIgnoreCase) && res.Weight > 2.5 && !hasRule)
                    flags.Add($"HEAVY_SMG_RCV({res.Weight:F2}kg)");
                if ((res.WeapClass.Equals("sniperRifle", StringComparison.OrdinalIgnoreCase)
                     || res.WeapClass.Equals("marksmanRifle", StringComparison.OrdinalIgnoreCase))
                    && res.Weight > 0.0 && res.Weight < 2.0 && !hasBarrelSlot && !hasStockSlot && !hasRule)
                    flags.Add($"LIGHT_INTEGRAL_SNIPER({res.Weight:F2}kg)");
                if (hasUnguardedPgStock)
                    flags.Add("UNGUARDED_PISTOL_GRIP_STOCK");
                if (!isPistol && !hasStockSlot && !hasRule && res.SlotNames.Count > 0)
                    flags.Add("NO_STOCK_SLOT");

                if (flags.Count > 0)
                    weaponAnomalies.Add($"[{raw.ModName}] {id} | {displayName} ({res.WeapClass}, {res.Weight:F2}kg): {string.Join(", ", flags)}");
                continue;
            }

            // B. Modded Stocks (verify PAR's actual classifier guards neutralize third-party HasShoulderContact quirks)
            if (IsDescendant(res.EffectiveParent, ParentStock))
            {
                stocksFound++;
                bool hasChildStockSlot = res.SlotNames.Any(s => s.Contains("stock", StringComparison.OrdinalIgnoreCase));
                bool parIsButtpad = PartClassificationRules.IsRubberButtpad(searchText, id);
                bool parIsNonButt = PartClassificationRules.IsNonButtstockAccessoryOrGrip(searchText, id);
                bool parRequiresChildButt = hasChildStockSlot || PartClassificationRules.RequiresPopulatedChildButtstockSlot(searchText, res.Recoil);

                bool isCapOrAdapter = parIsNonButt
                    || searchText.Contains("cap", StringComparison.OrdinalIgnoreCase)
                    || searchText.Contains("adapter", StringComparison.OrdinalIgnoreCase)
                    || searchText.Contains("buffer tube", StringComparison.OrdinalIgnoreCase);

                if (!res.HasShoulderContact && res.Recoil <= -10.0 && !isCapOrAdapter)
                {
                    if (parIsButtpad)
                        stocksGuarded++;
                    else
                        stockAnomalies.Add($"[{raw.ModName}] {id} | {displayName}: UNHANDLED_NO_SHOULDER (HasShoulderContact=false, Recoil={res.Recoil:F1}%)");
                }
                else if (res.HasShoulderContact && res.Recoil >= -5.0 && isCapOrAdapter)
                {
                    if (parIsNonButt || parRequiresChildButt)
                        stocksGuarded++;
                    else
                        stockAnomalies.Add($"[{raw.ModName}] {id} | {displayName}: UNHANDLED_SHOULDER_CAP (HasShoulderContact=true, Recoil={res.Recoil:F1}%)");
                }
                continue;
            }

            // C. Modded Barrels
            if (IsDescendant(res.EffectiveParent, ParentBarrel))
            {
                barrelsFound++;
                if (PartClassificationRules.TryParseBarrelLengthInches(searchText, out _))
                    barrelsParsed++;
                else
                    unparsedBarrels.Add($"[{raw.ModName}] {id} | {displayName} (clone={raw.CloneId ?? "-"})");
                continue;
            }

            // D. Modded Ammo
            if (IsDescendant(res.EffectiveParent, ParentAmmo)
                || (!string.IsNullOrEmpty(res.Caliber) && res.BulletMassGram >= 0.0 && res.InitialSpeed > 0.0))
            {
                if (string.IsNullOrEmpty(res.Caliber) || res.BulletMassGram < 0.0 || res.InitialSpeed <= 0.0)
                    continue;
                ammoFound++;
                if (!BallisticCatalog.TryGetSpec(res.Caliber, out _))
                    unknownCalibers.Add($"{res.Caliber} (ammo {displayName} in {raw.ModName})");

                var ai = new AmmoPhysicsInput
                {
                    TemplateId = id,
                    Name = displayName,
                    Caliber = res.Caliber,
                    BulletMassGrams = res.BulletMassGram,
                    ProjectileCount = Math.Max(1, res.ProjectileCount),
                    InitialSpeedMps = res.InitialSpeed,
                    CartridgeWeightKg = res.Weight > 0.0 ? res.Weight : 0.012,
                    BulletDiameterMm = res.BulletDiameterMm,
                };
                var san = ai.EvaluateSanitized();
                if (!string.IsNullOrEmpty(san.RuleTag))
                {
                    ammoSanitized++;
                    sanitizedAmmo.Add($"[{raw.ModName}] {displayName} ({res.Caliber}): {san.RuleTag} (BM={res.BulletMassGram:F2}g v={res.InitialSpeed:F0})");
                }
                continue;
            }

            // E. Modded Muzzles & Silencers
            if (IsDescendant(res.EffectiveParent, ParentMuzzle)
                || IsDescendant(res.EffectiveParent, ParentSilencer)
                || IsDescendant(res.EffectiveParent, ParentFlashHider)
                || IsDescendant(res.EffectiveParent, ParentMuzzleCombo))
            {
                muzzlesFound++;
                bool isSilClass = IsDescendant(res.EffectiveParent, ParentSilencer);
                bool isSilType = res.MuzzleModType.Equals("silencer", StringComparison.OrdinalIgnoreCase)
                    || res.MuzzleModType.Equals("pms", StringComparison.OrdinalIgnoreCase);
                bool isBrakeOrComp = res.MuzzleModType.Equals("brake", StringComparison.OrdinalIgnoreCase)
                    || res.MuzzleModType.Equals("conpensator", StringComparison.OrdinalIgnoreCase);
                bool hasChildMuz = res.SlotNames.Any(s => s.Contains("muzzle", StringComparison.OrdinalIgnoreCase));

                string mCls;
                if (PartClassificationRules.IsIgnoredByOverride(id))
                    mCls = "Ignored(Override)";
                else if (rules.TryGetPartOverride(id, out PartOverrideEntry po) && po.MuzzleType.HasValue)
                    mCls = po.MuzzleType.Value.ToString() + "(Override)";
                else if (isSilClass && PartClassificationRules.IsSilencerParentedBarrel(searchText, res.Loudness, res.MuzzleModType, id))
                    mCls = "SilencerParentedBarrel";
                else if (PartClassificationRules.IsFalseSilencerMuzzleBrake(isSilClass, isSilType, searchText, res.Loudness))
                    mCls = "MuzzleBrake(FalseSilFix)";
                else if (isSilClass || isSilType)
                    mCls = PartClassificationRules.IsFlowThroughSuppressor(searchText) ? "FlowSuppressor" : "Suppressor";
                else if (PartClassificationRules.IsThreadProtectorOrAdapter(searchText, res.Recoil, isBrakeOrComp, hasChildMuz))
                    mCls = "ThreadCap/Adapter";
                else
                    mCls = PartClassificationRules.ClassifyNonSilencerMuzzle(res.MuzzleModType, res.Recoil, searchText, id).ToString();

                muzzleCounts[mCls] = muzzleCounts.TryGetValue(mCls, out int mc) ? mc + 1 : 1;
                if (verbose)
                    muzzleDetails.Add($"[{raw.ModName}] {id} | {displayName} -> {mCls} (mmt={res.MuzzleModType}, rec={res.Recoil:0.#}%, loud={res.Loudness:0})");
                continue;
            }

            // F. Modded Foregrips
            if (IsDescendant(res.EffectiveParent, ParentForegrip))
            {
                foregripsFound++;
                string fgCls;
                if (PartClassificationRules.IsIgnoredByOverride(id))
                    fgCls = "Ignored(Override)";
                else if (PartClassificationRules.IsCarryHandleNotForegrip(searchText))
                    fgCls = "CarryHandle(Skipped)";
                else
                    fgCls = PartClassificationRules.EvaluateForegripPrior(id, searchText, res.Ergonomics, res.Recoil).ToDisplayStyle().ToString();

                foregripCounts[fgCls] = foregripCounts.TryGetValue(fgCls, out int fc) ? fc + 1 : 1;
                if (verbose)
                    foregripDetails.Add($"[{raw.ModName}] {id} | {displayName} -> {fgCls} (ergo={res.Ergonomics:0.#}, rec={res.Recoil:0.#}%)");
                continue;
            }
        }

        int fallbackWeapons = weaponsFound - weaponsWithRule;
        Console.WriteLine($"=== PAR Third-Party Mod Pack Auditor v2 ({(strict ? "STRICT" : "DIAGNOSTIC")}, Full Clone-Chain Resolution) ===");
        Console.WriteLine($"Mods Dir:          {modsDir}");
        Console.WriteLine($"Vanilla DB Items:  {vanillaLoaded} ({(vanillaLoaded > 0 ? "loaded" : "not found")})");
        Console.WriteLine($"PAR Rules:         {string.Join(" + ", rules.LoadedFiles)} (weapons={rules.Weapons.Count}, calibers={rules.Calibers.Count})");
        Console.WriteLine($"Files Scanned:     {filesScanned} | Modded Items: {moddedItemsSeen}");
        Console.WriteLine($"Modded Weapons:    {weaponsFound} (explicit rule={weaponsWithRule}, fallback={fallbackWeapons}, structural flags={weaponAnomalies.Count})");
        Console.WriteLine($"Modded Stocks:     {stocksFound} (PAR guards neutralized={stocksGuarded}, unhandled anomalies={stockAnomalies.Count})");
        Console.WriteLine($"Modded Muzzles:    {muzzlesFound} ({string.Join(", ", muzzleCounts.OrderByDescending(k => k.Value).Select(k => $"{k.Key}={k.Value}"))})");
        Console.WriteLine($"Modded Foregrips:  {foregripsFound} ({string.Join(", ", foregripCounts.OrderByDescending(k => k.Value).Select(k => $"{k.Key}={k.Value}"))})");
        Console.WriteLine($"Modded Barrels:    {barrelsFound} (length parsed={barrelsParsed}/{barrelsFound}, unparsed={unparsedBarrels.Count})");
        Console.WriteLine($"Modded Ammo:       {ammoFound} (sanitizer guards fired={ammoSanitized})");
        Console.WriteLine($"Unknown Calibers:  {unknownCalibers.Count}");

        if (unknownCalibers.Count > 0)
        {
            Console.WriteLine("\n--- Unknown Calibers ---");
            foreach (string u in unknownCalibers.OrderBy(s => s, StringComparer.Ordinal))
                Console.WriteLine("  " + u);
        }
        if (weaponAnomalies.Count > 0)
        {
            Console.WriteLine($"\n--- Weapon Structural Anomalies ({weaponAnomalies.Count}) ---");
            foreach (string w in weaponAnomalies) Console.WriteLine("  " + w);
        }
        if (stockAnomalies.Count > 0)
        {
            Console.WriteLine($"\n--- Stock HasShoulderContact Anomalies ({stockAnomalies.Count}) ---");
            foreach (string s in stockAnomalies) Console.WriteLine("  " + s);
        }
        if (unparsedBarrels.Count > 0)
        {
            Console.WriteLine($"\n--- Unparsed Barrels (Using 3D-Rigid Length Fallback, {unparsedBarrels.Count}) ---");
            foreach (string b in unparsedBarrels.Take(verbose ? unparsedBarrels.Count : 20))
                Console.WriteLine("  " + b);
        }
        if (sanitizedAmmo.Count > 0)
        {
            Console.WriteLine($"\n--- Ammo Sanitizer Hits ({sanitizedAmmo.Count}) ---");
            foreach (string s in sanitizedAmmo.Take(verbose ? sanitizedAmmo.Count : 20))
                Console.WriteLine("  " + s);
        }
        if (verbose && weaponsWithoutRule.Count > 0)
        {
            Console.WriteLine($"\n--- Modded Weapons Without Explicit Override Rule ({weaponsWithoutRule.Count}) ---");
            foreach (string w in weaponsWithoutRule) Console.WriteLine("  " + w);
        }
        if (verbose && muzzleDetails.Count > 0)
        {
            Console.WriteLine($"\n--- Modded Muzzle Classifications ({muzzleDetails.Count}) ---");
            foreach (string m in muzzleDetails) Console.WriteLine("  " + m);
        }
        if (verbose && foregripDetails.Count > 0)
        {
            Console.WriteLine($"\n--- Modded Foregrip Classifications ({foregripDetails.Count}) ---");
            foreach (string f in foregripDetails) Console.WriteLine("  " + f);
        }

        if (strict)
        {
            bool hasStrictFailure = unknownCalibers.Count > 0
                || weaponAnomalies.Count > 0
                || stockAnomalies.Count > 0
                || fallbackWeapons > 0;
            if (hasStrictFailure)
            {
                Console.WriteLine($"\n[STRICT FAIL] Unresolved mod-pack items: unknownCalibers={unknownCalibers.Count}, weaponAnomalies={weaponAnomalies.Count}, stockAnomalies={stockAnomalies.Count}, fallbackWeapons={fallbackWeapons}");
                return 1;
            }
        }

        return 0;
    }

    private static ItemRecord? ExtractRecord(string id, string modName, bool isModded, JsonElement item)
    {
        JsonElement props = default;
        bool hasProps = false;
        if (item.TryGetProperty("overrideProperties", out var ov) && ov.ValueKind == JsonValueKind.Object)
        {
            props = ov;
            hasProps = true;
        }
        else if (item.TryGetProperty("_props", out var pr) && pr.ValueKind == JsonValueKind.Object)
        {
            props = pr;
            hasProps = true;
        }

        string? cloneId = GetStrNull(item, "itemTplToClone");
        string? parentId = GetStrNull(item, "parentId") ?? GetStrNull(item, "_parent");
        if (!hasProps && string.IsNullOrEmpty(cloneId))
            return null;

        string rawName = GetStrNull(item, "_name") ?? string.Empty;
        string name = rawName;
        if (item.TryGetProperty("locales", out var locs) && locs.ValueKind == JsonValueKind.Object
            && locs.TryGetProperty("en", out var enLoc) && enLoc.ValueKind == JsonValueKind.Object)
        {
            string? ln = GetStrNull(enLoc, "name");
            string? ls = GetStrNull(enLoc, "shortName");
            if (!string.IsNullOrWhiteSpace(ln)) name = ln!;
            else if (!string.IsNullOrWhiteSpace(ls)) name = ls!;
        }

        var rec = new ItemRecord
        {
            Id = id,
            ModName = modName,
            IsModded = isModded,
            ParentId = parentId,
            CloneId = cloneId,
            Name = name,
            RawName = rawName,
        };

        if (hasProps)
        {
            rec.WeapClass = GetStrNull(props, "weapClass");
            rec.AmmoCaliber = GetStrNull(props, "ammoCaliber");
            rec.Caliber = GetStrNull(props, "Caliber");
            rec.Rpm = GetNumNull(props, "bFirerate");
            rec.Weight = GetNumNull(props, "Weight");
            rec.Recoil = GetNumNull(props, "Recoil");
            rec.Ergonomics = GetNumNull(props, "Ergonomics");
            rec.Loudness = GetNumNull(props, "Loudness");
            rec.MuzzleModType = GetStrNull(props, "muzzleModType");
            rec.Velocity = GetNumNull(props, "Velocity");
            rec.CenterOfImpact = GetNumNull(props, "CenterOfImpact");
            rec.BulletMassGram = GetNumNull(props, "BulletMassGram");
            rec.InitialSpeed = GetNumNull(props, "InitialSpeed");
            double? pc = GetNumNull(props, "ProjectileCount");
            if (pc.HasValue) rec.ProjectileCount = (int)pc.Value;
            rec.BulletDiameterMm = GetNumNull(props, "BulletDiameterMilimeters");
            rec.HasShoulderContact = GetBoolNull(props, "HasShoulderContact");
            rec.BoltAction = GetBoolNull(props, "BoltAction");

            if (props.TryGetProperty("Slots", out var slotsEl) && slotsEl.ValueKind == JsonValueKind.Array)
            {
                var slotNames = new List<string>();
                var pgFilters = new List<string>();
                foreach (var sl in slotsEl.EnumerateArray())
                {
                    if (sl.ValueKind != JsonValueKind.Object) continue;
                    string? sn = GetStrNull(sl, "_name");
                    if (!string.IsNullOrEmpty(sn)) slotNames.Add(sn!);
                    if (string.Equals(sn, "mod_pistol_grip", StringComparison.OrdinalIgnoreCase)
                        && sl.TryGetProperty("_props", out var sp) && sp.ValueKind == JsonValueKind.Object
                        && sp.TryGetProperty("filters", out var flt) && flt.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var fObj in flt.EnumerateArray())
                        {
                            if (fObj.ValueKind == JsonValueKind.Object
                                && fObj.TryGetProperty("Filter", out var arr) && arr.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var fid in arr.EnumerateArray())
                                    if (fid.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(fid.GetString()))
                                        pgFilters.Add(fid.GetString()!);
                            }
                        }
                    }
                }
                rec.SlotNames = slotNames;
                if (pgFilters.Count > 0) rec.PistolGripSlotFilters = pgFilters;
            }
        }

        return rec;
    }

    private static string? GetStrNull(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static double? GetNumNull(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

    private static bool? GetBoolNull(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
            ? v.GetBoolean()
            : null;
}
