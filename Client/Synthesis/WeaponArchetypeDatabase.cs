using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Client.Synthesis;

/// <summary>
/// Maps EFT weapon templates to physical operating-action archetypes, with a universal
/// fallback classifier so any unknown or third-party modded firearm receives safe,
/// physically sensible defaults.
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
        public readonly bool HasIntegralStock;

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
            bool hasIntegralStock = false)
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
            HasIntegralStock = hasIntegralStock;
        }
    }

    // Reusable templates for major real-world firearm families
    private static readonly ArchetypeEntry Ar15Di = new(ActionType.DirectImpingement, 0.019, 0.33, 0.000, 0.095, false, 0.178, StockType.Inline, 16.0);
    private static readonly ArchetypeEntry Ar10Di = new(ActionType.DirectImpingement, 0.020, 0.48, 0.000, 0.115, false, 0.254, StockType.Inline, 18.0);
    private static readonly ArchetypeEntry ShortPiston556 = new(ActionType.ShortStrokePiston, 0.020, 0.38, 0.008, 0.092, false, 0.178, StockType.Inline, 16.0);
    private static readonly ArchetypeEntry ShortPiston308 = new(ActionType.ShortStrokePiston, 0.021, 0.52, 0.009, 0.112, false, 0.254, StockType.Inline, 16.0);
    private static readonly ArchetypeEntry ShortPiston762x54 = new(ActionType.ShortStrokePiston, 0.021, 0.50, 0.010, 0.115, false, 0.240, StockType.DropComb, 20.0);
    private static readonly ArchetypeEntry Ak545 = new(ActionType.LongStrokePiston, 0.020, 0.47, 0.015, 0.112, false, 0.200, StockType.DropComb, 16.3);
    private static readonly ArchetypeEntry Ak762 = new(ActionType.LongStrokePiston, 0.022, 0.51, 0.015, 0.115, false, 0.240, StockType.DropComb, 16.3);
    private static readonly ArchetypeEntry AkInline = new(ActionType.LongStrokePiston, 0.020, 0.47, 0.015, 0.112, false, 0.200, StockType.Inline, 16.3);
    private static readonly ArchetypeEntry Val9x39 = new(ActionType.LongStrokePiston, 0.017, 0.34, 0.012, 0.085, false, 0.210, StockType.WireOrFolding, 7.9);
    private static readonly ArchetypeEntry LmgLongPiston = new(ActionType.LongStrokePiston, 0.022, 0.72, 0.012, 0.130, false, 0.240, StockType.DropComb, 22.0);
    private static readonly ArchetypeEntry Ash12ShortRecoil = new(ActionType.ShortStrokePiston, 0.020, 0.62, 0.005, 0.100, false, 0.250, StockType.Inline, 13.0);
    private static readonly ArchetypeEntry Ak50LongPiston = new(ActionType.LongStrokePiston, 0.022, 1.35, 0.014, 0.165, false, 0.381, StockType.Inline, 24.0);
    private static readonly ArchetypeEntry RollerSmg = new(ActionType.DelayedBlowback, 0.019, 0.42, 0.008, 0.080, false, 0.250, StockType.Inline, 8.9);
    private static readonly ArchetypeEntry BlowbackSmg = new(ActionType.StraightBlowback, 0.018, 0.54, 0.004, 0.088, false, 0.250, StockType.WireOrFolding, 8.9);
    private static readonly ArchetypeEntry ShortPistonSmg = new(ActionType.ShortStrokePiston, 0.018, 0.34, 0.005, 0.078, false, 0.250, StockType.Inline, 8.0);
    private static readonly ArchetypeEntry VectorSuperV = new(ActionType.RedirectedBolt, 0.007, 0.38, -0.015, 0.065, false, 0.406, StockType.Inline, 5.5);
    private static readonly ArchetypeEntry BoltRifle = new(ActionType.BoltAction, 0.021, 0.0, 0.0, 0.0, false, 0.254, StockType.DropComb, 20.0);
    private static readonly ArchetypeEntry ShotgunPump = new(ActionType.BoltAction, 0.023, 0.0, 0.0, 0.0, true, 0.0, StockType.DropComb, 18.5);
    private static readonly ArchetypeEntry ShotgunSemi = new(ActionType.LongStrokePiston, 0.022, 0.58, 0.014, 0.125, true, 0.0, StockType.DropComb, 18.5);
    private static readonly ArchetypeEntry ShotgunAuto = new(ActionType.LongStrokePiston, 0.020, 0.78, 0.006, 0.140, true, 0.0, StockType.Inline, 18.0);
    private static readonly ArchetypeEntry PistolLowBore = new(ActionType.PistolTiltBarrel, 0.026, 0.33, 0.005, 0.052, false, 0.250, StockType.FoldedOrNone, 4.5);
    private static readonly ArchetypeEntry PistolTilt = new(ActionType.PistolTiltBarrel, 0.033, 0.35, 0.006, 0.052, false, 0.250, StockType.FoldedOrNone, 4.5);
    private static readonly ArchetypeEntry PistolBlowback = new(ActionType.StraightBlowback, 0.030, 0.26, 0.005, 0.048, false, 0.240, StockType.FoldedOrNone, 3.8);
    private static readonly ArchetypeEntry PistolGas = new(ActionType.ShortStrokePiston, 0.038, 0.48, 0.006, 0.068, false, 0.480, StockType.FoldedOrNone, 6.0);
    private static readonly ArchetypeEntry LowBoreRevolver = new(ActionType.BoltAction, 0.016, 0.0, 0.0, 0.0, false, 0.400, StockType.FoldedOrNone, 5.0);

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

    // Curated EFT 0.16.9 weapon template table (covers all vanilla weapons; modded weapons use smart fallback)
    private static readonly Dictionary<string, ArchetypeEntry> ByTemplateId = new(StringComparer.OrdinalIgnoreCase)
    {
        // --- AR-15 / DI rifles ---
        ["5447a9cd4bdc2dbd208b4567"] = Ar15Di, // M4A1
        ["5c07c60e0db834002330051f"] = Ar15Di, // ADAR 2-15
        ["5d43021ca4b9362eab4b5e25"] = Ar15Di, // TX-15 DML
        ["606587252535c57a13424cfd"] = new(ActionType.DirectImpingement, 0.019, 0.42, 0.000, 0.105, false, 0.240, StockType.Inline, 16.0), // Mk47 Mutant
        ["6895bb82c4519957df062f82"] = Ar15Di, // Radian Model 1
        ["5a367e5dc4a282000e49738f"] = Ar10Di, // RSASS
        ["5df8ce05b11454561e39243b"] = Ar10Di, // SR-25
        ["5fc22d7c187fea44d52eda44"] = new(ActionType.ShortStrokePiston, 0.021, 0.68, 0.006, 0.135, false, 0.254, StockType.Inline, 24.0), // Mk-18 Mjolnir .338

        // --- Short-Stroke Piston Rifles & Carbines ---
        ["5bb2475ed4351e00853264e3"] = ShortPiston556, // HK 416A5
        ["6176aca650224f204c1da3fb"] = ShortPiston308, // HK G28
        ["5fbcc1d9016cce60e8341ab3"] = new(ActionType.ShortStrokePiston, 0.019, 0.36, 0.006, 0.090, false, 0.127, StockType.Inline, 9.0), // SIG MCX .300
        ["65290f395ae2ae97b80fdf2d"] = ShortPiston308, // SIG MCX-SPEAR 6.8
        ["6184055050224f204c1da540"] = ShortPiston556, // SCAR-L
        ["618428466ef05c2ce828f218"] = ShortPiston556, // SCAR-L FDE
        ["6165ac306ef05c2ce828ef74"] = ShortPiston308, // SCAR-H FDE
        ["6183afd850224f204c1da514"] = ShortPiston308, // SCAR-H
        ["676176d362e0497044079f4c"] = ShortPiston308, // SCAR-H X-17
        ["5c488a752e221602b412af63"] = ShortPiston556, // MDR 5.56
        ["5dcbd56fdbd3d91b3e5468d5"] = ShortPiston308, // MDR 7.62
        ["623063e994fc3f7b302a9696"] = ShortPiston556, // HK G36
        ["62e7c4fba689e8c9c50dfc38"] = ShortPiston556, // AUG A1
        ["63171672192e68c5460cebc5"] = ShortPiston556, // AUG A3
        ["6718817435e3cfd9550d2c27"] = ShortPiston556, // AUG A3 Black
        ["5b0bbe4e5acfc40dc528a72d"] = ShortPiston308, // SA-58 / FAL
        ["5f2a9575926fd9352339381f"] = ShortPiston308, // RFB
        ["574d967124597745970e7c94"] = new(ActionType.ShortStrokePiston, 0.023, 0.45, 0.011, 0.105, false, 0.240, StockType.DropComb, 20.5), // SKS
        ["587e02ff24597743df3deaeb"] = new(ActionType.ShortStrokePiston, 0.023, 0.45, 0.011, 0.105, false, 0.240, StockType.DropComb, 20.5), // OP-SKS
        ["5c46fbd72e2216398b5a8c9c"] = ShortPiston762x54, // SVDS
        ["6410733d5dd49d77bd07847e"] = ShortPiston762x54, // AVT-40
        ["643ea5b23db6f9f57107d9fd"] = ShortPiston762x54, // SVT-40
        ["5aafa857e5b5b00018480968"] = ShortPiston308, // M1A (short-stroke White cutoff)
        ["5cadfbf7ae92152ac412eeef"] = Ash12ShortRecoil, // ASh-12

        // --- Long-Stroke Piston Rifles (AK / VAL / Vepr / LMG / AK-50) ---
        ["5644bd2b4bdc2d3b4c8b4572"] = Ak545, // AK-74N
        ["57dc2fa62459775949412633"] = Ak545, // AKS-74U
        ["583990e32459771419544dd2"] = Ak545, // AKS-74UN
        ["5839a40f24597726f856b511"] = Ak545, // AKS-74UB
        ["5ab8e9fcd8ce870019439434"] = Ak545, // AKS-74N
        ["5bf3e03b0db834001d2c4a9c"] = Ak545, // AK-74
        ["5bf3e0490db83400196199af"] = Ak545, // AKS-74
        ["5ac4cd105acfc40016339859"] = AkInline, // AK-74M
        ["5ac66cb05acfc40198510a10"] = AkInline, // AK-101
        ["5ac66d015acfc400180ae6e4"] = AkInline, // AK-102
        ["5ac66d9b5acfc4001633997a"] = AkInline, // AK-105
        ["6499849fc93611967b034949"] = AkInline, // AK-12
        ["628b5638ad252a16da6dd245"] = AkInline, // SAG AK-545
        ["628b9c37a733087d0d7fe84b"] = AkInline, // SAG AK-545 Short
        ["5beed0f50db834001c062b12"] = AkInline, // RPK-16
        ["59d6088586f774275f37482f"] = Ak762, // AKM
        ["59e6152586f77473dc057aa1"] = Ak762, // VPO-136
        ["59e6687d86f77411d949b251"] = Ak762, // VPO-209
        ["59ff346386f77477562ff5e2"] = Ak762, // AKMS
        ["5a0ec13bfcdbcb00165aa685"] = Ak762, // AKMN
        ["5abcbc27d8ce8700182eceeb"] = Ak762, // AKMSN
        ["5ac66d2e5acfc43b321d4b53"] = Ak762, // AK-103
        ["5ac66d725acfc43b321d4b60"] = Ak762, // AK-104
        ["628a60ae6b1d481ff772e9c8"] = AkInline, // RD-704
        ["5c501a4d2e221602b412b540"] = Ak762, // VPO-101 Hunter
        ["674d6121c09f69dfb201a888"] = new(ActionType.LongStrokePiston, 0.020, 0.47, 0.015, 0.112, false, 0.200, StockType.Inline, 16.3, isIntegrallySuppressed: true), // Velociraptor .300 (integrally suppressed)
        ["57c44b372459772d2b39b8ce"] = Val9x39, // AS VAL
        ["57838ad32459774a17445cd2"] = Val9x39, // VSS Vintorez
        ["651450ce0e00edc794068371"] = Val9x39, // SR-3M
        ["644674a13d52156624001fbc"] = Val9x39, // 9A-91
        ["645e0c6b3b381ede770e1cc9"] = Val9x39, // VSK-94
        ["67d0576f29f580ebc10efd08"] = Ak50LongPiston, // AK-50 .50 BMG
        ["64637076203536ad5600c990"] = LmgLongPiston, // PKM
        ["64ca3d3954fc657e230529cc"] = LmgLongPiston, // PKP
        ["657857faeff4c850222dff1b"] = LmgLongPiston, // PKTM
        ["6513ef33e06849f06c0957ca"] = LmgLongPiston, // RPD
        ["65268d8ecb944ff1e90ea385"] = LmgLongPiston, // RPDN
        ["65fb023261d5829b2d090755"] = LmgLongPiston, // M60E4
        ["661ceb1b9311543c7104149b"] = LmgLongPiston, // M60E6
        ["661cec09b2c6356b4d0c7a36"] = LmgLongPiston, // M60E6 FDE

        // --- SMGs ---
        ["5926bb2186f7744b1c6c6e60"] = RollerSmg, // MP5
        ["5d2f0d8048f0356c925bc3b0"] = RollerSmg, // MP5K-N
        ["58948c8e86f77409493f7266"] = ShortPistonSmg, // SIG MPX (short-stroke gas piston!)
        ["5ba26383d4351e00334c93d9"] = ShortPistonSmg, // MP7A1 (short-stroke gas piston!)
        ["5bd70322209c4d00d7167b8f"] = ShortPistonSmg, // MP7A2
        ["62e14904c2699c0ec93adc47"] = ShortPistonSmg, // SR-2M Veresk (gas piston!)
        ["5fb64bc92b1b027b1f50bcf2"] = VectorSuperV, // KRISS Vector .45
        ["5fc3f2d5900b1d5091531e57"] = new(ActionType.RedirectedBolt, 0.007, 0.36, -0.015, 0.065, false, 0.250, StockType.Inline, 5.5), // KRISS Vector 9x19
        ["5de7bd7bfd6b4e6e2276dc25"] = RollerSmg, // MP9-N (rotating barrel locked)
        ["5e00903ae9dc277128008b87"] = RollerSmg, // MP9
        ["5cc82d76e24e8d00134b4b83"] = new(ActionType.StraightBlowback, 0.016, 0.34, 0.002, 0.080, false, 0.229, StockType.Inline, 10.4), // P90
        ["59984ab886f7743e98271174"] = BlowbackSmg, // PP-19 Vityaz
        ["59f9cabd86f7743a10721f46"] = BlowbackSmg, // Saiga-9
        ["5fc3e272f8b6a877a729eac5"] = BlowbackSmg, // UMP .45
        ["60339954d62c9b14ed777c06"] = new(ActionType.StraightBlowback, 0.018, 0.44, 0.000, 0.085, false, 0.250, StockType.Inline, 10.5), // STM-9
        ["57d14d2524597714373db789"] = BlowbackSmg, // Kedr
        ["57f3c6bd24597738e730fa2f"] = BlowbackSmg, // Kedr-B
        ["57f4c844245977379d5c14d1"] = BlowbackSmg, // Klin
        ["5ea03f7400685063ec28bfa8"] = new(ActionType.StraightBlowback, 0.022, 0.62, 0.005, 0.110, false, 0.240, StockType.DropComb, 10.6), // PPSh-41
        ["6680304edadb7aa61d00cef0"] = BlowbackSmg, // UZI PRO Pistol
        ["668e71a8dadf42204c032ce1"] = BlowbackSmg, // UZI PRO SMG
        ["66992b349950f5f4cd06029f"] = BlowbackSmg, // UZI

        // --- Shotguns (Smoothbore) ---
        ["54491c4f4bdc2db1078b4568"] = ShotgunPump, // MP-133
        ["5a7828548dc32e5a9c28b516"] = ShotgunPump, // M870
        ["5e870397991fd70db46995c8"] = ShotgunPump, // 590A1
        ["5e848cc2988a8701445df1e8"] = ShotgunPump, // KS-23M
        ["5a38e6bac4a2826c6e06d79b"] = ShotgunPump, // TOZ-106
        ["5580223e4bdc2d1c128b457f"] = new(ActionType.BoltAction, 0.023, 0.0, 0.0, 0.0, true, 0.0, StockType.DropComb, 18.5, hasIntegralStock: true), // MP-43-1C double-barrel (integral wood stock; mod_stock is rubber pad only)
        ["64748cb8de82c85eaf0a273a"] = new(ActionType.BoltAction, 0.026, 0.0, 0.0, 0.0, true, 0.0, StockType.FoldedOrNone, 12.0), // Sawed-off MP-43 (stockless pistol grip)
        ["60db29ce99594040e04c4a27"] = ShotgunPump, // MTs-255 revolver shotgun
        ["56dee2bdd2720bc8328b4567"] = ShotgunSemi, // MP-153
        ["606dae0ab0e443224b421bb7"] = ShotgunSemi, // MP-155
        ["6259b864ebedf17603599e88"] = ShotgunSemi, // Benelli M3
        ["576165642459773c7a400233"] = ShotgunSemi, // Saiga-12K
        ["674fe9a75e51f1c47c04ec23"] = ShotgunAuto, // Saiga-12K FA
        ["66ffa9b66e19cc902401c5e8"] = ShotgunAuto, // AA-12 Gen 1
        ["67124dcfa3541f2a1f0e788b"] = ShotgunAuto, // AA-12 Gen 2

        // --- Bolt-action & Single-Shot Rifles ---
        ["55801eed4bdc2d89578b4588"] = BoltRifle, // SV-98
        ["588892092459774ac91d4b11"] = BoltRifle, // DVL-10
        ["5ae08f0a5acfc408fb1398a1"] = BoltRifle, // Mosin Sniper
        ["5bfd297f0db834001a669119"] = BoltRifle, // Mosin Infantry
        ["5bfea6e90db834001b7347f3"] = BoltRifle, // M700
        ["5de652c31b7e3716273428be"] = BoltRifle, // VPO-215
        ["5df24cf80dee1b22f862e9bc"] = BoltRifle, // T-5000M
        ["627e14b21713922ded6f2c15"] = BoltRifle, // AXMC
        ["673cab3e03c6a20581028bc1"] = BoltRifle, // TRG M10
        ["61f7c9e189e6fb1a5e3ea78d"] = BoltRifle, // MP-18 single-shot break action

        // --- Pistols & Revolvers ---
        ["5a7ae0c351dfba0017554310"] = PistolLowBore, // Glock 17
        ["5b1fa9b25acfc40018633c01"] = PistolLowBore, // Glock 18C (1200 RPM)
        ["63088377b5cd696784087147"] = PistolLowBore, // Glock 19X
        ["602a9740da11d6478d5a06dc"] = PistolLowBore, // PL-15 (ultra-low bore axis)
        ["576a581d2459771e7b1bc4f1"] = PistolLowBore, // MP-443 Grach
        ["5d3eb3b0a4b93615055e84d2"] = PistolLowBore, // FN 5-7
        ["5d67abc1a4b93614ec50137f"] = PistolLowBore, // FN 5-7 FDE
        ["59f98b4986f7746f546d2cef"] = PistolLowBore, // SR-1MP Gyurza
        ["5448bd6b4bdc2dfc2f8b4569"] = PistolBlowback, // PM
        ["579204f224597773d619e051"] = PistolBlowback, // PM(t)
        ["56e0598dd2720bb5668b45a6"] = PistolBlowback, // PB
        ["5a17f98cfcdbcb0980087290"] = PistolBlowback, // APS
        ["5abccb7dd8ce87001773e277"] = PistolBlowback, // APB
        ["61a4c8884f95bc3b2c5dc96f"] = LowBoreRevolver, // Chiappa Rhino 50DS (low bore!)
        ["624c2e8614da335f1e034d8c"] = LowBoreRevolver, // Chiappa Rhino 200DS
        ["633ec7c2a6918cb895019c6c"] = LowBoreRevolver, // RSh-12 12.7x55 (low bore!)
        ["668fe5a998b5ad715703ddd6"] = PistolGas, // Desert Eagle Mk XIX
        ["669fa39b48fc9f8db6035a0c"] = PistolGas, // Desert Eagle L6
        ["669fa3d876116c89840b1217"] = PistolGas, // Desert Eagle L6 Black
        ["669fa3f88abd2662d80eee77"] = PistolGas, // Desert Eagle L5 .50
        ["669fa409933e898cce0c2166"] = PistolGas, // Desert Eagle L5 .357
    };

    public static bool ShouldBypassToVanilla(WeaponTemplate? template, bool isUnderbarrel)
    {
        if (isUnderbarrel || template == null)
            return true;

        if (template.IsStationaryWeapon || template.IsFlareGun || template.IsOneoff || template.IsGrenadeLauncher)
            return true;

        string id = template._id;
        if (!string.IsNullOrEmpty(id) && BypassTemplateIds.Contains(id))
            return true;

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
        double rpm = SafeMath.FiniteClamp(template.bFirerate > 0 ? template.bFirerate : 600, 20, 2000, 600);
        string name = GetLocalizedName(template);

        if (!string.IsNullOrEmpty(id) && ByTemplateId.TryGetValue(id, out ArchetypeEntry e))
        {
            return new WeaponArchetype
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
                HasIntegralStock = e.HasIntegralStock,
                IsFallbackArchetype = false,
            };
        }

        // Known pistols not listed individually default to modern tilting-barrel action
        if (isPistol)
        {
            return new WeaponArchetype
            {
                Name = name,
                Action = PistolTilt.Action,
                Rpm = Math.Max(rpm, 300),
                IsPistol = true,
                BoreOffsetInlineM = PistolTilt.BoreOffsetInlineM,
                BcgMassKg = PistolTilt.BcgMassKg,
                BcgHeightOffsetM = PistolTilt.BcgHeightOffsetM,
                BcgTravelM = PistolTilt.BcgTravelM,
                IsSmoothbore = false,
                RiflingTwistM = PistolTilt.RiflingTwistM,
                DefaultStockType = StockType.FoldedOrNone,
                RefBarrelLengthIn = PistolTilt.RefBarrelIn,
                IsFallbackArchetype = false,
            };
        }

        return BuildFallback(template);
    }

    private static WeaponArchetype BuildFallback(WeaponTemplate? template)
    {
        string wc = template?.weapClass ?? string.Empty;
        string cal = template?.ammoCaliber ?? string.Empty;
        string name = template != null ? GetLocalizedName(template) : "Modded Weapon";
        // Use localized name + canonical template._name (not BSG copy-pasted template.Name/ShortName!)
        string search = (name + " " + (template?._name ?? "")).ToLowerInvariant();
        double rpm = template != null && template.bFirerate > 0 ? SafeMath.Clamp(template.bFirerate, 20, 2000) : 650.0;
        bool bolt = template != null && template.BoltAction;

        bool isShotgun = wc.Equals("shotgun", StringComparison.OrdinalIgnoreCase)
            || cal.IndexOf("12g", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("20g", StringComparison.OrdinalIgnoreCase) >= 0
            || cal.IndexOf("23x75", StringComparison.OrdinalIgnoreCase) >= 0;

        ArchetypeEntry e;
        if (bolt || wc.Equals("sniperRifle", StringComparison.OrdinalIgnoreCase))
        {
            e = BoltRifle;
        }
        else if (isShotgun)
        {
            bool hasFullAuto = HasFireMode(template, Weapon.EFireMode.fullauto);
            bool looksPumpOrBreak = ContainsToken(search, "pump") || ContainsToken(search, "870")
                || ContainsToken(search, "590") || ContainsToken(search, "133") || ContainsToken(search, "ks23")
                || ContainsToken(search, "ks-23") || ContainsToken(search, "mp43") || ContainsToken(search, "mp-43")
                || ContainsToken(search, "toz") || ContainsToken(search, "double");
            bool extMag = template != null && template.ReloadMode == Weapon.EReloadMode.ExternalMagazine;
            if (hasFullAuto)
                e = ShotgunAuto;
            else if (!looksPumpOrBreak && (extMag || rpm >= 150 || HasFireMode(template, Weapon.EFireMode.single)))
                e = ShotgunSemi;
            else
                e = ShotgunPump;
        }
        else if (ContainsToken(search, "vector") || ContainsToken(search, "kriss"))
        {
            e = VectorSuperV;
        }
        else if (ContainsToken(search, "mp5") || ContainsToken(search, "mp9"))
        {
            e = RollerSmg;
        }
        else if (ContainsToken(search, "416") || ContainsToken(search, "hk416") || ContainsToken(search, "scar")
              || ContainsToken(search, "mcx") || ContainsToken(search, "spear") || ContainsToken(search, "aug")
              || ContainsToken(search, "g36") || ContainsToken(search, "mdr") || ContainsToken(search, "fal")
              || ContainsToken(search, "sa58") || ContainsToken(search, "sa-58") || ContainsToken(search, "svds")
              || ContainsToken(search, "sks") || ContainsToken(search, "g28") || ContainsToken(search, "mpx")
              || ContainsToken(search, "mp7"))
        {
            bool heavyCal = cal.IndexOf("762x51", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("762x54", StringComparison.OrdinalIgnoreCase) >= 0
                || cal.IndexOf("68x51", StringComparison.OrdinalIgnoreCase) >= 0;
            e = wc.Equals("smg", StringComparison.OrdinalIgnoreCase)
                ? ShortPistonSmg
                : (heavyCal ? ShortPiston308 : ShortPiston556);
        }
        else if (ContainsToken(search, "ak") || ContainsPrefixToken(search, "ak-") || ContainsPrefixToken(search, "akm")
              || ContainsPrefixToken(search, "aks") || ContainsPrefixToken(search, "ak74") || ContainsPrefixToken(search, "ak10")
              || ContainsPrefixToken(search, "ak12") || ContainsToken(search, "rpk") || ContainsToken(search, "pkm")
              || ContainsToken(search, "pkp") || ContainsToken(search, "rpd") || ContainsToken(search, "val")
              || ContainsToken(search, "vss") || ContainsToken(search, "vepr") || ContainsToken(search, "galil")
              || search.Contains("sig 55"))
        {
            e = wc.Equals("machinegun", StringComparison.OrdinalIgnoreCase) ? LmgLongPiston : Ak545;
        }
        else if (ContainsToken(search, "m4") || ContainsToken(search, "m4a1") || ContainsToken(search, "ar15")
              || ContainsToken(search, "ar-15") || ContainsToken(search, "mk18") || ContainsToken(search, "sr-25")
              || ContainsToken(search, "sr25") || ContainsToken(search, "rsass") || ContainsToken(search, "mk47"))
        {
            bool heavyCal = cal.IndexOf("762x51", StringComparison.OrdinalIgnoreCase) >= 0;
            e = heavyCal ? Ar10Di : Ar15Di;
        }
        else if (wc.Equals("smg", StringComparison.OrdinalIgnoreCase))
        {
            e = BlowbackSmg;
        }
        else if (wc.Equals("machinegun", StringComparison.OrdinalIgnoreCase))
        {
            e = LmgLongPiston;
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

    private static bool ContainsToken(string text, string token)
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

    private static bool ContainsPrefixToken(string text, string prefix)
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
