using System;
using System.Text;
using EFT.InventoryLogic;
using PhysicallyAccurateRecoil.Client.Config;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Single unified EFT Mod classifier shared by EftWeaponSynthesizer (physics synthesis)
/// and WeaponInspectorUi (PAR Role chips & hover tooltips) so both always agree 100%.
/// </summary>
internal static class ModPartClassifier
{
    private const string HexAccent = "#F3B64C";
    private const string HexMuted = "#9AA5B1";

    internal readonly struct MuzzleClassification
    {
        public readonly bool IsSilencerParentedBarrel;
        public readonly bool IsTrueSilencer;
        public readonly bool IsFlowSuppressor;
        public readonly bool IsThreadProtectorOrAdapter;
        public readonly MuzzleType MuzzleType;
        public readonly double EstimatedBackpressure;
        public readonly double DurabilityBurn;
        public readonly double HeatFactor;
        public readonly string SearchText;

        public MuzzleClassification(
            bool isSilencerParentedBarrel,
            bool isTrueSilencer,
            bool isFlowSuppressor,
            bool isThreadProtectorOrAdapter,
            MuzzleType muzzleType,
            double estimatedBackpressure,
            double durabilityBurn,
            double heatFactor,
            string searchText)
        {
            IsSilencerParentedBarrel = isSilencerParentedBarrel;
            IsTrueSilencer = isTrueSilencer;
            IsFlowSuppressor = isFlowSuppressor;
            IsThreadProtectorOrAdapter = isThreadProtectorOrAdapter;
            MuzzleType = muzzleType;
            EstimatedBackpressure = estimatedBackpressure;
            DurabilityBurn = durabilityBurn;
            HeatFactor = heatFactor;
            SearchText = searchText;
        }
    }

    internal readonly struct ForegripClassification
    {
        public readonly bool IsCarryHandle;
        public readonly bool HasExplicitOverride;
        public readonly ForegripPoseMetrics Pose;
        public readonly ForegripStyle DisplayStyle;

        public ForegripClassification(bool isCarryHandle, bool hasExplicitOverride, ForegripPoseMetrics pose)
        {
            IsCarryHandle = isCarryHandle;
            HasExplicitOverride = hasExplicitOverride;
            Pose = pose;
            DisplayStyle = isCarryHandle ? ForegripStyle.None : pose.ToDisplayStyle();
        }
    }

    internal readonly struct GasblockClassification
    {
        public readonly bool IsAdjustable;
        public readonly bool HasHandguardComboSlots;
        public readonly double WeightKg;

        public GasblockClassification(bool isAdjustable, bool hasHandguardComboSlots, double weightKg)
        {
            IsAdjustable = isAdjustable;
            HasHandguardComboSlots = hasHandguardComboSlots;
            WeightKg = weightKg;
        }
    }

