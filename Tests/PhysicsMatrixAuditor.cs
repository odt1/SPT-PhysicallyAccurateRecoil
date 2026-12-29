using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Tests;

/// <summary>
/// Full-spectrum offline physics calibration matrix and vanilla SPT ItemPresets arsenal sweep.
/// Supports --csv &lt;path&gt; baseline export and --diff &lt;baseline.csv&gt; before/after comparison.
/// </summary>
internal static class PhysicsMatrixAuditor
{
    public const string DefaultSptDataDir =
        @"C:\Projects\SPT\ref\server-csharp\Libraries\SPTushonka.Server.Assets\SPT_Data\database";

    internal sealed record MatrixSpec(
        string Key,
        string Group,
        WeaponArchetype Archetype,
        AmmoPhysicsInput Ammo,
        WeaponModInput Mods,
        bool HasAuto,
        int BurstRounds);

    internal sealed record MatrixRow(
        string Key,
        string Group,
        string Action,
        double MassKg,
        double Ip,
        double BoreHm,
        double PTotNs,
        double ErJ,
        double SingleFlipDeg,
        double SingleClimbDeg,
        double SingleZMm,
        double SingleShockDeg,
        int BurstRounds,
        double BurstClimbDeg,
        double BurstYawSpanDeg,
        double BurstPeakShockDeg,
        double EndSplitDeg,
        double StamPerRd,
        double HoldSec,
        double AdsMult,
        double UiVert,
        double UiHoriz,
        string Flags);

