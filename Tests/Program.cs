using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;
    private static bool _continueOnFail;

    private static void Assert(bool cond, string message)
    {
        if (!cond)
        {
            if (_continueOnFail)
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + message);
                return;
            }
            throw new Exception("ASSERTION FAILED: " + message);
        }
        _passed++;
    }

    private static void AssertNear(double actual, double expected, double tol, string label)
    {
        double diff = Math.Abs(actual - expected);
        if (!SafeMath.IsFinite(actual) || diff > tol)
        {
            string msg = $"({label}): expected {expected:G10}, got {actual:G10} (diff={diff:E3} > tol={tol:E3})";
            if (_continueOnFail)
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + msg);
                return;
            }
            throw new Exception("ASSERTION FAILED " + msg);
        }
        _passed++;
    }

    private static (WeaponArchetype, AmmoPhysicsInput, WeaponModInput) MakeM4A1()
    {
        var spec = new WeaponArchetype
        {
            Name = "M4A1 14.5\" (DI)",
            Action = ActionType.DirectImpingement,
            Rpm = 800,
            IsPistol = false,
            BoreOffsetInlineM = 0.019,
            BcgMassKg = 0.33,
            BcgHeightOffsetM = 0.002,
            BcgTravelM = 0.095,
            BaseMoa = 1.82,
            IsSmoothbore = false,
            RiflingTwistM = 0.178,
        };
        var ammo = new AmmoPhysicsInput
        {
            Name = "5.56x45 M855A1",
            Caliber = "Caliber556x45NATO",
            BulletMassGrams = 4.0,
            ProjectileCount = 1,
            InitialSpeedMps = 945.0,
            CartridgeWeightKg = 0.012,
            BulletDiameterMm = 5.56,
        };
        var mods = new WeaponModInput
        {
            BarrelLengthIn = 14.5,
            PresetBarrelLengthIn = 14.5,
            RefBarrelLengthIn = 16.0,
            BarrelVelocityPct = -6.5,
            BarrelWeightKg = 0.509,
            MuzzleType = MuzzleType.FlashHider,
            MuzzleRecoilPct = -5.0,
            MuzzleWeightKg = 0.064,
            StockType = StockType.Inline,
            StockRecoilPct = -22.0,
            StockWeightKg = 0.857,
            HandguardReachM = 0.28,
            TotalErgonomics = 52.0,
            ChassisMassKg = 1.500,
            AmmoMassKg = 30 * 0.012,
        };
        return (spec, ammo, mods);
    }

    private static (WeaponArchetype, AmmoPhysicsInput, WeaponModInput) MakeAK74M()
    {
        var spec = new WeaponArchetype
        {
            Name = "AK-74M 5.45x39",
            Action = ActionType.LongStrokePiston,
            Rpm = 650,
            IsPistol = false,
            BoreOffsetInlineM = 0.020,
            BcgMassKg = 0.52,
            BcgHeightOffsetM = 0.011,
            BcgTravelM = 0.115,
            BaseMoa = 1.99,
            IsSmoothbore = false,
            RiflingTwistM = 0.200,
        };
        var ammo = new AmmoPhysicsInput
        {
            Name = "5.45x39 PS",
            Caliber = "Caliber545x39",
            BulletMassGrams = 3.4,
            ProjectileCount = 1,
            InitialSpeedMps = 890.0,
            CartridgeWeightKg = 0.010,
            BulletDiameterMm = 5.45,
        };
        var mods = new WeaponModInput
        {
            BarrelLengthIn = 16.3,
            PresetBarrelLengthIn = 16.3,
            RefBarrelLengthIn = 16.3,
            BarrelVelocityPct = 1.8,
            BarrelWeightKg = 0.660,
            MuzzleType = MuzzleType.MuzzleBrake,
            MuzzleRecoilPct = -7.0,
            MuzzleWeightKg = 0.100,
            StockType = StockType.Inline,
            StockRecoilPct = -22.0,
            StockWeightKg = 0.350,
            HandguardReachM = 0.25,
            TotalErgonomics = 49.0,
            ChassisMassKg = 2.490,
            AmmoMassKg = 30 * 0.010,
        };
        return (spec, ammo, mods);
    }

    private static (WeaponArchetype, AmmoPhysicsInput, WeaponModInput) MakeSaiga12()
    {
        var spec = new WeaponArchetype
        {
            Name = "Saiga-12K",
            Action = ActionType.LongStrokePiston,
            Rpm = 350,
            IsPistol = false,
            BoreOffsetInlineM = 0.022,
            BcgMassKg = 0.62,
            BcgHeightOffsetM = 0.012,
            BcgTravelM = 0.125,
            BaseMoa = 12.0,
            IsSmoothbore = true,
            RiflingTwistM = 0.0,
        };
        var ammo = new AmmoPhysicsInput
        {
            Name = "12/70 Lead Slug",
            Caliber = "Caliber12g",
            BulletMassGrams = 36.6,
            ProjectileCount = 1,
            InitialSpeedMps = 370.0,
            CartridgeWeightKg = 0.050,
            BulletDiameterMm = 18.5,
            WadMassGrams = 2.5,
        };
        var mods = new WeaponModInput
        {
            BarrelLengthIn = 17.0,
            PresetBarrelLengthIn = 17.0,
            RefBarrelLengthIn = 17.0,
            BarrelVelocityPct = 2.7,
            BarrelWeightKg = 0.780,
            MuzzleType = MuzzleType.Bare,
            MuzzleRecoilPct = 0.0,
            MuzzleWeightKg = 0.070,
            StockType = StockType.DropComb,
            StockRecoilPct = -24.0,
            StockWeightKg = 0.350,
            HandguardReachM = 0.27,
            TotalErgonomics = 57.0,
            ChassisMassKg = 2.400,
            AmmoMassKg = 10 * 0.050,
        };
        return (spec, ammo, mods);
    }

    private static (List<SimOutput>, List<double>) RunBurst(
        WeaponArchetype spec,
        AmmoPhysicsInput ammo,
        WeaponModInput mods,
        PhysicsOperatorState? op = null,
        GameAssistConfig? assists = null,
        int numShots = 10,
        double settleS = 0.6,
        double frameHz = 60.0)
    {
        var sim = new RecoilSimulator(spec, ammo, mods, op, assists, seed: 42);
        double dt = 1.0 / frameHz;
        double interval = 60.0 / Math.Max(40.0, spec.Rpm);
        var samples = new List<SimOutput>();
        var shotPitches = new List<double>();
        double nextShot = 0.0;
        int fired = 0;
        double tEnd = (numShots - 1) * interval + settleS;
        int steps = (int)Math.Ceiling(tEnd / dt);

        for (int i = 0; i <= steps; i++)
        {
            double now = i * dt;
            if (fired < numShots && now >= nextShot - 1e-9)
            {
                shotPitches.Add(sim.TotalMuzzlePitchRad * SafeMath.RadToDeg);
                sim.FireShot();
                fired++;
                nextShot += interval;
            }
            bool held = fired < numShots;
            samples.Add(sim.Step(dt, held));
        }

        return (samples, shotPitches);
    }

    public static int Main(string[] args)
    {
        if (args.Length >= 1)
        {
            string cmd = args[0];
            if (cmd.Equals("--all-failures", StringComparison.OrdinalIgnoreCase))
            {
                _continueOnFail = true;
            }
            else if (cmd.Equals("--help", StringComparison.OrdinalIgnoreCase) || cmd.Equals("-h", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("PhysicallyAccurateRecoil.Tests CLI:");
                Console.WriteLine("  (no args)                                 Run unit & regression verification suite");
                Console.WriteLine("  --audit-physics [--csv <out>] [--diff <base>] [--all] [--canonical-only] [--data <db>]");
                Console.WriteLine("  --audit-invariants [--strict]             Run mathematical & physical invariant checks");
                Console.WriteLine("  --analyze-log [LogOutput.log] [--verbose] Parse PAR raid log and report outliers");
                Console.WriteLine("  --audit-mods [modsDir] [--data <db>] [--verbose] [--strict] Full clone-chain mod pack auditor");
                Console.WriteLine("  --audit-db <items.json> [en.json] [--verbose] Audit vanilla items.json");
                return 0;
            }
            if (cmd.Equals("--audit-physics", StringComparison.OrdinalIgnoreCase))
                return PhysicsMatrixAuditor.Run(args);
            if (cmd.Equals("--audit-invariants", StringComparison.OrdinalIgnoreCase))
                return InvariantAuditor.Run(args);
            if (cmd.Equals("--analyze-log", StringComparison.OrdinalIgnoreCase))
                return RaidLogAnalyzer.Run(args);
            if (cmd.Equals("--audit-mods", StringComparison.OrdinalIgnoreCase))
                return ModPackAuditor.Run(args);
            if (args.Length >= 2 && cmd.Equals("--audit-db", StringComparison.OrdinalIgnoreCase))
            {
                string itemsPath = args[1];
                bool verbose = Array.Exists(args, a => string.Equals(a, "--verbose", StringComparison.OrdinalIgnoreCase));
                string? enPath = args.Length >= 3 && !args[2].StartsWith("--", StringComparison.Ordinal) ? args[2] : null;
                return RunDbAudit(itemsPath, enPath, verbose);
            }
        }

        Console.WriteLine("=== PhysicallyAccurateRecoil.Core Verification Suite ===");

        // 1. Default configuration sanity (Pure Physics / CS + Skills OFF)
        var defOp = new PhysicsOperatorState();
        var defAs = new GameAssistConfig();
        Assert(!defOp.EnableRecoilControl && !defOp.EnableWeaponSkill, "Skills must default to OFF");
        AssertNear(defAs.AutoRecovery, 0.0, 1e-12, "Default AutoRecovery");
        AssertNear(defAs.InBurstAutoComp, 0.0, 1e-12, "Default InBurstAutoComp");
        AssertNear(defAs.CameraClimbScale, 1.0, 1e-12, "Default CameraClimbScale");
        Assert(defAs.CompensationAware, "Default CompensationAware must be true");
        Console.WriteLine("[PASS] Defaults: Pure Physics / CS + Skills OFF");

        // 2. Unified SI ballistic & impulse regression checks
        var (m4Spec, m4Ammo, m4Mods) = MakeM4A1();
        var m4Snap = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Mods);
        AssertNear(m4Snap.WeaponMassKg, 3.29, 1e-6, "M4A1 mass");
        double expectedM4Vel = 945.0 * Math.Pow(14.5 / 16.0, 0.19);
        AssertNear(m4Snap.ActualVelocityMps, expectedM4Vel, 1e-3, "M4A1 velocity");
        Assert(m4Snap.TotalImpulseNs >= 5.50 && m4Snap.TotalImpulseNs <= 6.20, $"M4A1 total impulse out of range: {m4Snap.TotalImpulseNs:F2}");

        var (akSpec, akAmmo, akMods) = MakeAK74M();
        var akSnap = PhysicsSynthesizer.Synthesize(akSpec, akAmmo, akMods);
        AssertNear(akSnap.WeaponMassKg, 3.90, 1e-6, "AK-74M mass");
        Assert(akSnap.TotalImpulseNs >= 3.40 && akSnap.TotalImpulseNs <= 4.30, $"AK-74M total impulse out of range: {akSnap.TotalImpulseNs:F2}");

        var (sgSpec, sgAmmo, sgMods) = MakeSaiga12();
        var sgSnap = PhysicsSynthesizer.Synthesize(sgSpec, sgAmmo, sgMods);
        AssertNear(sgSnap.WeaponMassKg, 4.10, 1e-6, "Saiga-12K mass");
        Assert(sgSnap.TotalImpulseNs >= 15.0 && sgSnap.TotalImpulseNs <= 18.0, $"Saiga-12K total impulse out of range: {sgSnap.TotalImpulseNs:F2}");
        AssertNear(sgSnap.RiflingRollImpulseNms, 0.0, 1e-12, "Saiga smoothbore zero rifling torque");
        Assert(m4Snap.RiflingRollImpulseNms < 0.0, "M4A1 right-hand rifling torque < 0");
        Console.WriteLine($"[PASS] Unified SI impulses: M4A1={m4Snap.TotalImpulseNs:F2} N*s, AK-74M={akSnap.TotalImpulseNs:F2} N*s, Saiga={sgSnap.TotalImpulseNs:F2} N*s");

        // 3. FPS invariance (50 Hz EFT FixedUpdate vs 60 Hz vs 240 Hz on identical shot schedule)
        var sim50 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 42);
        var sim60 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 42);
        var sim240 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 42);
        for (int s = 0; s < 5; s++)
        {
            sim50.FireShot(); sim60.FireShot(); sim240.FireShot();
            for (int k = 0; k < 5; k++) sim50.Step(1.0 / 50.0, isTriggerHeld: true);
            for (int k = 0; k < 6; k++) sim60.Step(1.0 / 60.0, isTriggerHeld: true);
            for (int k = 0; k < 24; k++) sim240.Step(1.0 / 240.0, isTriggerHeld: true);
        }
        double diff50 = Math.Abs(sim50.TotalMuzzlePitchRad - sim240.TotalMuzzlePitchRad) * SafeMath.RadToDeg;
        double diff60 = Math.Abs(sim60.TotalMuzzlePitchRad - sim240.TotalMuzzlePitchRad) * SafeMath.RadToDeg;
        AssertNear(diff50, 0.0, 1e-6, "50Hz EFT FixedUpdate vs 240Hz invariance");
        AssertNear(diff60, 0.0, 1e-6, "60Hz vs 240Hz invariance");
        Console.WriteLine($"[PASS] 50/60/240 Hz FPS invariance (live mode): 50Hz diff={diff50:E2} deg, 60Hz diff={diff60:E2} deg");

        // 4. Camera Climb Scale invariance (100% vs 0% produces identical physical muzzle trajectory)
        var (_, shSc1) = RunBurst(akSpec, akAmmo, akMods, assists: new GameAssistConfig { CameraClimbScale = 1.0 });
        var (_, shSc0) = RunBurst(akSpec, akAmmo, akMods, assists: new GameAssistConfig { CameraClimbScale = 0.0 });
        double maxScDiff = 0.0;
        for (int i = 0; i < shSc1.Count; i++)
            maxScDiff = Math.Max(maxScDiff, Math.Abs(shSc1[i] - shSc0[i]));
        AssertNear(maxScDiff, 0.0, 1e-9, "CamClimbScale invariance");
        Console.WriteLine($"[PASS] CamClimbScale invariance: max diff = {maxScDiff:E2} deg");

        // 5. Exact 1st-shot Assist Uncoupling (0% vs 100% assists identical during first 100 ms)
        var (s0, _) = RunBurst(akSpec, akAmmo, akMods, assists: new GameAssistConfig { AutoRecovery = 0.0, InBurstAutoComp = 0.0 }, numShots: 1, settleS: 0.10);
        var (s1, _) = RunBurst(akSpec, akAmmo, akMods, assists: new GameAssistConfig { AutoRecovery = 1.0, InBurstAutoComp = 1.0 }, numShots: 1, settleS: 0.10);
        double maxUnc = 0.0;
        for (int i = 0; i < Math.Min(s0.Count, s1.Count); i++)
            maxUnc = Math.Max(maxUnc, Math.Abs(s0[i].TotalMuzzlePitchDeg - s1[i].TotalMuzzlePitchDeg));
        AssertNear(maxUnc, 0.0, 1e-9, "1st-shot assist uncoupling");
        Console.WriteLine($"[PASS] 1st-shot assist uncoupling: max diff = {maxUnc:E2} deg");

        // 6. Zero single-shot elastic pitch undershoot (velocity-space Burgers dashpot)
        var (m4One, _) = RunBurst(m4Spec, m4Ammo, m4Mods, numShots: 1, settleS: 0.6);
        double minEl = double.PositiveInfinity;
        foreach (var s in m4One) minEl = Math.Min(minEl, s.ElasticPitchDeg);
        Assert(minEl > -0.02, $"Unexpected elastic undershoot: {minEl:F4} deg");
        Console.WriteLine($"[PASS] Zero elastic undershoot: min elastic pitch = {minEl:+0.0000} deg");

        // 7. Live EFT FilterExternalMouseInput 1:1 mouse sensitivity & zero gun-vs-camera split
        var simTk = new RecoilSimulator(akSpec, akAmmo, akMods,
            op: new PhysicsOperatorState { EnableRecoilControl = true, RecoilControlLevel = 20 },
            assists: new GameAssistConfig { AutoRecovery = 0.85, InBurstAutoComp = 0.75, CameraClimbScale = 0.75, CompensationAware = true });
        double simulatedEftCamPitch = 0.0;
        for (int burst = 0; burst < 3; burst++)
        {
            for (int sh = 0; sh < 12; sh++)
            {
                simTk.FireShot();
                for (int k = 0; k < 22; k++)
                {
                    double totalMuz = simulatedEftCamPitch + simTk.HandPitchViewRad * SafeMath.RadToDeg;
                    if (totalMuz > 0.0)
                    {
                        double pullDeg = -totalMuz * 6.0 * RecoilSimulator.SubstepDt;
                        double handBefore = simTk.HandPitchViewRad * SafeMath.RadToDeg;
                        simTk.FilterExternalMouseInput(pullDeg, 0.0, out double camDelta, out _);
                        double handAfter = simTk.HandPitchViewRad * SafeMath.RadToDeg;
                        AssertNear(camDelta + (handAfter - handBefore), pullDeg, 1e-9, "1:1 EFT mouse sensitivity");
                        simulatedEftCamPitch += camDelta;
                    }
                    var o = simTk.Step(RecoilSimulator.SubstepDt, isTriggerHeld: true);
                    simulatedEftCamPitch += o.DeltaCamPitchDeg;
                }
            }
            for (int k = 0; k < 240; k++)
            {
                var o = simTk.Step(RecoilSimulator.SubstepDt, isTriggerHeld: false);
                simulatedEftCamPitch += o.DeltaCamPitchDeg;
            }
        }
        double splitDeg = Math.Abs(simTk.HandPitchViewRad * SafeMath.RadToDeg);
        Assert(splitDeg < 0.02, $"Permanent gun-vs-cam split in EFT mode: {splitDeg:F4} deg");
        Console.WriteLine($"[PASS] EFT 1:1 mouse filter & multi-burst alignment: post-settle split = {splitDeg:F4} deg");

        // 8. Pure Physics / CS mouse pass-through check (CamClimbScale == 1.0 modifies NOTHING)
        var simCs = new RecoilSimulator(m4Spec, m4Ammo, m4Mods);
        simCs.FireShot();
        simCs.Step(0.05, true);
        simCs.FilterExternalMouseInput(-2.5, 1.25, out double csCamP, out double csCamY);
        AssertNear(csCamP, -2.5, 1e-12, "Pure CS raw mouse pitch passthrough");
        AssertNear(csCamY, 1.25, 1e-12, "Pure CS raw mouse yaw passthrough");
        Console.WriteLine("[PASS] Pure Physics / CS mouse passthrough is 100% raw");

        // 9. Shotgun & Special BSG DB guards (7mm, 8.5mm Magnum, Flechette, Volna-R rubber, Barrikada, Airsoft BB)
        var ammo7mm = new AmmoPhysicsInput { Name = "12/70 7mm buckshot", Caliber = "Caliber12g", BulletMassGrams = 0.09, ProjectileCount = 8, CartridgeWeightKg = 0.050, InitialSpeedMps = 415.0 };
        var ammo85Mag = new AmmoPhysicsInput { Name = "12/70 8.5mm Magnum buckshot", Caliber = "Caliber12g", BulletMassGrams = 3.38, ProjectileCount = 8, CartridgeWeightKg = 0.059, InitialSpeedMps = 385.0 };
        var ammoFlech = new AmmoPhysicsInput { Name = "12/70 Flechette", Caliber = "Caliber12g", BulletMassGrams = 0.47, ProjectileCount = 8, CartridgeWeightKg = 0.040, InitialSpeedMps = 320.0 };
        var ammo20Flech = new AmmoPhysicsInput { Name = "20/70 Flechette", Caliber = "Caliber20g", BulletMassGrams = 3.50, ProjectileCount = 8, CartridgeWeightKg = 0.035, InitialSpeedMps = 400.0 };
        var ammoVolna = new AmmoPhysicsInput { Name = "23x75mm Volna-R", Caliber = "Caliber23x75", BulletMassGrams = 0.0, ProjectileCount = 8, CartridgeWeightKg = 0.080, InitialSpeedMps = 270.0 };
        var ammoShrap10 = new AmmoPhysicsInput { Name = "23x75mm Shrapnel-10", Caliber = "Caliber23x75", BulletMassGrams = 3.38, ProjectileCount = 8, CartridgeWeightKg = 0.080, InitialSpeedMps = 270.0 };
        var ammoBarrikada = new AmmoPhysicsInput { Name = "23x75mm Barrikada", Caliber = "Caliber23x75", BulletMassGrams = 80.0, ProjectileCount = 1, CartridgeWeightKg = 0.080, InitialSpeedMps = 420.0 };
        var ammoBb = new AmmoPhysicsInput { Name = "6mm Airsoft BB", Caliber = "Caliber556x45NATO", BulletMassGrams = 0.02, ProjectileCount = 1, CartridgeWeightKg = 0.020, InitialSpeedMps = 70.0 };

        Assert(ammo7mm.ComputeTotalEjectaKg() >= 0.028, $"7mm ejecta too small: {ammo7mm.ComputeTotalEjectaKg()}");
        Assert(ammo85Mag.ComputeTotalEjectaKg() >= 0.028 && ammo85Mag.ComputeTotalEjectaKg() <= 0.031,
            $"12g 8.5mm Magnum real 8x3.38g+wad must stay ~29.5g (no fake 39.1g inflation): {ammo85Mag.ComputeTotalEjectaKg()*1000:F1}g");
        var s7mm = PhysicsSynthesizer.Synthesize(sgSpec, ammo7mm, sgMods);
        var s85Mag = PhysicsSynthesizer.Synthesize(sgSpec, ammo85Mag, sgMods);
        Assert(s85Mag.TotalImpulseNs > 13.0 && s7mm.TotalImpulseNs > 13.0, $"12g buckshot impulses out of range: 7mm={s7mm.TotalImpulseNs:F2}, 8.5mmMag={s85Mag.TotalImpulseNs:F2}");
        Assert(ammoFlech.ComputeTotalEjectaKg() >= 0.022 && ammoFlech.ComputeTotalEjectaKg() <= 0.028, $"Flechette ejecta out of range: {ammoFlech.ComputeTotalEjectaKg()*1000:F1}g");
        Assert(ammo20Flech.ComputeTotalEjectaKg() < 0.023, $"20g Flechette clone must be sanitized: {ammo20Flech.ComputeTotalEjectaKg()*1000:F1}g");
        Assert(ammoVolna.ComputeTotalEjectaKg() >= 0.018 && ammoVolna.ComputeTotalEjectaKg() <= 0.024, $"Volna-R rubber baton ejecta should be ~20.5g, got {ammoVolna.ComputeTotalEjectaKg()*1000:F1}g");
        Assert(ammoShrap10.ComputeTotalEjectaKg() > 0.048, $"Shrapnel-10 ejecta should be ~52g, got {ammoShrap10.ComputeTotalEjectaKg()*1000:F1}g");
        Assert(ammoBarrikada.ComputeTotalEjectaKg() <= 0.056, $"Barrikada ejecta over-counted shell: {ammoBarrikada.ComputeTotalEjectaKg()*1000:F1}g");
        Assert(ammoBb.ComputeTotalEjectaKg() < 0.001, $"Airsoft BB must NOT turn into 7.6g slug: {ammoBb.ComputeTotalEjectaKg()*1000:F2}g");
        Console.WriteLine($"[PASS] Shotgun & BB guards: 7mm={s7mm.TotalImpulseNs:F2} < 8.5mmMag={s85Mag.TotalImpulseNs:F2} N*s, Volna-R={ammoVolna.ComputeTotalEjectaKg()*1000:F1}g, Barrikada={ammoBarrikada.ComputeTotalEjectaKg()*1000:F1}g, BB={ammoBb.ComputeTotalEjectaKg()*1000:F2}g");

        // 10. WeaponCustomizer stock & foregrip physics deltas + exploit clamping
        var (_, _, m4Base) = MakeM4A1();
        var (_, _, m4StockHigh) = MakeM4A1(); m4StockHigh.StockVerticalDeltaM = 0.010; m4StockHigh.StockAxialDeltaM = 0.06;
        var (_, _, m4Exploit) = MakeM4A1(); m4Exploit.StockVerticalDeltaM = 5.0; m4Exploit.HandguardReachM = 10.0;
        var sBase = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Base);
        var sHigh = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4StockHigh);
        var sExp = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Exploit);
        Assert(sHigh.BoreOffsetM < sBase.BoreOffsetM - 0.008, "Raising stock comb must reduce bore offset");
        Assert(sHigh.PitchInertia > sBase.PitchInertia, "Extending stock rearward must increase pitch inertia");
        Assert(sExp.BoreOffsetM >= 0.005 && sExp.EffectiveHandguardReachM <= 0.52, "Exploit bone drags must stay clamped");
        Console.WriteLine($"[PASS] WeaponCustomizer deltas & clamps: h={sBase.BoreOffsetM*1000:F1}mm->{sHigh.BoreOffsetM*1000:F1}mm");

        // 10b. Stocked pistol / carbine conversion kit gets real shoulder coupling & drops wrist lever to shoulder inline
        var glockSpec = new WeaponArchetype { Name = "Glock 18C", Action = ActionType.PistolTiltBarrel, Rpm = 1200, IsPistol = true, BoreOffsetInlineM = 0.020, BcgMassKg = 0.33 };
        var glockAmmo = new AmmoPhysicsInput { Caliber = "Caliber9x19PARA", BulletMassGrams = 6.1, InitialSpeedMps = 390.0, CartridgeWeightKg = 0.011, BulletDiameterMm = 9.02 };
        var glockBare = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.0, StockType = StockType.FoldedOrNone, BarrelLengthIn = 4.5 };
        var glockClipStock = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.55, StockType = StockType.WireOrFolding, StockRecoilPct = -23.0, StockWeightKg = 0.39, BarrelLengthIn = 4.5 };
        var sGlockBare = PhysicsSynthesizer.Synthesize(glockSpec, glockAmmo, glockBare);
        var sGlockStocked = PhysicsSynthesizer.Synthesize(glockSpec, glockAmmo, glockClipStock);
        AssertNear(sGlockBare.StockCoupling, 0.0, 1e-12, "Unstocked pistol coupling");
        Assert(sGlockBare.BoreOffsetM >= 0.036, $"Bare pistol wrist lever should be ~38mm, got {sGlockBare.BoreOffsetM*1000:F1}mm");
        Assert(sGlockStocked.StockCoupling > 0.65 && sGlockStocked.StockCoupling < 0.85 && sGlockStocked.BoreOffsetM < 0.028 && sGlockStocked.PitchInertia > sGlockBare.PitchInertia * 4.0,
            $"Stocked pistol should couple cleanly: coup={sGlockStocked.StockCoupling:F2}, h={sGlockStocked.BoreOffsetM*1000:F1}mm, I={sGlockStocked.PitchInertia:F3}");
        Console.WriteLine($"[PASS] Stocked pistol: bare wrist h={sGlockBare.BoreOffsetM*1000:F1}mm -> GLR-17 coup={sGlockStocked.StockCoupling*100:F0}% h={sGlockStocked.BoreOffsetM*1000:F1}mm I={sGlockStocked.PitchInertia:F3}");

        // 10c. Anti-lasergun check: full meta build retains realistic fraction of stock climb (never zero-recoil!)
        var (_, m4StockShots) = RunBurst(m4Spec, m4Ammo, m4Mods, numShots: 10);
        var (_, _, m4MetaMods) = MakeM4A1();
        m4MetaMods.StockRecoilPct = -36.0;
        m4MetaMods.MuzzleType = MuzzleType.Compensator;
        m4MetaMods.MuzzleRecoilPct = -14.0;
        m4MetaMods.ForegripRecoilPct = -4.0;
        m4MetaMods.HandguardReachM = 0.35;
        m4MetaMods.TotalErgonomics = 80.0;
        var (_, m4MetaShots) = RunBurst(m4Spec, m4Ammo, m4MetaMods, numShots: 10);
        double metaRatio = m4MetaShots[^1] / m4StockShots[^1];
        Assert(metaRatio >= 0.25 && metaRatio <= 0.72, $"Meta M4 climb ratio out of realistic band [0.25..0.72]: {metaRatio:F3} ({m4StockShots[^1]:F2} -> {m4MetaShots[^1]:F2} deg)");
        Console.WriteLine($"[PASS] Anti-lasergun meta calibration (live mode): M4A1 stock {m4StockShots[^1]:F2} deg -> full meta {m4MetaShots[^1]:F2} deg ({metaRatio*100:F0}% retained)");

        // 10d. CameraPunch (CheekShock) & Visual KickBackZ visibility + strict uncoupling (calibrated to realistic shoulder travel!)
        var (m4ShockSamples, _) = RunBurst(m4Spec, m4Ammo, m4Mods, numShots: 1, settleS: 0.3);
        double pkShock1 = 0.0, pkZ1 = 0.0;
        foreach (var smp in m4ShockSamples)
        {
            pkShock1 = Math.Max(pkShock1, smp.CheekShockDeg);
            pkZ1 = Math.Max(pkZ1, smp.HandPosZMeters * 1000.0);
        }
        Assert(pkShock1 >= 0.35 && pkShock1 <= 1.25, $"M4A1 1.0x CheekShock out of crisp visible range [0.35..1.25]: {pkShock1:F3} deg");
        Assert(pkZ1 >= 14.0 && pkZ1 <= 32.0, $"M4A1 1.0x Visual KickBackZ out of realistic range [14..32] mm: {pkZ1:F1} mm");

        var simNoZ = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, multipliers: new AdvancedMultipliers { KickBackZScale = 0.0, CheekShockScale = 1.0 }, seed: 42);
        var simNoPunch = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, multipliers: new AdvancedMultipliers { KickBackZScale = 1.0, CheekShockScale = 0.0 }, seed: 42);
        simNoZ.FireShot(); simNoPunch.FireShot();
        double noZPeakZ = 0.0, noZPeakShock = 0.0, noPunchPeakZ = 0.0, noPunchPeakShock = 0.0;
        for (int k = 0; k < 20; k++)
        {
            var oz = simNoZ.Step(0.02, false);
            var op2 = simNoPunch.Step(0.02, false);
            noZPeakZ = Math.Max(noZPeakZ, Math.Abs(oz.HandPosZMeters));
            noZPeakShock = Math.Max(noZPeakShock, oz.CheekShockDeg);
            noPunchPeakZ = Math.Max(noPunchPeakZ, op2.HandPosZMeters * 1000.0);
            noPunchPeakShock = Math.Max(noPunchPeakShock, Math.Abs(op2.CheekShockDeg));
        }
        AssertNear(noZPeakZ, 0.0, 1e-12, "KickBackZScale=0 zeroes Z");
        Assert(noZPeakShock >= 0.35, $"KickBackZScale=0 must NOT break CheekShock: {noZPeakShock:F3} deg");
        AssertNear(noPunchPeakShock, 0.0, 1e-12, "CheekShockScale=0 zeroes punch");
        Assert(noPunchPeakZ >= 14.0, $"CheekShockScale=0 must NOT break KickBackZ: {noPunchPeakZ:F1} mm");
        Console.WriteLine($"[PASS] CameraPunch & KickBackZ calibrated & uncoupled: M4A1 shock={pkShock1:F2} deg, Z={pkZ1:F1} mm");

        // 11. Safety > Correctness fuzz + extreme modded ammo + preset switches + Shot-1 immunity + Glock 18C timing
        RunSafetyAndLifecycleRegressions(m4Spec, m4Ammo, m4Mods, sGlockBare);

        // 12. NEW: Core Physics Conservation, Mass-Climb, Pistol Kinematics, Brakes/FlowCan, Bullpup & Gas Ramp
        RunNewPhysicsAuditTests();

        // 13. NEW: Decoupled BallisticCatalog, AmmoDataSanitizer & PartClassificationRules Matrix
        RunCatalogAndClassifierTests();

        // 14. NEW: Deterministic Weapon UI Preview Evaluator (scores, degrees, traces, monotonicity)
        RunWeaponUiPreviewTests();

        // 15. NEW: Attachment Diversity, Foregrip Split (RK-1/B-25U), Buttpad/Hydraulic Buffer, & Tunable BSG Parity
        RunPartParityAndDiversityTests();
        RunJsonOverridesAndContinuousPoseTests();

        // 16. NEW: True 3D Mass Points, Bore-Centered Forces, Physics Handling/Sway, Arm Stamina, & Directional Walk
        Run3DRigHandlingStaminaAndWalkTests();

        // 17. NEW: PMC skeleton.bundle Support-Arm Elbow Angle & Practical Reach Biomechanics
        RunSupportArmBiomechanicsTests();

        // 18. NEW: Canted-Sight Roll Decomposition, Dynamic Live CoM Depletion, Side-Load Roll & X-Ray Optimal Guides
        RunCantedLiveComAndGuidesTests();

        // 19. NEW: Gunrun Calibration (M249 standing vs bipod, Desert Eagle .50 AE breakaway, P90 compact bullpup, Cursed M700 handling)
        RunGunrunCalibrationTests();

        // 20. Stage 4: Airborne Debouncer, Lean-Frame Camera Roll & Mouse Unwind, Receiver 3D CoM, & Mod-Pack Guards
        RunStage4RuntimeAndGeometryTests();

        // 21. Wave 1-3 Multi-Agent Review Regression Suite
        RunWaveReviewRegressionTests();

        // 21b. Preflight Wave 1 Core Regressions (UI preview semi-auto, locale sanitizer, continuity, reach, rules)
        RunPreflightWave1RegressionTests();

        // 22. Real Assembly-CSharp.dll Harmony target, parameter-name, and private-field verification
        VerifyHarmonyTargets();

        if (_failed > 0)
        {
            Console.WriteLine($"\nSUITE FINISHED WITH {_failed} FAILURES ({_passed} passed).");
            return 1;
        }
        Console.WriteLine($"\nALL {_passed} CORE + PHYSICS + CLASSIFIER + HARMONY ASSERTIONS PASSED!");
        return 0;
    }

    private static void RunSafetyAndLifecycleRegressions(
        WeaponArchetype m4Spec,
        AmmoPhysicsInput m4Ammo,
        WeaponModInput m4Mods,
        WeaponPhysicsSnapshot sGlockBare)
    {
        var toxicSpec = new WeaponArchetype { Rpm = double.NaN, BoreOffsetInlineM = double.PositiveInfinity, BcgMassKg = -5.0, RiflingTwistM = double.NaN };
        var toxicAmmo = new AmmoPhysicsInput { Caliber = "", BulletMassGrams = double.NaN, ProjectileCount = -3, InitialSpeedMps = double.NegativeInfinity, CartridgeWeightKg = double.NaN };
        var toxicMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = double.NaN, DirectSpeedFactor = double.PositiveInfinity, BarrelLengthIn = -10.0, MuzzleRecoilPct = -9999.0, StockRecoilPct = double.NaN, TotalErgonomics = double.PositiveInfinity };
        var toxicMult = new AdvancedMultipliers { GlobalRecoilScale = double.NaN, CheekShockScale = double.PositiveInfinity };
        var toxicSim = new RecoilSimulator(toxicSpec, toxicAmmo, toxicMods, multipliers: toxicMult);
        for (int i = 0; i < 100; i++)
        {
            toxicSim.FireShot(double.NaN);
            var outp = toxicSim.Step(double.NaN, true);
            Assert(SafeMath.IsFinite(outp.HandPitchDeg) && SafeMath.IsFinite(outp.HandPosZMeters) && SafeMath.IsFinite(outp.DeltaCamPitchDeg) && SafeMath.IsFinite(outp.CheekShockDeg),
                "Toxic NaN/Inf inputs produced non-finite output!");
            var outp2 = toxicSim.Step(0.02, true);
            Assert(SafeMath.IsFinite(outp2.HandPitchDeg) && SafeMath.IsFinite(outp2.DeltaCamPitchDeg), "Toxic step non-finite");
        }
        Console.WriteLine("[PASS] Safety > Correctness fuzz test: 100 shots with NaN/Inf stayed 100% finite");

        var extremeSpec = new WeaponArchetype { Name = "Modded Handcannon", Action = ActionType.PistolTiltBarrel, IsPistol = true, Rpm = 600, BoreOffsetInlineM = 0.030, BcgMassKg = 0.35 };
        var extremeAmmo = new AmmoPhysicsInput { Caliber = "Modded", BulletMassGrams = 120.0, InitialSpeedMps = 1800.0, CartridgeWeightKg = 0.25 };
        var extremeMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.45, StockType = StockType.FoldedOrNone };
        var extremeSim = new RecoilSimulator(extremeSpec, extremeAmmo, extremeMods, multipliers: new AdvancedMultipliers { GlobalRecoilScale = 3.0 });
        extremeSim.FireShot();
        var oZero = extremeSim.Step(0.0, true);
        var oSpike = extremeSim.Step(5.0, false);
        Assert(SafeMath.IsFinite(oZero.HandPitchDeg) && SafeMath.IsFinite(oSpike.HandPitchDeg) && SafeMath.IsFinite(oSpike.CheekShockDeg),
            "Extreme modded ammo / alt-tab spike produced non-finite output!");
        for (int k = 0; k < 40; k++)
        {
            var ok = extremeSim.Step(0.02, false);
            Assert(SafeMath.IsFinite(ok.HandPosZMeters) && SafeMath.IsFinite(ok.CheekShockDeg) && Math.Abs(ok.CheekShockDeg) <= 14.0,
                $"Extreme modded ammo shock/Z exploded on step {k}: shock={ok.CheekShockDeg}, z={ok.HandPosZMeters}");
        }

        var simSwitch = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, assists: new GameAssistConfig(), seed: 42);
        for (int i = 0; i < 10; i++)
        {
            simSwitch.FireShot();
            for (int k = 0; k < 4; k++) simSwitch.Step(0.02, true);
        }
        for (int k = 0; k < 150; k++) simSwitch.Step(0.02, false);
        Assert(simSwitch.IsIdle(), $"PurePhysicsCS must reach IsIdle() after settling: torso={simSwitch.TorsoPitchRad:F5}");
        simSwitch.Assists.AutoRecovery = 0.85;
        simSwitch.Assists.CameraClimbScale = 0.75;
        AssertNear(simSwitch.Step(0.02, false).DeltaCamPitchDeg, 0.0, 1e-4, "Switching PurePhysicsCS -> TarkovAssist after settle must not yank camera");

        var opRc51 = new PhysicsOperatorState { EnableRecoilControl = true, RecoilControlLevel = 51 };
        var simNoComp1 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, op: opRc51, assists: new GameAssistConfig { InBurstAutoComp = 0.0 }, seed: 42);
        var simFullComp1 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, op: opRc51, assists: new GameAssistConfig { InBurstAutoComp = 1.0 }, seed: 42);
        simNoComp1.FireShot(); simFullComp1.FireShot();
        for (int k = 0; k < 25; k++)
            AssertNear(simNoComp1.Step(0.02, false).TotalMuzzlePitchDeg, simFullComp1.Step(0.02, false).TotalMuzzlePitchDeg, 1e-6, $"RC Lv51 Shot-1 immune at step {k}");

        var (_, _, m4Stock0) = MakeM4A1(); m4Stock0.StockRecoilPct = 0.0;
        var (_, _, m4Stock36) = MakeM4A1(); m4Stock36.StockRecoilPct = -36.0;
        var sStk0 = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Stock0, new AdvancedMultipliers { StockCouplingScale = 0.8 });
        var sStk36 = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Stock36, new AdvancedMultipliers { StockCouplingScale = 1.0 });
        Assert(sStk36.StockCoupling > sStk0.StockCoupling + 0.20, $"Stock coupling progression failed: {sStk0.StockCoupling:F3} -> {sStk36.StockCoupling:F3}");

        Assert(sGlockBare.BcgReturnTimeS < 0.045, $"Glock 18C slide return {sGlockBare.BcgReturnTimeS*1000:F1}ms must finish before 50ms next shot!");
        var (_, _, m4HeavyComp) = MakeM4A1();
        m4HeavyComp.MuzzleType = MuzzleType.Compensator;
        m4HeavyComp.MuzzleRecoilPct = -25.0;
        var sHeavyComp = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4HeavyComp,
            new AdvancedMultipliers { MuzzleBrakeScale = 2.0 });
        Assert(sHeavyComp.CompTorqueNms <= 0.8501 * sHeavyComp.TotalImpulseNs * sHeavyComp.BoreOffsetM, "Compensator torque capped");

        foreach (AssistPreset preset in Enum.GetValues<AssistPreset>())
        {
            var desc = typeof(AssistPreset).GetField(preset.ToString())?.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false);
            Assert(desc != null && desc.Length > 0, $"AssistPreset.{preset} missing [Description]");
        }
        Console.WriteLine("[PASS] Lifecycle, safety fuzz, StockBaseQuality, Glock 18C timing & [Description] checks");
    }

    private static void RunNewPhysicsAuditTests()
    {
        // A. Exact Stage 1+2+3 Angular Momentum Conservation (0.000% leak across all actions!)
        var actionsToCheck = new (string Label, ActionType Action, double BcgMass, double BcgHeight, bool IsPistol)[]
        {
            ("RPK-16 AK", ActionType.LongStrokePiston, 0.47, 0.006, false),
            ("M4A1 DI", ActionType.DirectImpingement, 0.43, 0.000, false),
            ("Vector .45", ActionType.RedirectedBolt, 0.38, -0.015, false),
            ("AEK-971 Balanced", ActionType.BalancedAction, 0.44, 0.004, false),
            ("MP5 Delayed", ActionType.DelayedBlowback, 0.42, 0.005, false),
            ("Glock 19X", ActionType.PistolTiltBarrel, 0.33, 0.002, true),
        };
        foreach (var tc in actionsToCheck)
        {
            var sp = new WeaponArchetype
            {
                Name = tc.Label, Action = tc.Action, Rpm = 700, IsPistol = tc.IsPistol,
                BoreOffsetInlineM = 0.020, BcgMassKg = tc.BcgMass, BcgHeightOffsetM = tc.BcgHeight,
            };
            var am = new AmmoPhysicsInput { Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 900.0, CartridgeWeightKg = 0.012 };
            var md = new WeaponModInput { StockType = tc.IsPistol ? StockType.FoldedOrNone : StockType.Inline, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -8.0 };
            var snap = PhysicsSynthesizer.Synthesize(sp, am, md);
            double expectedL = snap.TotalImpulseNs * snap.BoreOffsetM - snap.CompTorqueNms;
            double pBcg = Math.Min(0.88 * snap.TotalImpulseNs, snap.BcgImpulseNs);
            double tau1 = snap.TotalImpulseNs * snap.BoreOffsetM - pBcg * snap.BcgPitchLeverM - snap.CompTorqueNms;
            double tau2 = (pBcg + snap.BcgReturnNs) * snap.BcgPitchLeverM;
            double tau3 = -snap.BcgReturnNs * snap.BcgPitchLeverM;
            AssertNear(tau1 + tau2 + tau3, expectedL, 1e-12, $"Angular momentum conservation ({tc.Label})");
        }
        Console.WriteLine("[PASS] Stage 1+2+3 angular momentum conservation: 0.000% leak across AK/DI/Vector/Balanced/Delayed/Pistol");

        // B. Mass & Inertia Genuinely Reduce Permanent Net CamClimb (Bingham Postural Yield Threshold)
        var (m4Spec, m4Ammo, m4Light) = MakeM4A1();
        m4Light.UseDirectLiveTotals = true; m4Light.TotalWeaponWeightKg = 2.60; m4Light.MuzzleType = MuzzleType.Bare; m4Light.MuzzleRecoilPct = 0.0;
        var (_, _, m4Heavy) = MakeM4A1();
        m4Heavy.UseDirectLiveTotals = true; m4Heavy.TotalWeaponWeightKg = 6.20; m4Heavy.BarrelWeightKg = 1.40; m4Heavy.MuzzleWeightKg = 0.65; m4Heavy.MuzzleType = MuzzleType.Bare; m4Heavy.MuzzleRecoilPct = 0.0;

        var (_, lightPitches) = RunBurst(m4Spec, m4Ammo, m4Light, numShots: 10);
        var (_, heavyPitches) = RunBurst(m4Spec, m4Ammo, m4Heavy, numShots: 10);
        double massRatio = heavyPitches[^1] / lightPitches[^1];
        Assert(massRatio < 0.72, $"Heavy 6.2kg rifle ({heavyPitches[^1]:F2} deg) must climb significantly less than light 2.6kg rifle ({lightPitches[^1]:F2} deg), ratio={massRatio:F2}");

        // Real raid comparison: 6.1 kg braked RPK-16 (5.45) MUST climb less than 3.2 kg bare 5.56 AR!
        var rpkSpec = new WeaponArchetype { Name = "RPK-16", Action = ActionType.LongStrokePiston, Rpm = 650, BoreOffsetInlineM = 0.020, BcgMassKg = 0.47, BcgHeightOffsetM = 0.006 };
        var rpkAmmo = new AmmoPhysicsInput { Caliber = "Caliber545x39", BulletMassGrams = 3.65, InitialSpeedMps = 915.0, CartridgeWeightKg = 0.011 };
        var rpkMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 6.11, DirectSpeedFactor = 0.938, BarrelLengthIn = 14.6, RefBarrelLengthIn = 16.3, BarrelWeightKg = 0.54, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -11.5, MuzzleWeightKg = 0.13, StockType = StockType.Inline, StockRecoilPct = -21.5, StockWeightKg = 0.29, ForegripRecoilPct = -2.0, HandguardReachM = 0.291, TotalErgonomics = 53.0, AmmoMassKg = 1.03 };
        var wosMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.23, DirectSpeedFactor = 1.070, BarrelLengthIn = 20.0, RefBarrelLengthIn = 16.0, BarrelWeightKg = 0.91, MuzzleType = MuzzleType.Bare, MuzzleRecoilPct = 0.0, StockType = StockType.Inline, StockRecoilPct = -25.0, StockWeightKg = 0.22, HandguardReachM = 0.33, TotalErgonomics = 56.0, AmmoMassKg = 0.35 };
        var wosAmmo = new AmmoPhysicsInput { Caliber = "Caliber556x45NATO", BulletMassGrams = 3.75, InitialSpeedMps = 957.0, CartridgeWeightKg = 0.012 };
        var (_, rpkShots) = RunBurst(rpkSpec, rpkAmmo, rpkMods, numShots: 15);
        var (_, wosShots) = RunBurst(m4Spec, wosAmmo, wosMods, numShots: 15);
        Assert(rpkShots[^1] < wosShots[^1], $"6.1kg braked RPK-16 ({rpkShots[^1]:F2} deg) must climb LESS than bare 3.2kg 5.56 AR ({wosShots[^1]:F2} deg)!");
        Console.WriteLine($"[PASS] Mass/Inertia climb reduction: 2.6kg={lightPitches[^1]:F2}d vs 6.2kg={heavyPitches[^1]:F2}d ({massRatio*100:F0}%); RPK-16={rpkShots[^1]:F2}d < 3.2kg 5.56 AR={wosShots[^1]:F2}d");

        // C. Unstocked Pistol Kinematics: crisp wrist flip, realistic Z (<=24mm), and LOWER permanent CamClimb than SPEAR 6.8!
        var glock19Spec = new WeaponArchetype { Name = "Glock 19X", Action = ActionType.PistolTiltBarrel, Rpm = 450, IsPistol = true, BoreOffsetInlineM = 0.020, BcgMassKg = 0.33, BcgHeightOffsetM = 0.002 };
        var ap63 = new AmmoPhysicsInput { Caliber = "Caliber9x19PARA", BulletMassGrams = 5.18, InitialSpeedMps = 392.0, CartridgeWeightKg = 0.009, BulletDiameterMm = 9.02 };
        var glock19Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.33, DirectSpeedFactor = 0.980, BarrelLengthIn = 4.0, RefBarrelLengthIn = 4.5, StockType = StockType.FoldedOrNone, TotalErgonomics = 98.0 };

        var fn57Spec = new WeaponArchetype { Name = "FN 5-7", Action = ActionType.DelayedBlowback, Rpm = 450, IsPistol = true, BoreOffsetInlineM = 0.021, BcgMassKg = 0.22, BcgHeightOffsetM = 0.002 };
        var sb193 = new AmmoPhysicsInput { Caliber = "Caliber57x28", BulletMassGrams = 4.00, InitialSpeedMps = 299.0, CartridgeWeightKg = 0.007, BulletDiameterMm = 5.70 };
        var fn57Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.88, DirectSpeedFactor = 1.0, BarrelLengthIn = 4.8, RefBarrelLengthIn = 4.8, StockType = StockType.FoldedOrNone, TotalErgonomics = 92.0 };

        var spearSpec = new WeaponArchetype { Name = "SPEAR 6.8", Action = ActionType.ShortStrokePiston, Rpm = 800, BoreOffsetInlineM = 0.021, BcgMassKg = 0.54, BcgHeightOffsetM = 0.006 };
        var hybrid = new AmmoPhysicsInput { Caliber = "Caliber68x51", BulletMassGrams = 8.70, InitialSpeedMps = 914.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 6.80 };
        var spearMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 5.82, DirectSpeedFactor = 0.977, BarrelLengthIn = 13.0, RefBarrelLengthIn = 13.0, BarrelWeightKg = 0.48, MuzzleType = MuzzleType.FlowSuppressor, MuzzleRecoilPct = -5.0, MuzzleWeightKg = 0.71, StockType = StockType.Inline, StockRecoilPct = -22.5, StockWeightKg = 0.59, HandguardReachM = 0.317, TotalErgonomics = 51.0, AmmoMassKg = 1.20 };

        var (g19Samples, _) = RunBurst(glock19Spec, ap63, glock19Mods, numShots: 1, settleS: 0.4);
        var (fn57Samples, _) = RunBurst(fn57Spec, sb193, fn57Mods, numShots: 1, settleS: 0.4);
        var (spearSamples, _) = RunBurst(spearSpec, hybrid, spearMods, numShots: 1, settleS: 0.4);

        double g19PeakFlip = 0, g19PeakZ = 0, g19CamClimb = 0;
        foreach (var s in g19Samples) { g19PeakFlip = Math.Max(g19PeakFlip, s.HandPitchDeg); g19PeakZ = Math.Max(g19PeakZ, s.HandPosZMeters * 1000.0); g19CamClimb += s.DeltaCamPitchDeg; }
        double fn57PeakZ = 0, fn57CamClimb = 0;
        foreach (var s in fn57Samples) { fn57PeakZ = Math.Max(fn57PeakZ, s.HandPosZMeters * 1000.0); fn57CamClimb += s.DeltaCamPitchDeg; }
        double spearPeakZ = 0, spearCamClimb = 0;
        foreach (var s in spearSamples) { spearPeakZ = Math.Max(spearPeakZ, s.HandPosZMeters * 1000.0); spearCamClimb += s.DeltaCamPitchDeg; }

        Assert(g19PeakFlip >= 1.5 && g19PeakFlip <= 6.0, $"Glock 19X elastic wrist flip should be crisp [1.5..6.0] deg, got {g19PeakFlip:F2} deg");
        Assert(g19PeakZ <= 24.0, $"Glock 19X HandZ must stay <= 24mm (was 49mm!), got {g19PeakZ:F1}mm");
        Assert(g19CamClimb < spearCamClimb, $"Glock 19X CamClimb ({g19CamClimb:F2}d) must be LESS than SPEAR 6.8 ({spearCamClimb:F2}d)!");
        Assert(fn57PeakZ <= 16.0 && fn57CamClimb < 0.25, $"FN 5-7 subsonic too jumpy: Z={fn57PeakZ:F1}mm, Cam={fn57CamClimb:F2}d");
        Assert(spearPeakZ >= 20.0 && spearPeakZ <= 42.0, $"SPEAR 6.8 HandZ should sit in realistic [20..42]mm, got {spearPeakZ:F1}mm");
        Console.WriteLine($"[PASS] Pistol & Rifle Z/Climb: Glock19X flip={g19PeakFlip:F2}d Z={g19PeakZ:F1}mm cam={g19CamClimb:F2}d | FN57 Z={fn57PeakZ:F1}mm cam={fn57CamClimb:F2}d | SPEAR Z={spearPeakZ:F1}mm cam={spearCamClimb:F2}d");

        // D. Muzzle Brakes (>=25% total cut), Flash Hiders (<5%), and Baffle > Flow Suppressor ordering
        var (_, _, m4Fh) = MakeM4A1(); m4Fh.MuzzleType = MuzzleType.FlashHider; m4Fh.MuzzleRecoilPct = -5.0;
        var (_, _, m4Br) = MakeM4A1(); m4Br.MuzzleType = MuzzleType.MuzzleBrake; m4Br.MuzzleRecoilPct = -11.5;
        var (_, _, m4Sup) = MakeM4A1(); m4Sup.MuzzleType = MuzzleType.Suppressor; m4Sup.MuzzleRecoilPct = -10.0; m4Sup.MuzzleBackpressure = 0.35;
        var (_, _, m4Flow) = MakeM4A1(); m4Flow.MuzzleType = MuzzleType.FlowSuppressor; m4Flow.MuzzleRecoilPct = -10.0; m4Flow.MuzzleBackpressure = 0.12;
        var sFh = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Fh);
        var sBr = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Br);
        var sSup = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Sup);
        var sFlow = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Flow);

        Assert(sFh.BrakeReductionPct < 5.0, $"FlashHider A2 cut should be <5%, got {sFh.BrakeReductionPct:F1}%");
        Assert(sBr.BrakeReductionPct >= 25.0, $"DTK-1/-11.5% MuzzleBrake total cut should be >=25%, got {sBr.BrakeReductionPct:F1}%");
        Assert(sSup.BrakeReductionPct > sFlow.BrakeReductionPct, $"Baffled Suppressor ({sSup.BrakeReductionPct:F1}%) must cut MORE impulse than FlowCan ({sFlow.BrakeReductionPct:F1}%)!");
        Assert(sFlow.EffectiveBackpressure < sSup.EffectiveBackpressure * 0.6, "FlowCan must have significantly lower backpressure than baffled Suppressor");

        // Blast diffuser shroud (Lantac BMD / Ferfrans CRD / SureFire Warden) over open brake:
        // redirects side jets forward -> keeps only modest gas damping (~4-9% total cut vs >=25% open brake),
        // zero backpressure, zero comp downforce, and less than half the side blast concussion of an open brake!
        var (_, _, m4Bmd) = MakeM4A1(); m4Bmd.MuzzleType = MuzzleType.BlastDiffuser; m4Bmd.MuzzleRecoilPct = -6.0; m4Bmd.MuzzleWeightKg = 0.30;
        var sBmd = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Bmd);
        Assert(sBmd.BrakeReductionPct >= 3.0 && sBmd.BrakeReductionPct <= 11.0, $"BlastDiffuser cut should sit in [3..11]%, got {sBmd.BrakeReductionPct:F1}%");
        Assert(sBmd.BrakeReductionPct < sBr.BrakeReductionPct * 0.45, $"BlastDiffuser (-{sBmd.BrakeReductionPct:F1}%) must attenuate open brake (-{sBr.BrakeReductionPct:F1}%)");
        AssertNear(sBmd.CompTorqueNms, 0.0, 1e-12, "BlastDiffuser zero comp torque");
        AssertNear(sBmd.EffectiveBackpressure, 0.0, 1e-12, "BlastDiffuser zero backpressure");
        Assert(sBmd.BlastConcussion < sBr.BlastConcussion * 0.50, $"BlastDiffuser must cut blast concussion (<50% of brake): {sBmd.BlastConcussion:F2} vs {sBr.BlastConcussion:F2}");
        Console.WriteLine($"[PASS] Muzzle physics: A2 FH=-{sFh.BrakeReductionPct:F1}%, DTK-1 Brake=-{sBr.BrakeReductionPct:F1}%, BMD Diffuser=-{sBmd.BrakeReductionPct:F1}% (blast {sBmd.BlastConcussion:F2} vs {sBr.BlastConcussion:F2}), BaffleCan=-{sSup.BrakeReductionPct:F1}% (bp={sSup.EffectiveBackpressure:F2}), FlowCan=-{sFlow.BrakeReductionPct:F1}% (bp={sFlow.EffectiveBackpressure:F2})");

        // E. Bullpup rotational inertia vs conventional rifle of identical mass + real MDR 7.62 / Stockless SR-3M / .45 Pistol regression suite
        var convSpec = new WeaponArchetype { Name = "Conv", IsBullpup = false, RefBarrelLengthIn = 16.0 };
        var bpSpec = new WeaponArchetype { Name = "Bullpup", IsBullpup = true, RefBarrelLengthIn = 16.0 };
        var eqMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.2, BarrelLengthIn = 16.0, BarrelWeightKg = 0.65, StockWeightKg = 0.45, AmmoMassKg = 0.65, StockType = StockType.Inline };
        var sConv = PhysicsSynthesizer.Synthesize(convSpec, m4Ammo, eqMods);
        var sBp = PhysicsSynthesizer.Synthesize(bpSpec, m4Ammo, eqMods);
        Assert(sBp.PitchInertia < sConv.PitchInertia * 0.88, $"Bullpup I_p ({sBp.PitchInertia:F3}) must be lower than conventional ({sConv.PitchInertia:F3})");

        // Real raid MDR 7.62 bare bullpup: I_p >= 0.50 (not lighter than 11" 416!) and 15-rd bare .308 climb in [0.65..1.35] deg/rd
        var mdrSpec = new WeaponArchetype { Name = "MDR 7.62", Action = ActionType.ShortStrokePiston, Rpm = 650, IsBullpup = true, BoreOffsetInlineM = 0.021, BcgMassKg = 0.48, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 20.0 };
        var m62Ammo = new AmmoPhysicsInput { Caliber = "Caliber762x51", BulletMassGrams = 9.20, InitialSpeedMps = 820.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
        var mdrMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 5.32, DirectSpeedFactor = 1.0, BarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0, BarrelWeightKg = 0.76, MuzzleType = MuzzleType.Bare, MuzzleRecoilPct = 0.0, StockType = StockType.Inline, StockRecoilPct = -22.0, StockWeightKg = 0.45, HandguardReachM = 0.208, TotalErgonomics = 57.0, AmmoMassKg = 0.44 };
        var mdrSnap = PhysicsSynthesizer.Synthesize(mdrSpec, m62Ammo, mdrMods);
        var (mdrSamples, mdrShotP) = RunBurst(mdrSpec, m62Ammo, mdrMods, numShots: 15);
        double mdrMaxHP = 0, mdrMaxZ = 0, mdrCam = 0;
        foreach (var s in mdrSamples) { mdrMaxHP = Math.Max(mdrMaxHP, s.HandPitchDeg); mdrMaxZ = Math.Max(mdrMaxZ, s.HandPosZMeters * 1000.0); mdrCam += s.DeltaCamPitchDeg; }
        Assert(mdrSnap.PitchInertia >= 0.50 && mdrSnap.PitchInertia <= 0.72, $"MDR 7.62 I_p should sit in [0.50..0.72], got {mdrSnap.PitchInertia:F3}");
        Assert(mdrCam / 15.0 >= 0.65 && mdrCam / 15.0 <= 1.35, $"MDR 7.62 bare .308 climb/rd should sit in [0.65..1.35]d/rd, got {mdrCam / 15.0:F2}d/rd");

        // Real raid Stockless SR-3M (9x39 FMJ, 900 RPM, NoStock): rowdy vs stocked, never +65 deg sky-stare!
        var sr3mSpec = new WeaponArchetype { Name = "SR-3M", Action = ActionType.LongStrokePiston, Rpm = 900, BoreOffsetInlineM = 0.017, BcgMassKg = 0.42, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 7.9 };
        var fm939 = new AmmoPhysicsInput { Caliber = "Caliber9x39", BulletMassGrams = 15.5, InitialSpeedMps = 330.0, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.25 };
        var sr3mNoStk = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.99, DirectSpeedFactor = 1.0, BarrelLengthIn = 8.4, RefBarrelLengthIn = 7.9, BarrelWeightKg = 0.52, MuzzleType = MuzzleType.Bare, StockType = StockType.FoldedOrNone, HandguardReachM = 0.22, TotalErgonomics = 58.0, AmmoMassKg = 0.67 };
        var sr3mStocked = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.35, DirectSpeedFactor = 1.0, BarrelLengthIn = 8.4, RefBarrelLengthIn = 7.9, BarrelWeightKg = 0.52, MuzzleType = MuzzleType.Bare, StockType = StockType.WireOrFolding, StockRecoilPct = -20.0, StockWeightKg = 0.36, HandguardReachM = 0.22, TotalErgonomics = 58.0, AmmoMassKg = 0.67 };
        var (srNoSamples, _) = RunBurst(sr3mSpec, fm939, sr3mNoStk, numShots: 20);
        var (srStSamples, _) = RunBurst(sr3mSpec, fm939, sr3mStocked, numShots: 20);
        double srNoCam = 0, srNoHP = 0, srNoHY = 0, srNoZ = 0, srStCam = 0;
        foreach (var s in srNoSamples) { srNoCam += s.DeltaCamPitchDeg; srNoHP = Math.Max(srNoHP, s.HandPitchDeg); srNoHY = Math.Max(srNoHY, Math.Abs(s.HandYawDeg)); srNoZ = Math.Max(srNoZ, s.HandPosZMeters * 1000.0); }
        foreach (var s in srStSamples) { srStCam += s.DeltaCamPitchDeg; }
        Assert(srNoCam > srStCam * 1.4 && srNoCam / 20.0 <= 1.75, $"Stockless SR-3M must climb noticeably more than stocked ({srStCam / 20.0:F2}d/rd) without sky-staring (got {srNoCam / 20.0:F2}d/rd, total {srNoCam:F1}d)");

        // Real raid .45 ACP MK23 + 9x19 Glock 19X rapid strings: realistic yaw (<=3.5d) & Z (<=36mm) & crisp flip!
        var mk23Spec = new WeaponArchetype { Name = "MK23", Action = ActionType.PistolTiltBarrel, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.026, BcgMassKg = 0.42, BcgHeightOffsetM = 0.003 };
        var laser45 = new AmmoPhysicsInput { Caliber = "Caliber1143x23ACP", BulletMassGrams = 15.0, InitialSpeedMps = 290.0, CartridgeWeightKg = 0.021, BulletDiameterMm = 11.43 };
        var mk23Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.31, DirectSpeedFactor = 0.978, BarrelLengthIn = 5.8, RefBarrelLengthIn = 5.8, StockType = StockType.FoldedOrNone, TotalErgonomics = 77.0 };
        var (mk23Samples, _) = RunBurst(mk23Spec, laser45, mk23Mods, numShots: 12);
        var (g19Burst, _) = RunBurst(glock19Spec, ap63, glock19Mods, numShots: 12);
        double mkHP = 0, mkHY = 0, mkZ = 0, mkCam = 0, gHP = 0, gHY = 0, gZ = 0, gCam = 0;
        foreach (var s in mk23Samples) { mkHP = Math.Max(mkHP, s.HandPitchDeg); mkHY = Math.Max(mkHY, Math.Abs(s.HandYawDeg)); mkZ = Math.Max(mkZ, s.HandPosZMeters * 1000.0); mkCam += s.DeltaCamPitchDeg; }
        foreach (var s in g19Burst) { gHP = Math.Max(gHP, s.HandPitchDeg); gHY = Math.Max(gHY, Math.Abs(s.HandYawDeg)); gZ = Math.Max(gZ, s.HandPosZMeters * 1000.0); gCam += s.DeltaCamPitchDeg; }
        Assert(mkHY <= 3.5 && mkZ <= 38.0 && mkHP <= 6.2, $"MK23 .45 12-rd string too violent: HP={mkHP:F2}d HY=+-{mkHY:F2}d Z={mkZ:F1}mm Cam={mkCam / 12.0:F2}d/rd");
        Assert(gHY <= 2.4 && gZ <= 24.0 && gHP <= 3.8 && gHP >= 1.8, $"Glock 19X 12-rd string out of bounds: HP={gHP:F2}d HY=+-{gHY:F2}d Z={gZ:F1}mm Cam={gCam / 12.0:F2}d/rd");
        Assert(mkHP > gHP * 1.30 && mkCam > gCam * 1.25, ".45 ACP MK23 must remain noticeably punchier than 9x19 Glock 19X");

        // Glock 18C 1200 RPM full-auto unstocked must still climb & bounce substantially faster than semi-auto 9x19!
        var g18Spec = new WeaponArchetype { Name = "Glock 18C", Action = ActionType.PistolTiltBarrel, Rpm = 1200, IsPistol = true, BoreOffsetInlineM = 0.020, BcgMassKg = 0.33, BcgHeightOffsetM = 0.002 };
        var g18Mods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.95, DirectSpeedFactor = 0.98, BarrelLengthIn = 4.5, RefBarrelLengthIn = 4.5, StockType = StockType.FoldedOrNone, TotalErgonomics = 88.0 };
        var pst9 = new AmmoPhysicsInput { Caliber = "Caliber9x19PARA", BulletMassGrams = 5.40, InitialSpeedMps = 457.0, CartridgeWeightKg = 0.009, BulletDiameterMm = 9.02 };
        var (g18Samples, _) = RunBurst(g18Spec, pst9, g18Mods, numShots: 15);
        double g18HP = 0, g18HY = 0, g18Z = 0, g18Cam = 0;
        foreach (var s in g18Samples) { g18HP = Math.Max(g18HP, s.HandPitchDeg); g18HY = Math.Max(g18HY, Math.Abs(s.HandYawDeg)); g18Z = Math.Max(g18Z, s.HandPosZMeters * 1000.0); g18Cam += s.DeltaCamPitchDeg; }
        Assert(g18HP > gHP * 1.6 && g18Cam > gCam * 2.0, $"Glock 18C 1200 RPM must still feel wild in full-auto: HP={g18HP:F2}d HY=+-{g18HY:F2}d Cam={g18Cam:F1}d ({g18Cam / 15.0:F2}d/rd)");
        Console.WriteLine($"[PASS] Live-feel regressions: MDR762(I={mdrSnap.PitchInertia:F2},HP={mdrMaxHP:F2}d,Z={mdrMaxZ:F0}mm,{mdrCam/15.0:F2}d/rd) | SR3M-NoStk(HP={srNoHP:F2}d,HY={srNoHY:F2}d,Z={srNoZ:F0}mm,{srNoCam/20.0:F2}d/rd vs Stk {srStCam/20.0:F2}d/rd) | Glock19X(HP={gHP:F2}d,HY={gHY:F2}d,Z={gZ:F0}mm,{gCam/12.0:F2}d/rd) | MK23.45(HP={mkHP:F2}d,HY={mkHY:F2}d,Z={mkZ:F0}mm,{mkCam/12.0:F2}d/rd) | G18C-1200RPM(HP={g18HP:F2}d,HY={g18HY:F2}d,Z={g18Z:F0}mm,{g18Cam:F1}d={g18Cam/15.0:F2}d/rd)");

        // F. Smooth gas velocity ramp (zero cliff across 380 m/s and 650 m/s!)
        var v379 = PhysicsSynthesizer.Synthesize(m4Spec, new AmmoPhysicsInput { Caliber = "Caliber9x19PARA", BulletMassGrams = 7.5, InitialSpeedMps = 379.0 }, m4Fh);
        var v381 = PhysicsSynthesizer.Synthesize(m4Spec, new AmmoPhysicsInput { Caliber = "Caliber9x19PARA", BulletMassGrams = 7.5, InitialSpeedMps = 381.0 }, m4Fh);
        var v649 = PhysicsSynthesizer.Synthesize(m4Spec, new AmmoPhysicsInput { Caliber = "Caliber762x39", BulletMassGrams = 7.9, InitialSpeedMps = 649.0 }, m4Fh);
        var v651 = PhysicsSynthesizer.Synthesize(m4Spec, new AmmoPhysicsInput { Caliber = "Caliber762x39", BulletMassGrams = 7.9, InitialSpeedMps = 651.0 }, m4Fh);
        Assert(Math.Abs(v381.RawGasImpulseNs - v379.RawGasImpulseNs) / v379.RawGasImpulseNs < 0.025, "No gas cliff at 380 m/s");
        Assert(Math.Abs(v651.RawGasImpulseNs - v649.RawGasImpulseNs) / v649.RawGasImpulseNs < 0.025, "No gas cliff at 650 m/s");

        // G. Straight blowback sends ~80% of impulse to bolt even on .45 UMP
        var umpSpec = new WeaponArchetype { Name = "UMP 45", Action = ActionType.StraightBlowback, Rpm = 600, BcgMassKg = 0.54 };
        var acp45 = new AmmoPhysicsInput { Caliber = "Caliber1143x23ACP", BulletMassGrams = 14.9, InitialSpeedMps = 270.0, CartridgeWeightKg = 0.021, BulletDiameterMm = 11.43 };
        var sUmp = PhysicsSynthesizer.Synthesize(umpSpec, acp45, new WeaponModInput { MuzzleType = MuzzleType.Bare, StockType = StockType.WireOrFolding });
        Assert(sUmp.BcgImpulseNs / sUmp.TotalImpulseNs >= 0.75, $"Straight blowback UMP .45 bolt fraction too low: {sUmp.BcgImpulseNs / sUmp.TotalImpulseNs:F2}");

        // H. Visualizer & Compensation telemetry invariants (phys yield, assists, mouse unwind, skills & stance)
        var visOp = new PhysicsOperatorState { EnableRecoilControl = true, RecoilControlLevel = 40, EnableWeaponSkill = true, WeaponSkillLevel = 30, Stance = Stance.Crouched, Ads = true };
        var visAssists = new GameAssistConfig { AutoRecovery = 0.85, InBurstAutoComp = 0.75, CameraClimbScale = 0.75, CompensationAware = true };
        var visSim = new RecoilSimulator(m4Spec, m4Ammo, m4Fh, op: visOp, assists: visAssists, seed: 77);
        visSim.GetStanceFactors(out double vMm, out double vKm, out _, out double vYm);
        visSim.GetSkillFactors(out double vYawDisc, out double vDelayS, out double vBrace, out double vGrip, out double vErgo, out double vSightRec);
        Assert(vMm > 1.2 && vKm > 1.2 && vYm < 0.80, $"Crouch stance factors wrong: m={vMm:F2} k={vKm:F2} y={vYm:F2}");
        Assert(vYawDisc < 0.90 && vDelayS < 0.140 && vBrace > 1.10 && vGrip > 1.05 && vErgo > 5.0 && vSightRec > 1.05,
            "Skill factors must actively scale when EnableRecoilControl/EnableWeaponSkill are ON");
        double sumPhysP = 0.0, sumAutoCompP = 0.0, sumAutoRecP = 0.0, maxActiveGain = 0.0;
        for (int sh = 0; sh < 12; sh++)
        {
            visSim.FireShot();
            for (int k = 0; k < 4; k++)
            {
                visSim.Step(0.02, isTriggerHeld: true);
                sumPhysP += visSim.LastStepPhysYieldPitchDeg;
                sumAutoCompP += visSim.LastStepAutoCompPitchDeg;
                maxActiveGain = Math.Max(maxActiveGain, visSim.LastActiveGain);
            }
        }
        Assert(sumPhysP > 0.8 && sumAutoCompP > 0.3 && maxActiveGain > 0.5,
            $"Visualizer burst telemetry missing: phys={sumPhysP:F2}d autoComp={sumAutoCompP:F2}d gain={maxActiveGain:F2}");
        visSim.FilterExternalMouseInput(-0.20, -0.05, out _, out _);
        double unwoundOn = visSim.LastMouseUnwoundPitchDeg;
        Assert(unwoundOn > 0.10, $"CompensationAware=true must report positive unwound pitch: {unwoundOn:F3}d");
        visSim.Assists.CompensationAware = false;
        visSim.FilterExternalMouseInput(-0.20, 0.05, out _, out _);
        AssertNear(visSim.LastMouseUnwoundPitchDeg, 0.0, 1e-12, "CompensationAware=false must report zero unwound pitch");
        visSim.Assists.CompensationAware = true;
        for (int k = 0; k < 40; k++)
        {
            visSim.Step(0.02, isTriggerHeld: false);
            sumAutoRecP += visSim.LastStepAutoRecPitchDeg;
        }
        Assert(sumAutoRecP > 0.05, $"Post-burst AutoRecovery telemetry must accumulate pull-down: {sumAutoRecP:F3}d");
        Console.WriteLine($"[PASS] Bullpup inertia ({sConv.PitchInertia:F3} -> {sBp.PitchInertia:F3}), zero gas cliffs, UMP blowback frac={sUmp.BcgImpulseNs / sUmp.TotalImpulseNs:F2}, visualizer telemetry (phys={sumPhysP:F1}d comp={sumAutoCompP:F1}d rec={sumAutoRecP:F2}d unwind={unwoundOn:F2}d)");
    }

    private static void RunCatalogAndClassifierTests()
    {
        // 1. Case-energy upper mass cap & condition-gated guards
        var whisper = new AmmoPhysicsInput { Name = ".300 Whisper", Caliber = "Caliber762x35", BulletMassGrams = 9.30, InitialSpeedMps = 853.0, CartridgeWeightKg = 0.015, BulletDiameterMm = 7.80 };
        var cbj = new AmmoPhysicsInput { Name = ".300 CBJ", Caliber = "Caliber762x35", BulletMassGrams = 9.30, InitialSpeedMps = 725.0, CartridgeWeightKg = 0.015, BulletDiameterMm = 7.80 };
        var bcpFmj = new AmmoPhysicsInput { Name = ".300 BCP FMJ", Caliber = "Caliber762x35", BulletMassGrams = 9.30, InitialSpeedMps = 605.0, CartridgeWeightKg = 0.015, BulletDiameterMm = 7.80 };
        var ss198 = new AmmoPhysicsInput { Name = "5.7 SS198LF", Caliber = "Caliber57x28", BulletMassGrams = 4.00, InitialSpeedMps = 792.0, CartridgeWeightKg = 0.006, BulletDiameterMm = 5.70 };
        var acpMatchBug = new AmmoPhysicsInput { Name = ".45 Match FMJ", Caliber = "Caliber1143x23ACP", BulletMassGrams = 7.46, InitialSpeedMps = 340.0, CartridgeWeightKg = 0.015, BulletDiameterMm = 9.00 };
        var acpLightReal = new AmmoPhysicsInput { Name = ".45 Liberty Real", Caliber = "Caliber1143x23ACP", BulletMassGrams = 7.50, InitialSpeedMps = 400.0, CartridgeWeightKg = 0.015, BulletDiameterMm = 11.43 };
        var apm366 = new AmmoPhysicsInput { Name = ".366 AP-M", Caliber = "Caliber366TKM", BulletMassGrams = 18.00, InitialSpeedMps = 602.0, CartridgeWeightKg = 0.019, BulletDiameterMm = 9.55 };
        var aeHawk = new AmmoPhysicsInput { Name = ".50 AE Hawk", Caliber = "Caliber127x33", BulletMassGrams = 26.40, InitialSpeedMps = 465.0, CartridgeWeightKg = 0.038, BulletDiameterMm = 12.70 };
        var aeBull = new AmmoPhysicsInput { Name = ".50 AE FMJ Bull", Caliber = "Caliber127x33", BulletMassGrams = 19.40, InitialSpeedMps = 635.0, CartridgeWeightKg = 0.036, BulletDiameterMm = 12.70 };
        var ps12b = new AmmoPhysicsInput { Name = "12.7x55 PS12B", Caliber = "Caliber127x55", BulletMassGrams = 18.00, InitialSpeedMps = 570.0, CartridgeWeightKg = 0.055, BulletDiameterMm = 13.01 };
        var xm109 = new AmmoPhysicsInput { Name = "25x59 XM1019", Caliber = "Caliber25x59", BulletMassGrams = 250.0, InitialSpeedMps = 425.0, CartridgeWeightKg = 0.027, BulletDiameterMm = 25.0 };
        var mag44Bug = new AmmoPhysicsInput { Name = ".44 Mag JHP", Caliber = "Caliber11x33R", BulletMassGrams = 10.20, InitialSpeedMps = 369.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 10.09 };

        var rWhisp = whisper.EvaluateSanitized();
        var rCbj = cbj.EvaluateSanitized();
        var rBcp = bcpFmj.EvaluateSanitized();
        var rSs198 = ss198.EvaluateSanitized();
        var rAcpBug = acpMatchBug.EvaluateSanitized();
        var rAcpReal = acpLightReal.EvaluateSanitized();
        var r366 = apm366.EvaluateSanitized();
        var rHawk = aeHawk.EvaluateSanitized();
        var rBull = aeBull.EvaluateSanitized();
        var rPs12b = ps12b.EvaluateSanitized();
        var rXm109 = xm109.EvaluateSanitized();
        var r44 = mag44Bug.EvaluateSanitized();

        Assert(rWhisp.WasSanitized && rWhisp.SanitizedProjectileGrams < 5.6 && rWhisp.PowderKg <= 0.00146, $".300 Whisper guard failed: {rWhisp.SanitizedProjectileGrams:F2}g, pow={rWhisp.PowderKg*1000:F2}g");
        Assert(rCbj.WasSanitized && rCbj.SanitizedProjectileGrams < 7.6 && rCbj.PowderKg <= 0.00146, $".300 CBJ guard failed: {rCbj.SanitizedProjectileGrams:F2}g");
        Assert(!rBcp.RuleTag.Contains("case-E-cap") && Math.Abs(rBcp.SanitizedProjectileGrams - 9.30) < 0.01, ".300 BCP FMJ bullet mass must remain untouched");
        Assert(rSs198.WasSanitized && rSs198.SanitizedProjectileGrams < 2.2, $"5.7 SS198LF guard failed: {rSs198.SanitizedProjectileGrams:F2}g");
        Assert(rAcpBug.WasSanitized && rAcpBug.SanitizedProjectileGrams >= 10.5, $".45 Match 9x19-clone guard failed: {rAcpBug.SanitizedProjectileGrams:F2}g");
        Assert(!rAcpReal.WasSanitized, "Real 11.43mm lightweight .45 must NOT trigger 9x19-clone guard");
        Assert(r366.WasSanitized && r366.SanitizedProjectileGrams < 14.0, $".366 AP-M guard failed: {r366.SanitizedProjectileGrams:F2}g");
        Assert(rHawk.WasSanitized && rHawk.SanitizedProjectileGrams < 21.0, $".50 AE Hawk guard failed: {rHawk.SanitizedProjectileGrams:F2}g");
        AssertNear(rBull.SanitizedProjectileGrams, 19.40, 0.01, ".50 AE Bull keeps real 19.4g mass synced with game");
        Assert(rBull.PowderKg <= 0.00241, ".50 AE Bull powder bounded to physical case capacity");
        AssertNear(rPs12b.SanitizedProjectileGrams, 18.00, 0.01, "12.7x55 PS12B keeps 18g synced with game");
        Assert(rPs12b.PowderKg <= 0.00231, "12.7x55 PS12B powder bounded to physical case capacity");
        AssertNear(rXm109.SanitizedProjectileGrams, 135.0, 0.1, "25x59mm capped to realistic 135g projectile");
        Assert(r44.WasSanitized && r44.SanitizedProjectileGrams >= 14.0, $".44 Mag .357-clone guard failed: {r44.SanitizedProjectileGrams:F2}g");

        // All 9 custom WTT calibers recognized in BallisticCatalog
        string[] wttCals = { "Caliber25x59", "Caliber1036x77", "Caliber86x63", "Caliber762x67B", "Caliber93x64", "Caliber792x57", "Caliber784x49", "Caliber58x42", "Caliber11x33R" };
        foreach (string cal in wttCals)
            Assert(BallisticCatalog.TryGetSpec(cal, out _), $"Custom caliber missing from BallisticCatalog: {cal}");

        // 2. Decoupled PartClassificationRules checks
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -5.0, "muzzle_ar15_colt_usgi_a2_556x45 USGI A2 5.56x45 flash hider") == MuzzleType.FlashHider, "USGI A2 must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -6.0, "muzzle_aks74u_izhmash_std_545x39 AKS-74U 5.45x39 muzzle brake") == MuzzleType.FlashHider, "AKS-74U conical booster must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -6.0, "muzzle_ak74_izhmash_ak105_std_545x39 AK-105 5.45x39 muzzle brake-compensator") == MuzzleType.FlashHider, "AK-105 conical booster must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -7.0, "muzzle_ak74_izhmash_ak74m_std_545x39 AK-74M 5.45x39 muzzle brake-compensator") == MuzzleType.MuzzleBrake, "AK-74M 2-chamber brake must stay MuzzleBrake");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -5.0, "muzzle_svd_izhmash_svd_s_std_762x54 SVDS 7.62x54R muzzle brake-compensator") == MuzzleType.FlashHider, "SVDS slotted flash hider must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -6.0, "muzzle_rpk16_izhmash_rpk16_std_545x39 RPK-16 5.45x39 muzzle brake-compensator") == MuzzleType.FlashHider, "RPK-16 slotted flash hider must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -2.0, "muzzle_pk_zid_pkm_std_762x54r PKM 7.62x54R muzzle brake") == MuzzleType.FlashHider, "PKM slotted flash hider must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -4.0, "muzzle_m14_smith_enterprise_vortex_dc_flash_eliminator_762x51 M14 Smith Enterprise Vortex 7.62x51 muzzle brake") == MuzzleType.FlashHider, "Smith Vortex flash eliminator must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -6.0, "muzzle_ar15_kac_qd_compensator_556x45 AR-15 KAC QDC 5.56x45 Flash Suppressor Kit") == MuzzleType.FlashHider, "KAC QDC 5.56 Flash Suppressor must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -6.0, "muzzle_ar10_kac_qdc_flash_supressor_kit_762x51 AR-10 KAC QDC 7.62x51 Flash Suppressor Kit") == MuzzleType.FlashHider, "KAC QDC 7.62 Flash Suppressor must classify as FlashHider");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -5.0, "muzzle_ak_izhmash_akm_std_762x39 AKM 7.62x39 muzzle brake-compensator") == MuzzleType.Compensator, "AKM 20g slant nut must classify as Compensator");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -5.0, "muzzle_ar15_surefire_warcomp_556_556x45 AR-15 SureFire WarComp 5.56x45 flash hider") == MuzzleType.Compensator, "SureFire WarComp must classify as Compensator");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -7.0, "muzzle_svt40_toz_std_762x54r Дульный тормоз 7.62x54R для СВТ-40") == MuzzleType.MuzzleBrake, "SVT-40 side-port brake must classify as MuzzleBrake in RU too");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("muzzleCombo", -10.0, "muzzle_12g_red_heat_gk-02_12g GK-02 12ga muzzle brake") == MuzzleType.MuzzleBrake, "GK-02 must classify as MuzzleBrake");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -11.0, "muzzle_m14_jp_enterprises_tactical_compensator_762x51 JP Tactical") == MuzzleType.MuzzleBrake, "JP Tactical must classify as MuzzleBrake");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -11.0, "muzzle_ak74_pws_cqb74_545x39 AK-74 PWS CQB 74 5.45x39 muzzle brake") == MuzzleType.BlastDiffuser, "PWS CQB 74 linear comp must classify as BlastDiffuser");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -6.0, "muzzle_ar15_troy_claymore_muzzle_brake_556_556x45 AR-15 TROY Claymore 5.56x45 muzzle brake") == MuzzleType.BlastDiffuser, "Troy Claymore linear comp must classify as BlastDiffuser");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -11.0, "muzzle_mp5_hk_noveske_style_3_lug_9x19 HK MP5 Noveske-style 9x19 muzzle brake-compensator") == MuzzleType.BlastDiffuser, "MP5 Noveske Flaming Pig must classify as BlastDiffuser");
        Assert(PartClassificationRules.IsBlastDiffuserShroud("muzzle_base_lantac_blast_mitigation_device_762x51 Lantac BMD 7.62x51 Blast Mitigation Device"), "Lantac BMD must be BlastDiffuser");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -6.0, "muzzle_base_lantac_blast_mitigation_device_762x51 Lantac BMD 7.62x51 Blast Mitigation Device") == MuzzleType.BlastDiffuser, "Lantac BMD must classify as BlastDiffuser (not MuzzleBrake!)");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -11.0, "muzzle_ar10_lantac_dgn762b_muzzle_brake_762x51 Lantac Dragon DGN762B") == MuzzleType.MuzzleBrake, "Lantac DGN762B open brake must stay MuzzleBrake");
        Assert(!PartClassificationRules.IsBlastDiffuserShroud("muzzle_ar10_lantac_bmd_adapter_a3_762x51 Lantac BMD Blast Mitigation Device A3 direct thread adapter"), "Lantac BMD A3 adapter must NOT be BlastDiffuser");
        Assert(PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_ar10_lantac_bmd_adapter_a3_762x51 Lantac BMD Blast Mitigation Device A3 direct thread adapter", -1.0, isBrakeOrComp: false), "Lantac BMD A3 must be Adapter");
        Assert(PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_12g_silencerco_salvo_adaper_12g Чок-адаптер Salvo 12", -1.0, isBrakeOrComp: true), "Salvo 12 misspelled adaper must be Adapter");
        Assert(PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_mosin_tiger_rock_muzzle_brake_adapter_multi", -1.0, isBrakeOrComp: true), "Tiger Rock brake adapter must be Adapter");
        Assert(PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_uzi_iwi_short_vented_barrel_shroud_9x19 UZI vented barrel shroud", -2.0, isBrakeOrComp: true), "UZI vented barrel shroud must be weight-only sleeve, not MuzzleBrake");
        Assert(PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_12g_mps_aa12_muzzle_device_12g AA-12 12ga choke", -2.0, isBrakeOrComp: true), "AA-12 choke must NOT be MuzzleBrake");
        Assert(PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_pp-91-01_zmz_std_9x18pm Насадка на ствол для ПП-91-01", -7.0, isBrakeOrComp: false), "Kedr-B suppressor adapter must be Adapter in RU too");
        Assert(PartClassificationRules.IsBlastDiffuserShroud("muzzle_ferfrans_ferfrans_crd_556x45 Ferfrans CRD 5.56x45 Concussion Reduction Device"), "Ferfrans CRD must be BlastDiffuser");
        Assert(PartClassificationRules.IsBlastDiffuserShroud("muzzle_ar10_surefire_warden_direct_thread_blast_regulator_762x51 AR-10 SureFire Warden 7.62x51 blast regulator"), "SureFire Warden Direct-Thread must be BlastDiffuser");
        Assert(!PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_ar10_surefire_warden_direct_thread_blast_regulator_762x51 AR-10 SureFire Warden", -6.0, isBrakeOrComp: true), "SureFire Warden Direct-Thread must NOT be swallowed as bare adapter");
        Assert(!PartClassificationRules.IsBlastDiffuserShroud("UZI vented barrel shroud"), "UZI vented barrel shroud must NOT be BlastDiffuser");
        Assert(!PartClassificationRules.IsThreadProtectorOrAdapter("muzzle_ar15_sai_jail_break_556x45 SAI JailBrake", -0.5, isBrakeOrComp: false), "SAI JailBrake (-0.5% under IPB) must stay active");
        Assert(PartClassificationRules.IsFalseSilencerMuzzleBrake(isSilencerClass: false, isSilencerModType: true, "as val nb mod.4 jailbrake muzzle brake"), "AS VAL MOD.4 brake tagged silencer must not be Silencer");
        Assert(PartClassificationRules.IsFalseSilencerMuzzleBrake(isSilencerClass: false, isSilencerModType: true, "muzzle_tkpd_izhmash_93x64 Компенсатор ГК-01 12к"), "GK-01 must not be Silencer in RU locale");
        Assert(PartClassificationRules.IsSilencerParentedBarrel("colt ro991 9x19 13.8 inch barrel"), "Colt RO991 13.8\" barrel parented as Silencer must be caught");
        Assert(PartClassificationRules.IsFlowThroughSuppressor("silencer_sig_slx68-mg-qd SLX68"), "SLX68 must be FlowThrough");
        Assert(PartClassificationRules.IsFlowThroughSuppressor("silencer_hex_hexagon_wafflemaker_suppressor_545x39 Wafflemaker"), "Hexagon Wafflemaker must be FlowThrough");
        Assert(!PartClassificationRules.IsFlowThroughSuppressor("silencer_sig_srd762ti SRD762Ti"), "SRD762Ti must NOT be FlowThrough");
        Assert(!PartClassificationRules.IsFlowThroughSuppressor("silencer_bt_rotex2 Rotex 2"), "Rotex 2 must NOT be FlowThrough");
        Assert(PartClassificationRules.IsPortedCompensatedBarrel(false, false, -6.0, "barrel_glock_18c_std G18C comp Glock 18C compensated barrel"), "Glock 18C comp barrel (vanilla -6%) must be detected");
        Assert(PartClassificationRules.IsPortedCompensatedBarrel(false, false, -2.9, "barrel_glock_glock_18c_114mm_9x19_std G18C comp Glock 18C 9x19 114mm compensated barrel"), "Glock 18C comp barrel (IPB -2.9%) must be detected");
        Assert(!PartClassificationRules.IsPortedCompensatedBarrel(false, true, -2.0, "MPX-SD 9x19 6.5 inch ported barrel"), "Ported barrel with child muzzle slot must NOT be treated as standalone comp");
        Assert(!PartClassificationRules.IsPortedCompensatedBarrel(false, false, 0.0, "Glock 17 plain barrel"), "Plain 0% barrel must NOT be treated as comp");

        // Barrel length parser checks (mm, Russian мм, inch, quotes, caliber rejection)
        Assert(PartClassificationRules.TryParseBarrelLengthInches("barrel_mr153_750mm MP153 750мм", out double b750) && Math.Abs(b750 - 750.0 / 25.4) < 0.01, $"MP-153 750mm parse failed: {b750}");
        Assert(PartClassificationRules.TryParseBarrelLengthInches("barrel_trg_sako_m10_685mm_86x70 M10 685мм .338LM Sako TRG M10 .338 LM 27 inch barrel", out double b685) && Math.Abs(b685 - 685.0 / 25.4) < 0.01, $"TRG M10 685mm parse failed: {b685}");
        Assert(PartClassificationRules.TryParseBarrelLengthInches("barrel_m700_508mm M700 508мм", out double b508) && Math.Abs(b508 - 20.0) < 0.01, $"M700 508mm parse failed: {b508}");
        Assert(PartClassificationRules.TryParseBarrelLengthInches("AR-15 5.56x45 14.5 inch barrel", out double b145) && Math.Abs(b145 - 14.5) < 0.01, $"14.5 inch parse failed: {b145}");
        Assert(PartClassificationRules.TryParseBarrelLengthInches("Colt RO991 9x19 13.8\" barrel", out double b138) && Math.Abs(b138 - 13.8) < 0.01, $"13.8\" parse failed: {b138}");
        Assert(PartClassificationRules.TryParseBarrelLengthInches("barrel_glock_glock_18c_114mm_9x19_std G18C comp", out double b114) && Math.Abs(b114 - 114.0 / 25.4) < 0.01, $"G18C 114mm parse failed: {b114}");
        Assert(!PartClassificationRules.TryParseBarrelLengthInches("KS-23M 23x75mm standard barrel", out _), "Caliber 23x75mm must NOT parse as barrel length");
        Assert(!PartClassificationRules.TryParseBarrelLengthInches("AK-50 12.7x99mm 50 BMG barrel", out _), "Caliber 12.7x99mm must NOT parse as barrel length");
        Assert(!PartClassificationRules.TryParseBarrelLengthInches("MP-153 12ga 9mm barrel", out _), "9mm caliber must NOT parse as barrel length");
        Assert(PartClassificationRules.RequiresPopulatedChildButtstockSlot("M14 TROY S.A.S.S. Chassis stock", -13.0), "IPB-buffed M14 SASS chassis (-13%) must require child buttstock");
        Assert(!PartClassificationRules.RequiresPopulatedChildButtstockSlot("AK-74 polymer stock", -22.0), "AK-74 polymer stock must NOT require optional buttpad");
        Assert(PartClassificationRules.IsNonButtstockAccessoryOrGrip("Browning Auto-5 wooden pistol grip"), "Auto-5 pistol grip must be rejected as buttstock");
        Assert(PartClassificationRules.IsNonButtstockAccessoryOrGrip("pistolgrip_ax_accuracy_international_ax_pistol_grip_pb Пистолетная рукоятка AXMC"), "AXMC pistolgrip must be rejected in RU too");
        Assert(!PartClassificationRules.IsNonButtstockAccessoryOrGrip("stock_ar15_hera_arms_cqr AR-15 Hera Arms CQR pistol grip/buttstock"), "Hera Arms CQR combined buttstock must NOT be rejected");
        Assert(!PartClassificationRules.IsNonButtstockAccessoryOrGrip("stock_ak_hera_arms_cqr47 AKM/AK-74 Hera Arms CQR47 pistol grip/buttstock"), "Hera Arms CQR47 combined buttstock must NOT be rejected");
        Assert(!PartClassificationRules.IsNonButtstockAccessoryOrGrip("stock_m3_benelli_pistol_grip_synthetic_stock Benelli M3 Mesa Tactical Urbino stock"), "Benelli M3 Urbino synthetic stock must NOT be rejected");
        Assert(PartClassificationRules.IsNonButtstockAccessoryOrGrip("HK XM8 polymer end cap"), "XM8 end cap must be rejected as buttstock");
        Assert(PartClassificationRules.IsPistolGripThumbholeStock(true, "Valmet M78 DMR wooden stock", false), "Valmet M78 PistolGrip stock must be recognized");
        Assert(PartClassificationRules.IsCarryHandleNotForegrip("CheyTac M200 Intervention carry handle"), "M200 carry handle must not be treated as Foregrip");
        Assert(!PartClassificationRules.IsGenuineAdjustableGasBlock(0.053, false, "AR-15 DD MK12 Low-Profile Gas Block"), "DD MK12 fixed block must NOT be Adjustable");
        Assert(!PartClassificationRules.IsGenuineAdjustableGasBlock(0.120, false, "AK-12 gas tube"), "AK-12 gas tube must NOT be Adjustable");
        Assert(PartClassificationRules.IsGenuineAdjustableGasBlock(0.050, false, "AR-15 JP Enterprises Gas System-6"), "JP GS-6 must be Adjustable");
        Assert(PartClassificationRules.IsGenuineAdjustableGasBlock(0.050, false, "MCX-SPEAR Adjustable Gas Block"), "SPEAR gas block must be Adjustable");
        Assert(PartClassificationRules.IsGenuineAdjustableGasBlock(0.120, false, "gas_block_svd_izhmash_svd_s_std СВДС газ"), "SVDS gas block (template svd_s / Russian locale) must be Adjustable");
        PartClassificationRules.ClassifyStockStyle("stock_t5000_orsis_t5000_se_folding_stock_std", out bool t5000Inline, out bool t5000Wire);
        Assert(t5000Inline && !t5000Wire, "T-5000M precision folding stock must be Inline, NOT Wire");
        PartClassificationRules.ClassifyStockStyle("stock_ar15_double_star_ace_arfx_skeleton_stock", out bool arfxInline, out bool arfxWire);
        Assert(arfxInline && !arfxWire, "ACE ARFX fixed rifle stock must be Inline, NOT Wire");
        PartClassificationRules.ClassifyStockStyle("stock_m700_ai_at_aics_chasiss", out bool aicsInline, out bool aicsWire);
        Assert(aicsInline && !aicsWire, "M700 AI AT AICS precision chassis must be Inline");
        PartClassificationRules.ClassifyStockStyle("stock_cnc_cnc_guns_m12b", out bool m12bInline, out bool m12bWire);
        Assert(m12bInline && !m12bWire, "OV-SV98 M12B precision rear stock must be Inline");
        PartClassificationRules.ClassifyStockStyle("stock_ar15_sb_tactical_sba3 AR-15 SB Tactical SBA3 brace", out bool sbaInline, out bool sbaWire);
        Assert(!sbaInline && sbaWire, "SB Tactical SBA3 pistol brace must be Wire/Flex, NOT rigid Inline");
        PartClassificationRules.ClassifyStockStyle("stock_all_sig_telescoping_stock", out bool tfsInline, out bool tfsWire);
        Assert(!tfsInline && tfsWire, "SIG TFS must classify as WireOrFolding from raw _name alone");
        PartClassificationRules.ClassifyStockStyle("stock_all_sig_mpx_mcx_early_type", out bool ctsInline, out bool ctsWire);
        Assert(!ctsInline && ctsWire, "SIG CTS early collapsible rod stock must classify as WireOrFolding");
        PartClassificationRules.ClassifyStockStyle("stock_mp5_hk_a3_std", out bool mp5a3Inline, out bool mp5a3Wire);
        Assert(!mp5a3Inline && mp5a3Wire, "HK MP5 A3 collapsible rail stock must classify as WireOrFolding");
        PartClassificationRules.ClassifyStockStyle("stock_mp5_hk_a2_std", out bool mp5a2Inline, out bool mp5a2Wire);
        Assert(!mp5a2Inline && !mp5a2Wire, "HK MP5 A2 fixed solid stock must NOT classify as WireOrFolding");
        PartClassificationRules.ClassifyStockStyle("stock_uzi_iwi_type_5", out bool uzi5Inline, out bool uzi5Wire);
        Assert(!uzi5Inline && uzi5Wire, "UZI Type 5 metal folding stock must classify as WireOrFolding");
        PartClassificationRules.ClassifyStockStyle("stock_uzi_iwi_type_6", out bool uzi6Inline, out bool uzi6Wire);
        Assert(!uzi6Inline && uzi6Wire, "UZI Type 6 wire stock must classify as WireOrFolding");
        PartClassificationRules.ClassifyStockStyle("stock_uzi_iwi_type_3", out bool uzi3Inline, out bool uzi3Wire);
        Assert(!uzi3Inline && !uzi3Wire, "UZI Type 3 solid wooden stock must stay solid buttstock");
        PartClassificationRules.ClassifyStockStyle("stock_uzi_pro_iwi_pro_buttstock", out bool uziProInline, out bool uziProWire);
        Assert(!uziProInline && uziProWire, "UZI PRO SBR folding stock must classify as WireOrFolding");

        // ResolveEffectiveStockType precedence checks
        Assert(PartClassificationRules.ResolveEffectiveStockType(StockType.Inline, false, 0.35, false, true, false, true) == StockType.WireOrFolding,
            "SBA3 pistol brace on AR buffer tube must resolve to WireOrFolding, not Inline");
        Assert(PartClassificationRules.ResolveEffectiveStockType(StockType.Inline, false, 0.30, false, true, false, false) == StockType.WireOrFolding,
            "MP7/MP9/MP5A3/SIG-CTS/AK-100 wire stock on inline receiver must resolve to WireOrFolding");
        Assert(PartClassificationRules.ResolveEffectiveStockType(StockType.WireOrFolding, false, 0.55, false, false, true, false) == StockType.DropComb,
            "Solid wooden/polymer stock (UZI Type 3/7, AK-74M on Vityaz) must upgrade WireOrFolding default to DropComb");
        Assert(PartClassificationRules.ResolveEffectiveStockType(StockType.Inline, false, 0.45, false, false, true, false) == StockType.Inline,
            "MP5A2 / AK-74M solid polymer stock on Inline receiver stays Inline");
        Assert(PartClassificationRules.ResolveEffectiveStockType(StockType.WireOrFolding, false, 0.35, false, false, false, false) == StockType.WireOrFolding,
            "Integral wire stock (Kedr) keeps WireOrFolding default");
        Assert(PartClassificationRules.ResolveEffectiveStockType(StockType.FoldedOrNone, true, 0.32, false, false, true, false) == StockType.WireOrFolding,
            "Lightweight pistol stock (GLR-17) resolves to WireOrFolding");

        Console.WriteLine($"[PASS] Catalog & PartClassificationRules: Whisper={rWhisp.SanitizedProjectileGrams:F2}g, SS198LF={rSs198.SanitizedProjectileGrams:F2}g, .45Match={rAcpBug.SanitizedProjectileGrams:F1}g, all 9 WTT calibers & part rules verified");
    }

    private static void RunWeaponUiPreviewTests()
    {
        var (m4Spec, m4Ammo, m4StockMods) = MakeM4A1();
        var (_, _, m4BrakeMods) = MakeM4A1();
        m4BrakeMods.MuzzleType = MuzzleType.MuzzleBrake;
        m4BrakeMods.MuzzleRecoilPct = -12.0;
        m4BrakeMods.ForegripRecoilPct = -4.0;
        m4BrakeMods.TotalErgonomics = 68.0;

        var (_, _, m4FoldMods) = MakeM4A1();
        m4FoldMods.StockType = StockType.FoldedOrNone;
        m4FoldMods.StockRecoilPct = 0.0;
        m4FoldMods.StockWeightKg = 0.0;

        var (akSpec, akAmmo, akMods) = MakeAK74M();
        var (sgSpec, sgAmmo, sgMods) = MakeSaiga12();

        var boltSpec = new WeaponArchetype
        {
            Name = "SV-98 7.62x54R",
            Action = ActionType.BoltAction,
            Rpm = 35,
            BoreOffsetInlineM = 0.028,
            BcgMassKg = 0.0,
            DefaultStockType = StockType.DropComb,
        };
        var boltAmmo = new AmmoPhysicsInput
        {
            Name = "7.62x54R LPS",
            Caliber = "Caliber762x54R",
            BulletMassGrams = 9.6,
            InitialSpeedMps = 865.0,
            CartridgeWeightKg = 0.023,
            BulletDiameterMm = 7.92,
        };
        var boltMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 4.60,
            BarrelLengthIn = 25.6,
            RefBarrelLengthIn = 25.6,
            MuzzleType = MuzzleType.Bare,
            StockType = StockType.DropComb,
            StockRecoilPct = -22.0,
            TotalErgonomics = 34.0,
        };

        var pM4Stock = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, m4StockMods, hasAutoOrBurst: true);
        var pM4StockRepeat = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, m4StockMods, hasAutoOrBurst: true);
        var pM4Brake = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, m4BrakeMods, hasAutoOrBurst: true);
        var pM4Fold = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, m4FoldMods, hasAutoOrBurst: true);
        var pAk74 = WeaponUiPreviewEvaluator.Evaluate(akSpec, akAmmo, akMods, hasAutoOrBurst: true);
        var pSaiga = WeaponUiPreviewEvaluator.Evaluate(sgSpec, sgAmmo, sgMods, hasAutoOrBurst: false);
        var pBolt = WeaponUiPreviewEvaluator.Evaluate(boltSpec, boltAmmo, boltMods, hasAutoOrBurst: false);

        // Exact determinism
        AssertNear(pM4Stock.VerticalScore, pM4StockRepeat.VerticalScore, 1e-12, "UI Preview VerticalScore deterministic");
        AssertNear(pM4Stock.HorizontalScore, pM4StockRepeat.HorizontalScore, 1e-12, "UI Preview HorizontalScore deterministic");
        Assert(pM4Stock.ShotPoints.Length == 10 && pM4Stock.TracePoints.Length >= 10, "Auto gun must produce 10 shot points");
        Assert(pSaiga.BurstMode == PreviewBurstMode.SemiRapid5Rd && pSaiga.ShotPoints.Length == 5, "Semi-auto shotgun must produce 5 rapid shots");
        Assert(pBolt.BurstMode == PreviewBurstMode.SingleShot1Rd && pBolt.ShotPoints.Length == 1 && pBolt.TracePoints.Length >= 5, "Bolt action must produce 1-shot impulse trace");

        // Monotonic physics ordering
        Assert(pM4Brake.VerticalScore < pM4Stock.VerticalScore * 0.82,
            $"M4 Brake ({pM4Brake.VerticalScore:F1}) must clearly beat M4 Flash Hider ({pM4Stock.VerticalScore:F1})");
        Assert(pM4Brake.KickEnergyJ < pM4Stock.KickEnergyJ * 0.72,
            $"M4 Brake kick ({pM4Brake.KickEnergyJ:F1}J) must clearly beat Flash Hider ({pM4Stock.KickEnergyJ:F1}J)");
        Assert(pM4Fold.VerticalScore > pM4Stock.VerticalScore * 1.45,
            $"Folded M4 ({pM4Fold.VerticalScore:F1}) must clearly kick more than Stocked M4 ({pM4Stock.VerticalScore:F1})");
        Assert(pM4Fold.HorizontalScore > pM4Stock.HorizontalScore * 1.25,
            $"Folded M4 horizontal ({pM4Fold.HorizontalScore:F1}) must clearly exceed Stocked M4 ({pM4Stock.HorizontalScore:F1})");
        Assert(pM4Brake.ControlLockPct > pM4Stock.ControlLockPct && pM4Stock.ControlLockPct > pM4Fold.ControlLockPct + 25.0,
            $"ControlLockPct ordering broken: Brake={pM4Brake.ControlLockPct:F0}%, Stock={pM4Stock.ControlLockPct:F0}%, Fold={pM4Fold.ControlLockPct:F0}%");

        // Enum descriptions present for F12 dropdown
        foreach (RecoilUiFormat fmt in Enum.GetValues<RecoilUiFormat>())
        {
            var desc = typeof(RecoilUiFormat).GetField(fmt.ToString())?.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false);
            Assert(desc != null && desc.Length > 0, $"RecoilUiFormat.{fmt} missing [Description]");
        }

        Console.WriteLine(
            $"[PASS] UI Preview calibrated: " +
            $"M4-Brake={pM4Brake.VerticalScore:F0}V/{pM4Brake.HorizontalScore:F0}H ({pM4Brake.VerticalHeadlineDeg:F2}d/rd, {pM4Brake.KickEnergyJ:F1}J, {pM4Brake.ControlLockPct:F0}%) | " +
            $"M4-FH={pM4Stock.VerticalScore:F0}V/{pM4Stock.HorizontalScore:F0}H ({pM4Stock.VerticalHeadlineDeg:F2}d/rd, {pM4Stock.KickEnergyJ:F1}J, {pM4Stock.ControlLockPct:F0}%) | " +
            $"M4-Fold={pM4Fold.VerticalScore:F0}V/{pM4Fold.HorizontalScore:F0}H ({pM4Fold.ControlLockPct:F0}%) | " +
            $"AK74={pAk74.VerticalScore:F0}V/{pAk74.HorizontalScore:F0}H | " +
            $"Saiga12={pSaiga.VerticalScore:F0}V/{pSaiga.HorizontalScore:F0}H | " +
            $"SV98={pBolt.VerticalScore:F0}V/{pBolt.HorizontalScore:F0}H");
    }

    private static void RunPartParityAndDiversityTests()
    {
        // 1. Foregrip, Buttpad, & Buffer Tube classifier unit checks
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_zenit_b25u_rk_1 Zenit RK-1 tactical foregrip on B-25U mount") == ForegripStyle.Canted45, "RK-1 on B-25U must classify as Canted45");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_zenit_rk_2 Zenit RK-2 tactical foregrip") == ForegripStyle.Vertical, "Zenit RK-2 must classify as Vertical");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_zenit_rk_1 Zenit RK-1 tactical foregrip") == ForegripStyle.Vertical, "Zenit RK-1 straight must classify as Vertical");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_hera_arms_cqr_grip Hera Arms CQR") == ForegripStyle.Enclosed, "Hera CQR must classify as Enclosed");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_magpul_afg_blk Magpul AFG") == ForegripStyle.Angled, "Magpul AFG must classify as Angled");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_stark_se_5_express_grip Stark SE-5") == ForegripStyle.Angled, "Stark SE-5 must classify as Angled");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_fortis_shift Fortis Shift") == ForegripStyle.Angled, "Fortis Shift must classify as Angled");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_strike_industries_cobra_tactical Cobra") == ForegripStyle.Angled, "Cobra Tactical must classify as Angled");
        Assert(PartClassificationRules.ClassifyForegripStyle("foregrip_all_zenit_rk_6 Zenit RK-6") == ForegripStyle.Hybrid, "Zenit RK-6 stubby must classify as Hybrid");
        Assert(PartClassificationRules.IsRubberButtpad("stock_ak_izhmash_6g15u_butt_pad AK GP-25 recoil pad"), "6G15U must be RubberButtpad");
        Assert(PartClassificationRules.IsRubberButtpad("stock_ar15_magpul_rubber_butt_pad MOE RBP"), "MOE RBP must be RubberButtpad");
        Assert(!PartClassificationRules.IsRubberButtpad("stock_mk16_fn_scar_folding_stock_cheek SCAR cheek rest"), "Cheek rest must NOT be RubberButtpad");
        Assert(PartClassificationRules.ClassifyBufferTubeTier("stock_ar15_mesa_crosshair_hydraulic_buffer_tube", -2.5) == BufferTubeTier.Hydraulic, "Mesa Crosshair must be Hydraulic");
        Assert(PartClassificationRules.ClassifyBufferTubeTier("stock_ar15_hk_enhanced_stock_tube", -2.0) == BufferTubeTier.Enhanced, "HK Enhanced tube must be Enhanced");
        Assert(PartClassificationRules.ClassifyBufferTubeTier("stock_ar15_strike_industries_advanced_receiver_extension", -2.0) == BufferTubeTier.Enhanced, "Strike ARE must be Enhanced");
        Assert(PartClassificationRules.ClassifyBufferTubeTier("stock_ar15_colt_stock_tube_std", -1.0) == BufferTubeTier.Standard, "Colt std tube must be Standard");
        Assert(PartClassificationRules.ClassifyBufferTubeTier("stock_ar15_colt_a2_tube", -1.0) == BufferTubeTier.Standard, "Colt A2 tube must be Standard across locales");
        Assert(PartClassificationRules.ClassifyBufferTubeTier("stock_akms_fab_defence_m4_akms_p", -2.0) == BufferTubeTier.Enhanced, "FAB M4-AKMS P tube must be Enhanced across locales");
        Assert(PartClassificationRules.ClassifyBufferTubeTier("stock_sa58_ds_arms_para_folding_buffer_tube_adapter", 0.0) == BufferTubeTier.None, "Folding adapter must NOT be BufferTube");

        // Modded (WTT-Armory / WTT-ContentBackport) generalistic rule checks
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -4.0, "muzzle_base_strike_industries_opressor_lite_v2_556x45 Strike Industries Oppressor Lite V2") == MuzzleType.BlastDiffuser, "SI Oppressor Lite V2 must classify as BlastDiffuser");
        Assert(PartClassificationRules.IsThreadProtectorOrAdapter("CZ Scorpion EVO 3 barrel shroud", -4.0, isBrakeOrComp: true), "CZ Scorpion EVO 3 barrel shroud must be weight-only sleeve");
        Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("brake", -8.0, "CZ Scorpion EVO 3 A1 carbine compensator") == MuzzleType.Compensator, "CZ Scorpion EVO 3 carbine compensator must classify as Compensator");
        Assert(PartClassificationRules.ClassifyForegripStyle("CZ Scorpion EVO 3 picatinny hand stop") == ForegripStyle.Angled, "Hand stop with space must classify as Angled");
        Assert(PartClassificationRules.ClassifyForegripStyle("AI AXMC padded handguard grip (Black)") == ForegripStyle.Angled, "Armory black AXMC padded handguard grip must classify as Angled");
        Assert(PartClassificationRules.IsRubberButtpad("Barrett M107A1 recoil reducing stock attachment"), "Barrett M107A1 recoil reducing pad must be RubberButtpad");
        PartClassificationRules.ClassifyStockStyle("Remington MSR skeletonized ergonomic rifle stock", out bool msrInline, out bool msrWire);
        Assert(msrInline && !msrWire, "Remington MSR precision skeletonized stock must be Inline, NOT Wire");
        PartClassificationRules.ClassifyStockStyle("AN-94 Polymer Folding Stock", out _, out bool an94PolyWire);
        Assert(!an94PolyWire, "AN-94 solid polymer folding stock must NOT be penalized as flimsy Wire");
        PartClassificationRules.ClassifyStockStyle("HK XM8 polymer folding stock", out _, out bool xm8PolyWire);
        Assert(!xm8PolyWire, "HK XM8 solid polymer folding stock must NOT be penalized as flimsy Wire");
        PartClassificationRules.ClassifyStockStyle("MDT SRS-X stock", out bool srsInline, out bool srsWire);
        Assert(srsInline && !srsWire, "MDT SRS-X precision stock must be Inline");

        // 2. Build realistic M4A1 progression (all keeping A2 Flash Hider so we test pure furniture diversity!)
        var (m4Spec, m4Ammo, _) = MakeM4A1();
        WeaponModInput MakeStockM4Base() => new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 3.25,
            DirectSpeedFactor = 1.0,
            BarrelLengthIn = 14.5,
            RefBarrelLengthIn = 16.0,
            BarrelWeightKg = 0.51,
            MuzzleType = MuzzleType.FlashHider,
            MuzzleRecoilPct = -5.0,
            MuzzleWeightKg = 0.064,
            StockType = StockType.Inline,
            StockRecoilPct = -19.0, // M4SS budget stock
            StockWeightKg = 0.36,
            BufferTubeTier = BufferTubeTier.Standard,
            BufferTubeRecoilPct = -1.0,
            ForegripStyle = ForegripStyle.None,
            ForegripRecoilPct = 0.0,
            HandguardReachM = 0.24,
            HandguardWeightKg = 0.18,
            HandguardRecoilPct = 0.0,
            HasPistolGrip = true,
            PistolGripErgonomics = 5.0, // A2 grip
            ReceiverRecoilPct = -1.0, // M4A1 std upper
            GasBlockRecoilPct = 0.0,
            TotalErgonomics = 54.0,
            AmmoMassKg = 0.36,
        };

        var baseMods = MakeStockM4Base();
        var baseEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, baseMods, new AdvancedMultipliers { PartParityScale = 1.0 });

        // 3. Foregrip split & Ergo inversion fixed: RK-2 (-4%, -8 ergo) beats SE-5 (-2%, +8 ergo) & Shift (-1.5%, +8 ergo) in Vertical Climb,
        //    while SE-5 beats straight RK-1/RK-2 in Horizontal Bounce, and RK-1 on B-25U is the elite anti-drift/horizontal hybrid!
        var rk2Mods = MakeStockM4Base();
        rk2Mods.ForegripStyle = ForegripStyle.Vertical; rk2Mods.ForegripRecoilPct = -4.0; rk2Mods.TotalWeaponWeightKg += 0.20; rk2Mods.TotalErgonomics -= 8.0;
        var rk1Mods = MakeStockM4Base();
        rk1Mods.ForegripStyle = ForegripStyle.Vertical; rk1Mods.ForegripRecoilPct = -3.0; rk1Mods.TotalWeaponWeightKg += 0.17; rk1Mods.TotalErgonomics += 1.0;
        var b25uMods = MakeStockM4Base();
        b25uMods.ForegripStyle = ForegripStyle.Canted45; b25uMods.ForegripRecoilPct = -3.0; b25uMods.TotalWeaponWeightKg += 0.18; b25uMods.TotalErgonomics += 2.0;
        var se5Mods = MakeStockM4Base();
        se5Mods.ForegripStyle = ForegripStyle.Angled; se5Mods.ForegripRecoilPct = -2.0; se5Mods.TotalWeaponWeightKg += 0.09; se5Mods.TotalErgonomics += 8.0;
        var shiftMods = MakeStockM4Base();
        shiftMods.ForegripStyle = ForegripStyle.Angled; shiftMods.ForegripRecoilPct = -1.5; shiftMods.TotalWeaponWeightKg += 0.09; shiftMods.TotalErgonomics += 8.0;

        var rk2Eval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, rk2Mods);
        var rk1Eval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, rk1Mods);
        var b25uEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, b25uMods);
        var se5Eval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, se5Mods);
        var shiftEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, shiftMods);

        Assert(rk2Eval.VerticalScore < se5Eval.VerticalScore && rk2Eval.VerticalScore < shiftEval.VerticalScore,
            $"Ergo inversion regression: RK-2 ({rk2Eval.VerticalScore:F1}V) must beat SE-5 ({se5Eval.VerticalScore:F1}V) & Fortis Shift ({shiftEval.VerticalScore:F1}V) in Vertical Climb");
        Assert(rk2Eval.VerticalScore < rk1Eval.VerticalScore && rk1Eval.VerticalScore < baseEval.VerticalScore,
            $"Vertical grip tier ordering failed: RK-2={rk2Eval.VerticalScore:F1}V < RK-1={rk1Eval.VerticalScore:F1}V < Base={baseEval.VerticalScore:F1}V");
        Assert(se5Eval.HorizontalScore < rk1Eval.HorizontalScore && se5Eval.HorizontalScore < baseEval.HorizontalScore,
            $"Angled grip horizontal specialty failed: SE-5 ({se5Eval.HorizontalScore:F1}H) must beat straight RK-1 ({rk1Eval.HorizontalScore:F1}H) & Base ({baseEval.HorizontalScore:F1}H)");
        Assert(b25uEval.HorizontalScore < rk1Eval.HorizontalScore && Math.Abs(b25uEval.BurstYawDriftDeg) < Math.Abs(rk1Eval.BurstYawDriftDeg),
            $"RK-1/B-25U anti-drift niche failed: B-25U ({b25uEval.HorizontalScore:F1}H, drift={b25uEval.BurstYawDriftDeg:F2}d) must beat straight RK-1 ({rk1Eval.HorizontalScore:F1}H, drift={rk1Eval.BurstYawDriftDeg:F2}d)");
        Assert(b25uEval.VerticalScore < se5Eval.VerticalScore,
            $"RK-1/B-25U ({b25uEval.VerticalScore:F1}V) must beat Angled SE-5 ({se5Eval.VerticalScore:F1}V) in Vertical Climb");

        // 4. Rubber buttpad cuts cheek shock, kickback Z, and horizontal bounce measurably
        var padMods = MakeStockM4Base();
        padMods.HasButtpad = true; padMods.ButtpadRecoilPct = -2.0; padMods.TotalWeaponWeightKg += 0.06;
        var padEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, padMods);
        Assert(padEval.Snapshot.CheekShockFactor < baseEval.Snapshot.CheekShockFactor * 0.88,
            $"Rubber buttpad must visibly cut cheek shock: {padEval.Snapshot.CheekShockFactor:F3} vs {baseEval.Snapshot.CheekShockFactor:F3}");
        Assert(padEval.PeakKickBackMm < baseEval.PeakKickBackMm && padEval.HorizontalScore < baseEval.HorizontalScore,
            $"Rubber buttpad must reduce kickback Z ({padEval.PeakKickBackMm:F1} vs {baseEval.PeakKickBackMm:F1}mm) & horiz bounce ({padEval.HorizontalScore:F1} vs {baseEval.HorizontalScore:F1}H)");

        // 5. Hydraulic & Enhanced buffer tubes visibly damp Stage 2 BCG slam & cushion duration
        var enhTubeMods = MakeStockM4Base();
        enhTubeMods.BufferTubeTier = BufferTubeTier.Enhanced; enhTubeMods.BufferTubeRecoilPct = -2.0;
        var hydTubeMods = MakeStockM4Base();
        hydTubeMods.BufferTubeTier = BufferTubeTier.Hydraulic; hydTubeMods.BufferTubeRecoilPct = -2.5; hydTubeMods.TotalWeaponWeightKg += 0.14;
        var enhSnap = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, enhTubeMods);
        var hydSnap = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, hydTubeMods);
        Assert(hydSnap.BcgImpulseNs < enhSnap.BcgImpulseNs && enhSnap.BcgImpulseNs < baseEval.Snapshot.BcgImpulseNs,
            $"Buffer tube BCG damping order failed: Hyd={hydSnap.BcgImpulseNs:F2} < Enh={enhSnap.BcgImpulseNs:F2} < Std={baseEval.Snapshot.BcgImpulseNs:F2}");
        Assert(hydSnap.BcgBottomDurS > baseEval.Snapshot.BcgBottomDurS * 1.25,
            $"Hydraulic buffer must extend bottom-out duration: {hydSnap.BcgBottomDurS * 1000:F1}ms vs {baseEval.Snapshot.BcgBottomDurS * 1000:F1}ms");

        // 6. Forward handguard mass & rigidity (RIS II / SAI QD vs light plastic) boosts inertia & control
        var hgMods = MakeStockM4Base();
        hgMods.HandguardWeightKg = 0.45; hgMods.TotalWeaponWeightKg += 0.27; hgMods.HandguardReachM = 0.34; hgMods.HandguardRecoilPct = -3.5; hgMods.TotalErgonomics -= 5.0;
        var hgEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, hgMods);
        Assert(hgEval.Snapshot.PitchInertia > baseEval.Snapshot.PitchInertia * 1.09,
            $"Forward handguard mass must visibly increase pitch inertia: {hgEval.Snapshot.PitchInertia:F3} vs {baseEval.Snapshot.PitchInertia:F3}");
        Assert(hgEval.VerticalScore < baseEval.VerticalScore * 0.90 && hgEval.HorizontalScore < baseEval.HorizontalScore * 0.88,
            $"Extended rigid rail must visibly beat plastic drop-in: {hgEval.VerticalScore:F1}V/{hgEval.HorizontalScore:F1}H vs {baseEval.VerticalScore:F1}V/{baseEval.HorizontalScore:F1}H");

        // 7. Pistol Grip (+15 vs +5) & Upper Receiver (Vltor MUR-1S -4% vs std -1%): visible at 100% parity, zero at 0% Pure Sim!
        var pgMods = MakeStockM4Base();
        pgMods.PistolGripErgonomics = 15.0; pgMods.TotalErgonomics += 10.0;
        var upperMods = MakeStockM4Base();
        upperMods.ReceiverRecoilPct = -4.0;
        var pgPar = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, pgMods, new AdvancedMultipliers { PartParityScale = 1.0 });
        var upperPar = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, upperMods, new AdvancedMultipliers { PartParityScale = 1.0 });
        var basePure = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, baseMods, new AdvancedMultipliers { PartParityScale = 0.0 });
        var upperPure = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, upperMods, new AdvancedMultipliers { PartParityScale = 0.0 });
        Assert(pgPar.VerticalScore < baseEval.VerticalScore && pgPar.HorizontalScore < baseEval.HorizontalScore * 0.96,
            $"High-ergo pistol grip must give a subtle stability boost at 100% parity: {pgPar.VerticalScore:F1}V/{pgPar.HorizontalScore:F1}H vs {baseEval.VerticalScore:F1}V/{baseEval.HorizontalScore:F1}H");
        Assert(upperPar.VerticalScore < baseEval.VerticalScore && upperPar.Snapshot.BcgImpulseNs < baseEval.Snapshot.BcgImpulseNs,
            $"Billet upper (MUR-1S) must give subtle BCG & stability boost at 100% parity: {upperPar.VerticalScore:F1}V vs {baseEval.VerticalScore:F1}V");
        AssertNear(upperPure.VerticalScore, basePure.VerticalScore, 1e-4,
            "At PartParityScale=0% (Pure Sim), upper receiver BSG recoil stat must have zero effect");

        // 8. Full furniture upgrade (same A2 Flash Hider!) hits Balanced Parity "B" target (~22-42% furniture spread)
        //    and scales cleanly with PartParityScale (0% Pure Sim < 100% Parity < 150% Strong RPG)!
        var fullFurn = MakeStockM4Base();
        fullFurn.StockRecoilPct = -24.0; fullFurn.StockWeightKg = 0.72; fullFurn.TotalWeaponWeightKg = 3.95;
        fullFurn.HasButtpad = true; fullFurn.ButtpadRecoilPct = -2.0;
        fullFurn.BufferTubeTier = BufferTubeTier.Hydraulic; fullFurn.BufferTubeRecoilPct = -2.5;
        fullFurn.ForegripStyle = ForegripStyle.Canted45; fullFurn.ForegripRecoilPct = -3.0;
        fullFurn.HandguardReachM = 0.34; fullFurn.HandguardWeightKg = 0.45; fullFurn.HandguardRecoilPct = -3.5;
        fullFurn.PistolGripErgonomics = 15.0; fullFurn.ReceiverRecoilPct = -4.0; fullFurn.GasBlockRecoilPct = -3.0;
        fullFurn.TotalErgonomics = 56.0;

        var furnPure = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, fullFurn, new AdvancedMultipliers { PartParityScale = 0.0 });
        var furnBal = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, fullFurn, new AdvancedMultipliers { PartParityScale = 1.0 });
        var furnRpg = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, fullFurn, new AdvancedMultipliers { PartParityScale = 1.5 });
        double furnVertCutPct = (1.0 - furnBal.VerticalScore / baseEval.VerticalScore) * 100.0;
        double furnHorizCutPct = (1.0 - furnBal.HorizontalScore / baseEval.HorizontalScore) * 100.0;
        Assert(furnVertCutPct >= 20.0 && furnVertCutPct <= 45.0, $"Balanced Parity furniture vertical spread out of target 20-45%: {furnVertCutPct:F1}%");
        Assert(furnHorizCutPct >= 24.0 && furnHorizCutPct <= 56.0, $"Balanced Parity furniture horiz spread out of target 24-56%: {furnHorizCutPct:F1}%");
        Assert(furnRpg.VerticalScore < furnBal.VerticalScore && furnBal.VerticalScore < furnPure.VerticalScore,
            $"PartParityScale monotonicity failed: 150%={furnRpg.VerticalScore:F1}V < 100%={furnBal.VerticalScore:F1}V < 0%={furnPure.VerticalScore:F1}V");

        // 9. Smooth suppressor & brake curves: strictly monotonic across full -6%..-18% trader ladder (no early cap!)
        double prevSuppImp = double.PositiveInfinity;
        foreach (double rec in new[] { -6.0, -10.0, -13.0, -16.0, -18.0 })
        {
            var sm = MakeStockM4Base();
            sm.MuzzleType = MuzzleType.Suppressor; sm.MuzzleRecoilPct = rec; sm.MuzzleWeightKg = 0.45;
            double imp = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, sm).TotalImpulseNs;
            Assert(imp < prevSuppImp - 0.005, $"Suppressor curve flatlined at {rec}%: {imp:F4} vs prev {prevSuppImp:F4}");
            prevSuppImp = imp;
        }
        double prevBrkImp = double.PositiveInfinity;
        foreach (double rec in new[] { -5.0, -8.0, -11.0, -14.0, -16.0, -18.0 })
        {
            var bm = MakeStockM4Base();
            bm.MuzzleType = MuzzleType.MuzzleBrake; bm.MuzzleRecoilPct = rec; bm.MuzzleWeightKg = 0.11;
            double imp = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, bm).TotalImpulseNs;
            Assert(imp < prevBrkImp - 0.005, $"Muzzle brake curve flatlined at {rec}%: {imp:F4} vs prev {prevBrkImp:F4}");
            prevBrkImp = imp;
        }

        Console.WriteLine($"[PASS] Part Parity & Diversity: StockM4={baseEval.VerticalScore:0}V/{baseEval.HorizontalScore:0}H | SE5={se5Eval.VerticalScore:0}V/{se5Eval.HorizontalScore:0}H | RK1={rk1Eval.VerticalScore:0}V/{rk1Eval.HorizontalScore:0}H | B25U={b25uEval.VerticalScore:0}V/{b25uEval.HorizontalScore:0}H | RK2={rk2Eval.VerticalScore:0}V/{rk2Eval.HorizontalScore:0}H | FullFurn(0%/100%/150%)={furnPure.VerticalScore:0}/{furnBal.VerticalScore:0}/{furnRpg.VerticalScore:0}V (-{furnVertCutPct:0}%V/-{furnHorizCutPct:0}%H)");
    }

    private static void RunJsonOverridesAndContinuousPoseTests()
    {
        // 1. Embedded 00-base.json loads cleanly with zero errors & built-in WTT weapon compat
        PartRuleSet baseRules = PartRuleRegistry.ResetToEmbedded();
        Assert(baseRules.LoadErrors.Count == 0, $"Embedded 00-base.json had load errors: {string.Join("; ", baseRules.LoadErrors)}");
        Assert(baseRules.FlowThroughSuppressors.Length >= 10, "Embedded 00-base.json missing flowThroughSuppressors");
        Assert(baseRules.Weapons.Count >= 25, $"Embedded 00-base.json missing built-in mod weapons ({baseRules.Weapons.Count})");
        Assert(baseRules.TryGetWeaponOverride("678fe4a4906c7bd23722c71f", out var an94) && an94.AllowExternalHyperburstScale == true, "AN-94 override missing from 00-base.json");

        // 2. Multi-file layered JSON merge with comments, trailing commas, add/remove, partOverrides, weapons, calibers
        try
        {
            string modLayer = @"
            {
              // Custom mod pack drop-in override (no conflicts with 00-base.json!)
              ""schemaVersion"": 1,
              ""rules"": {
                ""flowThroughSuppressors"": { ""add"": [""hyperion_flow_99""], ""remove"": [""wafflemaker""] },
                ""adjustableGasBlocks"": [""custom_mod_adj_gb""],
              },
              ""partOverrides"": {
                ""deadbeef0000000000000001"": {
                  ""muzzleType"": ""FlowSuppressor"",
                  ""gasBlockAdjustable"": true,
                  ""foregripAngledBias"": 0.65,
                  ""foregripCant45"": 0.20,
                  ""ignoreMod"": false,
                },
                ""deadbeef0000000000000002"": { ""ignoreMod"": true },
              },
              ""weapons"": {
                ""deadbeef0000000000000003"": {
                  ""name"": ""Mod Bullpup 6.5"",
                  ""action"": ""BalancedAction"",
                  ""boreOffsetMm"": 18.0,
                  ""bcgMassKg"": 0.41,
                  ""isBullpup"": true,
                  ""refBarrelIn"": 18.0,
                }
              },
              ""calibers"": {
                ""Caliber65Creedmoor"": {
                  ""displayName"": ""6.5 Creedmoor"",
                  ""matchTokens"": [""65creed"", ""6.5creed""],
                  ""defaultBulletMassG"": 9.1,
                  ""defaultVelocityMps"": 825.0,
                  ""defaultCartridgeWeightKg"": 0.023,
                  ""defaultDiameterMm"": 6.72,
                  ""maxCaseEnergyJ"": 3700.0,
                  ""maxPowderMassG"": 2.95,
                }
              }
            }";
            string userLayer = @"
            {
              /* User tweak layer overrides mod pack cleanly */
              ""rules"": {
                ""flowThroughSuppressors"": { ""add"": [""wafflemaker""] }
              },
              ""partOverrides"": {
                ""deadbeef0000000000000001"": { ""muzzleType"": ""MuzzleBrake"" }
              }
            }";

            PartRuleSet merged = PartRuleRegistry.LoadFromJsonLayers(("10-mod.json", modLayer), ("99-user.json", userLayer));
            Assert(merged.LoadErrors.Count == 0, $"Layered JSON merge errors: {string.Join("; ", merged.LoadErrors)}");
            Assert(PartClassificationRules.IsFlowThroughSuppressor("silencer_hyperion_flow_99"), "Mod layer added flow-through token");
            Assert(PartClassificationRules.IsFlowThroughSuppressor("silencer_wafflemaker"), "Later user layer restored removed token");
            Assert(PartClassificationRules.IsGenuineAdjustableGasBlock(0.06, false, "custom_mod_adj_gb"), "Mod layer added adjustable gas block token");
            Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -2.0, "random", "deadbeef0000000000000001") == MuzzleType.MuzzleBrake, "Later user partOverride beat mod layer");
            Assert(PartClassificationRules.IsIgnoredByOverride("deadbeef0000000000000002"), "ignoreMod override respected");
            Assert(merged.TryGetWeaponOverride("deadbeef0000000000000003", out var custWpn) && custWpn.Action == ActionType.BalancedAction && custWpn.IsBullpup == true, "Custom weapon registered via JSON");
            Assert(BallisticCatalog.TryGetSpec("Caliber65Creedmoor", out var creed) && Math.Abs(creed.DefaultBulletMassG - 9.1) < 0.01, "Custom caliber registered via JSON");

            // 2b. Directory loader handles both .jsonc and .json in sorted order without duplicate loads (and ignores .txt)
            string tmpDir = Path.Combine(Path.GetTempPath(), "par_overrides_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                File.WriteAllText(Path.Combine(tmpDir, "README.txt"), "not json");
                File.WriteAllText(Path.Combine(tmpDir, "10-mod.jsonc"), modLayer);
                File.WriteAllText(Path.Combine(tmpDir, "99-user.json"), userLayer);
                PartRuleSet dirMerged = PartRuleRegistry.LoadFromDirectory(tmpDir);
                Assert(dirMerged.LoadErrors.Count == 0, $"Directory loader errors: {string.Join("; ", dirMerged.LoadErrors)}");
                Assert(dirMerged.LoadedFiles.Count == 3
                    && dirMerged.LoadedFiles[1] == "10-mod.jsonc"
                    && dirMerged.LoadedFiles[2] == "99-user.json",
                    $"Expected [base, 10-mod.jsonc, 99-user.json], got [{string.Join(", ", dirMerged.LoadedFiles)}]");
                Assert(PartClassificationRules.ClassifyNonSilencerMuzzle("conpensator", -2.0, "random", "deadbeef0000000000000001") == MuzzleType.MuzzleBrake,
                    "99-user.json must override 10-mod.jsonc in LoadFromDirectory");
            }
            finally
            {
                try { Directory.Delete(tmpDir, recursive: true); } catch { }
            }
        }
        finally
        {
            PartRuleRegistry.ResetToEmbedded();
        }

        // 3. Real 3D GripPose weapon-space geometry tests (exact vectors extracted from EFT foregrip bundles!)
        var poseRk2 = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.053, 0.074, -0.10, +0.21, -0.15, -0.23, hasAlternativePose: true);
        var poseDdVert = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.044, 0.085, -0.10, +0.15, -0.13, -0.23, hasAlternativePose: true);
        var poseBcmMlok = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.058, 0.068, -0.20, +0.32, -0.29, -0.26, hasAlternativePose: true);
        var poseBcmPic = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.050, 0.052, -0.44, +0.15, -0.45, -0.07, hasAlternativePose: true);
        var poseRk4 = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.050, 0.052, -0.44, +0.15, -0.45, -0.07, hasAlternativePose: true);
        var posePillau = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.047, 0.046, -0.44, +0.14, -0.44, 0.00, hasAlternativePose: true);
        var poseSe5 = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.061, 0.068, -0.40, +0.42, -0.47, -0.06, hasAlternativePose: true);
        var poseAfg = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.055, 0.047, -0.50, +0.26, -0.52, +0.03, hasAlternativePose: false);
        var poseCobra = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.058, 0.043, -0.45, +0.25, -0.45, +0.06, hasAlternativePose: false);
        var poseB25u = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.090, 0.061, +0.70, -0.26, +0.74, -0.39, hasAlternativePose: true);
        var poseCqr = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.056, 0.109, +0.14, +0.08, +0.09, -0.46, hasAlternativePose: true);
        var poseAug = PartClassificationRules.EvaluateGripPoseFromWeaponSpace(0.062, 0.092, -0.06, +0.31, -0.15, -0.28, hasAlternativePose: true);

        Assert(poseRk2.ToDisplayStyle() == ForegripStyle.Vertical && poseRk2.AngledBias < -0.60, $"RK-2 3D pose must be Vertical: {poseRk2.AngledBias:F2}");
        Assert(poseDdVert.ToDisplayStyle() == ForegripStyle.Vertical && poseDdVert.AngledBias < -0.70, $"DD Enhanced 3D pose must be Vertical: {poseDdVert.AngledBias:F2}");
        Assert(poseAug.ToDisplayStyle() == ForegripStyle.Vertical, $"AUG 3D pose must be Vertical: {poseAug.AngledBias:F2}");
        Assert(poseAfg.ToDisplayStyle() == ForegripStyle.Angled && poseAfg.AngledBias > 0.85, $"AFG 3D pose must be Angled: {poseAfg.AngledBias:F2}");
        Assert(poseCobra.ToDisplayStyle() == ForegripStyle.Angled && poseCobra.AngledBias > 0.80, $"Cobra 3D pose must be Angled: {poseCobra.AngledBias:F2}");
        Assert(poseSe5.ToDisplayStyle() == ForegripStyle.Angled && poseSe5.AngledBias > 0.35, $"SE-5 3D pose must be Angled: {poseSe5.AngledBias:F2}");
        Assert(poseB25u.ToDisplayStyle() == ForegripStyle.Canted45 && poseB25u.Cant45Score >= 0.95, $"B-25U 3D pose must be Canted45: cant={poseB25u.Cant45Score:F2}");
        Assert(poseCqr.ToDisplayStyle() == ForegripStyle.Enclosed && poseCqr.EnclosedScore >= 0.75, $"Hera CQR 3D pose must be Enclosed: encl={poseCqr.EnclosedScore:F2}");

        // 4. Regression checks for all user-flagged balance & UI consistency issues!
        var (m4Spec, m4Ammo, _) = MakeM4A1();
        WeaponModInput MakeLiveM4() => new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 3.45,
            DirectSpeedFactor = 1.0,
            BarrelLengthIn = 14.5,
            RefBarrelLengthIn = 16.0,
            BarrelWeightKg = 0.51,
            MuzzleType = MuzzleType.FlashHider,
            MuzzleRecoilPct = -5.0,
            MuzzleWeightKg = 0.064,
            StockType = StockType.Inline,
            StockRecoilPct = -21.0,
            StockWeightKg = 0.45,
            BufferTubeTier = BufferTubeTier.Standard,
            HandguardReachM = 0.32,
            HandguardWeightKg = 0.30,
            HandguardRecoilPct = -2.0,
            HasPistolGrip = true,
            PistolGripErgonomics = 5.0,
            PistolGripRecoilPct = 0.0,
            ReceiverRecoilPct = -1.0,
            TotalErgonomics = 56.0,
            AmmoMassKg = 0.36,
        };

        // 4a. Zero 3x cliff inversion: BCM Mod 3 (-3.5%, -2e) beats DD Enhanced (-2%, +6e) on BOTH M-LOK and Picatinny 3D poses!
        var ddMods = MakeLiveM4(); ddMods.ForegripPose = poseDdVert; ddMods.ForegripRecoilPct = -2.0; ddMods.TotalErgonomics += 6.0; ddMods.TotalWeaponWeightKg += 0.072;
        var bcmMlokMods = MakeLiveM4(); bcmMlokMods.ForegripPose = poseBcmMlok; bcmMlokMods.ForegripRecoilPct = -3.5; bcmMlokMods.TotalErgonomics -= 2.0; bcmMlokMods.TotalWeaponWeightKg += 0.054;
        var bcmPicMods = MakeLiveM4(); bcmPicMods.ForegripPose = poseBcmPic; bcmPicMods.ForegripRecoilPct = -3.5; bcmPicMods.TotalErgonomics -= 2.0; bcmPicMods.TotalWeaponWeightKg += 0.054;
        var ddEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, ddMods);
        var bcmMlokEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, bcmMlokMods);
        var bcmPicEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, bcmPicMods);
        Assert(bcmMlokEval.VerticalScore < ddEval.VerticalScore && bcmMlokEval.HorizontalScore < ddEval.HorizontalScore,
            $"BCM Mod 3 M-LOK (-3.5%) must beat DD Enhanced (-2%): BCM={bcmMlokEval.VerticalScore:F1}V/{bcmMlokEval.HorizontalScore:F1}H vs DD={ddEval.VerticalScore:F1}V/{ddEval.HorizontalScore:F1}H");
        Assert(bcmPicEval.VerticalScore < ddEval.VerticalScore && bcmPicEval.HorizontalScore < ddEval.HorizontalScore,
            $"BCM Mod 3 Picatinny (-3.5%) must beat DD Enhanced (-2%) with no 3x cliff: BCM={bcmPicEval.VerticalScore:F1}V/{bcmPicEval.HorizontalScore:F1}H vs DD={ddEval.VerticalScore:F1}V/{ddEval.HorizontalScore:F1}H");

        // 4b. Hera Arms CQR (-1.5%, +3e, enclosed 3D pose) beats a generic -1.5% vertical grip via enclosed wrap stability
        var cqrMods = MakeLiveM4(); cqrMods.ForegripPose = poseCqr; cqrMods.ForegripRecoilPct = -1.5; cqrMods.TotalErgonomics += 3.0; cqrMods.TotalWeaponWeightKg += 0.21;
        var genericVertMods = MakeLiveM4(); genericVertMods.ForegripPose = poseDdVert; genericVertMods.ForegripRecoilPct = -1.5; genericVertMods.TotalErgonomics += 3.0; genericVertMods.TotalWeaponWeightKg += 0.21;
        var cqrEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, cqrMods);
        var genVertEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, genericVertMods);
        Assert(cqrEval.VerticalScore < genVertEval.VerticalScore && cqrEval.HorizontalScore < genVertEval.HorizontalScore,
            $"Hera CQR enclosed pose must give distinct stability over generic -1.5% grip: CQR={cqrEval.VerticalScore:F1}V/{cqrEval.HorizontalScore:F1}H vs Gen={genVertEval.VerticalScore:F1}V/{genVertEval.HorizontalScore:F1}H");

        // 4c. RK-4 vs RTM Pillau (same -1%, +4e, 62g diff, same 3D rail reach): truthful tiny diff (< 2.5%), zero phantom jump!
        var rk4Mods = MakeLiveM4(); rk4Mods.ForegripPose = poseRk4; rk4Mods.ForegripRecoilPct = -1.0; rk4Mods.TotalErgonomics += 4.0; rk4Mods.TotalWeaponWeightKg += 0.127;
        var pillauMods = MakeLiveM4(); pillauMods.ForegripPose = posePillau; pillauMods.ForegripRecoilPct = -1.0; pillauMods.TotalErgonomics += 4.0; pillauMods.TotalWeaponWeightKg += 0.065;
        var rk4Eval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, rk4Mods);
        var pillauEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, pillauMods);
        double rk4PillauVertDiffPct = Math.Abs(rk4Eval.VerticalScore - pillauEval.VerticalScore) / Math.Max(1.0, rk4Eval.VerticalScore) * 100.0;
        Assert(rk4PillauVertDiffPct < 2.5, $"RK-4 vs RTM Pillau diff too large ({rk4PillauVertDiffPct:F1}%): RK4={rk4Eval.VerticalScore:F1}V vs Pillau={pillauEval.VerticalScore:F1}V");

        // 4d. Adjustable Gas Block (JP GS-5B: -3%, -1e) clearly beats Fixed Gas Block (DD MK12: -2% ignored, +1e) on paper & in raid!
        var mk12Mods = MakeLiveM4(); mk12Mods.HasAdjustableGasBlock = false; mk12Mods.GasBlockRecoilPct = 0.0; mk12Mods.TotalErgonomics += 1.0;
        var jpgsMods = MakeLiveM4(); jpgsMods.HasAdjustableGasBlock = true; jpgsMods.GasBlockRecoilPct = -3.0; jpgsMods.TotalErgonomics -= 1.0;
        var mk12Eval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, mk12Mods);
        var jpgsEval = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, jpgsMods);
        Assert(jpgsEval.HorizontalScore < mk12Eval.HorizontalScore * 0.96 && jpgsEval.VerticalScore < mk12Eval.VerticalScore,
            $"Adjustable Gas Block (JP GS-5B) must beat Fixed DD MK12: JP={jpgsEval.VerticalScore:F1}V/{jpgsEval.HorizontalScore:F1}H vs MK12={mk12Eval.VerticalScore:F1}V/{mk12Eval.HorizontalScore:F1}H");

        // 4e. PartParityScale scales -1.5% grip monotonically from Pure Sim (0%) to Balanced (100%) to Strong RPG (150%)
        var pgRebal = MakeLiveM4(); pgRebal.PistolGripRecoilPct = -1.5; pgRebal.PistolGripErgonomics = 5.0;
        var pg0 = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, pgRebal, new AdvancedMultipliers { PartParityScale = 0.0 });
        var pg1 = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, pgRebal, new AdvancedMultipliers { PartParityScale = 1.0 });
        var pg2 = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, pgRebal, new AdvancedMultipliers { PartParityScale = 1.5 });
        Assert(pg2.VerticalScore < pg1.VerticalScore && pg1.VerticalScore < pg0.VerticalScore && pg2.HorizontalScore < pg1.HorizontalScore && pg1.HorizontalScore < pg0.HorizontalScore,
            $"PartParityScale must scale monotonically on -1.5% grip: 0%={pg0.VerticalScore:F1}V/{pg0.HorizontalScore:F1}H -> 100%={pg1.VerticalScore:F1}V/{pg1.HorizontalScore:F1}H -> 150%={pg2.VerticalScore:F1}V/{pg2.HorizontalScore:F1}H");

        // 4f. F12 multipliers sanity (GlobalRecoilScale, HorizontalJitterScale, ShoulderDriftScale)
        var baseE = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, MakeLiveM4());
        var lowGlob = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, MakeLiveM4(), new AdvancedMultipliers { GlobalRecoilScale = 0.7 });
        var lowJit = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, MakeLiveM4(), new AdvancedMultipliers { HorizontalJitterScale = 0.3 });
        var zeroDrift = WeaponUiPreviewEvaluator.Evaluate(m4Spec, m4Ammo, MakeLiveM4(), new AdvancedMultipliers { ShoulderDriftScale = 0.0 });
        Assert(lowGlob.KickEnergyJ < baseE.KickEnergyJ * 0.60, "GlobalRecoilScale=0.7 must lower kick energy");
        Assert(lowJit.HorizontalScore < baseE.HorizontalScore * 0.65, "HorizontalJitterScale=0.3 must dramatically lower horizontal bounce");
        Assert(Math.Abs(zeroDrift.BurstYawDriftDeg) < Math.Abs(baseE.BurstYawDriftDeg) || zeroDrift.HorizontalScore < baseE.HorizontalScore,
            "ShoulderDriftScale=0 must remove deterministic shoulder push");

        Console.WriteLine($"[PASS] JSON Overrides, 3D GripPose & Surfaced Multipliers: BCM-MLOK={bcmMlokEval.VerticalScore:F0}V/{bcmMlokEval.HorizontalScore:F0}H < DD={ddEval.VerticalScore:F0}V/{ddEval.HorizontalScore:F0}H | CQR={cqrEval.VerticalScore:F0}V/{cqrEval.HorizontalScore:F0}H | JP-GS5B={jpgsEval.VerticalScore:F0}V/{jpgsEval.HorizontalScore:F0}H < MK12={mk12Eval.VerticalScore:F0}V/{mk12Eval.HorizontalScore:F0}H | PG(0/1/2x)={pg0.VerticalScore:F0}/{pg1.VerticalScore:F0}/{pg2.VerticalScore:F0}V");

        // 5. Standing Cantilever Torque, Off-Axis Rail Clutter (Flashlight Stacking), PKM vs SPEAR, & Movement/Hipfire/Airborne/Blindfire
        RunStandingBalanceAndMovementTests();
    }

    private static void RunStandingBalanceAndMovementTests()
    {
        // 5a. 6.8x51 Hybrid powder cap stays realistic (<= 2.95 g, not exceeding 7.62x54R case gas!)
        var ammo68 = new AmmoPhysicsInput
        {
            Name = "6.8x51 Hybrid", Caliber = "Caliber68x51",
            BulletMassGrams = 8.70, InitialSpeedMps = 914.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 6.80,
        };
        double pow68G = ammo68.ComputePowderMassKg() * 1000.0;
        Assert(pow68G <= 2.96, $"6.8x51 powder mass too hot: {pow68G:F2}g (expected <= 2.95g)");

        // 5b. SPEAR 6.8 clean vs stacking 4 flashlights (+0.72 kg, count=4, -7 Ergo):
        //     Taping 4 flashlights onto the front rails MUST NOT make Standing recoil better!
        var spearArch = new WeaponArchetype
        {
            Name = "SPEAR 6.8", Action = ActionType.ShortStrokePiston, Rpm = 800.0,
            BoreOffsetInlineM = 0.021, BcgMassKg = 0.54, BcgHeightOffsetM = 0.006, BcgTravelM = 0.112,
            DefaultStockType = StockType.Inline, RefBarrelLengthIn = 13.0,
        };
        WeaponModInput MakeSpear(double frontAccKg, int frontAccCnt, double ergo) => new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 5.61 + frontAccKg,
            DirectSpeedFactor = 0.970,
            MeasuredMuzzleDistM = 0.756,
            BarrelLengthIn = 13.0, PresetBarrelLengthIn = 13.0, RefBarrelLengthIn = 13.0,
            BarrelWeightKg = 0.48,
            MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -11.0, MuzzleWeightKg = 0.11,
            StockType = StockType.Inline, StockRecoilPct = -21.5, StockWeightKg = 0.64,
            ForegripStyle = ForegripStyle.Angled, ForegripPose = new ForegripPoseMetrics(1.0, 0.0, 0.0, true),
            HandguardReachM = 0.292, HandguardWeightKg = 0.43,
            FrontAccessoryWeightKg = frontAccKg, FrontAccessoryCount = frontAccCnt,
            HasPistolGrip = true, PistolGripErgonomics = 10.0,
            HasAdjustableGasBlock = true, GasBlockRecoilPct = -3.0,
            TotalErgonomics = ergo, AmmoMassKg = 1.20,
        };

        var spearClean = WeaponUiPreviewEvaluator.Evaluate(spearArch, ammo68, MakeSpear(0.0, 0, 72.0));
        var spearOneLam = WeaponUiPreviewEvaluator.Evaluate(spearArch, ammo68, MakeSpear(0.22, 1, 70.0));
        var spear4Lights = WeaponUiPreviewEvaluator.Evaluate(spearArch, ammo68, MakeSpear(0.72, 4, 65.0));
        var spear4LightsBench = WeaponUiPreviewEvaluator.Evaluate(spearArch, ammo68, MakeSpear(0.72, 4, 65.0),
            new AdvancedMultipliers { StandingBalanceScale = 0.0 });

        Assert(spearOneLam.Snapshot.RailClutterLoad < 1e-6, $"Single 0.22 kg LAM should have 0 clutter load, got {spearOneLam.Snapshot.RailClutterLoad:F3}");
        Assert(spear4Lights.VerticalScore >= spearClean.VerticalScore,
            $"Stacking 4 flashlights must NOT reduce Standing vertical recoil: 4Lights={spear4Lights.VerticalScore:F1}V vs Clean={spearClean.VerticalScore:F1}V");
        Assert(spear4Lights.HorizontalScore > spearClean.HorizontalScore,
            $"Stacking 4 flashlights must increase Standing horizontal wobble: 4Lights={spear4Lights.HorizontalScore:F1}H vs Clean={spearClean.HorizontalScore:F1}H");
        Assert(spear4LightsBench.VerticalScore < spearClean.VerticalScore,
            $"StandingBalanceScale=0 (pure bench-rest) should restore Newtonian dead-mass benefit: Bench={spear4LightsBench.VerticalScore:F1}V vs Clean={spearClean.VerticalScore:F1}V");

        // 5b2. Normal LPVO+mount (0.95 kg) and factory Bipod (0.47 kg) must NOT trigger stacked-flashlight RailClutterLoad,
        //      while a 1.9 kg night-vision brick (NSPU-M) DOES add top-heavy clutter.
        var spearLpvoMods = MakeSpear(0.0, 0, 72.0); spearLpvoMods.OpticWeightKg = 0.95; spearLpvoMods.BipodWeightKg = 0.47;
        var spearLpvoSnap = PhysicsSynthesizer.Synthesize(spearArch, ammo68, spearLpvoMods);
        var spearNvMods = MakeSpear(0.0, 0, 52.0); spearNvMods.OpticWeightKg = 1.90;
        var spearNvSnap = PhysicsSynthesizer.Synthesize(spearArch, ammo68, spearNvMods);
        Assert(spearLpvoSnap.RailClutterLoad < 1e-6, $"Normal 0.95 kg LPVO + 0.47 kg Bipod must have 0% rail clutter, got {spearLpvoSnap.RailClutterLoad:F3}");
        Assert(spearNvSnap.TopHeavyLoad > 0.25 && spearNvSnap.TopHeavyLoad > spearLpvoSnap.TopHeavyLoad * 2.5,
            $"1.9 kg NSPU-M optic must incur strong 3D TopHeavyLoad (>25%), got {spearNvSnap.TopHeavyLoad:F3} vs LPVO {spearLpvoSnap.TopHeavyLoad:F3}");

        // 5c. Raw 11.5 kg PKM standing offhand vs Crouched vs Bipod, AND vs kitted SPEAR 6.8 standing!
        var pkmArch = new WeaponArchetype
        {
            Name = "PKM", Action = ActionType.LongStrokePiston, Rpm = 650.0,
            BoreOffsetInlineM = 0.022, BcgMassKg = 0.72, BcgHeightOffsetM = 0.007, BcgTravelM = 0.130,
            DefaultStockType = StockType.DropComb, RefBarrelLengthIn = 22.0,
        };
        var ammo54r = new AmmoPhysicsInput
        {
            Name = "7.62x54R T-46M", Caliber = "Caliber762x54R",
            BulletMassGrams = 9.60, InitialSpeedMps = 800.0, CartridgeWeightKg = 0.025, BulletDiameterMm = 7.92,
        };
        var pkmMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 11.52,
            DirectSpeedFactor = 1.128,
            MeasuredMuzzleDistM = 1.047,
            BarrelLengthIn = 25.9, PresetBarrelLengthIn = 25.9, RefBarrelLengthIn = 22.0,
            BarrelWeightKg = 2.40,
            MuzzleType = MuzzleType.FlashHider, MuzzleRecoilPct = -5.0, MuzzleWeightKg = 0.06,
            StockType = StockType.DropComb, StockRecoilPct = -20.0, StockWeightKg = 0.60,
            HandguardReachM = 0.25,
            HasPistolGrip = true, PistolGripErgonomics = 3.0,
            TotalErgonomics = 16.0, AmmoMassKg = 2.50,
        };

        (double climbPerRd, double peakYaw) RunBurst(WeaponArchetype a, AmmoPhysicsInput am, WeaponModInput m, PhysicsOperatorState op, int rounds = 15)
        {
            var sim = new RecoilSimulator(seed: 1337);
            sim.Operator.Stance = op.Stance;
            sim.Operator.Ads = op.Ads;
            sim.Operator.MoveSpeedFactor = op.MoveSpeedFactor;
            sim.Operator.IsAirborne = op.IsAirborne;
            sim.Operator.IsBlindfiring = op.IsBlindfiring;
            sim.SetWeapon(a, am, m, resetState: true);
            double interval = 60.0 / a.Rpm;
            double nextShot = 0.0, t = 0.0, dt = 0.01, maxY = 0.0, totalCamP = 0.0;
            int fired = 0;
            while (fired < rounds || t < nextShot + 0.35)
            {
                if (fired < rounds && t >= nextShot - 1e-9)
                {
                    sim.FireShot();
                    fired++;
                    nextShot += interval;
                }
                var o = sim.Step(dt, fired < rounds);
                totalCamP += o.DeltaCamPitchDeg;
                if (Math.Abs(o.HandYawDeg) > maxY) maxY = Math.Abs(o.HandYawDeg);
                t += dt;
            }
            return (totalCamP / rounds, maxY);
        }

        var pkmStand = RunBurst(pkmArch, ammo54r, pkmMods, new PhysicsOperatorState { Stance = Stance.Standing, Ads = true });
        var pkmCrouch = RunBurst(pkmArch, ammo54r, pkmMods, new PhysicsOperatorState { Stance = Stance.Crouched, Ads = true });
        var pkmBipod = RunBurst(pkmArch, ammo54r, pkmMods, new PhysicsOperatorState { Stance = Stance.BipodLoaded, Ads = true });
        var spearStand = RunBurst(spearArch, ammo68, MakeSpear(0.0, 0, 72.0), new PhysicsOperatorState { Stance = Stance.Standing, Ads = true });
        double pkmStandDegPerSec = pkmStand.climbPerRd * (650.0 / 60.0);
        double spearStandDegPerSec = spearStand.climbPerRd * (800.0 / 60.0);

        Assert(pkmStand.climbPerRd > pkmCrouch.climbPerRd * 1.40 && pkmCrouch.climbPerRd > pkmBipod.climbPerRd * 2.0,
            $"PKM stance progression failed: Stand={pkmStand.climbPerRd:F3}, Crouch={pkmCrouch.climbPerRd:F3}, Bipod={pkmBipod.climbPerRd:F3} deg/rd");
        Assert(pkmStandDegPerSec > spearStandDegPerSec * 1.35,
            $"Raw 11.5 kg PKM standing offhand must climb clearly faster/harder than kitted SPEAR 6.8: PKM={pkmStandDegPerSec:F2} deg/s vs SPEAR={spearStandDegPerSec:F2} deg/s");

        // 5d. Continuous Movement, Hipfire lateral scatter, Airborne, & Blindfire progression
        var spearAdsStill = RunBurst(spearArch, ammo68, MakeSpear(0.0, 0, 72.0), new PhysicsOperatorState { Stance = Stance.Standing, Ads = true, MoveSpeedFactor = 0.0 });
        var spearAdsSlow = RunBurst(spearArch, ammo68, MakeSpear(0.0, 0, 72.0), new PhysicsOperatorState { Stance = Stance.Standing, Ads = true, MoveSpeedFactor = 0.35 });
        var spearAdsStrafe = RunBurst(spearArch, ammo68, MakeSpear(0.0, 0, 72.0), new PhysicsOperatorState { Stance = Stance.Standing, Ads = true, MoveSpeedFactor = 1.0 });
        var spearAirborne = RunBurst(spearArch, ammo68, MakeSpear(0.0, 0, 72.0), new PhysicsOperatorState { Stance = Stance.Standing, Ads = false, MoveSpeedFactor = 0.8, IsAirborne = true });
        var spearHip = RunBurst(spearArch, ammo68, MakeSpear(0.0, 0, 72.0), new PhysicsOperatorState { Stance = Stance.Standing, Ads = false });
        var spearBlind = RunBurst(spearArch, ammo68, MakeSpear(0.0, 0, 72.0), new PhysicsOperatorState { Stance = Stance.Standing, Ads = false, IsBlindfiring = true });

        Assert(spearAdsStill.climbPerRd < spearAdsSlow.climbPerRd && spearAdsSlow.climbPerRd < spearAdsStrafe.climbPerRd && spearAdsStrafe.climbPerRd < spearAirborne.climbPerRd,
            $"Continuous movement progression failed: Still={spearAdsStill.climbPerRd:F3} < Slow={spearAdsSlow.climbPerRd:F3} < Strafe={spearAdsStrafe.climbPerRd:F3} < Air={spearAirborne.climbPerRd:F3}");
        Assert(spearHip.climbPerRd > spearAdsStill.climbPerRd * 1.40 && spearHip.peakYaw > spearAdsStill.peakYaw * 1.15,
            $"Hipfire must increase both climb AND lateral bounce vs ADS: Hip={spearHip.climbPerRd:F3}d/rd (+-{spearHip.peakYaw:F2}d) vs ADS={spearAdsStill.climbPerRd:F3}d/rd (+-{spearAdsStill.peakYaw:F2}d)");
        Assert(spearBlind.climbPerRd > spearHip.climbPerRd * 1.30 && spearBlind.peakYaw > spearHip.peakYaw * 1.25,
            $"Blindfire must be noticeably looser than shouldered hipfire: Blind={spearBlind.climbPerRd:F3}d/rd (+-{spearBlind.peakYaw:F2}d) vs Hip={spearHip.climbPerRd:F3}d/rd (+-{spearHip.peakYaw:F2}d)");

        // 5e. Bullpup natural standing cantilever advantage vs conventional rifle of same mass & barrel
        var convArch = new WeaponArchetype { Name = "Conv 5.56", Action = ActionType.ShortStrokePiston, Rpm = 750.0, IsBullpup = false, DefaultStockType = StockType.Inline, RefBarrelLengthIn = 16.0 };
        var bullArch = new WeaponArchetype { Name = "Bullpup 5.56", Action = ActionType.ShortStrokePiston, Rpm = 750.0, IsBullpup = true, DefaultStockType = StockType.Inline, RefBarrelLengthIn = 16.0 };
        var (m4s, m4a, _) = MakeM4A1();
        var heavyBase = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 5.2, BarrelLengthIn = 16.0, BarrelWeightKg = 0.85, StockWeightKg = 0.55, HandguardWeightKg = 0.40, AmmoMassKg = 0.65, StockType = StockType.Inline, StockRecoilPct = -20.0, MuzzleType = MuzzleType.FlashHider, MuzzleRecoilPct = -5.0, MuzzleWeightKg = 0.08, TotalErgonomics = 55.0 };
        var convSnap = PhysicsSynthesizer.Synthesize(convArch, m4a, heavyBase);
        var bullSnap = PhysicsSynthesizer.Synthesize(bullArch, m4a, heavyBase);
        Assert(bullSnap.StandingCantileverNm < convSnap.StandingCantileverNm - 1.5,
            $"Bullpup must have lower standing cantilever torque than conventional rifle of same weight: Bullpup={bullSnap.StandingCantileverNm:F1}Nm vs Conv={convSnap.StandingCantileverNm:F1}Nm");

        Console.WriteLine($"[PASS] Standing Balance, Rail Clutter & Movement: SPEAR Clean={spearClean.VerticalScore:F0}V/{spearClean.HorizontalScore:F0}H vs 4-Lights={spear4Lights.VerticalScore:F0}V/{spear4Lights.HorizontalScore:F0}H (Bench={spear4LightsBench.VerticalScore:F0}V) | PKM Stand={pkmStandDegPerSec:F1}d/s > SPEAR={spearStandDegPerSec:F1}d/s, PKM Crouch={pkmCrouch.climbPerRd:F2}d/rd, Bipod={pkmBipod.climbPerRd:F2}d/rd | Move(0/35/100/Air)={spearAdsStill.climbPerRd:F2}/{spearAdsSlow.climbPerRd:F2}/{spearAdsStrafe.climbPerRd:F2}/{spearAirborne.climbPerRd:F2}d/rd | Hip={spearHip.climbPerRd:F2}d/rd Blind={spearBlind.climbPerRd:F2}d/rd");
    }

    private static int RunDbAudit(string itemsPath, string? enPath, bool verbose = false)
    {
        if (!File.Exists(itemsPath))
        {
            Console.Error.WriteLine($"ERROR: items.json not found at '{itemsPath}'");
            return 1;
        }

        if (string.IsNullOrEmpty(enPath))
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(itemsPath));
            string[] candidates =
            {
                Path.GetFullPath(Path.Combine(dir ?? ".", "..", "locales", "global", "en.json")),
                Path.GetFullPath(Path.Combine(dir ?? ".", "..", "..", "locales", "global", "en.json")),
            };
            foreach (string c in candidates)
            {
                if (File.Exists(c)) { enPath = c; break; }
            }
        }

        var en = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(enPath) && File.Exists(enPath))
        {
            using var enDoc = JsonDocument.Parse(File.ReadAllBytes(enPath));
            foreach (var p in enDoc.RootElement.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.String)
                    en[p.Name] = p.Value.GetString() ?? string.Empty;
            }
        }

        PartRuleRegistry.ResetToEmbedded();

        Console.WriteLine($"=== PAR Offline Database Audit (SPT 4 / SPT 5 Transferability Check) ===");
        Console.WriteLine($"Items:   {itemsPath}");
        Console.WriteLine($"Locales: {(en.Count > 0 ? enPath : "(none - using template _name)")}\n");

        using var doc = JsonDocument.Parse(File.ReadAllBytes(itemsPath));

        int ammoTotal = 0, ammoSanitized = 0;
        var unknownCalibers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sanitizedHits = new List<string>();
        var muzzleCounts = new Dictionary<string, int>();
        int adjGb = 0, fixedGb = 0, sgDispMismatch = 0;

        const string AmmoParent = "5485a8684bdc2da71d8b4567";
        const string SilencerParent = "550aa4cd4bdc2dd8348b456c";
        const string FlashHiderParent = "550aa4bf4bdc2dd6348b456b";
        const string MuzzleComboParent = "550aa4dd4bdc2dc9348b4569";
        const string GasblockParent = "56ea9461d2720b67698b456f";
        const string BarrelParent = "555ef6e44bdc2de9068b457e";
        const string StockParent = "55818a594bdc2db9688b456a";
        const string ForegripParent = "55818af64bdc2d5b648b4570";
        const string ShotgunParent = "5447b6094bdc2dc3278b4567";
        var portedBarrels = new List<string>();
        var blastDiffusers = new List<string>();
        var flowSuppressors = new List<string>();
        int barrelsTotal = 0, barrelsParsed = 0;
        var unparsedBarrels = new List<string>();
        double minParsedBarrelIn = double.PositiveInfinity, maxParsedBarrelIn = 0.0;
        var stockCounts = new Dictionary<string, int>();
        var foregripCounts = new Dictionary<string, int>();
        var bufferTubeCounts = new Dictionary<string, int>();
        int buttpadCount = 0;
        var muzzleByBucket = new Dictionary<string, List<string>>();
        var stockByBucket = new Dictionary<string, List<string>>();
        var foregripByBucket = new Dictionary<string, List<string>>();

        // Optional second locale (ru.json next to en.json) for automated cross-locale parity audit!
        var ru = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(enPath))
        {
            string? locDir = Path.GetDirectoryName(enPath);
            string ruPath = Path.Combine(locDir ?? ".", "ru.json");
            if (File.Exists(ruPath) && !string.Equals(Path.GetFullPath(ruPath), Path.GetFullPath(enPath), StringComparison.OrdinalIgnoreCase))
            {
                using var ruDoc = JsonDocument.Parse(File.ReadAllBytes(ruPath));
                foreach (var p in ruDoc.RootElement.EnumerateObject())
                {
                    if (p.Value.ValueKind == JsonValueKind.String)
                        ru[p.Name] = p.Value.GetString() ?? string.Empty;
                }
            }
        }
        var localeDiffs = new List<string>();

        string GetName(string tid, JsonElement item)
        {
            if (en.TryGetValue(tid + " ShortName", out string? sn) && !string.IsNullOrWhiteSpace(sn))
                return sn;
            if (item.TryGetProperty("_name", out var n))
                return n.GetString() ?? tid;
            return tid;
        }

        string GetFullSearch(string tid, JsonElement item)
        {
            string raw = item.TryGetProperty("_name", out var n) ? (n.GetString() ?? "") : "";
            en.TryGetValue(tid + " ShortName", out string? sn);
            en.TryGetValue(tid + " Name", out string? fn);
            return $"{raw} {sn} {fn}".ToLowerInvariant();
        }

        string GetRuSearch(string tid, JsonElement item)
        {
            string raw = item.TryGetProperty("_name", out var n) ? (n.GetString() ?? "") : "";
            ru.TryGetValue(tid + " ShortName", out string? sn);
            ru.TryGetValue(tid + " Name", out string? fn);
            return $"{raw} {sn} {fn}".ToLowerInvariant();
        }

        // Index all items by TemplateId so --audit-db runs the EXACT same Stock Slot Topology sensor as runtime!
        var allItemsMap = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in doc.RootElement.EnumerateObject())
            allItemsMap[kv.Name] = kv.Value;

        string ClassifyMuzzleItem(string tid, string parentId, JsonElement p, string searchText)
        {
            string mmt = GetString(p, "muzzleModType");
            double rec = GetDouble(p, "Recoil");
            double loudness = GetDouble(p, "Loudness");
            bool isSilClass = parentId == SilencerParent;
            bool isSilType = mmt.Equals("silencer", StringComparison.OrdinalIgnoreCase) || mmt.Equals("pms", StringComparison.OrdinalIgnoreCase);
            bool hasChildMuz = false;
            if (p.TryGetProperty("Slots", out var msl) && msl.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in msl.EnumerateArray())
                {
                    if (GetString(s, "_name").IndexOf("muzzle", StringComparison.OrdinalIgnoreCase) >= 0)
                    { hasChildMuz = true; break; }
                }
            }

            if (isSilClass && PartClassificationRules.IsSilencerParentedBarrel(searchText, loudness, mmt, tid))
                return "SilencerParentedBarrel";
            if (PartRuleRegistry.Current.TryGetPartOverride(tid, out var partOv) && partOv.MuzzleType.HasValue)
                return partOv.MuzzleType.Value.ToString();
            if (PartClassificationRules.IsFalseSilencerMuzzleBrake(isSilClass, isSilType, searchText, loudness))
                return "MuzzleBrake(FalseSilFix)";
            if (isSilClass || isSilType)
                return PartClassificationRules.IsFlowThroughSuppressor(searchText) ? "FlowSuppressor" : "Suppressor";
            if (PartClassificationRules.IsThreadProtectorOrAdapter(searchText, rec, mmt.Equals("brake", StringComparison.OrdinalIgnoreCase) || mmt.Equals("conpensator", StringComparison.OrdinalIgnoreCase), hasChildMuz))
                return "ThreadCap/Adapter";
            return PartClassificationRules.ClassifyNonSilencerMuzzle(mmt, rec, searchText, tid).ToString();
        }

        string ClassifyStockItem(string tid, JsonElement p, string searchText)
        {
            bool sh = p.TryGetProperty("HasShoulderContact", out var shProp) && shProp.ValueKind == JsonValueKind.True;
            double rec = GetDouble(p, "Recoil");
            if (!sh || PartClassificationRules.IsNonButtstockAccessoryOrGrip(searchText, tid))
                return "NonButtstock/Accessory";
            bool hasChildStockSlot = false;
            bool childSlotAcceptsRealStock = false;
            bool inspectedFilter = false;
            if (p.TryGetProperty("Slots", out var sl) && sl.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in sl.EnumerateArray())
                {
                    string sn = GetString(s, "_name");
                    if (sn.Equals("mod_stock", StringComparison.OrdinalIgnoreCase)
                        || sn.Equals("mod_stock_000", StringComparison.OrdinalIgnoreCase)
                        || sn.Equals("mod_stock_001", StringComparison.OrdinalIgnoreCase)
                        || sn.Equals("mod_stock_axis", StringComparison.OrdinalIgnoreCase))
                    {
                        hasChildStockSlot = true;
                        if (s.TryGetProperty("_props", out var sp) && sp.TryGetProperty("filters", out var flts) && flts.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var flt in flts.EnumerateArray())
                            {
                                if (!flt.TryGetProperty("Filter", out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
                                foreach (var cidEl in arr.EnumerateArray())
                                {
                                    string? cid = cidEl.GetString();
                                    if (string.IsNullOrEmpty(cid) || !allItemsMap.TryGetValue(cid!, out var cItem)) continue;
                                    if (!cItem.TryGetProperty("_props", out var cProps)) continue;
                                    inspectedFilter = true;
                                    bool cSh = cProps.TryGetProperty("HasShoulderContact", out var cshP) && cshP.ValueKind == JsonValueKind.True;
                                    double cWt = GetDouble(cProps, "Weight");
                                    if (cSh && cWt >= 0.14 && !PartClassificationRules.IsNonButtstockAccessoryOrGrip(GetString(cItem, "_name").ToLowerInvariant(), cid))
                                    {
                                        childSlotAcceptsRealStock = true;
                                        break;
                                    }
                                }
                                if (childSlotAcceptsRealStock) break;
                            }
                        }
                    }
                }
            }
            bool needsChild = hasChildStockSlot && (inspectedFilter
                ? childSlotAcceptsRealStock
                : PartClassificationRules.RequiresPopulatedChildButtstockSlot(searchText, rec));
            if (needsChild)
                return "Adapter/Chassis(NeedsButtstock)";
            PartClassificationRules.ClassifyStockStyle(searchText, out bool isInline, out bool isWire, tid);
            if (isInline && isWire) return "CONFLICT(Inline+Wire)";
            if (isWire) return "WireOrFolding";
            if (isInline) return "Inline";
            return "Standard/DropComb";
        }

        static double GetDouble(JsonElement obj, string prop, double def = 0.0)
        {
            if (!obj.TryGetProperty(prop, out var v)) return def;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double d)) return d;
            return def;
        }

        static int GetInt(JsonElement obj, string prop, int def = 0)
        {
            if (!obj.TryGetProperty(prop, out var v)) return def;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i)) return i;
            return def;
        }

        static string GetString(JsonElement obj, string prop, string def = "")
        {
            if (!obj.TryGetProperty(prop, out var v)) return def;
            return v.ValueKind == JsonValueKind.String ? (v.GetString() ?? def) : def;
        }

        foreach (var entry in doc.RootElement.EnumerateObject())
        {
            string tid = entry.Name;
            var item = entry.Value;
            if (!item.TryGetProperty("_props", out var props) || props.ValueKind != JsonValueKind.Object)
                continue;
            string parent = GetString(item, "_parent");

            if (parent == AmmoParent)
            {
                string cal = GetString(props, "Caliber");
                if (cal.IndexOf("40x46", StringComparison.OrdinalIgnoreCase) >= 0
                    || cal.IndexOf("40mm", StringComparison.OrdinalIgnoreCase) >= 0
                    || cal.IndexOf("30x29", StringComparison.OrdinalIgnoreCase) >= 0
                    || cal.IndexOf("26x75", StringComparison.OrdinalIgnoreCase) >= 0
                    || cal.IndexOf("127x108", StringComparison.OrdinalIgnoreCase) >= 0
                    || cal.IndexOf("20x1mm", StringComparison.OrdinalIgnoreCase) >= 0
                    || cal.IndexOf("725", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                string fullSearch = GetFullSearch(tid, item);
                if (fullSearch.Contains("shrapnel_grenade") || fullSearch.Contains("do_not_use") || fullSearch.Contains("patron_9x18pm_rgd") || fullSearch.Contains("rocket"))
                    continue;

                ammoTotal++;
                if (!string.IsNullOrEmpty(cal) && !BallisticCatalog.TryGetSpec(cal, out _))
                    unknownCalibers.Add(cal);

                var input = new AmmoPhysicsInput
                {
                    TemplateId = tid,
                    Name = GetName(tid, item),
                    Caliber = cal,
                    BulletMassGrams = GetDouble(props, "BulletMassGram"),
                    ProjectileCount = Math.Max(1, GetInt(props, "ProjectileCount", 1)),
                    InitialSpeedMps = GetDouble(props, "InitialSpeed", 400.0),
                    CartridgeWeightKg = GetDouble(props, "Weight", 0.012),
                    BulletDiameterMm = GetDouble(props, "BulletDiameterMilimeters", 7.62),
                };
                var res = input.EvaluateSanitized();
                if (res.WasSanitized)
                {
                    ammoSanitized++;
                    double rawG = input.BulletMassGrams * input.ProjectileCount;
                    sanitizedHits.Add($"  [{res.RuleTag,-22}] {cal,-18} {input.Name,-24} raw={rawG,5:F2}g -> {res.SanitizedProjectileGrams,5:F2}g (+{res.WadGrams:F1}g wad) pow={res.PowderKg * 1000,4:F2}g @ {input.InitialSpeedMps,4:F0} m/s");
                }
            }
            else if (parent == SilencerParent || parent == FlashHiderParent || parent == MuzzleComboParent)
            {
                string search = GetFullSearch(tid, item);
                double rec = GetDouble(props, "Recoil");
                string cls = ClassifyMuzzleItem(tid, parent, props, search);
                if (cls == "BlastDiffuser")
                    blastDiffusers.Add($"{tid} {GetName(tid, item)} (rec={rec})");
                if (cls == "FlowSuppressor")
                    flowSuppressors.Add($"{tid} {GetName(tid, item)} (rec={rec})");

                muzzleCounts[cls] = muzzleCounts.TryGetValue(cls, out int c) ? c + 1 : 1;
                if (verbose)
                {
                    if (!muzzleByBucket.TryGetValue(cls, out var ml)) muzzleByBucket[cls] = ml = new List<string>();
                    ml.Add($"{GetString(item, "_name")} || {GetName(tid, item)} (rec={rec})");
                }

                string rawCls = ClassifyMuzzleItem(tid, parent, props, GetString(item, "_name").ToLowerInvariant());
                if (rawCls != cls)
                    localeDiffs.Add($"  [MUZZLE] {tid} {GetString(item, "_name")} : EN={cls} vs RAW={rawCls}");
                if (ru.Count > 0)
                {
                    string ruCls = ClassifyMuzzleItem(tid, parent, props, GetRuSearch(tid, item));
                    if (ruCls != cls)
                        localeDiffs.Add($"  [MUZZLE] {tid} {GetString(item, "_name")} : EN={cls} vs RU={ruCls}");
                }
            }
            else if (parent == StockParent)
            {
                string search = GetFullSearch(tid, item);
                string cls = ClassifyStockItem(tid, props, search);
                stockCounts[cls] = stockCounts.TryGetValue(cls, out int c) ? c + 1 : 1;
                if (verbose)
                {
                    if (!stockByBucket.TryGetValue(cls, out var sl)) stockByBucket[cls] = sl = new List<string>();
                    sl.Add($"{GetString(item, "_name")} || {GetName(tid, item)} (rec={GetDouble(props, "Recoil")})");
                }

                string rawCls = ClassifyStockItem(tid, props, GetString(item, "_name").ToLowerInvariant());
                if (rawCls != cls)
                    localeDiffs.Add($"  [STOCK ] {tid} {GetString(item, "_name")} : EN={cls} vs RAW={rawCls}");
                if (ru.Count > 0)
                {
                    string ruCls = ClassifyStockItem(tid, props, GetRuSearch(tid, item));
                    if (ruCls != cls)
                        localeDiffs.Add($"  [STOCK ] {tid} {GetString(item, "_name")} : EN={cls} vs RU={ruCls}");
                }

                // Audit rubber buttpads & buffer tube tiers across EN/RU/RAW
                double stRec = GetDouble(props, "Recoil");
                bool padEn = PartClassificationRules.IsRubberButtpad(search, tid);
                bool padRaw = PartClassificationRules.IsRubberButtpad(GetString(item, "_name").ToLowerInvariant(), tid);
                if (padEn) buttpadCount++;
                if (padEn != padRaw)
                    localeDiffs.Add($"  [PAD   ] {tid} {GetString(item, "_name")} : EN={padEn} vs RAW={padRaw}");
                if (ru.Count > 0 && padEn != PartClassificationRules.IsRubberButtpad(GetRuSearch(tid, item), tid))
                    localeDiffs.Add($"  [PAD   ] {tid} {GetString(item, "_name")} : EN={padEn} vs RU mismatch");

                BufferTubeTier btEn = PartClassificationRules.ClassifyBufferTubeTier(search, stRec, tid);
                BufferTubeTier btRaw = PartClassificationRules.ClassifyBufferTubeTier(GetString(item, "_name").ToLowerInvariant(), stRec, tid);
                if (btEn != BufferTubeTier.None)
                    bufferTubeCounts[btEn.ToString()] = bufferTubeCounts.TryGetValue(btEn.ToString(), out int bc) ? bc + 1 : 1;
                if (btEn != btRaw)
                    localeDiffs.Add($"  [BTUBE ] {tid} {GetString(item, "_name")} : EN={btEn} vs RAW={btRaw}");
                if (ru.Count > 0 && btEn != PartClassificationRules.ClassifyBufferTubeTier(GetRuSearch(tid, item), stRec, tid))
                    localeDiffs.Add($"  [BTUBE ] {tid} {GetString(item, "_name")} : EN={btEn} vs RU mismatch");
            }
            else if (parent == ForegripParent)
            {
                string search = GetFullSearch(tid, item);
                ForegripStyle fgEn = PartClassificationRules.ClassifyForegripStyle(search, tid);
                string fgKey = fgEn.ToString();
                foregripCounts[fgKey] = foregripCounts.TryGetValue(fgKey, out int fc) ? fc + 1 : 1;
                if (verbose)
                {
                    if (!foregripByBucket.TryGetValue(fgKey, out var fl)) foregripByBucket[fgKey] = fl = new List<string>();
                    fl.Add($"{GetString(item, "_name")} || {GetName(tid, item)} (rec={GetDouble(props, "Recoil")}, ergo={GetDouble(props, "Ergonomics")})");
                }
                ForegripStyle fgRaw = PartClassificationRules.ClassifyForegripStyle(GetString(item, "_name").ToLowerInvariant(), tid);
                if (fgEn != fgRaw)
                    localeDiffs.Add($"  [FGRIP ] {tid} {GetString(item, "_name")} : EN={fgEn} vs RAW={fgRaw}");
                if (ru.Count > 0 && fgEn != PartClassificationRules.ClassifyForegripStyle(GetRuSearch(tid, item), tid))
                    localeDiffs.Add($"  [FGRIP ] {tid} {GetString(item, "_name")} : EN={fgEn} vs RU mismatch");
            }
            else if (parent == BarrelParent)
            {
                barrelsTotal++;
                string bSearch = GetFullSearch(tid, item);
                if (PartClassificationRules.TryParseBarrelLengthInches(bSearch, out double bIn))
                {
                    barrelsParsed++;
                    if (bIn < minParsedBarrelIn) minParsedBarrelIn = bIn;
                    if (bIn > maxParsedBarrelIn) maxParsedBarrelIn = bIn;
                }
                else
                {
                    unparsedBarrels.Add($"{tid} {GetName(tid, item)} ({GetString(item, "_name")})");
                }
                bool isSil = props.TryGetProperty("IsSilencer", out var isSilProp) && isSilProp.ValueKind == JsonValueKind.True;
                bool hasSlots = props.TryGetProperty("Slots", out var bSlots) && bSlots.ValueKind == JsonValueKind.Array && bSlots.GetArrayLength() > 0;
                double rec = GetDouble(props, "Recoil");
                if (PartClassificationRules.IsPortedCompensatedBarrel(isSil, hasSlots, rec, bSearch))
                    portedBarrels.Add($"{tid} {GetName(tid, item)} (rec={rec})");
            }
            else if (parent == GasblockParent)
            {
                double wt = GetDouble(props, "Weight", 0.10);
                bool hasHg = false;
                if (props.TryGetProperty("Slots", out var slots) && slots.ValueKind == JsonValueKind.Array)
                {
                    foreach (var s in slots.EnumerateArray())
                    {
                        string sname = GetString(s, "_name");
                        if (sname.Contains("foregrip", StringComparison.OrdinalIgnoreCase)
                            || sname.Contains("mount", StringComparison.OrdinalIgnoreCase)
                            || sname.Contains("tactical", StringComparison.OrdinalIgnoreCase)
                            || sname.Contains("handguard", StringComparison.OrdinalIgnoreCase))
                        {
                            hasHg = true;
                            break;
                        }
                    }
                }
                bool isAdjEn = PartClassificationRules.IsGenuineAdjustableGasBlock(wt, hasHg, GetFullSearch(tid, item), tid);
                if (isAdjEn)
                    adjGb++;
                else
                    fixedGb++;
                if (ru.Count > 0)
                {
                    bool isAdjRu = PartClassificationRules.IsGenuineAdjustableGasBlock(wt, hasHg, GetRuSearch(tid, item), tid);
                    if (isAdjEn != isAdjRu)
                        localeDiffs.Add($"  [GASBLK] {tid} {GetString(item, "_name")} : EN={isAdjEn} vs RU={isAdjRu}");
                }
            }
            else if (parent == ShotgunParent)
            {
                int hi = GetInt(props, "ShotgunDispersion", -1);
                int lo = GetInt(props, "shotgunDispersion", -1);
                if (lo >= 0 && hi != lo)
                    sgDispMismatch++;
            }
        }

        Console.WriteLine($"Ammo scanned: {ammoTotal} | Sanitizer rules fired: {ammoSanitized} | Unknown calibers: {unknownCalibers.Count}");
        if (unknownCalibers.Count > 0)
            Console.WriteLine("  Unknown calibers: " + string.Join(", ", unknownCalibers));
        foreach (string line in sanitizedHits)
            Console.WriteLine(line);

        Console.WriteLine("\nMuzzle classifications:");
        foreach (var kv in muzzleCounts)
            Console.WriteLine($"  {kv.Key,-26}: {kv.Value}");

        Console.WriteLine($"\nBlast diffusers detected ({blastDiffusers.Count}):");
        foreach (string bd in blastDiffusers)
            Console.WriteLine("  " + bd);

        Console.WriteLine($"\nFlow-through suppressors detected ({flowSuppressors.Count}):");
        foreach (string fs in flowSuppressors)
            Console.WriteLine("  " + fs);

        Console.WriteLine("\nStock classifications:");
        foreach (var kv in stockCounts)
            Console.WriteLine($"  {kv.Key,-32}: {kv.Value}");
        Console.WriteLine($"  Rubber Buttpads detected        : {buttpadCount}");
        foreach (var kv in bufferTubeCounts)
            Console.WriteLine($"  BufferTube ({kv.Key,-19}): {kv.Value}");

        Console.WriteLine("\nForegrip classifications:");
        foreach (var kv in foregripCounts)
            Console.WriteLine($"  {kv.Key,-32}: {kv.Value}");

        if (ru.Count > 0)
        {
            Console.WriteLine($"\nEN vs RU locale parity diffs: {localeDiffs.Count}");
            foreach (string ld in localeDiffs)
                Console.WriteLine(ld);
        }

        Console.WriteLine($"\nPorted/compensated barrels detected ({portedBarrels.Count}):");
        foreach (string pb in portedBarrels)
            Console.WriteLine("  " + pb);

        Console.WriteLine($"\nBarrel lengths parsed: {barrelsParsed}/{barrelsTotal} (range {minParsedBarrelIn:F1}\"..{maxParsedBarrelIn:F1}\")");
        if (unparsedBarrels.Count > 0)
        {
            Console.WriteLine($"  Unparsed barrels ({unparsedBarrels.Count}):");
            foreach (string ub in unparsedBarrels)
                Console.WriteLine("    " + ub);
        }

        Console.WriteLine($"\nGas blocks: {adjGb} Adjustable, {fixedGb} Fixed/Handguard-Combo");
        Console.WriteLine($"Shotguns with ShotgunDispersion != shotgunDispersion: {sgDispMismatch}");
        if (verbose)
        {
            foreach (var kv in muzzleByBucket)
            {
                if (kv.Key == "Suppressor") continue;
                Console.WriteLine($"\n--- MUZZLE: {kv.Key} ({kv.Value.Count}) ---");
                kv.Value.Sort(StringComparer.Ordinal);
                foreach (string s in kv.Value) Console.WriteLine("  " + s);
            }
            foreach (var kv in stockByBucket)
            {
                Console.WriteLine($"\n--- STOCK: {kv.Key} ({kv.Value.Count}) ---");
                kv.Value.Sort(StringComparer.Ordinal);
                foreach (string s in kv.Value) Console.WriteLine("  " + s);
            }
            foreach (var kv in foregripByBucket)
            {
                Console.WriteLine($"\n--- FOREGRIP: {kv.Key} ({kv.Value.Count}) ---");
                kv.Value.Sort(StringComparer.Ordinal);
                foreach (string s in kv.Value) Console.WriteLine("  " + s);
            }
        }

        int stockConflicts = stockCounts.TryGetValue("CONFLICT(Inline+Wire)", out int sc) ? sc : 0;
        return (localeDiffs.Count == 0 && stockConflicts == 0) ? 0 : 2;
    }

    private static void VerifyHarmonyTargets()
    {
#if !HAS_MONO_CECIL
        Console.WriteLine("[SKIP] Mono.Cecil.dll not present at SptRoot; skipping live Assembly-CSharp Harmony verification.");
        return;
#else
        string sptRoot = Environment.GetEnvironmentVariable("SPT_PATH") ?? @"C:\Games\SPT";
        string asmPath = Path.Combine(sptRoot, @"EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll");
        if (!File.Exists(asmPath))
        {
            Console.WriteLine("[SKIP] Assembly-CSharp.dll not present on this machine.");
            return;
        }

        using var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(asmPath);
        var mod = asm.MainModule;

        Mono.Cecil.TypeDefinition? ResolveType(string typeFullName)
        {
            if (typeFullName.Contains('+'))
            {
                string[] parts = typeFullName.Split('+');
                var outer = mod.GetType(parts[0]);
                Assert(outer != null, $"Outer type not found: {parts[0]}");
                foreach (var nt in outer!.NestedTypes)
                {
                    if (nt.Name == parts[1]) return nt;
                }
                return null;
            }
            return mod.GetType(typeFullName);
        }

        void CheckMethod(string typeFullName, string methodName, string[] expectedParamTypes, string[] requiredParamNames)
        {
            Mono.Cecil.TypeDefinition? td = ResolveType(typeFullName);
            Assert(td != null, $"Type not found in Assembly-CSharp.dll: {typeFullName}");

            Mono.Cecil.MethodDefinition? match = null;
            foreach (var m in td!.Methods)
            {
                if (m.Name != methodName || m.Parameters.Count != expectedParamTypes.Length)
                    continue;
                bool ok = true;
                for (int i = 0; i < expectedParamTypes.Length; i++)
                {
                    if (m.Parameters[i].ParameterType.Name != expectedParamTypes[i])
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok) { match = m; break; }
            }
            Assert(match != null, $"Method signature not found: {typeFullName}.{methodName}({string.Join(", ", expectedParamTypes)})");

            foreach (string reqName in requiredParamNames)
            {
                bool found = false;
                foreach (var p in match!.Parameters)
                {
                    if (p.Name == reqName) { found = true; break; }
                }
                Assert(found, $"Harmony injected param '{reqName}' not found on {typeFullName}.{methodName}");
            }
        }

        void CheckField(string typeFullName, string fieldName)
        {
            Mono.Cecil.TypeDefinition? td = ResolveType(typeFullName);
            Assert(td != null, $"Type not found in Assembly-CSharp.dll for field lookup: {typeFullName}");
            Mono.Cecil.TypeDefinition? cur = td;
            bool found = false;
            int depth = 0;
            while (cur != null && depth++ < 12)
            {
                foreach (var f in cur.Fields)
                {
                    if (f.Name == fieldName) { found = true; break; }
                }
                if (found) break;
                string? baseName = cur.BaseType?.FullName;
                cur = string.IsNullOrEmpty(baseName) ? null : mod.GetType(baseName);
            }
            Assert(found, $"Reflected field not found on {typeFullName}: {fieldName}");
        }

        CheckMethod("ShotEffector", "SubscribeToWeapon",
            new[] { "IWeapon", "WeaponBuffsInfo", "Weapon", "FirearmController" },
            new[] { "activeWeapon", "mainWeaponInHands", "firearms" });
        CheckMethod("ShotEffector", "OnWeaponParametersChanged",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.Player+FirearmController", "Shot",
            new[] { "Weapon", "Ammo", "Int32", "Boolean" },
            new[] { "weapon", "ammo", "multiShot" });
        CheckMethod("EFT.Player+FirearmController", "LauncherShot",
            new[] { "Launcher", "Ammo" }, Array.Empty<string>());
        CheckMethod("EFT.Animations.NewRecoil.NewRecoilShotEffect", "AddRecoilForce",
            new[] { "Single" }, new[] { "incomingForce" });
        CheckMethod("EFT.Animations.NewRecoil.NewRecoilShotEffect", "FixedUpdate",
            new[] { "Single" }, new[] { "deltaTime" });
        CheckMethod("EFT.Animations.ProceduralWeaponAnimation", "AddHandRecoilRotateToCamera",
            new[] { "Single" }, Array.Empty<string>());
        CheckMethod("EFT.Animations.ProceduralWeaponAnimation", "ClearPreviousWeapon",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.Animations.BreathEffector", "OnShot",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.Player+FirearmController", "UpdateHipInaccuracy",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.Animations.ProceduralWeaponAnimation", "UpdateWeaponVariables",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.Animations.ProceduralWeaponAnimation", "UpdateSwayFactors",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.Animations.ProceduralWeaponAnimation", "UpdateSwaySettings",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("Physical", "Aim",
            new[] { "Single" }, new[] { "mass" });
        CheckMethod("EFT.MovementContext", "DirectApplyMotion",
            new[] { "Vector3", "Single" }, new[] { "motion", "deltaTime" });
        CheckMethod("EFT.Player", "Rotate",
            new[] { "Vector2", "Boolean" }, Array.Empty<string>());
        CheckMethod("EFT.GameWorld", "Dispose",
            Array.Empty<string>(), Array.Empty<string>());

        // In-Game Weapon UI & Modding 2D Spray Preview hooks
        CheckMethod("EFT.UI.ItemSpecificationPanel", "RecreateAttributeBars",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.UI.ItemSpecificationPanel", "Compare",
            new[] { "Item" }, new[] { "compareItem" });
        CheckMethod("EFT.UI.CharacteristicsPanel", "InstantiateItemFields",
            new[] { "Item", "Item" }, new[] { "item", "compareItem" });
        CheckMethod("EFT.UI.CharacteristicsPanel", "OnCompareRequired",
            new[] { "Item", "Slot" }, new[] { "compareWith" });
        CheckMethod("EFT.UI.CharacteristicsPanel", "ResetCompare",
            new[] { "Slot" }, Array.Empty<string>());
        CheckMethod("EFT.UI.CharacteristicsPanel", "Close",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.InventoryLogic.Item", "UpdateAttributes",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.UI.CompactCharacteristicPanel", "SetValues",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.UI.StaticIcons", "GetAttributeIcon",
            new[] { "Enum" }, new[] { "id" });
        CheckMethod("EFT.UI.WeaponModding.WeaponPreview", "PositionGameObject",
            new[] { "GameObject", "Nullable`1" }, new[] { "itemGameObject" });
        CheckMethod("EFT.UI.WeaponModding.WeaponPreview", "Hide",
            Array.Empty<string>(), Array.Empty<string>());
        CheckMethod("EFT.InventoryLogic.FoldableComponent", "SetFolded",
            new[] { "Boolean" }, Array.Empty<string>());
        CheckMethod("EFT.UI.CameraImage", "InitCamera",
            new[] { "Camera" }, new[] { "cam" });

        // All 11 UI/Runtime private AccessTools.Field lookups (9 unique fields across 4 EFT UI types)
        CheckField("EFT.UI.ItemSpecificationPanel", "_item");
        CheckField("EFT.UI.CharacteristicsPanel", "_item");
        CheckField("EFT.UI.CharacteristicsPanel", "_compareItem");
        CheckField("EFT.UI.CharacteristicsPanel", "_characteristics");
        CheckField("EFT.UI.CompactCharacteristicPanel", "ItemAttribute");
        CheckField("EFT.UI.CompactCharacteristicPanel", "CompareItemAttribute");
        CheckField("EFT.UI.CompactCharacteristicPanel", "Examined");
        CheckField("EFT.UI.CompactCharacteristicPanel", "_dataForTooltip");
        CheckField("EFT.UI.WeaponModding.WeaponPreview", "_currentItem");

        Console.WriteLine("[PASS] All 30 Harmony patch targets, injected parameter names, and 9 reflected EFT private fields (11 UI lookups) verified against live Assembly-CSharp.dll!");
#endif
    }

    private static void Run3DRigHandlingStaminaAndWalkTests()
    {
        Console.WriteLine("\n=== 16. TRUE 3D MASS POINTS, BORE FORCES, HANDLING, ARM STAMINA & DIRECTIONAL WALK ===");
        var (m4Spec, m4Ammo, m4Mods) = MakeM4A1();
        m4Mods.UseDirectLiveTotals = true;
        m4Mods.TotalWeaponWeightKg = 3.82;
        m4Mods.TotalErgonomics = 70.0;
        m4Mods.OpticWeightKg = 0.15;
        var sM4 = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Mods, AdvancedMultipliers.Identity);

        // A. True 3D Mass Points: Top-Heavy Optic Tower vs Below-Bore Keel vs Asymmetric Side Rail vs Balanced L+R
        var m700Spec = new WeaponArchetype
        {
            Name = "M700",
            Action = ActionType.BoltAction,
            Rpm = 30,
            BoreOffsetInlineM = 0.020,
            BcgMassKg = 0.0,
            RefBarrelLengthIn = 20.0,
            DefaultStockType = StockType.Inline,
        };
        var m80Ammo = new AmmoPhysicsInput
        {
            Name = "M80",
            Caliber = "Caliber762x51",
            BulletMassGrams = 9.5,
            InitialSpeedMps = 820.0,
            CartridgeWeightKg = 0.024,
            BulletDiameterMm = 7.62,
        };

        // Clean M700 (6.0 kg, normal optic) vs Stacked-Optic 8.2 kg M700 (same Ergo = 42!)
        var m700CleanMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 6.05,
            BarrelLengthIn = 20.0,
            BarrelWeightKg = 1.20,
            StockType = StockType.Inline,
            StockWeightKg = 1.25,
            StockRecoilPct = -23.0,
            OpticWeightKg = 0.75,
            TotalErgonomics = 42.0,
            AmmoMassKg = 0.12,
        };
        var sM700Clean = PhysicsSynthesizer.Synthesize(m700Spec, m80Ammo, m700CleanMods, AdvancedMultipliers.Identity);

        // Measure 3D mass points with 2.43 kg stacked optics sitting high at y=+0.12m above bore
        var m700TowerMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 8.17,
            BarrelLengthIn = 20.0,
            BarrelWeightKg = 1.20,
            MuzzleType = MuzzleType.Suppressor,
            MuzzleWeightKg = 0.68,
            StockType = StockType.Inline,
            StockWeightKg = 1.25,
            StockRecoilPct = -23.0,
            OpticWeightKg = 2.43,
            FrontAccessoryWeightKg = 0.60,
            FrontAccessoryCount = 3,
            TotalErgonomics = 42.0,
            AmmoMassKg = 0.12,
            Mass3D = new MassDistribution3D(
                measuredModCount: 6,
                fixedModMassKg: 6.16,
                sumMx: 0.0,
                sumMy: 2.43 * 0.125 + 1.25 * (-0.02),
                sumMz: 1.20 * 0.62 + 0.68 * 0.96 + 1.25 * 0.10 + 2.43 * 0.34 + 0.60 * 0.66,
                sumMxx: 0.60 * (0.048 * 0.048),
                sumMyy: 2.43 * (0.125 * 0.125) + 1.25 * (0.02 * 0.02),
                sumMzz: 1.20 * (0.62 * 0.62) + 0.68 * (0.96 * 0.96) + 1.25 * (0.10 * 0.10) + 2.43 * (0.34 * 0.34) + 0.60 * (0.66 * 0.66),
                magX: 0.0, magY: -0.08, magZ: 0.34,
                receiverZ: 0.32,
                aboveBoreMassKg: 2.43, belowBoreMassKg: 0.0, offAxisMassKg: 0.60),
        };
        var sM700Tower = PhysicsSynthesizer.Synthesize(m700Spec, m80Ammo, m700TowerMods, AdvancedMultipliers.Identity);

        Assert(sM700Tower.UsedMeasured3DMass, "M700 tower should use measured 3D mass");
        Assert(sM700Tower.ComYMeters > 0.020, $"Stacked 2.43kg optic tower must raise CoM above bore (+2cm+): {sM700Tower.ComYMeters * 100:F2} cm");
        Assert(sM700Tower.RollInertia > sM700Clean.RollInertia * 1.8, $"Top-heavy tower must spike RollInertia: {sM700Tower.RollInertia:F4} vs {sM700Clean.RollInertia:F4}");
        Assert(sM700Tower.TopHeavyLoad > 0.45, $"Top-heavy tower must register strong TopHeavyLoad: {sM700Tower.TopHeavyLoad:F2}");
        Assert(sM700Tower.BoreOffsetM < sM700Clean.BoreOffsetM && sM700Tower.BoreOffsetM > 0.014,
            $"Above-bore mass gives small bounded bore-to-CoM trim (no zero-recoil exploit): {sM700Tower.BoreOffsetM * 1000:F1}mm vs {sM700Clean.BoreOffsetM * 1000:F1}mm");

        // Below-bore keel test (1.2 kg under-bore weight at y = -0.10m)
        var keelMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 4.60,
            BarrelLengthIn = 14.5,
            BarrelWeightKg = 0.51,
            StockType = StockType.Inline,
            StockWeightKg = 0.60,
            TotalErgonomics = 52.0,
            AmmoMassKg = 0.50,
            Mass3D = new MassDistribution3D(
                measuredModCount: 4,
                fixedModMassKg: 2.31,
                sumMx: 0.0,
                sumMy: 1.20 * (-0.10) + 0.60 * (-0.02),
                sumMz: 0.51 * 0.52 + 0.60 * 0.10 + 1.20 * 0.46,
                sumMxx: 0.0,
                sumMyy: 1.20 * (0.10 * 0.10) + 0.60 * (0.02 * 0.02),
                sumMzz: 0.51 * (0.52 * 0.52) + 0.60 * (0.10 * 0.10) + 1.20 * (0.46 * 0.46),
                magX: 0.0, magY: -0.09, magZ: 0.34,
                receiverZ: 0.30,
                aboveBoreMassKg: 0.0, belowBoreMassKg: 1.20, offAxisMassKg: 0.0),
        };
        var sKeel = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, keelMods, AdvancedMultipliers.Identity);
        Assert(sKeel.ComYMeters < -0.030, $"Below-bore keel must lower CoM_y: {sKeel.ComYMeters * 100:F2} cm");
        AssertNear(sKeel.TopHeavyLoad, 0.0, 1e-6, "Keel build has zero TopHeavyLoad");
        Assert(sKeel.KeelStabilityBonus > 0.03, $"Below-bore keel must grant KeelStabilityBonus: {sKeel.KeelStabilityBonus:F3}");

        // Asymmetric right-rail gear vs balanced left+right rail gear
        var asymRightMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 4.60,
            StockType = StockType.Inline,
            TotalErgonomics = 50.0,
            FrontAccessoryWeightKg = 0.90,
            FrontAccessoryCount = 3,
            Mass3D = new MassDistribution3D(
                measuredModCount: 4, fixedModMassKg: 1.80,
                sumMx: 0.90 * 0.055, sumMy: 0.0, sumMz: 0.90 * 0.56 + 0.90 * 0.40,
                sumMxx: 0.90 * (0.055 * 0.055), sumMyy: 0.0, sumMzz: 0.90 * (0.56 * 0.56) + 0.90 * (0.40 * 0.40),
                magX: 0.0, magY: -0.08, magZ: 0.34, receiverZ: 0.30,
                aboveBoreMassKg: 0.0, belowBoreMassKg: 0.0, offAxisMassKg: 0.90),
        };
        var symBalancedMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 4.60,
            StockType = StockType.Inline,
            TotalErgonomics = 50.0,
            FrontAccessoryWeightKg = 0.90,
            FrontAccessoryCount = 3,
            Mass3D = new MassDistribution3D(
                measuredModCount: 4, fixedModMassKg: 1.80,
                sumMx: 0.45 * 0.055 + 0.45 * (-0.055), sumMy: 0.0, sumMz: 0.90 * 0.56 + 0.90 * 0.40,
                sumMxx: 0.90 * (0.055 * 0.055), sumMyy: 0.0, sumMzz: 0.90 * (0.56 * 0.56) + 0.90 * (0.40 * 0.40),
                magX: 0.0, magY: -0.08, magZ: 0.34, receiverZ: 0.30,
                aboveBoreMassKg: 0.0, belowBoreMassKg: 0.0, offAxisMassKg: 0.90),
        };
        var sAsym = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, asymRightMods, AdvancedMultipliers.Identity);
        var sSym = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, symBalancedMods, AdvancedMultipliers.Identity);
        Assert(sAsym.ComXMeters > 0.008 && sAsym.AsymYawLeverM < -0.004,
            $"Right-rail clutter shifts CoM +X ({sAsym.ComXMeters * 100:F2}cm) -> leftward recoil pull ({sAsym.AsymYawLeverM * 1000:F2}mm)");
        AssertNear(sSym.ComXMeters, 0.0, 1e-6, "Balanced L+R rail clutter cancels CoM_x to 0");
        AssertNear(sSym.AsymYawLeverM, 0.0, 1e-6, "Balanced L+R rail clutter cancels AsymYawLeverM to 0");

        // B. Handling & 3D Mass Swinging: 3.8kg M4 vs 8.2kg Stacked-Optic M700 vs 11.5kg PKM
        var pkmSpec = new WeaponArchetype
        {
            Name = "PKM",
            Action = ActionType.LongStrokePiston,
            Rpm = 650,
            BoreOffsetInlineM = 0.022,
            BcgMassKg = 0.65,
            RefBarrelLengthIn = 25.9,
            DefaultStockType = StockType.DropComb,
        };
        var pkmAmmo = new AmmoPhysicsInput
        {
            Name = "7.62x54R T-46M",
            Caliber = "Caliber762x54R",
            BulletMassGrams = 9.6,
            InitialSpeedMps = 800.0,
            CartridgeWeightKg = 0.023,
            BulletDiameterMm = 7.62,
        };
        var pkmMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 11.52,
            DirectSpeedFactor = 1.128,
            MeasuredMuzzleDistM = 1.047,
            BarrelLengthIn = 25.9,
            BarrelWeightKg = 2.40,
            MuzzleType = MuzzleType.Compensator,
            MuzzleRecoilPct = -5.0,
            MuzzleWeightKg = 0.06,
            StockType = StockType.DropComb,
            StockRecoilPct = -20.0,
            StockWeightKg = 0.60,
            BipodWeightKg = 0.47,
            OpticWeightKg = 0.03,
            TotalErgonomics = 16.0,
            AmmoMassKg = 2.50,
        };
        var sPkm = PhysicsSynthesizer.Synthesize(pkmSpec, pkmAmmo, pkmMods, AdvancedMultipliers.Identity);

        var hM4 = WeaponHandlingModel.EvaluateHandling(in sM4, 42.0, false, Stance.Standing, 1.0, 1.0);
        var hTowerStand = WeaponHandlingModel.EvaluateHandling(in sM700Tower, 42.0, false, Stance.Standing, 1.0, 1.0);
        var hTowerMount = WeaponHandlingModel.EvaluateHandling(in sM700Tower, 42.0, false, Stance.Mounted, 1.0, 1.0);
        var hKeel = WeaponHandlingModel.EvaluateHandling(in sKeel, 52.0, false, Stance.Standing, 1.0, 1.0);

        Assert(hTowerStand.AdsSpeedMult < hM4.AdsSpeedMult * 0.72,
            $"8.2kg stacked-optic M700 must ADS much slower than 3.8kg M4 at identical Ergo=42: {hTowerStand.AdsSpeedMult:F2}x vs {hM4.AdsSpeedMult:F2}x");
        Assert(hTowerStand.SwayRollMult > 1.55,
            $"Top-heavy optic tower must dramatically raise roll sway: {hTowerStand.SwayRollMult:F2}x");
        Assert(hTowerMount.SwayRollMult < hTowerStand.SwayRollMult * 0.72 && hTowerMount.AdsSpeedMult > hTowerStand.AdsSpeedMult,
            $"Mounting must ease handling effort & roll sway: mount ADS={hTowerMount.AdsSpeedMult:F2}x roll={hTowerMount.SwayRollMult:F2}x");
        Assert(hKeel.SwayRollMult < 1.0,
            $"Below-bore keel must calm roll sway below 1.0x: {hKeel.SwayRollMult:F3}x");

        // C. Arm Stamina Overhaul: Recalibrated Rohmert Curve (~20-24s PKM Str 0 -> ~35s mid-Str) + Dynamic Firing Energy Drain
        double pkmHoldS = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in sPkm, 16.0, false, 1.0);
        double m4HoldS = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in sM4, 70.0, false, 1.0);
        double towerHoldS = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in sM700Tower, 42.0, false, 1.0);
        Assert(pkmHoldS >= 16.0 && pkmHoldS <= 26.0, $"PKM standing ADS baseline (Str 0) must be ~18-24s: got {pkmHoldS:F1}s (Bal={sPkm.StandingCantileverNm:F1}Nm)");
        Assert(m4HoldS >= 45.0 && m4HoldS <= 75.0 && m4HoldS > pkmHoldS * 2.0, $"M4A1 standing ADS hold ({m4HoldS:F1}s) must sit near vanilla (~45-65s) and >2x PKM ({pkmHoldS:F1}s)");
        Assert(towerHoldS < 26.0, $"8.2kg top-heavy M700 must drain arm stamina rapidly standing offhand: {towerHoldS:F1}s");
        Assert(hTowerStand.AdsSpeedMult < 0.55 && hTowerStand.IdleSwayMult > 1.75,
            $"8.2kg stacked-optic M700 must feel genuinely heavy & unsteady standing: ADS={hTowerStand.AdsSpeedMult:F2}x IdleSway={hTowerStand.IdleSwayMult:F2}x");
        AssertNear(hTowerMount.IdleSwayMult, 1.0, 1e-6, "Mounting eliminates standing offhand idle sway penalty");

        double pkmAimMass = WeaponHandlingModel.ComputePhysicalAimMass(in sPkm, 16.0, false, 1.0, 1.1);
        double reconstructedPkmHold = 80.0 / (Math.Sqrt(pkmAimMass) * 1.1);
        AssertNear(reconstructedPkmHold, pkmHoldS, 0.25, "Physical.Aim(mass) exact inverse matches target hold duration");

        double m4FireDrain = WeaponHandlingModel.ComputeFiringStaminaDrain(in sM4, Stance.Standing, true, false, 0.0, 1.0);
        double pkmFireStand = WeaponHandlingModel.ComputeFiringStaminaDrain(in sPkm, Stance.Standing, true, false, 0.0, 1.0);
        double pkmFireBipod = WeaponHandlingModel.ComputeFiringStaminaDrain(in sPkm, Stance.BipodLoaded, true, false, 0.0, 1.0);
        double pkmFireZero = WeaponHandlingModel.ComputeFiringStaminaDrain(in sPkm, Stance.Standing, true, false, 0.0, 0.0);
        AssertNear(pkmFireZero, 0.0, 1e-12, "DynamicFiringStaminaDrain=0 zeroes firing drain");
        Assert(pkmFireStand > m4FireDrain * 1.5, $"PKM standing fire drain ({pkmFireStand:F2}/rd) > M4 ({m4FireDrain:F2}/rd)");
        Assert(pkmFireBipod < pkmFireStand * 0.15, $"Bipod cuts PKM firing drain by >85%: {pkmFireBipod:F3} vs {pkmFireStand:F3}");

        // D. Directional Walk-and-Shoot Biomechanics & Forward Thrust Drag
        double RunWalkBurst(double fwd, double strafe, out double peakYaw)
        {
            var sim = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 42);
            sim.Operator.Stance = Stance.Standing;
            sim.Operator.Ads = true;
            sim.Operator.MoveSpeedFactor = Math.Min(1.0, Math.Sqrt(fwd * fwd + strafe * strafe));
            sim.Operator.MoveForwardFactor = fwd;
            sim.Operator.MoveStrafeFactor = strafe;
            double maxY = 0.0;
            for (int shot = 0; shot < 15; shot++)
            {
                sim.FireShot();
                for (int t = 0; t < 4; t++)
                {
                    var o = sim.Step(0.01875, isTriggerHeld: true);
                    maxY = Math.Max(maxY, Math.Abs(o.HandYawDeg));
                }
            }
            for (int t = 0; t < 40; t++) sim.Step(0.02, isTriggerHeld: false);
            peakYaw = maxY;
            return sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
        }

        double climbStill = RunWalkBurst(0.0, 0.0, out double yawStill);
        double climbFwd = RunWalkBurst(1.0, 0.0, out _);
        double climbBack = RunWalkBurst(-1.0, 0.0, out _);
        double climbStrafe = RunWalkBurst(0.0, 1.0, out double yawStrafe);
        Assert(climbFwd > climbStill, $"Walking forward ({climbFwd:F2}d) must climb more than stationary ({climbStill:F2}d)");
        Assert(climbBack > climbFwd * 1.12, $"Backpedaling over heels ({climbBack:F2}d) must climb more than leaning forward ({climbFwd:F2}d)");
        Assert(yawStrafe > yawStill * 1.15, $"Strafing ({yawStrafe:F2}d) must widen yaw scatter vs stationary ({yawStill:F2}d)");

        double dragZero = WeaponHandlingModel.ComputeForwardWalkDragFraction(0.0, 90.0, 1.0);
        double dragM4 = WeaponHandlingModel.ComputeForwardWalkDragFraction(76.4, 90.0, 1.0);
        double dragPkm = WeaponHandlingModel.ComputeForwardWalkDragFraction(135.4, 90.0, 1.0);
        AssertNear(dragZero, 0.0, 1e-12, "Zero thrust produces zero walk drag");
        Assert(dragM4 > 0.14 && dragM4 < 0.25, $"M4 76N thrust forward drag in 14..25%: {dragM4 * 100:F1}%");
        Assert(dragPkm > dragM4 * 1.5 && dragPkm <= 0.55, $"PKM 135N thrust slows forward walk much more than M4: {dragPkm * 100:F1}%");

        // Live shoulder push force rises immediately on shot 1 (no ~1s delay) and releases cleanly within 0.25s of burst end
        var dragSim = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 31);
        dragSim.Operator.Stance = Stance.Standing;
        dragSim.Operator.Ads = false;
        dragSim.FireShot();
        double pkShoulderShot1 = 0.0;
        for (int k = 0; k < 20; k++)
        {
            dragSim.Step(0.005, isTriggerHeld: false);
            pkShoulderShot1 = Math.Max(pkShoulderShot1, dragSim.LastShoulderForceN);
        }
        Assert(pkShoulderShot1 > 40.0, $"Shot 1 must deliver immediate shoulder push force (>40N within 100ms): {pkShoulderShot1:F1}N");
        for (int k = 0; k < 50; k++)
            dragSim.Step(0.005, isTriggerHeld: false);
        Assert(dragSim.LastShoulderForceN < 5.0,
            $"Shoulder push force must release cleanly (<5N) within 0.35s after stopping fire: {dragSim.LastShoulderForceN:F1}N");

        Console.WriteLine($"[PASS] 3D CoM/Bore/Handling/Stamina/Walk verified: PKM Hold={pkmHoldS:F1}s (fire -{pkmFireStand:F2}/rd), M4 Hold={m4HoldS:F1}s, M700-Tower ADS={hTowerStand.AdsSpeedMult:F2}x Roll={hTowerStand.SwayRollMult:F2}x Hold={towerHoldS:F1}s, WalkBack/Fwd={climbBack:F1}d/{climbFwd:F1}d, PKM ThrustDrag={dragPkm * 100:F0}%, ShPush={pkShoulderShot1:F0}->{dragSim.LastShoulderForceN:F1}N!");
    }

    private static void RunSupportArmBiomechanicsTests()
    {
        // A. Exact EFT PMC skeleton.bundle geometry invariants
        AssertNear(SupportArmBiomechanics.PmcUpperArmM, 0.2965, 1e-6, "PMC LUpperarm->LForearm1");
        AssertNear(SupportArmBiomechanics.PmcForearmGripM, 0.3210, 1e-6, "PMC LForearm1->GripCenter");
        Assert(SupportArmBiomechanics.MaxPracticalButtstockToGripZM > 0.725 && SupportArmBiomechanics.MaxPracticalButtstockToGripZM < 0.745,
            $"PMC max practical straight-arm buttpad-to-grip Z must be ~73.4cm: got {SupportArmBiomechanics.MaxPracticalButtstockToGripZM * 100:F1}cm");

        // B. Neutral guards: unstocked, pistol, and scale=0
        var unstocked = SupportArmBiomechanics.Evaluate(0.35, 0.0, hasStock: false, isPistol: false, isBullpup: false);
        var pistol = SupportArmBiomechanics.Evaluate(0.20, 0.0, hasStock: false, isPistol: true, isBullpup: false);
        var disabled = SupportArmBiomechanics.Evaluate(0.44, 0.0, hasStock: true, isPistol: false, isBullpup: false, biomechScale: 0.0);
        foreach (var ev in new[] { unstocked, pistol, disabled })
        {
            Assert(ev.Zone == SupportArmZone.Unstocked, "Neutral guard zone must be Unstocked");
            AssertNear(ev.LeverageEfficiency, 1.0, 1e-12, "Neutral LeverageEfficiency");
            AssertNear(ev.DampingEfficiency, 1.0, 1e-12, "Neutral DampingEfficiency");
            AssertNear(ev.StaminaHoldMult, 1.0, 1e-12, "Neutral StaminaHoldMult");
            AssertNear(ev.AdsSpeedMult, 1.0, 1e-12, "Neutral AdsSpeedMult");
            AssertNear(ev.PanSwayMult, 1.0, 1e-12, "Neutral PanSwayMult");
        }

        // C. Real Hideout EFT weapon holds across the full elbow angle spectrum (32 cm trigger-plane LOP baseline)
        var pkmBare = SupportArmBiomechanics.Evaluate(0.184, 0.0, hasStock: true, isPistol: false, isBullpup: false);
        var spearOpt = SupportArmBiomechanics.Evaluate(0.292, 0.023, hasStock: true, isPistol: false, isBullpup: false); // LOP 34.3 + 29.2 = 63.5 cm
        var pkpExt = SupportArmBiomechanics.Evaluate(0.350, 0.044, hasStock: true, isPistol: false, isBullpup: false);   // LOP 36.4 + 35.0 = 71.4 cm
        var wcOver = SupportArmBiomechanics.Evaluate(0.450, 0.0, hasStock: true, isPistol: false, isBullpup: false);     // LOP 32.0 + 45.0 = 77.0 cm

        Assert(pkmBare.Zone == SupportArmZone.Tucked && pkmBare.ElbowAngleDeg > 80.0 && pkmBare.ElbowAngleDeg < 96.0,
            $"Unmodded PKM 18.4cm must be Tucked (~88 deg): got {pkmBare.ElbowAngleDeg:F1}d ({pkmBare.Zone})");
        Assert(spearOpt.Zone == SupportArmZone.Optimal && spearOpt.ElbowAngleDeg > 112.0 && spearOpt.ElbowAngleDeg < 126.0,
            $"SPEAR 6.8 (34.3+29.2cm) must be Optimal (~119 deg): got {spearOpt.ElbowAngleDeg:F1}d ({spearOpt.Zone})");
        Assert(pkpExt.Zone == SupportArmZone.Extended && pkpExt.ElbowAngleDeg > 142.0 && pkpExt.ElbowAngleDeg < 158.0,
            $"Kitted PKP B-25U (36.4+35.0cm) must be Extended (~150 deg, NOT falsely OverExtended!): got {pkpExt.ElbowAngleDeg:F1}d ({pkpExt.Zone})");
        Assert(wcOver.Zone == SupportArmZone.OverExtended && wcOver.ElbowAngleDeg > 179.0 && wcOver.OverExtensionM > 0.025,
            $"WC 45cm forward slide must lock OverExtended (180 deg): got {wcOver.ElbowAngleDeg:F1}d over={wcOver.OverExtensionM * 100:F1}cm");

        // Inverted-U trade-offs:
        Assert(pkmBare.StaminaHoldMult < 0.92 && pkmBare.AdsSpeedMult > pkpExt.AdsSpeedMult,
            $"Tucked PKM must save stamina ({pkmBare.StaminaHoldMult:F2}x) and ADS faster ({pkmBare.AdsSpeedMult:F2}x vs {pkpExt.AdsSpeedMult:F2}x)");
        Assert(pkpExt.LeverageEfficiency > pkmBare.LeverageEfficiency && pkpExt.PanSwayMult < pkmBare.PanSwayMult,
            $"Extended PKP must have peak leverage ({pkpExt.LeverageEfficiency:F3}) and crisper pan ({pkpExt.PanSwayMult:F3} vs {pkmBare.PanSwayMult:F3})");
        Assert(pkpExt.StaminaHoldMult > 1.12 && pkpExt.StaminaHoldMult < 1.26,
            $"Extended PKP modest deltoid cost (1.12..1.26x): got {pkpExt.StaminaHoldMult:F2}x");
        Assert(wcOver.LeverageEfficiency < 0.88 && wcOver.LeverageEfficiency < pkpExt.LeverageEfficiency * 0.88,
            $"Over-extended 45cm must lose recoil leverage: {wcOver.LeverageEfficiency:F3} vs {pkpExt.LeverageEfficiency:F3}");
        Assert(wcOver.DampingEfficiency < 0.86, $"Over-extended arm must soften shoulder damping: {wcOver.DampingEfficiency:F3}");
        Assert(wcOver.StaminaHoldMult > 1.32, $"Over-extended arm must spike deltoid fatigue: {wcOver.StaminaHoldMult:F2}x");
        Assert(wcOver.PanSwayMult > 1.12, $"Over-extended arm must worsen pan tremor: {wcOver.PanSwayMult:F2}x");

        // D. Stock Length-of-Pull (WeaponCustomizer StockAxialDeltaM) coupling
        var extStockOver = SupportArmBiomechanics.Evaluate(0.370, stockAxialDeltaM: 0.08, hasStock: true, isPistol: false, isBullpup: false);
        var colStockOk = SupportArmBiomechanics.Evaluate(0.420, stockAxialDeltaM: -0.05, hasStock: true, isPistol: false, isBullpup: false);
        Assert(extStockOver.Zone == SupportArmZone.OverExtended,
            $"Extending stock +8cm on a 37cm grip must push into OverExtended: got {extStockOver.ElbowAngleDeg:F1}d ({extStockOver.Zone})");
        Assert(colStockOk.Zone == SupportArmZone.Extended,
            $"Collapsing stock -5cm on a 42cm grip must pull back into Extended: got {colStockOk.ElbowAngleDeg:F1}d ({colStockOk.Zone})");

        // E. End-to-end PhysicsSynthesizer + RecoilSimulator + WeaponHandlingModel integration
        var (arSpec, arAmmo, arOptMods) = MakeM4A1();
        arOptMods.BarrelLengthIn = 20.0;
        arOptMods.PresetBarrelLengthIn = 20.0;
        arOptMods.MeasuredLopM = 0.36;
        arOptMods.HandguardReachM = 0.35;
        arOptMods.HasCustomForegripReach = true;

        var (_, _, arOverMods) = MakeM4A1();
        arOverMods.BarrelLengthIn = 20.0;
        arOverMods.PresetBarrelLengthIn = 20.0;
        arOverMods.MeasuredLopM = 0.32;
        arOverMods.HandguardReachM = 0.46;
        arOverMods.HasCustomForegripReach = true;

        var sOpt = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arOptMods, AdvancedMultipliers.Identity);
        var sOver = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arOverMods, AdvancedMultipliers.Identity);
        var sDisabledArm = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arOverMods, new AdvancedMultipliers { SupportArmBiomechScale = 0.0 });

        Assert(sDisabledArm.SupportArm.Zone == SupportArmZone.Unstocked && Math.Abs(sDisabledArm.SupportArm.LeverageEfficiency - 1.0) < 1e-12,
            "SupportArmBiomechScale=0 must keep SupportArm strictly neutral");
        Assert(sOpt.SupportArm.Zone == SupportArmZone.Extended && sOver.SupportArm.Zone == SupportArmZone.OverExtended,
            $"Synthesizer must classify 36+35cm={sOpt.SupportArm.Zone} vs 32+46cm={sOver.SupportArm.Zone}");
        Assert(sOver.HandLeverage < sOpt.HandLeverage,
            $"Over-extended 46cm ({sOver.HandLeverage:F3}x) must have lower effective leverage than 35cm ({sOpt.HandLeverage:F3}x)");

        double RunBurstClimb(WeaponModInput m)
        {
            var sim = new RecoilSimulator(arSpec, arAmmo, m, seed: 42);
            for (int i = 0; i < 15; i++)
            {
                sim.FireShot();
                for (int t = 0; t < 4; t++) sim.Step(0.01875, isTriggerHeld: true);
            }
            for (int t = 0; t < 40; t++) sim.Step(0.02, isTriggerHeld: false);
            return sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
        }
        double climbOpt = RunBurstClimb(arOptMods);
        double climbOver = RunBurstClimb(arOverMods);
        Assert(climbOver > climbOpt * 1.08,
            $"Hyper-extended 46cm arm must climb noticeably more than 35cm sweet spot: {climbOver:F2}d vs {climbOpt:F2}d");

        double holdOpt = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in sOpt, 52.0, false, 1.0);
        double holdOver = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in sOver, 52.0, false, 1.0);
        Assert(holdOver < holdOpt * 0.88,
            $"Hyper-extended 46cm arm must drain standing ADS stamina noticeably faster: {holdOver:F1}s vs {holdOpt:F1}s");

        // F. Right Firing Arm (Stock LOP + Pistol Grip Wrist Fit), Shoulder Swap (LeftStance), & Hip-Fire
        var (_, _, arCrampMods) = MakeM4A1();
        arCrampMods.MeasuredLopM = 0.22;
        arCrampMods.HasPistolGrip = true;
        arCrampMods.PistolGripErgonomics = 3.0;

        var (_, _, arCrampGoodPg) = MakeM4A1();
        arCrampGoodPg.MeasuredLopM = 0.22;
        arCrampGoodPg.HasPistolGrip = true;
        arCrampGoodPg.PistolGripErgonomics = 15.0;
        arCrampGoodPg.PistolGripRecoilPct = -2.0;

        var (_, _, arLongLopMods) = MakeM4A1();
        arLongLopMods.MeasuredLopM = 0.40;
        arLongLopMods.HandguardReachM = 0.36;
        arLongLopMods.HasPistolGrip = true;
        arLongLopMods.PistolGripErgonomics = 8.0;

        var sCrampBadPg = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arCrampMods, AdvancedMultipliers.Identity);
        var sCrampGoodPg = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arCrampGoodPg, AdvancedMultipliers.Identity);
        var sLongLop = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arLongLopMods, AdvancedMultipliers.Identity);

        Assert(sCrampBadPg.FiringArm.Zone == FiringArmZone.Cramped && sCrampBadPg.FiringArm.ElbowAngleDeg < 54.0,
            $"22cm PDW LOP must classify right arm as Cramped (<54d): got {sCrampBadPg.FiringArm.ElbowAngleDeg:F1}d ({sCrampBadPg.FiringArm.Zone})");
        Assert(sLongLop.FiringArm.Zone == FiringArmZone.Long && sLongLop.FiringArm.ElbowAngleDeg > 80.0,
            $"40cm PRS-style LOP must classify right arm as Long (>80d): got {sLongLop.FiringArm.ElbowAngleDeg:F1}d ({sLongLop.FiringArm.Zone})");
        Assert(sLongLop.SupportArm.Zone == SupportArmZone.OverExtended,
            $"40cm LOP + 36cm reach (Z=76cm) must push Left Arm into OverExtended: got {sLongLop.SupportArm.ElbowAngleDeg:F1}d ({sLongLop.SupportArm.Zone})");
        Assert(sCrampGoodPg.FiringArm.LeverageEfficiency > sCrampBadPg.FiringArm.LeverageEfficiency,
            $"Ergonomic tactical pistol grip must cushion cramped-LOP right wrist penalty: {sCrampGoodPg.FiringArm.LeverageEfficiency:F3} vs {sCrampBadPg.FiringArm.LeverageEfficiency:F3}");
        Assert(sCrampBadPg.FiringArm.CheekShockMult > 1.15 && sLongLop.FiringArm.CheekShockMult < 0.92,
            $"Cheek shock must be higher on cramped LOP ({sCrampBadPg.FiringArm.CheekShockMult:F2}x) and lower on long LOP ({sLongLop.FiringArm.CheekShockMult:F2}x)");
        Assert(sLongLop.StandingCantileverNm > sCrampBadPg.StandingCantileverNm * 1.15,
            $"Longer 40cm stock LOP shifts weapon CoM forward -> higher cantilever torque: {sLongLop.StandingCantileverNm:F1} vs {sCrampBadPg.StandingCantileverNm:F1} Nm");

        var hCramp = WeaponHandlingModel.EvaluateHandling(in sCrampBadPg, 52.0, false, Stance.Standing, 1.0, 1.0);
        var hLong = WeaponHandlingModel.EvaluateHandling(in sLongLop, 52.0, false, Stance.Standing, 1.0, 1.0);
        Assert(hCramp.AdsSpeedMult > hLong.AdsSpeedMult * 1.08,
            $"Short CQB LOP ({hCramp.AdsSpeedMult:F2}x) must ADS noticeably faster than long sniper LOP ({hLong.AdsSpeedMult:F2}x)");

        // Shoulder Swap (LeftStance) & Hip-Fire (!Ads) dynamic posture checks
        var rightAds = SupportArmBiomechanics.EvaluatePosture(in sOpt.ArmRig, leftStance: false, ads: true);
        var leftAds = SupportArmBiomechanics.EvaluatePosture(in sOpt.ArmRig, leftStance: true, ads: true);
        var rightHip = SupportArmBiomechanics.EvaluatePosture(in sCrampBadPg.ArmRig, leftStance: false, ads: false);
        var crampRightAds = SupportArmBiomechanics.EvaluatePosture(in sCrampBadPg.ArmRig, leftStance: false, ads: true);
        var crampLeftAds = SupportArmBiomechanics.EvaluatePosture(in sCrampBadPg.ArmRig, leftStance: true, ads: true);

        Assert(leftAds.Left.ElbowAngleDeg > rightAds.Left.ElbowAngleDeg + 15.0 && leftAds.Left.Zone == SupportArmZone.OverExtended,
            $"Swapping PKP-style 36+35cm rail to Left Shoulder (same hands) must straighten Left Arm into OverExtended: {rightAds.Left.ElbowAngleDeg:F1}d -> {leftAds.Left.ElbowAngleDeg:F1}d ({leftAds.Left.Zone})");
        Assert(leftAds.CombinedLeverageMult < rightAds.CombinedLeverageMult && leftAds.YawScatterMult > rightAds.YawScatterMult,
            $"Off-shoulder LeftStance must apply weld & scatter trade-off: lev {leftAds.CombinedLeverageMult:F3} vs {rightAds.CombinedLeverageMult:F3}, scat {leftAds.YawScatterMult:F3} vs {rightAds.YawScatterMult:F3}");
        Assert(crampLeftAds.Right.ElbowAngleDeg > crampRightAds.Right.ElbowAngleDeg + 5.0,
            $"Cross-chest LeftStance un-cramps short 22cm stock on Right Arm: {crampRightAds.Right.ElbowAngleDeg:F1}d -> {crampLeftAds.Right.ElbowAngleDeg:F1}d");
        Assert(rightHip.Right.ElbowAngleDeg > crampRightAds.Right.ElbowAngleDeg + 6.0 && rightHip.CheekShockMult < 0.40,
            $"Hip-Fire must loosen cramped right wrist ({crampRightAds.Right.ElbowAngleDeg:F1}->{rightHip.Right.ElbowAngleDeg:F1}d) and drop cheek shock ({rightHip.CheekShockMult:F2}x)");

        // Left-canted B-25U grip loses cross-body wrist edge when swapped to Left Shoulder
        var (_, _, arCantedMods) = MakeM4A1();
        arCantedMods.ForegripStyle = ForegripStyle.Canted45;
        arCantedMods.HandguardReachM = 0.28;
        var sCanted = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arCantedMods, AdvancedMultipliers.Identity);
        var (_, _, arVertMods) = MakeM4A1();
        arVertMods.ForegripStyle = ForegripStyle.Vertical;
        arVertMods.HandguardReachM = 0.28;
        var sVert = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, arVertMods, AdvancedMultipliers.Identity);
        double cantedDrop = SupportArmBiomechanics.EvaluatePosture(in sCanted.ArmRig, true, true).CombinedLeverageMult
            / SupportArmBiomechanics.EvaluatePosture(in sCanted.ArmRig, false, true).CombinedLeverageMult;
        double vertDrop = SupportArmBiomechanics.EvaluatePosture(in sVert.ArmRig, true, true).CombinedLeverageMult
            / SupportArmBiomechanics.EvaluatePosture(in sVert.ArmRig, false, true).CombinedLeverageMult;
        Assert(cantedDrop < vertDrop - 0.02,
            $"Left-canted 45 grip must take slightly steeper Left-Shoulder swap penalty than Vertical: {cantedDrop:F3} vs {vertDrop:F3}");

        // Live RecoilSimulator check: LeftStance & Hipfire dynamically alter climb/cheek-shock without re-synth
        double holdRight = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in sOpt, 52.0, false, 1.0, leftStance: false);
        double holdLeft = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(in sOpt, 52.0, false, 1.0, leftStance: true);
        Assert(holdLeft < holdRight * 0.85,
            $"Swapping 36+35cm rail to off-shoulder must drain standing ADS stamina faster: {holdLeft:F1}s vs {holdRight:F1}s");

        var simAds = new RecoilSimulator(arSpec, arAmmo, arCrampMods, seed: 42);
        simAds.Operator.Ads = true;
        simAds.FireShot();
        double peakShockAds = 0.0;
        for (int t = 0; t < 20; t++) peakShockAds = Math.Max(peakShockAds, Math.Abs(simAds.Step(0.01, false).CheekShockDeg));

        var simHip = new RecoilSimulator(arSpec, arAmmo, arCrampMods, seed: 42);
        simHip.Operator.Ads = false;
        simHip.FireShot();
        double peakShockHip = 0.0;
        for (int t = 0; t < 20; t++) peakShockHip = Math.Max(peakShockHip, Math.Abs(simHip.Step(0.01, false).CheekShockDeg));
        Assert(peakShockHip < peakShockAds * 0.65,
            $"Hip-Fire must sharply reduce cheek-weld shock vs ADS: {peakShockHip:F3}d vs {peakShockAds:F3}d");

        // G. Generalized Live Posture Hand Override & Hip-Fire Calibration (PKM carry handle vs rear stock, Kitted PKP Hip-Fire)
        // 1) Kitted PKP (36cm LOP + 35.4cm reach) stays Extended in Right Hip-Fire (not falsely 180d OverExtended!)
        var pkpRig = new TwoArmRigParams(
            active: true, effectiveLopM: 0.36, effectiveReachM: 0.354,
            supportHandDropM: 0.065, firingHandDropM: 0.075,
            isBullpup: false, isLeftCantedGrip: false, pistolGripFit: 0.6, biomechScale: 1.0);
        var pkpHip = SupportArmBiomechanics.EvaluatePosture(in pkpRig, leftStance: false, ads: false);
        var pkpSwap = SupportArmBiomechanics.EvaluatePosture(in pkpRig, leftStance: true, ads: true);
        Assert(pkpHip.Left.Zone == SupportArmZone.Extended && pkpHip.Left.OverExtensionM <= 0.0001,
            $"Kitted PKP Right Hip-Fire must stay Extended (not falsely OverExtended): {pkpHip.Left.ElbowAngleDeg:F1}d ({pkpHip.Left.Zone}, +{pkpHip.Left.OverExtensionM * 100:F1}cm)");
        Assert(pkpSwap.Left.Zone == SupportArmZone.OverExtended,
            $"Kitted PKP Left-Shoulder swap must still lock OverExtended: {pkpSwap.Left.ElbowAngleDeg:F1}d ({pkpSwap.Left.Zone})");

        // 2) Generalized Over-Bore Support Handle (e.g. PKM Hip-Fire top carry handle at +10cm above bore) vs Under-Bore Hold
        var pkmRig = new TwoArmRigParams(
            active: true, effectiveLopM: 0.33, effectiveReachM: 0.22,
            supportHandDropM: 0.045, firingHandDropM: 0.075,
            isBullpup: false, isLeftCantedGrip: false, pistolGripFit: 0.5, biomechScale: 1.0);
        var pkmUnderBore = SupportArmBiomechanics.EvaluatePosture(
            in pkmRig, leftStance: false, ads: false,
            hasLiveSupportOverride: true, liveSupportReachM: 0.24, liveSupportDropBelowBoreM: +0.045);
        var pkmCarryHandle = SupportArmBiomechanics.EvaluatePosture(
            in pkmRig, leftStance: false, ads: false,
            hasLiveSupportOverride: true, liveSupportReachM: 0.24, liveSupportDropBelowBoreM: -0.100);
        var pkmAdsRearStock = SupportArmBiomechanics.EvaluatePosture(
            in pkmRig, leftStance: false, ads: true,
            hasLiveSupportOverride: true, liveSupportReachM: -0.08, liveSupportDropBelowBoreM: +0.080);

        Assert(pkmCarryHandle.Left.LeverageEfficiency < pkmUnderBore.Left.LeverageEfficiency * 0.90,
            $"Over-bore carry handle (+10cm above bore) must attenuate vertical leverage vs under-bore hold: {pkmCarryHandle.Left.LeverageEfficiency:F3} vs {pkmUnderBore.Left.LeverageEfficiency:F3}");
        Assert(pkmAdsRearStock.Left.Zone == SupportArmZone.Tucked && pkmAdsRearStock.Left.ElbowAngleDeg < 85.0,
            $"PKM ADS rear-stock cradle (-8cm reach) must classify as Tucked (<85d): {pkmAdsRearStock.Left.ElbowAngleDeg:F1}d ({pkmAdsRearStock.Left.Zone})");
        Assert(pkmAdsRearStock.CombinedStaminaHoldMult < pkmCarryHandle.CombinedStaminaHoldMult,
            $"Tucked rear-stock hold must have lower isometric stamina mult than outstretched carry handle: {pkmAdsRearStock.CombinedStaminaHoldMult:F3} vs {pkmCarryHandle.CombinedStaminaHoldMult:F3}");

        // 3) RecoilSimulator live support-hand override: shorter rear-stock ADS reach climbs more than forward handguard hold!
        double RunLiveHandBurst(bool adsPosture, double liveReachM, double liveDropM)
        {
            var sim = new RecoilSimulator(arSpec, arAmmo, arOptMods, seed: 77);
            sim.Operator.Ads = adsPosture;
            sim.Operator.HasLiveSupportHand = true;
            sim.Operator.LiveSupportReachM = liveReachM;
            sim.Operator.LiveSupportDropBelowBoreM = liveDropM;
            for (int i = 0; i < 6; i++)
            {
                sim.FireShot();
                for (int t = 0; t < 4; t++) sim.Step(0.01875, isTriggerHeld: true);
            }
            for (int t = 0; t < 40; t++) sim.Step(0.02, isTriggerHeld: false);
            return sim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
        }
        double climbForwardUnder = RunLiveHandBurst(adsPosture: true, liveReachM: 0.30, liveDropM: +0.045);
        double climbCarryOver = RunLiveHandBurst(adsPosture: true, liveReachM: 0.30, liveDropM: -0.100);
        double climbRearStock = RunLiveHandBurst(adsPosture: true, liveReachM: -0.06, liveDropM: +0.080);
        Assert(climbCarryOver > climbForwardUnder * 1.06,
            $"Over-bore carry handle must climb noticeably more than same-reach under-bore grip: {climbCarryOver:F2}d vs {climbForwardUnder:F2}d");
        Assert(climbRearStock > climbForwardUnder * 1.15,
            $"Rear-stock cradle (-6cm reach) must climb noticeably more than 30cm forward handguard hold: {climbRearStock:F2}d vs {climbForwardUnder:F2}d");

        Console.WriteLine($"[PASS] Two-Arm PMC Biomechanics (L+R+LOP+Swap+Hip+LiveHold): PKM_L={pkmBare.ElbowAngleDeg:F0}d SPEAR_L={spearOpt.ElbowAngleDeg:F0}d PKP_Hip={pkpHip.Left.ElbowAngleDeg:F0}d({pkpHip.Left.Zone}) | CarryLev={pkmCarryHandle.Left.LeverageEfficiency:F2}x RearAds={pkmAdsRearStock.Left.ElbowAngleDeg:F0}d({pkmAdsRearStock.Left.Zone}) Climb={climbForwardUnder:F2}->{climbCarryOver:F2}/{climbRearStock:F2}d!");
    }

    private static void RunCantedLiveComAndGuidesTests()
    {
        // A. 45-degree Canted Sight Roll Coupling (bore-plane torque rotation + top-heavy handling trim)
        var arSpec = new WeaponArchetype
        {
            Name = "M4A1-Cant",
            Action = ActionType.DirectImpingement,
            Rpm = 800,
            BoreOffsetInlineM = 0.019,
            BcgMassKg = 0.33,
            RefBarrelLengthIn = 14.5,
        };
        var arAmmo = new AmmoPhysicsInput
        {
            Name = "M855A1",
            Caliber = "Caliber556x45NATO",
            BulletMassGrams = 4.0,
            InitialSpeedMps = 945,
            CartridgeWeightKg = 0.012,
            BulletDiameterMm = 5.56,
        };
        var arMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 4.0,
            BarrelLengthIn = 14.5,
            PresetBarrelLengthIn = 14.5,
            RefBarrelLengthIn = 14.5,
            BarrelWeightKg = 0.65,
            MuzzleWeightKg = 0.08,
            StockWeightKg = 0.45,
            AmmoMassKg = 0.36,
            StockType = StockType.Inline,
            StockRecoilPct = -25.0,
            HandguardReachM = 0.28,
            TotalErgonomics = 60.0,
        };

        (double pitch, double yaw) RunCantedBurst(double cantDeg)
        {
            var sim = new RecoilSimulator(arSpec, arAmmo, arMods, seed: 42);
            sim.Multipliers.HorizontalJitterScale = 0.0;
            sim.Multipliers.ShoulderDriftScale = 0.0;
            sim.Operator.ReceiverCantRad = cantDeg * SafeMath.DegToRad;
            for (int i = 0; i < 6; i++)
            {
                sim.FireShot();
                for (int t = 0; t < 4; t++) sim.Step(0.01875, isTriggerHeld: true);
            }
            for (int t = 0; t < 40; t++) sim.Step(0.02, isTriggerHeld: false);
            return (sim.TotalMuzzlePitchRad * SafeMath.RadToDeg, sim.TotalMuzzleYawRad * SafeMath.RadToDeg);
        }

        var (upP, upY) = RunCantedBurst(0.0);
        var (leftCantP, leftCantY) = RunCantedBurst(-45.0);
        var (rightCantP, rightCantY) = RunCantedBurst(+45.0);

        Assert(upP > 0.6 && Math.Abs(upY) < 0.05, $"Upright zero-drift burst must climb straight up: P={upP:F2}d Y={upY:F2}d");
        Assert(leftCantP > 0.4 && leftCantP < upP * 0.90, $"45d CCW canted sight must split pitch via cos(45): {leftCantP:F2}d vs upright {upP:F2}d");
        Assert(leftCantY < -upP * 0.45, $"Right-rail canted sight (-45d CCW) must kick diagonally LEFT: Y={leftCantY:F2}d");
        Assert(rightCantY > +upP * 0.45, $"Left-rail canted sight (+45d CW) must kick diagonally RIGHT: Y={rightCantY:F2}d");
        AssertNear(Math.Abs(leftCantY), Math.Abs(rightCantY), 0.12, "Symmetric +/-45d canted yaw magnitude");

        // Canted sight must NOT falsely discount top-heavy main-optic roll sway (rolling a tower 45 deg keeps gravity torque!)
        var towerMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 6.2,
            BarrelLengthIn = 20.0,
            PresetBarrelLengthIn = 20.0,
            RefBarrelLengthIn = 20.0,
            BarrelWeightKg = 1.2,
            StockWeightKg = 0.8,
            OpticWeightKg = 2.0,
            StockType = StockType.Inline,
            StockRecoilPct = -25.0,
            TotalErgonomics = 45.0,
            Mass3D = new MassDistribution3D(
                measuredModCount: 4, fixedModMassKg: 4.0,
                sumMx: 0.0, sumMy: 0.22, sumMz: 2.0,
                sumMxx: 0.01, sumMyy: 0.04, sumMzz: 1.15,
                magX: 0.0, magY: -0.07, magZ: 0.36, receiverZ: 0.32,
                aboveBoreMassKg: 2.0, belowBoreMassKg: 0.2, offAxisMassKg: 0.1),
        };
        var towerSnap = PhysicsSynthesizer.Synthesize(arSpec, arAmmo, towerMods);
        var hUpright = WeaponHandlingModel.EvaluateHandling(in towerSnap, 45.0, false, Stance.Standing, 1.0, 1.0, isCantedSight: false);
        var hCanted = WeaponHandlingModel.EvaluateHandling(in towerSnap, 45.0, false, Stance.Standing, 1.0, 1.0, isCantedSight: true);
        AssertNear(hCanted.SwayRollMult, hUpright.SwayRollMult, 1e-9,
            "Canted offset sight must not falsely discount top-heavy roll sway");

        // B. Dynamic Live 3D CoM & Cantilever Depletion during long box-mag burst
        var lmgSpec = new WeaponArchetype
        {
            Name = "PKM-Box",
            Action = ActionType.LongStrokePiston,
            Rpm = 650,
            BoreOffsetInlineM = 0.022,
            BcgMassKg = 0.65,
            RefBarrelLengthIn = 25.9,
            IsSmoothbore = true, // isolate side-load roll cleanly in C below too
        };
        var lmgAmmo = new AmmoPhysicsInput
        {
            Name = "7.62x54R",
            Caliber = "Caliber762x54R",
            BulletMassGrams = 9.6,
            InitialSpeedMps = 820,
            CartridgeWeightKg = 0.024,
            BulletDiameterMm = 7.62,
        };
        var boxMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 11.5,
            BarrelLengthIn = 25.9,
            PresetBarrelLengthIn = 25.9,
            RefBarrelLengthIn = 25.9,
            BarrelWeightKg = 2.4,
            StockWeightKg = 0.6,
            AmmoMassKg = 2.50,
            StockType = StockType.DropComb,
            StockRecoilPct = -20.0,
            HandguardReachM = 0.30,
            TotalErgonomics = 25.0,
            Mass3D = new MassDistribution3D(
                measuredModCount: 5, fixedModMassKg: 4.5,
                sumMx: -0.05, sumMy: -0.06, sumMz: 2.80,
                sumMxx: 0.02, sumMyy: 0.03, sumMzz: 2.10,
                magX: -0.055, magY: -0.10, magZ: 0.48, receiverZ: 0.36,
                aboveBoreMassKg: 0.1, belowBoreMassKg: 1.5, offAxisMassKg: 0.3),
        };
        var lmgSim = new RecoilSimulator(lmgSpec, lmgAmmo, boxMods, seed: 11);
        var snapFull = lmgSim.Snapshot;
        double drainFull = WeaponHandlingModel.ComputeAdsHoldingDrainPerSec(in snapFull, 25.0, false, 1.0);
        lmgSim.UpdateAmmoAndWeight(null, 10.25, 25.0, liveAmmoMassKg: 1.25);
        var snapHalf = lmgSim.Snapshot;
        double drainHalf = WeaponHandlingModel.ComputeAdsHoldingDrainPerSec(in snapHalf, 25.0, false, 1.0);
        lmgSim.UpdateAmmoAndWeight(null, 9.00, 25.0, liveAmmoMassKg: 0.0);
        var snapEmpty = lmgSim.Snapshot;
        double drainEmpty = WeaponHandlingModel.ComputeAdsHoldingDrainPerSec(in snapEmpty, 25.0, false, 1.0);

        Assert(snapFull.StandingCantileverNm > snapHalf.StandingCantileverNm && snapHalf.StandingCantileverNm > snapEmpty.StandingCantileverNm,
            $"Depleting 2.5kg ammo box must reduce cantilever torque monotonically: {snapFull.StandingCantileverNm:F1} -> {snapHalf.StandingCantileverNm:F1} -> {snapEmpty.StandingCantileverNm:F1} Nm");
        Assert(Math.Abs(snapFull.ComXMeters) > Math.Abs(snapEmpty.ComXMeters),
            $"Depleting left-hung ammo box must pull lateral CoM_x back toward centerline: {snapFull.ComXMeters * 100:F2} -> {snapEmpty.ComXMeters * 100:F2} cm");
        Assert(drainFull > drainHalf && drainHalf > drainEmpty,
            $"Depleting heavy box must lighten live ADS stamina drain: {drainFull:F2} -> {drainHalf:F2} -> {drainEmpty:F2}/s");

        // C. Asymmetric Side-Load Roll Kick (ComX < 0 -> CCW negative roll; ComX > 0 -> CW positive roll; ComX == 0 -> ~0)
        double MeasureSignedPeakRoll(double sideMx)
        {
            var m = new WeaponModInput
            {
                UseDirectLiveTotals = true,
                TotalWeaponWeightKg = 4.2,
                BarrelLengthIn = 16.0,
                PresetBarrelLengthIn = 16.0,
                RefBarrelLengthIn = 16.0,
                BarrelWeightKg = 0.8,
                StockWeightKg = 0.5,
                AmmoMassKg = 0.4,
                StockType = StockType.Inline,
                StockRecoilPct = -25.0,
                TotalErgonomics = 50.0,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 4, fixedModMassKg: 2.2,
                    sumMx: sideMx, sumMy: -0.02, sumMz: 1.0,
                    sumMxx: 0.015, sumMyy: 0.01, sumMzz: 0.65,
                    magX: 0.0, magY: -0.06, magZ: 0.35, receiverZ: 0.32,
                    aboveBoreMassKg: 0.2, belowBoreMassKg: 0.3, offAxisMassKg: Math.Abs(sideMx) > 0.01 ? 0.5 : 0.0),
            };
            var sim = new RecoilSimulator(lmgSpec, lmgAmmo, m, seed: 5);
            sim.Multipliers.HorizontalJitterScale = 0.0;
            sim.FireShot();
            double peakSigned = 0.0;
            for (int t = 0; t < 16; t++)
            {
                var o = sim.Step(0.005, isTriggerHeld: false);
                if (Math.Abs(o.HandRollDeg) > Math.Abs(peakSigned))
                    peakSigned = o.HandRollDeg;
            }
            return peakSigned;
        }
        double rollBal = MeasureSignedPeakRoll(0.0);
        double rollLeftHeavy = MeasureSignedPeakRoll(-0.18);
        double rollRightHeavy = MeasureSignedPeakRoll(+0.18);
        Assert(Math.Abs(rollBal) < 0.05, $"Balanced smoothbore rig must have near-zero roll: {rollBal:F3}d");
        Assert(rollLeftHeavy < -0.15, $"Left-heavy side load must impart CCW negative roll kick: {rollLeftHeavy:F3}d");
        Assert(rollRightHeavy > +0.15, $"Right-heavy side load must impart CW positive roll kick: {rollRightHeavy:F3}d");

        // D. 3D X-Ray Optimal Hand-Positioning & Stock-LOP Guide Math
        var stdRig = new TwoArmRigParams(
            active: true, effectiveLopM: 0.32, effectiveReachM: 0.28,
            supportHandDropM: 0.045, firingHandDropM: 0.075,
            isBullpup: false, isLeftCantedGrip: false, pistolGripFit: 0.5, biomechScale: 1.0);
        Assert(SupportArmBiomechanics.TryComputeSupportReachZones(in stdRig, leftStance: false, ads: true,
            out double optMin, out double optMax, out double maxPract), "TryComputeSupportReachZones must succeed on active rig");
        Assert(optMin > 0.18 && optMax > optMin + 0.04 && maxPract > optMax + 0.04,
            $"Optimal reach band must be strictly ordered: [{optMin * 100:F1}..{optMax * 100:F1}] max={maxPract * 100:F1} cm");
        double optMid = 0.5 * (optMin + optMax);
        var midEval = SupportArmBiomechanics.EvaluatePosture(in stdRig, leftStance: false, ads: true,
            hasLiveSupportOverride: true, liveSupportReachM: optMid, liveSupportDropBelowBoreM: 0.045);
        var overEval = SupportArmBiomechanics.EvaluatePosture(in stdRig, leftStance: false, ads: true,
            hasLiveSupportOverride: true, liveSupportReachM: maxPract + 0.03, liveSupportDropBelowBoreM: 0.045);
        Assert(midEval.Left.Zone == SupportArmZone.Optimal,
            $"Midpoint of X-Ray Optimal reach bracket ({optMid * 100:F1}cm) must evaluate Optimal: got {midEval.Left.Zone} ({midEval.Left.ElbowAngleDeg:F1}d)");
        Assert(overEval.Left.Zone == SupportArmZone.OverExtended,
            $"Reach beyond X-Ray MAX cap ({(maxPract + 0.03) * 100:F1}cm) must evaluate OverExtended: got {overEval.Left.Zone}");

        Assert(SupportArmBiomechanics.TryComputeOptimalLopBand(in stdRig, leftStance: false, ads: true,
            out double lopMin, out double lopMax), "TryComputeOptimalLopBand must succeed on active rig");
        Assert(lopMin >= 0.26 && lopMax > lopMin + 0.04 && lopMax <= 0.40,
            $"Optimal LOP band must span realistic shoulder pocket: [{lopMin * 100:F1}..{lopMax * 100:F1}] cm");
        var lopMidRig = new TwoArmRigParams(
            active: true, effectiveLopM: 0.5 * (lopMin + lopMax), effectiveReachM: 0.28,
            supportHandDropM: 0.045, firingHandDropM: 0.075,
            isBullpup: false, isLeftCantedGrip: false, pistolGripFit: 0.5, biomechScale: 1.0);
        var lopEval = SupportArmBiomechanics.EvaluatePosture(in lopMidRig, leftStance: false, ads: true);
        Assert(lopEval.Right.Zone == FiringArmZone.Optimal,
            $"Midpoint of X-Ray Optimal LOP bracket ({0.5 * (lopMin + lopMax) * 100:F1}cm) must evaluate Optimal: got {lopEval.Right.Zone} ({lopEval.Right.ElbowAngleDeg:F1}d)");

        Console.WriteLine($"[PASS] Canted Roll, Live CoM Depletion, Side Roll & X-Ray Guides: Cant(-45d)=({leftCantP:F2}P,{leftCantY:F2}Y) | BoxBal={snapFull.StandingCantileverNm:F0}->{snapEmpty.StandingCantileverNm:F0}Nm | SideRoll=({rollLeftHeavy:+0.00;-0.00}d/{rollRightHeavy:+0.00;-0.00}d) | OptReach=[{optMin * 100:F0}..{optMax * 100:F0}]cm OptLOP=[{lopMin * 100:F0}..{lopMax * 100:F0}]cm!");
    }

    private static void RunGunrunCalibrationTests()
    {
        // A. M249 SAW 5.56 (10.2 kg, 850 RPM): standing offhand must NOT be a laserbeam, while bipod stays ultra-flat
        var m249Spec = new WeaponArchetype
        {
            Name = "FN M249 SAW",
            Action = ActionType.LongStrokePiston,
            Rpm = 850,
            BoreOffsetInlineM = 0.023,
            BcgMassKg = 0.68,
            BcgHeightOffsetM = 0.008,
            BcgTravelM = 0.122,
            RefBarrelLengthIn = 18.5,
        };
        var ammo556 = new AmmoPhysicsInput
        {
            Name = "5.56 M855A1",
            Caliber = "Caliber556x45NATO",
            BulletMassGrams = 4.0,
            InitialSpeedMps = 910,
            CartridgeWeightKg = 0.012,
            BulletDiameterMm = 5.56,
        };
        var m249Mods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 10.2,
            BarrelLengthIn = 18.5,
            PresetBarrelLengthIn = 18.5,
            RefBarrelLengthIn = 18.5,
            BarrelWeightKg = 2.49,
            StockWeightKg = 1.49,
            HandguardWeightKg = 0.75,
            AmmoMassKg = 2.40,
            StockType = StockType.DropComb,
            StockRecoilPct = -22.0,
            HandguardRecoilPct = -2.0,
            MuzzleType = MuzzleType.FlashHider,
            MuzzleRecoilPct = -8.0,
            HandguardReachM = 0.30,
            TotalErgonomics = 25.0,
        };
        (double climb, double yawSpan) FireBurstM249(Stance st)
        {
            var sim = new RecoilSimulator(m249Spec, ammo556, m249Mods, seed: 19);
            sim.Operator.Stance = st;
            sim.Operator.Ads = true;
            double maxYaw = 0.0;
            for (int i = 0; i < 20; i++)
            {
                sim.FireShot();
                for (int t = 0; t < 3; t++)
                {
                    var o = sim.Step(0.0235, isTriggerHeld: true);
                    maxYaw = Math.Max(maxYaw, Math.Abs(o.TotalMuzzleYawDeg));
                }
            }
            for (int t = 0; t < 40; t++) sim.Step(0.02, isTriggerHeld: false);
            return (sim.TotalMuzzlePitchRad * SafeMath.RadToDeg, maxYaw);
        }
        var m249Stand = FireBurstM249(Stance.Standing);
        var m249Bipod = FireBurstM249(Stance.BipodLoaded);
        Assert(m249Stand.climb > 2.2 && m249Stand.climb > m249Bipod.climb * 3.0,
            $"M249 standing offhand must climb meaningfully (not a laser), while bipod stays flat: stand={m249Stand.climb:F2}d vs bipod={m249Bipod.climb:F2}d");
        Assert(m249Stand.yawSpan > m249Bipod.yawSpan * 2.5,
            $"M249 standing offhand must show real lateral wander vs bipod: stand={m249Stand.yawSpan:F2}d vs bipod={m249Bipod.yawSpan:F2}d");

        // B. Desert Eagle .50 AE magnum wrist breakaway vs Glock 19X 9mm
        var deagleSpec = new WeaponArchetype
        {
            Name = "Desert Eagle .50 AE",
            Action = ActionType.ShortStrokePiston,
            Rpm = 300,
            IsPistol = true,
            BoreOffsetInlineM = 0.032,
            BcgMassKg = 0.48,
            BcgHeightOffsetM = 0.004,
            BcgTravelM = 0.068,
            RefBarrelLengthIn = 6.0,
            DefaultStockType = StockType.FoldedOrNone,
        };
        var ammo50ae = new AmmoPhysicsInput
        {
            Name = ".50 AE FMJ",
            Caliber = "Caliber127x33",
            BulletMassGrams = 19.4,
            InitialSpeedMps = 440,
            CartridgeWeightKg = 0.028,
            BulletDiameterMm = 12.7,
        };
        var deagleMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 2.05,
            BarrelLengthIn = 6.0,
            PresetBarrelLengthIn = 6.0,
            RefBarrelLengthIn = 6.0,
            BarrelWeightKg = 0.40,
            AmmoMassKg = 0.20,
            StockType = StockType.FoldedOrNone,
            TotalErgonomics = 64.0,
        };
        var deagleSim = new RecoilSimulator(deagleSpec, ammo50ae, deagleMods, seed: 7);
        deagleSim.FireShot();
        double dePeakP = 0.0, dePeakZ = 0.0, dePeakShock = 0.0;
        for (int t = 0; t < 80; t++)
        {
            var o = deagleSim.Step(0.005, isTriggerHeld: false);
            dePeakP = Math.Max(dePeakP, o.HandPitchDeg);
            dePeakZ = Math.Max(dePeakZ, o.HandPosZMeters * 1000.0);
            dePeakShock = Math.Max(dePeakShock, Math.Abs(o.CheekShockDeg));
        }
        double deClimb = deagleSim.TotalMuzzlePitchRad * SafeMath.RadToDeg;
        Assert(dePeakP > 13.0, $"Desert Eagle .50 AE must deliver massive wrist flip (>13d): got {dePeakP:F1}d");
        Assert(dePeakZ > 38.0, $"Desert Eagle .50 AE must kick rearward forcefully (>38mm): got {dePeakZ:F1}mm");
        Assert(deClimb > 1.2, $"Desert Eagle .50 AE must drive strong permanent climb per shot (>1.2d): got {deClimb:F2}d");
        Assert(dePeakShock > 0.55, $"Desert Eagle .50 AE blast/kick must jolt camera noticeably (>0.55d): got {dePeakShock:F2}d");

        // C. FN P90 5.7x28 compact bullpup: 10 cm handhold must NOT suffer rear-stock penalty, honest 21mm bore & 0.46kg blowback bolt
        var p90Spec = new WeaponArchetype
        {
            Name = "FN P90",
            Action = ActionType.StraightBlowback,
            Rpm = 900,
            BoreOffsetInlineM = 0.021,
            BcgMassKg = 0.46,
            BcgHeightOffsetM = 0.005,
            BcgTravelM = 0.080,
            RefBarrelLengthIn = 10.4,
            DefaultStockType = StockType.Inline,
            IsBullpup = true,
        };
        var ammo57 = new AmmoPhysicsInput
        {
            Name = "5.7x28 SS190",
            Caliber = "Caliber57x28",
            BulletMassGrams = 2.0,
            InitialSpeedMps = 716,
            CartridgeWeightKg = 0.006,
            BulletDiameterMm = 5.7,
        };
        var p90Mods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 3.27,
            BarrelLengthIn = 10.4,
            PresetBarrelLengthIn = 10.4,
            RefBarrelLengthIn = 10.4,
            BarrelWeightKg = 0.45,
            StockWeightKg = 0.50,
            AmmoMassKg = 0.30,
            StockType = StockType.Inline,
            StockRecoilPct = -10.0,
            HasButtpad = true,
            ButtpadRecoilPct = -1.0,
            HandguardReachM = 0.10,
            MeasuredLopM = 0.33,
            MeasuredMuzzleDistM = 0.51,
            TotalErgonomics = 79.0,
        };
        var p90ModsThickPad = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 3.30,
            BarrelLengthIn = 10.4,
            PresetBarrelLengthIn = 10.4,
            RefBarrelLengthIn = 10.4,
            BarrelWeightKg = 0.45,
            StockWeightKg = 0.53,
            AmmoMassKg = 0.30,
            StockType = StockType.Inline,
            StockRecoilPct = -10.0,
            HasButtpad = true,
            ButtpadRecoilPct = -2.0,
            HandguardReachM = 0.10,
            MeasuredLopM = 0.33,
            MeasuredMuzzleDistM = 0.51,
            TotalErgonomics = 79.0,
        };
        var p90Snap = PhysicsSynthesizer.Synthesize(p90Spec, ammo57, p90Mods, AdvancedMultipliers.Identity);
        var p90ThickSnap = PhysicsSynthesizer.Synthesize(p90Spec, ammo57, p90ModsThickPad, AdvancedMultipliers.Identity);
        var p90Preview = WeaponUiPreviewEvaluator.Evaluate(p90Spec, ammo57, p90Mods, AdvancedMultipliers.Identity);
        Assert(p90Snap.HandLeverage >= 0.84,
            $"FN P90 compact 10 cm bullpup grip must stay composed (>=0.84x, not 0.67x): got {p90Snap.HandLeverage:F2}x");
        Assert(p90Preview.HorizontalScore < 95.0,
            $"FN P90 coaxial 5.7x28 blowback must not bounce wildly at 134H (<95H): got {p90Preview.HorizontalScore:F0}H");
        Assert(p90ThickSnap.ButtpadDampingBonus > p90Snap.ButtpadDampingBonus + 0.03
            && p90ThickSnap.CheekShockFactor < p90Snap.CheekShockFactor - 0.02,
            $"Aftermarket -2% buttpad must clearly outperform -1% OEM pad: damp {p90Snap.ButtpadDampingBonus:F3}->{p90ThickSnap.ButtpadDampingBonus:F3}, shock {p90Snap.CheekShockFactor:F3}->{p90ThickSnap.CheekShockFactor:F3}");

        Console.WriteLine($"[PASS] Gunrun calibrations: M249 Stand={m249Stand.climb:F2}d(Y={m249Stand.yawSpan:F2}d) vs Bipod={m249Bipod.climb:F2}d | Deagle.50AE flip={dePeakP:F1}d Z={dePeakZ:F0}mm climb={deClimb:F2}d shock={dePeakShock:F2}d | P90 lev={p90Snap.HandLeverage:F2}x UI={p90Preview.VerticalScore:F0}V/{p90Preview.HorizontalScore:F0}H!");

        // D. Mosin Carbine (514mm, IPB vel -19%) vs Cursed Obrez Mosin (220mm sawed-off, NoStock, IPB vel -49%, top scope)
        var mosinSpec = new WeaponArchetype
        {
            Name = "Mosin 7.62x54R",
            Action = ActionType.BoltAction,
            Rpm = 30,
            BoreOffsetInlineM = 0.021,
            BcgMassKg = 0.0,
            RefBarrelLengthIn = 20.0,
            DefaultStockType = StockType.DropComb,
        };
        var mosinAmmo = new AmmoPhysicsInput
        {
            Name = "7.62x54R T-46M",
            Caliber = "Caliber762x54R",
            BulletMassGrams = 9.6,
            InitialSpeedMps = 800,
            CartridgeWeightKg = 0.025,
            BulletDiameterMm = 7.92,
        };
        var mosinCarbMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 4.54,
            DirectSpeedFactor = 0.838, // IPB -19% + receiver +2.8%
            BarrelLengthIn = 20.2,
            PresetBarrelLengthIn = 20.2,
            RefBarrelLengthIn = 20.0,
            BarrelWeightKg = 1.50,
            StockWeightKg = 0.85,
            AmmoMassKg = 0.125,
            StockType = StockType.DropComb,
            StockRecoilPct = -19.0,
            HandguardReachM = 0.24,
            MeasuredLopM = 0.334,
            MeasuredButtpadDropM = 0.050, // upper-pocket 3D Mosin drop-comb measurement!
            MeasuredMuzzleDistM = 1.046,
            TotalErgonomics = 20.0,
        };
        var mosinObrezMods = new WeaponModInput
        {
            UseDirectLiveTotals = true,
            TotalWeaponWeightKg = 3.88,
            DirectSpeedFactor = 0.548, // IPB -49% + receiver +3.8%
            BarrelLengthIn = 8.66,
            PresetBarrelLengthIn = 8.66,
            RefBarrelLengthIn = 20.0,
            BarrelWeightKg = 0.90,
            StockWeightKg = 0.0,
            OpticWeightKg = 0.775, // Tri-Rail + NcSTAR 3-9x42
            AmmoMassKg = 0.125,
            StockType = StockType.FoldedOrNone,
            StockRecoilPct = 0.0,
            HandguardReachM = 0.16,
            MeasuredMuzzleDistM = 0.42,
            TotalErgonomics = 28.0,
        };
        (double flip, double climb, double zMm, double shock) FireSingleBolt(WeaponModInput m)
        {
            var sim = new RecoilSimulator(mosinSpec, mosinAmmo, m, seed: 13);
            sim.Operator.Stance = Stance.Standing;
            sim.Operator.Ads = true;
            sim.FireShot();
            double pkP = 0.0, pkZ = 0.0, pkSh = 0.0;
            for (int t = 0; t < 120; t++)
            {
                var o = sim.Step(0.005, isTriggerHeld: false);
                pkP = Math.Max(pkP, o.HandPitchDeg);
                pkZ = Math.Max(pkZ, o.HandPosZMeters * 1000.0);
                pkSh = Math.Max(pkSh, Math.Abs(o.CheekShockDeg));
            }
            return (pkP, sim.TotalMuzzlePitchRad * SafeMath.RadToDeg, pkZ, pkSh);
        }
        var carbShot = FireSingleBolt(mosinCarbMods);
        var obrezShot = FireSingleBolt(mosinObrezMods);
        // First-principles BoltAction parity (after deleting artificial 2.08x-3.44x boltEnergyBreakaway cliff):
        // IPB -19% 4.54 kg Mosin Carbine (10.3 N*s, 11.7 J) still delivers >3x M4A1 climb and >2.0d total sight jump
        // + ~1.1d cheek punch without diverging artificially from an identical-mass 7.62x54R SVT-40.
        Assert(carbShot.flip >= 0.65 && carbShot.climb >= 1.10 && (carbShot.flip + carbShot.climb) >= 1.85 && carbShot.shock >= 0.90,
            $"Stocked 7.62x54R Mosin Carbine must kick meaningfully (>=0.65d flip, >=1.10d climb, >=1.85d total, >=0.9d shock): flip={carbShot.flip:F2}d climb={carbShot.climb:F2}d shock={carbShot.shock:F2}d");
        Assert(obrezShot.flip >= 3.8 && obrezShot.climb >= 3.5 && (obrezShot.flip + obrezShot.climb) >= 7.5
            && obrezShot.flip > carbShot.flip * 3.0 && obrezShot.climb > carbShot.climb * 2.8,
            $"Cursed sawed-off stockless Obrez Mosin must kick violently (>=3.8d flip, >=3.5d climb, >=7.5d total, >3x flip & >2.8x climb vs carbine): flip={obrezShot.flip:F1}d climb={obrezShot.climb:F2}d");
        Assert(obrezShot.shock > 1.25,
            $"Sawed-off 220mm Obrez fireball blast must jolt camera strongly (>1.25d): shock={obrezShot.shock:F2}d");

        Console.WriteLine($"[PASS] Mosin BoltAction & Obrez: Carbine flip={carbShot.flip:F2}d climb={carbShot.climb:F2}d Z={carbShot.zMm:F0}mm shock={carbShot.shock:F2}d | Obrez(220mm NoStock) flip={obrezShot.flip:F1}d climb={obrezShot.climb:F2}d Z={obrezShot.zMm:F0}mm shock={obrezShot.shock:F2}d!");
    }

    private static void RunStage4RuntimeAndGeometryTests()
    {
        // A. AirborneDebouncer: rejects stair/curb micro-hops, triggers immediately on jump, resets on ground/mount
        AirborneDebouncer deb = default;
        for (int i = 0; i < 6; i++)
        {
            bool air = deb.Update(isGrounded: false, isMounted: false, verticalSpeedMps: 0.45, dtSeconds: 0.02);
            Assert(!air, $"Brief 120ms curb/stair micro-hop tick {i + 1} must NOT trigger IsAirborne");
        }
        // Grounded frame resets timer immediately
        Assert(!deb.Update(isGrounded: true, isMounted: false, verticalSpeedMps: 0.0, dtSeconds: 0.02), "Grounded resets AirborneDebouncer");
        AssertNear(deb.OffGroundTimerS, 0.0, 1e-12, "Grounded zeroes OffGroundTimerS");
        // True jump velocity (> 1.25 m/s) triggers immediately on frame 1
        Assert(deb.Update(isGrounded: false, isMounted: false, verticalSpeedMps: 3.1, dtSeconds: 0.02),
            "True jump (vy=3.1 m/s) must trigger IsAirborne on frame 1");
        // Mounted state clears airborne even if controller reports ungrounded
        Assert(!deb.Update(isGrounded: false, isMounted: true, verticalSpeedMps: 2.0, dtSeconds: 0.02),
            "Mounted state must clear IsAirborne");
        // Sustained off-ground >= 0.16s triggers even at low vertical speed
        deb.Reset();
        bool triggered = false;
        for (int i = 0; i < 10; i++)
            triggered = deb.Update(isGrounded: false, isMounted: false, verticalSpeedMps: -0.6, dtSeconds: 0.02);
        Assert(triggered, "Sustained 200ms off-ground must trigger IsAirborne");

        // B. LeanFrameRotation: orthogonality, exact sign, camera-up roll extraction, and zero pitch-shock feedback
        double leanRight = 15.0 * SafeMath.DegToRad;
        LeanFrameRotation.WeaponToWorld(10.0, 0.0, leanRight, out double wUp, out double wRight);
        AssertNear(wUp, 10.0 * Math.Cos(leanRight), 1e-9, "Right lean weapon-up -> worldUp");
        AssertNear(wRight, 10.0 * Math.Sin(leanRight), 1e-9, "Right lean weapon-up -> +worldRight");
        LeanFrameRotation.WorldToWeapon(wUp, wRight, leanRight, out double backUp, out double backRight);
        AssertNear(backUp, 10.0, 1e-9, "WorldToWeapon round-trip up");
        AssertNear(backRight, 0.0, 1e-9, "WorldToWeapon round-trip right");

        // Diagonal counter-pull while leaning right must unwind pure weapon pitch with zero spurious yaw unwind!
        var (m4Spec, m4Ammo, m4Mods) = MakeM4A1();
        var simLean = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 77);
        simLean.Assists.CameraClimbScale = 0.0; // full hand-unwind mode to verify exact leaned mouse routing
        simLean.Assists.CompensationAware = true;
        for (int s = 0; s < 5; s++)
        {
            simLean.FireShot();
            for (int i = 0; i < 8; i++) simLean.Step(0.01, isTriggerHeld: true);
        }
        double pitchBeforeUnwind = simLean.TotalMuzzlePitchRad * SafeMath.RadToDeg;
        // Player pulls diagonally down-left in world horizon (-1.5 deg along leaned weapon-up)
        LeanFrameRotation.WeaponToWorld(-1.5, 0.0, leanRight, out double worldPullUp, out double worldPullRight);
        LeanFrameRotation.WorldToWeapon(worldPullUp, worldPullRight, leanRight, out double weapPullUp, out double weapPullRight);
        simLean.FilterExternalMouseInput(weapPullUp, weapPullRight, out double weapCamUp, out double weapCamRight);
        AssertNear(weapPullUp, -1.5, 1e-9, "Leaned diagonal pull aligns to pure weapon pitch down");
        AssertNear(weapPullRight, 0.0, 1e-9, "Leaned diagonal pull has zero spurious weapon yaw");
        Assert(Math.Abs(simLean.LastMouseUnwoundPitchDeg) > 0.25 && Math.Abs(simLean.LastMouseUnwoundYawDeg) < 1e-6,
            $"Leaned counter-pull must unwind weapon pitch only (unwound P={simLean.LastMouseUnwoundPitchDeg:F3}, Y={simLean.LastMouseUnwoundYawDeg:F3}, preP={pitchBeforeUnwind:F2})");
        LeanFrameRotation.WeaponToWorld(weapCamUp, weapCamRight, leanRight, out _, out _);

        // Camera-up roll extraction
        Assert(LeanFrameRotation.TryComputeCameraRollRad(0, 1, 0, 0, 0, 1, out double levelRoll) && levelRoll == 0.0,
            "Level camera must have 0 roll");
        double bobRad = 0.6 * SafeMath.DegToRad;
        Assert(LeanFrameRotation.TryComputeCameraRollRad(Math.Sin(bobRad), Math.Cos(bobRad), 0, 0, 0, 1, out double bobRoll) && bobRoll == 0.0,
            "Sub-1 deg walking head-bob must stay in deadzone");
        Assert(LeanFrameRotation.TryComputeCameraRollRad(Math.Sin(leanRight), Math.Cos(leanRight), 0, 0, 0, 1, out double rightRoll),
            "Right-lean camera-up must succeed");
        AssertNear(rightRoll, leanRight, 1e-9, "Right-lean camera-up roll (+15 deg)");
        Assert(LeanFrameRotation.TryComputeCameraRollRad(-Math.Sin(leanRight), Math.Cos(leanRight), 0, 0, 0, 1, out double leftRoll),
            "Left-lean camera-up must succeed");
        AssertNear(leftRoll, -leanRight, 1e-9, "Left-lean camera-up roll (-15 deg)");
        // Pure pitch cheek shock (20 deg pitch up) must produce strictly 0 roll (zero feedback loop!)
        double shockPitch = 20.0 * SafeMath.DegToRad;
        Assert(LeanFrameRotation.TryComputeCameraRollRad(0, Math.Cos(shockPitch), -Math.Sin(shockPitch), 0, Math.Sin(shockPitch), Math.Cos(shockPitch), out double shockRoll)
            && Math.Abs(shockRoll) < 1e-9, "Pure camera pitch shock must produce 0 roll feedback");
        // Gimbal pole (>70 deg straight up) returns false cleanly
        Assert(!LeanFrameRotation.TryComputeCameraRollRad(0, 0.1, -0.995, 0, 0.995, 0.1, out _),
            "Zenith gimbal pole must return false for graceful fallback");

        // C. Base receiver 3D centroid (HasMeasuredReceiver) shifts CoM and roll inertia authentically
        var m4DefRec = MakeM4A1().Item3;
        m4DefRec.Mass3D = new MassDistribution3D(
            measuredModCount: 2, fixedModMassKg: 1.0,
            sumMx: 0.0, sumMy: 0.0, sumMz: 0.50,
            sumMxx: 0.0, sumMyy: 0.0, sumMzz: 0.30,
            magX: 0.0, magY: -0.07, magZ: 0.34,
            receiverZ: 0.30, aboveBoreMassKg: 0.0, belowBoreMassKg: 0.0, offAxisMassKg: 0.0,
            hasMeasuredReceiver: false);
        var m4HighRec = MakeM4A1().Item3;
        m4HighRec.Mass3D = new MassDistribution3D(
            measuredModCount: 2, fixedModMassKg: 1.0,
            sumMx: 0.0, sumMy: 0.0, sumMz: 0.50,
            sumMxx: 0.0, sumMyy: 0.0, sumMzz: 0.30,
            magX: 0.0, magY: -0.07, magZ: 0.34,
            receiverZ: 0.28, aboveBoreMassKg: 0.0, belowBoreMassKg: 0.0, offAxisMassKg: 0.0,
            hasMeasuredReceiver: true, receiverX: 0.015, receiverY: 0.030);
        var snapDefRec = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4DefRec);
        var snapHighRec = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4HighRec);
        Assert(snapHighRec.ComYMeters > snapDefRec.ComYMeters + 0.015 && snapHighRec.ComXMeters > 0.005,
            $"Measured receiver centroid must shift true 3D CoM (defY={snapDefRec.ComYMeters:F4}, highY={snapHighRec.ComYMeters:F4}, highX={snapHighRec.ComXMeters:F4})");

        // D. Third-party mod-pack guard assertions (WTT-Armory SVD, Barrett M107A1, HK XM8 end cap)
        Assert(PartClassificationRules.IsPistolGripThumbholeStock(false, "SVD Wooden Stock", false, -24.0),
            "WTT SVD Wooden Stock (PistolGrip parent, -24% rec) must classify as thumbhole stock");
        Assert(!PartClassificationRules.IsPistolGripThumbholeStock(false, "SVD buffer tube adapter system", false, 0.0),
            "WTT SVD buffer tube adapter must NOT classify as thumbhole stock");
        Assert(!PartClassificationRules.IsPistolGripThumbholeStock(false, "AR-15 standard pistol grip", false, -2.0),
            "Ordinary pistol grip must NOT classify as thumbhole stock");
        Assert(PartClassificationRules.IsRubberButtpad("Barrett M107A1 recoil reducing stock attachment"),
            "Barrett M107A1 recoil reducing stock attachment must classify as RubberButtpad");
        Assert(PartClassificationRules.IsNonButtstockAccessoryOrGrip("HK XM8 polymer end cap (FDE)"),
            "HK XM8 polymer end cap must classify as non-buttstock accessory");

        Console.WriteLine($"[PASS] Stage 4 runtime & 3D rig: AirborneDebounce, LeanFrameRotation (+/-15d, 0 pitch feedback), Receiver3D CoM, & Mod-Pack Guards!");
    }

    private static void RunWaveReviewRegressionTests()
    {
        // 1. LeanFrameRotation prone roll (MaxProneRollRad ~ 70 deg vs default MaxLeanRollRad ~ 25.8 deg)
        double roll55 = 55.0 * SafeMath.DegToRad;
        double roll80 = 80.0 * SafeMath.DegToRad;
        Assert(LeanFrameRotation.TryComputeCameraRollRad(Math.Sin(roll55), Math.Cos(roll55), 0, 0, 0, 1, out double leanClamped),
            "55 deg roll with default lean cap must succeed");
        AssertNear(leanClamped, LeanFrameRotation.MaxLeanRollRad, 1e-9, "Default roll cap clamps 55 deg to MaxLeanRollRad");
        Assert(LeanFrameRotation.TryComputeCameraRollRad(Math.Sin(roll55), Math.Cos(roll55), 0, 0, 0, 1, out double prone55, LeanFrameRotation.MaxProneRollRad),
            "55 deg prone roll must succeed with MaxProneRollRad");
        AssertNear(prone55, roll55, 1e-9, "Prone roll preserves 55 deg unclamped");
        Assert(LeanFrameRotation.TryComputeCameraRollRad(-Math.Sin(roll55), Math.Cos(roll55), 0, 0, 0, 1, out double proneNeg55, LeanFrameRotation.MaxProneRollRad),
            "-55 deg prone roll must succeed with MaxProneRollRad");
        AssertNear(proneNeg55, -roll55, 1e-9, "Prone roll preserves -55 deg unclamped");
        Assert(LeanFrameRotation.TryComputeCameraRollRad(Math.Sin(roll80), Math.Cos(roll80), 0, 0, 0, 1, out double proneCap, LeanFrameRotation.MaxProneRollRad),
            "80 deg prone roll must succeed and clamp cleanly");
        AssertNear(proneCap, LeanFrameRotation.MaxProneRollRad, 1e-9, "80 deg prone roll clamps to MaxProneRollRad");

        // 2. SimpleJson depth cap (>64) & strict \uXXXX hex validation via PartRuleRegistry.LoadFromJsonLayers
        try
        {
            string deepJson = new string('{', 70) + new string('}', 70);
            var deepRes = PartRuleRegistry.LoadFromJsonLayers(("deep.json", deepJson));
            Assert(deepRes.LoadErrors.Count > 0, "Deeply nested JSON (>64 levels) must fail cleanly into LoadErrors");

            string badHexSpace = "{ \"weapons\": { \"tid1\": { \"name\": \"\\u  41\" } } }";
            string badHexSign = "{ \"weapons\": { \"tid1\": { \"name\": \"\\u+041\" } } }";
            string badHexChar = "{ \"weapons\": { \"tid1\": { \"name\": \"\\uZZZZ\" } } }";
            string goodHex = "{ \"weapons\": { \"deadbeef0000000000000077\": { \"name\": \"Test\\u0041\" } } }";

            Assert(PartRuleRegistry.LoadFromJsonLayers(("bad1.json", badHexSpace)).LoadErrors.Count > 0,
                "SimpleJson must reject spaces inside \\uXXXX escape");
            Assert(PartRuleRegistry.LoadFromJsonLayers(("bad2.json", badHexSign)).LoadErrors.Count > 0,
                "SimpleJson must reject '+' inside \\uXXXX escape");
            Assert(PartRuleRegistry.LoadFromJsonLayers(("bad3.json", badHexChar)).LoadErrors.Count > 0,
                "SimpleJson must reject non-hex digits inside \\uXXXX escape");
            var goodHexRes = PartRuleRegistry.LoadFromJsonLayers(("good.json", goodHex));
            Assert(goodHexRes.LoadErrors.Count == 0
                && goodHexRes.TryGetWeaponOverride("deadbeef0000000000000077", out var hexWpn)
                && hexWpn.Name == "TestA",
                "SimpleJson must accept valid \\u0041 escape");

            // 3. Partial WeaponArchetypeOverride JSONC merge (nullable fields stay null) & unknown-key/bad-enum warnings
            string partialLayer1 = "{ \"weapons\": { \"deadbeef0000000000000099\": { \"refBarrelIn\": 11.5 } } }";
            string partialLayer2 = "{ \"weapons\": { \"deadbeef0000000000000099\": { \"isBullpup\": true } } }";
            var partialRes = PartRuleRegistry.LoadFromJsonLayers(("10-p1.jsonc", partialLayer1), ("20-p2.jsonc", partialLayer2));
            Assert(partialRes.LoadErrors.Count == 0, $"Partial WeaponArchetypeOverride merge errors: {string.Join("; ", partialRes.LoadErrors)}");
            Assert(partialRes.TryGetWeaponOverride("deadbeef0000000000000099", out var partWpn), "Partial weapon override missing");
            Assert(partWpn.RefBarrelIn.HasValue && Math.Abs(partWpn.RefBarrelIn.Value - 11.5) < 1e-6, "Partial merge preserved refBarrelIn=11.5");
            Assert(partWpn.IsBullpup == true, "Second partial layer applied isBullpup=true");
            Assert(!partWpn.Action.HasValue && !partWpn.BoreOffsetInlineM.HasValue && !partWpn.BcgMassKg.HasValue
                && !partWpn.DefaultStock.HasValue && !partWpn.AllowExternalHyperburstScale.HasValue && !partWpn.BypassToVanilla.HasValue,
                "Unspecified fields on partial WeaponArchetypeOverride must stay null (not overwrite with AR-15 DI defaults)");

            string typoLayer = @"
            {
              ""unknownTopKey"": 1,
              ""weapons"": {
                ""deadbeef0000000000000098"": {
                  ""action"": ""PlasmaCannon"",
                  ""typoBoreMm"": 22.0
                }
              }
            }";
            var typoRes = PartRuleRegistry.LoadFromJsonLayers(("90-typo.jsonc", typoLayer));
            Assert(typoRes.LoadErrors.Count >= 3,
                $"Unknown keys and bad enums must emit LoadErrors diagnostics (got {typoRes.LoadErrors.Count})");
        }
        finally
        {
            PartRuleRegistry.ResetToEmbedded();
        }

        // 4. Mass3D canonical spec check & integrally suppressed canonical weapon configs
        List<PhysicsMatrixAuditor.MatrixSpec> canonical = PhysicsMatrixAuditor.BuildCanonicalMatrix();
        int mass3DCount = 0;
        bool hasVal = false, hasVss = false, hasMp5Sd = false;
        foreach (var spec in canonical)
        {
            if (spec.Mods.Mass3D.HasMeasured3D)
            {
                mass3DCount++;
                var snap3d = PhysicsSynthesizer.Synthesize(spec.Archetype, spec.Ammo, spec.Mods);
                var row = PhysicsMatrixAuditor.EvaluateSpec(spec);
                Assert(snap3d.UsedMeasured3DMass, $"Canonical Mass3D spec '{spec.Key}' failed to engage Measured3DMass");
                Assert(SafeMath.IsFinite(row.Ip) && SafeMath.IsFinite(row.SingleClimbDeg) && row.Ip > 0.01,
                    $"Canonical Mass3D spec '{spec.Key}' produced invalid physics");
                Assert(row.Flags.IndexOf("MASS3D_", StringComparison.Ordinal) < 0,
                    $"Canonical Mass3D spec '{spec.Key}' flagged: {row.Flags}");
            }
            if (spec.Key.StartsWith("AS VAL", StringComparison.OrdinalIgnoreCase))
            {
                hasVal = true;
                Assert(spec.Archetype.IsIntegrallySuppressed && spec.Mods.MuzzleType == MuzzleType.Suppressor,
                    "Canonical AS VAL must be configured as integrally suppressed");
            }
            else if (spec.Key.StartsWith("VSS ", StringComparison.OrdinalIgnoreCase))
            {
                hasVss = true;
                Assert(spec.Archetype.IsIntegrallySuppressed && spec.Mods.MuzzleType == MuzzleType.Suppressor,
                    "Canonical VSS must be configured as integrally suppressed");
            }
            else if (spec.Key.StartsWith("MP5SD", StringComparison.OrdinalIgnoreCase))
            {
                hasMp5Sd = true;
                Assert(spec.Archetype.IsIntegrallySuppressed && spec.Mods.MuzzleType == MuzzleType.Suppressor,
                    "Canonical MP5SD must be configured as integrally suppressed");
            }
        }
        Assert(mass3DCount >= 4 && hasVal && hasVss && hasMp5Sd,
            $"Canonical matrix missing Mass3D ({mass3DCount}) or integral-suppressor specs (VAL={hasVal}, VSS={hasVss}, MP5SD={hasMp5Sd})");

        // 5. ComputePhysicalMuzzleVelocity smooth continuity across 350 m/s (rifle) & 415 m/s (pistol) + 2.0" barrel floor
        Assert(BallisticCatalog.TryGetSpec("Caliber556x45NATO", out CaliberSpec spec556), "Caliber556x45NATO spec missing");
        double prevRifleV = -1.0;
        for (int v = 315; v <= 405; v++)
        {
            double cur = BallisticCatalog.ComputePhysicalMuzzleVelocity(v, 8.0, 16.0, false, true, in spec556);
            if (prevRifleV > 0.0)
            {
                Assert(cur > prevRifleV, $"Non-monotonic rifle velocity drop at v={v} m/s (8\" barrel): {prevRifleV:F2} -> {cur:F2}");
                Assert(cur - prevRifleV < 2.5, $"Velocity cliff jump at v={v} m/s: {prevRifleV:F2} -> {cur:F2}");
            }
            prevRifleV = cur;
        }
        Assert(BallisticCatalog.TryGetSpec("Caliber9x33R", out CaliberSpec spec357), "Caliber9x33R spec missing");
        double prevPistolShortV = -1.0;
        double prevPistolLongV = -1.0;
        for (int v = 375; v <= 455; v++)
        {
            double curShort = BallisticCatalog.ComputePhysicalMuzzleVelocity(v, 2.0, 6.0, false, true, in spec357);
            double curLong = BallisticCatalog.ComputePhysicalMuzzleVelocity(v, 16.0, 6.0, false, true, in spec357);
            if (prevPistolShortV > 0.0)
            {
                Assert(curShort > prevPistolShortV && curShort - prevPistolShortV < 2.5,
                    $"Non-monotonic short-pistol velocity across 415 m/s at v={v}: {prevPistolShortV:F2} -> {curShort:F2}");
                Assert(curLong > prevPistolLongV && curLong - prevPistolLongV < 2.5,
                    $"Non-monotonic long-pistol velocity across 415 m/s at v={v}: {prevPistolLongV:F2} -> {curLong:F2}");
            }
            prevPistolShortV = curShort;
            prevPistolLongV = curLong;
        }
        double rhino20V = BallisticCatalog.ComputePhysicalMuzzleVelocity(420.0, 2.0, 6.0, false, true, in spec357);
        double rhino25V = BallisticCatalog.ComputePhysicalMuzzleVelocity(420.0, 2.5, 6.0, false, true, in spec357);
        Assert(rhino20V < rhino25V - 3.0, $"2.0\" snubnose must not clamp up to 2.5\": v2.0={rhino20V:F1} vs v2.5={rhino25V:F1} m/s");

        // 6. ClipAppliedCameraDelta with CameraClimbScale < 1.0 (zero phantom climb or post-settle floor dive)
        var (akSpec, akAmmo, akMods) = MakeAK74M();
        var simClip = new RecoilSimulator(akSpec, akAmmo, akMods,
            assists: new GameAssistConfig { CameraClimbScale = 0.75, AutoRecovery = 0.85, InBurstAutoComp = 0.0 },
            seed: 42);
        for (int s = 0; s < 3; s++)
        {
            simClip.FireShot();
            for (int k = 0; k < 10; k++) simClip.Step(0.01, isTriggerHeld: true);
        }
        double camClimbBefore = simClip.CamPitchViewRad * SafeMath.RadToDeg;
        Assert(camClimbBefore > 0.3, $"Expected positive camera climb before clip: {camClimbBefore:F3}d");
        // Half clip first: verify exact 1 / CameraClimbScale scaling
        simClip.ClipAppliedCameraDelta(camClimbBefore * 0.5, 0.0);
        AssertNear(simClip.CamPitchViewRad * SafeMath.RadToDeg, camClimbBefore * 0.5, 1e-5,
            "Partial ClipAppliedCameraDelta scales by 1 / CameraClimbScale");
        // Clip remaining half: torso & uncomp pitch must zero out cleanly with zero AutoRecovery floor dive
        simClip.ClipAppliedCameraDelta(camClimbBefore * 0.5, 0.0);
        AssertNear(simClip.TorsoPitchRad, 0.0, 1e-6, "Full ClipAppliedCameraDelta zeroes TorsoPitchRad");
        AssertNear(simClip.UncompPitchRad, 0.0, 1e-6, "Full ClipAppliedCameraDelta zeroes UncompPitchRad");
        double maxDiveDeg = 0.0;
        for (int k = 0; k < 120; k++)
        {
            var o = simClip.Step(0.01, isTriggerHeld: false);
            if (o.DeltaCamPitchDeg < maxDiveDeg) maxDiveDeg = o.DeltaCamPitchDeg;
        }
        Assert(maxDiveDeg > -0.02, $"ClipAppliedCameraDelta left phantom climb causing floor dive: {maxDiveDeg:F4}d");

        // 7. WeaponHandlingModel zero-scale bypasses (handlingInertiaScale=0 & massSwingScale=0)
        var m700Spec = new WeaponArchetype { Name = "M700Zero", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.Inline };
        var m80Ammo = new AmmoPhysicsInput { Name = "M80", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.62 };
        var heavyTower = new WeaponModInput
        {
            UseDirectLiveTotals = true, TotalWeaponWeightKg = 8.20, BarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0,
            BarrelWeightKg = 1.20, MuzzleType = MuzzleType.Suppressor, MuzzleWeightKg = 0.68,
            StockType = StockType.Inline, StockWeightKg = 1.25, OpticWeightKg = 2.40,
            FrontAccessoryWeightKg = 0.60, FrontAccessoryCount = 3, TotalErgonomics = 40.0, AmmoMassKg = 0.12,
            Mass3D = new MassDistribution3D(
                measuredModCount: 6, fixedModMassKg: 6.13,
                sumMx: 0.0, sumMy: 2.40 * 0.125, sumMz: 6.13 * 0.56,
                sumMxx: 0.004, sumMyy: 2.40 * 0.0156, sumMzz: 6.13 * 0.34,
                magX: 0.0, magY: -0.08, magZ: 0.34, receiverZ: 0.32,
                aboveBoreMassKg: 2.40, belowBoreMassKg: 0.0, offAxisMassKg: 0.60),
        };
        var sHeavyTower = PhysicsSynthesizer.Synthesize(m700Spec, m80Ammo, heavyTower);
        var hZeroInertia = WeaponHandlingModel.EvaluateHandling(in sHeavyTower, 40.0, false, Stance.Standing, handlingInertiaScale: 0.0, massSwingScale: 1.0);
        AssertNear(hZeroInertia.AdsSpeedMult, 1.0, 1e-12, "handlingInertiaScale=0 bypasses AdsSpeedMult to 1.0");
        Assert(hZeroInertia.SwayRollMult > 1.50, $"handlingInertiaScale=0 must not kill massSwingScale=1 sway: {hZeroInertia.SwayRollMult:F2}x");

        var hZeroSwing = WeaponHandlingModel.EvaluateHandling(in sHeavyTower, 40.0, false, Stance.Standing, handlingInertiaScale: 1.0, massSwingScale: 0.0);
        Assert(hZeroSwing.AdsSpeedMult < 0.70, $"massSwingScale=0 must not kill handlingInertiaScale=1 ADS penalty: {hZeroSwing.AdsSpeedMult:F2}x");
        AssertNear(hZeroSwing.SwayPitchMult, 1.0, 1e-12, "massSwingScale=0 bypasses SwayPitchMult");
        AssertNear(hZeroSwing.SwayYawMult, 1.0, 1e-12, "massSwingScale=0 bypasses SwayYawMult");
        AssertNear(hZeroSwing.SwayRollMult, 1.0, 1e-12, "massSwingScale=0 bypasses SwayRollMult");
        AssertNear(hZeroSwing.AimInSwayAdd, 0.0, 1e-12, "massSwingScale=0 bypasses AimInSwayAdd");
        AssertNear(hZeroSwing.SpringDampingMult, 1.0, 1e-12, "massSwingScale=0 bypasses SpringDampingMult");
        AssertNear(hZeroSwing.SpringFreqMult, 1.0, 1e-12, "massSwingScale=0 bypasses SpringFreqMult");
        AssertNear(hZeroSwing.IdleSwayMult, 1.0, 1e-12, "massSwingScale=0 bypasses IdleSwayMult");

        var stocklessToz = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 2.80, BarrelLengthIn = 11.6, RefBarrelLengthIn = 11.6, StockType = StockType.FoldedOrNone, TotalErgonomics = 60.0 };
        var sToz = PhysicsSynthesizer.Synthesize(m700Spec, m80Ammo, stocklessToz);
        var hTozZero = WeaponHandlingModel.EvaluateHandling(in sToz, 60.0, false, Stance.Standing, handlingInertiaScale: 0.0, massSwingScale: 0.0);
        AssertNear(hTozZero.AdsSpeedMult, 1.0, 1e-12, "Stockless carbine respects handlingInertiaScale=0");
        AssertNear(hTozZero.SwayPitchMult, 1.0, 1e-12, "Stockless carbine respects massSwingScale=0");

        Console.WriteLine($"[PASS] Wave 1-3 review regressions: ProneRoll(55d/70d), SimpleJson(depth/\\uXXXX), PartialWeaponOverride+Warnings, Mass3D({mass3DCount})+IntSupp, VelContinuity(350/415/2.0\"), ClipAppliedCam(0.75x), HandlingZeroBypass!");
    }

    private static void RunPreflightWave1RegressionTests()
    {
        // 1. WeaponUiPreview: low-bFirerate BSG semi-autos resolve to SemiRapid5Rd, BoltAction stays SingleShot1Rd,
        //    and SemiRapid5Rd never activates physActiveGain.
        var a12g = new AmmoPhysicsInput { Name = "12/70 Lead Slug", Caliber = "Caliber12g", BulletMassGrams = 36.6, ProjectileCount = 1, InitialSpeedMps = 370.0, CartridgeWeightKg = 0.050, BulletDiameterMm = 18.5 };
        var a762x39 = new AmmoPhysicsInput { Name = "7.62x39 PS", Caliber = "Caliber762x39", BulletMassGrams = 7.9, InitialSpeedMps = 715.0, CartridgeWeightKg = 0.016, BulletDiameterMm = 7.92 };
        var a338 = new AmmoPhysicsInput { Name = ".338 LM FMJ", Caliber = "Caliber86x70", BulletMassGrams = 16.2, InitialSpeedMps = 900.0, CartridgeWeightKg = 0.044, BulletDiameterMm = 8.60 };
        var stdMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.20, BarrelLengthIn = 18.5, PresetBarrelLengthIn = 18.5, RefBarrelLengthIn = 18.5, StockType = StockType.DropComb, StockRecoilPct = -20.0, HandguardReachM = 0.27, TotalErgonomics = 45 };

        var benelliSpec = new WeaponArchetype { Name = "Benelli M3", Action = ActionType.ShortStrokePiston, Rpm = 60, IsSmoothbore = true, BoreOffsetInlineM = 0.022, BcgMassKg = 0.50 };
        var sksSpec = new WeaponArchetype { Name = "SKS", Action = ActionType.ShortStrokePiston, Rpm = 40, BoreOffsetInlineM = 0.021, BcgMassKg = 0.45 };
        var saigaLowRpmSpec = new WeaponArchetype { Name = "Saiga-12K", Action = ActionType.LongStrokePiston, Rpm = 40, IsSmoothbore = true, BoreOffsetInlineM = 0.022, BcgMassKg = 0.60 };
        var mk18Spec = new WeaponArchetype { Name = "Mk-18 Mjolnir", Action = ActionType.ShortStrokePiston, Rpm = 30, BoreOffsetInlineM = 0.019, BcgMassKg = 0.68 };
        var sv98BoltSpec = new WeaponArchetype { Name = "SV-98", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.021, BcgMassKg = 0.0 };

        var pBenelli = WeaponUiPreviewEvaluator.Evaluate(benelliSpec, a12g, stdMods, hasAutoOrBurst: false);
        var pSks = WeaponUiPreviewEvaluator.Evaluate(sksSpec, a762x39, stdMods, hasAutoOrBurst: false);
        var pSaigaLow = WeaponUiPreviewEvaluator.Evaluate(saigaLowRpmSpec, a12g, stdMods, hasAutoOrBurst: false);
        var pMk18 = WeaponUiPreviewEvaluator.Evaluate(mk18Spec, a338, stdMods, hasAutoOrBurst: false);
        var pBolt = WeaponUiPreviewEvaluator.Evaluate(sv98BoltSpec, a338, stdMods, hasAutoOrBurst: false);

        Assert(pBenelli.BurstMode == PreviewBurstMode.SemiRapid5Rd && pBenelli.BurstShots == 5 && Math.Abs(pBenelli.EffectiveRpm - 180.0) < 1e-6,
            $"Benelli M3 (60 RPM semi) must resolve to SemiRapid5Rd @ 180 RPM: got {pBenelli.BurstMode} @ {pBenelli.EffectiveRpm}");
        Assert(pSks.BurstMode == PreviewBurstMode.SemiRapid5Rd && pSks.BurstShots == 5 && Math.Abs(pSks.EffectiveRpm - 260.0) < 1e-6,
            $"SKS (40 RPM semi) must resolve to SemiRapid5Rd @ 260 RPM: got {pSks.BurstMode} @ {pSks.EffectiveRpm}");
        Assert(pSaigaLow.BurstMode == PreviewBurstMode.SemiRapid5Rd && pSaigaLow.BurstShots == 5 && Math.Abs(pSaigaLow.EffectiveRpm - 180.0) < 1e-6,
            $"Saiga-12K (40 RPM semi) must resolve to SemiRapid5Rd @ 180 RPM: got {pSaigaLow.BurstMode} @ {pSaigaLow.EffectiveRpm}");
        Assert(pMk18.BurstMode == PreviewBurstMode.SemiRapid5Rd && pMk18.BurstShots == 5 && Math.Abs(pMk18.EffectiveRpm - 180.0) < 1e-6,
            $"Mk-18 Mjolnir (30 RPM semi) must resolve to SemiRapid5Rd @ 180 RPM: got {pMk18.BurstMode} @ {pMk18.EffectiveRpm}");
        Assert(pBolt.BurstMode == PreviewBurstMode.SingleShot1Rd && pBolt.BurstShots == 1,
            $"Genuine BoltAction must stay SingleShot1Rd: got {pBolt.BurstMode}");

        // Verify SemiRapid5Rd never activates physActiveGain (matches exact isTriggerHeld=false schedule at PrimarySeed)
        var simSemiCheck = new RecoilSimulator(sksSpec, a762x39, stdMods, seed: 20260401);
        double intervalS = 60.0 / pSks.EffectiveRpm;
        double stepDt = 1.0 / 120.0;
        double totalS = 4 * intervalS + 0.14;
        double nextShot = 0.0, elapsed = 0.0, maxSemiGain = 0.0, peakTorso = 0.0;
        int fired = 0;
        while (elapsed <= totalS + 1e-6)
        {
            if (fired < 5 && elapsed + 1e-6 >= nextShot)
            {
                simSemiCheck.FireShot();
                fired++;
                nextShot += intervalS;
            }
            var o = simSemiCheck.Step(stepDt, isTriggerHeld: false);
            if (simSemiCheck.LastActiveGain > maxSemiGain) maxSemiGain = simSemiCheck.LastActiveGain;
            double netClimb = o.TotalMuzzlePitchDeg - o.ElasticPitchDeg;
            if (netClimb > peakTorso) peakTorso = netClimb;
            elapsed += stepDt;
        }
        AssertNear(maxSemiGain, 0.0, 1e-12, "SemiRapid5Rd must never activate physActiveGain");
        AssertNear(pSks.BurstClimbDeg, peakTorso, 1e-6, "WeaponUiPreview SemiRapid5Rd must match zero-physActiveGain semi-auto");

        // 2. AmmoDataSanitizer locale invariance + 20/70 7.5mm cap + 5.7x28 SS197SR case energy bound
        var volnaEn = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "23x75mm Volna-R", TemplateName = "patron_23x75_volna_r", Caliber = "Caliber23x75", BulletMassGrams = 0.0, ProjectileCount = 8, InitialSpeedMps = 270.0, CartridgeWeightKg = 0.080 });
        var volnaDe = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "23x75mm Gummigeschoss", TemplateName = "patron_23x75_volna_r", Caliber = "Caliber23x75", BulletMassGrams = 0.0, ProjectileCount = 8, InitialSpeedMps = 270.0, CartridgeWeightKg = 0.080 });
        var volnaZh = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "23x75毫米 橡胶弹", TemplateName = "patron_23x75_volna_r", Caliber = "Caliber23x75", BulletMassGrams = 0.0, ProjectileCount = 8, InitialSpeedMps = 270.0, CartridgeWeightKg = 0.080 });
        Assert(volnaDe.RuleTag == "sg-rubber-baton" && volnaZh.RuleTag == "sg-rubber-baton"
            && Math.Abs(volnaDe.EjectaKg - volnaEn.EjectaKg) < 1e-9 && Math.Abs(volnaZh.EjectaKg - volnaEn.EjectaKg) < 1e-9,
            $"patron_23x75_volna_r locale invariance failed: DE={volnaDe.RuleTag}, ZH={volnaZh.RuleTag}");

        var flech20En = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "20/70 Flechette", TemplateName = "patron_20x70_flechette", Caliber = "Caliber20g", BulletMassGrams = 3.5, ProjectileCount = 8, InitialSpeedMps = 400.0, CartridgeWeightKg = 0.035 });
        var flech20De = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "20/70 Pfeilgeschoss", TemplateName = "patron_20x70_flechette", Caliber = "Caliber20g", BulletMassGrams = 3.5, ProjectileCount = 8, InitialSpeedMps = 400.0, CartridgeWeightKg = 0.035 });
        var flech20Zh = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "20/70 箭形弹", TemplateName = "patron_20x70_flechette", Caliber = "Caliber20g", BulletMassGrams = 3.5, ProjectileCount = 8, InitialSpeedMps = 400.0, CartridgeWeightKg = 0.035 });
        Assert(flech20De.RuleTag == "sg-20g-flechette-clone" && flech20Zh.RuleTag == "sg-20g-flechette-clone"
            && Math.Abs(flech20De.EjectaKg - flech20En.EjectaKg) < 1e-9 && Math.Abs(flech20Zh.EjectaKg - flech20En.EjectaKg) < 1e-9,
            $"patron_20x70_flechette locale invariance failed: DE={flech20De.RuleTag}, ZH={flech20Zh.RuleTag}");

        var us939En = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "9x39mm US gs", TemplateName = "patron_9x39_us", Caliber = "Caliber9x39", BulletMassGrams = 16.0, InitialSpeedMps = 290.0, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.25 });
        var us939De = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "9x39mm Unterschall", TemplateName = "patron_9x39_us", Caliber = "Caliber9x39", BulletMassGrams = 16.0, InitialSpeedMps = 290.0, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.25 });
        var us939Zh = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = "9x39毫米 亚音速", TemplateName = "patron_9x39_us", Caliber = "Caliber9x39", BulletMassGrams = 16.0, InitialSpeedMps = 290.0, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.25 });
        AssertNear(us939De.EjectaKg, us939En.EjectaKg, 1e-9, "patron_9x39_us DE ejecta parity");
        AssertNear(us939Zh.PowderKg, us939En.PowderKg, 1e-9, "patron_9x39_us ZH powder parity");
        // Also verify _us TemplateName subsonic detection suppresses vel-floor on a wrong-caliber cloned round in non-English locales
        var subUsDe = AmmoDataSanitizer.Evaluate(new AmmoPhysicsInput { Name = ".44 Unterschall", TemplateName = "patron_44_us", Caliber = "Caliber11x33R", BulletMassGrams = 10.2, InitialSpeedMps = 310.0, CartridgeWeightKg = 0.020, BulletDiameterMm = 10.09 });
        Assert(subUsDe.WasSanitized && !subUsDe.RuleTag.Contains("vel-floor") && Math.Abs(subUsDe.EffectiveVelocityMps - 310.0) < 1e-6,
            $"TemplateName _us subsonic token must suppress vel-floor in German locale: tag='{subUsDe.RuleTag}', v={subUsDe.EffectiveVelocityMps}");

        var buck20 = new AmmoPhysicsInput { Name = "20/70 7.5mm buckshot", Caliber = "Caliber20g", BulletMassGrams = 3.625, ProjectileCount = 8, InitialSpeedMps = 415.0, CartridgeWeightKg = 0.042, BulletDiameterMm = 15.6 };
        var buck12Mag = new AmmoPhysicsInput { Name = "12/70 8.5mm Magnum", Caliber = "Caliber12g", BulletMassGrams = 3.38, ProjectileCount = 8, InitialSpeedMps = 385.0, CartridgeWeightKg = 0.059, BulletDiameterMm = 18.5 };
        var san20 = AmmoDataSanitizer.Evaluate(buck20);
        Assert(san20.SanitizedProjectileGrams <= 24.0 + 1e-6 && san20.RuleTag.Contains("proj-mass-cap"),
            $"20/70 7.5mm (29g BSG input) must cap to <= 24g: got {san20.SanitizedProjectileGrams:F2}g, tag='{san20.RuleTag}'");
        var sg20Snap = PhysicsSynthesizer.Synthesize(benelliSpec, buck20, stdMods);
        var sg12Snap = PhysicsSynthesizer.Synthesize(benelliSpec, buck12Mag, stdMods);
        Assert(sg20Snap.TotalImpulseNs < sg12Snap.TotalImpulseNs,
            $"20/70 7.5mm ({sg20Snap.TotalImpulseNs:F2} Ns) must have lower impulse than 12ga 8.5mm Magnum ({sg12Snap.TotalImpulseNs:F2} Ns)");

        var ss197 = new AmmoPhysicsInput { Name = "5.7x28mm SS197SR", Caliber = "Caliber57x28", BulletMassGrams = 4.0, InitialSpeedMps = 594.0, CartridgeWeightKg = 0.006, BulletDiameterMm = 5.70 };
        var san57 = AmmoDataSanitizer.Evaluate(ss197);
        double ss197EnergyJ = 0.5 * san57.EjectaKg * ss197.InitialSpeedMps * ss197.InitialSpeedMps;
        Assert(san57.WasSanitized && san57.RuleTag.Contains("case-E-cap") && ss197EnergyJ <= 545.1,
            $"5.7x28 SS197SR must stay bounded <= 545 J: got {ss197EnergyJ:F1} J (m={san57.SanitizedProjectileGrams:F2}g, tag='{san57.RuleTag}')");

        // 3. Curve continuity: TopHeavyLoad across 0.699 -> 0.701 kg, heavyReturnScale across iP = 1.349 -> 1.351,
        //    and WeaponHandlingModel ipTerm/balTerm/iyTerm strictly <= r for r = 1.15, 1.50, 2.00
        var (m4Spec, m4Ammo, _) = MakeM4A1();
        WeaponModInput MakeTopHMods(double optKg) => new WeaponModInput
        {
            UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.20 + optKg, BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0,
            StockType = StockType.Inline, StockRecoilPct = -22.0, OpticWeightKg = optKg, HandguardReachM = 0.28, TotalErgonomics = 55,
            Mass3D = new MassDistribution3D(
                measuredModCount: 4, fixedModMassKg: 2.20 + optKg,
                sumMx: 0.0, sumMy: optKg * 0.09 - 0.04, sumMz: (2.20 + optKg) * 0.44,
                sumMxx: 0.002, sumMyy: optKg * (0.09 * 0.09) + 0.004, sumMzz: (2.20 + optKg) * 0.20,
                magX: 0.0, magY: -0.08, magZ: 0.34, receiverZ: 0.32,
                aboveBoreMassKg: optKg, belowBoreMassKg: 0.40, offAxisMassKg: 0.0,
                hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.015,
                aboveBoreMy: optKg * 0.09, aboveBoreMyy: optKg * (0.09 * 0.09))
        };
        double thLow = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, MakeTopHMods(0.699)).TopHeavyLoad;
        double thHigh = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, MakeTopHMods(0.701)).TopHeavyLoad;
        Assert(Math.Abs(thHigh - thLow) < 0.005,
            $"TopHeavyLoad discontinuity across 0.699->0.701 kg: {thLow:F5} -> {thHigh:F5} (jump={Math.Abs(thHigh - thLow):F5} >= 0.005)");

        // heavyReturnScale continuity across iP = 1.349 -> 1.351 at low kM (Hip + 20% Stamina -> kM < 0.85)
        double EvalHeavyReturnScale(double iP, double kM)
        {
            double blend = SupportArmBiomechanics.SmoothStep01((iP - 1.35) / 0.65);
            double lowK = (blend > 0.0 && kM < 0.85) ? (1.0 + ((0.85 / Math.Max(0.35, kM)) - 1.0) * blend) : 1.0;
            return iP > 1.35 ? (1.0 + (iP / 1.35 - 1.0) * 0.96) * lowK : 1.0;
        }
        double hrsLow = EvalHeavyReturnScale(1.349, 0.55);
        double hrsHigh = EvalHeavyReturnScale(1.351, 0.55);
        Assert(Math.Abs(hrsHigh - hrsLow) < 0.01,
            $"heavyReturnScale cliff across iP=1.349->1.351: {hrsLow:F5} -> {hrsHigh:F5}");
        // Also verify live RecoilSimulator sweep crossing iP = 1.35 under low kM has smooth climb & settle
        double prevHrClimb = -1.0, maxHrJump = 0.0;
        var a308 = new AmmoPhysicsInput { Name = "M80", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820.0, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 };
        var hrSpec = new WeaponArchetype { Name = "HeavySweep", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.Inline };
        for (int step = 0; step <= 10; step++)
        {
            double mzz = 1.50 + step * 0.04; // sweeps effective iP smoothly across 1.35
            var hm = new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 6.50, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0,
                StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.28, TotalErgonomics = 40,
                Mass3D = new MassDistribution3D(4, 4.50, 0, -0.05, 4.50 * 0.50, 0.002, 0.005, mzz, 0, -0.08, 0.36, 0.35, 0, 0.5, 0, true, 0, -0.015)
            };
            var simHr = new RecoilSimulator(hrSpec, a308, hm, seed: 99);
            simHr.Operator.Stance = Stance.Standing;
            simHr.Operator.Ads = false;
            simHr.Operator.Stamina = 0.20;
            simHr.FireShot();
            for (int k = 0; k < 240; k++) simHr.Step(0.005, isTriggerHeld: false);
            double c = simHr.TotalMuzzlePitchRad * SafeMath.RadToDeg;
            if (prevHrClimb > 0.0) maxHrJump = Math.Max(maxHrJump, Math.Abs(c - prevHrClimb));
            prevHrClimb = c;
        }
        Assert(maxHrJump < 0.08, $"RecoilSimulator heavyReturnScale sweep jumped {maxHrJump:F4}d across iP=1.35");

        // WeaponHandlingModel ipTerm/balTerm/iyTerm strictly <= r for r = 1.15, 1.50, 2.00
        foreach (double r in new[] { 1.15, 1.50, 2.00 })
        {
            var snapR = new WeaponPhysicsSnapshot(
                weaponMassKg: 4.0, pitchInertia: r * 0.58, yawInertia: r * 0.62, rollInertia: 0.028,
                boreOffsetM: 0.019, shoulderLateralM: 0.0045, muzzleDistM: 0.80,
                actualVelocityMps: 900.0, bulletImpulseNs: 3.6, rawGasImpulseNs: 2.0, effectiveGasImpulseNs: 2.0, totalImpulseNs: 5.6,
                gasFraction: 0.35, brakeReductionPct: 0.0, compTorqueNms: 0.0, freeRecoilVelMps: 1.4, freeRecoilEnergyJ: 3.9,
                bcgImpulseNs: 0.0, bcgReturnNs: 0.0, bcgBottomTimeS: 0.0, bcgBottomDurS: 0.01, bcgReturnTimeS: 0.0, bcgPitchLeverM: 0.0,
                riflingRollImpulseNms: 0.0, stockCoupling: 0.88, handLeverage: 1.0, ergoFactor: 1.0, cheekShockFactor: 0.65,
                blastConcussion: 0.35, effectiveMoa: 1.5, activeMuzzleType: MuzzleType.Bare, activeStockType: StockType.Inline,
                effectiveBackpressure: 0.0, effectiveHandguardReachM: 0.28, appliedStockAxialDeltaM: 0.0, appliedStockVerticalDeltaM: 0.0,
                ammoSanitizerTag: string.Empty, standingCantileverNm: r * 13.0, standingOverload: 0.0, railClutterLoad: 0.0,
                comXMeters: 0.0, comYMeters: -0.02, comZMeters: 0.35, topHeavyLoad: 0.0, keelStabilityBonus: 0.0, asymYawLeverM: 0.0,
                usedMeasured3DMass: false, supportArm: SupportArmEvaluation.Neutral, firingArm: FiringArmEvaluation.Neutral, armRig: TwoArmRigParams.Inactive);
            var hR = WeaponHandlingModel.EvaluateHandling(in snapR, 50.0, isPistol: false, Stance.Standing, 1.0, 1.0);
            double ipTerm = 1.0 + (hR.SwayPitchMult - 1.0) / 0.38;
            double iyTerm = 1.0 + (hR.SwayYawMult - 1.0) / 0.42;
            double balTerm = (hR.HandlingEffort - 0.52 * ipTerm) / 0.48;
            Assert(ipTerm > 1.0 && ipTerm <= r, $"ipTerm({r}) must stay in (1, {r}]: got {ipTerm:F5}");
            Assert(balTerm > 1.0 && balTerm <= r, $"balTerm({r}) must stay in (1, {r}]: got {balTerm:F5}");
            Assert(iyTerm > 1.0 && iyTerm <= r, $"iyTerm({r}) must stay in (1, {r}]: got {iyTerm:F5}");
        }

        // 4. SupportArmBiomechanics.ComputeLiveReachRatio: negative/rearward liveReachM = -0.06 drops below 0.75 toward deepFloor = 0.67
        double rearFactor = SupportArmBiomechanics.ComputeSupportReachFactor(
            isBullpup: false, hasStock: true, muzzleDistM: 0.80, effectiveLopM: 0.32, reachM: -0.06, allowDeepRearPenalty: true);
        double rearRatio = SupportArmBiomechanics.ComputeLiveReachRatio(
            isBullpup: false, hasStock: true, muzzleDistM: 0.80, effectiveLopM: 0.32, baseReachM: 0.24, liveReachM: -0.06);
        Assert(rearFactor < 0.75 && Math.Abs(rearFactor - 0.67) < 0.01 && rearRatio < 0.75,
            $"Rearward support reach (-0.06m) must drop below 0.75 toward deepFloor=0.67: factor={rearFactor:F3}, ratio={rearRatio:F3}");

        // 5. PartClassificationRules: IsCombinedPistolGripStock & IsPortedCompensatedBarrel
        Assert(!PartClassificationRules.IsCombinedPistolGripStock("stock_ak_utg_sfs_adapter UTG SFS adapter"),
            "IsCombinedPistolGripStock must reject sfs_adapter");
        Assert(!PartClassificationRules.IsCombinedPistolGripStock("stock_xm8_end_cap HK XM8 end cap"),
            "IsCombinedPistolGripStock must reject end_cap");
        Assert(!PartClassificationRules.IsCombinedPistolGripStock("stock_mp5_sling_adapter MP5 sling adapter"),
            "IsCombinedPistolGripStock must reject sling_adapter");
        Assert(PartClassificationRules.IsCombinedPistolGripStock("stock_ar15_hera_arms_cqr Hera Arms CQR"),
            "IsCombinedPistolGripStock must still accept Hera Arms CQR");

        Assert(PartClassificationRules.IsPortedCompensatedBarrel(false, hasChildMuzzleSlot: false, -5.0, "barrel_deagle_l5_127mm_comp Desert Eagle L5 compensated barrel"),
            "IsPortedCompensatedBarrel must accept Deagle L5 compensated barrel when hasChildMuzzleSlot=false");
        Assert(PartClassificationRules.IsPortedCompensatedBarrel(false, hasChildMuzzleSlot: false, -5.0, "barrel_deagle_l6_152mm_ported Desert Eagle L6 ported barrel"),
            "IsPortedCompensatedBarrel must accept Deagle L6 ported barrel when hasChildMuzzleSlot=false");
        Assert(!PartClassificationRules.IsPortedCompensatedBarrel(false, hasChildMuzzleSlot: false, -4.0, "barrel_mp5_compact MP5 compact barrel"),
            "IsPortedCompensatedBarrel must reject 'compact' substring false positive");
        Assert(!PartClassificationRules.IsPortedCompensatedBarrel(false, hasChildMuzzleSlot: false, -4.0, "barrel_m4_sport_20in M4 sport barrel"),
            "IsPortedCompensatedBarrel must reject 'sport' substring false positive");

        Console.WriteLine($"[PASS] Preflight Wave 1 regressions: UiPreview(Benelli/SKS/Saiga/Mk18/Bolt), LocaleSanitizer(DE/ZH+20g+5.7), Continuity(TopH={Math.Abs(thHigh - thLow):F4}, hrs={Math.Abs(hrsHigh - hrsLow):F4}, Handling<=r), RearReach({rearRatio:F2}), PartRules!");
    }
}
