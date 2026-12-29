using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Maps EFT weapon templates to physical operating-action archetypes, cleanly separated into:
///   1) Vanilla EFT 0.16.9 / SPT 4.1.7 IDs (transferable & verifiable on SPT 5 via --audit-db)
///   2) Optional third-party mod IDs (WTT-Armory, WTT-ContentBackport)
///   3) Universal token + caliber fallback classifier so renamed/new SPT 5 weapons still resolve cleanly.
/// </summary>
internal static class WeaponArchetypeDatabase
{
    private readonly struct ArchetypeEntry
    {
        public readonly ActionType Action;
        public readonly double BoreOffsetInlineM;
        public readonly double BcgMassKg;
        public readonly double BcgHeightOffsetM;
        public readonly double BcgTravelM;
        public readonly bool IsSmoothbore;
        public readonly double RiflingTwistM;
        public readonly StockType DefaultStock;
        public readonly double RefBarrelIn;
        public readonly bool IsIntegrallySuppressed;
        public readonly MuzzleType IntegralMuzzleType;
        public readonly double IntegralMuzzleRecoilPct;
        public readonly bool HasIntegralStock;
        public readonly bool IsBullpup;
        public readonly bool AllowExternalHyperburstScale;

        public ArchetypeEntry(
            ActionType action,
            double boreOffsetInlineM,
            double bcgMassKg,
            double bcgHeightOffsetM,
            double bcgTravelM,
            bool isSmoothbore,
            double riflingTwistM,
            StockType defaultStock,
            double refBarrelIn,
            bool isIntegrallySuppressed = false,
            bool hasIntegralStock = false,
            bool isBullpup = false,
            bool allowExternalHyperburstScale = false,
            MuzzleType integralMuzzleType = MuzzleType.Bare,
            double integralMuzzleRecoilPct = 0.0)
        {
            Action = action;
            BoreOffsetInlineM = boreOffsetInlineM;
            BcgMassKg = bcgMassKg;
            BcgHeightOffsetM = bcgHeightOffsetM;
            BcgTravelM = bcgTravelM;
            IsSmoothbore = isSmoothbore;
            RiflingTwistM = riflingTwistM;
            DefaultStock = defaultStock;
            RefBarrelIn = refBarrelIn;
            IsIntegrallySuppressed = isIntegrallySuppressed;
            IntegralMuzzleType = integralMuzzleType;
            IntegralMuzzleRecoilPct = integralMuzzleRecoilPct;
            HasIntegralStock = hasIntegralStock;
            IsBullpup = isBullpup;
            AllowExternalHyperburstScale = allowExternalHyperburstScale;
        }

        public ArchetypeEntry WithRefBarrel(double refBarrelIn) => new(
            Action, BoreOffsetInlineM, BcgMassKg, BcgHeightOffsetM, BcgTravelM,
            IsSmoothbore, RiflingTwistM, DefaultStock, refBarrelIn,
            IsIntegrallySuppressed, HasIntegralStock, IsBullpup, AllowExternalHyperburstScale,
            IntegralMuzzleType, IntegralMuzzleRecoilPct);

        public ArchetypeEntry WithStock(StockType stock, bool integralStock = false) => new(
            Action, BoreOffsetInlineM, BcgMassKg, BcgHeightOffsetM, BcgTravelM,
            IsSmoothbore, RiflingTwistM, stock, RefBarrelIn,
            IsIntegrallySuppressed, integralStock || HasIntegralStock, IsBullpup, AllowExternalHyperburstScale,
            IntegralMuzzleType, IntegralMuzzleRecoilPct);

        public ArchetypeEntry WithBullpup(double? refBarrelIn = null) => new(
            Action, BoreOffsetInlineM, BcgMassKg, BcgHeightOffsetM, BcgTravelM,
            IsSmoothbore, RiflingTwistM, DefaultStock, refBarrelIn ?? RefBarrelIn,
            IsIntegrallySuppressed, HasIntegralStock, isBullpup: true, AllowExternalHyperburstScale,
            IntegralMuzzleType, IntegralMuzzleRecoilPct);
    }

