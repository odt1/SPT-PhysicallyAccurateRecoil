using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Continuous 3D support-hand grip geometry metrics derived from EFT's native GripPose FBBIK transform
/// (or smooth fallback prior before a foregrip's 3D prefab has been loaded).
/// </summary>
public readonly struct ForegripPoseMetrics
{
    /// <summary>
    /// Continuous Vertical (-1.0) to Hybrid/Stubby (0.0) to Angled Cradle (+1.0) wrist orientation bias.
    /// </summary>
    public readonly double AngledBias;

    /// <summary>
    /// Continuous 45-degree sideways canted mount factor [0..1] (e.g. Zenit RK-1 on B-25U).
    /// Cuts shoulder lateral drift and barrel roll torque via natural supinated wrist bone alignment.
    /// </summary>
    public readonly double Cant45Score;

    /// <summary>
    /// Continuous enclosed/rear-swept thumbhole grip wrap factor [0..1] (e.g. Hera Arms CQR).
    /// Adds balanced pull-in stability and roll control from the enclosed rear grip brace.
    /// </summary>
    public readonly double EnclosedScore;

    /// <summary>
    /// True when measured directly from EFT's 3D GripPose bone; false when using JSON/stat prior fallback.
    /// </summary>
    public readonly bool IsMeasured3D;

    public static readonly ForegripPoseMetrics None = new(0.0, 0.0, 0.0, false);

    public ForegripPoseMetrics(double angledBias, double cant45Score, double enclosedScore, bool isMeasured3D)
    {
        AngledBias = SafeMath.Clamp(angledBias, -1.0, 1.0);
        Cant45Score = SafeMath.Clamp(cant45Score, 0.0, 1.0);
        EnclosedScore = SafeMath.Clamp(enclosedScore, 0.0, 1.0);
        IsMeasured3D = isMeasured3D;
    }

    public ForegripStyle ToDisplayStyle()
    {
        if (Cant45Score >= 0.45)
            return ForegripStyle.Canted45;
        if (EnclosedScore >= 0.45)
            return ForegripStyle.Enclosed;
        if (AngledBias >= 0.35)
            return ForegripStyle.Angled;
        if (AngledBias >= -0.25)
            return ForegripStyle.Hybrid;
        return ForegripStyle.Vertical;
    }
}

