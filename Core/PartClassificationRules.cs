using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Decoupled, pure-.NET attachment & part classification rules (zero Unity/EFT dependencies).
/// Transfers verbatim to SPT 5 and can be audited offline against any `items.json` via `Tests --audit-db`.
/// </summary>
public static class PartClassificationRules
{
    // Genuine real-world flow-through / low-backpressure suppressors ONLY.
    // Deliberately excludes conventional baffled cans that previously false-positived (SRD, Rotex, 9A-91, PGM, Ronin, Windtalker).
    private static readonly string[] FlowThroughTokens =
    {
        "slx68", "slx556", "slx-68", "slx-556",
        "hux", "huxwrx", "oss", "hx-qd", "hx_qd",
        "flow 556", "flow 762", "flow_556", "flow_762", "flow-through", "flowthrough",
        "print-x", "print_x", "rbs", "ventum", "velos"
    };

    // Forward blast-forwarding shrouds / linear diffusers mounted over or alongside a muzzle brake
    // (e.g. Lantac BMD, Ferfrans CRD, SureFire Warden). Redirects side-baffle gas forward, trading
    // most of the inner brake's recoil reduction for reduced side concussion.
    private static readonly string[] BlastDiffuserKeywords =
    {
        "blast mitigation", "blast_mitigation",
        "blast regulator", "blast_regulator",
        "blast diffuser", "blast_diffuser",
        "blast shield", "blast_shield",
        "blast jacket", "blast_jacket",
        "blast diverter", "blast_diverter",
        "concussion reduction", "concussion_reduction",
        "ferfrans_crd", "ferfrans crd",
        "surefire warden", "surefire_warden", "warden",
        "linear comp", "linear_comp",
        "whistle pig", "whistle_pig"
    };

    // Real multi-chamber muzzle brakes that BSG or mod authors tagged as `conpensator` or `muzzleCombo`.
    private static readonly string[] ExplicitBrakeKeywords =
    {
        "gk-02", "gk_02", "gk02",
        "jp tactical", "jptactical", "jp_tactical",
        "jailbrake", "muzzle brake", "muzzle_brake",
        "monster claw", "monster_claw",
        "m4-72", "m4_72", "witt machine", "witt_machine",
        "rrd-4c", "rrd_4c", "lan-tac", "lantac",
        "allen engineering spr", "three port", "weighted muzzle brake",
        "dtk", "дтк"
    };

    // Pure flash hiders that EFT tags as `brake`/`conpensator`/`muzzleCombo` because EMuzzleType lacks `flashHider`.
    private static readonly string[] FlashHiderSubstrings =
    {
        "flash hider", "flashhider", "flash_hider", "birdcage",
        "3-prong", "3_prong", "4-prong", "4_prong",
        "sf3p", "sf4p", "clutch-lok", "clutch_lok",
        "phantom", "vortex flash", "smith enterprise",
        "asr flash", "blitz 556", "пламегас"
    };

    private static readonly string[] FlashHiderExactTokens =
    {
        "a2", "3p", "4p", "51t", "kx3", "fh"
    };

    // Brake/comp indicators that override flash-hider words on hybrid brake-flash-hiders (e.g. Warcomp).
    private static readonly string[] BrakeOrCompOverrideSubstrings =
    {
        "brake", "comp", "warcomp", "dtk", "дтк"
    };

    // Genuinely adjustable or multi-position gas blocks (prevents crediting fixed low-pro blocks like CMMG/BA/MK12/KAC/AK-12).
    private static readonly string[] AdjustableGasBlockKeywords =
    {
        "adj", "adjustable", "jpgs", "jp gs", "jp_gs", "jp enterprises", "gas system-5", "gas system-6",
        "gs-5", "gs-6", "gs5", "gs6",
        "mcx", "spear", "svds", "svd_s", "свдс", "hk417", "417", "g28", "scar", "sa58", "sa-58", "fal",
        "superlative", "riflespeed", "switchblock", "regulator", "регулят"
    };

    // Buffer tubes, AR adapters, and rigid inline/precision stocks.
    private static readonly string[] InlineOrPrecisionStockKeywords =
    {
        "tube", "ar15", "ar-15", "m4", "buffer",
        "pt-1", "pt_1", "pt-3", "pt_3", "zhukov", "akts", "lpt", "me4",
        "ab arms", "ab_arms", "lynx arms", "lynx_arms",
        "pro 700", "pro_700", "t-5000", "t5000", "axmc", "trg", "dvl", "m200",
        "prs", "archangel", "s.a.s.s", "sass", "m14alcs",
        "ak_evo", "ak-evo", "ak evo", "uas_ak", "uas-ak", "cqr47", "opfor", "aa47"
    };

