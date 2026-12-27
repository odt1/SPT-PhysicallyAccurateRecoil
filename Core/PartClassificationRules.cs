using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Decoupled, pure-.NET attachment & part classification rules (zero Unity/EFT dependencies).
/// Transfers verbatim to SPT 5 and can be audited offline against any `items.json` via `Tests --audit-db`.
/// All rules prefer language-independent template `_name` tokens alongside EN/RU keywords so
/// classifications stay 100% identical across all game locales.
/// </summary>
public static class PartClassificationRules
{
    // Genuine real-world flow-through / radial-vented low-backpressure suppressors ONLY.
    // Deliberately excludes conventional baffled cans (SRD, Rotex, 9A-91, PGM, Ronin, Windtalker).
    private static readonly string[] FlowThroughTokens =
    {
        "slx68", "slx556", "slx-68", "slx-556",
        "wafflemaker",
        "hux", "huxwrx", "oss", "hx-qd", "hx_qd",
        "flow 556", "flow 762", "flow_556", "flow_762", "flow-through", "flowthrough",
        "print-x", "print_x", "rbs", "ventum", "velos"
    };

    // Forward blast-forwarding shrouds & closed-sided linear compensators (zero/minimal side baffles):
    // Lantac BMD, Ferfrans CRD, SureFire Warden, PWS CQB, Troy Claymore, Noveske KX3 / Flaming Pig.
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
        "pws_cqb", "pws cqb",
        "troy_claymore", "troy claymore",
        "noveske", "kx3",
        "oppressor", "opressor",
        "linear comp", "linear_comp",
        "whistle pig", "whistle_pig"
    };

    // Real multi-chamber muzzle brakes that BSG or mod authors tagged as `conpensator` or `muzzleCombo`.
    // Excludes `"muzzle brake-compensator"` (handled separately via mmt=brake vs mmt=conpensator so
    // tiny slant compensators like AKM/VPO-136 stay Compensator while 2-chamber AK-74 brakes stay MuzzleBrake).
    private static readonly string[] ExplicitBrakeKeywords =
    {
        "gk-02", "gk_02", "gk02",
        "jp tactical", "jptactical", "jp_tactical", "jp_enterprises_tactical",
        "jailbrake", "jail_break",
        "muzzle_brake",
        "monster claw", "monster_claw", "monster_caw",
        "m4-72", "m4_72", "witt machine", "witt_machine",
        "rrd-4c", "rrd_4c", "rrd4c",
        "lan-tac", "lantac",
        "allen engineering spr", "allen_engineering_spr", "three port", "weighted muzzle brake",
        "svt40_toz_std",
        "dtk1", "dtk-1", "dtk_1", "dtk_ar", "dtk_jet"
    };

    // Real-world flash-hider / top-port hybrid compensators that BSG tagged as `mmt=brake`
    // (NOT full multi-chamber side-baffle muzzle brakes).
    private static readonly string[] ExplicitCompensatorKeywords =
    {
        "warcomp",
        "gatelok_hammer", "hammer_comp",
        "carlson_tac_comp",
        "2a_x3_titanium",
        "dtk_tt", "дтк-тт",
        "carbine compensator"
    };

    // Pure flash hiders & conical boosters that EFT tags as `brake`/`conpensator`/`muzzleCombo`
    // because EMuzzleType has no `flashHider` value.
    private static readonly string[] FlashHiderSubstrings =
    {
        "flash hider", "flashhider", "flash_hider",
        "flash suppressor", "flash_suppressor", "flash_supressor",
        "flash eliminator", "flash_eliminator",
        "birdcage",
        "3-prong", "3_prong", "4-prong", "4_prong",
        "sf3p", "sf4p", "clutch-lok", "clutch_lok",
        "phantom", "vortex_dc", "vortex flash",
        "asr_flash", "asr flash", "hk_blitz", "blitz 556",
        "kac_qd_compensator", "kac_qdc_flash",
        "hk_prolonged", "adar_2_15_std", "dt_mdr_std", "kel_tec_rfb_std",
        "mp7_hk_a1_std", "mpx_sig_mpx_a2", "p90_fn_p90_std",
        "m60_usord_e3_std", "m60_usord_e6_std",
        "g36_hk_incomplete", "glock_double_diamond",
        "ak_izhmash_akml",
        // Conical expansion boosters & slotted flash hiders mislabeled by BSG as `brake` (zero side baffles!)
        "aks74u_izhmash_std",
        "ak74_izhmash_ak102_std", "ak74_izhmash_ak104_std", "ak74_izhmash_ak105_std",
        "rpk16_izhmash_rpk16_std",
        "svd_izhmash_svd_s_std",
        "sv-98_izhmash_std",
        "pk_zid_pkm_std", "pk_zid_pkm_long",
        "pp-19-01_izhmash_vityaz_std", "saiga_9_izhmash_saiga_9_std",
        "qbz191_norinco_191_std",
        "пламегас"
    };

    private static readonly string[] FlashHiderExactTokens =
    {
        "a2", "3p", "4p", "51t", "fh"
    };

    // Genuine adjustable or multi-position gas blocks (prevents crediting fixed low-pro blocks like CMMG/BA/MK12/KAC/AK-12).
    private static readonly string[] AdjustableGasBlockKeywords =
    {
        "adj", "adjustable", "jpgs", "jp gs", "jp_gs", "jp enterprises", "gas system-5", "gas system-6",
        "gs-5", "gs-6", "gs5", "gs6",
        "mcx", "spear", "svds", "svd_s", "свдс", "hk417", "417", "g28", "scar", "sa58", "sa-58", "fal",
        "superlative", "riflespeed", "switchblock", "regulator", "регулят"
    };

    // Buffer tubes, AR adapters, and rigid inline/precision stocks (all template-token safe across locales!).
    private static readonly string[] InlineOrPrecisionStockKeywords =
    {
        "tube", "ar15", "ar-15", "m4", "buffer",
        "pt-1", "pt_1", "pt-3", "pt_3", "pt2", "zhukov", "akts", "lpt", "me4",
        "ab arms", "ab_arms", "abarms", "lynx arms", "lynx_arms", "lynxarms",
        "pro 700", "pro_700", "aics", "m12b", "t-5000", "t5000", "axmc", "ax_butt", "trg", "dvl", "m200",
        "remington msr", "mdt srs", "mcmillan", "hk417", "masada", "evo acr", "advanced combat stock",
        "prs", "archangel", "s.a.s.s", "sass", "m14alcs",
        "ak_evo", "ak-evo", "ak evo", "uas_ak", "uas-ak", "uas_sks", "cqr47", "opfor", "aa47",
        "stock_417", "stock_mk16", "stock_g36", "stock_mpx", "stock_vector", "stock_aa12", "stock_m60"
    };

    // Thin wire / skeleton / folding strut stocks and flexible pistol stabilizing braces.
    // Checked BEFORE inline for braces (so AR-15 SBA3 pistol brace is WireOrFolding, not rigid Inline!).
    private static readonly string[] PistolBraceKeywords =
    {
        "brace", "sba3"
    };

    private static readonly string[] WireOrFoldingStockKeywords =
    {
        "wire", "triangle", "akms", "aks74", "aks-74", "skeleton", "framestock", "kocherga",
        "vityaz", "pp-19", "pp_19", "sig tfs", "tfs", "sig_telescoping", "mpx_mcx_early_type", "thin_folding",
        "9a-91", "9a91", "sr-2m", "sr2m", "sr-2p", "sr2mp", "as val", "as_val", "stock_val_",
        "ks23_std_metal", "ks-23m wire", "mp7_hk_", "mp9_bt_", "mp5_hk_a3",
        "uzi_iwi_type_5", "uzi_iwi_type_6", "uzi_pro_iwi_pro_buttstock", "folding"
    };

    // Precision/rigid fixed or folding chassis tokens that must NOT be penalized as flimsy wire stocks
    // even when their name contains "folding" or "skeleton" (e.g. ACE ARFX fixed rifle stock).
    private static readonly string[] RigidPrecisionFoldingKeywords =
    {
        "pro 700", "pro_700", "t-5000", "t5000", "axmc", "trg", "dvl", "m200",
        "scar", "mk16", "spear", "acr", "masada", "grot", "carmel", "arfx",
        "remington msr", "polymer folding", "an-94 polymer", "xm8 polymer",
        "zhukov", "pt-1", "pt_1", "pt-3", "pt_3", "uas", "sa58_ds_arms_para_folding", "vector_kriss_gen_2"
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
    /// (e.g. WTT-ContentBackport AS VAL NB MOD.4 JailBrake / muzzle brake, vanilla unused GK-01 `muzzle_tkpd_izhmash_93x64`).
    /// </summary>
    public static bool IsFalseSilencerMuzzleBrake(bool isSilencerClass, bool isSilencerModType, string searchText)
    {
        if (isSilencerClass || !isSilencerModType || string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("silenc") || s.Contains("suppress") || s.Contains("pbs") || s.Contains("глушит"))
            return false;
        return s.Contains("brake") || s.Contains("comp") || s.Contains("jailbrake") || s.Contains("jail_break")
            || s.Contains("gk-01") || s.Contains("гк-01") || s.Contains("tkpd_izhmash")
            || s.Contains("dtk") || s.Contains("дтк") || s.Contains("компенсат");
    }

    /// <summary>
    /// Returns true if a non-silencer muzzle device is purely a bare thread protector, mount adapter,
    /// retaining nut, cosmetic barrel shroud, or smooth shotgun choke (contributes mass only, zero gas redirection).
    /// Keeps active brakes nerfed to -0.5% by ItemPropertyBackport (e.g. SAI JailBrake) alive!
    /// </summary>
    public static bool IsThreadProtectorOrAdapter(string searchText, double recoilPct, bool isBrakeOrComp)
    {
        string s = (searchText ?? string.Empty).ToLowerInvariant();

        // Bare adapters / thread caps / sleeves / chokes (language-independent via template `_name` tokens!)
        if (s.Contains("thread protector") || s.Contains("thread_protector") || s.Contains("_protector_")
            || s.Contains("thread adapter") || s.Contains("thread_adapter")
            || s.Contains("muzzle_brake_adapter") || s.Contains("brake_adapter")
            || s.Contains("muzzle_adapter") || s.Contains("dtk_adapter")
            || s.Contains("suppressor adapter") || s.Contains("silencer adapter")
            || s.Contains("supressor_adapter") || s.Contains("supressor_mount") || s.Contains("suppressor_adapter")
            || s.Contains("direct_thread") || s.Contains("direct_mount") || s.Contains("piston_adapter")
            || s.Contains("lug_adapter") || s.Contains("qd_muzzle_base") || s.Contains("bmd_adapter")
            || s.Contains("salvo_adaper") || s.Contains("salvo_adapter")
            || s.Contains("muzzle cap") || s.Contains("thread cap") || s.Contains("thread_spacer")
            || s.Contains("retaining_nut") || s.Contains("hanguard_retainer") || s.Contains("handguard_retainer")
            || s.Contains("hand_stop")
            || s.Contains("threaded_gas_lock")
            || s.Contains("pp-91-01_zmz_std")
            || s.Contains("saiga12_izhmash_saiga12_std") || s.Contains("vpo_209_366tkm")
            || s.Contains("vented_barrel_shroud") || s.Contains("barrel_shroud") || s.Contains("barrel shroud")
            || s.Contains("choke") || s.Contains("aa12_muzzle_device") || s.Contains("remington_tactical_12")
            || s.Contains("переходник") || s.Contains("втулка предохранительная"))
        {
            // Never swallow a real active blast shroud (e.g. SureFire Warden Direct-Thread Blast Regulator!)
            if (IsBlastDiffuserShroud(s))
                return false;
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
        string s = searchText.ToLowerInvariant();
        for (int i = 0; i < FlowThroughTokens.Length; i++)
        {
            if (s.Contains(FlowThroughTokens[i]))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Detects forward blast-forwarding shrouds & closed-sided linear compensators (Lantac BMD, Ferfrans CRD,
    /// SureFire Warden, PWS CQB, Troy Claymore, Noveske KX3) while excluding bare mounting adapters (e.g. BMD A3).
    /// </summary>
    public static bool IsBlastDiffuserShroud(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("adapter") || s.Contains("adaper"))
            return false;
        for (int i = 0; i < BlastDiffuserKeywords.Length; i++)
        {
            if (s.Contains(BlastDiffuserKeywords[i]))
                return true;
        }
        return ContainsToken(s, "bmd") || ContainsToken(s, "crd");
    }

    /// <summary>
    /// Classifies any non-silencer active muzzle device into BlastDiffuser, FlashHider, Compensator, or MuzzleBrake.
    /// Order guarantees real-world forward diffusers, flash hiders, and hybrid compensators are never
    /// overridden by BSG's loose `"muzzle brake-compensator"` display strings or `EMuzzleType.brake` defaults.
    /// </summary>
    public static MuzzleType ClassifyNonSilencerMuzzle(string muzzleModTypeName, double recoilPct, string searchText)
    {
        string s = (searchText ?? string.Empty).ToLowerInvariant();

        // 0. Forward blast-forwarding shrouds & closed-sided linear compensators (checked before brake keywords!)
        if (IsBlastDiffuserShroud(s))
            return MuzzleType.BlastDiffuser;

        // 1. Explicit flash-hider / top-port hybrid compensators (e.g. WarComp, Griffin Hammer Comp, Carlson Tac Comp)
        for (int i = 0; i < ExplicitCompensatorKeywords.Length; i++)
        {
            if (s.Contains(ExplicitCompensatorKeywords[i]))
                return MuzzleType.Compensator;
        }

        // 2. Pure flash hiders & conical boosters (checked BEFORE generic brake fallback so Vortex Flash Eliminator,
        //    KAC QDC Flash Suppressor, AKS-74U/AK-102/104/105 boosters, SVDS/RPK-16/PKM flash hiders stay FlashHider!)
        bool isExplicitBrake = IsExplicitMultiChamberBrake(s);
        if (!isExplicitBrake)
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

        // 3. Explicit multi-chamber muzzle brake overrides (e.g. GK-02, JP Tactical, SAI JailBrake, SVT-40, Keymount)
        if (isExplicitBrake)
            return MuzzleType.MuzzleBrake;

        // 4. Standalone "muzzle brake" (excluding hyphenated "muzzle brake-compensator" so mmt=conpensator
        //    slant/top-port comps like AKM/VPO-136/M1A SOCOM stay Compensator!)
        if ((s.Contains("muzzle brake") && !s.Contains("muzzle brake-compensator"))
            || (s.Contains("дульный тормоз") && !s.Contains("тормоз-компенсатор")))
        {
            return MuzzleType.MuzzleBrake;
        }

        // 5. Fall back to EFT's EMuzzleType
        if (string.Equals(muzzleModTypeName, "brake", StringComparison.OrdinalIgnoreCase))
            return MuzzleType.MuzzleBrake;
        if (string.Equals(muzzleModTypeName, "conpensator", StringComparison.OrdinalIgnoreCase))
            return MuzzleType.Compensator;

        return recoilPct <= -7.5 ? MuzzleType.Compensator : MuzzleType.FlashHider;
    }

    private static bool IsExplicitMultiChamberBrake(string s)
    {
        for (int i = 0; i < ExplicitBrakeKeywords.Length; i++)
        {
            if (s.Contains(ExplicitBrakeKeywords[i]))
                return true;
        }
        return false;
    }

    public static bool IsPortedCompensatedBarrel(bool isIntegralSilencer, bool hasChildSlots, double recoilPct, string searchText)
    {
        if (isIntegralSilencer || hasChildSlots || recoilPct > -0.5)
            return false;
        string s = (searchText ?? string.Empty).ToLowerInvariant();
        return s.Contains("comp") || s.Contains("port") || s.Contains("glock_18c");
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
    /// Carefully preserves genuine integrated pistol-grip buttstocks (Hera Arms CQR / CQR47, Benelli M3 Urbino)!
    /// </summary>
    public static bool IsNonButtstockAccessoryOrGrip(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        if (s.Contains("sling_adapter") || s.Contains("sling adapter")
            || s.Contains("sawn_off") || s.Contains("sawed-off") || s.Contains("sawed_off")
            || s.Contains("_cheek") || s.Contains("cheek rest") || s.Contains("cheek_rest")
            || s.Contains("butt_pad") || s.Contains("buttpad") || s.Contains("butt pad")
            || s.Contains("recoil pad") || s.Contains("recoil_pad")
            || s.Contains("butt_extension")
            || s.Contains("end cap") || s.Contains("end_cap") || s.Contains("endcap") || s.Contains("backplate")
            || s.Contains("raptor_grip")
            || s.Contains("ammo holder") || s.Contains("pouch"))
        {
            return true;
        }

        // Bare pistol grips parented under Stock (e.g. AXMC pistol grip, MP-133/153 plastic grip, Auto-5 wooden grip),
        // excluding genuine combined pistol-grip buttstocks (Hera Arms CQR/CQR47, Benelli M3 Urbino synthetic stock)!
        if (s.Contains("pistol grip") || s.Contains("pistol_grip") || s.Contains("pistolgrip") || s.Contains("mr133_pistol"))
        {
            if (s.Contains("hera_arms_cqr") || s.Contains("cqr47") || s.Contains("synthetic_stock")
                || s.Contains("urbino") || s.Contains("buttstock") || s.Contains("thumbhole"))
            {
                return false;
            }
            return true;
        }

        return false;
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

        if (s.Contains("chassis") || s.Contains("chasiss") || s.Contains("uas_sks") || s.Contains("sks_railed") || s.Contains("ov_sv98") || s.Contains("m14alcs") || s.Contains("mod_x_gen")
            || s.Contains("buffer tube") || s.Contains("buffer_tube") || s.Contains("stock_tube")
            || s.Contains("mil_spec_tube") || s.Contains("com_spec_std") || s.Contains("low_profile_tube")
            || s.Contains("receiver_extension") || s.Contains("caa_akts")
            || s.Contains("stock adapter") || s.Contains("stock_adapter") || s.Contains("tube adapter")
            || s.Contains("sfs_adapter") || s.Contains("m4_akms") || s.Contains("1913_adapter")
            || s.Contains("ris_adapter") || s.Contains("non_folding_adapter") || s.Contains("rail_adapter")
            || s.Contains("side_folder") || s.Contains("lynxarms")
            || s.Contains("aluminium body") || s.Contains("aluminum body") || s.Contains("t5000_se_chassis")
            || s.Contains("knuckle") || s.Contains("hinge") || s.Contains("pt lock") || s.Contains("_lock"))
        {
            return true;
        }

        // Catch remaining low-recoil adapters/tubes/partial folding hinges (e.g. bare SCAR folding stock -4%)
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

        // Flexible pistol stabilizing braces (SBA3, MPX Brace, UZI PRO Brace) stay WireOrFolding even on AR/MPX tubes
        for (int i = 0; i < PistolBraceKeywords.Length; i++)
        {
            if (s.Contains(PistolBraceKeywords[i]))
            {
                isWireOrFolding = true;
                return;
            }
        }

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

    /// <summary>
    /// Resolves the active shoulder-support <see cref="StockType"/> for a stocked weapon from its
    /// archetype default and installed stock subtree pieces.
    /// The actual shoulder-contacting buttstock dictates rigidity first so flexible pistol braces
    /// (SBA3 on an AR buffer tube) and thin wire/retractable stocks (MP7/MP9/MP5A3, SIG TFS/TSFS/CTS/PSB,
    /// AK-100 triangle) stay <see cref="StockType.WireOrFolding"/> even on inline receivers, while
    /// solid wood/polymer buttstocks (UZI Type 3/7, AK-74M solid on Vityaz) upgrade wire-default platforms.
    /// </summary>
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
        string s = searchText.ToLowerInvariant();
        return s.Contains("carry handle") || s.Contains("carry_handle");
    }

    // 45-degree canted / offset foregrips (Zenit RK-1 on B-25U mount and compatible modded canted grips).
    private static readonly string[] Canted45ForegripTokens =
    {
        "b25u", "b-25u", "canted", "45_deg", "45deg", "offset_grip"
    };

    // Angled grips, compact C-clamp stubbies, handstops, and padded rail grip blocks (all `_name`-safe across locales).
    private static readonly string[] AngledForegripTokens =
    {
        "_afg", " afg", "se_5", "se-5", "cobra", "fortis_shift", "stubby", "bcm_mod_3",
        "zenit_rk_6", "rk-6", "skeletonized", "angled", "handstop", "hand_stop", "hand stop",
        "base_pad", "pad_std", "padded handguard"
    };

    /// <summary>
    /// Classifies an installed foregrip into its ergonomic grip geometry:
    ///   - <see cref="ForegripStyle.Canted45"/> (Zenit RK-1 on B-25U): 45-deg offset hybrid anti-torque &amp; anti-drift grip
    ///   - <see cref="ForegripStyle.Angled"/> (AFG, SE-5, Cobra, Fortis Shift, Stubby, BCM Mod 3, RK-6): horizontal yaw &amp; C-clamp snap
    ///   - <see cref="ForegripStyle.Vertical"/> (RK-2, RK-1, CQR, Osovets, RVG, KAC, etc.): vertical climb &amp; pull-in anchor
    /// </summary>
    public static ForegripStyle ClassifyForegripStyle(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return ForegripStyle.Vertical;
        string s = searchText.ToLowerInvariant();
        if (IsCarryHandleNotForegrip(s))
            return ForegripStyle.None;

        for (int i = 0; i < Canted45ForegripTokens.Length; i++)
        {
            if (s.Contains(Canted45ForegripTokens[i]))
                return ForegripStyle.Canted45;
        }
        for (int i = 0; i < AngledForegripTokens.Length; i++)
        {
            if (s.Contains(AngledForegripTokens[i]))
                return ForegripStyle.Angled;
        }
        return ForegripStyle.Vertical;
    }

    /// <summary>
    /// Detects genuine rubber recoil pads / buttstock shock pads (6G15U, MOE RBP, ACE pad, DD TCS,
    /// SCAR buttpad, G36 IDZ pads, Mosin RPad, Ultima pads, P90 pads, ST-EF extension) for real
    /// shoulder-pocket shock cushioning &amp; anti-slip damping.
    /// </summary>
    public static bool IsRubberButtpad(string searchText)
    {
        if (string.IsNullOrEmpty(searchText))
            return false;
        string s = searchText.ToLowerInvariant();
        return s.Contains("butt_pad") || s.Contains("buttpad") || s.Contains("butt pad")
            || s.Contains("recoil_pad") || s.Contains("recoil pad")
            || s.Contains("recoil reducing") || s.Contains("recoil-reducing")
            || s.Contains("butt_extension") || s.Contains("6g15u") || s.Contains("st_ef74");
    }

    /// <summary>
    /// Classifies buffer tubes / receiver extensions into Standard, Enhanced (heavy spring / upgraded carrier damping),
    /// or Hydraulic (Mesa Tactical Crosshair Hydraulic / KynSHOT), excluding bare hinge/folding adapters.
    /// </summary>
    public static BufferTubeTier ClassifyBufferTubeTier(string searchText, double recoilPct)
    {
        if (string.IsNullOrEmpty(searchText))
            return BufferTubeTier.None;
        string s = searchText.ToLowerInvariant();
        if ((s.Contains("adapter") || s.Contains("adaper") || s.Contains("knuckle") || s.Contains("hinge"))
            && !s.Contains("low_profile_tube") && !s.Contains("m4_akms_p"))
            return BufferTubeTier.None;

        bool isTube = s.Contains("buffer_tube") || s.Contains("buffer tube")
            || s.Contains("stock_tube") || s.Contains("a2_tube") || s.Contains("m4_akms_p")
            || s.Contains("receiver_extension")
            || s.Contains("mil_spec_tube") || s.Contains("com_spec_std")
            || s.Contains("low_profile_tube") || s.Contains("caa_akts");
        if (!isTube)
            return BufferTubeTier.None;

        if (s.Contains("hydraulic") || s.Contains("crosshair") || s.Contains("kynshot"))
            return BufferTubeTier.Hydraulic;

        if (s.Contains("enhanced") || s.Contains("advanced_receiver_extension")
            || s.Contains("rtm_atp") || s.Contains("ak12_stock_tube")
            || s.Contains("caa_akts") || s.Contains("agr_870_stock_tube")
            || recoilPct <= -1.5)
        {
            return BufferTubeTier.Enhanced;
        }

        return BufferTubeTier.Standard;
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