    public static MuzzleClassification ClassifyMuzzle(MuzzleMod mm, MuzzleModTemplate mmt)
    {
        string tplId = mmt._id.ToString();
        string search = EftWeaponSynthesizer.GetCanonicalSearchText(mmt);
        double dburn = SafeMath.FiniteClamp(mmt.DurabilityBurnModificator, 0.5, 2.5, 1.0);
        double heat = SafeMath.FiniteClamp(mmt.HeatFactor, 0.5, 2.0, 1.0);

        PartRuleRegistry.Current.TryGetPartOverride(tplId, out PartOverrideEntry? mOvr);
        bool hasMuzzleOverride = mOvr != null && mOvr.MuzzleType.HasValue;

        if (!hasMuzzleOverride && mm is Silencer && PartClassificationRules.IsSilencerParentedBarrel(search, mmt.Loudness, mmt.muzzleModType.ToString()))
        {
            return new MuzzleClassification(
                isSilencerParentedBarrel: true, isTrueSilencer: false, isFlowSuppressor: false,
                isThreadProtectorOrAdapter: false, muzzleType: MuzzleType.Bare,
                estimatedBackpressure: 0.0, durabilityBurn: dburn, heatFactor: heat, searchText: search);
        }

        bool isSilModType = mmt.muzzleModType == EMuzzleType.silencer || mmt.muzzleModType == EMuzzleType.pms;
        bool falseSilBrake = PartClassificationRules.IsFalseSilencerMuzzleBrake(mm is Silencer, isSilModType, search, mmt.Loudness);
        bool isTrueSilencer = hasMuzzleOverride
            ? (mOvr!.MuzzleType == MuzzleType.Suppressor || mOvr.MuzzleType == MuzzleType.FlowSuppressor)
            : (!falseSilBrake && (mm is Silencer || isSilModType));

        if (isTrueSilencer)
        {
            bool isFlow = hasMuzzleOverride
                ? mOvr!.MuzzleType == MuzzleType.FlowSuppressor
                : PartClassificationRules.IsFlowThroughSuppressor(search);
            double bpFromDb = SafeMath.Clamp((dburn - 1.08) * 0.52 + (heat - 1.02) * 0.70, 0.06, 0.55);
            double bpEst = isFlow ? Math.Min(bpFromDb, 0.14) : Math.Max(0.24, bpFromDb);
            return new MuzzleClassification(
                isSilencerParentedBarrel: false, isTrueSilencer: true, isFlowSuppressor: isFlow,
                isThreadProtectorOrAdapter: false,
                muzzleType: isFlow ? MuzzleType.FlowSuppressor : MuzzleType.Suppressor,
                estimatedBackpressure: bpEst, durabilityBurn: dburn, heatFactor: heat, searchText: search);
        }

        double vanillaRec = SafeMath.FiniteClamp(mmt.Recoil, -60.0, 30.0, 0.0);
        bool isBrakeOrComp = falseSilBrake || mmt.muzzleModType == EMuzzleType.brake || mmt.muzzleModType == EMuzzleType.conpensator;
        bool isAdapter = !hasMuzzleOverride
            && PartClassificationRules.IsThreadProtectorOrAdapter(search, vanillaRec, isBrakeOrComp, EftWeaponSynthesizer.HasChildMuzzleSlot(mm.Slots));
        if (isAdapter)
        {
            return new MuzzleClassification(
                isSilencerParentedBarrel: false, isTrueSilencer: false, isFlowSuppressor: false,
                isThreadProtectorOrAdapter: true, muzzleType: MuzzleType.Bare,
                estimatedBackpressure: 0.0, durabilityBurn: dburn, heatFactor: heat, searchText: search);
        }

        MuzzleType mt = (!hasMuzzleOverride && falseSilBrake)
            ? MuzzleType.MuzzleBrake
            : PartClassificationRules.ClassifyNonSilencerMuzzle(mmt.muzzleModType.ToString(), vanillaRec, search, tplId);

        return new MuzzleClassification(
            isSilencerParentedBarrel: false, isTrueSilencer: false, isFlowSuppressor: false,
            isThreadProtectorOrAdapter: false, muzzleType: mt,
            estimatedBackpressure: 0.0, durabilityBurn: dburn, heatFactor: heat, searchText: search);
    }

    public static ForegripClassification ClassifyForegrip(Foregrip fg)
    {
        string tplId = fg.TemplateId.ToString();
        string search = EftWeaponSynthesizer.GetCanonicalSearchText(fg.Template);
        if (PartClassificationRules.IsCarryHandleNotForegrip(search))
            return new ForegripClassification(isCarryHandle: true, hasExplicitOverride: false, ForegripPoseMetrics.None);

        double ergo = fg.Template?.Ergonomics ?? 0.0;
        double rec = fg.Template?.Recoil ?? 0.0;

        if (PartRuleRegistry.Current.TryGetPartOverride(tplId, out PartOverrideEntry? fgOvr)
            && fgOvr != null
            && (fgOvr.ForegripAngledBias.HasValue || fgOvr.ForegripCant45.HasValue || fgOvr.ForegripEnclosed.HasValue))
        {
            return new ForegripClassification(
                isCarryHandle: false, hasExplicitOverride: true,
                PartClassificationRules.EvaluateForegripPrior(tplId, search, ergo, rec));
        }
        if (GripPoseAnalyzer.TryGetCached(tplId, out ForegripPoseMetrics cachedPose))
        {
            return new ForegripClassification(isCarryHandle: false, hasExplicitOverride: false, cachedPose);
        }
        return new ForegripClassification(
            isCarryHandle: false, hasExplicitOverride: false,
            PartClassificationRules.EvaluateForegripPrior(tplId, search, ergo, rec));
    }