/// <summary>
/// Decoupled, pure-.NET attachment &amp; part classification engine backed by externalized JSON rules
/// (<see cref="PartRuleRegistry"/>: embedded 00-base.json + drop-in overrides/*.json extensions).
/// Prefers real physical/topological sensors (3D GripPose, child slot filters, Loudness) and per-ID
/// JSON overrides over string heuristics.
/// </summary>
public static class PartClassificationRules
{
    /// <summary>
    /// Computes continuous foregrip pose metrics directly from an EFT Left-hand Common GripPose transform
    /// expressed in rigid weapon space (Right = +X, Up = +Y, Forward toward muzzle = +Z):
    ///   - <paramref name="latOffsetAbsM"/>: lateral palm distance from the foregrip rail mount (|dot(pRel, right)|)
    ///   - <paramref name="dropBelowRailM"/>: vertical drop of palm below the rail mount (-dot(pRel, up))
    ///   - <paramref name="uUp"/>: dot(palm.up, weaponUp) - palm cradle tilt (-0.08 upright vertical, -0.48 angled AFG, +0.70 canted B-25U)
    ///   - <paramref name="uFwd"/>: dot(palm.up, weaponFwd)
    ///   - <paramref name="fRight"/>: dot(palm.forward, weaponRight) - thumb inward angle (+0.74 on 45-deg B-25U vs -0.15..-0.52 normal)
    ///   - <paramref name="fFwd"/>: dot(palm.forward, weaponFwd) - thumbhole rear sweep (-0.46 on Hera CQR vs -0.25 vertical vs +0.03 angled)
    /// </summary>
    public static ForegripPoseMetrics EvaluateGripPoseFromWeaponSpace(
        double latOffsetAbsM,
        double dropBelowRailM,
        double uUp,
        double uFwd,
        double fRight,
        double fFwd,
        bool hasAlternativePose)
    {
        // 1. 45-deg Canted Sideways Offset (e.g. Zenit RK-1 on B-25U: uUp=+0.70, fRight=+0.74, lat=9.0cm)
        double cantRot = 0.5 * SafeMath.Clamp((uUp - 0.25) / 0.45, 0.0, 1.0)
                       + 0.5 * SafeMath.Clamp((fRight - 0.25) / 0.45, 0.0, 1.0);
        double cantLat = SafeMath.Clamp((latOffsetAbsM - 0.068) / 0.025, 0.0, 1.0);
        double cant45 = SafeMath.Clamp(Math.Max(cantRot, cantRot * 0.60 + cantLat * 0.40), 0.0, 1.0);

        // 2. Enclosed Rear-Swept Thumbhole Brace (e.g. Hera Arms CQR: fFwd=-0.46, drop=10.9cm, uUp=+0.14)
        //    Smooth C^1 Hermite transitions eliminate step cliffs at enclPitch=0.25 and enclosed=0.35.
        double enclPitch = SafeMath.Clamp((-fFwd - 0.34) / 0.14, 0.0, 1.0);
        double enclDrop = SafeMath.Clamp((dropBelowRailM - 0.094) / 0.018, 0.0, 1.0);
        double enclGate = SupportArmBiomechanics.SmoothStep01((enclPitch - 0.15) / 0.25);
        double enclosed = SafeMath.Clamp(enclGate * (0.65 * enclPitch + 0.35 * enclDrop) * (1.0 - cant45), 0.0, 1.0);

        // 3. Continuous Vertical (-1.0) <-> Hybrid/Stubby (0.0) <-> Angled Cradle (+1.0)
        double palmAngle01 = SafeMath.Clamp((-uUp - 0.08) / 0.40, 0.0, 1.0);
        double fingerLevel01 = SafeMath.Clamp((fFwd + 0.26) / 0.30, 0.0, 1.0);
        double shallowDrop01 = SafeMath.Clamp((0.088 - dropBelowRailM) / 0.045, 0.0, 1.0);
        double angledRaw = 0.52 * palmAngle01 + 0.30 * fingerLevel01 + 0.18 * shallowDrop01;
        if (!hasAlternativePose)
            angledRaw = Math.Min(1.0, angledRaw + 0.12);

        double angledBias = (2.0 * SafeMath.Clamp(angledRaw, 0.0, 1.0) - 1.0) * (1.0 - cant45);
        double enclBlend = SupportArmBiomechanics.SmoothStep01((enclosed - 0.20) / 0.30);
        angledBias = (-0.55 * enclosed + angledBias * (1.0 - enclosed)) * enclBlend + angledBias * (1.0 - enclBlend);

        return new ForegripPoseMetrics(angledBias, cant45, enclosed, isMeasured3D: true);
    }

