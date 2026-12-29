using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Tests;

/// <summary>
/// Mathematical and physical invariant auditor for PAR Core.
/// Runs C^0 continuity sweeps, homogeneity/isolation checks, forward-inverse arm round-trips,
/// Bolt-vs-Semi parity bounds, reflection completeness, and cross-caliber physical ordering checks.
/// Pass --strict to fail with non-zero exit code on any violated invariant.
/// </summary>
internal static class InvariantAuditor
{
    public static int Run(string[] args)
    {
        bool strict = Array.Exists(args, a => a.Equals("--strict", StringComparison.OrdinalIgnoreCase));
        Console.WriteLine($"=== PAR Mathematical & Physical Invariant Auditor ({(strict ? "STRICT" : "DIAGNOSTIC")}) ===\n");

        int passed = 0;
        int failed = 0;

        void Record(string name, bool ok, string detail)
        {
            if (ok)
            {
                passed++;
                Console.WriteLine($"  [PASS] {name}: {detail}");
            }
            else
            {
                failed++;
                Console.WriteLine($"  [FAIL] {name}: {detail}");
            }
        }

        // 1. C^0 Continuity Sweep: BarrelLengthIn / uncorkRatio (5" .. 28", 230 steps)
        {
            var spec = new WeaponArchetype { Name = "Sweep556", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var ammo = new AmmoPhysicsInput { Name = "5.56", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            double maxJumpPct = 0.0, worstAt = 0.0;
            double prev = -1.0;
            for (int i = 0; i <= 230; i++)
            {
                double bIn = 5.0 + i * 0.1;
                double velFactor = SafeMath.Clamp(0.55 + (bIn - 5.0) * (0.50 / 23.0), 0.50, 1.08);
                var m = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.8, DirectSpeedFactor = velFactor, BarrelLengthIn = bIn, PresetBarrelLengthIn = bIn, RefBarrelLengthIn = 16.0, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.25, TotalErgonomics = 55 };
                double p = PhysicsSynthesizer.Synthesize(spec, ammo, m, strictSandboxParity: false).TotalImpulseNs;
                if (prev > 0.0)
                {
                    double jump = Math.Abs(p - prev) / prev * 100.0;
                    if (jump > maxJumpPct) { maxJumpPct = jump; worstAt = bIn; }
                }
                prev = p;
            }
            Record("C^0 BarrelLength/Uncork Sweep", maxJumpPct < 3.0, $"max single-step jump = {maxJumpPct:F2}% at {worstAt:F1}\" (limit < 3.0%)");
        }

        // 2. C^0 Continuity Sweep: Bullpup barrel/reach transition (refReachM = 0.20 cliff)
        {
            var spec = new WeaponArchetype { Name = "SweepBullpup", Action = ActionType.ShortStrokePiston, Rpm = 700, IsBullpup = true, BoreOffsetInlineM = 0.018, BcgMassKg = 0.42, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline, HasIntegralStock = true };
            var ammo = new AmmoPhysicsInput { Name = "5.56", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 920, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            double maxJumpPct = 0.0, worstAt = 0.0, prev = -1.0;
            for (int i = 0; i <= 150; i++)
            {
                double lMuz = 0.50 + i * 0.002; // sweeps muzzleAheadM across 0.345m (refReachM = 0.20)
                var m = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.8, BarrelLengthIn = 14.0, PresetBarrelLengthIn = 14.0, RefBarrelLengthIn = 16.0, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.20, MeasuredMuzzleDistM = lMuz, TotalErgonomics = 60 };
                double lev = PhysicsSynthesizer.Synthesize(spec, ammo, m, strictSandboxParity: false).HandLeverage;
                if (prev > 0.0)
                {
                    double jump = Math.Abs(lev - prev) / prev * 100.0;
                    if (jump > maxJumpPct) { maxJumpPct = jump; worstAt = lMuz * 100.0; }
                }
                prev = lev;
            }
            Record("C^0 Bullpup Reach Sweep", maxJumpPct < 2.0, $"max step jump = {maxJumpPct:F2}% at L_muz={worstAt:F1}cm (limit < 2.0%)");
        }

        // 3. C^0 Continuity Sweep: Live support hand reach across 6.0 cm (rearFloor cliff)
        {
            var spec = new WeaponArchetype { Name = "SweepM4", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var ammo = new AmmoPhysicsInput { Name = "5.56", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.8, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 16.0, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.26, TotalErgonomics = 55 };
            double maxJumpPct = 0.0, worstCm = 0.0, prev = -1.0;
            for (int mm = 40; mm <= 120; mm += 1)
            {
                var sim = new RecoilSimulator(spec, ammo, mods, seed: 7, strictSandboxParity: false);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                sim.Operator.HasLiveSupportHand = true;
                sim.Operator.LiveSupportReachM = mm / 1000.0;
                sim.Operator.LiveSupportDropBelowBoreM = 0.05;
                sim.FireShot();
                for (int t = 0; t < 120; t++) sim.Step(0.005, false);
                double climb = sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
                if (prev > 0.0)
                {
                    double jump = Math.Abs(climb - prev) / Math.Max(0.05, prev) * 100.0;
                    if (jump > maxJumpPct) { maxJumpPct = jump; worstCm = mm / 10.0; }
                }
                prev = climb;
            }
            Record("C^0 Live Support Reach Sweep (4..12 cm)", maxJumpPct < 3.0, $"max 1mm jump = {maxJumpPct:F2}% at {worstCm:F1}cm (limit < 3.0%)");
        }

        // 4. GlobalRecoilScale Exact Homogeneity across all ActionTypes (BcgImpulse / TotalImpulse invariance)
        {
            var brokenActions = new List<string>();
            var ammo = new AmmoPhysicsInput { Name = "9x19", Caliber = "Caliber9x19PARA", BulletMassGrams = 7.5, InitialSpeedMps = 360, CartridgeWeightKg = 0.012, BulletDiameterMm = 9.0 };
            var mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.0, BarrelLengthIn = 10.0, PresetBarrelLengthIn = 10.0, RefBarrelLengthIn = 10.0, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.24, TotalErgonomics = 60 };
            foreach (ActionType act in Enum.GetValues<ActionType>())
            {
                if (act == ActionType.BoltAction) continue;
                bool isPst = act == ActionType.PistolTiltBarrel;
                var sp = new WeaponArchetype { Name = act.ToString(), Action = act, Rpm = 700, IsPistol = isPst, BoreOffsetInlineM = 0.020, BcgMassKg = 0.35, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 10.0, DefaultStockType = isPst ? StockType.FoldedOrNone : StockType.Inline };
                var s1 = PhysicsSynthesizer.Synthesize(sp, ammo, mods, new AdvancedMultipliers { GlobalRecoilScale = 1.0 }, strictSandboxParity: false);
                var s2 = PhysicsSynthesizer.Synthesize(sp, ammo, mods, new AdvancedMultipliers { GlobalRecoilScale = 1.5 }, strictSandboxParity: false);
                double r1 = s1.BcgImpulseNs / Math.Max(1e-6, s1.TotalImpulseNs);
                double r2 = s2.BcgImpulseNs / Math.Max(1e-6, s2.TotalImpulseNs);
                if (Math.Abs(r2 - r1) > 0.015)
                    brokenActions.Add($"{act}(1x={r1:F3} vs 1.5x={r2:F3})");
            }
            Record("GlobalRecoilScale BCG Ratio Homogeneity", brokenActions.Count == 0,
                brokenActions.Count == 0 ? "all 8 reciprocating actions invariant" : "BROKEN: " + string.Join(", ", brokenActions));
        }

        // 5. PartParityScale == 0.0 Strict Isolation across ALL EFT -Recoil% fields
        {
            var spec = new WeaponArchetype { Name = "IsoM4", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var ammo = new AmmoPhysicsInput { Name = "5.56", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var mZero = new AdvancedMultipliers { PartParityScale = 0.0 };
            WeaponModInput BaseMods() => new()
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.0, BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = 0, StockType = StockType.Inline, StockRecoilPct = 0,
                HasButtpad = true, ButtpadRecoilPct = 0, BufferTubeTier = BufferTubeTier.Enhanced, BufferTubeRecoilPct = 0,
                ForegripStyle = ForegripStyle.Vertical, ForegripRecoilPct = 0, HandguardRecoilPct = 0,
                HasPistolGrip = true, PistolGripErgonomics = 5, PistolGripRecoilPct = 0, ReceiverRecoilPct = 0,
                HasAdjustableGasBlock = true, GasBlockRecoilPct = 0, HandguardReachM = 0.28, TotalErgonomics = 55
            };
            var sBase = PhysicsSynthesizer.Synthesize(spec, ammo, BaseMods(), mZero, strictSandboxParity: false);
            var leaks = new List<string>();
            void TestLeak(string fieldName, Action<WeaponModInput> mutate)
            {
                var mod = BaseMods();
                mutate(mod);
                var sMut = PhysicsSynthesizer.Synthesize(spec, ammo, mod, mZero, strictSandboxParity: false);
                bool diff = Math.Abs(sMut.TotalImpulseNs - sBase.TotalImpulseNs) > 1e-6
                    || Math.Abs(sMut.BoreOffsetM - sBase.BoreOffsetM) > 1e-6
                    || Math.Abs(sMut.StockCoupling - sBase.StockCoupling) > 1e-6
                    || Math.Abs(sMut.HandLeverage - sBase.HandLeverage) > 1e-6
                    || Math.Abs(sMut.BcgImpulseNs - sBase.BcgImpulseNs) > 1e-6
                    || Math.Abs(sMut.CheekShockFactor - sBase.CheekShockFactor) > 1e-6;
                if (diff) leaks.Add(fieldName);
            }
            TestLeak("MuzzleRecoilPct", m => m.MuzzleRecoilPct = -14);
            TestLeak("StockRecoilPct", m => m.StockRecoilPct = -28);
            TestLeak("ForegripRecoilPct", m => m.ForegripRecoilPct = -4);
            TestLeak("HandguardRecoilPct", m => m.HandguardRecoilPct = -5);
            TestLeak("PistolGripRecoilPct", m => m.PistolGripRecoilPct = -3);
            TestLeak("ReceiverRecoilPct", m => m.ReceiverRecoilPct = -5);
            TestLeak("GasBlockRecoilPct", m => m.GasBlockRecoilPct = -4);
            TestLeak("ButtpadRecoilPct", m => m.ButtpadRecoilPct = -5);
            TestLeak("BufferTubeRecoilPct", m => m.BufferTubeRecoilPct = -4);
            Record("PartParityScale==0.0 Pure Sim Isolation", leaks.Count == 0,
                leaks.Count == 0 ? "0/9 EFT -Recoil% fields leak" : $"{leaks.Count}/9 fields leak: {string.Join(", ", leaks)}");
        }

        // 6. SupportArmBiomechanics Forward-Inverse Round-Trip (X-Ray guides vs Physics solver)
        {
            var rig = new TwoArmRigParams(
                active: true, effectiveLopM: 0.32, effectiveReachM: 0.28,
                supportHandDropM: 0.045, firingHandDropM: 0.075,
                isBullpup: false, isLeftCantedGrip: false, pistolGripFit: 0.5, biomechScale: 1.0);
            var errs = new List<string>();
            foreach (bool left in new[] { false, true })
            {
                foreach (bool ads in new[] { true, false })
                {
                    if (!SupportArmBiomechanics.TryComputeSupportReachZones(rig, left, ads, out double optMin, out double optMax, out double maxR))
                        continue;
                    var eMin = SupportArmBiomechanics.EvaluatePosture(rig, left, ads, true, optMin, rig.SupportHandDropM).Left;
                    var eMax = SupportArmBiomechanics.EvaluatePosture(rig, left, ads, true, optMax, rig.SupportHandDropM).Left;
                    var eLim = SupportArmBiomechanics.EvaluatePosture(rig, left, ads, true, maxR, rig.SupportHandDropM).Left;
                    double errMin = Math.Abs(eMin.ElbowAngleDeg - 115.0);
                    double errMax = Math.Abs(eMax.ElbowAngleDeg - 138.0);
                    double errLim = Math.Abs(eLim.ElbowAngleDeg - 178.0);
                    if (errMin > 2.0 || errMax > 2.0 || errLim > 3.0 || eLim.ExtensionRatio > 1.005)
                        errs.Add($"{(left ? "L" : "R")}-{(ads ? "ADS" : "Hip")}(min={eMin.ElbowAngleDeg:F1}d/115, max={eMax.ElbowAngleDeg:F1}d/138, lim={eLim.ElbowAngleDeg:F1}d ext={eLim.ExtensionRatio:F3})");
                }
            }
            Record("SupportArm Forward/Inverse Round-Trip", errs.Count == 0,
                errs.Count == 0 ? "all 4 postures match within 2 deg" : string.Join(" | ", errs));
        }

        // 7. BoltAction vs Semi-Auto Matched-Pair Parity Bound
        {
            List<PhysicsMatrixAuditor.MatrixRow> rows = PhysicsMatrixAuditor.BuildCanonicalMatrix().Select(PhysicsMatrixAuditor.EvaluateSpec).ToList();
            double mosinRatio = rows.First(r => r.Key == "Mosin Carbine 514mm (3D)").SingleClimbDeg / Math.Max(0.01, rows.First(r => r.Key == "SVT-40 7.62x54R (Match)").SingleClimbDeg);
            double lmRatio = rows.First(r => r.Key == "AXMC .338 LM (Bolt 3D)").SingleClimbDeg / Math.Max(0.01, rows.First(r => r.Key == "Mk-18 .338 LM (Match)").SingleClimbDeg);
            bool ok = mosinRatio <= 1.8 && lmRatio <= 1.8;
            Record("Bolt vs Semi Matched-Pair Parity (<=1.8x)", ok,
                $"Mosin/SVT={mosinRatio:F2}x, AXMC/Mk18={lmRatio:F2}x");

            // 8. Cross-Caliber Real-Raid Physical Ordering Checks
            var uzi = rows.First(r => r.Key == "UZI PRO 9x19 (1075 RPM)");
            var axmc = rows.First(r => r.Key == "AXMC .338 LM (Bolt 3D)");
            var m4 = rows.First(r => r.Key == "M4A1 5.56 (Inline 3D)");
            var mp153 = rows.First(r => r.Key == "MP-153 12ga (Semi 3D)");
            var m200 = rows.First(r => r.Key == "CT M200 .408 (16.2kg 3D)");

            Record("Cross-Caliber Shock Ordering (UZI 9mm < .338 LM)", uzi.BurstPeakShockDeg < axmc.SingleShockDeg * 0.75,
                $"UZI(1075RPM 9mm)={uzi.BurstPeakShockDeg:F2}d vs AXMC(.338)={axmc.SingleShockDeg:F2}d");
            Record("Inline AR-15 3D Drop Bore Height (h <= 22mm)", m4.BoreHm <= 22.0,
                $"M4A1(drop=50mm) h={m4.BoreHm:F1}mm");
            Record("12ga vs 5.56 Firing Stamina Ratio (<= 6.5x)", mp153.StamPerRd <= m4.StamPerRd * 6.5 && mp153.StamPerRd <= 4.0,
                $"MP-153={mp153.StamPerRd:F2}%/rd vs M4A1={m4.StamPerRd:F2}%/rd (ratio={mp153.StamPerRd / Math.Max(0.01, m4.StamPerRd):F1}x)");
            Record("Ultra-Heavy Rifle Settle (CT M200 EndSplit < 0.12d)", m200.EndSplitDeg < 0.12,
                $"CT M200 (I_p={m200.Ip:F2}) EndSplit={m200.EndSplitDeg:F2}d");
        }

        // 9. NoStock 3D-Rigid vs Template Reach Leverage Parity (SR-3M regression)
        {
            var srSpec = new WeaponArchetype { Name = "SR-3M", Action = ActionType.LongStrokePiston, Rpm = 900, BoreOffsetInlineM = 0.017, BcgMassKg = 0.36, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 7.9, DefaultStockType = StockType.WireOrFolding };
            var srAmmo = new AmmoPhysicsInput { Name = "9x39 FMJ", Caliber = "Caliber9x39", BulletMassGrams = 15.5, InitialSpeedMps = 330, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.0 };
            var tplMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.25, BarrelLengthIn = 7.9, PresetBarrelLengthIn = 7.9, RefBarrelLengthIn = 7.9, StockType = StockType.FoldedOrNone, HandguardReachM = 0.224, TotalErgonomics = 50 };
            var rigidMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.25, BarrelLengthIn = 8.4, PresetBarrelLengthIn = 8.4, RefBarrelLengthIn = 7.9, StockType = StockType.FoldedOrNone, HandguardReachM = 0.224, MeasuredMuzzleDistM = 0.453, TotalErgonomics = 50 };
            double lTpl = PhysicsSynthesizer.Synthesize(srSpec, srAmmo, tplMods, strictSandboxParity: false).HandLeverage;
            double lRig = PhysicsSynthesizer.Synthesize(srSpec, srAmmo, rigidMods, strictSandboxParity: false).HandLeverage;
            double pct = Math.Abs(lRig - lTpl) / lTpl * 100.0;
            Record("NoStock Template vs 3D-Rigid Reach Parity (<=10%)", pct <= 10.0,
                $"SR-3M reach=22.4cm: Template={lTpl:F2}x vs 3D-Rigid={lRig:F2}x (diff={pct:F1}%)");
        }

        // 10. WeaponUiPreview.CloneMultipliers Reflection Completeness
        {
            MethodInfo? cloneMi = typeof(WeaponUiPreviewEvaluator).GetMethod("CloneMultipliers", BindingFlags.NonPublic | BindingFlags.Static);
            var dropped = new List<string>();
            if (cloneMi != null)
            {
                var src = new AdvancedMultipliers();
                PropertyInfo[] props = typeof(AdvancedMultipliers).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.CanRead && p.CanWrite && p.PropertyType == typeof(double)).ToArray();
                for (int i = 0; i < props.Length; i++)
                    props[i].SetValue(src, 1.2345 + i * 0.017);
                var dst = (AdvancedMultipliers)cloneMi.Invoke(null, new object[] { src })!;
                for (int i = 0; i < props.Length; i++)
                {
                    double sv = (double)props[i].GetValue(src)!;
                    double dv = (double)props[i].GetValue(dst)!;
                    if (Math.Abs(sv - dv) > 1e-9)
                        dropped.Add(props[i].Name);
                }
            }
            Record("AdvancedMultipliers Clone Completeness", cloneMi != null && dropped.Count == 0,
                dropped.Count == 0 ? "all public properties preserved" : $"DROPPED: {string.Join(", ", dropped)}");
        }