    public static GasblockClassification ClassifyGasblock(Gasblock gb)
    {
        string tplId = gb.TemplateId.ToString();
        double wtKg = SafeMath.FiniteClamp(gb.Template?.Weight ?? 0.10, 0.01, 2.0, 0.10);
        bool hasHgSlots = EftWeaponSynthesizer.HasHandguardComboSlots(gb.Slots);
        bool isAdj = PartClassificationRules.IsGenuineAdjustableGasBlock(
            wtKg, hasHgSlots, EftWeaponSynthesizer.GetCanonicalSearchText(gb.Template), tplId);
        return new GasblockClassification(isAdj, hasHgSlots, wtKg);
    }

    public static bool TryDescribeModRole(Mod mod, out string chipValue, out string tooltip)
    {
        chipValue = string.Empty;
        tooltip = string.Empty;
        ModTemplate? tpl = mod.Template;
        if (tpl == null)
            return false;

        string tplId = tpl._id.ToString();
        if (PartClassificationRules.IsIgnoredByOverride(tplId))
            return false;

        string search = EftWeaponSynthesizer.GetCanonicalSearchText(tpl);
        int weightGrams = (int)Math.Round(SafeMath.FiniteClamp(tpl.Weight, 0.0, 10.0, 0.0) * 1000.0);
        double vanillaRec = SafeMath.FiniteClamp(tpl.Recoil, -60.0, 30.0, 0.0);
        bool parityOn = RecoilSettings.PartParityScale.Value > 0.01f;

        // 1. Muzzle devices & suppressors (uses exact ClassifyMuzzle shared with EftWeaponSynthesizer!)
        if (mod is MuzzleMod mm && tpl is MuzzleModTemplate mmt)
        {
            MuzzleClassification mc = ClassifyMuzzle(mm, mmt);
            if (mc.IsSilencerParentedBarrel)
            {
                chipValue = "Barrel";
                tooltip = BuildModTooltip("Barrel (Weight & Velocity)",
                    $"Treated as a firearm barrel ({weightGrams} g). Longer/heavier barrels increase rotational inertia and muzzle velocity; vanilla -Recoil% is ignored.",
                    vanillaRec, usedAsTier: false);
                return true;
            }
            if (mc.IsTrueSilencer)
            {
                chipValue = mc.IsFlowSuppressor ? "Flow Can" : "Baffled Can";
                tooltip = BuildModTooltip(
                    mc.IsFlowSuppressor ? "Flow-Through Suppressor (Low Backpressure)" : "Baffled Suppressor (+Backpressure)",
                    mc.IsFlowSuppressor
                        ? $"Slows escaping gas moderately while keeping bolt-carrier backpressure low (~+{mc.EstimatedBackpressure * 100:0}%), plus adds {weightGrams} g of steadying muzzle weight. Seals any inner QD brake underneath."
                        : $"Traps more gas inside baffles for stronger gas reduction and adds {weightGrams} g at the muzzle tip, at the cost of ~+{mc.EstimatedBackpressure * 100:0}% bolt-carrier backpressure. Seals any inner QD brake underneath.",
                    vanillaRec, usedAsTier: parityOn);
                return true;
            }
            if (mc.IsThreadProtectorOrAdapter)
            {
                if (search.Contains("choke") || search.Contains("aa12_muzzle_device") || search.Contains("remington_tactical_12"))
                {
                    chipValue = "Shotgun Choke";
                    tooltip = BuildModTooltip("Shotgun Choke (Weight Only)",
                        $"Constricts shot pattern ({weightGrams} g). Contributes muzzle mass only in PAR and does not redirect propellant gas like a muzzle brake.",
                        vanillaRec, usedAsTier: false);
                }
                else if (search.Contains("barrel_shroud") || search.Contains("barrel shroud"))
                {
                    chipValue = "Barrel Shroud";
                    tooltip = BuildModTooltip("Vented Barrel Shroud (Weight Only)",
                        $"Protective barrel sleeve ({weightGrams} g). Contributes front-end weight only in PAR and does not redirect muzzle gas.",
                        vanillaRec, usedAsTier: false);
                }
                else
                {
                    chipValue = "Adapter/Cap";
                    tooltip = BuildModTooltip("Thread Protector / Mount Adapter",
                        $"Bare mounting adapter or thread cap ({weightGrams} g). Does not redirect propellant gas on its own.",
                        vanillaRec, usedAsTier: false);
                }
                return true;
            }

            switch (mc.MuzzleType)
            {
                case MuzzleType.BlastDiffuser:
                    chipValue = "Blast Shroud";
                    tooltip = BuildModTooltip("Forward Blast Diffuser Shroud",
                        $"Funnels muzzle blast forward away from teammates ({weightGrams} g), overriding open side baffles underneath. Cuts concussion strongly with minimal recoil reduction.",
                        vanillaRec, usedAsTier: false);
                    return true;
                case MuzzleType.MuzzleBrake:
                    chipValue = "Muzzle Brake";
                    tooltip = BuildModTooltip("Multi-Chamber Muzzle Brake",
                        $"Redirects propellant gas sideways/rearward to cut kick strongly on high-velocity rifle rounds (much smaller effect on subsonic ammo), plus adds {weightGrams} g at the muzzle.",
                        vanillaRec, usedAsTier: parityOn);
                    return true;
                case MuzzleType.Compensator:
                    chipValue = "Compensator";
                    tooltip = BuildModTooltip("Ported Compensator (Downforce)",
                        $"Vents gas upward to actively push the muzzle down and flatten vertical flip, with milder total kick reduction than a dedicated side-baffle brake ({weightGrams} g).",
                        vanillaRec, usedAsTier: parityOn);
                    return true;
                case MuzzleType.Bare:
                    chipValue = "Adapter/Cap";
                    tooltip = BuildModTooltip("Thread Protector / Mount Adapter",
                        $"Bare mounting adapter or thread cap ({weightGrams} g). Does not redirect propellant gas on its own.",
                        vanillaRec, usedAsTier: false);
                    return true;
                default:
                    chipValue = "Flash Hider";
                    tooltip = BuildModTooltip("Flash Hider (Weight Only)",
                        $"Open prongs suppress flash but do not redirect propellant gas backward. Helps recoil only via its {weightGrams} g muzzle mass, not vanilla -Recoil%.",
                        vanillaRec, usedAsTier: false);
                    return true;
            }
        }

        // 2. Barrels
        if (mod is Barrel && tpl is BarrelTemplate bt)
        {
            bool hasLen = PartClassificationRules.TryParseBarrelLengthInches(search, out double lenIn);
            string lenText = hasLen ? $"{lenIn:0.0}\" ({lenIn * 25.4:0} mm)" : "standard length";
            if (bt.IsSilencer)
            {
                chipValue = "Integral Can";
                tooltip = BuildModTooltip("Integrally Suppressed Barrel",
                    $"Combines barrel ({lenText}, {weightGrams} g) and internal suppressor baffles. Cuts gas impulse and adds front mass while introducing moderate suppressor backpressure.",
                    vanillaRec, usedAsTier: false);
                return true;
            }
            if (PartClassificationRules.IsPortedCompensatedBarrel(false, mod.Slots != null && mod.Slots.Length > 0, vanillaRec, search))
            {
                chipValue = "Ported Barrel";
                tooltip = BuildModTooltip("Ported / Compensated Barrel",
                    $"Built-in top barrel ports ({lenText}, {weightGrams} g) vent gas upward to act as an integral compensator and flatten muzzle flip.",
                    vanillaRec, usedAsTier: parityOn);
                return true;
            }
            chipValue = hasLen ? $"Barrel {lenIn:0.#}\"" : "Barrel";
            tooltip = BuildModTooltip($"Barrel ({lenText}, {weightGrams} g)",
                "Affects real physics through barrel weight, rotational inertia, velocity change (bullet momentum), and uncorking gas burn rather than flat vanilla -Recoil%.",
                vanillaRec, usedAsTier: false);
            return true;
        }

        // 3. Stocks, Rubber Buttpads, & Buffer Tubes
        if (mod is Stock st)
        {
            if (PartClassificationRules.IsRubberButtpad(search, tplId))
            {
                chipValue = "Recoil Pad";
                tooltip = BuildModTooltip("Rubber Recoil Buttpad",
                    $"Cushions shoulder-pocket kick ({weightGrams} g), cutting cheek shock by ~15-24%, reducing horizontal shoulder slip, and improving rearward Z damping.",
                    vanillaRec, usedAsTier: parityOn);
                return true;
            }
            if (PartClassificationRules.IsNonButtstockAccessoryOrGrip(search, tplId))
            {
                chipValue = "Accessory";
                tooltip = BuildModTooltip("Stock Accessory / End Cap",
                    $"Not a full shoulder buttstock ({weightGrams} g). Contributes weight and Ergonomics only.",
                    vanillaRec, usedAsTier: false);
                return true;
            }

            BufferTubeTier btTier = PartClassificationRules.ClassifyBufferTubeTier(search, vanillaRec, tplId);
            bool needsButt = EftWeaponSynthesizer.HasEmptyButtstockChildSlot(st.Slots)
                && EftWeaponSynthesizer.RequiresPopulatedChildButtstockSlotForItem(st);
            if (btTier == BufferTubeTier.Hydraulic)
            {
                chipValue = "Hydraulic Buffer";
                tooltip = BuildModTooltip("Hydraulic Recoil Buffer Tube",
                    $"Internal hydraulic shock absorber ({weightGrams} g) cuts Stage 2 bolt-carrier slam (~-20%), calms cyclic horizontal chatter, extends deceleration stroke, and softens rearward kickback. Requires an attached buttstock for shoulder lock.",
                    vanillaRec, usedAsTier: false);
                return true;
            }
            if (btTier == BufferTubeTier.Enhanced)
            {
                chipValue = "Enhanced Buffer";
                tooltip = BuildModTooltip("Enhanced Buffer Tube",
                    $"Upgraded receiver extension ({weightGrams} g) damps Stage 2 bolt-carrier impact (~-9-13%) and softens full-auto chatter. Requires an attached buttstock for shoulder lock.",
                    vanillaRec, usedAsTier: parityOn);
                return true;
            }
            if (needsButt)
            {
                chipValue = "Stock Adapter";
                tooltip = BuildModTooltip("Buffer Tube / Stock Adapter / Bare Chassis",
                    $"Requires an attached buttstock in its child stock slot before giving real shoulder lock ({weightGrams} g). Once fitted with a stock, aligns inline behind the bore.",
                    vanillaRec, usedAsTier: parityOn);
                return true;
            }

            PartClassificationRules.ClassifyStockStyle(search, out bool isInline, out bool isWire, tplId);
            if (isWire)
            {
                bool isBrace = search.Contains("brace") || search.Contains("sba3");
                chipValue = isBrace ? "Pistol Brace" : "Wire/Fold Stock";
                tooltip = BuildModTooltip(
                    isBrace ? "Pistol Stabilizing Brace (Flexing)" : "Lightweight Folding / Wire Stock",
                    isBrace
                        ? $"Flexible stabilizing brace ({weightGrams} g) provides far better control than no-stock firing, but flexes more under recoil than a rigid rifle buttstock."
                        : $"Lighter folding or sliding-rod frame ({weightGrams} g) provides real shoulder support over no-stock, but flexes more than a full rigid stock.",
                    vanillaRec, usedAsTier: parityOn);
            }
            else if (isInline)
            {
                chipValue = "Inline Stock";
                tooltip = BuildModTooltip("Inline / Rigid Buttstock",
                    $"Aligns straight behind the barrel bore for the lowest vertical flip leverage and firm shoulder lock ({weightGrams} g). Higher-tier rigid stocks tighten lockup and cheek-weld steadiness.",
                    vanillaRec, usedAsTier: parityOn);
            }
            else
            {
                chipValue = "Buttstock";
                tooltip = BuildModTooltip("Shoulder Buttstock",
                    $"Anchors the rifle into your shoulder pocket ({weightGrams} g), dramatically reducing vertical climb and horizontal wobble compared to folded/stockless firing.",
                    vanillaRec, usedAsTier: parityOn);
            }
            return true;
        }

        // 4. Pistol Grips
        if (mod is PistolGrip pg)
        {
            if (PartClassificationRules.IsPistolGripThumbholeStock(
                    tpl.HasShoulderContact, search, EftWeaponSynthesizer.HasEmptyButtstockChildSlot(pg.Slots)))
            {
                chipValue = "Thumbhole Stock";
                tooltip = BuildModTooltip("Integral Thumbhole Buttstock",
                    $"Combines grip and full shoulder buttstock ({weightGrams} g) to provide firm shoulder lock.",
                    vanillaRec, usedAsTier: parityOn);
                return true;
            }
            chipValue = "Pistol Grip";
            tooltip = BuildModTooltip("Trigger-Hand Pistol Grip",
                parityOn
                    ? $"Improves ADS speed, stamina, and sight snap via Ergonomics ({tpl.Ergonomics:+0.#;-0.#;0}), plus adds trigger-hand vertical & horizontal control from Ergonomics and -Recoil% tiers ({weightGrams} g; scales with BSG Part Stat Influence)."
                    : $"Improves ADS speed, stamina, and wrist comfort via Ergonomics ({tpl.Ergonomics:+0.#;-0.#;0}) ({weightGrams} g). Pure Sim disables extra grip -Recoil% bonuses.",
                vanillaRec, usedAsTier: parityOn && (Math.Abs(vanillaRec) >= 0.1 || tpl.Ergonomics > 5.0));
            return true;
        }

        // 5. Foregrips (uses exact ClassifyForegrip shared with EftWeaponSynthesizer!)
        if (mod is Foregrip fg)
        {
            ForegripClassification fc = ClassifyForegrip(fg);
            if (fc.IsCarryHandle)
            {
                chipValue = "Carry Handle";
                tooltip = BuildModTooltip("Carry Handle (Cosmetic/Weight)",
                    $"Ignored as a support-hand foregrip in PAR ({weightGrams} g); affects weight and Ergonomics only.",
                    vanillaRec, usedAsTier: false);
                return true;
            }
            string poseSource = fc.Pose.IsMeasured3D ? "measured from 3D hand pose" : "estimated until equipped/previewed";
            switch (fc.DisplayStyle)
            {
                case ForegripStyle.Canted45:
                    chipValue = "Canted 45\u00B0 Grip";
                    tooltip = BuildModTooltip("Canted 45\u00B0 Hybrid Foregrip (Anti-Drift)",
                        $"45\u00B0 offset palm alignment ({weightGrams} g, {poseSource}) pairs balanced vertical pull with elite horizontal tracking and cuts shoulder lateral drift & barrel roll (~-32%) during full-auto.",
                        vanillaRec, usedAsTier: parityOn);
                    return true;
                case ForegripStyle.Enclosed:
                    chipValue = "Enclosed Grip";
                    tooltip = BuildModTooltip("Enclosed Rear-Swept Brace Foregrip",
                        $"Deep rear-swept thumbhole grip wrap ({weightGrams} g, {poseSource}) delivers balanced vertical pull, rock-steady lateral bracing, and reduced roll & drift.",
                        vanillaRec, usedAsTier: parityOn);
                    return true;
                case ForegripStyle.Angled:
                    chipValue = "Angled Grip";
                    tooltip = BuildModTooltip("Angled / C-Clamp Foregrip (Horizontal + Snap)",
                        $"Cradled wrist angle ({weightGrams} g, {poseSource}) tilts your support-hand leverage toward horizontal yaw stability and crisp tracking, with smoothly milder vertical tilt.",
                        vanillaRec, usedAsTier: parityOn);
                    return true;
                case ForegripStyle.Hybrid:
                    chipValue = "Hybrid Grip";
                    tooltip = BuildModTooltip("Compact Stubby / Hybrid Foregrip",
                        $"Compact semi-angled palm geometry ({weightGrams} g, {poseSource}) balances vertical climb resistance and horizontal stability evenly without strong bias in either direction.",
                        vanillaRec, usedAsTier: parityOn);
                    return true;
                default:
                    chipValue = "Vertical Grip";
                    tooltip = BuildModTooltip("Vertical Control Foregrip (Vertical Climb)",
                        $"Upright palm anchor ({weightGrams} g, {poseSource}) tilts leverage toward straight pull-down against vertical muzzle rise, trading Ergonomics on heavy models.",
                        vanillaRec, usedAsTier: parityOn);
                    return true;
            }
        }

        // 6. Handguards
        if (mod is Handguard)
        {
            int extraCells = Math.Max(0, tpl.ExtraSizeLeft);
            bool hgParity = parityOn && vanillaRec <= -0.1;
            chipValue = extraCells >= 2 ? "Long Rail" : "Handguard";
            tooltip = BuildModTooltip(extraCells >= 2 ? "Extended Handguard (+Inertia & Reach)" : "Handguard (+Front Mass)",
                hgParity
                    ? $"Places {weightGrams} g out along the front end for real rotational inertia, sets forward support-hand reach, and adds mild rail rigidity stability from its tier (scales with BSG Part Stat Influence)."
                    : $"Places {weightGrams} g out along the front end for real rotational inertia and sets forward support-hand reach (longer rails increase leverage).",
                vanillaRec, usedAsTier: hgParity);
            return true;
        }

        // 7. Upper Receivers / Slides
        if (mod is Receiver)
        {
            if (Math.Abs(vanillaRec) < 0.1)
                return false;
            chipValue = "Upper / Slide";
            tooltip = BuildModTooltip("Upper Receiver / Slide (Cycle Smoothness)",
                parityOn
                    ? $"Adds subtle bolt-carrier / slide cycle smoothness and rigidity stability ({weightGrams} g; scales with BSG Part Stat Influence in F12)."
                    : $"Affects weapon weight ({weightGrams} g) and Ergonomics. Pure Sim mode (0% BSG Part Stat Influence) disables upper/slide recoil stat bonuses.",
                vanillaRec, usedAsTier: parityOn);
            return true;
        }

        // 8. Gas blocks (uses exact ClassifyGasblock shared with EftWeaponSynthesizer!)
        if (mod is Gasblock gb)
        {
            GasblockClassification gc = ClassifyGasblock(gb);
            if (gc.IsAdjustable)
            {
                chipValue = "Adj. Gas Block";
                tooltip = BuildModTooltip("Adjustable Gas Block (-Bolt Kick & Chatter)",
                    $"Bleeds excess propellant gas to soften bolt-carrier rearward impact ({weightGrams} g), visibly reducing Stage 2 cyclic horizontal bounce, cheek shock, and full-auto choppiness.",
                    vanillaRec, usedAsTier: parityOn);
            }
            else
            {
                bool hgComboParity = gc.HasHandguardComboSlots && parityOn && vanillaRec <= -0.1;
                chipValue = gc.HasHandguardComboSlots ? "Gas Tube Rail" : "Fixed Gas Block";
                tooltip = BuildModTooltip(gc.HasHandguardComboSlots ? "Gas Tube / Handguard Combo" : "Fixed Gas Block",
                    gc.HasHandguardComboSlots
                        ? $"Acts as a forward handguard rail ({weightGrams} g): adds front-end rotational inertia{(hgComboParity ? " and mild rail rigidity stability (scales with BSG Part Stat Influence)" : "")}, without adjustable gas-bleed."
                        : $"Non-adjustable gas block ({weightGrams} g). Does not bleed excess gas or reduce bolt-carrier bounce in PAR; affects mass and Ergonomics only.",
                    vanillaRec, usedAsTier: hgComboParity);
            }
            return true;
        }

        // 9. Frame-mounted compensators, Bipods, & Front-Rail Tacticals
        if (mod is Mount && vanillaRec <= -5.0 && (search.Contains("compensator") || search.Contains("brake") || search.Contains("компенсатор")))
        {
            chipValue = "Frame Comp";
            tooltip = BuildModTooltip("Frame-Mounted Compensator (Upward Gas Ports)",
                $"Vents barrel gas upward and forward ({weightGrams} g) to drive the muzzle downward and reduce pistol flip.",
                vanillaRec, usedAsTier: parityOn);
            return true;
        }

        if (mod is Bipod)
        {
            chipValue = "Bipod";
            tooltip = BuildModTooltip("Foldable Bipod (Front Mass vs Supported Brace)",
                $"Adds {weightGrams} g of forward cantilever weight when standing offhand, but delivers maximum braced stability when deployed prone or mounted on cover (zero gravity penalty when supported).",
                vanillaRec, usedAsTier: false);
            return true;
        }

        if (mod is TacticalCombo || mod is Flashlight)
        {
            chipValue = mod is Flashlight ? "Flashlight" : "Tactical / Laser";
            tooltip = BuildModTooltip(mod is Flashlight ? "Weapon Light (Front Rail Mass)" : "Aiming Laser / Tactical Device",
                RecoilSettings.DisableVanillaLaserHipfireMagic.Value
                    ? $"Provides a visible/IR point-of-aim dot or illumination without BSG's magical laser hipfire recoil buff ({weightGrams} g). One unit balances normally; stacking extra bulky lights/lasers adds nose-heavy cantilever load and off-axis clutter while standing."
                    : $"Provides illumination/laser dot ({weightGrams} g). Stacking bulky front-rail devices adds standing cantilever weight and off-axis wobble (vanilla laser hipfire bonus is currently enabled in F12).",
                vanillaRec, usedAsTier: false);
            return true;
        }

        return false;
    }

    private static string BuildModTooltip(string roleTitle, string plainDesc, double vanillaRec, bool usedAsTier)
    {
        var sb = new StringBuilder(300);
        sb.Append($"<b><color={HexAccent}>PAR Role: {roleTitle}</color></b>\n");
        sb.Append($"{plainDesc}\n");
        if (Math.Abs(vanillaRec) >= 0.1)
        {
            sb.Append(usedAsTier
                ? $"\n<color={HexMuted}>Vanilla Recoil stat ({vanillaRec:+0.#;-0.#;0}%): used by PAR only as a fine quality/efficiency input for this part's real physical mechanism.</color>"
                : $"\n<color={HexMuted}>Vanilla Recoil stat ({vanillaRec:+0.#;-0.#;0}%): ignored by PAR - this part acts strictly through its real weight/geometry.</color>");
        }
        return sb.ToString();
    }
}