    // Reusable templates for major real-world firearm families
    // Note: AR-15 DI includes H1 buffer mass (~0.43kg total reciprocating mass, coaxial 0mm lever);
    // AK BCG height offset uses realistic bolt-carrier CoM (~6mm above bore, not piston rod tip +15mm);
    // Pistol BoreOffsetInlineM stores true bore-over-web height (PhysicsSynthesizer adds +26mm wrist pivot when unstocked).
    private static readonly ArchetypeEntry Ar15Di = new(ActionType.DirectImpingement, 0.019, 0.43, 0.000, 0.095, false, 0.178, StockType.Inline, 16.0);
    private static readonly ArchetypeEntry Ar10Di = new(ActionType.DirectImpingement, 0.020, 0.56, 0.000, 0.115, false, 0.254, StockType.Inline, 18.0);
    private static readonly ArchetypeEntry ShortPiston556 = new(ActionType.ShortStrokePiston, 0.020, 0.40, 0.005, 0.092, false, 0.178, StockType.Inline, 16.0);
    private static readonly ArchetypeEntry ShortPiston308 = new(ActionType.ShortStrokePiston, 0.021, 0.54, 0.006, 0.112, false, 0.254, StockType.Inline, 16.0);
    private static readonly ArchetypeEntry ShortPiston762x54 = new(ActionType.ShortStrokePiston, 0.021, 0.52, 0.007, 0.115, false, 0.240, StockType.DropComb, 20.0);
    private static readonly ArchetypeEntry Ak545 = new(ActionType.LongStrokePiston, 0.020, 0.47, 0.006, 0.112, false, 0.200, StockType.DropComb, 16.3);
    private static readonly ArchetypeEntry Ak762 = new(ActionType.LongStrokePiston, 0.022, 0.51, 0.006, 0.115, false, 0.240, StockType.DropComb, 16.3);
    private static readonly ArchetypeEntry AkInline = new(ActionType.LongStrokePiston, 0.020, 0.47, 0.006, 0.112, false, 0.200, StockType.Inline, 16.3);
    private static readonly ArchetypeEntry Ak762Inline = new(ActionType.LongStrokePiston, 0.021, 0.51, 0.006, 0.115, false, 0.240, StockType.Inline, 16.3);
    private static readonly ArchetypeEntry BalancedRifle = new(ActionType.BalancedAction, 0.019, 0.44, 0.004, 0.105, false, 0.200, StockType.Inline, 16.5);
    private static readonly ArchetypeEntry Val9x39 = new(ActionType.LongStrokePiston, 0.017, 0.34, 0.005, 0.085, false, 0.210, StockType.WireOrFolding, 7.9);
    private static readonly ArchetypeEntry LmgLongPiston = new(ActionType.LongStrokePiston, 0.022, 0.72, 0.007, 0.130, false, 0.240, StockType.DropComb, 22.0);
    private static readonly ArchetypeEntry LmgIntermediatePiston = new(ActionType.LongStrokePiston, 0.020, 0.48, 0.006, 0.108, false, 0.178, StockType.DropComb, 18.5);
    private static readonly ArchetypeEntry Ash12ShortRecoil = new(ActionType.ShortRecoilBarrel, 0.020, 0.62, 0.004, 0.100, false, 0.250, StockType.Inline, 13.0, isBullpup: true);
    private static readonly ArchetypeEntry Ak50LongPiston = new(ActionType.LongStrokePiston, 0.022, 1.35, 0.008, 0.165, false, 0.381, StockType.Inline, 24.0);
    private static readonly ArchetypeEntry AmrShortRecoil = new(ActionType.ShortRecoilBarrel, 0.022, 1.65, 0.005, 0.150, false, 0.381, StockType.Inline, 29.0, hasIntegralStock: true);
    private static readonly ArchetypeEntry RollerSmg = new(ActionType.DelayedBlowback, 0.019, 0.42, 0.005, 0.080, false, 0.250, StockType.Inline, 8.9);
    private static readonly ArchetypeEntry BlowbackSmg = new(ActionType.StraightBlowback, 0.018, 0.54, 0.004, 0.088, false, 0.250, StockType.WireOrFolding, 8.9);
    private static readonly ArchetypeEntry ShortPistonSmg = new(ActionType.ShortStrokePiston, 0.018, 0.34, 0.004, 0.078, false, 0.250, StockType.Inline, 8.0);
    private static readonly ArchetypeEntry P90Bullpup = new(ActionType.StraightBlowback, 0.016, 0.34, 0.002, 0.080, false, 0.229, StockType.Inline, 10.4, isBullpup: true);
    private static readonly ArchetypeEntry VectorSuperV = new(ActionType.RedirectedBolt, 0.007, 0.38, -0.015, 0.065, false, 0.406, StockType.Inline, 5.5);
    private static readonly ArchetypeEntry BoltRifle = new(ActionType.BoltAction, 0.021, 0.0, 0.0, 0.0, false, 0.254, StockType.DropComb, 20.0);
    private static readonly ArchetypeEntry PrecisionBoltRifle = new(ActionType.BoltAction, 0.020, 0.0, 0.0, 0.0, false, 0.254, StockType.Inline, 24.0);
    private static readonly ArchetypeEntry ShotgunPump = new(ActionType.BoltAction, 0.023, 0.0, 0.0, 0.0, true, 0.0, StockType.DropComb, 18.5);
    private static readonly ArchetypeEntry ShotgunSemi = new(ActionType.LongStrokePiston, 0.022, 0.58, 0.007, 0.125, true, 0.0, StockType.DropComb, 18.5);
    private static readonly ArchetypeEntry ShotgunAuto = new(ActionType.LongStrokePiston, 0.020, 0.78, 0.005, 0.140, true, 0.0, StockType.Inline, 18.0);
    private static readonly ArchetypeEntry ShotgunConstantRecoil = new(ActionType.ConstantRecoil, 0.020, 0.78, 0.005, 0.155, true, 0.0, StockType.Inline, 18.0);
    private static readonly ArchetypeEntry PistolLowBore = new(ActionType.PistolTiltBarrel, 0.020, 0.33, 0.002, 0.052, false, 0.250, StockType.FoldedOrNone, 4.5);
    private static readonly ArchetypeEntry PistolTilt = new(ActionType.PistolTiltBarrel, 0.026, 0.35, 0.003, 0.052, false, 0.250, StockType.FoldedOrNone, 4.5);
    private static readonly ArchetypeEntry PistolTilt45 = new(ActionType.PistolTiltBarrel, 0.026, 0.38, 0.003, 0.054, false, 0.406, StockType.FoldedOrNone, 5.0);
    private static readonly ArchetypeEntry PistolDelayed = new(ActionType.DelayedBlowback, 0.021, 0.22, 0.002, 0.048, false, 0.229, StockType.FoldedOrNone, 4.8);
    private static readonly ArchetypeEntry PistolBlowback = new(ActionType.StraightBlowback, 0.024, 0.26, 0.003, 0.048, false, 0.240, StockType.FoldedOrNone, 3.8);
    private static readonly ArchetypeEntry PistolGas = new(ActionType.ShortStrokePiston, 0.032, 0.48, 0.004, 0.068, false, 0.480, StockType.FoldedOrNone, 6.0);
    private static readonly ArchetypeEntry LowBoreRevolver = new(ActionType.BoltAction, 0.014, 0.0, 0.0, 0.0, false, 0.400, StockType.FoldedOrNone, 5.0);
    private static readonly ArchetypeEntry StandardRevolver = new(ActionType.BoltAction, 0.028, 0.0, 0.0, 0.0, false, 0.400, StockType.FoldedOrNone, 4.5);