        // 11. WeaponHandlingModel Baseline Reference Sanity (M4A1 reference == 1.00)
        {
            var m4Spec = new WeaponArchetype { Name = "M4A1", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var m4Ammo = new AmmoPhysicsInput { Name = "5.56", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var m4Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.60, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 16.0, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.28, TotalErgonomics = 55 };
            var snap = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Mods, strictSandboxParity: false);
            var hndl = WeaponHandlingModel.EvaluateHandling(snap, 55, false, Stance.Standing, 1.0, 1.0);
            bool ok = Math.Abs(hndl.HandlingEffort - 1.0) <= 0.12 && hndl.AdsSpeedMult >= 0.96 && hndl.AdsSpeedMult <= 1.04;
            Record("WeaponHandlingModel Reference Baseline (~1.00)", ok,
                $"M4A1(3.6kg, I_p={snap.PitchInertia:F2}, Bal={snap.StandingCantileverNm:F1}Nm) Effort={hndl.HandlingEffort:F3} ADS={hndl.AdsSpeedMult:F3}x");
        }

        // 12. BallisticData Real 12/70 8.5mm Magnum 00 Buckshot Fidelity (real EFT Weight=0.059kg -> no fake +45% inflation)
        {
            var buck85 = new AmmoPhysicsInput { Name = "12/70 8.5mm Magnum", Caliber = "Caliber12g", BulletMassGrams = 3.38, ProjectileCount = 8, InitialSpeedMps = 385, CartridgeWeightKg = 0.059, BulletDiameterMm = 8.5 };
            var san = buck85.EvaluateSanitized(strictSandboxParity: false);
            double ejectaG = san.EjectaKg * 1000.0;
            bool ok = ejectaG >= 27.0 && ejectaG <= 31.0;
            Record("BallisticData 8.5mm Magnum Ejecta Fidelity", ok,
                $"8x3.38g=27.04g+wad (shell=59g) -> Ejecta={ejectaG:F1}g (tag='{san.RuleTag}', expected 27..31g)");
        }