    /// <summary>
    /// Smooth fallback foregrip pose prior used only before a foregrip's 3D GripPose prefab is loaded
    /// (or when a per-TemplateId JSON override specifies explicit pose values).
    /// </summary>
    public static ForegripPoseMetrics EvaluateForegripPrior(string? templateId, string searchText, double ergonomics = 0.0, double recoilPct = 0.0)
    {
        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr)
            && (ovr.ForegripAngledBias.HasValue || ovr.ForegripCant45.HasValue || ovr.ForegripEnclosed.HasValue))
        {
            return new ForegripPoseMetrics(
                ovr.ForegripAngledBias ?? 0.0,
                ovr.ForegripCant45 ?? 0.0,
                ovr.ForegripEnclosed ?? 0.0,
                isMeasured3D: false);
        }

        if (string.IsNullOrEmpty(searchText))
            return new ForegripPoseMetrics(-0.75, 0.0, 0.0, isMeasured3D: false);

        string s = searchText.ToLowerInvariant();
        if (IsCarryHandleNotForegrip(s))
            return ForegripPoseMetrics.None;

        PartRuleSet rules = PartRuleRegistry.Current;
        if (ContainsAny(s, rules.Canted45Foregrips))
            return new ForegripPoseMetrics(0.0, 1.0, 0.0, isMeasured3D: false);
        if (ContainsAny(s, rules.EnclosedForegrips))
            return new ForegripPoseMetrics(-0.55, 0.0, 0.85, isMeasured3D: false);
        if (ContainsAny(s, rules.AngledForegrips))
            return new ForegripPoseMetrics(0.85, 0.0, 0.0, isMeasured3D: false);
        if (ContainsAny(s, rules.StubbyHybridForegrips))
            return new ForegripPoseMetrics(0.25, 0.0, 0.0, isMeasured3D: false);

        // Smooth stat-based prior for completely unknown modded grips before 3D prefab loads:
        // heavy low-ergo grips lean upright vertical (-0.80); ultralight high-ergo grips lean hybrid (+0.20).
        double ergoHint = SafeMath.Clamp((ergonomics - 4.0) / 10.0, 0.0, 1.0);
        double recHint = SafeMath.Clamp((-recoilPct - 1.5) / 3.0, 0.0, 1.0);
        double bias = SafeMath.Clamp(-0.75 + 0.75 * ergoHint - 0.35 * recHint, -0.90, 0.40);
        return new ForegripPoseMetrics(bias, 0.0, 0.0, isMeasured3D: false);
    }

    public static bool IsIgnoredByOverride(string? templateId)
    {
        return PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr)
            && ovr.IgnoreMod == true;
    }

    /// <summary>
    /// Detects modded barrels erroneously parented as Silencer (e.g. WTT-Armory Colt RO991 13.8" barrel,
    /// which also has Loudness == 0 and empty muzzleModType). Per-ID JSON muzzleType overrides always win first.
    /// </summary>
    public static bool IsSilencerParentedBarrel(string searchText, double loudness = 0.0, string? muzzleModTypeName = null, string? templateId = null)
    {
        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr) && ovr.MuzzleType.HasValue)
            return false;
        if (loudness <= -5.0)
            return false;
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (!s.Contains("barrel") && !s.Contains("ствол"))
            return false;
        return !s.Contains("silenc") && !s.Contains("suppress") && !s.Contains("integr")
            && !ContainsToken(s, "sd") && !s.Contains("глушит");
    }

    /// <summary>
    /// Detects muzzle brakes/comps whose template erroneously carries muzzleModType == silencer
    /// using physical Loudness first (true silencers attenuate sound: Loudness &lt;= -5),
    /// with keyword guard fallback.
    /// </summary>
    public static bool IsFalseSilencerMuzzleBrake(bool isSilencerClass, bool isSilencerModType, string searchText, double loudness = 0.0)
    {
        if (isSilencerClass || !isSilencerModType)
            return false;
        // True suppressors always attenuate muzzle report (Loudness <= -5); non-Silencer class items with Loudness > -5 are brakes!
        if (loudness > -5.0)
        {
            if (string.IsNullOrEmpty(searchText))
                return true;
            string s = searchText.ToLowerInvariant();
            if (!s.Contains("silenc") && !s.Contains("suppress") && !s.Contains("pbs") && !s.Contains("глушит"))
                return true;
        }
        return false;
    }

    public static bool IsThreadProtectorOrAdapter(string searchText, double recoilPct, bool isBrakeOrComp, bool hasChildMuzzleSlot = false)
    {
        string s = (searchText ?? string.Empty).ToLowerInvariant();

        if (ContainsAny(s, PartRuleRegistry.Current.ThreadProtectorsAndAdapters))
        {
            if (IsBlastDiffuserShroud(s))
                return false;
            return true;
        }

        // Pure slot-topology sensor: a non-brake/non-comp muzzle mount with a child muzzle slot and minimal recoil
        // is an adapter mount (unless it is a known flash hider or blast diffuser).
        if (hasChildMuzzleSlot && !isBrakeOrComp && Math.Abs(recoilPct) <= 2.0
            && !IsBlastDiffuserShroud(s) && !IsExplicitFlashHider(s))
        {
            return true;
        }

        if (isBrakeOrComp)
            return Math.Abs(recoilPct) < 0.05;

        return Math.Abs(recoilPct) <= 0.5 && !s.Contains("jailbrake") && !s.Contains("jail_break");
    }

    public static bool IsFlowThroughSuppressor(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        return ContainsAny(searchText.ToLowerInvariant(), PartRuleRegistry.Current.FlowThroughSuppressors);
    }

    public static bool IsBlastDiffuserShroud(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("adapter") || s.Contains("adaper"))
            return false;
        PartRuleSet rules = PartRuleRegistry.Current;
        if (ContainsAny(s, rules.BlastDiffusers))
            return true;
        for (int i = 0; i < rules.BlastDiffuserExactTokens.Length; i++)
        {
            if (ContainsToken(s, rules.BlastDiffuserExactTokens[i]))
                return true;
        }
        return false;
    }

    public static MuzzleType ClassifyNonSilencerMuzzle(string muzzleModTypeName, double recoilPct, string searchText, string? templateId = null)
    {
        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr) && ovr.MuzzleType.HasValue)
            return ovr.MuzzleType.Value;

        string s = (searchText ?? string.Empty).ToLowerInvariant();
        PartRuleSet rules = PartRuleRegistry.Current;

        if (IsBlastDiffuserShroud(s))
            return MuzzleType.BlastDiffuser;

        if (ContainsAny(s, rules.ExplicitCompensators))
            return MuzzleType.Compensator;

        bool isExplicitBrake = ContainsAny(s, rules.ExplicitBrakes);
        if (!isExplicitBrake && IsExplicitFlashHider(s))
            return MuzzleType.FlashHider;

        if (isExplicitBrake)
            return MuzzleType.MuzzleBrake;

        if ((s.Contains("muzzle brake") && !s.Contains("muzzle brake-compensator"))
            || (s.Contains("дульный тормоз") && !s.Contains("тормоз-компенсатор")))
        {
            return MuzzleType.MuzzleBrake;
        }

        if (string.Equals(muzzleModTypeName, "brake", StringComparison.OrdinalIgnoreCase))
            return MuzzleType.MuzzleBrake;
        if (string.Equals(muzzleModTypeName, "conpensator", StringComparison.OrdinalIgnoreCase))
            return MuzzleType.Compensator;

        return recoilPct <= -7.5 ? MuzzleType.Compensator : MuzzleType.FlashHider;
    }

    private static bool IsExplicitFlashHider(string s)
    {
        PartRuleSet rules = PartRuleRegistry.Current;
        if (ContainsAny(s, rules.FlashHiders))
            return true;
        for (int i = 0; i < rules.FlashHiderExactTokens.Length; i++)
        {
            if (ContainsToken(s, rules.FlashHiderExactTokens[i]))
                return true;
        }
        return false;
    }

    public static bool IsPortedCompensatedBarrel(bool isIntegralSilencer, bool hasChildMuzzleSlot, double recoilPct, string searchText)
    {
        if (isIntegralSilencer || hasChildMuzzleSlot || recoilPct > -0.5)
            return false;
        string s = (searchText ?? string.Empty).ToLowerInvariant();
        return s.Contains("compensat") || ContainsToken(s, "comp")
            || s.Contains("ported") || ContainsToken(s, "port")
            || s.Contains("glock_18c");
    }

    public static bool TryParseBarrelLengthInches(string searchText, out double barrelLengthIn)
    {
        barrelLengthIn = 0.0;
        if (string.IsNullOrEmpty(searchText))
            return false;

        string s = searchText.ToLowerInvariant();

        // Bounds-check inside TryParseUnitNumber so out-of-range caliber prefixes (e.g. "9mm" before "225mm")
        // are skipped cleanly instead of aborting the scan. Lower bound 45.7 mm / 1.8" supports 2.0" Rhino 200DS.
        if (TryParseUnitNumber(s, isMillimeters: true, minValue: 45.7, maxValue: 1050.0, out double mmVal))
        {
            double inches = mmVal / 25.4;
            if (inches >= 1.8 && inches <= 36.0)
            {
                barrelLengthIn = inches;
                return true;
            }
        }

        if (TryParseUnitNumber(s, isMillimeters: false, minValue: 1.8, maxValue: 36.0, out double inVal))
        {
            barrelLengthIn = inVal;
            return true;
        }

        return false;
    }

    private static bool TryParseUnitNumber(string s, bool isMillimeters, double minValue, double maxValue, out double value)
    {
        value = 0.0;
        int n = s.Length;
        int i = 0;
        while (i < n)
        {
            if (!char.IsDigit(s[i]))
            {
                i++;
                continue;
            }

            if (i > 0)
            {
                char prev = s[i - 1];
                if (char.IsLetterOrDigit(prev) || prev == 'x' || prev == '×' || prev == '.')
                {
                    while (i < n && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                    continue;
                }
            }

            int start = i;
            bool seenDot = false;
            while (i < n && (char.IsDigit(s[i]) || (!seenDot && s[i] == '.' && i + 1 < n && char.IsDigit(s[i + 1]))))
            {
                if (s[i] == '.') seenDot = true;
                i++;
            }
            int end = i;

            int u = end;
            bool hadSep = false;
            if (u < n && (s[u] == ' ' || s[u] == '-' || s[u] == '_'))
            {
                hadSep = true;
                u++;
            }

            bool unitMatched = false;
            if (isMillimeters)
            {
                if (u + 2 <= n && ((s[u] == 'm' && s[u + 1] == 'm') || (s[u] == 'м' && s[u + 1] == 'м')))
                {
                    int after = u + 2;
                    if (after >= n || !char.IsLetterOrDigit(s[after]))
                        unitMatched = true;
                }
            }
            else
            {
                if (!hadSep && u < n && s[u] == '"')
                {
                    unitMatched = true;
                }
                else if (u + 4 <= n && s[u] == 'i' && s[u + 1] == 'n' && s[u + 2] == 'c' && s[u + 3] == 'h')
                {
                    int after = u + 4;
                    if (after + 2 <= n && s[after] == 'e' && s[after + 1] == 's')
                        after += 2;
                    if (after >= n || !char.IsLetterOrDigit(s[after]))
                        unitMatched = true;
                }
            }

            if (unitMatched
                && double.TryParse(s.Substring(start, end - start), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed)
                && SafeMath.IsFinite(parsed)
                && parsed >= minValue
                && parsed <= maxValue)
            {
                value = parsed;
                return true;
            }
        }
        return false;
    }

    public static bool IsNonButtstockAccessoryOrGrip(string searchText, string? templateId = null)
    {
        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr) && ovr.IsRealButtstock.HasValue)
            return !ovr.IsRealButtstock.Value;

        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        PartRuleSet rules = PartRuleRegistry.Current;

        if (ContainsAny(s, rules.NonButtstockAccessories))
            return true;

        if (s.Contains("pistol grip") || s.Contains("pistol_grip") || s.Contains("pistolgrip")
            || s.Contains("mr133_pistol") || s.Contains("_pistol_"))
        {
            if (ContainsAny(s, rules.CombinedPistolGripButtstocks))
                return false;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Detects combined pistol-grip + buttstock / grip-stock assemblies (Hera CQR, CQR47, Benelli M3 Urbino,
    /// thumbhole stocks, pistol-grip stocks) across all 17 EFT locales using raw template tokens alongside names.
    /// </summary>
    public static bool IsCombinedPistolGripStock(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("end_cap") || s.Contains("end cap") || s.Contains("sling_adapter") || s.Contains("sling adapter") || s.Contains("brace"))
            return false;
        return s.Contains("cqr")
            || s.Contains("urbino")
            || s.Contains("thumbhole")
            || s.Contains("pistol grip")
            || s.Contains("pistol_grip")
            || s.Contains("pistolgrip")
            || s.Contains("_pistol_")
            || s.Contains("raptor_grip")
            || s.Contains("пистолетн");
    }

    /// <summary>
    /// Applies a monotonic OEM full-stock recoil floor (-18% equivalent) for fixed/mandatory rigid buttstocks
    /// whose BSG template stores 0%..-11% vanilla recoil (e.g. M60E4/M60E6, AA-12, SCAR folding stock -4%,
    /// TRG M10 chassis -4%, P90/PS90 -6%, SKS wood -11%) so every solid full stock couples at least like a
    /// standard full buttstock (~87.5%) with zero discontinuous step cliff.
    /// </summary>
    public static double ApplyOemFullStockRecoilFloor(double stockRecoilPct, StockType stockType)
    {
        if ((stockType == StockType.Inline || stockType == StockType.DropComb)
            && SafeMath.IsFinite(stockRecoilPct)
            && stockRecoilPct > -18.0)
        {
            return -18.0;
        }
        return stockRecoilPct;
    }

    /// <summary>
    /// Fallback check used ONLY when slot-filter topology is unavailable (e.g. unit tests without template graph).
    /// When EFT slot filters ARE available, <see cref="EftWeaponSynthesizer"/> resolves adapter/tube/chassis
    /// requirements directly from child `mod_stock*` filter targets with 100% precision and zero string matching!
    /// </summary>
    public static bool RequiresPopulatedChildButtstockSlot(string searchText, double recoilPct)
    {
        string s = (searchText ?? string.Empty).ToLowerInvariant();
        if (s.Contains("p90") || s.Contains("ps90"))
            return false;

        if (ContainsAny(s, PartRuleRegistry.Current.StockAdaptersRequiringButtstockFallback))
            return true;

        return recoilPct > -10.0;
    }

    public static bool IsPistolGripThumbholeStock(bool hasShoulderContact, string searchText, bool hasEmptyChildStockSlot, double recoilPct = 0.0)
    {
        if (hasEmptyChildStockSlot || string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("adapter") || s.Contains("tube"))
            return false;
        bool namedStock = s.Contains("stock") || s.Contains("приклад");
        if (!namedStock)
            return false;
        // Standard BSG thumbhole grips carry HasShoulderContact=true; third-party mod stocks cloned from
        // plain PistolGrip bases (e.g. WTT-Armory SVD wooden/polymer stocks) omit HasShoulderContact
        // while still carrying full buttstock recoil reduction (<= -12%).
        return hasShoulderContact || recoilPct <= -12.0;
    }

    public static void ClassifyStockStyle(string searchText, out bool isInlineOrPrecision, out bool isWireOrFolding, string? templateId = null)
    {
        isInlineOrPrecision = false;
        isWireOrFolding = false;

        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr) && ovr.StockStyle.HasValue)
        {
            isInlineOrPrecision = ovr.StockStyle.Value == StockType.Inline;
            isWireOrFolding = ovr.StockStyle.Value == StockType.WireOrFolding;
            return;
        }

        if (string.IsNullOrEmpty(searchText))
            return;

        string s = searchText.ToLowerInvariant();
        PartRuleSet rules = PartRuleRegistry.Current;

        if (ContainsAny(s, rules.PistolBraces))
        {
            isWireOrFolding = true;
            return;
        }

        if (ContainsAny(s, rules.InlineOrPrecisionStocks))
            isInlineOrPrecision = true;

        if (!ContainsAny(s, rules.RigidPrecisionFoldingStocks) && ContainsAny(s, rules.WireOrFoldingStocks))
            isWireOrFolding = true;
    }

    public static StockType ResolveEffectiveStockType(
        StockType archetypeDefault,
        bool isPistol,
        double stockWeightKg,
        bool realButtIsInline,
        bool realButtIsWire,
        bool realButtIsStandard,
        bool hasInlineAdapterOrTube)
    {
        if (isPistol)
            return stockWeightKg >= 0.70 ? StockType.Inline : StockType.WireOrFolding;

        if (realButtIsWire)
            return StockType.WireOrFolding;

        if (realButtIsInline || hasInlineAdapterOrTube)
            return StockType.Inline;

        if (realButtIsStandard && (archetypeDefault == StockType.WireOrFolding || archetypeDefault == StockType.FoldedOrNone))
            return StockType.DropComb;

        return archetypeDefault == StockType.FoldedOrNone ? StockType.Inline : archetypeDefault;
    }

    public static bool IsCarryHandleNotForegrip(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        return ContainsAny(searchText.ToLowerInvariant(), PartRuleRegistry.Current.CarryHandles);
    }

    public static ForegripStyle ClassifyForegripStyle(string searchText, string? templateId = null)
    {
        if (string.IsNullOrEmpty(searchText) && string.IsNullOrEmpty(templateId))
            return ForegripStyle.Vertical;
        if (!string.IsNullOrEmpty(searchText) && IsCarryHandleNotForegrip(searchText))
            return ForegripStyle.None;
        return EvaluateForegripPrior(templateId, searchText).ToDisplayStyle();
    }

    public static bool IsRubberButtpad(string searchText, string? templateId = null)
    {
        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr) && ovr.IsButtpad.HasValue)
            return ovr.IsButtpad.Value;
        if (string.IsNullOrEmpty(searchText))
            return false;
        return ContainsAny(searchText.ToLowerInvariant(), PartRuleRegistry.Current.RubberButtpads);
    }

    public static bool IsCheekRestOrPouch(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        return s.Contains("_cheek") || s.Contains("cheek rest") || s.Contains("cheek_rest")
            || s.Contains("cheek pad") || s.Contains("cheek_pad") || s.Contains("_cheeck")
            || s.Contains("ammo holder") || s.Contains("pouch");
    }

    public static BufferTubeTier ClassifyBufferTubeTier(string searchText, double recoilPct, string? templateId = null)
    {
        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr) && ovr.BufferTubeTier.HasValue)
            return ovr.BufferTubeTier.Value;

        if (string.IsNullOrEmpty(searchText))
            return BufferTubeTier.None;
        string s = searchText.ToLowerInvariant();
        PartRuleSet rules = PartRuleRegistry.Current;

        if ((s.Contains("adapter") || s.Contains("adaper") || s.Contains("knuckle") || s.Contains("hinge"))
            && !s.Contains("low_profile_tube") && !s.Contains("m4_akms_p"))
            return BufferTubeTier.None;

        if (!ContainsAny(s, rules.StandardBufferTubes))
            return BufferTubeTier.None;

        if (ContainsAny(s, rules.HydraulicBufferTubes))
            return BufferTubeTier.Hydraulic;

        if (ContainsAny(s, rules.EnhancedBufferTubes) || recoilPct <= -1.5)
            return BufferTubeTier.Enhanced;

        return BufferTubeTier.Standard;
    }

    public static bool IsGenuineAdjustableGasBlock(double weightKg, bool hasHandguardComboSlots, string searchText, string? templateId = null)
    {
        if (PartRuleRegistry.Current.TryGetPartOverride(templateId, out PartOverrideEntry ovr) && ovr.GasBlockAdjustable.HasValue)
            return ovr.GasBlockAdjustable.Value;

        if (hasHandguardComboSlots || weightKg >= 0.28 || string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        PartRuleSet rules = PartRuleRegistry.Current;

        if (ContainsAny(s, rules.AdjustableGasBlockExclusions))
        {
            if (!s.Contains("adj") && !s.Contains("jp") && !s.Contains("superlative") && !s.Contains("slr"))
                return false;
        }
        return ContainsAny(s, rules.AdjustableGasBlocks);
    }

    private static bool ContainsAny(string haystackLower, string[] tokens)
    {
        for (int i = 0; i < tokens.Length; i++)
        {
            string tok = tokens[i];
            if (string.IsNullOrEmpty(tok))
                continue;
            // Enforce token boundaries on short raw tokens ("oss", "rbs", "m4", "m82", "acr", "_lock", etc.)
            // so substring coincidences (e.g. "mossberg", "crosshair", "macro", "_locking") cannot collide.
            if (tok.Length <= 3 || string.Equals(tok, "_lock", StringComparison.Ordinal))
            {
                if (ContainsToken(haystackLower, tok))
                    return true;
            }
            else if (haystackLower.Contains(tok))
            {
                return true;
            }
        }
        return false;
    }

    public static bool ContainsToken(string text, string token)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(token))
            return false;
        bool checkLeft = char.IsLetterOrDigit(token[0]);
        bool checkRight = char.IsLetterOrDigit(token[token.Length - 1]);
        int start = 0;
        while (start < text.Length)
        {
            int idx = text.IndexOf(token, start, StringComparison.Ordinal);
            if (idx < 0) return false;
            bool leftOk = !checkLeft || idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
            int after = idx + token.Length;
            bool rightOk = !checkRight || after >= text.Length || !char.IsLetterOrDigit(text[after]);
            if (leftOk && rightOk) return true;
            start = idx + 1;
        }
        return false;
    }

    public static bool ContainsPrefixToken(string text, string prefix)
    {
        int start = 0;
        while (start < text.Length)
        {
            int idx = text.IndexOf(prefix, start, StringComparison.Ordinal);
            if (idx < 0) return false;
            if (idx == 0 || !char.IsLetterOrDigit(text[idx - 1]))
                return true;
            start = idx + 1;
        }
        return false;
    }
}
