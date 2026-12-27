using System;
using System.Collections.Generic;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Tests;

internal static class Program
{
    private static int _passed;

    private static void Assert(bool cond, string message)
    {
        if (!cond)
            throw new Exception("ASSERTION FAILED: " + message);
        _passed++;
    }

    private static void AssertNear(double actual, double expected, double tol, string label)
    {
        double diff = Math.Abs(actual - expected);
        if (!SafeMath.IsFinite(actual) || diff > tol)
            throw new Exception($"ASSERTION FAILED ({label}): expected {expected:G10}, got {actual:G10} (diff={diff:E3} > tol={tol:E3})");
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
        var sim = new RecoilSimulator(spec, ammo, mods, op, assists, seed: 42, strictSandboxParity: true);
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

    public static int Main()
    {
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

        // 2. Python recoil_sim.py exact numerical parity checks
        var (m4Spec, m4Ammo, m4Mods) = MakeM4A1();
        var m4Snap = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Mods, strictSandboxParity: true);
        AssertNear(m4Snap.WeaponMassKg, 3.29, 1e-6, "M4A1 mass");
        AssertNear(m4Snap.ActualVelocityMps, 883.575, 1e-3, "M4A1 velocity");
        AssertNear(m4Snap.TotalImpulseNs, 5.71, 0.04, "M4A1 total impulse");

        var (akSpec, akAmmo, akMods) = MakeAK74M();
        var akSnap = PhysicsSynthesizer.Synthesize(akSpec, akAmmo, akMods, strictSandboxParity: true);
        AssertNear(akSnap.WeaponMassKg, 3.90, 1e-6, "AK-74M mass");
        AssertNear(akSnap.TotalImpulseNs, 4.13, 0.04, "AK-74M total impulse");

        var (sgSpec, sgAmmo, sgMods) = MakeSaiga12();
        var sgSnap = PhysicsSynthesizer.Synthesize(sgSpec, sgAmmo, sgMods, strictSandboxParity: true);
        AssertNear(sgSnap.WeaponMassKg, 4.10, 1e-6, "Saiga-12K mass");
        AssertNear(sgSnap.TotalImpulseNs, 16.80, 0.03, "Saiga-12K total impulse");
        AssertNear(sgSnap.RiflingRollImpulseNms, 0.0, 1e-12, "Saiga smoothbore zero rifling torque");
        Assert(m4Snap.RiflingRollImpulseNms < 0.0, "M4A1 right-hand rifling torque < 0");
        Console.WriteLine($"[PASS] Python parity: M4A1={m4Snap.TotalImpulseNs:F2} N*s, AK-74M={akSnap.TotalImpulseNs:F2} N*s, Saiga={sgSnap.TotalImpulseNs:F2} N*s");

        // 3. FPS invariance (50 Hz EFT FixedUpdate vs 60 Hz vs 240 Hz on identical shot schedule)
        var sim50 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 42, strictSandboxParity: true);
        var sim60 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 42, strictSandboxParity: true);
        var sim240 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, seed: 42, strictSandboxParity: true);
        // Fire 5 shots at 600 RPM (0.10 s interval = exact multiple of 1/50, 1/60, and 1/240!)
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
        Console.WriteLine($"[PASS] 50/60/240 Hz FPS invariance: 50Hz diff={diff50:E2} deg, 60Hz diff={diff60:E2} deg");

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
        Assert(minEl > -0.005, $"Unexpected elastic undershoot: {minEl:F4} deg");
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
                        // Verify exact 1:1 mouse response: camDelta + (handAfter - handBefore) == pullDeg!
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

        // 9. Shotgun BSG DB typo & 8-pellet perf-cap fallback guard (7mm, 5.25mm, Flechette, KS-23, Volna-R)
        var ammo7mm = new AmmoPhysicsInput { Caliber = "Caliber12g", BulletMassGrams = 0.09, ProjectileCount = 8, CartridgeWeightKg = 0.050, InitialSpeedMps = 415.0 };
        var ammoFlech = new AmmoPhysicsInput { Caliber = "Caliber12g", BulletMassGrams = 0.47, ProjectileCount = 8, CartridgeWeightKg = 0.040, InitialSpeedMps = 320.0 };
        var ammoVolna = new AmmoPhysicsInput { Caliber = "Caliber23x75", BulletMassGrams = 0.0, ProjectileCount = 8, CartridgeWeightKg = 0.080, InitialSpeedMps = 270.0 };
        var ammoBarrikada = new AmmoPhysicsInput { Caliber = "Caliber23x75", BulletMassGrams = 80.0, ProjectileCount = 1, CartridgeWeightKg = 0.080, InitialSpeedMps = 420.0 };
        Assert(ammo7mm.ComputeTotalEjectaKg() > 0.030, $"7mm ejecta too small: {ammo7mm.ComputeTotalEjectaKg()}");
        Assert(ammoFlech.ComputeTotalEjectaKg() > 0.025, $"Flechette ejecta too small: {ammoFlech.ComputeTotalEjectaKg()}");
        Assert(ammoVolna.ComputeTotalEjectaKg() > 0.045, $"Volna-R ejecta too small: {ammoVolna.ComputeTotalEjectaKg()}");
        Assert(ammoBarrikada.ComputeTotalEjectaKg() < 0.065, $"Barrikada ejecta over-counted shell: {ammoBarrikada.ComputeTotalEjectaKg()}");
        Console.WriteLine($"[PASS] Shotgun DB guards: 7mm={ammo7mm.ComputeTotalEjectaKg()*1000:F1}g, Flechette={ammoFlech.ComputeTotalEjectaKg()*1000:F1}g, Volna-R={ammoVolna.ComputeTotalEjectaKg()*1000:F1}g, Barrikada={ammoBarrikada.ComputeTotalEjectaKg()*1000:F1}g");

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
        Console.WriteLine($"[PASS] WeaponCustomizer deltas & clamps: h={sBase.BoreOffsetM*1000:F1}mm->{sHigh.BoreOffsetM*1000:F1}mm, clamped h={sExp.BoreOffsetM*1000:F1}mm, reach={sExp.EffectiveHandguardReachM*100:F1}cm");

        // 10b. Stocked pistol / carbine conversion kit gets real shoulder coupling & carbine lever arm
        var glockSpec = new WeaponArchetype { Name = "Glock 18C", Action = ActionType.PistolTiltBarrel, Rpm = 1200, IsPistol = true, BoreOffsetInlineM = 0.026, BcgMassKg = 0.33 };
        var glockAmmo = new AmmoPhysicsInput { Caliber = "Caliber9x19PARA", BulletMassGrams = 6.1, InitialSpeedMps = 390.0, CartridgeWeightKg = 0.011, BulletDiameterMm = 9.02 };
        var glockBare = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.0, StockType = StockType.FoldedOrNone, BarrelLengthIn = 4.5 };
        var glockClipStock = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.55, StockType = StockType.WireOrFolding, StockRecoilPct = -23.0, StockWeightKg = 0.39, BarrelLengthIn = 4.5 };
        var sGlockBare = PhysicsSynthesizer.Synthesize(glockSpec, glockAmmo, glockBare);
        var sGlockStocked = PhysicsSynthesizer.Synthesize(glockSpec, glockAmmo, glockClipStock);
        AssertNear(sGlockBare.StockCoupling, 0.0, 1e-12, "Unstocked pistol coupling");
        Assert(sGlockStocked.StockCoupling > 0.65 && sGlockStocked.StockCoupling < 0.85 && sGlockStocked.BoreOffsetM < 0.028 && sGlockStocked.PitchInertia > sGlockBare.PitchInertia * 4.0,
            $"Stocked pistol should couple cleanly: coup={sGlockStocked.StockCoupling:F2}, h={sGlockStocked.BoreOffsetM*1000:F1}mm, I={sGlockStocked.PitchInertia:F3}");
        Console.WriteLine($"[PASS] Stocked pistol: bare coup=0% h={sGlockBare.BoreOffsetM*1000:F1}mm -> GLR-17 coup={sGlockStocked.StockCoupling*100:F0}% h={sGlockStocked.BoreOffsetM*1000:F1}mm I={sGlockStocked.PitchInertia:F3}");

        // 10c. Anti-lasergun check: full meta build retains >= 35% of stock 10-round climb (rewarding, never zero-recoil!)
        var (_, m4StockShots) = RunBurst(m4Spec, m4Ammo, m4Mods, numShots: 10);
        var (_, _, m4MetaMods) = MakeM4A1();
        m4MetaMods.StockRecoilPct = -36.0;
        m4MetaMods.MuzzleType = MuzzleType.Compensator;
        m4MetaMods.MuzzleRecoilPct = -16.0;
        m4MetaMods.ForegripRecoilPct = -5.0;
        m4MetaMods.HandguardReachM = 0.35;
        m4MetaMods.TotalErgonomics = 80.0;
        var (_, m4MetaShots) = RunBurst(m4Spec, m4Ammo, m4MetaMods, numShots: 10);
        double metaRatio = m4MetaShots[^1] / m4StockShots[^1];
        Assert(metaRatio >= 0.38 && metaRatio <= 0.72, $"Meta M4 climb ratio out of realistic band [0.38..0.72]: {metaRatio:F3} ({m4StockShots[^1]:F2} -> {m4MetaShots[^1]:F2} deg)");
        Console.WriteLine($"[PASS] Anti-lasergun meta calibration: M4A1 stock {m4StockShots[^1]:F2} deg -> full meta {m4MetaShots[^1]:F2} deg ({metaRatio*100:F0}% retained)");

        // 10d. CameraPunch (CheekShock) & Visual KickBackZ visibility + strict uncoupling
        var (m4ShockSamples, _) = RunBurst(m4Spec, m4Ammo, m4Mods, numShots: 1, settleS: 0.3);
        double pkShock1 = 0.0, pkZ1 = 0.0;
        foreach (var smp in m4ShockSamples)
        {
            pkShock1 = Math.Max(pkShock1, smp.CheekShockDeg);
            pkZ1 = Math.Max(pkZ1, smp.HandPosZMeters * 1000.0);
        }
        Assert(pkShock1 >= 0.35 && pkShock1 <= 1.20, $"M4A1 1.0x CheekShock out of crisp visible range [0.35..1.20]: {pkShock1:F3} deg");
        Assert(pkZ1 >= 22.0 && pkZ1 <= 50.0, $"M4A1 1.0x Visual KickBackZ (1.5x FOV-normalized) out of range [22..50] mm: {pkZ1:F1} mm");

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
        Assert(noPunchPeakZ >= 22.0, $"CheekShockScale=0 must NOT break KickBackZ: {noPunchPeakZ:F1} mm");
        Console.WriteLine($"[PASS] CameraPunch & KickBackZ calibrated & uncoupled: M4A1 shock={pkShock1:F2} deg, Z={pkZ1:F1} mm");

        // 11. Safety > Correctness: NaN / Infinity / Zero / Extreme modded items fuzz test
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
        Console.WriteLine("[PASS] Safety > Correctness fuzz test: 100 shots with NaN/Inf/extreme modded inputs stayed 100% finite");

        // 11b. Extreme modded ammo (120g @ 1800 m/s in 0.45kg pistol) Duffing stability + dt=0 / alt-tab dt=5.0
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
        Console.WriteLine("[PASS] Extreme modded ammo (216 N*s @ 3x) + dt=0/5s alt-tab stayed 100% finite & bounded");

        // 11c. PurePhysicsCS & Custom(AutoRec=0) post-settle cleanup -> IsIdle() + zero camera yank on live preset switch
        var simSwitch = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, assists: new GameAssistConfig(), seed: 42);
        for (int i = 0; i < 10; i++)
        {
            simSwitch.FireShot();
            for (int k = 0; k < 4; k++) simSwitch.Step(0.02, true);
        }
        for (int k = 0; k < 150; k++) simSwitch.Step(0.02, false); // 3.0s settle
        Assert(simSwitch.IsIdle(), $"PurePhysicsCS must reach IsIdle() after settling: torso={simSwitch.TorsoPitchRad:F5}, uncomp={simSwitch.UncompPitchRad:F5}");
        simSwitch.Assists.AutoRecovery = 0.85;
        simSwitch.Assists.CameraClimbScale = 0.75;
        var postSwitch = simSwitch.Step(0.02, false);
        AssertNear(postSwitch.DeltaCamPitchDeg, 0.0, 1e-4, "Switching PurePhysicsCS -> TarkovAssist after settle must not yank camera");

        var simCustomSwitch = new RecoilSimulator(m4Spec, m4Ammo, m4Mods,
            assists: new GameAssistConfig { AutoRecovery = 0.0, InBurstAutoComp = 0.0, CameraClimbScale = 0.50 }, seed: 42);
        for (int i = 0; i < 6; i++)
        {
            simCustomSwitch.FireShot();
            for (int k = 0; k < 4; k++) simCustomSwitch.Step(0.02, true);
        }
        for (int k = 0; k < 150; k++) simCustomSwitch.Step(0.02, false);
        AssertNear(simCustomSwitch.TorsoPitchRad, 0.0, 1e-3, "Custom(AutoRec=0, CamScale=0.5) settled torsoPitch");
        AssertNear(simCustomSwitch.UncompPitchRad, 0.0, 1e-3, "Custom(AutoRec=0, CamScale=0.5) settled uncompPitch (must match torsoPitch!)");
        simCustomSwitch.Assists.AutoRecovery = 0.85;
        simCustomSwitch.Assists.CameraClimbScale = 0.75;
        var postCustom = simCustomSwitch.Step(0.02, false);
        AssertNear(postCustom.DeltaCamPitchDeg, 0.0, 1e-3, "Switching Custom(AutoRec=0, CamScale=0.5) -> TarkovAssist must not yank or split");
        Console.WriteLine("[PASS] PurePhysicsCS & Custom(AutoRec=0) reach IsIdle() with zero camera yank or split on live preset switch");

        // 11d. Shot-1 InBurstAutoComp strict immunity even at RC Lv 51 (delayS = 0.110s)
        var opRc51 = new PhysicsOperatorState { EnableRecoilControl = true, RecoilControlLevel = 51 };
        var simNoComp1 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, op: opRc51,
            assists: new GameAssistConfig { AutoRecovery = 0.0, InBurstAutoComp = 0.0, CameraClimbScale = 1.0 }, seed: 42);
        var simFullComp1 = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, op: opRc51,
            assists: new GameAssistConfig { AutoRecovery = 0.0, InBurstAutoComp = 1.0, CameraClimbScale = 1.0 }, seed: 42);
        simNoComp1.FireShot(); simFullComp1.FireShot();
        for (int k = 0; k < 25; k++)
        {
            var oA = simNoComp1.Step(0.02, false);
            var oB = simFullComp1.Step(0.02, false);
            AssertNear(oA.TotalMuzzlePitchDeg, oB.TotalMuzzlePitchDeg, 1e-6, $"RC Lv51 Shot-1 must be immune to InBurstAutoComp at step {k}");
        }
        Console.WriteLine("[PASS] RC Lv 51 single shot is 100% immune to InBurstAutoComp");

        // 11e. StockBaseQuality linear interpolation (fixes quadratic /0.84*0.84 collapse at 0.50)
        var (_, _, m4Stock0) = MakeM4A1(); m4Stock0.StockRecoilPct = 0.0;
        var (_, _, m4Stock36) = MakeM4A1(); m4Stock36.StockRecoilPct = -36.0;
        var s50Base = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Stock0, new AdvancedMultipliers { StockBaseQuality = 0.50 });
        var s50Meta = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4Stock36, new AdvancedMultipliers { StockBaseQuality = 0.50 });
        AssertNear(s50Base.StockCoupling, 0.50, 1e-3, "StockBaseQuality=0.50 at 0% stock");
        Assert(s50Meta.StockCoupling > 0.85, $"StockBaseQuality=0.50 at -36% meta stock collapsed: {s50Meta.StockCoupling:F3}");
        Console.WriteLine($"[PASS] StockBaseQuality linear curve: 0.50 -> 0%={s50Base.StockCoupling*100:F0}%, -36%={s50Meta.StockCoupling*100:F0}%");

        // 11f. Glock 18C 1200 RPM slide timing (< 50ms cycle) & compensator cap (never negative pitch torque)
        Assert(sGlockBare.BcgReturnTimeS < 0.049, $"Glock 18C slide return {sGlockBare.BcgReturnTimeS*1000:F1}ms must finish before 50ms next shot!");
        var (_, _, m4HeavyComp) = MakeM4A1();
        m4HeavyComp.MuzzleType = MuzzleType.Compensator;
        m4HeavyComp.MuzzleRecoilPct = -25.0;
        var sHeavyComp = PhysicsSynthesizer.Synthesize(m4Spec, m4Ammo, m4HeavyComp,
            new AdvancedMultipliers { CompensatorScale = 2.0, CompensatorMaxPortFrac = 0.050 });
        Assert(sHeavyComp.CompTorqueNms <= 0.8501 * sHeavyComp.TotalImpulseNs * sHeavyComp.BoreOffsetM,
            "Compensator torque must stay bounded below upward bore torque");
        Console.WriteLine($"[PASS] Glock 18C slide return={sGlockBare.BcgReturnTimeS*1000:F1}ms (<50ms) & compensator torque safely capped");

        // 11g. Live mag depletion updates AmmoMassKg & ClipAppliedCameraDelta trims clamped torso climb
        var (_, _, m4Drum) = MakeM4A1();
        m4Drum.UseDirectLiveTotals = true;
        m4Drum.TotalWeaponWeightKg = 4.50;
        m4Drum.AmmoMassKg = 1.20;
        var simDepl = new RecoilSimulator(m4Spec, m4Ammo, m4Drum);
        simDepl.UpdateAmmoAndWeight(null, 3.50, 50.0);
        AssertNear(simDepl.Mods.AmmoMassKg, 0.20, 1e-6, "AmmoMassKg decays automatically as weapon total weight drops");

        var simClamp = new RecoilSimulator(m4Spec, m4Ammo, m4Mods, assists: new GameAssistConfig { AutoRecovery = 0.85, InBurstAutoComp = 0.75, CameraClimbScale = 0.75 });
        simClamp.FireShot();
        for (int k = 0; k < 4; k++) simClamp.Step(0.02, true);
        double beforeClip = simClamp.TorsoPitchRad;
        simClamp.ClipAppliedCameraDelta(beforeClip * SafeMath.RadToDeg, 0.0);
        AssertNear(simClamp.TorsoPitchRad, 0.0, 1e-6, "ClipAppliedCameraDelta trims clamped torsoPitch");
        AssertNear(simClamp.UncompPitchRad, 0.0, 1e-6, "ClipAppliedCameraDelta trims clamped uncompPitch");
        Console.WriteLine("[PASS] Mag AmmoMassKg depletion & ClipAppliedCameraDelta pitch-clamp sync verified");

        // 11h. BepInEx ConfigurationManager all-caps enum guard (AssistPreset must have [Description] attributes)
        foreach (AssistPreset preset in Enum.GetValues<AssistPreset>())
        {
            var field = typeof(AssistPreset).GetField(preset.ToString());
            var desc = field?.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false);
            Assert(desc != null && desc.Length > 0, $"AssistPreset.{preset} missing [Description] attribute for ConfigurationManager");
        }
        Console.WriteLine("[PASS] All AssistPreset members carry [Description] attributes (no F12 all-caps splitting)");

        // 12. Real Assembly-CSharp.dll Harmony target & parameter-name verification
        VerifyHarmonyTargets();

        Console.WriteLine($"\nALL {_passed} CORE + HARMONY ASSERTIONS PASSED!");
        return 0;
    }

    private static void VerifyHarmonyTargets()
    {
#if !HAS_MONO_CECIL
        Console.WriteLine("[SKIP] Mono.Cecil.dll not present at SptRoot; skipping live Assembly-CSharp Harmony verification.");
        return;
#else
        string sptRoot = Environment.GetEnvironmentVariable("SPT_PATH") ?? @"C:\Games\SPT";
        string asmPath = System.IO.Path.Combine(sptRoot, @"EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll");
        if (!System.IO.File.Exists(asmPath))
        {
            Console.WriteLine("[SKIP] Assembly-CSharp.dll not present on this machine.");
            return;
        }

        using var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(asmPath);
        var mod = asm.MainModule;

        void CheckMethod(string typeFullName, string methodName, string[] expectedParamTypes, string[] requiredParamNames)
        {
            Mono.Cecil.TypeDefinition? td = null;
            if (typeFullName.Contains('+'))
            {
                string[] parts = typeFullName.Split('+');
                var outer = mod.GetType(parts[0]);
                Assert(outer != null, $"Outer type not found: {parts[0]}");
                foreach (var nt in outer!.NestedTypes)
                {
                    if (nt.Name == parts[1]) { td = nt; break; }
                }
            }
            else
            {
                td = mod.GetType(typeFullName);
            }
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
        CheckMethod("EFT.Player", "Rotate",
            new[] { "Vector2", "Boolean" }, Array.Empty<string>());
        CheckMethod("EFT.GameWorld", "Dispose",
            Array.Empty<string>(), Array.Empty<string>());

        Console.WriteLine("[PASS] All 10 Harmony patch targets & injected parameter names verified against live Assembly-CSharp.dll!");
#endif
    }
}