        // 13. 300 RPM Semi-Auto Tap-Fire Burst Continuation (0.18s vs 0.22s conflict)
        {
            var spec = new WeaponArchetype { Name = "Semi300", Action = ActionType.DirectImpingement, Rpm = 300, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var ammo = new AmmoPhysicsInput { Name = "5.56", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.8, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 16.0, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.28, TotalErgonomics = 55 };
            var sim = new RecoilSimulator(spec, ammo, mods, seed: 42, strictSandboxParity: false);
            FieldInfo? burstCountFi = typeof(RecoilSimulator).GetField("_burstShotCount", BindingFlags.NonPublic | BindingFlags.Instance);
            int maxBurstSeen = 0;
            for (int shot = 0; shot < 4; shot++)
            {
                sim.FireShot();
                if (burstCountFi != null)
                    maxBurstSeen = Math.Max(maxBurstSeen, (int)burstCountFi.GetValue(sim)!);
                for (int t = 0; t < 40; t++) sim.Step(0.005, isTriggerHeld: false); // 0.200s = 300 RPM
            }
            Record("300 RPM Semi-Auto Burst Count Continuity", maxBurstSeen >= 4,
                $"4 taps at 0.20s interval -> max _burstShotCount={maxBurstSeen} (expected 4)");
        }

        Console.WriteLine($"\nInvariant Summary: {passed} PASSED, {failed} FAILED (out of {passed + failed})");
        return (strict && failed > 0) ? 1 : 0;
    }
}