    public static int Run(string[] args)
    {
        string? csvOut = null;
        string? diffBaseline = null;
        string sptDataDir = DefaultSptDataDir;
        bool printAllArsenal = false;
        bool skipArsenal = false;

        for (int i = 1; i < args.Length; i++)
        {
            string a = args[i];
            if (a.Equals("--csv", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                csvOut = args[++i];
            else if (a.Equals("--diff", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                diffBaseline = args[++i];
            else if (a.Equals("--data", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                sptDataDir = args[++i];
            else if (a.Equals("--all", StringComparison.OrdinalIgnoreCase))
                printAllArsenal = true;
            else if (a.Equals("--canonical-only", StringComparison.OrdinalIgnoreCase))
                skipArsenal = true;
        }

        Console.WriteLine("=== PAR Full-Spectrum Physics Calibration Matrix ===");

        string rulesDir = Path.Combine(AppContext.BaseDirectory, "Rules");
        if (!Directory.Exists(rulesDir))
            rulesDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Core", "Rules"));
        PartRuleRegistry.LoadFromDirectory(rulesDir);

        List<MatrixSpec> canonicalSpecs = BuildCanonicalMatrix();
        var canonicalRows = new List<MatrixRow>(canonicalSpecs.Count);
        foreach (MatrixSpec spec in canonicalSpecs)
            canonicalRows.Add(EvaluateSpec(spec));

        PrintTable($"{canonicalRows.Count}-Weapon Canonical & Stress Calibration Matrix (Standing ADS, PurePhysicsCS)", canonicalRows);

        // Matched Bolt-vs-Semi parity & Mass3D rig sanity diagnostics
        PrintMatchedPairChecks(canonicalRows);
        PrintMass3DSanityChecks(canonicalSpecs, canonicalRows);

        var arsenalRows = new List<MatrixRow>();
        if (!skipArsenal)
        {
            string itemsPath = Path.Combine(sptDataDir, "templates", "items.json");
            string globalsPath = Path.Combine(sptDataDir, "globals.json");
            string enPath = Path.Combine(sptDataDir, "locales", "global", "en.json");
            if (File.Exists(itemsPath) && File.Exists(globalsPath))
            {
                List<MatrixSpec> arsenalSpecs = LoadVanillaArsenalPresets(itemsPath, globalsPath, File.Exists(enPath) ? enPath : null);
                foreach (MatrixSpec spec in arsenalSpecs)
                    arsenalRows.Add(EvaluateSpec(spec));

                Console.WriteLine($"\n=== Full Vanilla SPT ItemPresets Arsenal Sweep ({arsenalRows.Count} unique weapons) ===");
                var flagged = arsenalRows.Where(r => !string.IsNullOrEmpty(r.Flags)).ToList();
                Console.WriteLine($"Anomalies flagged: {flagged.Count}/{arsenalRows.Count}");

                if (printAllArsenal)
                    PrintTable("All Vanilla SPT Default Weapon Presets", arsenalRows);
                else if (flagged.Count > 0)
                    PrintTable($"Flagged Vanilla Arsenal Outliers ({flagged.Count})", flagged);

                PrintArsenalDistributions(arsenalRows);
            }
            else
            {
                Console.WriteLine($"\n[NOTE] SPT database not found at '{sptDataDir}'; skipped full vanilla arsenal sweep.");
            }
        }

        if (!string.IsNullOrWhiteSpace(csvOut))
        {
            var allRows = new List<MatrixRow>(canonicalRows.Count + arsenalRows.Count);
            allRows.AddRange(canonicalRows);
            allRows.AddRange(arsenalRows);
            WriteCsv(csvOut, allRows);
            Console.WriteLine($"\nWrote {allRows.Count} rows to '{csvOut}' (UTF-8 no BOM).");
        }

        if (!string.IsNullOrWhiteSpace(diffBaseline))
        {
            var currentAll = new List<MatrixRow>(canonicalRows.Count + arsenalRows.Count);
            currentAll.AddRange(canonicalRows);
            currentAll.AddRange(arsenalRows);
            PrintDiffAgainstBaseline(diffBaseline, currentAll);
        }

        return 0;
    }

    internal static MatrixRow EvaluateSpec(MatrixSpec spec)
    {
        var mults = new AdvancedMultipliers();
        var snap = PhysicsSynthesizer.Synthesize(spec.Archetype, spec.Ammo, spec.Mods, mults);

        // 1. Single-shot Standing ADS trace (settle 0.65 s = 130 ticks at 200 Hz)
        var sim1 = new RecoilSimulator(spec.Archetype, spec.Ammo, spec.Mods, multipliers: mults, seed: 20260401);
        sim1.Operator.Stance = Stance.Standing;
        sim1.Operator.Ads = true;
        sim1.FireShot();
        double pkFlip1 = 0.0, pkZ1 = 0.0, pkSh1 = 0.0;
        for (int t = 0; t < 130; t++)
        {
            SimOutput o = sim1.Step(0.005, isTriggerHeld: false);
            pkFlip1 = Math.Max(pkFlip1, o.HandPitchDeg);
            pkZ1 = Math.Max(pkZ1, o.HandPosZMeters * 1000.0);
            pkSh1 = Math.Max(pkSh1, Math.Abs(o.CheekShockDeg));
        }
        double climb1 = sim1.TotalMuzzlePitchRad * SafeMath.RadToDeg;
        double endSplit1 = Math.Abs(sim1.HandPitchViewRad * SafeMath.RadToDeg);

        // 2. Burst trace (if >1 round, simulate at weapon RPM + 0.65 s settle)
        double burstClimb = climb1;
        double burstYawSpan = 0.0;
        double burstPeakShock = pkSh1;
        double endSplit = endSplit1;

        if (spec.BurstRounds > 1)
        {
            var simB = new RecoilSimulator(spec.Archetype, spec.Ammo, spec.Mods, multipliers: mults, seed: 20260401);
            simB.Operator.Stance = Stance.Standing;
            simB.Operator.Ads = true;
            double effRpm = spec.HasAuto
                ? SafeMath.Clamp(spec.Archetype.Rpm, 180.0, 1400.0)
                : SafeMath.Clamp(spec.Archetype.Rpm > 120.0 ? spec.Archetype.Rpm : 240.0, 120.0, 360.0);
            double period = 60.0 / effRpm;
            const double dt = 0.005;
            double nextShot = 0.0;
            int fired = 0;
            double minYaw = 0.0, maxYaw = 0.0;
            double pkShB = 0.0;
            double totalDur = (spec.BurstRounds - 1) * period + 0.65;

            for (double t = 0.0; t <= totalDur + 1e-6; t += dt)
            {
                if (fired < spec.BurstRounds && t >= nextShot - 1e-6)
                {
                    simB.FireShot();
                    fired++;
                    nextShot += period;
                }
                bool held = fired < spec.BurstRounds;
                SimOutput o = simB.Step(dt, held);
                pkShB = Math.Max(pkShB, Math.Abs(o.CheekShockDeg));
                double totY = simB.TotalMuzzleYawRad * SafeMath.RadToDeg;
                minYaw = Math.Min(minYaw, totY);
                maxYaw = Math.Max(maxYaw, totY);
            }
            burstClimb = simB.TotalMuzzlePitchRad * SafeMath.RadToDeg;
            burstYawSpan = maxYaw - minYaw;
            burstPeakShock = pkShB;
            endSplit = Math.Abs(simB.HandPitchViewRad * SafeMath.RadToDeg);
        }

        HandlingEvaluation hndl = WeaponHandlingModel.EvaluateHandling(
            snap, spec.Mods.TotalErgonomics, spec.Archetype.IsPistol, Stance.Standing, 1.0, 1.0);
        double holdSec = WeaponHandlingModel.EstimateStandingAdsHoldSeconds(
            snap, spec.Mods.TotalErgonomics, spec.Archetype.IsPistol, 1.0);
        double stamPerRd = WeaponHandlingModel.ComputeFiringStaminaDrain(
            snap, Stance.Standing, ads: true, armInjured: false, strengthBuffAimFatigue: 0.0, firingDrainScale: 1.0);
        double stamPct = stamPerRd / WeaponHandlingModel.DefaultHandsCapacity * 100.0;

        WeaponUiPreviewResult ui = WeaponUiPreviewEvaluator.Evaluate(
            spec.Archetype, spec.Ammo, spec.Mods, mults, hasAutoOrBurst: spec.HasAuto);

        var flags = new List<string>(4);
        if (!SafeMath.IsFinite(climb1) || !SafeMath.IsFinite(burstClimb) || snap.TotalImpulseNs <= 0.0)
            flags.Add("NONFINITE");
        if (endSplit > 0.12)
            flags.Add($"ENDSPLIT({endSplit:F2}d)");
        if (burstPeakShock > 2.0 && snap.FreeRecoilEnergyJ < 8.0)
            flags.Add($"LOW_E_SHOCK({burstPeakShock:F2}d)");
        if (stamPct > 4.0)
            flags.Add($"STAM({stamPct:F1}%/rd)");
        if (snap.ActiveStockType != StockType.FoldedOrNone && climb1 > 7.5)
            flags.Add($"CLIMB1({climb1:F1}d)");
        if (snap.ActiveStockType != StockType.FoldedOrNone && pkZ1 > 65.0)
            flags.Add($"Z1({pkZ1:F0}mm)");
        if (snap.ActiveStockType == StockType.Inline && !spec.Archetype.IsPistol && snap.BoreOffsetM * 1000.0 > 24.5)
            flags.Add($"INLINE_H({snap.BoreOffsetM * 1000.0:F1}mm)");
        if (spec.Mods.Mass3D.HasMeasured3D && !snap.UsedMeasured3DMass)
            flags.Add("MASS3D_UNUSED");
        if (spec.Mods.Mass3D.HasMeasured3D
            && (!SafeMath.IsFinite(snap.ComXMeters) || !SafeMath.IsFinite(snap.ComYMeters)
                || !SafeMath.IsFinite(snap.ComZMeters) || !SafeMath.IsFinite(snap.RollInertia)))
            flags.Add("MASS3D_NAN");
        if (holdSec < 12.0)
            flags.Add($"HOLD({holdSec:F0}s)");

        return new MatrixRow(
            Key: spec.Key,
            Group: spec.Group,
            Action: ShortAction(spec.Archetype.Action),
            MassKg: snap.WeaponMassKg,
            Ip: snap.PitchInertia,
            BoreHm: snap.BoreOffsetM * 1000.0,
            PTotNs: snap.TotalImpulseNs,
            ErJ: snap.FreeRecoilEnergyJ,
            SingleFlipDeg: pkFlip1,
            SingleClimbDeg: climb1,
            SingleZMm: pkZ1,
            SingleShockDeg: pkSh1,
            BurstRounds: spec.BurstRounds,
            BurstClimbDeg: burstClimb,
            BurstYawSpanDeg: burstYawSpan,
            BurstPeakShockDeg: burstPeakShock,
            EndSplitDeg: endSplit,
            StamPerRd: stamPct,
            HoldSec: holdSec,
            AdsMult: hndl.AdsSpeedMult,
            UiVert: ui.VerticalScore,
            UiHoriz: ui.HorizontalScore,
            Flags: string.Join(",", flags));
    }

    private static string ShortAction(ActionType a) => a switch
    {
        ActionType.DirectImpingement => "DI",
        ActionType.ShortStrokePiston => "SSP",
        ActionType.LongStrokePiston => "LSP",
        ActionType.BalancedAction => "Bal",
        ActionType.ShortRecoilBarrel => "SRB",
        ActionType.ConstantRecoil => "CstR",
        ActionType.DelayedBlowback => "DlyB",
        ActionType.StraightBlowback => "Blow",
        ActionType.RedirectedBolt => "Vect",
        ActionType.BoltAction => "Bolt",
        ActionType.PistolTiltBarrel => "PstT",
        _ => a.ToString(),
    };

    private static void PrintTable(string title, List<MatrixRow> rows)
    {
        Console.WriteLine($"\n--- {title} ---");
        Console.WriteLine(
            $"{"Weapon",-28} {"Act",-4} {"Mass",5} {"I_p",5} {"h",4} {"pTot",5} {"E_r",5} | " +
            $"{"F1",5} {"C1",5} {"Z1",4} {"Sh1",4} | " +
            $"{"BstC",6} {"BstY",5} {"ShB",4} {"EndS",4} | " +
            $"{"Stm%",4} {"Hld",4} {"ADS",4} {"UI V/H",7} | Flags");
        Console.WriteLine(new string('-', 152));
        foreach (MatrixRow r in rows)
        {
            string key = r.Key.Length > 28 ? r.Key.Substring(0, 28) : r.Key;
            Console.WriteLine(
                $"{key,-28} {r.Action,-4} {r.MassKg,5:F2} {r.Ip,5:F2} {r.BoreHm,4:F0} {r.PTotNs,5:F1} {r.ErJ,5:F1} | " +
                $"{r.SingleFlipDeg,5:F2} {r.SingleClimbDeg,5:F2} {r.SingleZMm,4:F0} {r.SingleShockDeg,4:F2} | " +
                $"{r.BurstClimbDeg,6:F2} {r.BurstYawSpanDeg,5:F2} {r.BurstPeakShockDeg,4:F2} {r.EndSplitDeg,4:F2} | " +
                $"{r.StamPerRd,4:F1} {r.HoldSec,4:F0} {r.AdsMult,4:F2} {r.UiVert,3:F0}/{r.UiHoriz,-3:F0} | {r.Flags}");
        }
    }

    private static void PrintMatchedPairChecks(List<MatrixRow> rows)
    {
        Console.WriteLine("\n--- Matched Bolt vs Semi-Auto Diagnostic Ratios ---");
        void CheckPair(string boltKey, string semiKey)
        {
            MatrixRow? b = rows.FirstOrDefault(r => r.Key == boltKey);
            MatrixRow? s = rows.FirstOrDefault(r => r.Key == semiKey);
            if (b == null || s == null) return;
            double cRatio = b.SingleClimbDeg / Math.Max(0.01, s.SingleClimbDeg);
            double fRatio = b.SingleFlipDeg / Math.Max(0.01, s.SingleFlipDeg);
            string tag = cRatio > 1.8 ? " [CLIFF!]" : " [OK]";
            Console.WriteLine($"  {boltKey} vs {semiKey}: Climb1 {b.SingleClimbDeg:F2}d / {s.SingleClimbDeg:F2}d = {cRatio:F2}x | Flip1 {b.SingleFlipDeg:F2}d / {s.SingleFlipDeg:F2}d = {fRatio:F2}x{tag}");
        }
        CheckPair("Mosin Carbine 514mm (3D)", "SVT-40 7.62x54R (Match)");
        CheckPair("MP-43-1C 12ga (Break)", "MP-153 12ga (Semi 3D)");
        CheckPair("AXMC .338 LM (Bolt 3D)", "Mk-18 .338 LM (Match)");
    }

    private static void PrintMass3DSanityChecks(List<MatrixSpec> specs, List<MatrixRow> rows)
    {
        var mass3DSpecs = new List<(MatrixSpec Spec, MatrixRow Row, WeaponPhysicsSnapshot Snap)>();
        for (int i = 0; i < specs.Count && i < rows.Count; i++)
        {
            if (specs[i].Mods.Mass3D.HasMeasured3D)
            {
                var snap = PhysicsSynthesizer.Synthesize(specs[i].Archetype, specs[i].Ammo, specs[i].Mods, new AdvancedMultipliers());
                mass3DSpecs.Add((specs[i], rows[i], snap));
            }
        }
        if (mass3DSpecs.Count == 0)
            return;

        Console.WriteLine($"\n--- Mass3D Canonical Rig Sanity Checks ({mass3DSpecs.Count} specs) ---");
        foreach (var (spec, row, snap) in mass3DSpecs)
        {
            string status = snap.UsedMeasured3DMass ? "OK" : "FALLBACK!";
            Console.WriteLine(
                $"  {spec.Key,-28} [{status}] CoM=({snap.ComXMeters * 100:+0.0;-0.0;0.0},{snap.ComYMeters * 100:+0.0;-0.0;0.0},{snap.ComZMeters * 100:0.0})cm | " +
                $"I_r={snap.RollInertia:F3} TopH={snap.TopHeavyLoad * 100:F0}% Keel={snap.KeelStabilityBonus * 100:F0}% | " +
                $"Muz={snap.ActiveMuzzleType}(-{snap.BrakeReductionPct:F0}%) Hold={row.HoldSec:F0}s ADS={row.AdsMult:F2}x");
        }
    }

    private static void PrintArsenalDistributions(List<MatrixRow> rows)
    {
        if (rows.Count == 0) return;
        Console.WriteLine("\n--- Vanilla Arsenal Summary Extremes ---");
        MatrixRow maxClimb1 = rows.OrderByDescending(r => r.SingleClimbDeg).First();
        MatrixRow maxShockB = rows.OrderByDescending(r => r.BurstPeakShockDeg).First();
        MatrixRow maxStam = rows.OrderByDescending(r => r.StamPerRd).First();
        MatrixRow maxSplit = rows.OrderByDescending(r => r.EndSplitDeg).First();
        MatrixRow minHold = rows.OrderBy(r => r.HoldSec).First();
        Console.WriteLine($"  Max 1-shot Climb : {maxClimb1.Key} = {maxClimb1.SingleClimbDeg:F2}d (M={maxClimb1.MassKg:F2}kg, E_r={maxClimb1.ErJ:F1}J)");
        Console.WriteLine($"  Max Burst Shock  : {maxShockB.Key} = {maxShockB.BurstPeakShockDeg:F2}d (E_r={maxShockB.ErJ:F1}J, Act={maxShockB.Action})");
        Console.WriteLine($"  Max Stam/rd      : {maxStam.Key} = {maxStam.StamPerRd:F1}%/rd (E_r={maxStam.ErJ:F1}J)");
        Console.WriteLine($"  Max EndSplit     : {maxSplit.Key} = {maxSplit.EndSplitDeg:F2}d (I_p={maxSplit.Ip:F2})");
        Console.WriteLine($"  Min ADS Hold     : {minHold.Key} = {minHold.HoldSec:F1}s (M={minHold.MassKg:F2}kg, ADS={minHold.AdsMult:F2}x)");
    }

    private static void WriteCsv(string path, List<MatrixRow> rows)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var sb = new StringBuilder();
        sb.AppendLine("Key,Group,Action,MassKg,Ip,BoreHm,PTotNs,ErJ,SingleFlipDeg,SingleClimbDeg,SingleZMm,SingleShockDeg,BurstRounds,BurstClimbDeg,BurstYawSpanDeg,BurstPeakShockDeg,EndSplitDeg,StamPctPerRd,HoldSec,AdsMult,UiVert,UiHoriz,Flags");
        foreach (MatrixRow r in rows)
        {
            string k = r.Key.Replace("\"", "\"\"");
            string f = r.Flags.Replace("\"", "\"\"");
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "\"{0}\",{1},{2},{3:F3},{4:F3},{5:F2},{6:F3},{7:F2},{8:F3},{9:F3},{10:F2},{11:F3},{12},{13:F3},{14:F3},{15:F3},{16:F3},{17:F3},{18:F2},{19:F3},{20:F3},{21:F3},\"{22}\"",
                k, r.Group, r.Action, r.MassKg, r.Ip, r.BoreHm, r.PTotNs, r.ErJ,
                r.SingleFlipDeg, r.SingleClimbDeg, r.SingleZMm, r.SingleShockDeg,
                r.BurstRounds, r.BurstClimbDeg, r.BurstYawSpanDeg, r.BurstPeakShockDeg,
                r.EndSplitDeg, r.StamPerRd, r.HoldSec, r.AdsMult, r.UiVert, r.UiHoriz, f));
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void PrintDiffAgainstBaseline(string baselineCsvPath, List<MatrixRow> current)
    {
        if (!File.Exists(baselineCsvPath))
        {
            Console.Error.WriteLine($"Baseline CSV not found: '{baselineCsvPath}'");
            return;
        }

        var baseMap = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string[] lines = File.ReadAllLines(baselineCsvPath);
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            string[] cols = ParseCsvLine(lines[i]);
            if (cols.Length >= 22)
                baseMap[cols[0]] = cols;
        }

        static double D(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;

        Console.WriteLine($"\n=== BEFORE vs AFTER Calibration Diff (Baseline: {Path.GetFileName(baselineCsvPath)}) ===");
        Console.WriteLine($"{"Weapon",-28} | {"h (mm)",11} | {"C1 (deg)",13} | {"BstC (deg)",13} | {"ShB (deg)",11} | {"Stm%/rd",11} | {"EndS",9} | {"UI V/H",15}");
        Console.WriteLine(new string('-', 128));

        foreach (MatrixRow r in current.Where(x => x.Group == "Canonical"))
        {
            if (!baseMap.TryGetValue(r.Key, out string[]? b)) continue;
            double bh = D(b[5]), bc1 = D(b[9]), bbc = D(b[13]), bsh = D(b[15]), bes = D(b[16]), bst = D(b[17]), buv = D(b[20]), buh = D(b[21]);
            string key = r.Key.Length > 28 ? r.Key.Substring(0, 28) : r.Key;
            Console.WriteLine(
                $"{key,-28} | {bh,4:F0}->{r.BoreHm,-4:F0}   | {bc1,5:F2}->{r.SingleClimbDeg,-5:F2} | {bbc,5:F1}->{r.BurstClimbDeg,-5:F1} | " +
                $"{bsh,4:F2}->{r.BurstPeakShockDeg,-4:F2} | {bst,4:F1}->{r.StamPerRd,-4:F1} | {bes,4:F2}->{r.EndSplitDeg,-3:F2} | " +
                $"{buv,3:F0}/{buh,-3:F0}->{r.UiVert,3:F0}/{r.UiHoriz,-3:F0}");
        }
    }

    private static string[] ParseCsvLine(string line)
    {
        var result = new List<string>(24);
        var cur = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else cur.Append(c);
            }
            else
            {
                if (c == '"') inQuotes = true;
                else if (c == ',') { result.Add(cur.ToString()); cur.Clear(); }
                else cur.Append(c);
            }
        }
        result.Add(cur.ToString());
        return result.ToArray();
    }

    internal static List<MatrixSpec> BuildCanonicalMatrix()
    {
        var list = new List<MatrixSpec>();

        // 1. UCP 4.6x30 pistol (0.87 kg)
        list.Add(new MatrixSpec("UCP 4.6x30 (Pistol)", "Canonical",
            new WeaponArchetype { Name = "UCP", Action = ActionType.PistolTiltBarrel, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.025, BcgMassKg = 0.28, BcgHeightOffsetM = 0.003, RefBarrelLengthIn = 5.1, DefaultStockType = StockType.FoldedOrNone },
            new AmmoPhysicsInput { Name = "4.6x30 Action SX", Caliber = "Caliber46x30", BulletMassGrams = 2.0, InitialSpeedMps = 690, CartridgeWeightKg = 0.007, BulletDiameterMm = 4.6 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.87, DirectSpeedFactor = 1.084, BarrelLengthIn = 5.1, PresetBarrelLengthIn = 5.1, RefBarrelLengthIn = 5.1, BarrelWeightKg = 0.17, AmmoMassKg = 0.14, StockType = StockType.FoldedOrNone, MeasuredMuzzleDistM = 0.252, TotalErgonomics = 88 },
            HasAuto: false, BurstRounds: 6));

        // 2. Glock 19X 9x19 pistol
        list.Add(new MatrixSpec("Glock 19X 9x19 (Pistol)", "Canonical",
            new WeaponArchetype { Name = "Glock 19X", Action = ActionType.PistolTiltBarrel, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.019, BcgMassKg = 0.34, BcgHeightOffsetM = 0.002, RefBarrelLengthIn = 4.0, DefaultStockType = StockType.FoldedOrNone },
            new AmmoPhysicsInput { Name = "9x19 Pst", Caliber = "Caliber9x19PARA", BulletMassGrams = 5.4, InitialSpeedMps = 457, CartridgeWeightKg = 0.012, BulletDiameterMm = 9.0 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 0.95, BarrelLengthIn = 4.0, PresetBarrelLengthIn = 4.0, RefBarrelLengthIn = 4.0, BarrelWeightKg = 0.12, AmmoMassKg = 0.20, StockType = StockType.FoldedOrNone, MeasuredMuzzleDistM = 0.23, TotalErgonomics = 85 },
            HasAuto: false, BurstRounds: 6));

        // 3. MK23 .45 ACP pistol
        list.Add(new MatrixSpec("MK23 .45 ACP (Pistol)", "Canonical",
            new WeaponArchetype { Name = "MK23 .45", Action = ActionType.PistolTiltBarrel, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.028, BcgMassKg = 0.42, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 5.9, DefaultStockType = StockType.FoldedOrNone },
            new AmmoPhysicsInput { Name = ".45 Match FMJ", Caliber = "Caliber1143x23ACP", BulletMassGrams = 10.7, InitialSpeedMps = 340, CartridgeWeightKg = 0.020, BulletDiameterMm = 11.43 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.25, BarrelLengthIn = 5.9, PresetBarrelLengthIn = 5.9, RefBarrelLengthIn = 5.9, BarrelWeightKg = 0.18, AmmoMassKg = 0.24, StockType = StockType.FoldedOrNone, MeasuredMuzzleDistM = 0.26, TotalErgonomics = 72 },
            HasAuto: false, BurstRounds: 6));

        // 4. Desert Eagle L5 .50 AE magnum pistol
        list.Add(new MatrixSpec("Deagle L5 .50 AE (Mag)", "Canonical",
            new WeaponArchetype { Name = "Deagle .50 AE", Action = ActionType.ShortStrokePiston, Rpm = 300, IsPistol = true, BoreOffsetInlineM = 0.032, BcgMassKg = 0.56, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 5.0, DefaultStockType = StockType.FoldedOrNone },
            new AmmoPhysicsInput { Name = ".50 AE FMJ", Caliber = "Caliber127x33", BulletMassGrams = 19.4, InitialSpeedMps = 470, CartridgeWeightKg = 0.032, BulletDiameterMm = 12.7 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.85, BarrelLengthIn = 5.0, PresetBarrelLengthIn = 5.0, RefBarrelLengthIn = 5.0, BarrelWeightKg = 0.36, AmmoMassKg = 0.22, StockType = StockType.FoldedOrNone, MeasuredMuzzleDistM = 0.27, TotalErgonomics = 64 },
            HasAuto: false, BurstRounds: 5));

        // 5. APS 9x18 with APB wire stock (upper-pocket 3D drop=75mm)
        list.Add(new MatrixSpec("APS 9x18 (Wire 3D)", "Canonical",
            new WeaponArchetype { Name = "APS", Action = ActionType.StraightBlowback, Rpm = 750, IsPistol = true, BoreOffsetInlineM = 0.024, BcgMassKg = 0.28, BcgHeightOffsetM = 0.003, RefBarrelLengthIn = 5.5, DefaultStockType = StockType.FoldedOrNone },
            new AmmoPhysicsInput { Name = "9x18 HT", Caliber = "Caliber9x18PM", BulletMassGrams = 7.5, InitialSpeedMps = 305, CartridgeWeightKg = 0.011, BulletDiameterMm = 9.2 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 1.38, DirectSpeedFactor = 0.955, BarrelLengthIn = 5.5, PresetBarrelLengthIn = 5.5, RefBarrelLengthIn = 5.5, BarrelWeightKg = 0.14, StockWeightKg = 0.15, AmmoMassKg = 0.20, StockType = StockType.WireOrFolding, StockRecoilPct = -27, MeasuredLopM = 0.354, MeasuredButtpadDropM = 0.075, MeasuredMuzzleDistM = 0.541, TotalErgonomics = 73 },
            HasAuto: true, BurstRounds: 15));

        // 6. FN P90 5.7x28 Bullpup
        list.Add(new MatrixSpec("FN P90 5.7x28 (Bullpup)", "Canonical",
            new WeaponArchetype { Name = "P90", Action = ActionType.StraightBlowback, Rpm = 900, IsBullpup = true, BoreOffsetInlineM = 0.017, BcgMassKg = 0.42, BcgHeightOffsetM = 0.000, RefBarrelLengthIn = 10.4, DefaultStockType = StockType.Inline, HasIntegralStock = true },
            new AmmoPhysicsInput { Name = "5.7x28 SS190", Caliber = "Caliber57x28", BulletMassGrams = 2.0, InitialSpeedMps = 716, CartridgeWeightKg = 0.006, BulletDiameterMm = 5.7 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.27, BarrelLengthIn = 10.4, PresetBarrelLengthIn = 10.4, RefBarrelLengthIn = 10.4, BarrelWeightKg = 0.42, AmmoMassKg = 0.30, StockType = StockType.Inline, StockRecoilPct = -22, HandguardReachM = 0.10, MeasuredMuzzleDistM = 0.51, TotalErgonomics = 74 },
            HasAuto: true, BurstRounds: 15));

        // 7. UZI PRO SMG 9x19 QuakeMaker (1075 RPM, Wire/Folder, from real Factory raid!)
        list.Add(new MatrixSpec("UZI PRO 9x19 (1075 RPM)", "Canonical",
            new WeaponArchetype { Name = "UZI PRO SMG", Action = ActionType.StraightBlowback, Rpm = 1075, BoreOffsetInlineM = 0.018, BcgMassKg = 0.48, BcgHeightOffsetM = 0.004, RefBarrelLengthIn = 4.5, DefaultStockType = StockType.WireOrFolding },
            new AmmoPhysicsInput { Name = "9x19 QuakeMaker", Caliber = "Caliber9x19PARA", BulletMassGrams = 11.99, InitialSpeedMps = 290, CartridgeWeightKg = 0.015, BulletDiameterMm = 9.0 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.24, DirectSpeedFactor = 1.130, BarrelLengthIn = 9.4, PresetBarrelLengthIn = 9.4, RefBarrelLengthIn = 4.5, BarrelWeightKg = 0.29, StockWeightKg = 0.38, AmmoMassKg = 0.31, OpticWeightKg = 0.54, StockType = StockType.WireOrFolding, StockRecoilPct = -21.5, HandguardReachM = 0.239, MeasuredLopM = 0.318, MeasuredButtpadDropM = 0.020, MeasuredMuzzleDistM = 0.580, TotalErgonomics = 87 },
            HasAuto: true, BurstRounds: 14));

        // 8. SR-3M 9x39 NoStock 3D (from real Factory raid: L_muz=45.3cm, reach=22.4cm!)
        list.Add(new MatrixSpec("SR-3M 9x39 (NoStock 3D)", "Canonical",
            new WeaponArchetype { Name = "SR-3M", Action = ActionType.LongStrokePiston, Rpm = 900, BoreOffsetInlineM = 0.017, BcgMassKg = 0.36, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 7.9, DefaultStockType = StockType.WireOrFolding },
            new AmmoPhysicsInput { Name = "9x39 FMJ", Caliber = "Caliber9x39", BulletMassGrams = 15.5, InitialSpeedMps = 330, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.0 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.25, BarrelLengthIn = 8.4, PresetBarrelLengthIn = 8.4, RefBarrelLengthIn = 7.9, BarrelWeightKg = 0.52, AmmoMassKg = 0.67, OpticWeightKg = 0.36, StockType = StockType.FoldedOrNone, HandguardReachM = 0.224, MeasuredMuzzleDistM = 0.453, TotalErgonomics = 50 },
            HasAuto: true, BurstRounds: 15));

        // 9. M4A1 5.56 Inline 3D (upper-pocket 3D drop=28mm)
        list.Add(new MatrixSpec("M4A1 5.56 (Inline 3D)", "Canonical",
            new WeaponArchetype { Name = "M4A1 14.5\"", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, BcgHeightOffsetM = 0.002, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "5.56x45 M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.85, BarrelLengthIn = 14.5, PresetBarrelLengthIn = 14.5, RefBarrelLengthIn = 16.0, BarrelVelocityPct = -4.0, BarrelWeightKg = 0.51, MuzzleType = MuzzleType.FlashHider, MuzzleRecoilPct = -5.0, MuzzleWeightKg = 0.06, StockType = StockType.Inline, StockRecoilPct = -22.0, StockWeightKg = 0.47, HandguardReachM = 0.26, MeasuredLopM = 0.31, MeasuredButtpadDropM = 0.028, MeasuredMuzzleDistM = 0.78, TotalErgonomics = 58, AmmoMassKg = 0.36 },
            HasAuto: true, BurstRounds: 15));

        // 10. M4A1 5.56 Meta (Brake + Foregrip + Inline 3D)
        list.Add(new MatrixSpec("M4A1 5.56 (Meta Brake)", "Canonical",
            new WeaponArchetype { Name = "M4A1 Meta", Action = ActionType.DirectImpingement, Rpm = 800, BoreOffsetInlineM = 0.019, BcgMassKg = 0.33, BcgHeightOffsetM = 0.002, RefBarrelLengthIn = 16.0, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "5.56x45 M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.20, BarrelLengthIn = 16.0, PresetBarrelLengthIn = 16.0, RefBarrelLengthIn = 16.0, BarrelWeightKg = 0.78, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -14.0, MuzzleWeightKg = 0.12, StockType = StockType.Inline, StockRecoilPct = -30.0, StockWeightKg = 0.52, HasButtpad = true, ButtpadRecoilPct = -5.0, ForegripStyle = ForegripStyle.Vertical, ForegripRecoilPct = -4.0, HandguardReachM = 0.32, MeasuredLopM = 0.32, MeasuredButtpadDropM = 0.026, MeasuredMuzzleDistM = 0.84, TotalErgonomics = 64, AmmoMassKg = 0.36 },
            HasAuto: true, BurstRounds: 15));

        // 11. AK-74M 5.45x39
        list.Add(new MatrixSpec("AK-74M 5.45 (Brake)", "Canonical",
            new WeaponArchetype { Name = "AK-74M", Action = ActionType.LongStrokePiston, Rpm = 650, BoreOffsetInlineM = 0.020, BcgMassKg = 0.47, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "5.45x39 PS", Caliber = "Caliber545x39", BulletMassGrams = 3.4, InitialSpeedMps = 890, CartridgeWeightKg = 0.010, BulletDiameterMm = 5.45 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.90, BarrelLengthIn = 16.3, PresetBarrelLengthIn = 16.3, RefBarrelLengthIn = 16.3, BarrelWeightKg = 0.66, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -7.0, MuzzleWeightKg = 0.10, StockType = StockType.Inline, StockRecoilPct = -22.0, StockWeightKg = 0.35, HandguardReachM = 0.27, MeasuredLopM = 0.32, MeasuredButtpadDropM = 0.025, MeasuredMuzzleDistM = 0.85, TotalErgonomics = 49, AmmoMassKg = 0.30 },
            HasAuto: true, BurstRounds: 15));

        // 12. RPK-16 5.45 Suppressed Drum (upper-pocket 3D drop=32mm)
        list.Add(new MatrixSpec("RPK-16 5.45 (Drum+Can 3D)", "Canonical",
            new WeaponArchetype { Name = "RPK-16", Action = ActionType.LongStrokePiston, Rpm = 650, BoreOffsetInlineM = 0.020, BcgMassKg = 0.47, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "5.45x39 7N40", Caliber = "Caliber545x39", BulletMassGrams = 3.65, InitialSpeedMps = 915, CartridgeWeightKg = 0.011, BulletDiameterMm = 5.45 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 6.59, DirectSpeedFactor = 0.946, BarrelLengthIn = 14.6, PresetBarrelLengthIn = 14.6, RefBarrelLengthIn = 16.3, BarrelWeightKg = 0.54, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -7.0, MuzzleWeightKg = 0.70, MuzzleBackpressure = 0.41, StockType = StockType.Inline, StockRecoilPct = -24.0, StockWeightKg = 0.40, ForegripStyle = ForegripStyle.Canted45, ForegripRecoilPct = -2.5, HandguardReachM = 0.291, MeasuredLopM = 0.276, MeasuredButtpadDropM = 0.032, MeasuredMuzzleDistM = 0.798, OpticWeightKg = 0.71, FrontAccessoryWeightKg = 0.35, FrontAccessoryCount = 1, AmmoMassKg = 1.03, TotalErgonomics = 37 },
            HasAuto: true, BurstRounds: 15));

        // 13. AKMS 7.62x39 Wire/Folder (upper-pocket 3D drop=44mm)
        list.Add(new MatrixSpec("AKMS 7.62x39 (Wire 3D)", "Canonical",
            new WeaponArchetype { Name = "AKMS", Action = ActionType.LongStrokePiston, Rpm = 600, BoreOffsetInlineM = 0.022, BcgMassKg = 0.52, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.DropComb },
            new AmmoPhysicsInput { Name = "7.62x39 SP", Caliber = "Caliber762x39", BulletMassGrams = 7.9, InitialSpeedMps = 772, CartridgeWeightKg = 0.016, BulletDiameterMm = 7.62 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.81, DirectSpeedFactor = 1.018, BarrelLengthIn = 16.9, PresetBarrelLengthIn = 16.9, RefBarrelLengthIn = 16.3, BarrelWeightKg = 0.52, StockType = StockType.WireOrFolding, StockRecoilPct = -19.5, StockWeightKg = 0.60, HandguardReachM = 0.294, MeasuredLopM = 0.321, MeasuredButtpadDropM = 0.044, MeasuredMuzzleDistM = 0.889, AmmoMassKg = 0.30, TotalErgonomics = 60 },
            HasAuto: true, BurstRounds: 15));

        // 14. SPEAR 6.8x51
        list.Add(new MatrixSpec("SPEAR 6.8x51 (Brake)", "Canonical",
            new WeaponArchetype { Name = "SPEAR 6.8", Action = ActionType.ShortStrokePiston, Rpm = 800, BoreOffsetInlineM = 0.018, BcgMassKg = 0.44, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 13.0, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "6.8x51 Hybrid", Caliber = "Caliber68x51", BulletMassGrams = 8.75, InitialSpeedMps = 914, CartridgeWeightKg = 0.021, BulletDiameterMm = 6.8 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.65, BarrelLengthIn = 13.0, PresetBarrelLengthIn = 13.0, RefBarrelLengthIn = 13.0, BarrelWeightKg = 0.68, MuzzleType = MuzzleType.MuzzleBrake, MuzzleRecoilPct = -10.0, MuzzleWeightKg = 0.14, StockType = StockType.Inline, StockRecoilPct = -24.0, StockWeightKg = 0.46, HandguardReachM = 0.29, MeasuredLopM = 0.32, MeasuredButtpadDropM = 0.026, MeasuredMuzzleDistM = 0.78, AmmoMassKg = 0.42, TotalErgonomics = 48 },
            HasAuto: true, BurstRounds: 15));

        // 15. AK-308 7.62x51 QD Can (upper-pocket 3D drop=18mm PT-1)
        list.Add(new MatrixSpec("AK-308 7.62x51 (Can 3D)", "Canonical",
            new WeaponArchetype { Name = "AK-308", Action = ActionType.LongStrokePiston, Rpm = 700, BoreOffsetInlineM = 0.020, BcgMassKg = 0.56, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 16.3, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "7.62x51 M61", Caliber = "Caliber762x51", BulletMassGrams = 9.75, InitialSpeedMps = 833, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.62 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 5.51, DirectSpeedFactor = 1.026, BarrelLengthIn = 17.1, PresetBarrelLengthIn = 17.1, RefBarrelLengthIn = 16.3, BarrelWeightKg = 0.52, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -4.0, MuzzleWeightKg = 0.91, MuzzleBackpressure = 0.38, StockType = StockType.Inline, StockRecoilPct = -25.0, StockWeightKg = 0.32, ForegripStyle = ForegripStyle.Vertical, ForegripRecoilPct = -3.5, HandguardReachM = 0.275, MeasuredLopM = 0.283, MeasuredButtpadDropM = 0.018, MeasuredMuzzleDistM = 0.858, AmmoMassKg = 0.58, TotalErgonomics = 45 },
            HasAuto: true, BurstRounds: 15));

        // 16. M249 SAW 5.56 Standing Offhand
        list.Add(new MatrixSpec("M249 SAW 5.56 (Stand)", "Canonical",
            new WeaponArchetype { Name = "M249 SAW", Action = ActionType.LongStrokePiston, Rpm = 850, BoreOffsetInlineM = 0.022, BcgMassKg = 0.72, BcgHeightOffsetM = 0.006, RefBarrelLengthIn = 18.0, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "5.56x45 M855A1", Caliber = "Caliber556x45NATO", BulletMassGrams = 4.0, InitialSpeedMps = 945, CartridgeWeightKg = 0.012, BulletDiameterMm = 5.56 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 9.60, BarrelLengthIn = 18.0, PresetBarrelLengthIn = 18.0, RefBarrelLengthIn = 18.0, BarrelWeightKg = 2.49, StockType = StockType.Inline, StockRecoilPct = -22.0, StockWeightKg = 0.65, HandguardReachM = 0.30, MeasuredLopM = 0.34, MeasuredButtpadDropM = 0.028, MeasuredMuzzleDistM = 1.02, AmmoMassKg = 2.40, TotalErgonomics = 22 },
            HasAuto: true, BurstRounds: 20));

        // 17. PKM 7.62x54R Standing Offhand
        list.Add(new MatrixSpec("PKM 7.62x54R (Stand)", "Canonical",
            new WeaponArchetype { Name = "PKM", Action = ActionType.LongStrokePiston, Rpm = 650, BoreOffsetInlineM = 0.024, BcgMassKg = 0.95, BcgHeightOffsetM = 0.008, RefBarrelLengthIn = 23.8, DefaultStockType = StockType.DropComb },
            new AmmoPhysicsInput { Name = "7.62x54R T-46M", Caliber = "Caliber762x54R", BulletMassGrams = 9.6, InitialSpeedMps = 800, CartridgeWeightKg = 0.025, BulletDiameterMm = 7.92 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 11.52, BarrelLengthIn = 23.8, PresetBarrelLengthIn = 23.8, RefBarrelLengthIn = 23.8, BarrelWeightKg = 2.40, StockType = StockType.DropComb, StockRecoilPct = -22.0, StockWeightKg = 0.80, HandguardReachM = 0.24, MeasuredLopM = 0.34, MeasuredButtpadDropM = 0.040, MeasuredMuzzleDistM = 1.15, AmmoMassKg = 2.50, TotalErgonomics = 16 },
            HasAuto: true, BurstRounds: 15));

        // 18. Mosin Carbine 514mm (upper-pocket 3D drop=50mm)
        var mosinAmmo = new AmmoPhysicsInput { Name = "7.62x54R T-46M", Caliber = "Caliber762x54R", BulletMassGrams = 9.6, InitialSpeedMps = 800, CartridgeWeightKg = 0.025, BulletDiameterMm = 7.92 };
        var mosinMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.54, DirectSpeedFactor = 0.838, BarrelLengthIn = 20.2, PresetBarrelLengthIn = 20.2, RefBarrelLengthIn = 20.0, BarrelWeightKg = 1.50, StockWeightKg = 0.85, AmmoMassKg = 0.125, StockType = StockType.DropComb, StockRecoilPct = -19.0, HandguardReachM = 0.24, MeasuredLopM = 0.334, MeasuredButtpadDropM = 0.050, MeasuredMuzzleDistM = 1.046, TotalErgonomics = 20 };
        list.Add(new MatrixSpec("Mosin Carbine 514mm (3D)", "Canonical",
            new WeaponArchetype { Name = "Mosin Carbine", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.021, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb },
            mosinAmmo, mosinMods, HasAuto: false, BurstRounds: 1));

        // 19. SVT-40 7.62x54R (EXACT mass/ammo/drop twin of Mosin Carbine -> tests Bolt vs Semi parity!)
        list.Add(new MatrixSpec("SVT-40 7.62x54R (Match)", "Canonical",
            new WeaponArchetype { Name = "SVT-40 Match", Action = ActionType.ShortStrokePiston, Rpm = 60, BoreOffsetInlineM = 0.021, BcgMassKg = 0.46, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb },
            mosinAmmo, mosinMods, HasAuto: false, BurstRounds: 1));

        // 20. Cursed 220mm Obrez Mosin (NoStock, IPB -49%)
        list.Add(new MatrixSpec("Obrez Mosin 220mm (NoStk)", "Canonical",
            new WeaponArchetype { Name = "Obrez Mosin", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.021, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb },
            mosinAmmo,
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.88, DirectSpeedFactor = 0.548, BarrelLengthIn = 8.66, PresetBarrelLengthIn = 8.66, RefBarrelLengthIn = 20.0, BarrelWeightKg = 0.90, OpticWeightKg = 0.775, AmmoMassKg = 0.125, StockType = StockType.FoldedOrNone, HandguardReachM = 0.16, MeasuredMuzzleDistM = 0.42, TotalErgonomics = 28 },
            HasAuto: false, BurstRounds: 1));

        // 21. VPO-215 .366 TKM (3D drop=75mm from Factory raid)
        list.Add(new MatrixSpec("VPO-215 .366 TKM (3D)", "Canonical",
            new WeaponArchetype { Name = "VPO-215", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.021, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.DropComb },
            new AmmoPhysicsInput { Name = ".366 Geksa", Caliber = "Caliber366TKM", BulletMassGrams = 15.5, InitialSpeedMps = 550, CartridgeWeightKg = 0.020, BulletDiameterMm = 9.5 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.10, DirectSpeedFactor = 0.951, BarrelLengthIn = 14.2, PresetBarrelLengthIn = 14.2, RefBarrelLengthIn = 20.0, BarrelWeightKg = 1.20, StockWeightKg = 0.85, OpticWeightKg = 0.82, AmmoMassKg = 0.06, StockType = StockType.DropComb, StockRecoilPct = -28.0, HandguardReachM = 0.244, MeasuredLopM = 0.346, MeasuredButtpadDropM = 0.053, MeasuredMuzzleDistM = 0.849, TotalErgonomics = 54 },
            HasAuto: false, BurstRounds: 1));

        // 22. MP-43-1C 12ga Double-Barrel (from Factory raid)
        list.Add(new MatrixSpec("MP-43-1C 12ga (Break)", "Canonical",
            new WeaponArchetype { Name = "MP-43-1C", Action = ActionType.BoltAction, Rpm = 900, BoreOffsetInlineM = 0.023, BcgMassKg = 0.0, IsSmoothbore = true, RiflingTwistM = 0.0, RefBarrelLengthIn = 18.5, DefaultStockType = StockType.DropComb, HasIntegralStock = true },
            new AmmoPhysicsInput { Name = "12/70 5.25mm", Caliber = "Caliber12g", BulletMassGrams = 0.74, ProjectileCount = 8, InitialSpeedMps = 330, CartridgeWeightKg = 0.045, BulletDiameterMm = 18.5 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.57, DirectSpeedFactor = 1.152, BarrelLengthIn = 28.5, PresetBarrelLengthIn = 28.5, RefBarrelLengthIn = 18.5, BarrelWeightKg = 1.60, StockWeightKg = 0.45, AmmoMassKg = 0.09, StockType = StockType.DropComb, StockRecoilPct = -22.0, HandguardReachM = 0.225, MeasuredMuzzleDistM = 1.116, TotalErgonomics = 35 },
            HasAuto: false, BurstRounds: 2));

        // 23. MP-153 12ga Semi-Auto (3D drop=79mm from Factory raid)
        list.Add(new MatrixSpec("MP-153 12ga (Semi 3D)", "Canonical",
            new WeaponArchetype { Name = "MP-153", Action = ActionType.LongStrokePiston, Rpm = 40, BoreOffsetInlineM = 0.022, BcgMassKg = 0.58, BcgHeightOffsetM = 0.007, IsSmoothbore = true, RiflingTwistM = 0.0, RefBarrelLengthIn = 18.5, DefaultStockType = StockType.DropComb },
            new AmmoPhysicsInput { Name = "12/70 7mm", Caliber = "Caliber12g", BulletMassGrams = 0.09, ProjectileCount = 8, InitialSpeedMps = 415, CartridgeWeightKg = 0.045, BulletDiameterMm = 18.5 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.26, DirectSpeedFactor = 1.125, BarrelLengthIn = 26.0, PresetBarrelLengthIn = 26.0, RefBarrelLengthIn = 18.5, BarrelWeightKg = 1.25, StockWeightKg = 0.46, OpticWeightKg = 0.39, AmmoMassKg = 0.15, StockType = StockType.DropComb, StockRecoilPct = -24.0, HandguardReachM = 0.324, MeasuredLopM = 0.340, MeasuredButtpadDropM = 0.057, MeasuredMuzzleDistM = 1.155, TotalErgonomics = 45 },
            HasAuto: false, BurstRounds: 4));

        // 24. Saiga-12K 12ga 7mm Buckshot
        list.Add(new MatrixSpec("Saiga-12K 12ga (Semi)", "Canonical",
            new WeaponArchetype { Name = "Saiga-12K", Action = ActionType.LongStrokePiston, Rpm = 240, BoreOffsetInlineM = 0.022, BcgMassKg = 0.58, BcgHeightOffsetM = 0.007, IsSmoothbore = true, RiflingTwistM = 0.0, RefBarrelLengthIn = 18.5, DefaultStockType = StockType.DropComb },
            new AmmoPhysicsInput { Name = "12/70 7mm", Caliber = "Caliber12g", BulletMassGrams = 32.0, ProjectileCount = 1, InitialSpeedMps = 415, CartridgeWeightKg = 0.045, BulletDiameterMm = 18.5 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 4.10, BarrelLengthIn = 16.9, PresetBarrelLengthIn = 16.9, RefBarrelLengthIn = 18.5, BarrelWeightKg = 0.90, StockWeightKg = 0.45, AmmoMassKg = 0.25, StockType = StockType.Inline, StockRecoilPct = -22.0, HandguardReachM = 0.27, MeasuredLopM = 0.32, MeasuredButtpadDropM = 0.026, MeasuredMuzzleDistM = 0.90, TotalErgonomics = 44 },
            HasAuto: false, BurstRounds: 4));

        // 25. AXMC / SR-1581 .338 LM Bolt (upper-pocket 3D drop=45mm)
        var lmAmmo = new AmmoPhysicsInput { Name = ".338 LM FMJ", Caliber = "Caliber86x70", BulletMassGrams = 16.2, InitialSpeedMps = 900, CartridgeWeightKg = 0.044, BulletDiameterMm = 8.6 };
        var lmMods = new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 6.46, DirectSpeedFactor = 1.034, BarrelLengthIn = 24.0, PresetBarrelLengthIn = 24.0, RefBarrelLengthIn = 24.0, BarrelWeightKg = 1.49, StockWeightKg = 0.85, OpticWeightKg = 0.73, AmmoMassKg = 0.47, StockType = StockType.Inline, StockRecoilPct = -24.0, HandguardReachM = 0.247, MeasuredLopM = 0.387, MeasuredButtpadDropM = 0.045, MeasuredMuzzleDistM = 1.199, TotalErgonomics = 35 };
        list.Add(new MatrixSpec("AXMC .338 LM (Bolt 3D)", "Canonical",
            new WeaponArchetype { Name = "AXMC .338", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, BcgMassKg = 0.0, RefBarrelLengthIn = 24.0, DefaultStockType = StockType.Inline },
            lmAmmo, lmMods, HasAuto: false, BurstRounds: 1));

        // 26. Mk-18 .338 LM Semi (EXACT mass/ammo/drop twin of AXMC!)
        list.Add(new MatrixSpec("Mk-18 .338 LM (Match)", "Canonical",
            new WeaponArchetype { Name = "Mk-18 .338 Match", Action = ActionType.ShortStrokePiston, Rpm = 60, BoreOffsetInlineM = 0.020, BcgMassKg = 0.62, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 24.0, DefaultStockType = StockType.Inline },
            lmAmmo, lmMods, HasAuto: false, BurstRounds: 1));

        // 27. CT M200 .408 CheyTac (16.24 kg, upper-pocket 3D drop=26mm)
        list.Add(new MatrixSpec("CT M200 .408 (16.2kg 3D)", "Canonical",
            new WeaponArchetype { Name = "CT M200 .408", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, BcgMassKg = 0.0, RefBarrelLengthIn = 29.0, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = ".408 FMJ", Caliber = "Caliber1036x77", BulletMassGrams = 22.5, InitialSpeedMps = 998, CartridgeWeightKg = 0.060, BulletDiameterMm = 10.36 },
            new WeaponModInput { UseDirectLiveTotals = true, TotalWeaponWeightKg = 16.24, DirectSpeedFactor = 1.058, BarrelLengthIn = 29.0, PresetBarrelLengthIn = 29.0, RefBarrelLengthIn = 29.0, BarrelWeightKg = 3.39, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -11.0, MuzzleWeightKg = 2.00, MuzzleBackpressure = 0.28, StockType = StockType.Inline, StockRecoilPct = -19.0, StockWeightKg = 0.85, BipodWeightKg = 0.87, OpticWeightKg = 0.76, HandguardReachM = 0.392, MeasuredLopM = 0.322, MeasuredButtpadDropM = 0.026, MeasuredMuzzleDistM = 1.362, AmmoMassKg = 0.42, TotalErgonomics = 0 },
            HasAuto: false, BurstRounds: 1));

        // 28. M700 Top-Heavy Optic Tower (Mass3D canonical rig sanity spec)
        list.Add(new MatrixSpec("M700 Tower 8.2kg (Mass3D)", "Canonical",
            new WeaponArchetype { Name = "M700 Tower", Action = ActionType.BoltAction, Rpm = 30, BoreOffsetInlineM = 0.020, BcgMassKg = 0.0, RefBarrelLengthIn = 20.0, DefaultStockType = StockType.Inline },
            new AmmoPhysicsInput { Name = "7.62x51 M80", Caliber = "Caliber762x51", BulletMassGrams = 9.5, InitialSpeedMps = 820, CartridgeWeightKg = 0.024, BulletDiameterMm = 7.82 },
            new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 8.17, BarrelLengthIn = 20.0, PresetBarrelLengthIn = 20.0, RefBarrelLengthIn = 20.0,
                BarrelWeightKg = 1.20, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -9.0, MuzzleWeightKg = 0.68,
                StockType = StockType.Inline, StockRecoilPct = -23.0, StockWeightKg = 1.25, OpticWeightKg = 2.43,
                FrontAccessoryWeightKg = 0.60, FrontAccessoryCount = 3, HandguardReachM = 0.26, MeasuredLopM = 0.34,
                MeasuredButtpadDropM = 0.024, MeasuredMuzzleDistM = 1.02, AmmoMassKg = 0.12, TotalErgonomics = 42,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 6, fixedModMassKg: 6.16,
                    sumMx: 0.0, sumMy: 2.43 * 0.125 + 1.25 * (-0.02),
                    sumMz: 1.20 * 0.62 + 0.68 * 0.96 + 1.25 * 0.10 + 2.43 * 0.34 + 0.60 * 0.66,
                    sumMxx: 0.60 * (0.048 * 0.048),
                    sumMyy: 2.43 * (0.125 * 0.125) + 1.25 * (0.02 * 0.02),
                    sumMzz: 1.20 * (0.62 * 0.62) + 0.68 * (0.96 * 0.96) + 1.25 * (0.10 * 0.10) + 2.43 * (0.34 * 0.34) + 0.60 * (0.66 * 0.66),
                    magX: 0.0, magY: -0.08, magZ: 0.34, receiverZ: 0.32,
                    aboveBoreMassKg: 2.43, belowBoreMassKg: 0.0, offAxisMassKg: 0.60,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.015),
            },
            HasAuto: false, BurstRounds: 1));

        // 29. AS VAL 9x39 Integrally Suppressed (Mass3D canonical rig)
        var valAmmo = new AmmoPhysicsInput { Name = "9x39 SP-6", Caliber = "Caliber9x39", BulletMassGrams = 16.0, InitialSpeedMps = 305, CartridgeWeightKg = 0.023, BulletDiameterMm = 9.25 };
        list.Add(new MatrixSpec("AS VAL 9x39 (IntSupp 3D)", "Canonical",
            new WeaponArchetype { Name = "AS VAL", Action = ActionType.LongStrokePiston, Rpm = 900, BoreOffsetInlineM = 0.017, BcgMassKg = 0.34, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 7.9, DefaultStockType = StockType.WireOrFolding, IsIntegrallySuppressed = true },
            valAmmo,
            new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.25, BarrelLengthIn = 7.9, PresetBarrelLengthIn = 7.9, RefBarrelLengthIn = 7.9,
                BarrelWeightKg = 0.50, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -14.0, MuzzleWeightKg = 0.55, MuzzleBackpressure = 0.28,
                StockType = StockType.WireOrFolding, StockRecoilPct = -22.0, StockWeightKg = 0.42, HandguardReachM = 0.22,
                MeasuredLopM = 0.31, MeasuredButtpadDropM = 0.024, MeasuredMuzzleDistM = 0.87, AmmoMassKg = 0.46, TotalErgonomics = 52,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 4, fixedModMassKg: 1.47,
                    sumMx: 0.0, sumMy: -0.022, sumMz: 0.42 * 0.12 + 0.50 * 0.52 + 0.55 * 0.72,
                    sumMxx: 0.001, sumMyy: 0.003, sumMzz: 0.42 * (0.12 * 0.12) + 0.50 * (0.52 * 0.52) + 0.55 * (0.72 * 0.72),
                    magX: 0.0, magY: -0.085, magZ: 0.38, receiverZ: 0.34,
                    aboveBoreMassKg: 0.0, belowBoreMassKg: 0.46, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.018),
            },
            HasAuto: true, BurstRounds: 15));

        // 30. VSS Vintorez 9x39 Integrally Suppressed (Mass3D canonical rig)
        list.Add(new MatrixSpec("VSS 9x39 (IntSupp 3D)", "Canonical",
            new WeaponArchetype { Name = "VSS Vintorez", Action = ActionType.LongStrokePiston, Rpm = 900, BoreOffsetInlineM = 0.017, BcgMassKg = 0.34, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 7.9, DefaultStockType = StockType.DropComb, IsIntegrallySuppressed = true },
            valAmmo,
            new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.35, BarrelLengthIn = 7.9, PresetBarrelLengthIn = 7.9, RefBarrelLengthIn = 7.9,
                BarrelWeightKg = 0.50, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -14.0, MuzzleWeightKg = 0.55, MuzzleBackpressure = 0.28,
                StockType = StockType.DropComb, StockRecoilPct = -25.0, StockWeightKg = 0.52, HandguardReachM = 0.22,
                MeasuredLopM = 0.32, MeasuredButtpadDropM = 0.036, MeasuredMuzzleDistM = 0.88, AmmoMassKg = 0.46, TotalErgonomics = 48,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 4, fixedModMassKg: 1.57,
                    sumMx: 0.0, sumMy: -0.026, sumMz: 0.52 * 0.13 + 0.50 * 0.52 + 0.55 * 0.72,
                    sumMxx: 0.001, sumMyy: 0.004, sumMzz: 0.52 * (0.13 * 0.13) + 0.50 * (0.52 * 0.52) + 0.55 * (0.72 * 0.72),
                    magX: 0.0, magY: -0.085, magZ: 0.38, receiverZ: 0.34,
                    aboveBoreMassKg: 0.0, belowBoreMassKg: 0.46, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.018),
            },
            HasAuto: true, BurstRounds: 15));

        // 31. MP5SD 9x19 Integrally Suppressed (Mass3D canonical rig)
        list.Add(new MatrixSpec("MP5SD 9x19 (IntSupp 3D)", "Canonical",
            new WeaponArchetype { Name = "HK MP5SD", Action = ActionType.DelayedBlowback, Rpm = 800, BoreOffsetInlineM = 0.020, BcgMassKg = 0.42, BcgHeightOffsetM = 0.005, RefBarrelLengthIn = 5.7, DefaultStockType = StockType.Inline, IsIntegrallySuppressed = true },
            new AmmoPhysicsInput { Name = "9x19 Pst", Caliber = "Caliber9x19PARA", BulletMassGrams = 5.4, InitialSpeedMps = 457, CartridgeWeightKg = 0.011, BulletDiameterMm = 9.02 },
            new WeaponModInput
            {
                UseDirectLiveTotals = true, TotalWeaponWeightKg = 3.40, BarrelLengthIn = 5.7, PresetBarrelLengthIn = 5.7, RefBarrelLengthIn = 5.7,
                BarrelWeightKg = 0.35, MuzzleType = MuzzleType.Suppressor, MuzzleRecoilPct = -10.0, MuzzleWeightKg = 0.48, MuzzleBackpressure = 0.24,
                StockType = StockType.Inline, StockRecoilPct = -23.0, StockWeightKg = 0.46, HandguardReachM = 0.24,
                MeasuredLopM = 0.31, MeasuredButtpadDropM = 0.026, MeasuredMuzzleDistM = 0.78, AmmoMassKg = 0.33, TotalErgonomics = 64,
                Mass3D = new MassDistribution3D(
                    measuredModCount: 4, fixedModMassKg: 1.29,
                    sumMx: 0.0, sumMy: -0.020, sumMz: 0.46 * 0.12 + 0.35 * 0.48 + 0.48 * 0.68,
                    sumMxx: 0.001, sumMyy: 0.002, sumMzz: 0.46 * (0.12 * 0.12) + 0.35 * (0.48 * 0.48) + 0.48 * (0.68 * 0.68),
                    magX: 0.0, magY: -0.080, magZ: 0.38, receiverZ: 0.32,
                    aboveBoreMassKg: 0.0, belowBoreMassKg: 0.33, offAxisMassKg: 0.0,
                    hasMeasuredReceiver: true, receiverX: 0.0, receiverY: -0.016),
            },
            HasAuto: true, BurstRounds: 15));

        return list;
    }

    internal static List<MatrixSpec> LoadVanillaArsenalPresets(string itemsPath, string globalsPath, string? enLocalePath)
    {
        var specs = new List<MatrixSpec>();
        using JsonDocument itemsDoc = JsonDocument.Parse(File.ReadAllBytes(itemsPath));
        using JsonDocument globalsDoc = JsonDocument.Parse(File.ReadAllBytes(globalsPath));

        var locales = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrEmpty(enLocalePath) && File.Exists(enLocalePath))
        {
            using JsonDocument locDoc = JsonDocument.Parse(File.ReadAllBytes(enLocalePath));
            foreach (var kv in locDoc.RootElement.EnumerateObject())
            {
                if (kv.Value.ValueKind == JsonValueKind.String)
                    locales[kv.Name] = kv.Value.GetString() ?? string.Empty;
            }
        }

        var itemsById = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var kv in itemsDoc.RootElement.EnumerateObject())
            itemsById[kv.Name] = kv.Value;

        bool IsDescendant(string id, string ancestor)
        {
            string? cur = id;
            for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(cur); depth++)
            {
                if (cur == ancestor) return true;
                if (!itemsById.TryGetValue(cur, out JsonElement el)) break;
                cur = el.TryGetProperty("_parent", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
            }
            return false;
        }

        static string Str(JsonElement obj, string prop) =>
            obj.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? string.Empty) : string.Empty;
        static double Num(JsonElement obj, string prop, double fb = 0.0) =>
            obj.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : fb;
        static bool Bool(JsonElement obj, string prop, bool fb = false) =>
            obj.TryGetProperty(prop, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) ? v.GetBoolean() : fb;

        // Build default ammo map by caliber (pick a representative mid-tier round per caliber)
        var ammoByCal = new Dictionary<string, AmmoPhysicsInput>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in itemsById)
        {
            if (!IsDescendant(kv.Key, "5485a8684bdc2da71d8b4567")) continue;
            if (!kv.Value.TryGetProperty("_props", out JsonElement p) || p.ValueKind != JsonValueKind.Object) continue;
            string cal = Str(p, "Caliber");
            double vel = Num(p, "InitialSpeed", 0);
            double bm = Num(p, "BulletMassGram", 0);
            if (string.IsNullOrEmpty(cal) || vel <= 50 || bm <= 0) continue;
            if (!ammoByCal.ContainsKey(cal))
            {
                string aname = locales.TryGetValue(kv.Key + " ShortName", out var s) ? s : Str(p, "ShortName");
                ammoByCal[cal] = new AmmoPhysicsInput
                {
                    TemplateId = kv.Key,
                    Name = aname,
                    Caliber = cal,
                    BulletMassGrams = bm,
                    ProjectileCount = Math.Max(1, (int)Num(p, "ProjectileCount", 1)),
                    InitialSpeedMps = vel,
                    CartridgeWeightKg = Num(p, "Weight", 0.014),
                    BulletDiameterMm = Num(p, "BulletDiameterMilimeters", 7.62),
                };
            }
        }

        if (!globalsDoc.RootElement.TryGetProperty("ItemPresets", out JsonElement presets) || presets.ValueKind != JsonValueKind.Object)
            return specs;

        var seenWeaponTpls = new HashSet<string>(StringComparer.Ordinal);
        var usedKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pkv in presets.EnumerateObject())
        {
            JsonElement preset = pkv.Value;
            string encTpl = Str(preset, "_encyclopedia");
            if (string.IsNullOrEmpty(encTpl) || !seenWeaponTpls.Add(encTpl)) continue;
            if (!itemsById.TryGetValue(encTpl, out JsonElement rootEl)) continue;
            if (!IsDescendant(encTpl, "5422acb9af1c889c16000029")) continue;
            if (!rootEl.TryGetProperty("_props", out JsonElement rp)) continue;

            string wc = Str(rp, "weapClass");
            if (wc.Equals("grenadeLauncher", StringComparison.OrdinalIgnoreCase)
                || wc.Equals("specialWeapon", StringComparison.OrdinalIgnoreCase))
                continue;
            string cal = Str(rp, "ammoCaliber");
            if (cal.Contains("40x46", StringComparison.OrdinalIgnoreCase)
                || cal.Contains("30x29", StringComparison.OrdinalIgnoreCase)
                || cal.Contains("26x75", StringComparison.OrdinalIgnoreCase)
                || cal.Contains("725", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!ammoByCal.TryGetValue(cal, out AmmoPhysicsInput? ammo))
            {
                if (!BallisticCatalog.TryGetSpec(cal, out CaliberSpec cspec)) continue;
                ammo = new AmmoPhysicsInput
                {
                    Name = cal,
                    Caliber = cal,
                    BulletMassGrams = cspec.DefaultBulletMassG,
                    InitialSpeedMps = cspec.DefaultVelocityMps,
                    CartridgeWeightKg = cspec.DefaultCartridgeWeightKg,
                    BulletDiameterMm = cspec.DefaultDiameterMm,
                };
            }

            string shortName = locales.TryGetValue(encTpl + " ShortName", out var sn) && !string.IsNullOrWhiteSpace(sn)
                ? sn : Str(rp, "ShortName");
            if (string.IsNullOrWhiteSpace(shortName)) shortName = encTpl;

            bool isPistol = wc.Equals("pistol", StringComparison.OrdinalIgnoreCase) || wc.Equals("revolver", StringComparison.OrdinalIgnoreCase);
            bool bolt = Bool(rp, "BoltAction", false);
            double rpm = Num(rp, "bFirerate", 600);
            if (isPistol) rpm = Math.Max(300, rpm);
            bool hasAuto = false;
            if (rp.TryGetProperty("weapFireType", out JsonElement ft) && ft.ValueKind == JsonValueKind.Array)
            {
                foreach (var f in ft.EnumerateArray())
                    if (f.ValueKind == JsonValueKind.String && (f.GetString() == "fullauto" || f.GetString() == "burst"))
                        hasAuto = true;
            }

            // Walk preset item tree
            double totalWt = Num(rp, "Weight", 1.5);
            double totalErgo = Num(rp, "Ergonomics", 50.0);
            double velSum = Num(rp, "Velocity", 0.0);
            double barrelWt = 0.0, barrelIn = isPistol ? 4.5 : 16.0;
            bool parsedBbl = false;
            bool barrelIsIntegralSilencer = false;
            double muzzleWt = 0.0, muzzleRec = 0.0, muzzleBp = 0.0;
            MuzzleType muzzleType = MuzzleType.Bare;
            double stockWt = 0.0, stockRec = 0.0;
            bool hasStock = false, stockInline = false, stockWire = false;
            double fgRec = 0.0, hgWt = 0.0, hgRec = 0.0, optWt = 0.0, accWt = 0.0, bipWt = 0.0, ammoMass = 0.0;
            ForegripStyle fgStyle = ForegripStyle.None;
            int maxHgCells = 0, accCount = 0;

            if (preset.TryGetProperty("_items", out JsonElement pItems) && pItems.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement it in pItems.EnumerateArray())
                {
                    string tpl = Str(it, "_tpl");
                    if (tpl == encTpl || !itemsById.TryGetValue(tpl, out JsonElement mel)) continue;
                    if (!mel.TryGetProperty("_props", out JsonElement mp)) continue;

                    double w = Num(mp, "Weight", 0.0);
                    totalWt += w;
                    totalErgo += Num(mp, "Ergonomics", 0.0);
                    velSum += Num(mp, "Velocity", 0.0);
                    string mName = (locales.TryGetValue(tpl + " Name", out var ln) ? ln : Str(mel, "_name")) + " " + Str(mel, "_name");
                    string slotId = Str(it, "slotId");

                    if (IsDescendant(tpl, "555ef6e44bdc2de9068b457e")) // Barrel
                    {
                        barrelWt += w;
                        if (Bool(mp, "IsSilencer", false))
                            barrelIsIntegralSilencer = true;
                        if (PartClassificationRules.TryParseBarrelLengthInches(mName, out double bIn))
                        {
                            barrelIn = bIn;
                            parsedBbl = true;
                        }
                    }
                    else if (IsDescendant(tpl, "550aa4cd4bdc2dd8348b456c") || IsDescendant(tpl, "550aa4bf4bdc2dd6348b456b") || IsDescendant(tpl, "550aa4dd4bdc2dc9348b4569"))
                    {
                        muzzleWt += w;
                        double r = Num(mp, "Recoil", 0.0);
                        if (IsDescendant(tpl, "550aa4cd4bdc2dd8348b456c"))
                        {
                            muzzleType = PartClassificationRules.IsFlowThroughSuppressor(mName) ? MuzzleType.FlowSuppressor : MuzzleType.Suppressor;
                            muzzleRec = r;
                            muzzleBp = muzzleType == MuzzleType.FlowSuppressor ? 0.12 : 0.34;
                        }
                        else if (muzzleType == MuzzleType.Bare)
                        {
                            muzzleType = PartClassificationRules.ClassifyNonSilencerMuzzle(Str(mp, "muzzleModType"), r, mName, tpl);
                            muzzleRec = r;
                        }
                    }
                    else if (IsDescendant(tpl, "55818a594bdc2db9688b456a") && slotId.Contains("stock", StringComparison.OrdinalIgnoreCase))
                    {
                        stockWt += w;
                        stockRec += Num(mp, "Recoil", 0.0);
                        if (Bool(mp, "HasShoulderContact", false))
                        {
                            hasStock = true;
                            PartClassificationRules.ClassifyStockStyle(mName, out bool inl, out bool wir, tpl);
                            if (inl) stockInline = true;
                            if (wir) stockWire = true;
                        }
                    }
                    else if (IsDescendant(tpl, "55818af64bdc2d5b648b4570")) // Foregrip
                    {
                        fgRec += Num(mp, "Recoil", 0.0);
                        fgStyle = PartClassificationRules.EvaluateForegripPrior(tpl, mName, Num(mp, "Ergonomics", 0.0), Num(mp, "Recoil", 0.0)).ToDisplayStyle();
                    }
                    else if (IsDescendant(tpl, "55818a104bdc2db9688b4569")) // Handguard
                    {
                        hgWt += w;
                        hgRec += Num(mp, "Recoil", 0.0);
                        maxHgCells = Math.Max(maxHgCells, (int)Num(mp, "ExtraSizeLeft", 0));
                    }
                    else if (IsDescendant(tpl, "5448fe124bdc2da5018b4567")) // Sight
                    {
                        optWt += w;
                    }
                    else if (IsDescendant(tpl, "55818b084bdc2d5b648b4571") || IsDescendant(tpl, "55818b164bdc2ddc698b456c")) // Tactical/Flashlight
                    {
                        accWt += w;
                        accCount++;
                    }
                    else if (IsDescendant(tpl, "55818b0e4bdc2dde698b456e")) // Bipod
                    {
                        bipWt += w;
                    }
                    else if (IsDescendant(tpl, "5448bc234bdc2d3c308b4569")) // Magazine
                    {
                        int cap = 0;
                        if (mp.TryGetProperty("Cartridges", out var carts) && carts.ValueKind == JsonValueKind.Array && carts.GetArrayLength() > 0)
                            cap = (int)Num(carts[0], "_max_count", 0);
                        ammoMass += cap * ammo.CartridgeWeightKg;
                    }
                }
            }

            // Check if integral stock (no mod_stock slot on non-pistol)
            bool hasStockSlot = false;
            if (rp.TryGetProperty("Slots", out var rSlots) && rSlots.ValueKind == JsonValueKind.Array)
            {
                foreach (var sl in rSlots.EnumerateArray())
                    if (Str(sl, "_name").Contains("stock", StringComparison.OrdinalIgnoreCase))
                        hasStockSlot = true;
            }
            if (!hasStock && !hasStockSlot && !isPistol)
            {
                hasStock = true;
                stockRec = -22.0;
                stockWt = 0.45;
            }

            bool hasWpnOvr = PartRuleRegistry.Current.TryGetWeaponOverride(encTpl, out WeaponArchetypeOverride wpnOvr);
            ActionType act = (hasWpnOvr && wpnOvr.Action.HasValue)
                ? wpnOvr.Action.Value
                : InferVanillaAction(encTpl, shortName, wc, cal, bolt, hasAuto);
            bool isSmooth = (hasWpnOvr && wpnOvr.IsSmoothbore.HasValue)
                ? wpnOvr.IsSmoothbore.Value
                : wc.Equals("shotgun", StringComparison.OrdinalIgnoreCase);
            bool isBullpup = (hasWpnOvr && wpnOvr.IsBullpup.HasValue)
                ? wpnOvr.IsBullpup.Value
                : (shortName.Contains("AUG", StringComparison.OrdinalIgnoreCase)
                    || shortName.Contains("MDR", StringComparison.OrdinalIgnoreCase)
                    || shortName.Contains("RFB", StringComparison.OrdinalIgnoreCase)
                    || shortName.Contains("P90", StringComparison.OrdinalIgnoreCase)
                    || shortName.Contains("ASh-12", StringComparison.OrdinalIgnoreCase)
                    || shortName.Contains("АШ-12", StringComparison.OrdinalIgnoreCase));

            StockType effStock = !hasStock
                ? StockType.FoldedOrNone
                : (stockWire ? StockType.WireOrFolding : (stockInline || isBullpup ? StockType.Inline : StockType.DropComb));

            bool isIntegrallySuppressed = barrelIsIntegralSilencer
                || encTpl == "57c44b372459772d2b39b8ce" // AS VAL
                || encTpl == "57838ad32459774a17445cd2" // VSS Vintorez
                || encTpl == "56e0598dd2720bb5668b45a6" // PB
                || shortName.Contains("MP5SD", StringComparison.OrdinalIgnoreCase);

            if (isIntegrallySuppressed && muzzleType == MuzzleType.Bare)
            {
                muzzleType = MuzzleType.Suppressor;
                muzzleRec = -12.0;
                muzzleBp = 0.28;
            }

            var arch = new WeaponArchetype
            {
                Name = shortName,
                Action = act,
                Rpm = rpm,
                IsPistol = isPistol,
                IsBullpup = isBullpup,
                IsSmoothbore = isSmooth,
                IsIntegrallySuppressed = isIntegrallySuppressed,
                RiflingTwistM = isSmooth ? 0.0 : 0.200,
                BoreOffsetInlineM = isPistol ? 0.022 : 0.020,
                BcgMassKg = act == ActionType.BoltAction ? 0.0 : (isPistol ? 0.34 : 0.44),
                BcgHeightOffsetM = 0.005,
                DefaultStockType = isPistol ? StockType.FoldedOrNone : StockType.Inline,
                RefBarrelLengthIn = parsedBbl ? barrelIn : (isPistol ? 4.5 : 16.0),
            };

            var mods = new WeaponModInput
            {
                UseDirectLiveTotals = true,
                TotalWeaponWeightKg = Math.Max(0.4, totalWt + ammoMass),
                DirectSpeedFactor = SafeMath.Clamp(1.0 + velSum / 100.0, 0.45, 1.35),
                BarrelLengthIn = barrelIn,
                PresetBarrelLengthIn = barrelIn,
                RefBarrelLengthIn = arch.RefBarrelLengthIn,
                BarrelWeightKg = barrelWt > 0 ? barrelWt : (isPistol ? 0.14 : 0.52),
                MuzzleType = muzzleType,
                MuzzleRecoilPct = muzzleRec,
                MuzzleWeightKg = muzzleWt,
                MuzzleBackpressure = muzzleBp,
                StockType = effStock,
                StockRecoilPct = hasStock ? stockRec : 0.0,
                StockWeightKg = hasStock ? Math.Max(0.25, stockWt) : 0.0,
                ForegripStyle = fgStyle,
                ForegripRecoilPct = fgRec,
                HandguardWeightKg = hgWt,
                HandguardRecoilPct = hgRec,
                HandguardReachM = SafeMath.Clamp(0.20 + maxHgCells * 0.06, 0.16, 0.34),
                OpticWeightKg = optWt,
                FrontAccessoryWeightKg = accWt,
                FrontAccessoryCount = accCount,
                BipodWeightKg = bipWt,
                AmmoMassKg = ammoMass,
                TotalErgonomics = SafeMath.Clamp(totalErgo, 0, 100),
            };

            int burstRds = (act == ActionType.BoltAction || rpm <= 105) ? 1 : (hasAuto ? 10 : 5);
            string uniqueKey = usedKeys.Add(shortName) ? shortName : $"{shortName} ({encTpl.Substring(0, 4)})";
            specs.Add(new MatrixSpec(uniqueKey, "Vanilla", arch, ammo, mods, hasAuto, burstRds));
        }

        return specs.OrderBy(s => s.Ammo.Caliber, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Key, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static ActionType InferVanillaAction(string tpl, string name, string wc, string cal, bool bolt, bool hasAuto)
    {
        if (wc.Equals("pistol", StringComparison.OrdinalIgnoreCase) || wc.Equals("revolver", StringComparison.OrdinalIgnoreCase))
        {
            if (name.Contains("Deagle", StringComparison.OrdinalIgnoreCase)) return ActionType.ShortStrokePiston;
            if (name.Contains("PM", StringComparison.OrdinalIgnoreCase) || name.Contains("APS", StringComparison.OrdinalIgnoreCase) || name.Contains("PB", StringComparison.OrdinalIgnoreCase))
                return ActionType.StraightBlowback;
            if (wc.Equals("revolver", StringComparison.OrdinalIgnoreCase)) return ActionType.BoltAction;
            return ActionType.PistolTiltBarrel;
        }
        if (name.Contains("AN-94", StringComparison.OrdinalIgnoreCase) || name.Contains("AEK-971", StringComparison.OrdinalIgnoreCase)
            || name.Contains("AEK-973", StringComparison.OrdinalIgnoreCase) || name.Contains("AK-107", StringComparison.OrdinalIgnoreCase))
            return ActionType.BalancedAction;
        if (name.Contains("ASh-12", StringComparison.OrdinalIgnoreCase) || name.Contains("АШ-12", StringComparison.OrdinalIgnoreCase)
            || name.Contains("M107A1", StringComparison.OrdinalIgnoreCase) || name.Contains("M107", StringComparison.OrdinalIgnoreCase)
            || name.Contains("M82", StringComparison.OrdinalIgnoreCase) || name.Contains("XM109", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Auto-5", StringComparison.OrdinalIgnoreCase))
            return ActionType.ShortRecoilBarrel;
        if (name.Contains("AA-12", StringComparison.OrdinalIgnoreCase) || name.Contains("AA12", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Ultimax", StringComparison.OrdinalIgnoreCase))
            return ActionType.ConstantRecoil;
        if (bolt || wc.Equals("sniperRifle", StringComparison.OrdinalIgnoreCase)
            || name.Contains("MP-18", StringComparison.OrdinalIgnoreCase))
            return ActionType.BoltAction;
        if (wc.Equals("shotgun", StringComparison.OrdinalIgnoreCase))
        {
            if (name.Contains("MP-133", StringComparison.OrdinalIgnoreCase) || name.Contains("M870", StringComparison.OrdinalIgnoreCase)
                || name.Contains("590", StringComparison.OrdinalIgnoreCase) || name.Contains("KS-23", StringComparison.OrdinalIgnoreCase)
                || name.Contains("MP-43", StringComparison.OrdinalIgnoreCase) || name.Contains("Sawed-off", StringComparison.OrdinalIgnoreCase)
                || name.Contains("TOZ", StringComparison.OrdinalIgnoreCase))
                return ActionType.BoltAction;
            return ActionType.LongStrokePiston;
        }
        if (name.Contains("Vector", StringComparison.OrdinalIgnoreCase)) return ActionType.RedirectedBolt;
        if (name.Contains("MP5", StringComparison.OrdinalIgnoreCase) || name.Contains("MP9", StringComparison.OrdinalIgnoreCase)) return ActionType.DelayedBlowback;
        if (wc.Equals("smg", StringComparison.OrdinalIgnoreCase))
        {
            if (name.Contains("MPX", StringComparison.OrdinalIgnoreCase) || name.Contains("MP7", StringComparison.OrdinalIgnoreCase) || name.Contains("SR-2M", StringComparison.OrdinalIgnoreCase))
                return ActionType.ShortStrokePiston;
            return ActionType.StraightBlowback;
        }
        if (name.Contains("M4", StringComparison.OrdinalIgnoreCase) || name.Contains("ADAR", StringComparison.OrdinalIgnoreCase)
            || name.Contains("TX-15", StringComparison.OrdinalIgnoreCase) || name.Contains("SR-25", StringComparison.OrdinalIgnoreCase)
            || name.Contains("RSASS", StringComparison.OrdinalIgnoreCase) || name.Contains("MK47", StringComparison.OrdinalIgnoreCase))
            return ActionType.DirectImpingement;
        if (name.Contains("AK", StringComparison.OrdinalIgnoreCase) || name.Contains("RPK", StringComparison.OrdinalIgnoreCase)
            || name.Contains("PKM", StringComparison.OrdinalIgnoreCase) || name.Contains("PKP", StringComparison.OrdinalIgnoreCase)
            || name.Contains("RPD", StringComparison.OrdinalIgnoreCase) || name.Contains("VAL", StringComparison.OrdinalIgnoreCase)
            || name.Contains("VSS", StringComparison.OrdinalIgnoreCase) || name.Contains("SR-3M", StringComparison.OrdinalIgnoreCase)
            || name.Contains("9A-91", StringComparison.OrdinalIgnoreCase) || name.Contains("VPO", StringComparison.OrdinalIgnoreCase))
            return ActionType.LongStrokePiston;
        return ActionType.ShortStrokePiston;
    }
}