    // Thin wire / skeleton / folding strut stocks (only applies when not a rigid precision chassis!).
    private static readonly string[] WireOrFoldingStockKeywords =
    {
        "wire", "triangle", "akms", "aks74", "aks-74", "skeleton",
        "vityaz", "pp-19", "pp_19", "sig tfs", "tfs", "9a-91", "9a91",
        "sr-2m", "sr2m", "sr-2p", "as val", "as_val", "ks-23m wire", "folding"
    };

    // Precision folding chassis tokens that must NOT be penalized as flimsy wire stocks even when name contains "folding".
    private static readonly string[] RigidPrecisionFoldingKeywords =
    {
        "pro 700", "pro_700", "t-5000", "t5000", "axmc", "trg", "dvl", "m200",
        "scar", "spear", "mcx", "acr", "masada", "grot", "carmel", "zhukov", "pt-1", "pt_1", "pt-3", "pt_3", "uas"
    };

    /// <summary>
    /// Detects modded barrels erroneously parented as Silencer (e.g. WTT-Armory Colt RO991 13.8" barrel).
    /// </summary>
    public static bool IsSilencerParentedBarrel(string searchText)
    {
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
    /// (e.g. WTT-ContentBackport AS VAL NB MOD.4 JailBrake / muzzle brake, vanilla unused GK-01).
    /// </summary>
    public static bool IsFalseSilencerMuzzleBrake(bool isSilencerClass, bool isSilencerModType, string searchText)
    {
        if (isSilencerClass || !isSilencerModType || string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("silenc") || s.Contains("suppress") || s.Contains("pbs") || s.Contains("глушит"))
            return false;
        return s.Contains("brake") || s.Contains("comp") || s.Contains("jailbrake") || s.Contains("gk-01") || s.Contains("dtk") || s.Contains("дтк");
    }

    /// <summary>
    /// Returns true if a non-silencer muzzle device is purely a bare thread protector, collar, or adapter.
    /// Keeps active brakes nerfed to -0.5% by ItemPropertyBackport (e.g. SAI JailBrake) alive!
    /// </summary>
    public static bool IsThreadProtectorOrAdapter(string searchText, double recoilPct, bool isBrakeOrComp)
    {
        string s = (searchText ?? string.Empty).ToLowerInvariant();
        if (s.Contains("thread protector") || s.Contains("thread_protector")
            || s.Contains("thread adapter") || s.Contains("thread_adapter")
            || s.Contains("suppressor adapter") || s.Contains("silencer adapter")
            || s.Contains("muzzle cap") || s.Contains("thread cap"))
        {
            return true;
        }

        if (isBrakeOrComp)
            return Math.Abs(recoilPct) < 0.05;

        return Math.Abs(recoilPct) <= 0.5 && !s.Contains("jailbrake");
    }

    public static bool IsFlowThroughSuppressor(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        for (int i = 0; i < FlowThroughTokens.Length; i++)
        {
            if (s.Contains(FlowThroughTokens[i]))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Detects forward blast-forwarding shrouds / linear diffusers (Lantac BMD, Ferfrans CRD,
    /// SureFire Warden, linear compensators) while excluding bare mounting adapters (e.g. BMD A3).
    /// </summary>
    public static bool IsBlastDiffuserShroud(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("adapter"))
            return false;
        for (int i = 0; i < BlastDiffuserKeywords.Length; i++)
        {
            if (s.Contains(BlastDiffuserKeywords[i]))
                return true;
        }
        return ContainsToken(s, "bmd") || ContainsToken(s, "crd");
    }

    /// <summary>
    /// Classifies any non-silencer active muzzle device into BlastDiffuser, MuzzleBrake, Compensator, or FlashHider.
    /// </summary>
    public static MuzzleType ClassifyNonSilencerMuzzle(string muzzleModTypeName, double recoilPct, string searchText)
    {
        string s = (searchText ?? string.Empty).ToLowerInvariant();

        // 0. Forward blast-forwarding shrouds / linear diffusers (checked before brake brand keywords like "lantac"!)
        if (IsBlastDiffuserShroud(s))
            return MuzzleType.BlastDiffuser;

        // 1. Explicit multi-chamber muzzle brake overrides (e.g. GK-02, JP Tactical, SAI JailBrake, MK23 brakes)
        for (int i = 0; i < ExplicitBrakeKeywords.Length; i++)
        {
            if (s.Contains(ExplicitBrakeKeywords[i]))
                return MuzzleType.MuzzleBrake;
        }

        // 2. Pure flash hider detection (EFT EMuzzleType has no flashHider enum!)
        bool hasBrakeOrCompWord = false;
        for (int i = 0; i < BrakeOrCompOverrideSubstrings.Length; i++)
        {
            if (s.Contains(BrakeOrCompOverrideSubstrings[i]))
            {
                hasBrakeOrCompWord = true;
                break;
            }
        }

        if (!hasBrakeOrCompWord)
        {
            for (int i = 0; i < FlashHiderSubstrings.Length; i++)
            {
                if (s.Contains(FlashHiderSubstrings[i]))
                    return MuzzleType.FlashHider;
            }
            for (int i = 0; i < FlashHiderExactTokens.Length; i++)
            {
                if (ContainsToken(s, FlashHiderExactTokens[i]))
                    return MuzzleType.FlashHider;
            }
        }

        // 3. Fall back to EFT's EMuzzleType
        if (string.Equals(muzzleModTypeName, "brake", StringComparison.OrdinalIgnoreCase))
            return MuzzleType.MuzzleBrake;
        if (string.Equals(muzzleModTypeName, "conpensator", StringComparison.OrdinalIgnoreCase))
            return MuzzleType.Compensator;

        return recoilPct <= -7.5 ? MuzzleType.Compensator : MuzzleType.FlashHider;
    }

    public static bool IsPortedCompensatedBarrel(bool isIntegralSilencer, bool hasChildSlots, double recoilPct, string searchText)
    {
        if (isIntegralSilencer || hasChildSlots || recoilPct > -0.5)
            return false;
        string s = (searchText ?? string.Empty).ToLowerInvariant();
        return s.Contains("comp") || s.Contains("port");
    }

    /// <summary>
    /// Extracts an explicit physical barrel length in inches from a barrel's canonical name / template ID
    /// (supports metric e.g. "508mm", "750мм" and imperial e.g. "14.5 inch", "23.5-inch", "10.3\"").
    /// Strictly rejects caliber dimensions (&lt; 65 mm or preceded by 'x'/'×') and bare model numbers.
    /// </summary>
    public static bool TryParseBarrelLengthInches(string searchText, out double barrelLengthIn)
    {
        barrelLengthIn = 0.0;
        if (string.IsNullOrEmpty(searchText))
            return false;

        string s = searchText.ToLowerInvariant();

        // 1. Millimeter specification (e.g. "508mm", "685мм", "114 mm") - valid firearm barrels sit in [65..1050] mm,
        //    which cleanly excludes all small-arms calibers (5.56mm, 7.62mm, 9mm, 12.7mm, 20mm, 40mm).
        if (TryParseUnitNumber(s, isMillimeters: true, out double mmVal) && mmVal >= 65.0 && mmVal <= 1050.0)
        {
            double inches = mmVal / 25.4;
            if (inches >= 2.5 && inches <= 36.0)
            {
                barrelLengthIn = inches;
                return true;
            }
        }

        // 2. Inch specification (e.g. "14.5 inch", "23.5-inch", "10.3\"")
        if (TryParseUnitNumber(s, isMillimeters: false, out double inVal) && inVal >= 2.5 && inVal <= 36.0)
        {
            barrelLengthIn = inVal;
            return true;
        }

        return false;
    }

    private static bool TryParseUnitNumber(string s, bool isMillimeters, out double value)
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

            // Must be preceded by a non-alphanumeric separator (and NEVER 'x'/'×' as in "23x75mm" or "12.7x108mm")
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

            // Optional single space / hyphen / underscore before unit (except '"' which must immediately follow the number)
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
                && SafeMath.IsFinite(parsed))
            {
                value = parsed;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Rejects non-buttstock items (pistol grips, receiver end caps, cheek rests, recoil pads, sling adapters,
    /// sawed-off stocks, ammo pouches) even if a mod author set HasShoulderContact = true.
    /// </summary>
    public static bool IsNonButtstockAccessoryOrGrip(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        return s.Contains("sling_adapter") || s.Contains("sling adapter")
            || s.Contains("sawn_off") || s.Contains("sawed-off") || s.Contains("sawed_off")
            || s.Contains("_cheek") || s.Contains("cheek rest") || s.Contains("cheek_rest")
            || s.Contains("butt_pad") || s.Contains("buttpad") || s.Contains("butt pad")
            || s.Contains("recoil pad") || s.Contains("recoil_pad")
            || s.Contains("pistol grip") || s.Contains("pistol_grip")
            || s.Contains("end cap") || s.Contains("end_cap") || s.Contains("endcap")
            || s.Contains("ammo holder") || s.Contains("pouch");
    }

    /// <summary>
    /// Returns true if a Stock item is a bare buffer tube, stock adapter, or stripped rifle chassis
    /// that REQUIRES its child `mod_stock*` slot to be populated before counting as a real buttstock.
    /// Immune to ItemPropertyBackport pushing stripped chassis recoil past -10% (M14 SASS/ALCS, SKS TAPCO, VPO-215),
    /// while preserving real buttstocks whose child `mod_stock` slot is only an optional rubber buttpad (AK-74, MOE, Mosin, P90)!
    /// </summary>
    public static bool RequiresPopulatedChildButtstockSlot(string searchText, double recoilPct)
    {
        string s = (searchText ?? string.Empty).ToLowerInvariant();
        if (s.Contains("p90") || s.Contains("ps90"))
            return false;

        if (s.Contains("chassis") || s.Contains("buffer tube") || s.Contains("buffer_tube")
            || s.Contains("stock adapter") || s.Contains("stock_adapter") || s.Contains("tube adapter")
            || s.Contains("aluminium body") || s.Contains("aluminum body")
            || s.Contains("knuckle") || s.Contains("hinge") || s.Contains("pt lock"))
        {
            return true;
        }

        // Catch remaining low-recoil adapters/tubes/partial folding hinges (e.g. bare SCAR cheekpiece -4%)
        return recoilPct > -10.0;
    }

    /// <summary>
    /// Recognizes thumbhole DMR/rifle stocks parented as PistolGrip (e.g. WTT-Armory Valmet M78, SVD stocks).
    /// </summary>
    public static bool IsPistolGripThumbholeStock(bool hasShoulderContact, string searchText, bool hasEmptyChildStockSlot)
    {
        if (!hasShoulderContact || hasEmptyChildStockSlot || string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("adapter") || s.Contains("tube"))
            return false;
        return s.Contains("stock") || s.Contains("приклад");
    }

    public static void ClassifyStockStyle(string searchText, out bool isInlineOrPrecision, out bool isWireOrFolding)
    {
        isInlineOrPrecision = false;
        isWireOrFolding = false;
        if (string.IsNullOrEmpty(searchText))
            return;

        string s = searchText.ToLowerInvariant();

        for (int i = 0; i < InlineOrPrecisionStockKeywords.Length; i++)
        {
            if (s.Contains(InlineOrPrecisionStockKeywords[i]))
            {
                isInlineOrPrecision = true;
                break;
            }
        }

        bool isRigidPrecision = false;
        for (int i = 0; i < RigidPrecisionFoldingKeywords.Length; i++)
        {
            if (s.Contains(RigidPrecisionFoldingKeywords[i]))
            {
                isRigidPrecision = true;
                break;
            }
        }

        if (!isRigidPrecision)
        {
            for (int i = 0; i < WireOrFoldingStockKeywords.Length; i++)
            {
                if (s.Contains(WireOrFoldingStockKeywords[i]))
                {
                    isWireOrFolding = true;
                    break;
                }
            }
        }
    }

    public static bool IsCarryHandleNotForegrip(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        return s.Contains("carry handle") || s.Contains("carry_handle");
    }

    public static bool IsGenuineAdjustableGasBlock(double weightKg, bool hasHandguardComboSlots, string searchText)
    {
        if (hasHandguardComboSlots || weightKg >= 0.28 || string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        // Exclude non-adjustable mid-piston/standard blocks that share a platform name
        if (s.Contains("m110") || s.Contains("mk12") || s.Contains("lo-pro") || s.Contains("low-profile") || s.Contains("low profile"))
        {
            if (!s.Contains("adj") && !s.Contains("jp") && !s.Contains("superlative") && !s.Contains("slr"))
                return false;
        }
        for (int i = 0; i < AdjustableGasBlockKeywords.Length; i++)
        {
            if (s.Contains(AdjustableGasBlockKeywords[i]))
                return true;
        }
        return false;
    }

    public static bool ContainsToken(string text, string token)
    {
        int start = 0;
        while (start < text.Length)
        {
            int idx = text.IndexOf(token, start, StringComparison.Ordinal);
            if (idx < 0) return false;
            bool leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
            int after = idx + token.Length;
            bool rightOk = after >= text.Length || !char.IsLetterOrDigit(text[after]);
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