    // Special / non-firearm bypass IDs (stationary HMGs, grenade launchers, flares, rockets, toy gun)
    private static readonly HashSet<string> BypassTemplateIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "5d52cc5ba4b9367408500062", // AGS-30 stationary
        "5cdeb229d7f00c000e7ce174", // NSV Utyos stationary
        "5e81ebcd8e146c7080625e15", // FN40GL
        "6275303a9f372d6ea97f9ec7", // MSGL
        "639af924d0446708ee62294e", // FN40GL RU
        "639c3fbbd0446708ee622ee9", // FN40GL
        "676bf44c5539167c3603e869", // RShG-2 rocket launcher
        "620109578d82e67e7911abf2", // SP-81 signal pistol
        "66015072e9f84d5680039678", // Blicky toy gun
        "5ae083b25acfc4001a5fc702", // Master Hand
    };

    // =========================================================================
    // 1. VANILLA EFT 0.16.9 / SPT 4.1.7 CURATED ARCHETYPE TABLE
    // =========================================================================
    private static readonly Dictionary<string, ArchetypeEntry> VanillaByTemplateId = new(StringComparer.OrdinalIgnoreCase)
    {
        // --- AR-15 / DI rifles ---
        ["5447a9cd4bdc2dbd208b4567"] = Ar15Di, // M4A1
        ["5c07c60e0db834002330051f"] = Ar15Di, // ADAR 2-15
        ["5d43021ca4b9362eab4b5e25"] = Ar15Di, // TX-15 DML
        ["606587252535c57a13424cfd"] = new(ActionType.DirectImpingement, 0.019, 0.48, 0.000, 0.105, false, 0.240, StockType.Inline, 16.0), // Mk47 Mutant
        ["6895bb82c4519957df062f82"] = Ar15Di, // Radian Model 1
        ["5a367e5dc4a282000e49738f"] = Ar10Di, // RSASS
        ["5df8ce05b11454561e39243b"] = Ar10Di, // SR-25
        ["5fc22d7c187fea44d52eda44"] = new(ActionType.ShortStrokePiston, 0.021, 0.68, 0.005, 0.135, false, 0.254, StockType.Inline, 24.0), // Mk-18 Mjolnir .338

        // --- Short-Stroke Piston Rifles & Carbines ---
        ["5bb2475ed4351e00853264e3"] = ShortPiston556, // HK 416A5
        ["6176aca650224f204c1da3fb"] = ShortPiston308, // HK G28
        ["5fbcc1d9016cce60e8341ab3"] = new(ActionType.ShortStrokePiston, 0.019, 0.36, 0.005, 0.090, false, 0.127, StockType.Inline, 9.0), // SIG MCX .300
        ["65290f395ae2ae97b80fdf2d"] = ShortPiston308.WithRefBarrel(13.0), // SIG MCX-SPEAR 6.8
        ["6184055050224f204c1da540"] = ShortPiston556, // SCAR-L
        ["618428466ef05c2ce828f218"] = ShortPiston556, // SCAR-L FDE
        ["6165ac306ef05c2ce828ef74"] = ShortPiston308, // SCAR-H FDE
        ["6183afd850224f204c1da514"] = ShortPiston308, // SCAR-H
        ["676176d362e0497044079f4c"] = ShortPiston308, // SCAR-H X-17
        ["5c488a752e221602b412af63"] = ShortPiston556.WithBullpup(16.0), // MDR 5.56
        ["5dcbd56fdbd3d91b3e5468d5"] = ShortPiston308.WithBullpup(16.0), // MDR 7.62
        ["623063e994fc3f7b302a9696"] = new(ActionType.ShortStrokePiston, 0.021, 0.42, 0.006, 0.095, false, 0.178, StockType.WireOrFolding, 18.9), // HK G36 (polymer folding stock + elevated piston bore)
        ["62e7c4fba689e8c9c50dfc38"] = ShortPiston556.WithBullpup(20.0), // AUG A1
        ["63171672192e68c5460cebc5"] = ShortPiston556.WithBullpup(16.0), // AUG A3
        ["6718817435e3cfd9550d2c27"] = ShortPiston556.WithBullpup(16.0), // AUG A3 Black
        ["5b0bbe4e5acfc40dc528a72d"] = ShortPiston308, // SA-58 / FAL
        ["5f2a9575926fd9352339381f"] = ShortPiston308.WithBullpup(18.0), // RFB
        ["574d967124597745970e7c94"] = new(ActionType.ShortStrokePiston, 0.023, 0.45, 0.007, 0.105, false, 0.240, StockType.DropComb, 20.5), // SKS
        ["587e02ff24597743df3deaeb"] = new(ActionType.ShortStrokePiston, 0.023, 0.45, 0.007, 0.105, false, 0.240, StockType.DropComb, 20.5), // OP-SKS
        ["5c46fbd72e2216398b5a8c9c"] = ShortPiston762x54, // SVDS
        ["6410733d5dd49d77bd07847e"] = ShortPiston762x54, // AVT-40
        ["643ea5b23db6f9f57107d9fd"] = ShortPiston762x54, // SVT-40
        ["5aafa857e5b5b00018480968"] = ShortPiston308.WithStock(StockType.DropComb), // M1A (default SOCOM16 drop-comb stock)
        ["5cadfbf7ae92152ac412eeef"] = Ash12ShortRecoil, // ASh-12 (bullpup)

        // --- Long-Stroke Piston Rifles (AK / VAL / Vepr / LMG / AK-50) ---
        ["5644bd2b4bdc2d3b4c8b4572"] = Ak545, // AK-74N
        ["57dc2fa62459775949412633"] = Ak545.WithRefBarrel(8.1), // AKS-74U
        ["583990e32459771419544dd2"] = Ak545.WithRefBarrel(8.1), // AKS-74UN
        ["5839a40f24597726f856b511"] = Ak545.WithRefBarrel(8.1), // AKS-74UB
        ["5ab8e9fcd8ce870019439434"] = Ak545, // AKS-74N
        ["5bf3e03b0db834001d2c4a9c"] = Ak545, // AK-74
        ["5bf3e0490db83400196199af"] = Ak545, // AKS-74
        ["5ac4cd105acfc40016339859"] = AkInline, // AK-74M
        ["5ac66cb05acfc40198510a10"] = AkInline, // AK-101
        ["5ac66d015acfc400180ae6e4"] = AkInline.WithRefBarrel(12.4), // AK-102
        ["5ac66d9b5acfc4001633997a"] = AkInline.WithRefBarrel(12.4), // AK-105
        ["6499849fc93611967b034949"] = AkInline, // AK-12
        ["628b5638ad252a16da6dd245"] = AkInline, // SAG AK-545
        ["628b9c37a733087d0d7fe84b"] = AkInline.WithRefBarrel(12.4), // SAG AK-545 Short
        ["5beed0f50db834001c062b12"] = AkInline, // RPK-16
        ["59d6088586f774275f37482f"] = Ak762, // AKM
        ["59e6152586f77473dc057aa1"] = Ak762, // VPO-136
        ["59e6687d86f77411d949b251"] = Ak762, // VPO-209
        ["59ff346386f77477562ff5e2"] = Ak762, // AKMS
        ["5a0ec13bfcdbcb00165aa685"] = Ak762, // AKMN
        ["5abcbc27d8ce8700182eceeb"] = Ak762, // AKMSN
        ["5ac66d2e5acfc43b321d4b53"] = Ak762Inline, // AK-103 (inline polymer folder)
        ["5ac66d725acfc43b321d4b60"] = Ak762Inline.WithRefBarrel(12.4), // AK-104
        ["628a60ae6b1d481ff772e9c8"] = Ak762Inline.WithRefBarrel(16.0), // RD-704
        ["5c501a4d2e221602b412b540"] = Ak762, // VPO-101 Hunter
        ["674d6121c09f69dfb201a888"] = new(ActionType.LongStrokePiston, 0.020, 0.47, 0.006, 0.112, false, 0.200, StockType.Inline, 8.5, isIntegrallySuppressed: true), // Velociraptor .300
        ["57c44b372459772d2b39b8ce"] = Val9x39, // AS VAL (wire folding stock)
        ["57838ad32459774a17445cd2"] = Val9x39.WithStock(StockType.DropComb), // VSS Vintorez (solid wood thumbhole stock)
        ["651450ce0e00edc794068371"] = Val9x39, // SR-3M
        ["644674a13d52156624001fbc"] = Val9x39, // 9A-91
        ["645e0c6b3b381ede770e1cc9"] = Val9x39.WithStock(StockType.DropComb), // VSK-94 (solid polymer stock)
        ["67d0576f29f580ebc10efd08"] = Ak50LongPiston, // AK-50 .50 BMG
        ["64637076203536ad5600c990"] = LmgLongPiston, // PKM
        ["64ca3d3954fc657e230529cc"] = LmgLongPiston, // PKP
        ["657857faeff4c850222dff1b"] = LmgLongPiston, // PKTM
        ["6513ef33e06849f06c0957ca"] = LmgIntermediatePiston, // RPD (7.62x39)
        ["65268d8ecb944ff1e90ea385"] = LmgIntermediatePiston, // RPDN (7.62x39)
        ["65fb023261d5829b2d090755"] = LmgLongPiston, // M60E4
        ["661ceb1b9311543c7104149b"] = LmgLongPiston, // M60E6
        ["661cec09b2c6356b4d0c7a36"] = LmgLongPiston, // M60E6 FDE

        // --- SMGs ---
        ["5926bb2186f7744b1c6c6e60"] = RollerSmg, // MP5
        ["5d2f0d8048f0356c925bc3b0"] = RollerSmg.WithRefBarrel(4.5), // MP5K-N
        ["58948c8e86f77409493f7266"] = ShortPistonSmg, // SIG MPX
        ["5ba26383d4351e00334c93d9"] = ShortPistonSmg, // MP7A1
        ["5bd70322209c4d00d7167b8f"] = ShortPistonSmg, // MP7A2
        ["62e14904c2699c0ec93adc47"] = ShortPistonSmg.WithRefBarrel(6.1).WithStock(StockType.WireOrFolding), // SR-2M Veresk
        ["5fb64bc92b1b027b1f50bcf2"] = VectorSuperV, // KRISS Vector .45
        ["5fc3f2d5900b1d5091531e57"] = new(ActionType.RedirectedBolt, 0.007, 0.36, -0.015, 0.065, false, 0.250, StockType.Inline, 5.5), // KRISS Vector 9x19
        ["5de7bd7bfd6b4e6e2276dc25"] = RollerSmg.WithRefBarrel(5.1), // MP9-N
        ["5e00903ae9dc277128008b87"] = RollerSmg.WithRefBarrel(5.1), // MP9
        ["5cc82d76e24e8d00134b4b83"] = P90Bullpup, // P90
        ["59984ab886f7743e98271174"] = BlowbackSmg, // PP-19 Vityaz
        ["59f9cabd86f7743a10721f46"] = BlowbackSmg.WithRefBarrel(14.5), // Saiga-9
        ["5fc3e272f8b6a877a729eac5"] = BlowbackSmg.WithRefBarrel(8.0), // UMP .45
        ["60339954d62c9b14ed777c06"] = new(ActionType.StraightBlowback, 0.018, 0.44, 0.000, 0.085, false, 0.250, StockType.Inline, 10.5), // STM-9
        ["57d14d2524597714373db789"] = BlowbackSmg.WithRefBarrel(4.7), // Kedr
        ["57f3c6bd24597738e730fa2f"] = BlowbackSmg.WithRefBarrel(4.7), // Kedr-B
        ["57f4c844245977379d5c14d1"] = BlowbackSmg.WithRefBarrel(4.7), // Klin
        ["5ea03f7400685063ec28bfa8"] = new(ActionType.StraightBlowback, 0.018, 0.54, 0.004, 0.105, false, 0.240, StockType.DropComb, 10.6, integralMuzzleType: MuzzleType.Compensator, integralMuzzleRecoilPct: -7.0), // PPSh-41 (high-comb inline wood stock + integral slanted shroud compensator)
        ["6680304edadb7aa61d00cef0"] = BlowbackSmg.WithRefBarrel(4.5), // UZI PRO Pistol
        ["668e71a8dadf42204c032ce1"] = BlowbackSmg.WithRefBarrel(4.5), // UZI PRO SMG
        ["66992b349950f5f4cd06029f"] = BlowbackSmg.WithRefBarrel(10.2), // UZI

        // --- Shotguns (Smoothbore) ---
        ["54491c4f4bdc2db1078b4568"] = ShotgunPump, // MP-133
        ["5a7828548dc32e5a9c28b516"] = ShotgunPump, // M870
        ["5e870397991fd70db46995c8"] = ShotgunPump, // 590A1
        ["5e848cc2988a8701445df1e8"] = ShotgunPump, // KS-23M
        ["5a38e6bac4a2826c6e06d79b"] = ShotgunPump.WithRefBarrel(11.6), // TOZ-106
        ["5580223e4bdc2d1c128b457f"] = new(ActionType.BoltAction, 0.023, 0.0, 0.0, 0.0, true, 0.0, StockType.DropComb, 18.5, hasIntegralStock: true), // MP-43-1C
        ["64748cb8de82c85eaf0a273a"] = new(ActionType.BoltAction, 0.026, 0.0, 0.0, 0.0, true, 0.0, StockType.FoldedOrNone, 12.0), // Sawed-off MP-43
        ["60db29ce99594040e04c4a27"] = ShotgunPump, // MTs-255 revolver shotgun
        ["56dee2bdd2720bc8328b4567"] = ShotgunSemi, // MP-153
        ["606dae0ab0e443224b421bb7"] = ShotgunSemi, // MP-155
        ["6259b864ebedf17603599e88"] = ShotgunSemi, // Benelli M3
        ["576165642459773c7a400233"] = ShotgunSemi, // Saiga-12K
        ["674fe9a75e51f1c47c04ec23"] = ShotgunAuto, // Saiga-12K FA
        ["66ffa9b66e19cc902401c5e8"] = ShotgunConstantRecoil, // AA-12 Gen 1 (API constant-recoil)
        ["67124dcfa3541f2a1f0e788b"] = ShotgunConstantRecoil, // AA-12 Gen 2 (API constant-recoil)

        // --- Bolt-action & Single-Shot Rifles ---
        ["55801eed4bdc2d89578b4588"] = BoltRifle, // SV-98
        ["588892092459774ac91d4b11"] = PrecisionBoltRifle, // DVL-10
        ["5ae08f0a5acfc408fb1398a1"] = BoltRifle, // Mosin Sniper
        ["5bfd297f0db834001a669119"] = BoltRifle, // Mosin Infantry
        ["5bfea6e90db834001b7347f3"] = BoltRifle, // M700
        ["5de652c31b7e3716273428be"] = BoltRifle, // VPO-215
        ["5df24cf80dee1b22f862e9bc"] = PrecisionBoltRifle, // T-5000M
        ["627e14b21713922ded6f2c15"] = PrecisionBoltRifle.WithRefBarrel(27.0), // AXMC
        ["673cab3e03c6a20581028bc1"] = PrecisionBoltRifle.WithRefBarrel(27.0), // TRG M10
        ["61f7c9e189e6fb1a5e3ea78d"] = BoltRifle, // MP-18 single-shot break action

        // --- Pistols & Revolvers (all vanilla pistols explicitly covered) ---
        ["5a7ae0c351dfba0017554310"] = PistolLowBore, // Glock 17
        ["5b1fa9b25acfc40018633c01"] = PistolLowBore, // Glock 18C (1200 RPM)
        ["63088377b5cd696784087147"] = PistolLowBore, // Glock 19X
        ["602a9740da11d6478d5a06dc"] = PistolLowBore, // PL-15
        ["576a581d2459771e7b1bc4f1"] = PistolLowBore, // MP-443 Grach
        ["5d3eb3b0a4b93615055e84d2"] = PistolDelayed, // FN 5-7 (lever-delayed blowback, light polymer-shrouded slide)
        ["5d67abc1a4b93614ec50137f"] = PistolDelayed, // FN 5-7 FDE
        ["59f98b4986f7746f546d2cef"] = PistolLowBore, // SR-1MP Gyurza
        ["5cadc190ae921500103bb3b6"] = new(ActionType.PistolTiltBarrel, 0.023, 0.34, 0.002, 0.052, false, 0.250, StockType.FoldedOrNone, 4.9), // Beretta M9A3
        ["56d59856d2720bd8418b456a"] = new(ActionType.PistolTiltBarrel, 0.028, 0.36, 0.003, 0.052, false, 0.250, StockType.FoldedOrNone, 4.4), // SIG P226R
        ["571a12c42459771f627b58a0"] = new(ActionType.PistolTiltBarrel, 0.025, 0.28, 0.003, 0.050, false, 0.240, StockType.FoldedOrNone, 4.6), // TT
        ["5b3b713c5acfc4330140bd8d"] = new(ActionType.PistolTiltBarrel, 0.025, 0.28, 0.003, 0.050, false, 0.240, StockType.FoldedOrNone, 4.6), // TT Gold
        ["5e81c3cbac2bb513793cdc75"] = PistolTilt45, // M1911A1
        ["5f36a0e5fbf956000b716b65"] = PistolTilt45, // M45A1
        ["6193a720f8ee7e52e42109ed"] = PistolTilt45, // HK USP .45
        ["5448bd6b4bdc2dfc2f8b4569"] = PistolBlowback, // PM
        ["579204f224597773d619e051"] = PistolBlowback, // PM(t)
        ["56e0598dd2720bb5668b45a6"] = PistolBlowback, // PB
        ["5a17f98cfcdbcb0980087290"] = PistolBlowback.WithRefBarrel(5.5), // APS
        ["5abccb7dd8ce87001773e277"] = PistolBlowback.WithRefBarrel(5.5), // APB
        ["61a4c8884f95bc3b2c5dc96f"] = LowBoreRevolver, // Chiappa Rhino 50DS
        ["624c2e8614da335f1e034d8c"] = LowBoreRevolver.WithRefBarrel(2.0), // Chiappa Rhino 200DS
        ["633ec7c2a6918cb895019c6c"] = LowBoreRevolver, // RSh-12 12.7x55
        ["668fe5a998b5ad715703ddd6"] = PistolGas, // Desert Eagle Mk XIX
        ["669fa39b48fc9f8db6035a0c"] = PistolGas, // Desert Eagle L6
        ["669fa3d876116c89840b1217"] = PistolGas, // Desert Eagle L6 Black
        ["669fa3f88abd2662d80eee77"] = PistolGas, // Desert Eagle L5 .50
        ["669fa409933e898cce0c2166"] = PistolGas, // Desert Eagle L5 .357
    };

    // =========================================================================
    // 2. JSON OVERRIDES (overrides/00-base.json + user/mod overrides/*.json)
    //    Third-party mod weapons & custom overrides live in PartRuleRegistry.Current.Weapons!
    // =========================================================================

    public static bool ShouldBypassToVanilla(WeaponTemplate? template, bool isUnderbarrel)
    {
        if (isUnderbarrel || template == null)
            return true;

        if (template.IsStationaryWeapon || template.IsFlareGun || template.IsOneoff || template.IsGrenadeLauncher
            || template is RocketLauncherTemplate || template is GrenadeLauncherTemplate)
            return true;

        string id = template._id;
        if (!string.IsNullOrEmpty(id))
        {
            if (PartRuleRegistry.Current.TryGetWeaponOverride(id, out WeaponArchetypeOverride wOvr) && wOvr.BypassToVanilla == true)
                return true;
            if (BypassTemplateIds.Contains(id))
                return true;
        }

        string wc = template.weapClass ?? string.Empty;
        if (wc.Equals("grenadeLauncher", StringComparison.OrdinalIgnoreCase)
            || wc.Equals("specialWeapon", StringComparison.OrdinalIgnoreCase))
            return true;

        string cal = template.ammoCaliber ?? string.Empty;
        if (cal.IndexOf("40x46", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("40mm", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("30x29", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("26x75", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("725", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        return false;
    }

    public static WeaponArchetype Resolve(WeaponTemplate? template)
    {
        if (template == null)
            return BuildFallback(null);

        string id = template._id;
        string wc = template.weapClass ?? string.Empty;
        bool isPistol = wc.Equals("pistol", StringComparison.OrdinalIgnoreCase)
            || wc.Equals("revolver", StringComparison.OrdinalIgnoreCase);
        double rawRpm = SafeMath.FiniteClamp(template.bFirerate > 0 ? template.bFirerate : 600, 20, 2000, 600);
        // EFT sets bFirerate = 30 on semi-auto pistols; normalize to >= 300 RPM so [Synth] logs stay realistic.
        double rpm = isPistol ? Math.Max(rawRpm, 300.0) : rawRpm;
        string name = GetLocalizedName(template);

        WeaponArchetype resolved;
        if (!string.IsNullOrEmpty(id) && VanillaByTemplateId.TryGetValue(id, out ArchetypeEntry e))
        {
            resolved = new WeaponArchetype
            {
                Name = name,
                Action = e.Action,
                Rpm = rpm,
                IsPistol = isPistol,
                BoreOffsetInlineM = e.BoreOffsetInlineM,
                BcgMassKg = e.BcgMassKg,
                BcgHeightOffsetM = e.BcgHeightOffsetM,
                BcgTravelM = e.BcgTravelM,
                IsSmoothbore = e.IsSmoothbore,
                RiflingTwistM = e.RiflingTwistM,
                DefaultStockType = e.DefaultStock,
                RefBarrelLengthIn = e.RefBarrelIn,
                IsIntegrallySuppressed = e.IsIntegrallySuppressed,
                IntegralMuzzleType = e.IntegralMuzzleType,
                IntegralMuzzleRecoilPct = e.IntegralMuzzleRecoilPct,
                HasIntegralStock = e.HasIntegralStock,
                IsBullpup = e.IsBullpup,
                AllowExternalHyperburstScale = e.AllowExternalHyperburstScale,
                IsFallbackArchetype = false,
            };
        }
        else if (isPistol)
        {
            string fullLoc = GetFullLocalizedName(template);
            string search = (name + " " + fullLoc + " " + (template._name ?? "")).ToLowerInvariant();
            bool isRevolver = template is RevolverTemplate
                || wc.Equals("revolver", StringComparison.OrdinalIgnoreCase)
                || search.Contains("revolver")
                || (template.ReloadMode == Weapon.EReloadMode.InternalMagazine && HasFireMode(template, Weapon.EFireMode.doubleaction));

            ArchetypeEntry pe;
            if (isRevolver)
            {
                bool isLowBoreRevolver = search.Contains("rhino") || search.Contains("mateba") || search.Contains("rsh");
                pe = isLowBoreRevolver ? LowBoreRevolver : StandardRevolver;
            }
            else
            {
                bool looksBlowback = PartClassificationRules.ContainsToken(search, "pmm")
                    || search.Contains("hi-point") || search.Contains("hipoint") || search.Contains("makarov");
                pe = looksBlowback ? PistolBlowback : PistolTilt;
            }

            resolved = new WeaponArchetype
            {
                Name = name,
                Action = pe.Action,
                Rpm = rpm,
                IsPistol = true,
                BoreOffsetInlineM = pe.BoreOffsetInlineM,
                BcgMassKg = pe.BcgMassKg,
                BcgHeightOffsetM = pe.BcgHeightOffsetM,
                BcgTravelM = pe.BcgTravelM,
                IsSmoothbore = false,
                RiflingTwistM = pe.RiflingTwistM,
                DefaultStockType = StockType.FoldedOrNone,
                RefBarrelLengthIn = pe.RefBarrelIn,
                IsFallbackArchetype = true,
            };
        }
        else
        {
            resolved = BuildFallback(template);
        }

        // JSON overrides (00-base.jsonc + overrides/*.jsonc) merge field-by-field onto the resolved
        // vanilla or class-fallback archetype so partial overrides never clobber unspecified fields.
        if (!string.IsNullOrEmpty(id) && PartRuleRegistry.Current.TryGetWeaponOverride(id, out WeaponArchetypeOverride wOvr))
        {
            if (wOvr.Action.HasValue)
            {
                resolved.Action = wOvr.Action.Value;
                if (wOvr.Action.Value == ActionType.BoltAction && !wOvr.BcgMassKg.HasValue)
                {
                    resolved.BcgMassKg = 0.0;
                    resolved.BcgHeightOffsetM = 0.0;
                    resolved.BcgTravelM = 0.0;
                }
            }
            if (wOvr.BoreOffsetInlineM.HasValue) resolved.BoreOffsetInlineM = wOvr.BoreOffsetInlineM.Value;
            if (wOvr.BcgMassKg.HasValue) resolved.BcgMassKg = wOvr.BcgMassKg.Value;
            if (wOvr.BcgHeightOffsetM.HasValue) resolved.BcgHeightOffsetM = wOvr.BcgHeightOffsetM.Value;
            if (wOvr.BcgTravelM.HasValue) resolved.BcgTravelM = wOvr.BcgTravelM.Value;
            if (wOvr.IsSmoothbore.HasValue)
            {
                resolved.IsSmoothbore = wOvr.IsSmoothbore.Value;
                if (wOvr.IsSmoothbore.Value && !wOvr.RiflingTwistM.HasValue)
                    resolved.RiflingTwistM = 0.0;
            }
            if (wOvr.RiflingTwistM.HasValue) resolved.RiflingTwistM = wOvr.RiflingTwistM.Value;
            if (wOvr.DefaultStock.HasValue) resolved.DefaultStockType = wOvr.DefaultStock.Value;
            if (wOvr.RefBarrelIn.HasValue) resolved.RefBarrelLengthIn = wOvr.RefBarrelIn.Value;
            if (wOvr.IsIntegrallySuppressed.HasValue) resolved.IsIntegrallySuppressed = wOvr.IsIntegrallySuppressed.Value;
            if (wOvr.IntegralMuzzleType.HasValue) resolved.IntegralMuzzleType = wOvr.IntegralMuzzleType.Value;
            if (wOvr.IntegralMuzzleRecoilPct.HasValue) resolved.IntegralMuzzleRecoilPct = wOvr.IntegralMuzzleRecoilPct.Value;
            if (wOvr.HasIntegralStock.HasValue) resolved.HasIntegralStock = wOvr.HasIntegralStock.Value;
            if (wOvr.IsBullpup.HasValue) resolved.IsBullpup = wOvr.IsBullpup.Value;
            if (wOvr.AllowExternalHyperburstScale.HasValue) resolved.AllowExternalHyperburstScale = wOvr.AllowExternalHyperburstScale.Value;
            resolved.IsFallbackArchetype = false;
        }

        return resolved;
    }

    private static WeaponArchetype BuildFallback(WeaponTemplate? template)
    {
        string wc = template?.weapClass ?? string.Empty;
        string cal = template?.ammoCaliber ?? string.Empty;
        string name = template != null ? GetLocalizedName(template) : "Modded Weapon";
        string fullLoc = template != null ? GetFullLocalizedName(template) : string.Empty;
        string search = (name + " " + fullLoc + " " + (template?._name ?? "")).ToLowerInvariant();
        double rpm = template != null && template.bFirerate > 0 ? SafeMath.Clamp(template.bFirerate, 20, 2000) : 650.0;
        bool bolt = template != null && template.BoltAction;

        bool isShotgun = wc.Equals("shotgun", StringComparison.OrdinalIgnoreCase)
            || cal.IndexOf("12g", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("20g", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("23x75", StringComparison.OrdinalIgnoreCase) >= 0;

        bool looksBullpup = PartClassificationRules.ContainsToken(search, "aug")
            || PartClassificationRules.ContainsToken(search, "mdr")
            || PartClassificationRules.ContainsToken(search, "rfb")
            || search.Contains("ash-12") || search.Contains("ash12")
            || PartClassificationRules.ContainsToken(search, "p90")
            || search.Contains("tavor") || PartClassificationRules.ContainsToken(search, "x95")
            || search.Contains("f2000") || search.Contains("groza") || search.Contains("vhs");

        bool looksPistolCaliber = cal.IndexOf("9x19", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("9x18", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("9x21", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("1143", StringComparison.OrdinalIgnoreCase) >= 0;

        ArchetypeEntry e;
        if (bolt || wc.Equals("sniperRifle", StringComparison.OrdinalIgnoreCase))
        {
            e = (search.Contains("axmc") || search.Contains("trg") || search.Contains("t-5000")
                || search.Contains("m200") || search.Contains("dvl") || search.Contains("surgeon") || search.Contains("msr"))
                ? PrecisionBoltRifle
                : BoltRifle;
        }
        else if (isShotgun)
        {
            bool hasFullAuto = HasFireMode(template, Weapon.EFireMode.fullauto);
            bool looksPumpOrBreak = template is RevolverTemplate
                || PartClassificationRules.ContainsToken(search, "pump")
                || PartClassificationRules.ContainsToken(search, "870")
                || PartClassificationRules.ContainsToken(search, "590")
                || PartClassificationRules.ContainsToken(search, "133")
                || PartClassificationRules.ContainsToken(search, "ks23")
                || PartClassificationRules.ContainsToken(search, "ks-23")
                || PartClassificationRules.ContainsToken(search, "mp43")
                || PartClassificationRules.ContainsToken(search, "mp-43")
                || PartClassificationRules.ContainsToken(search, "toz")
                || PartClassificationRules.ContainsToken(search, "double")
                || search.Contains("serbu") || search.Contains("shorty");
            bool looksSemi = HasFireMode(template, Weapon.EFireMode.single)
                || HasFireMode(template, Weapon.EFireMode.semiauto)
                || search.Contains("auto-5") || search.Contains("auto5");
            bool extMag = template != null && template.ReloadMode == Weapon.EReloadMode.ExternalMagazine;

            if (search.Contains("aa-12") || search.Contains("aa12"))
                e = ShotgunConstantRecoil;
            else if (search.Contains("auto-5") || search.Contains("auto5"))
                e = new(ActionType.ShortRecoilBarrel, 0.022, 0.58, 0.007, 0.125, true, 0.0, StockType.DropComb, 18.5);
            else if (hasFullAuto)
                e = ShotgunAuto;
            else if (!looksPumpOrBreak && (extMag || rpm >= 150 || looksSemi))
                e = ShotgunSemi;
            else
                e = ShotgunPump;

            if (search.Contains("serbu") || search.Contains("super shorty"))
                e = e.WithStock(StockType.FoldedOrNone).WithRefBarrel(6.5);
        }
        else if (search.Contains("m107") || search.Contains("xm109") || search.Contains("m82"))
        {
            e = AmrShortRecoil;
        }
        else if (PartClassificationRules.ContainsToken(search, "aek")
              || search.Contains("aek-97") || search.Contains("ak-107") || search.Contains("ak107")
              || search.Contains("a-545") || search.Contains("a545"))
        {
            e = BalancedRifle;
        }
        else if (search.Contains("an-94") || search.Contains("an94"))
        {
            e = new(ActionType.ConstantRecoil, 0.019, 0.44, 0.004, 0.105, false, 0.200, StockType.Inline, 16.0, allowExternalHyperburstScale: true, integralMuzzleType: MuzzleType.MuzzleBrake, integralMuzzleRecoilPct: -10.0);
        }
        else if (search.Contains("ultimax"))
        {
            e = new(ActionType.ConstantRecoil, 0.019, 0.55, 0.005, 0.135, false, 0.178, StockType.Inline, 20.0);
        }
        else if (PartClassificationRules.ContainsToken(search, "vector") || PartClassificationRules.ContainsToken(search, "kriss"))
        {
            e = VectorSuperV;
        }
        else if (PartClassificationRules.ContainsToken(search, "mp5") || PartClassificationRules.ContainsToken(search, "mp9"))
        {
            e = RollerSmg;
        }
        else if (PartClassificationRules.ContainsPrefixToken(search, "416")
              || PartClassificationRules.ContainsToken(search, "hk416")
              || PartClassificationRules.ContainsToken(search, "scar")
              || PartClassificationRules.ContainsToken(search, "mcx")
              || PartClassificationRules.ContainsToken(search, "spear")
              || PartClassificationRules.ContainsToken(search, "aug")
              || PartClassificationRules.ContainsToken(search, "g36")
              || PartClassificationRules.ContainsToken(search, "mdr")
              || PartClassificationRules.ContainsToken(search, "fal")
              || PartClassificationRules.ContainsToken(search, "sa58")
              || PartClassificationRules.ContainsToken(search, "sa-58")
              || PartClassificationRules.ContainsToken(search, "svds")
              || PartClassificationRules.ContainsToken(search, "sks")
              || PartClassificationRules.ContainsToken(search, "g28")
              || PartClassificationRules.ContainsToken(search, "mpx")
              || PartClassificationRules.ContainsToken(search, "mp7")
              || search.Contains("type 20") || search.Contains("qbz")
              || search.Contains("f2000") || search.Contains("xm8")
              || search.Contains("carmel") || search.Contains("grot")
              || search.Contains("msbs") || search.Contains("masada")
              || search.Contains("acr") || search.Contains("evolys")
              || (search.Contains("nl545") && search.Contains("gp")))
        {
            bool heavyCal = cal.IndexOf("762x51", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("762x54", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("68x51", StringComparison.OrdinalIgnoreCase) >= 0;
            e = wc.Equals("smg", StringComparison.OrdinalIgnoreCase)
                ? ShortPistonSmg
                : (heavyCal ? ShortPiston308 : ShortPiston556);
        }
        else if (PartClassificationRules.ContainsToken(search, "ak")
              || PartClassificationRules.ContainsPrefixToken(search, "ak-")
              || PartClassificationRules.ContainsPrefixToken(search, "akm")
              || PartClassificationRules.ContainsPrefixToken(search, "aks")
              || PartClassificationRules.ContainsPrefixToken(search, "ak5")
              || PartClassificationRules.ContainsPrefixToken(search, "ak74")
              || PartClassificationRules.ContainsPrefixToken(search, "ak10")
              || PartClassificationRules.ContainsPrefixToken(search, "ak12")
              || PartClassificationRules.ContainsToken(search, "rpk")
              || PartClassificationRules.ContainsToken(search, "pkm")
              || PartClassificationRules.ContainsToken(search, "pkp")
              || PartClassificationRules.ContainsToken(search, "rpd")
              || PartClassificationRules.ContainsToken(search, "val")
              || PartClassificationRules.ContainsToken(search, "vss")
              || PartClassificationRules.ContainsToken(search, "vepr")
              || PartClassificationRules.ContainsToken(search, "galil")
              || search.Contains("tavor") || PartClassificationRules.ContainsToken(search, "x95")
              || search.Contains("valmet") || search.Contains("m76")
              || search.Contains("kac pdw") || search.Contains("sig 55"))
        {
            if (looksPistolCaliber)
                e = BlowbackSmg;
            else if (wc.Equals("machinegun", StringComparison.OrdinalIgnoreCase) || search.Contains("valmet"))
                e = LmgLongPiston;
            else if (cal.IndexOf("9x39", StringComparison.OrdinalIgnoreCase) >= 0)
                e = Val9x39;
            else if (cal.IndexOf("762x51", StringComparison.OrdinalIgnoreCase) >= 0 || cal.IndexOf("792x57", StringComparison.OrdinalIgnoreCase) >= 0)
                e = Ak762Inline;
            else
                e = Ak545;
        }
        else if (PartClassificationRules.ContainsToken(search, "m4")
              || PartClassificationRules.ContainsToken(search, "m4a1")
              || PartClassificationRules.ContainsToken(search, "ar15")
              || PartClassificationRules.ContainsToken(search, "ar-15")
              || PartClassificationRules.ContainsToken(search, "mk18")
              || PartClassificationRules.ContainsToken(search, "sr-25")
              || PartClassificationRules.ContainsToken(search, "sr25")
              || PartClassificationRules.ContainsToken(search, "rsass")
              || PartClassificationRules.ContainsToken(search, "mk47")
              || search.Contains("nl545"))
        {
            bool heavyCal = cal.IndexOf("762x51", StringComparison.OrdinalIgnoreCase) >= 0;
            e = heavyCal ? Ar10Di : Ar15Di;
            if (search.Contains("patriot"))
                e = e.WithStock(StockType.FoldedOrNone).WithRefBarrel(7.5);
        }
        else if (wc.Equals("smg", StringComparison.OrdinalIgnoreCase) || looksPistolCaliber)
        {
            e = PartClassificationRules.ContainsToken(search, "p90") ? P90Bullpup : BlowbackSmg;
        }
        else if (wc.Equals("machinegun", StringComparison.OrdinalIgnoreCase))
        {
            bool intermediateCal = cal.IndexOf("556", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("545", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("762x39", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("762x35", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("58x42", StringComparison.OrdinalIgnoreCase) >= 0;
            e = intermediateCal ? LmgIntermediatePiston : LmgLongPiston;
        }
        else if (wc.Equals("marksmanRifle", StringComparison.OrdinalIgnoreCase))
        {
            e = ShortPiston308;
        }
        else if (cal.IndexOf("545", StringComparison.OrdinalIgnoreCase) >= 0
              || cal.IndexOf("762x39", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            e = Ak545;
        }
        else
        {
            e = Ar15Di;
        }

        if (looksBullpup && !e.IsBullpup)
            e = e.WithBullpup();

        return new WeaponArchetype
        {
            Name = name,
            Action = e.Action,
            Rpm = rpm,
            IsPistol = false,
            BoreOffsetInlineM = e.BoreOffsetInlineM,
            BcgMassKg = e.BcgMassKg,
            BcgHeightOffsetM = e.BcgHeightOffsetM,
            BcgTravelM = e.BcgTravelM,
            IsSmoothbore = isShotgun || e.IsSmoothbore,
            RiflingTwistM = isShotgun ? 0.0 : e.RiflingTwistM,
            DefaultStockType = e.DefaultStock,
            RefBarrelLengthIn = e.RefBarrelIn,
            IsIntegrallySuppressed = e.IsIntegrallySuppressed,
            IntegralMuzzleType = e.IntegralMuzzleType,
            IntegralMuzzleRecoilPct = e.IntegralMuzzleRecoilPct,
            HasIntegralStock = e.HasIntegralStock,
            IsBullpup = e.IsBullpup,
            AllowExternalHyperburstScale = e.AllowExternalHyperburstScale,
            IsFallbackArchetype = true,
        };
    }

    private static bool HasFireMode(WeaponTemplate? template, Weapon.EFireMode mode)
    {
        Weapon.EFireMode[]? modes = template?.weapFireType;
        if (modes == null) return false;
        for (int i = 0; i < modes.Length; i++)
        {
            if (modes[i] == mode)
                return true;
        }
        return false;
    }

    internal static string GetLocalizedName(ItemTemplate template)
    {
        try
        {
            string id = template._id.ToString();
            string loc = template._id.LocalizedShortName();
            if (!string.IsNullOrEmpty(loc)
                && !string.Equals(loc, id, StringComparison.OrdinalIgnoreCase)
                && !loc.StartsWith(id, StringComparison.OrdinalIgnoreCase))
            {
                return StripRichTextTags(loc);
            }
        }
        catch { }
        string raw = !string.IsNullOrEmpty(template.ShortName) ? template.ShortName : (template._name ?? template.Name ?? "Item");
        return StripRichTextTags(raw);
    }

    internal static string GetFullLocalizedName(ItemTemplate template)
    {
        try
        {
            string id = template._id.ToString();
            string loc = template._id.LocalizedName();
            if (!string.IsNullOrEmpty(loc)
                && !string.Equals(loc, id, StringComparison.OrdinalIgnoreCase)
                && !loc.StartsWith(id, StringComparison.OrdinalIgnoreCase))
            {
                return StripRichTextTags(loc);
            }
        }
        catch { }
        return StripRichTextTags(template.Name ?? string.Empty);
    }

    /// <summary>
    /// Strips Unity rich-text tags (such as &lt;color=#FFFFFF&gt;...&lt;/color&gt; injected by item-coloring mods).
    /// Preserves literal text if an unmatched '&lt;' has no closing '&gt;'.
    /// </summary>
    internal static string StripRichTextTags(string s)
    {
        if (string.IsNullOrEmpty(s) || s.IndexOf('<') < 0)
            return s;

        var buf = new char[s.Length];
        int len = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '<')
            {
                int close = s.IndexOf('>', i + 1);
                if (close > i)
                {
                    i = close;
                    continue;
                }
            }
            buf[len++] = c;
        }
        return new string(buf, 0, len).Trim();
    }
}
