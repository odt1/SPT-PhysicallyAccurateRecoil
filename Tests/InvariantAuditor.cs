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
                double p = PhysicsSynthesizer.Synthesize(spec, ammo, m).TotalImpulseNs;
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
                double lev = PhysicsSynthesizer.Synthesize(spec, ammo, m).HandLeverage;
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
                var sim = new RecoilSimulator(spec, ammo, mods, seed: 7);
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
            int testedActions = 0;
            var ammo = new AmmoPhysicsInput { Name = "9x19", Caliber = "Caliber9x19PARA", BulletMassGrams = 7.5, InitialSpeedMps = 360, CartridgeWeightKg = 0.012, BulletDiameterMm = 9.0 };
            var mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.0, BarrelLengthIn = 10.0, PresetBarrelLengthIn = 10.0, RefBarrelLengthIn = 10.0, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.24, TotalErgonomics = 60 };
            foreach (ActionType act in Enum.GetValues<ActionType>())
            {
                if (act == ActionType.BoltAction) continue;
                testedActions++;
                bool isPst = act == ActionType.PistolTiltBarrel;
                var sp = new WeaponArchetype { Name = act.ToString(), Action = act, Rpm = 700, IsPistol = isPst, BoreOffsetInlineM = 0.020, BcgMassKg = 0.35, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 10.0, DefaultStockType = isPst ? StockType.FoldedOrNone : StockType.Inline };
                var s1 = PhysicsSynthesizer.Synthesize(sp, ammo, mods, new AdvancedMultipliers { GlobalRecoilScale = 1.0 });
                var s2 = PhysicsSynthesizer.Synthesize(sp, ammo, mods, new AdvancedMultipliers { GlobalRecoilScale = 1.5 });
                double r1 = s1.BcgImpulseNs / Math.Max(1e-6, s1.TotalImpulseNs);
                double r2 = s2.BcgImpulseNs / Math.Max(1e-6, s2.TotalImpulseNs);
                if (Math.Abs(r2 - r1) > 0.015)
                    brokenActions.Add($"{act}(1x={r1:F3} vs 1.5x={r2:F3})");
            }
            Record("GlobalRecoilScale BCG Ratio Homogeneity", brokenActions.Count == 0,
                brokenActions.Count == 0 ? $"all {testedActions} reciprocating actions invariant" : "BROKEN: " + string.Join(", ", brokenActions));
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
            var sBase = PhysicsSynthesizer.Synthesize(spec, ammo, BaseMods(), mZero);
            var leaks = new List<string>();
            void TestLeak(string fieldName, Action<WeaponModInput> mutate)
            {
                var mod = BaseMods();
                mutate(mod);
                var sMut = PhysicsSynthesizer.Synthesize(spec, ammo, mod, mZero);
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
                    double errMin = Math.Abs(eMin.ElbowAngleDeg - SupportArmBiomechanics.SupportOptimalMinElbowDeg);
                    double errMax = Math.Abs(eMax.ElbowAngleDeg - SupportArmBiomechanics.SupportOptimalMaxElbowDeg);
                    double errLim = Math.Abs(eLim.ElbowAngleDeg - SupportArmBiomechanics.SupportOverExtendedElbowDeg);
                    if (errMin > 2.0 || errMax > 2.0 || errLim > 3.0 || eLim.ExtensionRatio > 1.005)
                        errs.Add($"{(left ? "L" : "R")}-{(ads ? "ADS" : "Hip")}(min={eMin.ElbowAngleDeg:F1}d/{SupportArmBiomechanics.SupportOptimalMinElbowDeg:F0}, max={eMax.ElbowAngleDeg:F1}d/{SupportArmBiomechanics.SupportOptimalMaxElbowDeg:F0}, lim={eLim.ElbowAngleDeg:F1}d/{SupportArmBiomechanics.SupportOverExtendedElbowDeg:F0} ext={eLim.ExtensionRatio:F3})");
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
                $"M4A1(drop=28mm) h={m4.BoreHm:F1}mm");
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
            double lTpl = PhysicsSynthesizer.Synthesize(srSpec, srAmmo, tplMods).HandLeverage;
            double lRig = PhysicsSynthesizer.Synthesize(srSpec, srAmmo, rigidMods).HandLeverage;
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
            var snap = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Mods);
            var hndl = WeaponHandlingModel.EvaluateHandling(snap, 55, false, Stance.Standing, 1.0, 1.0);
            bool ok = Math.Abs(hndl.HandlingEffort - 1.0) <= 0.12 && hndl.AdsSpeedMult >= 0.96 && hndl.AdsSpeedMult <= 1.04;
            Record("WeaponHandlingModel Reference Baseline (~1.00)", ok,
                $"M4A1(3.6kg, I_p={snap.PitchInertia:F2}, Bal={snap.StandingCantileverNm:F1}Nm) Effort={hndl.HandlingEffort:F3} ADS={hndl.AdsSpeedMult:F3}x");
        }

        // 12. BallisticData Real 12/70 8.5mm Magnum 00 Buckshot Fidelity (real EFT Weight=0.059kg -> no fake +45% inflation)
        {
            var buck85 = new AmmoPhysicsInput { Name = "12/70 8.5mm Magnum", Caliber = "Caliber12g", BulletMassGrams = 3.38, ProjectileCount = 8, InitialSpeedMps = 385, CartridgeWeightKg = 0.059, BulletDiameterMm = 8.5 };
            var san = buck85.EvaluateSanitized();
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
            var sim = new RecoilSimulator(spec, ammo, mods, seed: 42);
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

        // 14. Braked Full-Auto Floor (prevents triple-stacked auto-brace laser-beam collapse on M4A1 / X-17)
        {
            var m4Spec = new WeaponArchetype { Name = "M4A1Braked", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var m4Ammo = new AmmoPhysicsInput { Name = "5.56 M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var m4Braked = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.45, BarrelLengthIn = 10.3, PresetBarrelLengthIn = 10.3, RefBarrelLengthIn = 16.0,
                MuzzleType = MuzzleType.Compensator, MuzzleRecoilPct = -8.0, StockType = StockType.Inline, StockRecoilPct = -22.0,
                HasButtpad = true, ButtpadRecoilPct = -3.0, HasAdjustableGasBlock = true, GasBlockRecoilPct = -3.0,
                ForegripStyle = ForegripStyle.Angled, HandguardReachM = 0.25, TotalErgonomics = 65
            };
            var simM4 = new RecoilSimulator(m4Spec, m4Ammo, m4Braked, seed: 11);
            simM4.Operator.Stance = Stance.Standing;
            simM4.Operator.Ads = true;
            double dtShotM4 = 60.0 / 800.0;
            for (int r = 0; r < 30; r++)
            {
                simM4.FireShot();
                int steps = (int)Math.Round(dtShotM4 / 0.005);
                for (int t = 0; t < steps; t++) simM4.Step(0.005, isTriggerHeld: true);
            }
            for (int t = 0; t < 160; t++) simM4.Step(0.005, isTriggerHeld: false);
            double m4PerRd = (simM4.TotalMuzzlePitchRad * SafeMath.RadToDeg) / 30.0;

            var x17Spec = new WeaponArchetype { Name = "X17Braked", Action = ActionType.ShortStrokePiston, Rpm = 600, BoreOffsetInlineM = 0.020, BcgMassKg = 0.56, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.Inline };
            var x17Ammo = new AmmoPhysicsInput { Name = "7.62x51 M80", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.62 };
            var x17Braked = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 6.88, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -10.0, StockType = StockType.Inline, StockRecoilPct = -25.0,
                HasButtpad = true, ForegripStyle = ForegripStyle.Angled, HandguardReachM = 0.22, TotalErgonomics = 28
            };
            var simX17 = new RecoilSimulator(x17Spec, x17Ammo, x17Braked, seed: 12);
            simX17.Operator.Stance = Stance.Standing;
            simX17.Operator.Ads = true;
            double dtShotX17 = 60.0 / 600.0;
            for (int r = 0; r < 20; r++)
            {
                simX17.FireShot();
                int steps = (int)Math.Round(dtShotX17 / 0.005);
                for (int t = 0; t < steps; t++) simX17.Step(0.005, isTriggerHeld: true);
            }
            for (int t = 0; t < 160; t++) simX17.Step(0.005, isTriggerHeld: false);
            double x17PerRd = (simX17.TotalMuzzlePitchRad * SafeMath.RadToDeg) / 20.0;

            Record("Braked Full-Auto Climb Floor (no laser collapse)", m4PerRd >= 0.15 && x17PerRd >= 0.34,
                $"M4A1(braked 30rd)={m4PerRd:F2}d/rd (>=0.15), X-17(.308 braked 20rd)={x17PerRd:F2}d/rd (>=0.34)");
        }

        // 15. Heavy-Rifle Upward-Flip & Standing Knockback (3D-Rigid I_p~4.5 Mk-18 .338 LM)
        {
            var mk18Spec = new WeaponArchetype { Name = "Mk18", Action = ActionType.ShortStrokePiston, Rpm = 450, BoreOffsetInlineM = 0.019, BcgMassKg = 0.70, BcgHeightOffsetM = 0.003, RefBarrelLengthIn = 24.0, DefaultStockType = StockType.Inline };
            var lmAmmo = new AmmoPhysicsInput { Name = ".338 LM FMJ", Caliber = "Caliber86x70", BulletMassGrams = 16.2, InitialSpeedMps = 910, CartridgeWeightKg = 0.044, BulletDiameterMm = 8.6 };
            var mk18Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 10.45, BarrelLengthIn = 24.0, PresetBarrelLengthIn = 24.0, RefBarrelLengthIn = 24.0,
                MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -8.0, StockType = StockType.Inline, StockRecoilPct = -25.0,
                HasButtpad = true, HandguardReachM = 0.30, MeasuredMuzzleDistM = 1.15, TotalErgonomics = 25,
                // Realistic 3D-Rigid inertia (I_p ~ 4.5 kg*m^2) matching live suppressed Mk-18 capture
                Mass3D = new MassDistribution3D(
                    measuredModCount: 6, fixedModMassKg: 7.45,
                    sumMx: 0.0, sumMy: -0.05, sumMz: 7.45 * 0.62,
                    sumMxx: 0.004, sumMyy: 0.025, sumMzz: 7.45 * (0.62 * 0.62 + 0.075),
                    magX: 0.0, magY: -0.08, magZ: 0.38, receiverZ: 0.40,
                    aboveBoreMassKg: 0.85, belowBoreMassKg: 4.50, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.02)
            };
            var simMk18 = new RecoilSimulator(mk18Spec, lmAmmo, mk18Mods, seed: 13);
            simMk18.Operator.Stance = Stance.Standing;
            simMk18.Operator.Ads = true;
            simMk18.FireShot();
            double peakHandP = 0.0;
            for (int t = 0; t < 200; t++)
            {
                var o = simMk18.Step(0.005, isTriggerHeld: false);
                peakHandP = Math.Max(peakHandP, o.HandPitchDeg);
            }
            double climbDeg = simMk18.TotalMuzzlePitchRad * SafeMath.RadToDeg;
            double endSplit = Math.Abs(simMk18.HandPitchViewRad * SafeMath.RadToDeg);
            Record("Heavy-Rifle Upward Flip & Settle (Mk-18 .338 LM)", peakHandP >= 0.70 && climbDeg >= 2.8 && endSplit < 0.08,
                $"Mk-18(10.45kg, I_p={simMk18.Snapshot.PitchInertia:F2}): Climb={climbDeg:F2}d (>=2.8), Peak HandP={peakHandP:F2}d (>=0.70), EndSplit={endSplit:F3}d (<0.08)");
        }

        // 16. Bullpup Barrel-Overhang Invariance (adding barrel/suppressor length must NOT penalize RFB reach)
        {
            var rfbSpec = new WeaponArchetype { Name = "RFB", Action = ActionType.ShortStrokePiston, Rpm = 700, IsBullpup = true, BoreOffsetInlineM = 0.022, BcgMassKg = 0.55, RefBarrelLengthIn = 18.0, DefaultStockType = StockType.Inline, HasIntegralStock = true };
            var m80 = new AmmoPhysicsInput { Name = "7.62x51", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.62 };
            var shortM = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.12, BarrelLengthIn = 18.0, PresetBarrelLengthIn = 18.0, RefBarrelLengthIn = 18.0, StockType = StockType.Inline, StockRecoilPct = -20, HandguardReachM = 0.134, MeasuredMuzzleDistM = 0.58, TotalErgonomics = 60 };
            var longM = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.12, BarrelLengthIn = 18.0, PresetBarrelLengthIn = 18.0, RefBarrelLengthIn = 18.0, StockType = StockType.Inline, StockRecoilPct = -20, HandguardReachM = 0.134, MeasuredMuzzleDistM = 0.85, TotalErgonomics = 60 };
            double levShort = PhysicsSynthesizer.Synthesize(rfbSpec, m80, shortM).HandLeverage;
            double levLong = PhysicsSynthesizer.Synthesize(rfbSpec, m80, longM).HandLeverage;
            double diff = Math.Abs(levLong - levShort);
            Record("Bullpup Barrel-Overhang Reach Invariance (RFB)", diff < 1e-6 && levLong >= 0.90,
                $"RFB(reach=13.4cm): L_muz=58cm lev={levShort:F3}x vs L_muz=85cm lev={levLong:F3}x (diff={diff:E1}, >=0.90x)");
        }

        // 17. Top-Heavy Optic Stack Under Heavy Lower Chassis (Cursed M700 Pro700 regression)
        {
            var m700Spec = new WeaponArchetype { Name = "M700Cursed", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.Inline };
            var m80 = new AmmoPhysicsInput { Name = "7.62x51", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.62 };
            // Heavy Pro700 lower chassis pulls net CoM Y to -1.1 cm despite 2.16 kg of stacked optics above bore!
            var cursedMods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 7.90, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0,
                BarrelWeightKg = 1.20, MuzzleType = MuzzleType.Suppressor, MuzzleWeightKg = 0.68, StockType = StockType.Inline, StockWeightKg = 1.25,
                OpticWeightKg = 2.16, TotalErgonomics = 41, AmmoMassKg = 0.12, MeasuredMuzzleDistM = 0.997,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 7, fixedModMassKg: 6.10,
                    sumMx: 0.0, sumMy: 2.16 * 0.085 + 3.94 * (-0.068), sumMz: 6.10 * 0.60,
                    sumMxx: 0.002, sumMyy: 2.16 * (0.085 * 0.085) + 3.94 * (0.068 * 0.068), sumMzz: 6.10 * (0.60 * 0.60),
                    magX: 0.0, magY: -0.07, magZ: 0.34, receiverZ: 0.35,
                    aboveBoreMassKg: 2.16, belowBoreMassKg: 3.94, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.02)
            };
            var sCursed = PhysicsSynthesizer.Synthesize(m700Spec, m80, cursedMods);
            var hCursed = WeaponHandlingModel.EvaluateHandling(sCursed, 41, false, Stance.Standing, 1.0, 1.0);
            double holdCursed = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(sCursed, 41, false, 1.0);

            var cleanMods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.95, BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0,
                StockType = StockType.Inline, OpticWeightKg = 0.32, TotalErgonomics = 60,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 4, fixedModMassKg: 2.20,
                    sumMx: 0.0, sumMy: 0.32 * 0.055 + 1.88 * (-0.035), sumMz: 2.20 * 0.44,
                    sumMxx: 0.0, sumMyy: 0.32 * (0.055 * 0.055) + 1.88 * (0.035 * 0.035), sumMzz: 2.20 * (0.44 * 0.44),
                    magX: 0.0, magY: -0.07, magZ: 0.34, receiverZ: 0.32,
                    aboveBoreMassKg: 0.32, belowBoreMassKg: 1.88, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.02)
            };
            var sClean = PhysicsSynthesizer.Synthesize(m700Spec, m80, cleanMods);
            bool ok = sCursed.TopHeavyLoad >= 0.65 && hCursed.SwayRollMult >= 2.40 && holdCursed <= 18.5 && sClean.TopHeavyLoad < 0.01;
            Record("Top-Heavy Optic Stack Under Heavy Chassis", ok,
                $"Cursed(2.16kg opt, CoM_y={sCursed.ComYMeters * 100:+0.0;-0.0}cm): TopH={sCursed.TopHeavyLoad * 100:F0}%, Roll={hCursed.SwayRollMult:F2}x, Hold={holdCursed:F1}s | Clean(0.32kg): TopH={sClean.TopHeavyLoad * 100:F0}%");
        }

        // 18. RedirectedBolt (KRISS Vector) Vertical-Track Chatter & Cheek-Shock Ordering
        {
            var ammo45 = new AmmoPhysicsInput { Name = ".45 ACP", Caliber = "Caliber1143x23ACP", BulletMassGrams = 14.9, InitialSpeedMps = 260, CartridgeWeightKg = 0.021, BulletDiameterMm = 11.43 };
            var mods45 = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.70, BarrelLengthIn = 6.7, PresetBarrelLengthIn = 6.7, RefBarrelLengthIn = 6.7, StockType = StockType.Inline, StockRecoilPct = -20, HandguardReachM = 0.16, TotalErgonomics = 65 };
            var vecSpec = new WeaponArchetype { Name = "Vector45", Action = ActionType.RedirectedBolt, Rpm = 1100, BoreOffsetInlineM = 0.011, BcgMassKg = 0.45, BcgHeightOffsetM = 0.002, RefBarrelLengthIn = 6.7, DefaultStockType = StockType.Inline };
            var sbSpec = new WeaponArchetype { Name = "Blowback45", Action = ActionType.StraightBlowback, Rpm = 1100, BoreOffsetInlineM = 0.011, BcgMassKg = 0.45, BcgHeightOffsetM = 0.008, RefBarrelLengthIn = 6.7, DefaultStockType = StockType.Inline };
            var sVec = PhysicsSynthesizer.Synthesize(vecSpec, ammo45, mods45);
            var sSb = PhysicsSynthesizer.Synthesize(sbSpec, ammo45, mods45);
            bool ok = sVec.BcgChatterMult <= sSb.BcgChatterMult * 0.55 && sVec.CheekShockFactor <= sSb.CheekShockFactor * 0.65;
            Record("RedirectedBolt (Vector) Chatter & Cheek-Shock Ordering", ok,
                $"Vector chatter={sVec.BcgChatterMult:F2} vs Blowback={sSb.BcgChatterMult:F2} | shock={sVec.CheekShockFactor:F2} vs {sSb.CheekShockFactor:F2}");
        }

        // 19. Unstocked Pistol ADS Ceiling (no +14% double-dip over EFT lightweight native ADS)
        {
            var g19Spec = new WeaponArchetype { Name = "Glock19X", Action = ActionType.PistolTiltBarrel, Rpm = 400, IsPistol = true, BoreOffsetInlineM = 0.022, BcgMassKg = 0.32, RefBarrelLengthIn = 4.0, DefaultStockType = StockType.FoldedOrNone };
            var a9 = new AmmoPhysicsInput { Name = "9x19", Caliber = "Caliber9x19PARA", BulletMassGrams = 7.5, InitialSpeedMps = 360, CartridgeWeightKg = 0.012, BulletDiameterMm = 9.0 };
            var mG19 = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.05, BarrelLengthIn = 4.0, PresetBarrelLengthIn = 4.0, RefBarrelLengthIn = 4.0, StockType = StockType.FoldedOrNone, TotalErgonomics = 85 };
            var sG19 = PhysicsSynthesizer.Synthesize(g19Spec, a9, mG19);
            var hG19 = WeaponHandlingModel.EvaluateHandling(sG19, 85, true, Stance.Standing, 1.0, 1.0);
            Record("Unstocked Pistol ADS Ceiling (<= 1.02x)", hG19.AdsSpeedMult <= 1.02 && hG19.AdsSpeedMult >= 0.95,
                $"Glock19X(1.05kg): ADS={hG19.AdsSpeedMult:F3}x (expected 0.95..1.02x)");
        }

        // 20. Native LMG Belt-Box SideRailMx Isolation (M249/RPD belt boxes must not create steady sideways drift)
        {
            var m249Spec = new WeaponArchetype { Name = "M249", Action = ActionType.LongStrokePiston, Rpm = 850, BoreOffsetInlineM = 0.023, BcgMassKg = 0.68, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb };
            var a556 = new AmmoPhysicsInput { Name = "5.56", Caliber = "Caliber556x45NATO", BulletMassGrams = 3.4, InitialSpeedMps = 966, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var m249Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 11.27, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0,
                StockType = StockType.DropComb, StockRecoilPct = -22, AmmoMassKg = 2.40, TotalErgonomics = 35,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 5, fixedModMassKg: 5.80,
                    sumMx: -2.40 * 0.095, sumMy: -5.80 * 0.045, sumMz: 5.80 * 0.52,
                    sumMxx: 2.40 * (0.095 * 0.095), sumMyy: 5.80 * (0.045 * 0.045), sumMzz: 5.80 * (0.52 * 0.52),
                    magX: -0.095, magY: -0.08, magZ: 0.44, receiverZ: 0.42,
                    aboveBoreMassKg: 0.0, belowBoreMassKg: 5.80, offAxisMassKg: 0.0,
                    hasSideRailMx: true, sideRailMx: 0.0)
            };
            var sM249 = PhysicsSynthesizer.Synthesize(m249Spec, a556, m249Mods);
            Record("LMG Belt-Box SideRailMx Isolation (AsymYaw == 0)", Math.Abs(sM249.AsymYawLeverM) < 1e-6,
                $"M249(CoM_x={sM249.ComXMeters * 100:+0.0;-0.0}cm, sideRailMx=0): AsymYawLeverM={sM249.AsymYawLeverM * 1000:F2}mm");
        }

        // 21. Anti-Materiel Standing Knockback vs Bipod Offload (CheyTac M200 .408, 14.6kg, I_p~7.5)
        {
            var m200Spec = new WeaponArchetype { Name = "CheyTacM200", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, BcgMassKg = 0.0, RefBarrelLengthIn = 29.0, DefaultStockType = StockType.Inline };
            var ammo408 = new AmmoPhysicsInput { Name = ".408 CheyTac", Caliber = "Caliber408CheyTac", BulletMassGrams = 27.15, InitialSpeedMps = 915, CartridgeWeightKg = 0.068, BulletDiameterMm = 10.36 };
            var m200Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 14.60, BarrelLengthIn = 29.0, PresetBarrelLengthIn = 29.0, RefBarrelLengthIn = 29.0,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -10.0, StockType = StockType.Inline, StockRecoilPct = -25.0,
                HasButtpad = true, HandguardReachM = 0.34, MeasuredMuzzleDistM = 1.38, TotalErgonomics = 18,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 6, fixedModMassKg: 10.60,
                    sumMx: 0.0, sumMy: -0.08, sumMz: 10.60 * 0.68,
                    sumMxx: 0.008, sumMyy: 0.045, sumMzz: 10.60 * (0.68 * 0.68 + 0.14),
                    magX: 0.0, magY: -0.09, magZ: 0.42, receiverZ: 0.44,
                    aboveBoreMassKg: 1.10, belowBoreMassKg: 6.50, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.02)
            };

            var simStand = new RecoilSimulator(m200Spec, ammo408, m200Mods, seed: 21);
            simStand.Operator.Stance = Stance.Standing;
            simStand.Operator.Ads = true;
            simStand.FireShot();
            double peakStandHandP = 0.0;
            for (int t = 0; t < 240; t++)
            {
                var o = simStand.Step(0.005, isTriggerHeld: false);
                peakStandHandP = Math.Max(peakStandHandP, o.HandPitchDeg);
            }
            double standClimb = simStand.TotalMuzzlePitchRad * SafeMath.RadToDeg;
            double standSplit = Math.Abs(simStand.HandPitchViewRad * SafeMath.RadToDeg);

            var simBipod = new RecoilSimulator(m200Spec, ammo408, m200Mods, seed: 21);
            simBipod.Operator.Stance = Stance.BipodLoaded;
            simBipod.Operator.Ads = true;
            simBipod.FireShot();
            for (int t = 0; t < 240; t++) simBipod.Step(0.005, isTriggerHeld: false);
            double bipodClimb = simBipod.TotalMuzzlePitchRad * SafeMath.RadToDeg;

            bool ok = standClimb >= 7.0 && peakStandHandP >= 1.20 && standSplit < 0.08 && bipodClimb <= standClimb * 0.40;
            Record("Anti-Materiel Standing Knockback vs Bipod (M200 .408)", ok,
                $"M200(14.6kg, I_p={simStand.Snapshot.PitchInertia:F2}, p={simStand.Snapshot.TotalImpulseNs:F1}Ns): Stand Climb={standClimb:F2}d (>=7.0), PeakP={peakStandHandP:F2}d (>=1.20), Split={standSplit:F3}d | Bipod={bipodClimb:F2}d (<=40%)");
        }

        // 22. Stockless TOZ-106 ADS/Sway Penalty & Neuromuscular Pistol ADS Cap
        {
            var tozSpec = new WeaponArchetype { Name = "TOZ106", Action = ActionType.BoltAction, Rpm = 45, BoreOffsetInlineM = 0.022, BcgMassKg = 0.0, RefBarrelLengthIn = 11.6, DefaultStockType = StockType.FoldedOrNone };
            var a20g = new AmmoPhysicsInput { Name = "20/70 Buck", Caliber = "Caliber20g", BulletMassGrams = 24.0, InitialSpeedMps = 400, CartridgeWeightKg = 0.036, BulletDiameterMm = 15.6 };
            var tozMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.80, BarrelLengthIn = 11.6, PresetBarrelLengthIn = 11.6, RefBarrelLengthIn = 11.6, StockType = StockType.FoldedOrNone, TotalErgonomics = 62 };
            var sToz = PhysicsSynthesizer.Synthesize(tozSpec, a20g, tozMods);
            var hToz = WeaponHandlingModel.EvaluateHandling(sToz, 62, isPistol: false, Stance.Standing, 1.0, 1.0);
            double cappedHigh = WeaponHandlingModel.ApplyNeuromuscularAimSpeedCap(4.0);
            double cappedMid = WeaponHandlingModel.ApplyNeuromuscularAimSpeedCap(1.5);
            bool ok = hToz.AdsSpeedMult <= 0.92 && hToz.SwayPitchMult >= 1.02 && cappedHigh <= 2.35 && Math.Abs(cappedMid - 1.5) < 1e-9;
            Record("Stockless Carbine ADS/Sway & Neuromuscular ADS Cap", ok,
                $"TOZ-106(folded 2.8kg): ADS={hToz.AdsSpeedMult:F3}x (<=0.92), SwayP={hToz.SwayPitchMult:F3}x (>=1.02) | Cap(4.0)={cappedHigh:F2} (<=2.35), Cap(1.5)={cappedMid:F2}");
        }

        // 23. Extreme Duplet Obrez Anatomical Stops (no 160mm shoulder clip or 14 deg cervical snap)
        {
            var obrezSpec = new WeaponArchetype { Name = "MP43Obrez", Action = ActionType.BoltAction, Rpm = 120, BoreOffsetInlineM = 0.026, BcgMassKg = 0.0, RefBarrelLengthIn = 12.2, DefaultStockType = StockType.FoldedOrNone };
            var a12g = new AmmoPhysicsInput { Name = "12/70 Slug", Caliber = "Caliber12g", BulletMassGrams = 32.0, InitialSpeedMps = 430, CartridgeWeightKg = 0.050, BulletDiameterMm = 18.5 };
            var obrezMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.20, BarrelLengthIn = 12.2, PresetBarrelLengthIn = 12.2, RefBarrelLengthIn = 12.2, StockType = StockType.FoldedOrNone, TotalErgonomics = 58 };
            var simOb = new RecoilSimulator(obrezSpec, a12g, obrezMods, seed: 23);
            simOb.Operator.Stance = Stance.Standing;
            simOb.Operator.Ads = true;
            simOb.FireShot(externalStrengthScale: 1.85);
            double maxZMm = 0.0, maxShockDeg = 0.0, maxHandPDeg = 0.0;
            for (int t = 0; t < 260; t++)
            {
                var o = simOb.Step(0.005, isTriggerHeld: false);
                maxZMm = Math.Max(maxZMm, o.HandPosZMeters * 1000.0);
                maxShockDeg = Math.Max(maxShockDeg, Math.Abs(o.CheekShockDeg));
                maxHandPDeg = Math.Max(maxHandPDeg, Math.Abs(o.HandPitchDeg));
            }
            double endSplit = Math.Abs(simOb.ElasticPitchRad * SafeMath.RadToDeg);
            bool ok = maxZMm <= 105.5 && maxShockDeg <= 5.8 && maxHandPDeg <= 32.5 && endSplit < 0.15;
            Record("Duplet Obrez Anatomical Stops (HandZ/Shock/HandP)", ok,
                $"Obrez(2.2kg duplet): HandZ={maxZMm:F1}mm (<=105.5), Shock={maxShockDeg:F2}d (<=5.8), HandP={maxHandPDeg:F1}d (<=32.5), Split={endSplit:F3}d");
        }

        // 24. Cloned .44 Magnum Mass/Velocity Restoration & Lever-Action Bore Height (M1894 regression)
        {
            var m1894Spec = new WeaponArchetype { Name = "Marlin1894", Action = ActionType.BoltAction, Rpm = 100, BoreOffsetInlineM = 0.020, BcgMassKg = 0.0, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.DropComb, HasIntegralStock = true };
            var wtt44Xp = new AmmoPhysicsInput { Name = ".44 Magnum Xtreme Penetrator", Caliber = "Caliber11x33R", BulletMassGrams = 10.15, InitialSpeedMps = 369.0, CartridgeWeightKg = 0.020, BulletDiameterMm = 10.09 };
            var sub44 = new AmmoPhysicsInput { Name = ".44 Magnum Subsonic", Caliber = "Caliber11x33R", BulletMassGrams = 15.55, InitialSpeedMps = 310.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 10.90 };
            var m1894Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, DirectSpeedFactor = 1.142, TotalWeaponWeightKg = 4.16,
                BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0,
                MuzzleType = MuzzleType.Compensator, MuzzleRecoilPct = -5.0,
                StockType = StockType.DropComb, StockRecoilPct = -18.0, HasButtpad = true,
                MeasuredButtpadDropM = 0.074, HandguardReachM = 0.23, TotalErgonomics = 43
            };
            var san44 = wtt44Xp.EvaluateSanitized();
            var sanSub = sub44.EvaluateSanitized();
            var simM1894 = new RecoilSimulator(m1894Spec, wtt44Xp, m1894Mods, seed: 24);
            simM1894.Operator.Stance = Stance.Standing;
            simM1894.Operator.Ads = true;
            simM1894.FireShot();
            for (int t = 0; t < 200; t++) simM1894.Step(0.005, isTriggerHeld: false);
            double climbDeg = simM1894.TotalMuzzlePitchRad * SafeMath.RadToDeg;
            double hMm = simM1894.Snapshot.BoreOffsetM * 1000.0;
            bool ok = san44.SanitizedProjectileGrams >= 15.0
                && san44.PowderKg >= 0.00125
                && san44.EffectiveVelocityMps >= 440.0
                && !sanSub.WasSanitized
                && simM1894.Snapshot.TotalImpulseNs >= 8.8
                && hMm <= 34.0
                && climbDeg >= 1.00;
            Record("Cloned .44 Mag Mass/Velocity & Lever Bore Height (M1894)", ok,
                $"M1894(.44XP): m={san44.SanitizedProjectileGrams:F2}g pow={san44.PowderKg * 1000:F2}g v0={san44.EffectiveVelocityMps:F0}m/s p={simM1894.Snapshot.TotalImpulseNs:F2}Ns h={hMm:F1}mm Climb={climbDeg:F2}d (subsonic untouched={!sanSub.WasSanitized})");
        }

        // 25. First-Principles Barrel-Length Velocity Immunity (ItemPropertyBackport Mosin -19% vs M700 +10% regression)
        {
            var mosinSpec = new WeaponArchetype { Name = "Mosin20", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.022, BcgMassKg = 0.0, RefBarrelLengthIn = 20.2, DefaultStockType = StockType.DropComb };
            var m700Spec = new WeaponArchetype { Name = "M70020", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.022, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb };
            var t46m = new AmmoPhysicsInput { Name = "7.62x54R T-46M", Caliber = "Caliber762x54R", BulletMassGrams = 9.60, InitialSpeedMps = 800.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.92 };
            var m80 = new AmmoPhysicsInput { Name = "7.62x51 M80", Caliber = "Caliber762x51", BulletMassGrams = 9.50, InitialSpeedMps = 820.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };

            var mosinBadSf = new WeaponModInput { UseDirectLiveTotals = true, DirectSpeedFactor = 0.838, TotalWeaponWeightKg = 4.70, BarrelLengthIn = 20.2, PresetBarrelLengthIn = 20.2, RefBarrelLengthIn = 20.2, StockType = StockType.DropComb, StockRecoilPct = -20.0, HasButtpad = true };
            var mosinHighSf = new WeaponModInput { UseDirectLiveTotals = true, DirectSpeedFactor = 1.450, TotalWeaponWeightKg = 4.70, BarrelLengthIn = 20.2, PresetBarrelLengthIn = 20.2, RefBarrelLengthIn = 20.2, StockType = StockType.DropComb, StockRecoilPct = -20.0, HasButtpad = true };
            var mosinLong = new WeaponModInput { UseDirectLiveTotals = true, DirectSpeedFactor = 0.838, TotalWeaponWeightKg = 4.70, BarrelLengthIn = 28.7, PresetBarrelLengthIn = 28.7, RefBarrelLengthIn = 20.2, StockType = StockType.DropComb, StockRecoilPct = -20.0, HasButtpad = true };
            var m700BadSf = new WeaponModInput { UseDirectLiveTotals = true, DirectSpeedFactor = 1.118, TotalWeaponWeightKg = 4.70, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0, StockType = StockType.DropComb, StockRecoilPct = -20.0, HasButtpad = true };

            var sMosinLow = PhysicsSynthesizer.Synthesize(mosinSpec, t46m, mosinBadSf);
            var sMosinHigh = PhysicsSynthesizer.Synthesize(mosinSpec, t46m, mosinHighSf);
            var sMosinLong = PhysicsSynthesizer.Synthesize(mosinSpec, t46m, mosinLong);
            var sM700 = PhysicsSynthesizer.Synthesize(m700Spec, m80, m700BadSf);

            double sfDrift = Math.Abs(sMosinHigh.TotalImpulseNs - sMosinLow.TotalImpulseNs);
            double pairRatio = sM700.TotalImpulseNs / Math.Max(0.01, sMosinLow.TotalImpulseNs);
            bool monoBarrel = sMosinLong.ActualVelocityMps > sMosinLow.ActualVelocityMps + 35.0;
            bool ok = sfDrift < 1e-9 && pairRatio >= 0.95 && pairRatio <= 1.12 && monoBarrel;
            Record("Interior-Ballistics Velocity Immunity (Mosin vs M700)", ok,
                $"Mosin(20.2\" SF=0.838): v={sMosinLow.ActualVelocityMps:F0}m/s p={sMosinLow.TotalImpulseNs:F2}Ns vs M700(20.0\" SF=1.118): v={sM700.ActualVelocityMps:F0}m/s p={sM700.TotalImpulseNs:F2}Ns (ratio={pairRatio:F2}x, sfDrift={sfDrift:E1}, 28.7\" v={sMosinLong.ActualVelocityMps:F0}m/s)");
        }

        // 26. Late-Spray Stockless Monotonicity (P1-2: folded/stockless MUST climb strictly more than stocked on Shots 5-15)
        {
            (double latePerRd, double totalDeg) MeasureLateSpray(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 26);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                double dtShot = 60.0 / Math.Max(120.0, sp.Rpm);
                int stepsPerShot = Math.Max(1, (int)Math.Round(dtShot / 0.005));
                double pitchAtShot5 = 0.0;
                for (int r = 1; r <= 15; r++)
                {
                    if (r == 5)
                        pitchAtShot5 = sim.CamPitchViewRad * SafeMath.RadToDeg;
                    sim.FireShot();
                    for (int t = 0; t < stepsPerShot; t++)
                        sim.Step(0.005, isTriggerHeld: true);
                }
                for (int t = 0; t < 160; t++) sim.Step(0.005, isTriggerHeld: false);
                double total = sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
                return ((total - pitchAtShot5) / 11.0, total);
            }

            var aksSpec = new WeaponArchetype { Name = "AKS-74U", Action = ActionType.LongStrokePiston, Rpm = 650, BoreOffsetInlineM = 0.020, BcgMassKg = 0.45, BcgHeightOffsetM = 0.010, RefBarrelLengthIn = 8.1, DefaultStockType = StockType.WireOrFolding };
            var ammo545 = new AmmoPhysicsInput { Name = "5.45 PS", Caliber = "Caliber545x39", BulletMassGrams = 3.4, InitialSpeedMps = 890.0, CartridgeWeightKg = 0.010, BulletDiameterMm = 5.45 };
            var aksStocked = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.05, BarrelLengthIn = 8.1, PresetBarrelLengthIn = 8.1, RefBarrelLengthIn = 8.1, StockType = StockType.WireOrFolding, StockRecoilPct = -20.0, HandguardReachM = 0.18, TotalErgonomics = 62 };
            var aksFolded = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.05, BarrelLengthIn = 8.1, PresetBarrelLengthIn = 8.1, RefBarrelLengthIn = 8.1, StockType = StockType.FoldedOrNone, StockRecoilPct = 0.0, HandguardReachM = 0.18, TotalErgonomics = 62 };

            var uziSpec = new WeaponArchetype { Name = "UZI PRO", Action = ActionType.StraightBlowback, Rpm = 1075, BoreOffsetInlineM = 0.019, BcgMassKg = 0.42, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 4.5, DefaultStockType = StockType.WireOrFolding };
            var ammo9 = new AmmoPhysicsInput { Name = "9x19 Pst", Caliber = "Caliber9x19PARA", BulletMassGrams = 6.1, InitialSpeedMps = 457.0, CartridgeWeightKg = 0.010, BulletDiameterMm = 9.02 };
            var uziStocked = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.25, BarrelLengthIn = 4.5, PresetBarrelLengthIn = 4.5, RefBarrelLengthIn = 4.5, StockType = StockType.WireOrFolding, StockRecoilPct = -20.0, HandguardReachM = 0.14, TotalErgonomics = 72 };
            var uziFolded = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.25, BarrelLengthIn = 4.5, PresetBarrelLengthIn = 4.5, RefBarrelLengthIn = 4.5, StockType = StockType.FoldedOrNone, StockRecoilPct = 0.0, HandguardReachM = 0.14, TotalErgonomics = 72 };

            var aksSt = MeasureLateSpray(aksSpec, ammo545, aksStocked);
            var aksFd = MeasureLateSpray(aksSpec, ammo545, aksFolded);
            var uziSt = MeasureLateSpray(uziSpec, ammo9, uziStocked);
            var uziFd = MeasureLateSpray(uziSpec, ammo9, uziFolded);

            bool ok = aksFd.latePerRd > aksSt.latePerRd && aksFd.totalDeg > aksSt.totalDeg
                && uziFd.latePerRd > uziSt.latePerRd && uziFd.totalDeg > uziSt.totalDeg;
            Record("Late-Spray Stockless Monotonicity (AKS-74U & UZI PRO)", ok,
                $"AKS-74U Shots5-15: Fold={aksFd.latePerRd:F2}d/rd > Stock={aksSt.latePerRd:F2}d/rd (tot {aksFd.totalDeg:F1}d vs {aksSt.totalDeg:F1}d) | UZI PRO: Fold={uziFd.latePerRd:F2}d/rd > Stock={uziSt.latePerRd:F2}d/rd (tot {uziFd.totalDeg:F1}d vs {uziSt.totalDeg:F1}d)");
        }

        // 27. Downward-Stroke Passivity (P1-3: >60% of single-shot climb on .50 AE Deagle & RSh-12 happens during upward muzzle flip)
        {
            (double upFrac, double finalDeg, double apexDeg) MeasureUpwardClimbFraction(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 27);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                sim.FireShot();
                double peakEl = -1.0;
                double torsoAtApex = 0.0;
                for (int t = 0; t < 240; t++)
                {
                    sim.Step(RecoilSimulator.SubstepDt, isTriggerHeld: false);
                    double el = sim.ElasticPitchRad;
                    if (el > peakEl)
                    {
                        peakEl = el;
                        torsoAtApex = sim.TorsoPitchRad;
                    }
                }
                double finalClimb = sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
                double atApexDeg = torsoAtApex * SafeMath.RadToDeg;
                double frac = finalClimb > 1e-4 ? (atApexDeg / finalClimb) : 0.0;
                return (frac, finalClimb, peakEl * SafeMath.RadToDeg);
            }

            var deSpec = new WeaponArchetype { Name = "Deagle50", Action = ActionType.ShortStrokePiston, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.032, BcgMassKg = 0.48, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 6.0, DefaultStockType = StockType.FoldedOrNone };
            var deAmmo = new AmmoPhysicsInput { Name = ".50 AE", Caliber = "Caliber127x33", BulletMassGrams = 19.4, InitialSpeedMps = 440.0, CartridgeWeightKg = 0.028, BulletDiameterMm = 12.7 };
            var deMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.05, BarrelLengthIn = 6.0, PresetBarrelLengthIn = 6.0, RefBarrelLengthIn = 6.0, StockType = StockType.FoldedOrNone, TotalErgonomics = 64 };

            var rshSpec = new WeaponArchetype { Name = "RSh-12", Action = ActionType.BoltAction, Rpm = 200, IsPistol = true, BoreOffsetInlineM = 0.026, BcgMassKg = 0.0, RefBarrelLengthIn = 5.0, DefaultStockType = StockType.FoldedOrNone };
            var rshAmmo = new AmmoPhysicsInput { Name = "12.7x55 PS12B", Caliber = "Caliber127x55", BulletMassGrams = 33.0, InitialSpeedMps = 300.0, CartridgeWeightKg = 0.056, BulletDiameterMm = 12.7 };
            var rshMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.25, BarrelLengthIn = 5.0, PresetBarrelLengthIn = 5.0, RefBarrelLengthIn = 5.0, StockType = StockType.FoldedOrNone, TotalErgonomics = 55 };

            var de = MeasureUpwardClimbFraction(deSpec, deAmmo, deMods);
            var rsh = MeasureUpwardClimbFraction(rshSpec, rshAmmo, rshMods);
            bool ok = de.upFrac > 0.60 && rsh.upFrac > 0.60 && de.finalDeg > 0.8 && rsh.finalDeg > 0.8;
            Record("Downward-Stroke Passivity (>60% climb during upward flip)", ok,
                $"Deagle(.50AE): {de.upFrac * 100:F1}% upward (final={de.finalDeg:F2}d, apex={de.apexDeg:F1}d) | RSh-12(12.7x55): {rsh.upFrac * 100:F1}% upward (final={rsh.finalDeg:F2}d, apex={rsh.apexDeg:F1}d)");
        }

        // 28. Barrel-Length Momentum & Factory SBR/Snubnose Blast Monotonicity (P1-4)
        {
            var r54Spec = new WeaponArchetype { Name = "MosinSweep", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.022, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb };
            var a54 = new AmmoPhysicsInput { Name = "7.62x54R", Caliber = "Caliber762x54R", BulletMassGrams = 9.6, InitialSpeedMps = 800.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.92 };
            double P54(double bIn) => PhysicsSynthesizer.Synthesize(r54Spec, a54,
                new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.0, BarrelLengthIn = bIn, PresetBarrelLengthIn = bIn, RefBarrelLengthIn = 20.0, StockType = StockType.DropComb }).TotalImpulseNs;
            double p54_8 = P54(8.1), p54_16 = P54(16.0), p54_20 = P54(20.0), p54_28 = P54(28.0);

            var r556Spec = new WeaponArchetype { Name = "AR556Sweep", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var a556 = new AmmoPhysicsInput { Name = "5.56 M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            double P556(double bIn) => PhysicsSynthesizer.Synthesize(r556Spec, a556,
                new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.6, BarrelLengthIn = bIn, PresetBarrelLengthIn = bIn, RefBarrelLengthIn = 16.0, StockType = StockType.Inline }).TotalImpulseNs;
            double p556_10 = P556(10.3), p556_14 = P556(14.5), p556_20 = P556(20.0);

            // Factory SBR (AKS-74U 8.1" ref=8.1") vs full-length AK-74M (16.3" ref=16.3")
            var a545 = new AmmoPhysicsInput { Name = "5.45 PS", Caliber = "Caliber545x39", BulletMassGrams = 3.4, InitialSpeedMps = 890.0, CartridgeWeightKg = 0.010, BulletDiameterMm = 5.45 };
            var sAks74u = PhysicsSynthesizer.Synthesize(
                new WeaponArchetype { Name = "AKS-74U", Action = ActionType.LongStrokePiston, Rpm = 650, RefBarrelLengthIn = 8.1, DefaultStockType = StockType.WireOrFolding },
                a545, new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.9, BarrelLengthIn = 8.1, PresetBarrelLengthIn = 8.1, RefBarrelLengthIn = 8.1, StockType = StockType.WireOrFolding });
            var sAk74m = PhysicsSynthesizer.Synthesize(
                new WeaponArchetype { Name = "AK-74M", Action = ActionType.LongStrokePiston, Rpm = 650, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.Inline },
                a545, new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.6, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, StockType = StockType.Inline });

            // Factory snubnose (Chiappa Rhino 200DS 2.0" ref=2.0") vs Rhino 50DS (5.0" ref=5.0")
            var a357 = new AmmoPhysicsInput { Name = ".357 Mag", Caliber = "Caliber9x33R", BulletMassGrams = 10.2, InitialSpeedMps = 420.0, CartridgeWeightKg = 0.017, BulletDiameterMm = 9.07 };
            var sRhino2 = PhysicsSynthesizer.Synthesize(
                new WeaponArchetype { Name = "Rhino200DS", Action = ActionType.BoltAction, Rpm = 200, IsPistol = true, RefBarrelLengthIn = 2.0, DefaultStockType = StockType.FoldedOrNone },
                a357, new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.78, BarrelLengthIn = 2.0, PresetBarrelLengthIn = 2.0, RefBarrelLengthIn = 2.0, StockType = StockType.FoldedOrNone });
            var sRhino5 = PhysicsSynthesizer.Synthesize(
                new WeaponArchetype { Name = "Rhino50DS", Action = ActionType.BoltAction, Rpm = 200, IsPistol = true, RefBarrelLengthIn = 5.0, DefaultStockType = StockType.FoldedOrNone },
                a357, new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.95, BarrelLengthIn = 5.0, PresetBarrelLengthIn = 5.0, RefBarrelLengthIn = 5.0, StockType = StockType.FoldedOrNone });

            bool monoP = p54_8 <= p54_16 && p54_16 <= p54_20 && p54_20 <= p54_28
                && p556_10 <= p556_14 && p556_14 <= p556_20;
            bool blastOk = sAks74u.BlastConcussion > sAk74m.BlastConcussion * 1.15
                && sRhino2.BlastConcussion > sRhino5.BlastConcussion * 1.20;
            Record("Barrel-Length Momentum & SBR/Snubnose Blast Monotonicity", monoP && blastOk,
                $"54R p={p54_8:F2}<={p54_16:F2}<={p54_20:F2}<={p54_28:F2}Ns | 556 p={p556_10:F2}<={p556_14:F2}<={p556_20:F2}Ns | Blast AKS-74U={sAks74u.BlastConcussion:F2}>{sAk74m.BlastConcussion:F2}, Rhino2\"={sRhino2.BlastConcussion:F2}>{sRhino5.BlastConcussion:F2}");
        }

        // 29. 50 Hz vs 240 Hz Invariance on Obrez 12ga Duplet (P1-5: zero silent +/-12 deg clamp desync)
        {
            var obrezSpec = new WeaponArchetype { Name = "MP43Obrez", Action = ActionType.BoltAction, Rpm = 120, BoreOffsetInlineM = 0.026, BcgMassKg = 0.0, RefBarrelLengthIn = 12.2, DefaultStockType = StockType.FoldedOrNone };
            var a12g = new AmmoPhysicsInput { Name = "12/70 Slug", Caliber = "Caliber12g", BulletMassGrams = 32.0, InitialSpeedMps = 430.0, CartridgeWeightKg = 0.050, BulletDiameterMm = 18.5 };
            var obrezMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.20, BarrelLengthIn = 12.2, PresetBarrelLengthIn = 12.2, RefBarrelLengthIn = 12.2, StockType = StockType.FoldedOrNone, TotalErgonomics = 58 };

            (double camSum, double muzFinal) RunRate(int hz)
            {
                var sim = new RecoilSimulator(obrezSpec, a12g, obrezMods, seed: 29);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                sim.FireShot(externalStrengthScale: 1.85);
                double dt = 1.0 / hz;
                double cam = 0.0;
                for (int t = 0; t < hz; t++)
                    cam += sim.Step(dt, isTriggerHeld: false).DeltaCamPitchDeg;
                return (cam, sim.TotalMuzzlePitchRad * SafeMath.RadToDeg);
            }

            var r50 = RunRate(50);
            var r240 = RunRate(240);
            double camDiff = Math.Abs(r50.camSum - r240.camSum);
            double muzDiff = Math.Abs(r50.muzFinal - r240.muzFinal);
            double sync50 = Math.Abs(r50.camSum - r50.muzFinal);
            bool ok = camDiff < 0.05 && muzDiff < 0.05 && sync50 < 0.10;
            Record("50 Hz vs 240 Hz Invariance (Obrez 12ga Duplet)", ok,
                $"50Hz cam={r50.camSum:F2}d/muz={r50.muzFinal:F2}d vs 240Hz cam={r240.camSum:F2}d/muz={r240.muzFinal:F2}d (camDiff={camDiff:F4}d, sync50={sync50:F4}d)");
        }

        // 30. Bullpup Foregrip Reach Response (P1-6: sliding 14cm -> 24cm on MDR/AUG improves leverage instead of pinning at 1.15x)
        {
            double rf14 = SupportArmBiomechanics.ComputeSupportReachFactor(isBullpup: true, hasStock: true, muzzleDistM: 0.72, effectiveLopM: 0.35, reachM: 0.14);
            double rf24 = SupportArmBiomechanics.ComputeSupportReachFactor(isBullpup: true, hasStock: true, muzzleDistM: 0.72, effectiveLopM: 0.35, reachM: 0.24);
            double rfRfb = SupportArmBiomechanics.ComputeSupportReachFactor(isBullpup: true, hasStock: true, muzzleDistM: 0.85, effectiveLopM: 0.35, reachM: 0.134);
            bool ok = rf14 < 1.14 && rf24 > rf14 + 0.04 && rfRfb >= 0.90;
            Record("Bullpup Foregrip Reach Sensitivity (14cm -> 24cm)", ok,
                $"Bullpup LOP=35cm: 14cm={rf14:F3}x (<1.14) -> 24cm={rf24:F3}x (delta={rf24 - rf14:+0.000}), RFB(13.4cm)={rfRfb:F3}x (>=0.90)");
        }

        // 31. VerticalClimbScale Proportionality on Heavy Shoulder-Shove Rifles (P1-1: 0.5x scale cuts climb ~40-55%, not 19%)
        {
            double MeasureSingleClimb(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md, double vertScale)
            {
                var sim = new RecoilSimulator(sp, am, md, multipliers: new AdvancedMultipliers { VerticalClimbScale = vertScale }, seed: 31);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                sim.FireShot();
                for (int t = 0; t < 240; t++) sim.Step(0.005, isTriggerHeld: false);
                return sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
            }

            var m200Spec = new WeaponArchetype { Name = "CheyTacM200", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, BcgMassKg = 0.0, RefBarrelLengthIn = 29.0, DefaultStockType = StockType.Inline };
            var a408 = new AmmoPhysicsInput { Name = ".408 CheyTac", Caliber = "Caliber408CheyTac", BulletMassGrams = 27.15, InitialSpeedMps = 915.0, CartridgeWeightKg = 0.068, BulletDiameterMm = 10.36 };
            var m200Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 14.60, BarrelLengthIn = 29.0, PresetBarrelLengthIn = 29.0, RefBarrelLengthIn = 29.0,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -10.0, StockType = StockType.Inline, StockRecoilPct = -25.0,
                HasButtpad = true, HandguardReachM = 0.34, MeasuredMuzzleDistM = 1.38, TotalErgonomics = 18,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 6, fixedModMassKg: 10.60,
                    sumMx: 0.0, sumMy: -0.08, sumMz: 10.60 * 0.68,
                    sumMxx: 0.008, sumMyy: 0.045, sumMzz: 10.60 * (0.68 * 0.68 + 0.14),
                    magX: 0.0, magY: -0.09, magZ: 0.42, receiverZ: 0.44,
                    aboveBoreMassKg: 1.10, belowBoreMassKg: 6.50, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.02)
            };

            var axmcSpec = new WeaponArchetype { Name = "AXMC", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.021, BcgMassKg = 0.0, RefBarrelLengthIn = 27.0, DefaultStockType = StockType.Inline };
            var a338 = new AmmoPhysicsInput { Name = ".338 LM", Caliber = "Caliber86x70", BulletMassGrams = 16.2, InitialSpeedMps = 910.0, CartridgeWeightKg = 0.044, BulletDiameterMm = 8.60 };
            var axmcMods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 6.46, BarrelLengthIn = 27.0, PresetBarrelLengthIn = 27.0, RefBarrelLengthIn = 27.0,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -10.0, StockType = StockType.Inline, StockRecoilPct = -24.0,
                HasButtpad = true, HandguardReachM = 0.30, TotalErgonomics = 36
            };

            double m200_10 = MeasureSingleClimb(m200Spec, a408, m200Mods, 1.0);
            double m200_05 = MeasureSingleClimb(m200Spec, a408, m200Mods, 0.5);
            double axmc_10 = MeasureSingleClimb(axmcSpec, a338, axmcMods, 1.0);
            double axmc_05 = MeasureSingleClimb(axmcSpec, a338, axmcMods, 0.5);

            double rM200 = m200_05 / Math.Max(0.01, m200_10);
            double rAxmc = axmc_05 / Math.Max(0.01, axmc_10);
            bool ok = rM200 >= 0.40 && rM200 <= 0.62 && rAxmc >= 0.40 && rAxmc <= 0.62;
            Record("VerticalClimbScale Proportionality (CT M200 & AXMC)", ok,
                $"M200: 1.0x={m200_10:F2}d -> 0.5x={m200_05:F2}d (ratio={rM200:F2}) | AXMC: 1.0x={axmc_10:F2}d -> 0.5x={axmc_05:F2}d (ratio={rAxmc:F2}, target 0.40..0.62)");
        }

        // 32. Cloned .45 ACP FMJ Over-Velocity & Energy Cap (prevents 9mm-cloned 340 m/s -> 930 J / 5.76 N*s bug)
        {
            var acpClone = new AmmoPhysicsInput
            {
                Name = ".45 ACP Match FMJ", Caliber = "Caliber1143x23ACP",
                BulletMassGrams = 7.46, ProjectileCount = 1, InitialSpeedMps = 340.0,
                CartridgeWeightKg = 0.015, BulletDiameterMm = 9.0,
            };
            var vecSpec = new WeaponArchetype
            {
                Name = "Vector .45", Action = ActionType.RedirectedBolt, Rpm = 1100,
                BoreOffsetInlineM = 0.007, BcgMassKg = 0.38, BcgHeightOffsetM = -0.015, BcgTravelM = 0.065,
                RefBarrelLengthIn = 5.5, DefaultStockType = StockType.Inline,
            };
            var vecMods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.66, BarrelLengthIn = 6.7, PresetBarrelLengthIn = 6.7, RefBarrelLengthIn = 5.5,
                MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -3.0, MuzzleBackpressure = 0.40,
                StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.24, TotalErgonomics = 65,
            };
            SanitizedAmmoResult san = acpClone.EvaluateSanitized();
            WeaponPhysicsSnapshot snap = PhysicsSynthesizer.Synthesize(vecSpec, acpClone, vecMods);
            double keJ = 0.5 * san.EjectaKg * snap.ActualVelocityMps * snap.ActualVelocityMps;
            bool ok = san.EjectaKg * 1000.0 >= 14.5 && snap.ActualVelocityMps <= 290.0 && keJ <= 680.0 && snap.TotalImpulseNs <= 4.90;
            Record("Cloned .45 ACP FMJ Velocity & Energy Cap (Vector .45)", ok,
                $"m={san.EjectaKg * 1000:F1}g v={snap.ActualVelocityMps:F0}m/s KE={keJ:F0}J (<=680) pTot={snap.TotalImpulseNs:F2}Ns (<=4.90) tag='{san.RuleTag}'");
        }

        // 33. Stockless Full-Auto Ratio Envelope & Folded Vector Super-V Counter-Torque Sign
        {
            double MeasureBurst(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md, int shots)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 33);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                double period = 60.0 / Math.Max(60.0, sp.Rpm);
                int sub = Math.Max(1, (int)Math.Round(period / 0.005));
                for (int i = 0; i < shots; i++)
                {
                    sim.FireShot();
                    for (int t = 0; t < sub; t++) sim.Step(0.005, isTriggerHeld: i < shots - 1);
                }
                for (int t = 0; t < 200; t++) sim.Step(0.005, isTriggerHeld: false);
                return sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
            }

            var g36Spec = new WeaponArchetype { Name = "G36", Action = ActionType.ShortStrokePiston, Rpm = 750, BoreOffsetInlineM = 0.021, BcgMassKg = 0.42, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 18.9, DefaultStockType = StockType.Inline };
            var a556 = new AmmoPhysicsInput { Name = "M995", Caliber = "Caliber556x45NATO", BulletMassGrams = 3.37, InitialSpeedMps = 1013.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var g36Stk = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.50, BarrelLengthIn = 18.9, PresetBarrelLengthIn = 18.9, RefBarrelLengthIn = 18.9, MuzzleType = MuzzleType.FlashHider, MuzzleRecoilPct = -6.0, StockType = StockType.Inline, StockRecoilPct = -19.0, HandguardReachM = 0.25, TotalErgonomics = 57 };
            var g36Fold = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.50, BarrelLengthIn = 18.9, PresetBarrelLengthIn = 18.9, RefBarrelLengthIn = 18.9, MuzzleType = MuzzleType.FlashHider, MuzzleRecoilPct = -6.0, StockType = StockType.FoldedOrNone, StockRecoilPct = 0.0, HandguardReachM = 0.25, TotalErgonomics = 57 };

            var vecSpec = new WeaponArchetype { Name = "Vector .45", Action = ActionType.RedirectedBolt, Rpm = 1100, BoreOffsetInlineM = 0.007, BcgMassKg = 0.38, BcgHeightOffsetM = -0.015, BcgTravelM = 0.065, RefBarrelLengthIn = 5.5, DefaultStockType = StockType.Inline };
            var a45 = new AmmoPhysicsInput { Name = ".45 FMJ", Caliber = "Caliber1143x23ACP", BulletMassGrams = 14.9, InitialSpeedMps = 270.0, CartridgeWeightKg = 0.021, BulletDiameterMm = 11.43 };
            var vecStk = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.66, BarrelLengthIn = 6.7, PresetBarrelLengthIn = 6.7, RefBarrelLengthIn = 5.5, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -3.0, MuzzleBackpressure = 0.40, StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.24, TotalErgonomics = 65 };
            var vecFold = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.66, BarrelLengthIn = 6.7, PresetBarrelLengthIn = 6.7, RefBarrelLengthIn = 5.5, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -3.0, MuzzleBackpressure = 0.40, StockType = StockType.FoldedOrNone, StockRecoilPct = 0.0, HandguardReachM = 0.24, TotalErgonomics = 65 };

            double g36S = MeasureBurst(g36Spec, a556, g36Stk, 15);
            double g36F = MeasureBurst(g36Spec, a556, g36Fold, 15);
            double vecS = MeasureBurst(vecSpec, a45, vecStk, 15);
            double vecF = MeasureBurst(vecSpec, a45, vecFold, 15);
            double vecFoldBcgLevMm = PhysicsSynthesizer.Synthesize(vecSpec, a45, vecFold).BcgPitchLeverM * 1000.0;
            double rG36 = g36F / Math.Max(0.1, g36S);
            double rVec = vecF / Math.Max(0.1, vecS);
            // Stocked Vector Super-V is exceptionally flat (~1.3d / 15rd); folded Vector should stay controllable
            // (<= 9.5d / 15rd, down from 19.3d!) with negative Super-V BCG lever, while G36 stays in 1.7..3.2x.
            bool ok = rG36 >= 1.70 && rG36 <= 3.30 && vecF > vecS * 1.60 && vecF <= 9.50 && vecFoldBcgLevMm < 0.0;
            Record("Stockless Full-Auto Ratio Envelope & Folded Vector Lever", ok,
                $"G36 15rd: Fold={g36F:F1}d / Stk={g36S:F1}d ({rG36:F2}x) | Vector .45 15rd: Fold={vecF:F1}d (<=9.5d) / Stk={vecS:F1}d ({rVec:F2}x) | VecFold BCG lev={vecFoldBcgLevMm:F1}mm (<0)");
        }

        // 34. Unicorn Operating Actions (ShortRecoilBarrel M107A1 & ConstantRecoil AA-12/AN-94): Momentum Conservation & Cushioned Shock
        {
            var a50 = new AmmoPhysicsInput { Name = ".50 BMG Mk211", Caliber = "Caliber127x99", BulletMassGrams = 44.0, InitialSpeedMps = 905.0, CartridgeWeightKg = 0.115, BulletDiameterMm = 12.95 };
            var m50Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 14.0, BarrelLengthIn = 29.0, PresetBarrelLengthIn = 29.0, RefBarrelLengthIn = 29.0, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -8.0, MuzzleWeightKg = 0.43, StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.34, TotalErgonomics = 15 };
            var spShortRec = new WeaponArchetype { Name = "M107A1", Action = ActionType.ShortRecoilBarrel, Rpm = 60, BoreOffsetInlineM = 0.022, BcgMassKg = 1.65, BcgHeightOffsetM = 0.005, BcgTravelM = 0.150, RefBarrelLengthIn = 29.0 };
            var spFixedAk50 = new WeaponArchetype { Name = "AK-50", Action = ActionType.LongStrokePiston, Rpm = 60, BoreOffsetInlineM = 0.022, BcgMassKg = 1.35, BcgHeightOffsetM = 0.008, BcgTravelM = 0.165, RefBarrelLengthIn = 29.0 };

            var a12 = new AmmoPhysicsInput { Name = "12g Slug", Caliber = "Caliber12g", BulletMassGrams = 33.5, InitialSpeedMps = 430.0, CartridgeWeightKg = 0.052, BulletDiameterMm = 18.5 };
            var sgMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 5.20, BarrelLengthIn = 18.0, PresetBarrelLengthIn = 18.0, RefBarrelLengthIn = 18.0, MuzzleType = MuzzleType.Bare, StockType = StockType.Inline, StockRecoilPct = -20.0, HandguardReachM = 0.30, TotalErgonomics = 45 };
            var spAa12 = new WeaponArchetype { Name = "AA-12", Action = ActionType.ConstantRecoil, Rpm = 330, BoreOffsetInlineM = 0.020, BcgMassKg = 0.78, BcgHeightOffsetM = 0.005, BcgTravelM = 0.155, IsSmoothbore = true, RefBarrelLengthIn = 18.0 };
            var spSaiga = new WeaponArchetype { Name = "Saiga-12K", Action = ActionType.LongStrokePiston, Rpm = 330, BoreOffsetInlineM = 0.020, BcgMassKg = 0.78, BcgHeightOffsetM = 0.005, BcgTravelM = 0.140, IsSmoothbore = true, RefBarrelLengthIn = 18.0 };

            (double shock, double handZ, double climb) SingleMetric(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 34);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                sim.FireShot();
                double maxSh = 0.0, maxZ = 0.0;
                for (int t = 0; t < 240; t++)
                {
                    var o = sim.Step(0.005, isTriggerHeld: false);
                    if (o.CheekShockDeg > maxSh) maxSh = o.CheekShockDeg;
                    if (o.HandPosZMeters * 1000.0 > maxZ) maxZ = o.HandPosZMeters * 1000.0;
                }
                return (maxSh, maxZ, sim.TotalMuzzlePitchRad * SafeMath.RadToDeg);
            }

            var rM107 = SingleMetric(spShortRec, a50, m50Mods);
            var rAk50 = SingleMetric(spFixedAk50, a50, m50Mods);
            var rAa12 = SingleMetric(spAa12, a12, sgMods);
            var rSaiga = SingleMetric(spSaiga, a12, sgMods);
            var snM107 = PhysicsSynthesizer.Synthesize(spShortRec, a50, m50Mods);
            var snAa12 = PhysicsSynthesizer.Synthesize(spAa12, a12, sgMods);
            bool ok = rM107.shock < rAk50.shock * 0.85 && rM107.climb < rAk50.climb
                && rAa12.shock < rSaiga.shock * 0.72 && rAa12.climb < rSaiga.climb
                && snM107.BcgBottomDurS >= 0.025 && snAa12.BcgBottomDurS >= 0.035;
            Record("Unicorn Actions Cushioning (ShortRecoilBarrel M107 & ConstantRecoil AA-12)", ok,
                $"M107 vs Fixed50: Sh={rM107.shock:F2}d<{rAk50.shock:F2}d C1={rM107.climb:F2}d<{rAk50.climb:F2}d | AA-12 vs Saiga: Sh={rAa12.shock:F2}d<{rSaiga.shock:F2}d C1={rAa12.climb:F2}d<{rSaiga.climb:F2}d");
        }

        // 35. Extreme .50 BMG Hipfire Yaw Bound & Rapid Double-Tap Settle (no -21 deg freak single-shot spin!)
        {
            var ak50Spec = new WeaponArchetype { Name = "AK-50", Action = ActionType.LongStrokePiston, Rpm = 60, BoreOffsetInlineM = 0.022, BcgMassKg = 1.35, BcgHeightOffsetM = 0.008, BcgTravelM = 0.165, RefBarrelLengthIn = 24.0 };
            var a50 = new AmmoPhysicsInput { Name = "Mk211", Caliber = "Caliber127x99", BulletMassGrams = 44.0, InitialSpeedMps = 905.0, CartridgeWeightKg = 0.115, BulletDiameterMm = 12.95 };
            var ak50Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 14.81, BarrelLengthIn = 24.1, PresetBarrelLengthIn = 24.1, RefBarrelLengthIn = 24.0,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -8.0, MuzzleWeightKg = 0.22,
                StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.33, OpticWeightKg = 1.34, TotalErgonomics = 22,
            };

            double maxAbsYaw = 0.0;
            double maxSplit = 0.0;
            for (int sd = 1; sd <= 10; sd++)
            {
                var sim = new RecoilSimulator(ak50Spec, a50, ak50Mods, seed: sd * 137);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = false;
                sim.FireShot();
                for (int t = 0; t < 300; t++) sim.Step(0.005, isTriggerHeld: false);
                double absY = Math.Abs(sim.TotalMuzzleYawRad * SafeMath.RadToDeg);
                if (absY > maxAbsYaw) maxAbsYaw = absY;
                double split = Math.Abs((sim.TotalMuzzlePitchRad - sim.CamPitchViewRad) * SafeMath.RadToDeg);
                if (split > maxSplit) maxSplit = split;
            }
            bool ok = maxAbsYaw <= 6.5 && maxSplit <= 0.06;
            Record("Extreme .50 BMG Hipfire Yaw Bound & Settle (10 seeds AK-50)", ok,
                $"AK-50 Hip 1rd max |CamYaw|={maxAbsYaw:F2}d (<=6.5d), max EndSplit={maxSplit:F4}d (<=0.06d)");
        }

        // 36. Above-Bore Optic Tower Torque Under Heavy Lower Chassis (Pro700 M700 TopH >= 98%)
        {
            var m700Spec = new WeaponArchetype { Name = "M700", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.021, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.Inline };
            var a308 = new AmmoPhysicsInput { Name = "M80", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
            var cursedM700 = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 7.34, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0,
                MuzzleType = MuzzleType.Compensator, MuzzleRecoilPct = -8.0, StockType = StockType.Inline, StockRecoilPct = -23.0,
                OpticWeightKg = 2.16, FrontAccessoryWeightKg = 0.60, FrontAccessoryCount = 3, HandguardReachM = 0.25, TotalErgonomics = 56,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 10, fixedModMassKg: 5.80,
                    sumMx: 0.02, sumMy: -0.09, sumMz: 5.80 * 0.49,
                    sumMxx: 0.008, sumMyy: 0.032, sumMzz: 5.80 * (0.49 * 0.49 + 0.05),
                    magX: 0.0, magY: -0.08, magZ: 0.42, receiverZ: 0.43,
                    aboveBoreMassKg: 2.16, belowBoreMassKg: 2.50, offAxisMassKg: 0.60,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.02,
                    hasSideRailMx: true, sideRailMx: 0.005, aboveBoreMy: 0.195)
            };
            var sn = PhysicsSynthesizer.Synthesize(m700Spec, a308, cursedM700);
            var h = WeaponHandlingModel.EvaluateHandling(in sn, 56.0, false, Stance.Standing, 1.0, 1.0);
            bool ok = sn.TopHeavyLoad >= 0.96 && h.SwayRollMult >= 3.40 && h.AdsSpeedMult <= 0.40;
            Record("Above-Bore Optic Tower Torque Under Heavy Chassis (Cursed M700)", ok,
                $"Cursed M700 (CoM_y={sn.ComYMeters * 100:+0.0;-0.0}cm, AboveMy=0.195): TopH={sn.TopHeavyLoad * 100:F0}% (>=96%), Roll={h.SwayRollMult:F2}x (>=3.40), ADS={h.AdsSpeedMult:F2}x (<=0.40)");
        }

        // 37. SIG TSFS Rigid Folder Classification & StraightBlowback UZI Chatter Parity
        {
            PartClassificationRules.ClassifyStockStyle("stock_all_sig_thin_folding_stock SIG Sauer Thin Side-Folding Stock", out bool tsfsInline, out bool tsfsWire);
            var uziSpec = new WeaponArchetype { Name = "UZI", Action = ActionType.StraightBlowback, Rpm = 600, BoreOffsetInlineM = 0.018, BcgMassKg = 0.54, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 10.2, DefaultStockType = StockType.WireOrFolding };
            var a9 = new AmmoPhysicsInput { Name = "9x19 PBP", Caliber = "Caliber9x19PARA", BulletMassGrams = 4.1, InitialSpeedMps = 560.0, CartridgeWeightKg = 0.011, BulletDiameterMm = 9.02 };
            var uziMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.12, BarrelLengthIn = 10.2, PresetBarrelLengthIn = 10.2, RefBarrelLengthIn = 10.2, MuzzleType = MuzzleType.Bare, StockType = StockType.WireOrFolding, StockRecoilPct = -21.0, HandguardReachM = 0.17, TotalErgonomics = 76 };

            var uziSim = new RecoilSimulator(uziSpec, a9, uziMods, seed: 37);
            uziSim.Operator.Stance = Stance.Standing;
            uziSim.Operator.Ads = true;
            double maxYaw = 0.0, maxSh = 0.0;
            for (int i = 0; i < 20; i++)
            {
                uziSim.FireShot();
                for (int t = 0; t < 20; t++)
                {
                    var o = uziSim.Step(0.005, isTriggerHeld: i < 19);
                    if (Math.Abs(o.HandYawDeg) > maxYaw) maxYaw = Math.Abs(o.HandYawDeg);
                    if (o.CheekShockDeg > maxSh) maxSh = o.CheekShockDeg;
                }
            }
            double uziCoup = PhysicsSynthesizer.Synthesize(uziSpec, a9, uziMods).StockCoupling;
            bool ok = tsfsInline && !tsfsWire && uziCoup >= 0.74 && maxYaw <= 0.90 && maxSh <= 0.52;
            Record("SIG TSFS Rigid Folder & Blowback UZI Chatter/Shock Parity", ok,
                $"SIG TSFS inline={tsfsInline}/wire={tsfsWire} | UZI coup={uziCoup * 100:F0}% (>=74%), 20rd PeakY={maxYaw:F2}d (<=0.90d), Shock={maxSh:F2}d (<=0.52d)");
        }

        // 38. Bullpup vs Conventional Matched 5.56 Parity (4.56kg AUG A3 vs 3.95kg M4A1)
        {
            double BurstPerRd(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md, int n)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 38);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                int sub = Math.Max(1, (int)Math.Round((60.0 / sp.Rpm) / 0.005));
                for (int i = 0; i < n; i++)
                {
                    sim.FireShot();
                    for (int t = 0; t < sub; t++) sim.Step(0.005, isTriggerHeld: i < n - 1);
                }
                for (int t = 0; t < 200; t++) sim.Step(0.005, isTriggerHeld: false);
                return (sim.TotalMuzzlePitchRad * SafeMath.RadToDeg) / n;
            }

            var a556 = new AmmoPhysicsInput { Name = "SSA AP", Caliber = "Caliber556x45NATO", BulletMassGrams = 3.37, InitialSpeedMps = 1013.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var augSpec = new WeaponArchetype { Name = "AUG A3", Action = ActionType.ShortStrokePiston, Rpm = 715, IsBullpup = true, BoreOffsetInlineM = 0.020, BcgMassKg = 0.40, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 16.0 };
            var augMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.56, BarrelLengthIn = 16.4, PresetBarrelLengthIn = 16.4, RefBarrelLengthIn = 16.0, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -5.0, MuzzleBackpressure = 0.40, StockType = StockType.Inline, StockRecoilPct = -22.0, ForegripStyle = ForegripStyle.Vertical, ForegripRecoilPct = -1.0, HandguardReachM = 0.17, TotalErgonomics = 78 };

            var m4Spec = new WeaponArchetype { Name = "M4A1", Action = ActionType.DirectImpingement, Rpm = 800, IsBullpup = false, BoreOffsetInlineM = 0.019, BcgMassKg = 0.43, BcgHeightOffsetM = 0.000, RefBarrelLengthIn = 16.0 };
            var m4Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.95, BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -1.5, MuzzleBackpressure = 0.28, StockType = StockType.Inline, StockRecoilPct = -21.5, ForegripStyle = ForegripStyle.Angled, ForegripRecoilPct = -2.0, HandguardReachM = 0.234, TotalErgonomics = 68 };

            double augPer = BurstPerRd(augSpec, a556, augMods, 25);
            double m4Per = BurstPerRd(m4Spec, a556, m4Mods, 25);
            double ratio = augPer / Math.Max(0.01, m4Per);
            bool ok = ratio >= 0.78 && ratio <= 1.28;
            Record("Bullpup vs Conventional Matched 5.56 Parity (AUG A3 vs M4A1)", ok,
                $"AUG A3(4.56kg)={augPer:F3}d/rd vs M4A1(3.95kg)={m4Per:F3}d/rd (ratio={ratio:F2}x, target 0.78..1.28x)");
        }

        // 39. Unified Pistol Arm-Shove & Low-Bore Hand-Cannon Physics (RSh-12 vs Deagle .50 AE & Glock 19X)
        {
            (double flip, double climb, double zMm, double ip) FirePistol(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 39);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                sim.FireShot();
                double pkP = 0.0, pkZ = 0.0;
                for (int t = 0; t < 200; t++)
                {
                    var o = sim.Step(0.005, isTriggerHeld: false);
                    if (o.HandPitchDeg > pkP) pkP = o.HandPitchDeg;
                    if (o.HandPosZMeters * 1000.0 > pkZ) pkZ = o.HandPosZMeters * 1000.0;
                }
                return (pkP, sim.TotalMuzzlePitchRad * SafeMath.RadToDeg, pkZ, sim.Snapshot.PitchInertia);
            }

            var rshSpec = new WeaponArchetype { Name = "RSh-12", Action = ActionType.BoltAction, Rpm = 200, IsPistol = true, BoreOffsetInlineM = 0.014, BcgMassKg = 0.0, RefBarrelLengthIn = 5.0, DefaultStockType = StockType.FoldedOrNone };
            var a127 = new AmmoPhysicsInput { Name = "PS12B", Caliber = "Caliber127x55", BulletMassGrams = 18.0, InitialSpeedMps = 570.0, CartridgeWeightKg = 0.056, BulletDiameterMm = 12.7 };
            var rshMods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.47, BarrelLengthIn = 5.0, PresetBarrelLengthIn = 5.0, RefBarrelLengthIn = 5.0,
                StockType = StockType.FoldedOrNone, TotalErgonomics = 43, AmmoMassKg = 0.27,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 2, fixedModMassKg: 0.41,
                    sumMx: 0.0, sumMy: -0.01, sumMz: 0.41 * 0.14,
                    sumMxx: 0.0005, sumMyy: 0.0005, sumMzz: 0.41 * 0.02,
                    magX: 0.0, magY: -0.02, magZ: 0.11, receiverZ: 0.08,
                    aboveBoreMassKg: 0.0, belowBoreMassKg: 0.0, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: false)
            };

            var deSpec = new WeaponArchetype { Name = "Deagle L5", Action = ActionType.ShortStrokePiston, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.032, BcgMassKg = 0.48, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 5.0, DefaultStockType = StockType.FoldedOrNone };
            var a50ae = new AmmoPhysicsInput { Name = ".50 AE", Caliber = "Caliber127x33", BulletMassGrams = 19.4, InitialSpeedMps = 440.0, CartridgeWeightKg = 0.028, BulletDiameterMm = 12.7 };
            var deMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.73, BarrelLengthIn = 5.0, PresetBarrelLengthIn = 5.0, RefBarrelLengthIn = 5.0, StockType = StockType.FoldedOrNone, TotalErgonomics = 74 };

            var gSpec = new WeaponArchetype { Name = "Glock 19X", Action = ActionType.PistolTiltBarrel, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.019, BcgMassKg = 0.34, BcgHeightOffsetM = 0.002, RefBarrelLengthIn = 4.0, DefaultStockType = StockType.FoldedOrNone };
            var a9 = new AmmoPhysicsInput { Name = "9x19", Caliber = "Caliber9x19PARA", BulletMassGrams = 7.5, InitialSpeedMps = 360.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 9.02 };
            var gMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.95, BarrelLengthIn = 4.0, PresetBarrelLengthIn = 4.0, RefBarrelLengthIn = 4.0, StockType = StockType.FoldedOrNone, TotalErgonomics = 78 };

            var rsh = FirePistol(rshSpec, a127, rshMods);
            var de = FirePistol(deSpec, a50ae, deMods);
            var g19 = FirePistol(gSpec, a9, gMods);
            bool ok = rsh.ip <= 0.065 && rsh.flip >= 8.5 && rsh.flip < de.flip && rsh.climb >= 2.8 && g19.climb >= 0.25 && g19.climb <= 0.45;
            Record("Unified Pistol Arm-Shove & Low-Bore Hand-Cannon (RSh-12 vs Deagle/G19X)", ok,
                $"RSh-12(I_p={rsh.ip:F3}): flip={rsh.flip:F1}d (<Deagle {de.flip:F1}d), climb={rsh.climb:F2}d (>=2.8d), Z={rsh.zMm:F0}mm | G19X climb={g19.climb:F2}d (0.25..0.45d)");
        }

        // 40. Bare Receiver Zero-TopH Immunity & Heavy Chassis Single-Scope Sanity (PM-9 & AK-50)
        {
            var pm9Spec = new WeaponArchetype { Name = "PM-9", Action = ActionType.StraightBlowback, Rpm = 1100, BoreOffsetInlineM = 0.018, BcgMassKg = 0.48, RefBarrelLengthIn = 4.7, DefaultStockType = StockType.FoldedOrNone };
            var a9 = new AmmoPhysicsInput { Name = "9x19", Caliber = "Caliber9x19PARA", BulletMassGrams = 4.1, InitialSpeedMps = 560.0, CartridgeWeightKg = 0.011, BulletDiameterMm = 9.02 };
            var pm9Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.09, BarrelLengthIn = 4.7, PresetBarrelLengthIn = 4.7, RefBarrelLengthIn = 4.7,
                StockType = StockType.FoldedOrNone, OpticWeightKg = 0.0, HandguardReachM = 0.13, TotalErgonomics = 76,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 2, fixedModMassKg: 0.58,
                    sumMx: 0.0, sumMy: 0.0, sumMz: 0.58 * 0.22,
                    sumMxx: 0.001, sumMyy: 0.001, sumMzz: 0.58 * 0.05,
                    magX: 0.0, magY: -0.05, magZ: 0.18, receiverZ: 0.16,
                    aboveBoreMassKg: 0.0, belowBoreMassKg: 0.0, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: 0.045)
            };

            var ak50Spec = new WeaponArchetype { Name = "AK-50", Action = ActionType.LongStrokePiston, Rpm = 30, BoreOffsetInlineM = 0.022, BcgMassKg = 1.35, RefBarrelLengthIn = 24.0, DefaultStockType = StockType.Inline };
            var a50 = new AmmoPhysicsInput { Name = "Mk211", Caliber = "Caliber127x99", BulletMassGrams = 44.0, InitialSpeedMps = 905.0, CartridgeWeightKg = 0.115, BulletDiameterMm = 12.95 };
            var ak50Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 14.49, BarrelLengthIn = 24.1, PresetBarrelLengthIn = 24.1, RefBarrelLengthIn = 24.0,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -8.0, MuzzleWeightKg = 0.22,
                StockType = StockType.Inline, StockRecoilPct = -22.0, OpticWeightKg = 1.34, HandguardReachM = 0.33, TotalErgonomics = 22,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 6, fixedModMassKg: 4.40,
                    sumMx: 0.0, sumMy: 1.34 * 0.075 - 0.03, sumMz: 4.40 * 0.45,
                    sumMxx: 0.004, sumMyy: 0.015, sumMzz: 4.40 * 0.25,
                    magX: 0.0, magY: -0.09, magZ: 0.42, receiverZ: 0.39,
                    aboveBoreMassKg: 1.34, belowBoreMassKg: 0.50, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: false, aboveBoreMy: 1.34 * 0.075)
            };

            var snPm9 = PhysicsSynthesizer.Synthesize(pm9Spec, a9, pm9Mods);
            var snAk50 = PhysicsSynthesizer.Synthesize(ak50Spec, a50, ak50Mods);
            bool ok = snPm9.TopHeavyLoad == 0.0 && snAk50.TopHeavyLoad >= 0.15 && snAk50.TopHeavyLoad <= 0.55;
            Record("Bare Receiver Zero-TopH Immunity & Heavy Chassis Single-Scope (PM-9 & AK-50)", ok,
                $"PM-9(0kg opt, RecY=+4.5cm): TopH={snPm9.TopHeavyLoad * 100:F0}% (==0%) | AK-50(14.5kg, 1.34kg scope): TopH={snAk50.TopHeavyLoad * 100:F0}% (15..55%)");
        }

        // 41. Standing .308 Battle Rifle Shoulder-Shove vs 5.56 M4A1 (AK-308 suppressed must feel like a .308, not a kitten!)
        {
            var ak308Spec = new WeaponArchetype { Name = "AK-308", Action = ActionType.LongStrokePiston, Rpm = 700, BoreOffsetInlineM = 0.021, BcgMassKg = 0.51, BcgHeightOffsetM = 0.006, BcgTravelM = 0.115, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.Inline };
            var a308 = new AmmoPhysicsInput { Name = "BPZ FMJ", Caliber = "Caliber762x51", BulletMassGrams = 9.4, InitialSpeedMps = 840.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
            var ak308Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 5.44, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3,
                MeasuredMuzzleDistM = 0.899, MeasuredLopM = 0.324, MeasuredButtpadDropM = 0.030,
                MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -4.0, MuzzleWeightKg = 0.91, MuzzleBackpressure = 0.38,
                StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.296, ForegripStyle = ForegripStyle.Angled, ForegripRecoilPct = -1.0,
                TotalErgonomics = 50, AmmoMassKg = 0.40
            };

            var m4Spec = new WeaponArchetype { Name = "M4A1", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.43, BcgHeightOffsetM = 0.0, BcgTravelM = 0.095, RefBarrelLengthIn = 14.5, DefaultStockType = StockType.Inline };
            var a556 = new AmmoPhysicsInput { Name = "M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var m4Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.85, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 14.5,
                StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.28, TotalErgonomics = 58, AmmoMassKg = 0.36
            };

            (double perRd, double pkP) RunBurst(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md, Stance stance, int shots)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 41);
                sim.Operator.Stance = stance;
                sim.Operator.Ads = true;
                double dt = 60.0 / sp.Rpm;
                int steps = Math.Max(1, (int)Math.Round(dt / (1.0 / 240.0)));
                double pkP = 0.0, camP = 0.0;
                for (int s = 0; s < shots; s++)
                {
                    sim.FireShot();
                    for (int k = 0; k < steps; k++)
                    {
                        var o = sim.Step(1.0 / 240.0, s < shots - 1);
                        if (o.HandPitchDeg > pkP) pkP = o.HandPitchDeg;
                        camP += o.DeltaCamPitchDeg;
                    }
                }
                for (int k = 0; k < 240; k++) camP += sim.Step(1.0 / 240.0, false).DeltaCamPitchDeg;
                return (camP / shots, pkP);
            }

            var akStand = RunBurst(ak308Spec, a308, ak308Mods, Stance.Standing, 15);
            var akBipod = RunBurst(ak308Spec, a308, ak308Mods, Stance.BipodLoaded, 15);
            var m4Stand = RunBurst(m4Spec, a556, m4Mods, Stance.Standing, 15);
            bool ok = akStand.perRd >= 0.78 && akStand.perRd >= m4Stand.perRd * 2.0 && m4Stand.perRd <= 0.38 && akBipod.perRd <= akStand.perRd * 0.25;
            Record("Standing .308 Battle Rifle Shoulder-Shove vs 5.56 (AK-308 vs M4A1)", ok,
                $"AK-308(Can 5.4kg): Stand={akStand.perRd:F2}d/rd (>=0.78, {akStand.perRd / Math.Max(0.01, m4Stand.perRd):F2}x M4A1={m4Stand.perRd:F2}d/rd), Bipod={akBipod.perRd:F2}d/rd");
        }

        // 42. Stacked Standing Hip+Move+Mid-Stamina Bound on Compact 9x39 Carbine (9A-91 must not explode >2.5x ADS)
        {
            var a9aSpec = new WeaponArchetype { Name = "9A-91", Action = ActionType.LongStrokePiston, Rpm = 700, BoreOffsetInlineM = 0.017, BcgMassKg = 0.34, BcgHeightOffsetM = 0.005, BcgTravelM = 0.085, RefBarrelLengthIn = 7.9, DefaultStockType = StockType.WireOrFolding };
            var a939 = new AmmoPhysicsInput { Name = "9x39 FMJ", Caliber = "Caliber9x39", BulletMassGrams = 15.5, InitialSpeedMps = 330.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 9.25 };
            var a9aMods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.11, BarrelLengthIn = 7.1, PresetBarrelLengthIn = 7.1, RefBarrelLengthIn = 7.9,
                MeasuredMuzzleDistM = 0.604, MeasuredLopM = 0.299, MeasuredButtpadDropM = 0.025,
                StockType = StockType.WireOrFolding, StockRecoilPct = -20.0, HandguardReachM = 0.212, TotalErgonomics = 76, AmmoMassKg = 0.30
            };

            (double perRd, double pkY) Run9A(bool ads, double mv, double mf, double ms, double stam)
            {
                var sim = new RecoilSimulator(a9aSpec, a939, a9aMods, seed: 42);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = ads;
                sim.Operator.MoveSpeedFactor = mv;
                sim.Operator.MoveForwardFactor = mf;
                sim.Operator.MoveStrafeFactor = ms;
                sim.Operator.Stamina = stam;
                int steps = Math.Max(1, (int)Math.Round((60.0 / 700.0) / (1.0 / 240.0)));
                double pkY = 0.0, camP = 0.0;
                for (int s = 0; s < 21; s++)
                {
                    sim.FireShot();
                    for (int k = 0; k < steps; k++)
                    {
                        var o = sim.Step(1.0 / 240.0, s < 20);
                        if (Math.Abs(o.HandYawDeg) > pkY) pkY = Math.Abs(o.HandYawDeg);
                        camP += o.DeltaCamPitchDeg;
                    }
                }
                for (int k = 0; k < 240; k++) camP += sim.Step(1.0 / 240.0, false).DeltaCamPitchDeg;
                return (camP / 21.0, pkY);
            }

            var ads = Run9A(true, 0.0, 0.0, 0.0, 0.95);
            var hipMv = Run9A(false, 1.0, 0.94, 0.37, 0.52);
            double ratio = hipMv.perRd / Math.Max(0.05, ads.perRd);
            bool ok = hipMv.perRd > ads.perRd * 1.35 && ratio <= 2.45 && hipMv.pkY <= 2.40;
            Record("Stacked Standing Hip+Move+Stamina Bound (9A-91 9x39)", ok,
                $"9A-91: ADS={ads.perRd:F2}d/rd -> Hip+Move+52%Stam={hipMv.perRd:F2}d/rd (ratio={ratio:F2}x <=2.45x), PkY={hipMv.pkY:F2}d (<=2.40d)");
        }

        // 43. Below-Bore Keel Isolation & Low-Stamina Heavy AMR Settle (Barrett M107A1 .50 BMG)
        {
            var m107Spec = new WeaponArchetype { Name = "M107A1", Action = ActionType.ShortRecoilBarrel, Rpm = 30, BoreOffsetInlineM = 0.022, BcgMassKg = 1.65, BcgHeightOffsetM = 0.005, BcgTravelM = 0.150, RefBarrelLengthIn = 29.0, DefaultStockType = StockType.Inline, HasIntegralStock = true };
            var a50 = new AmmoPhysicsInput { Name = "M33", Caliber = "Caliber127x99", BulletMassGrams = 42.8, InitialSpeedMps = 887.0, CartridgeWeightKg = 0.115, BulletDiameterMm = 12.95 };
            // 2.14 kg box mag @ y=-14cm + 0.47 kg bipod @ y=-12cm (below-bore keel) + normal 1.08 kg Vudu+PEPR @ y=+10cm
            double magMyy = 2.14 * 0.14 * 0.14;
            double bipMyy = 0.47 * 0.12 * 0.12;
            double optMyy = 1.08 * 0.10 * 0.10;
            var m107Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 16.85, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 29.0,
                MeasuredMuzzleDistM = 1.295, MeasuredLopM = 0.400,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -8.0, MuzzleWeightKg = 0.43,
                StockType = StockType.Inline, StockRecoilPct = -22.0, HasButtpad = true, OpticWeightKg = 1.08, BipodWeightKg = 0.47,
                HandguardReachM = 0.305, TotalErgonomics = 18, AmmoMassKg = 1.15,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 7, fixedModMassKg: 8.60,
                    sumMx: 0.0, sumMy: 1.08 * 0.10 - 2.14 * 0.14 - 0.47 * 0.12, sumMz: 8.60 * 0.65,
                    sumMxx: 0.008, sumMyy: magMyy + bipMyy + optMyy, sumMzz: 8.60 * 0.55,
                    magX: 0.0, magY: -0.14, magZ: 0.56, receiverZ: 0.48,
                    aboveBoreMassKg: 1.08, belowBoreMassKg: 2.61, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: false, aboveBoreMy: 1.08 * 0.10, aboveBoreMyy: optMyy)
            };

            var sn = PhysicsSynthesizer.Synthesize(m107Spec, a50, m107Mods);
            var sim = new RecoilSimulator(m107Spec, a50, m107Mods, seed: 43);
            sim.Operator.Stance = Stance.Standing;
            sim.Operator.Ads = false;
            sim.Operator.MoveSpeedFactor = 0.97;
            sim.Operator.MoveForwardFactor = -0.97;
            sim.Operator.Stamina = 0.0;
            for (int s = 0; s < 3; s++)
            {
                sim.FireShot();
                for (int k = 0; k < 120; k++) sim.Step(1.0 / 240.0, s < 2);
            }
            SimOutput settled = default;
            for (int k = 0; k < 300; k++) settled = sim.Step(1.0 / 240.0, false); // 1.25s settle window
            bool ok = sn.TopHeavyLoad <= 0.42 && Math.Abs(settled.HandPitchDeg) <= 0.08;
            Record("Below-Bore Keel Isolation & Low-Stamina Heavy AMR Settle (M107A1)", ok,
                $"M107A1(16.9kg, 2.1kg mag + 1.08kg Vudu): TopH={sn.TopHeavyLoad * 100:F0}% (<=42%), Hip+Back+0%Stam 1.25s EndSplit={settled.HandPitchDeg:+0.00;-0.00}d (<=0.08d)");
        }

        // 44. 12/70 .50 BMG Sabot Slug Shell-Fill Guard vs Real Heavy Slugs
        {
            var slug50 = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "12/70 .50 BMG M17", Caliber = "Caliber12g", BulletMassGrams = 45.0, ProjectileCount = 1, InitialSpeedMps = 410.0, CartridgeWeightKg = 0.055 });
            var grizzly = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "12/70 Grizzly 40", Caliber = "Caliber12g", BulletMassGrams = 40.0, ProjectileCount = 1, InitialSpeedMps = 390.0, CartridgeWeightKg = 0.055 });
            var lead = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "12/70 Lead Slug", Caliber = "Caliber12g", BulletMassGrams = 36.6, ProjectileCount = 1, InitialSpeedMps = 370.0, CartridgeWeightKg = 0.050 });
            var ap20 = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "12/70 AP-20", Caliber = "Caliber12g", BulletMassGrams = 28.3, ProjectileCount = 1, InitialSpeedMps = 510.0, CartridgeWeightKg = 0.050 });
            bool ok = slug50.WasSanitized && slug50.RuleTag.Contains("sg-shell-in-bullet") && slug50.EjectaKg * 1000.0 <= 39.5
                && !grizzly.RuleTag.Contains("sg-shell-in-bullet") && Math.Abs(grizzly.EjectaKg * 1000.0 - 42.5) < 0.2
                && !lead.RuleTag.Contains("sg-shell-in-bullet") && !ap20.RuleTag.Contains("sg-shell-in-bullet");
            Record("12/70 .50 BMG Sabot Slug Shell-Fill Guard vs Real Heavy Slugs", ok,
                $".50BMG-12g={slug50.EjectaKg * 1000:F1}g (tag='{slug50.RuleTag}') | Grizzly40={grizzly.EjectaKg * 1000:F1}g | Lead={lead.EjectaKg * 1000:F1}g | AP20={ap20.EjectaKg * 1000:F1}g");
        }

        // 45. Semi-Auto & Unstocked Pistol Rapid-Tap Consistency (No Phantom Burst-Brace Discount on G28 & 9mm Pistols)
        {
            double RunSemiTap(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md, int shots, double rpm)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 45);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                int steps = Math.Max(1, (int)Math.Round((60.0 / rpm) / (1.0 / 240.0)));
                for (int s = 0; s < shots; s++)
                {
                    sim.FireShot();
                    for (int k = 0; k < steps; k++) sim.Step(1.0 / 240.0, isTriggerHeld: false);
                }
                for (int k = 0; k < 240; k++) sim.Step(1.0 / 240.0, isTriggerHeld: false);
                return sim.TotalMuzzlePitchRad * SafeMath.RadToDeg / shots;
            }

            var g28Spec = new WeaponArchetype { Name = "G28", Action = ActionType.ShortStrokePiston, Rpm = 700, BoreOffsetInlineM = 0.017, BcgMassKg = 0.49, BcgHeightOffsetM = 0.006, BcgTravelM = 0.105 };
            var m61 = new AmmoPhysicsInput { Name = "M61", Caliber = "Caliber762x51", BulletMassGrams = 9.75, InitialSpeedMps = 833.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
            var g28Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 5.39, TotalErgonomics = 56, BarrelLengthIn = 16.6,
                MeasuredMuzzleDistM = 0.897, MeasuredLopM = 0.312, MeasuredButtpadDropM = 0.019,
                StockType = StockType.Inline, StockRecoilPct = -24, MuzzleType = MuzzleType.FlashHider, MuzzleRecoilPct = -10.5,
                HandguardReachM = 0.278, ForegripStyle = ForegripStyle.Vertical, ForegripRecoilPct = -3.5, HasAdjustableGasBlock = true,
                OpticWeightKg = 0.98, AmmoMassKg = 0.48
            };
            double g28One = RunSemiTap(g28Spec, m61, g28Mods, 1, 300.0);
            double g28Rapid = RunSemiTap(g28Spec, m61, g28Mods, 15, 300.0);

            var m9Spec = new WeaponArchetype { Name = "M9A3", Action = ActionType.PistolTiltBarrel, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.020, BcgMassKg = 0.34, BcgHeightOffsetM = 0.002, BcgTravelM = 0.055, RefBarrelLengthIn = 4.9, DefaultStockType = StockType.FoldedOrNone };
            var pst = new AmmoPhysicsInput { Name = "9x19 Pst", Caliber = "Caliber9x19PARA", BulletMassGrams = 5.4, InitialSpeedMps = 457.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 9.02 };
            var m9Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.95, TotalErgonomics = 75, BarrelLengthIn = 4.9, MeasuredMuzzleDistM = 0.19, StockType = StockType.FoldedOrNone };
            double m9One = RunSemiTap(m9Spec, pst, m9Mods, 1, 360.0);
            double m9Rapid = RunSemiTap(m9Spec, pst, m9Mods, 13, 360.0);

            bool ok = g28Rapid >= g28One * 0.92 && g28Rapid >= 0.55
                && m9Rapid >= m9One * 0.80 && m9Rapid >= 0.26 && m9Rapid <= 0.55;
            Record("Semi-Auto & Pistol Rapid-Tap Consistency (G28 .308 & M9A3 9mm)", ok,
                $"G28 M61 Semi: 1rd={g28One:F2}d -> 15rd={g28Rapid:F2}d/rd (ratio={g28Rapid / g28One:F2}x) | M9A3 9mm: 1rd={m9One:F2}d -> 13rd={m9Rapid:F2}d/rd (ratio={m9Rapid / m9One:F2}x)");
        }

        // 46. Drop-Comb Full-Length Stock Continuity (Template vs 3D Drop3D <= 5mm, Mosin vs M700 Parity)
        {
            var boltSpec = new WeaponArchetype { Name = "Bolt20", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.021, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb };
            var m80 = new AmmoPhysicsInput { Name = "M80", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
            var t46m = new AmmoPhysicsInput { Name = "T-46M", Caliber = "Caliber762x54R", BulletMassGrams = 9.6, InitialSpeedMps = 800.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.92 };

            var tplMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.70, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0, StockType = StockType.DropComb, StockRecoilPct = -20.0, MeasuredButtpadDropM = 0.0, MeasuredLopM = 0.335, HandguardReachM = 0.242, TotalErgonomics = 28 };
            var drop50Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.70, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0, StockType = StockType.DropComb, StockRecoilPct = -20.0, MeasuredButtpadDropM = 0.050, MeasuredLopM = 0.335, HandguardReachM = 0.242, TotalErgonomics = 28 };
            var drop74Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.70, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0, StockType = StockType.DropComb, StockRecoilPct = -20.0, MeasuredButtpadDropM = 0.074, MeasuredLopM = 0.335, HandguardReachM = 0.242, TotalErgonomics = 28 };

            var sTpl = PhysicsSynthesizer.Synthesize(boltSpec, t46m, tplMods);
            var s50 = PhysicsSynthesizer.Synthesize(boltSpec, m80, drop50Mods);
            var s74 = PhysicsSynthesizer.Synthesize(boltSpec, m80, drop74Mods);

            double jump50Mm = Math.Abs(s50.BoreOffsetM - sTpl.BoreOffsetM) * 1000.0;
            double jump74Mm = Math.Abs(s74.BoreOffsetM - sTpl.BoreOffsetM) * 1000.0;
            bool ok = sTpl.BoreOffsetM * 1000.0 >= 29.0 && sTpl.BoreOffsetM * 1000.0 <= 33.0
                && jump50Mm <= 1.5 && jump74Mm <= 5.0;
            Record("Drop-Comb Stock Bore-Offset Continuity (No +8mm Template->3D Jump)", ok,
                $"h_Tpl={sTpl.BoreOffsetM * 1000:F1}mm | h(50mm)={s50.BoreOffsetM * 1000:F1}mm (dh={jump50Mm:F1}mm <=1.5mm) | h(74mm)={s74.BoreOffsetM * 1000:F1}mm (dh={jump74Mm:F1}mm <=5.0mm)");
        }

        // 47. MuzzleBrake Factory vs Competition Tier Separation & AVT-40 Full-Auto Authenticity
        {
            var avtSpec = new WeaponArchetype { Name = "AVT-40", Action = ActionType.ShortStrokePiston, Rpm = 750, BoreOffsetInlineM = 0.021, BcgMassKg = 0.52, BcgHeightOffsetM = 0.007, BcgTravelM = 0.115, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb };
            var t46m = new AmmoPhysicsInput { Name = "T-46M", Caliber = "Caliber762x54R", BulletMassGrams = 9.6, InitialSpeedMps = 800.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.92 };
            var lps = new AmmoPhysicsInput { Name = "LPS", Caliber = "Caliber762x54R", BulletMassGrams = 9.6, InitialSpeedMps = 865.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.92 };
            WeaponModInput MakeAvt(double brakeRec) => new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.59, AmmoMassKg = 0.35,
                BarrelLengthIn = 24.6, PresetBarrelLengthIn = 24.6, RefBarrelLengthIn = 24.6, BarrelWeightKg = 1.33,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = brakeRec, MuzzleWeightKg = 0.07,
                StockType = StockType.DropComb, StockRecoilPct = -18.0, StockWeightKg = 0.85,
                MeasuredLopM = 0.322, MeasuredMuzzleDistM = 1.166, HandguardReachM = 0.316, TotalErgonomics = 26,
                Mass3D = new MassDistribution3D(6, 2.70, 0, -0.10, 1.52, 0.003, 0.005, 1.14, 0, -0.07, 0.44, 0.40, 0, 0.5, 0, false, 0, -0.015, true, 0, 0, 0)
            };

            var sOem = PhysicsSynthesizer.Synthesize(avtSpec, t46m, MakeAvt(-7.0));
            var sComp = PhysicsSynthesizer.Synthesize(avtSpec, t46m, MakeAvt(-12.0));
            double RunAvt15(AmmoPhysicsInput am)
            {
                var sim = new RecoilSimulator(avtSpec, am, MakeAvt(-7.0), seed: 47);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                int steps = Math.Max(1, (int)Math.Round((60.0 / 750.0) / (1.0 / 240.0)));
                double camP = 0.0;
                for (int s = 0; s < 15; s++)
                {
                    sim.FireShot();
                    for (int k = 0; k < steps; k++) camP += sim.Step(1.0 / 240.0, s < 14).DeltaCamPitchDeg;
                }
                for (int k = 0; k < 240; k++) camP += sim.Step(1.0 / 240.0, false).DeltaCamPitchDeg;
                return camP / 15.0;
            }
            double t46PerRd = RunAvt15(t46m);
            double lpsPerRd = RunAvt15(lps);
            bool ok = sOem.BrakeReductionPct >= 10.0 && sOem.BrakeReductionPct <= 15.5
                && sComp.BrakeReductionPct >= sOem.BrakeReductionPct + 6.0
                && sOem.CompTorqueNms <= 0.012
                && t46PerRd >= 1.25 && lpsPerRd >= 1.50;
            Record("MuzzleBrake Factory vs Competition Tiers & AVT-40 Full-Auto Authenticity", ok,
                $"SVT(-7%)=-{sOem.BrakeReductionPct:F1}% (comp={sOem.CompTorqueNms:F4}) vs Comp(-12%)=-{sComp.BrakeReductionPct:F1}% | AVT-40 15rd Stand: T-46M={t46PerRd:F2}d/rd (>=1.25), LPS={lpsPerRd:F2}d/rd (>=1.50)");
        }

        // 48. Heavy AMR Normal Scope TopHeavy Bound (AK-50 14.5kg + 1.34kg ATACR must not hit 100% TopH)
        {
            var ak50Spec = new WeaponArchetype { Name = "AK-50", Action = ActionType.LongStrokePiston, Rpm = 30, BoreOffsetInlineM = 0.020, BcgMassKg = 1.40, BcgHeightOffsetM = 0.008, BcgTravelM = 0.145, RefBarrelLengthIn = 24.0, DefaultStockType = StockType.Inline, HasIntegralStock = true };
            var mk211 = new AmmoPhysicsInput { Name = "Mk211", Caliber = "Caliber127x99", BulletMassGrams = 44.0, InitialSpeedMps = 905.0, CartridgeWeightKg = 0.115, BulletDiameterMm = 12.95 };
            double optMyy = 1.34 * 0.095 * 0.095;
            var ak50Mods = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 14.49, BarrelLengthIn = 24.1, PresetBarrelLengthIn = 24.1, RefBarrelLengthIn = 24.1,
                MeasuredMuzzleDistM = 1.213, MeasuredLopM = 0.320,
                MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -8.0, MuzzleWeightKg = 0.22,
                StockType = StockType.Inline, StockRecoilPct = -22.0, OpticWeightKg = 1.34,
                HandguardReachM = 0.331, TotalErgonomics = 22, AmmoMassKg = 0.55,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 7, fixedModMassKg: 6.40,
                    sumMx: 0.0, sumMy: 1.34 * 0.095 + 1.64 * 0.035 + 0.73 * 0.030 - 0.55 * 0.09, sumMz: 6.40 * 0.56,
                    sumMxx: 0.006, sumMyy: optMyy + 1.64 * 0.0012 + 0.73 * 0.0009, sumMzz: 6.40 * 0.44,
                    magX: 0.0, magY: -0.09, magZ: 0.46, receiverZ: 0.41,
                    aboveBoreMassKg: 1.34, belowBoreMassKg: 0.55, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: false, aboveBoreMy: 1.34 * 0.095, aboveBoreMyy: optMyy)
            };
            var sn = PhysicsSynthesizer.Synthesize(ak50Spec, mk211, ak50Mods);
            bool ok = sn.TopHeavyLoad >= 0.20 && sn.TopHeavyLoad <= 0.60;
            Record("Heavy AMR Single-Optic TopHeavy Bound (AK-50 14.5kg + 1.34kg ATACR)", ok,
                $"AK-50(14.5kg, 1.34kg optic, CoM.Y={sn.ComYMeters * 100:+0.0;-0.0}cm): TopH={sn.TopHeavyLoad * 100:F0}% (expected 20..60%, never 100%!)");
        }

        // 49. MuzzleBrake >= Compensator & Suppressor Axial Gas Cut Parity (-4%..-15% at PartParityScale=1.0)
        {
            var m4Spec = new WeaponArchetype { Name = "M4A1", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var a556 = new AmmoPhysicsInput { Name = "5.56 M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var mult = new AdvancedMultipliers { PartParityScale = 1.0 };

            double GasCut(MuzzleType mt, double recPct)
            {
                var mods = new WeaponModInput
                {
                    UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.85, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 16.0,
                    MuzzleType = mt, MuzzleRecoilPct = recPct, MuzzleWeightKg = 0.10, MuzzleSealedAdapterPresent = false,
                    StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.26, TotalErgonomics = 55
                };
                var sn = PhysicsSynthesizer.Synthesize(m4Spec, a556, mods, mult);
                return (1.0 - sn.EffectiveGasImpulseNs / Math.Max(1e-6, sn.RawGasImpulseNs)) * 100.0;
            }

            var inversions = new List<string>();
            for (int half = 8; half <= 30; half++) // -4.0% .. -15.0% in 0.5% steps
            {
                double rec = -0.5 * half;
                double brk = GasCut(MuzzleType.MuzzleBrake, rec);
                double cmp = GasCut(MuzzleType.Compensator, rec);
                double sup = GasCut(MuzzleType.Suppressor, rec);
                if (brk < cmp || brk < sup)
                    inversions.Add($"{rec:F1}%(Brk={brk:F1}% vs Cmp={cmp:F1}%/Sup={sup:F1}%)");
            }
            double brk5 = GasCut(MuzzleType.MuzzleBrake, -5.0);
            double brk115 = GasCut(MuzzleType.MuzzleBrake, -11.5);
            double brk14 = GasCut(MuzzleType.MuzzleBrake, -14.0);
            bool ok = inversions.Count == 0 && brk5 < 36.0 && brk115 >= 60.0 && brk14 >= 60.0;
            Record("MuzzleBrake >= Compensator/Suppressor Parity (-4%..-15%)", ok,
                inversions.Count == 0
                    ? $"0 inversions; Brake -5%={brk5:F1}% (<36%), -11.5%={brk115:F1}% (>=60%), -14%={brk14:F1}% (>=60%)"
                    : "INVERSIONS: " + string.Join(", ", inversions));
        }

        // 50. Wire/Underfolder >= Solid Wood Stock (AKMS vs AKM, AKS-74 vs AK-74, zero folder < wood inversion)
        {
            (double climb, double peak) RunAk10(WeaponArchetype sp, AmmoPhysicsInput am, WeaponModInput md)
            {
                var sim = new RecoilSimulator(sp, am, md, seed: 50);
                sim.Operator.Stance = Stance.Standing;
                sim.Operator.Ads = true;
                int steps = Math.Max(1, (int)Math.Round((60.0 / sp.Rpm) / (1.0 / 240.0)));
                double pk = 0.0;
                for (int s = 0; s < 10; s++)
                {
                    sim.FireShot();
                    for (int k = 0; k < steps; k++)
                    {
                        var o = sim.Step(1.0 / 240.0, isTriggerHeld: s < 9);
                        if (o.TotalMuzzlePitchDeg > pk) pk = o.TotalMuzzlePitchDeg;
                    }
                }
                for (int k = 0; k < 240; k++) sim.Step(1.0 / 240.0, isTriggerHeld: false);
                return (sim.TotalMuzzlePitchRad * SafeMath.RadToDeg, pk);
            }

            var akmSpec = new WeaponArchetype { Name = "AKM", Action = ActionType.LongStrokePiston, Rpm = 600, BoreOffsetInlineM = 0.021, BcgMassKg = 0.52, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.DropComb };
            var a762 = new AmmoPhysicsInput { Name = "7.62x39 PS", Caliber = "Caliber762x39", BulletMassGrams = 7.9, InitialSpeedMps = 715.0, CartridgeWeightKg = 0.016, BulletDiameterMm = 7.92 };
            var akmWood = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.90, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, StockType = StockType.DropComb, StockRecoilPct = -22.0, StockWeightKg = 0.48, HandguardReachM = 0.27, TotalErgonomics = 48, AmmoMassKg = 0.48 };
            var akmsFold = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.85, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, StockType = StockType.WireOrFolding, StockRecoilPct = -22.0, StockWeightKg = 0.43, HandguardReachM = 0.27, TotalErgonomics = 49, AmmoMassKg = 0.48 };

            var ak74Spec = new WeaponArchetype { Name = "AK-74", Action = ActionType.LongStrokePiston, Rpm = 650, BoreOffsetInlineM = 0.020, BcgMassKg = 0.47, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.DropComb };
            var a545 = new AmmoPhysicsInput { Name = "5.45x39 PS", Caliber = "Caliber545x39", BulletMassGrams = 3.4, InitialSpeedMps = 890.0, CartridgeWeightKg = 0.010, BulletDiameterMm = 5.60 };
            var ak74Wood = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.80, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -7.0, StockType = StockType.DropComb, StockRecoilPct = -22.0, StockWeightKg = 0.45, HandguardReachM = 0.27, TotalErgonomics = 49, AmmoMassKg = 0.30 };
            var aks74Tri = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.70, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -7.0, StockType = StockType.WireOrFolding, StockRecoilPct = -22.0, StockWeightKg = 0.35, HandguardReachM = 0.27, TotalErgonomics = 51, AmmoMassKg = 0.30 };

            var rAkm = RunAk10(akmSpec, a762, akmWood);
            var rAkms = RunAk10(akmSpec, a762, akmsFold);
            var rAk74 = RunAk10(ak74Spec, a545, ak74Wood);
            var rAks74 = RunAk10(ak74Spec, a545, aks74Tri);
            bool ok = rAkms.climb >= rAkm.climb && rAkms.peak >= rAkm.peak
                && rAks74.climb >= rAk74.climb && rAks74.peak >= rAk74.peak;
            Record("Wire/Underfolder >= Solid Wood Stock (AKMS/AKM & AKS-74/AK-74)", ok,
                $"AKMS({rAkms.climb:F2}d/pk {rAkms.peak:F2}d) >= AKM({rAkm.climb:F2}d/pk {rAkm.peak:F2}d) | AKS-74({rAks74.climb:F2}d/pk {rAks74.peak:F2}d) >= AK-74({rAk74.climb:F2}d/pk {rAk74.peak:F2}d)");
        }

        // 51. Stockless FA Zero Phantom Brace, Smooth Release Decay, & Folded-Stock Handling Honesty
        {
            var m4Spec = new WeaponArchetype { Name = "M4A1", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var a556 = new AmmoPhysicsInput { Name = "5.56 M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945.0, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 };
            var m4NoStk = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.20, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 16.0, StockType = StockType.FoldedOrNone, StockRecoilPct = 0.0, StockWeightKg = 0.0, HandguardReachM = 0.25, TotalErgonomics = 58 };
            var m4Stk = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.85, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 16.0, StockType = StockType.Inline, StockRecoilPct = -22.0, StockWeightKg = 0.48, HandguardReachM = 0.26, TotalErgonomics = 58 };

            int sub800 = Math.Max(1, (int)Math.Round((60.0 / 800.0) / RecoilSimulator.SubstepDt));
            var simFa = new RecoilSimulator(m4Spec, a556, m4NoStk, seed: 51);
            var simSemi = new RecoilSimulator(m4Spec, a556, m4NoStk, seed: 51);
            double maxNoStkGain = 0.0;
            for (int s = 0; s < 10; s++)
            {
                simFa.FireShot();
                simSemi.FireShot();
                for (int k = 0; k < sub800; k++)
                {
                    simFa.Step(RecoilSimulator.SubstepDt, isTriggerHeld: s < 9);
                    simSemi.Step(RecoilSimulator.SubstepDt, isTriggerHeld: false);
                    if (simFa.LastActiveGain > maxNoStkGain) maxNoStkGain = simFa.LastActiveGain;
                }
            }
            for (int k = 0; k < 240; k++)
            {
                simFa.Step(RecoilSimulator.SubstepDt, isTriggerHeld: false);
                simSemi.Step(RecoilSimulator.SubstepDt, isTriggerHeld: false);
            }
            double faSemiDiff = Math.Abs((simFa.TotalMuzzlePitchRad - simSemi.TotalMuzzlePitchRad) * SafeMath.RadToDeg);

            // Stocked M4A1 trigger release smooth decay (zero instant 1.0 -> 0.0 step drop)
            var simDecay = new RecoilSimulator(m4Spec, a556, m4Stk, seed: 51);
            simDecay.FireShot();
            for (int k = 0; k < 84; k++) simDecay.Step(RecoilSimulator.SubstepDt, isTriggerHeld: true);
            double peakGain = simDecay.LastActiveGain;
            double prevGain = peakGain;
            double maxGainStepDrop = 0.0;
            for (int k = 0; k < 48; k++)
            {
                simDecay.Step(RecoilSimulator.SubstepDt, isTriggerHeld: false);
                double drop = prevGain - simDecay.LastActiveGain;
                if (drop > maxGainStepDrop) maxGainStepDrop = drop;
                prevGain = simDecay.LastActiveGain;
            }
            double endGain = simDecay.LastActiveGain;

            // Folding stock on AK-74M & SCAR-H must NEVER increase ADS speed or standing arm hold time
            var akSpec = new WeaponArchetype { Name = "AK-74M", Action = ActionType.LongStrokePiston, Rpm = 650, BoreOffsetInlineM = 0.020, BcgMassKg = 0.47, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.Inline };
            var a545 = new AmmoPhysicsInput { Name = "5.45 PS", Caliber = "Caliber545x39", BulletMassGrams = 3.4, InitialSpeedMps = 890.0, CartridgeWeightKg = 0.010, BulletDiameterMm = 5.60 };
            var akOpen = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.90, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, BarrelWeightKg = 0.66, StockType = StockType.Inline, StockRecoilPct = -22.0, StockWeightKg = 0.35, HandguardReachM = 0.25, AmmoMassKg = 0.30, TotalErgonomics = 49 };
            var akFold = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.90, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, BarrelWeightKg = 0.66, StockType = StockType.FoldedOrNone, StockRecoilPct = 0.0, StockWeightKg = 0.0, HandguardReachM = 0.25, AmmoMassKg = 0.30, TotalErgonomics = 55 };

            var scarSpec = new WeaponArchetype { Name = "SCAR-H", Action = ActionType.ShortStrokePiston, Rpm = 600, BoreOffsetInlineM = 0.020, BcgMassKg = 0.56, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline };
            var a308 = new AmmoPhysicsInput { Name = "7.62x51 M80", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
            var scarOpen = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.65, BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0, BarrelWeightKg = 0.95, StockType = StockType.Inline, StockRecoilPct = -22.0, StockWeightKg = 0.55, HandguardReachM = 0.27, AmmoMassKg = 0.48, TotalErgonomics = 42 };
            var scarFold = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.65, BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0, BarrelWeightKg = 0.95, StockType = StockType.FoldedOrNone, StockRecoilPct = 0.0, StockWeightKg = 0.0, HandguardReachM = 0.27, AmmoMassKg = 0.48, TotalErgonomics = 48 };

            var snAkO = PhysicsSynthesizer.Synthesize(akSpec, a545, akOpen);
            var snAkF = PhysicsSynthesizer.Synthesize(akSpec, a545, akFold);
            var hAkO = WeaponHandlingModel.EvaluateHandling(in snAkO, akOpen.TotalErgonomics, false, Stance.Standing, 1.0, 1.0);
            var hAkF = WeaponHandlingModel.EvaluateHandling(in snAkF, akFold.TotalErgonomics, false, Stance.Standing, 1.0, 1.0);
            double holdAkO = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in snAkO, akOpen.TotalErgonomics, false, 1.0);
            double holdAkF = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in snAkF, akFold.TotalErgonomics, false, 1.0);

            var snScO = PhysicsSynthesizer.Synthesize(scarSpec, a308, scarOpen);
            var snScF = PhysicsSynthesizer.Synthesize(scarSpec, a308, scarFold);
            var hScO = WeaponHandlingModel.EvaluateHandling(in snScO, scarOpen.TotalErgonomics, false, Stance.Standing, 1.0, 1.0);
            var hScF = WeaponHandlingModel.EvaluateHandling(in snScF, scarFold.TotalErgonomics, false, Stance.Standing, 1.0, 1.0);
            double holdScO = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in snScO, scarOpen.TotalErgonomics, false, 1.0);
            double holdScF = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in snScF, scarFold.TotalErgonomics, false, 1.0);

            bool ok = maxNoStkGain == 0.0 && faSemiDiff < 1e-6
                && peakGain > 0.95 && maxGainStepDrop < 0.12 && endGain < 1e-6
                && hAkF.AdsSpeedMult <= hAkO.AdsSpeedMult && holdAkF <= holdAkO
                && hScF.AdsSpeedMult <= hScO.AdsSpeedMult && holdScF <= holdScO;
            Record("Stockless FA Zero Phantom Brace & Folded-Stock Handling Honesty", ok,
                $"NoStk FA-Semi diff={faSemiDiff:E1} (gain={maxNoStkGain:F2}) | Decay maxStep={maxGainStepDrop:F3} (<0.12) | AK74M ADS {hAkO.AdsSpeedMult:F2}->{hAkF.AdsSpeedMult:F2} Hold {holdAkO:F1}s->{holdAkF:F1}s | SCAR-H ADS {hScO.AdsSpeedMult:F2}->{hScF.AdsSpeedMult:F2} Hold {holdScO:F1}s->{holdScF:F1}s");
        }

        Console.WriteLine($"\nInvariant Summary: {passed} PASSED, {failed} FAILED (out of {passed + failed})");
        return (strict && failed > 0) ? 1 : 0;
    }
}
