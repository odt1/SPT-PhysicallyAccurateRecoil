using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PhysicallyAccurateRecoil.Core;

namespace PhysicallyAccurateRecoil.Tests;

/// <summary>
/// Parses BepInEx LogOutput.log for Physically Accurate Recoil telemetry ([Synth], [Ammo],
/// [Mods], [Rig ], [Geo ], [Hands], [AmmoSwap], [Burst], plus any PAR warnings/errors), compares
/// Template vs 3D-Rigid rig jumps, and prints a per-weapon burst and anomaly table.
/// Usage: dotnet run --project Tests -- --analyze-log [path/to/LogOutput.log] [--verbose]
/// </summary>
internal static class RaidLogAnalyzer
{
    public const string DefaultLogPath = @"C:\Games\SPT\BepInEx\LogOutput.log";

    private sealed class SynthCapture
    {
        public string WeaponName = string.Empty;
        public string TemplateId = string.Empty;
        public string WeaponClass = string.Empty;
        public string Action = string.Empty;
        public bool IsFallback;
        public double Rpm;
        public double MassKg;
        public double Ip;
        public double Iy;
        public double Ir;
        public double Ergo;
        public double TotalImpulseNs;
        public double FreeRecoilJ;
        public string AmmoName = string.Empty;
        public string Caliber = string.Empty;
        public string StockStyle = string.Empty;
        public double BoreHmMm;
        public bool Is3DRigid;
        public string GeoMode = string.Empty;
        public double ButtpadDropMm = -1.0;
        public double ReachCm;
        public double ReachMult;
        public double AdsMult = 1.0;
        public double HoldSec;
    }

    private sealed class BurstCapture
    {
        public string WeaponName = string.Empty;
        public int Rounds;
        public string Stance = string.Empty;
        public bool IsAds;
        public bool IsAir;
        public double StamPct;
        public double StamDrainPts;
        public double StamDrainPct => StamDrainPts / WeaponHandlingModel.DefaultHandsCapacity * 100.0;
        public double PeakHandP;
        public double PeakHandY;
        public double PeakHandZMm;
        public double PeakShock;
        public double NetClimb;
        public double NetYaw;
        public double EndSplit;
        public double ActiveFreeRecoilJ;
    }

    private sealed class WeaponSummary
    {
        public string Name = string.Empty;
        public string TemplateId = string.Empty;
        public string Action = string.Empty;
        public bool IsFallback;
        public SynthCapture? LastTemplate;
        public SynthCapture? Last3DRigid;
        public List<BurstCapture> Bursts = new();
        public int HandsLatchCount;
        public int HandsRelatchCount;
        public List<string> AmmoSwaps = new();
        public List<string> Flags = new();
    }

    private static readonly Regex RxSynth = new(
        @"\[Synth\]\s+(?<name>.+?)\s+\((?<tpl>[0-9a-fA-F]{24}),\s*(?<wcls>[^,]+),\s*(?<act>[^,\)]+)(?<extra>(?:,\s*[^,\)]+)*),\s*(?<rpm>[\d\.]+)\s*RPM\)\s*\|\s*M=(?<m>[\d\.]+)kg.*?\|\s*I_p=(?<ip>[\d\.]+)\s+I_y=(?<iy>[\d\.]+)\s+I_r=(?<ir>[\d\.]+)\s*\|\s*Ergo=(?<ergo>[\-\d\.]+)",
        RegexOptions.Compiled);

    private static readonly Regex RxAmmo = new(
        @"\[Ammo\]\s+(?<ammo>.+?)\s+\([^,]+,\s*(?<cal>[^\)]+)\).*?p_tot=(?<ptot>[\d\.]+)N\*s\s+\(E_r=(?<er>[\d\.]+)J\)",
        RegexOptions.Compiled);

    private static readonly Regex RxRig = new(
        @"\[Rig\s*\]\s+Stock:.*?->\s*(?<stk>.+?)\)\s*\[coup=[\d\.]+%,\s*h=(?<h>[\d\.]+)mm\]",
        RegexOptions.Compiled);

    private static readonly Regex RxGeo = new(
        @"\[Geo\s*\]\s+(?<mode>Template(?:\([^\)]+\))?|3D-(?:Rigid|Preview)(?:\+WC-(?:Grip|Stock))*):.*?reach=(?<rcm>[\d\.]+)cm\s*\((?<rm>[\d\.]+)x\).*?Hndl:\s*ADS=(?<ads>[\d\.]+)x.*?Hold=(?<hold>[\d\.]+)s",
        RegexOptions.Compiled);

    private static readonly Regex RxDrop = new(
        @"drop=(?<drop>[\d\.]+)mm",
        RegexOptions.Compiled);

    private static readonly Regex RxHands = new(
        @"\[Hands\]\s+(?<verb>Latched|Re-latched)\s+(?<name>.+?)\s+\((?<pose>[^\)]+)\):",
        RegexOptions.Compiled);

    private static readonly Regex RxAmmoSwap = new(
        @"\[AmmoSwap\]\s+(?<name>.+?)\s+->\s+(?<ammo>.+?)\s+\((?<tpl>[^,]+),\s*(?<cal>[^\)]+)\)(?:.*?E_r=(?<er>[\d\.]+)J)?",
        RegexOptions.Compiled);

    private static readonly Regex RxBurst = new(
        @"\[Burst\]\s+(?<name>.+?)\s*\|\s*(?<rds>\d+)\s*rd\s*\((?<meta>[^\)]*(?:\([^\)]*\)[^\)]*)*)\)\s*\|\s*Peak\s+HandP=(?<hp>[\+\-\d\.]+)deg\s+HandY=\+\-(?<hy>[\d\.]+)deg\s+HandZ=(?<hz>[\d\.]+)mm\s+Shock=(?<sh>[\+\-\d\.]+)deg\s*\|\s*Net\s+CamClimb=(?<cc>[\+\-\d\.]+)deg\s+CamYaw=(?<cy>[\+\-\d\.]+)deg\s*\|\s*EndSplit=(?<es>[\+\-\d\.]+)deg",
        RegexOptions.Compiled);

    private static readonly Regex RxStam = new(
        @"Stam=(?<st>[\d\.]+)%\s*\(\-(?<dr>[\d\.]+)\)",
        RegexOptions.Compiled);

    public static int Run(string[] args)
    {
        bool verbose = Array.Exists(args, a => a.Equals("--verbose", StringComparison.OrdinalIgnoreCase));
        string logPath = DefaultLogPath;
        for (int i = 1; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal))
            {
                logPath = args[i];
                break;
            }
        }

        if (!File.Exists(logPath))
        {
            Console.Error.WriteLine($"ERROR: Log file not found at '{logPath}'");
            return 1;
        }

        string[] lines;
        using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var sr = new StreamReader(fs))
        {
            var buf = new List<string>(4096);
            string? ln;
            while ((ln = sr.ReadLine()) != null)
                buf.Add(ln);
            lines = buf.ToArray();
        }
        var weapons = new Dictionary<string, WeaponSummary>(StringComparer.Ordinal);
        var warnings = new List<string>();
        var errors = new List<string>();
        int parLines = 0;
        int totalBursts = 0;
        int totalAirBursts = 0;
        int totalRounds = 0;
        int totalHandsLatch = 0;
        int totalHandsRelatch = 0;
        int totalAmmoSwaps = 0;
        SynthCapture? currentSynth = null;

        WeaponSummary GetOrAdd(string name)
        {
            if (!weapons.TryGetValue(name, out WeaponSummary? ws))
            {
                ws = new WeaponSummary { Name = name };
                weapons[name] = ws;
            }
            return ws;
        }

        foreach (string rawLine in lines)
        {
            if (!rawLine.Contains("Physically Accurate Recoil", StringComparison.Ordinal))
                continue;
            parLines++;

            if (rawLine.StartsWith("[Warning", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(rawLine.Trim());
                continue;
            }
            if (rawLine.StartsWith("[Error", StringComparison.OrdinalIgnoreCase)
                || rawLine.StartsWith("[Fatal", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(rawLine.Trim());
                continue;
            }

            Match ms = RxSynth.Match(rawLine);
            if (ms.Success)
            {
                currentSynth = new SynthCapture
                {
                    WeaponName = ms.Groups["name"].Value.Trim(),
                    TemplateId = ms.Groups["tpl"].Value.Trim(),
                    WeaponClass = ms.Groups["wcls"].Value.Trim(),
                    Action = ms.Groups["act"].Value.Trim(),
                    IsFallback = ms.Groups["extra"].Value.Contains("FALLBACK", StringComparison.OrdinalIgnoreCase),
                    Rpm = ParseD(ms.Groups["rpm"].Value),
                    MassKg = ParseD(ms.Groups["m"].Value),
                    Ip = ParseD(ms.Groups["ip"].Value),
                    Iy = ParseD(ms.Groups["iy"].Value),
                    Ir = ParseD(ms.Groups["ir"].Value),
                    Ergo = ParseD(ms.Groups["ergo"].Value),
                };
                var ws = GetOrAdd(currentSynth.WeaponName);
                ws.TemplateId = currentSynth.TemplateId;
                ws.Action = currentSynth.Action;
                ws.IsFallback |= currentSynth.IsFallback;
                continue;
            }

            if (currentSynth != null)
            {
                Match ma = RxAmmo.Match(rawLine);
                if (ma.Success)
                {
                    currentSynth.AmmoName = ma.Groups["ammo"].Value.Trim();
                    currentSynth.Caliber = ma.Groups["cal"].Value.Trim();
                    currentSynth.TotalImpulseNs = ParseD(ma.Groups["ptot"].Value);
                    currentSynth.FreeRecoilJ = ParseD(ma.Groups["er"].Value);
                    continue;
                }

                Match mr = RxRig.Match(rawLine);
                if (mr.Success)
                {
                    currentSynth.StockStyle = mr.Groups["stk"].Value.Trim();
                    currentSynth.BoreHmMm = ParseD(mr.Groups["h"].Value);
                    continue;
                }

                Match mg = RxGeo.Match(rawLine);
                if (mg.Success)
                {
                    currentSynth.GeoMode = mg.Groups["mode"].Value;
                    currentSynth.Is3DRigid = currentSynth.GeoMode.StartsWith("3D-Rigid", StringComparison.Ordinal);
                    currentSynth.ReachCm = ParseD(mg.Groups["rcm"].Value);
                    currentSynth.ReachMult = ParseD(mg.Groups["rm"].Value);
                    currentSynth.AdsMult = ParseD(mg.Groups["ads"].Value);
                    currentSynth.HoldSec = ParseD(mg.Groups["hold"].Value);
                    Match md = RxDrop.Match(rawLine);
                    if (md.Success)
                        currentSynth.ButtpadDropMm = ParseD(md.Groups["drop"].Value);

                    var ws = GetOrAdd(currentSynth.WeaponName);
                    if (currentSynth.Is3DRigid) ws.Last3DRigid = currentSynth;
                    else ws.LastTemplate = currentSynth;
                    currentSynth = null;
                    continue;
                }
            }

            Match mh = RxHands.Match(rawLine);
            if (mh.Success)
            {
                string wn = mh.Groups["name"].Value.Trim();
                bool isRelatch = mh.Groups["verb"].Value.Equals("Re-latched", StringComparison.Ordinal);
                var ws = GetOrAdd(wn);
                if (isRelatch)
                {
                    ws.HandsRelatchCount++;
                    totalHandsRelatch++;
                }
                else
                {
                    ws.HandsLatchCount++;
                    totalHandsLatch++;
                }
                continue;
            }

            Match mas = RxAmmoSwap.Match(rawLine);
            if (mas.Success)
            {
                string wn = mas.Groups["name"].Value.Trim();
                string an = mas.Groups["ammo"].Value.Trim();
                string cal = mas.Groups["cal"].Value.Trim();
                var wsSwap = GetOrAdd(wn);
                wsSwap.AmmoSwaps.Add($"{an} ({cal})");
                if (mas.Groups["er"].Success)
                {
                    double swapEr = ParseD(mas.Groups["er"].Value);
                    if (wsSwap.Last3DRigid != null) wsSwap.Last3DRigid.FreeRecoilJ = swapEr;
                    else if (wsSwap.LastTemplate != null) wsSwap.LastTemplate.FreeRecoilJ = swapEr;
                }
                totalAmmoSwaps++;
                continue;
            }

            Match mb = RxBurst.Match(rawLine);
            if (mb.Success)
            {
                string wn = mb.Groups["name"].Value.Trim();
                string meta = mb.Groups["meta"].Value;
                int rds = int.Parse(mb.Groups["rds"].Value, CultureInfo.InvariantCulture);
                bool isAds = meta.Contains("ADS", StringComparison.Ordinal);
                bool isAir = Regex.IsMatch(meta, @"(?:^|,\s*)Air(?:\s*,|\s*$)");
                double stamPct = 100.0, stamDrainPts = 0.0;
                Match mst = RxStam.Match(meta);
                if (mst.Success)
                {
                    stamPct = ParseD(mst.Groups["st"].Value);
                    stamDrainPts = ParseD(mst.Groups["dr"].Value);
                }
                string stance = meta.Split(',')[0].Trim();

                var wsBurst = GetOrAdd(wn);
                double activeEr = (wsBurst.Last3DRigid ?? wsBurst.LastTemplate)?.FreeRecoilJ ?? 0.0;
                var bc = new BurstCapture
                {
                    WeaponName = wn,
                    Rounds = rds,
                    Stance = stance,
                    IsAds = isAds,
                    IsAir = isAir,
                    StamPct = stamPct,
                    StamDrainPts = stamDrainPts,
                    PeakHandP = ParseD(mb.Groups["hp"].Value),
                    PeakHandY = ParseD(mb.Groups["hy"].Value),
                    PeakHandZMm = ParseD(mb.Groups["hz"].Value),
                    PeakShock = ParseD(mb.Groups["sh"].Value),
                    NetClimb = ParseD(mb.Groups["cc"].Value),
                    NetYaw = ParseD(mb.Groups["cy"].Value),
                    EndSplit = ParseD(mb.Groups["es"].Value),
                    ActiveFreeRecoilJ = activeEr,
                };

                wsBurst.Bursts.Add(bc);
                totalBursts++;
                totalRounds += rds;
                if (isAir) totalAirBursts++;
            }
        }

        Console.WriteLine("=== PAR Raid Log Analyzer ===");
        Console.WriteLine($"Log File:     {logPath}");
        Console.WriteLine($"PAR Lines:    {parLines} (warnings={warnings.Count}, errors={errors.Count})");
        Console.WriteLine($"Weapons Seen: {weapons.Count} | Bursts: {totalBursts} ({totalRounds} rds) | Air-Flagged Bursts: {totalAirBursts}/{(totalBursts == 0 ? 1 : totalBursts)} ({(totalBursts > 0 ? 100.0 * totalAirBursts / totalBursts : 0.0):F1}%)");
        Console.WriteLine($"Live Events:  Hands Latched={totalHandsLatch}, Re-latched={totalHandsRelatch} | AmmoSwaps={totalAmmoSwaps}\n");

        if (warnings.Count > 0 || errors.Count > 0)
        {
            Console.WriteLine("--- PAR Warnings & Errors ---");
            foreach (string e in errors.Take(20)) Console.WriteLine("  " + e);
            foreach (string w in warnings.Take(20)) Console.WriteLine("  " + w);
            Console.WriteLine();
        }

        // Flag anomalies per weapon
        foreach (WeaponSummary ws in weapons.Values)
        {
            SynthCapture? rig = ws.Last3DRigid ?? ws.LastTemplate;
            int airCount = ws.Bursts.Count(b => b.IsAir);
            if (airCount > 0) ws.Flags.Add($"AIR({airCount}/{ws.Bursts.Count})");
            if (ws.IsFallback) ws.Flags.Add("FALLBACK_ARCH");
            if (ws.LastTemplate != null && ws.Last3DRigid != null)
            {
                double dh = ws.Last3DRigid.BoreHmMm - ws.LastTemplate.BoreHmMm;
                if (dh >= 6.0) ws.Flags.Add($"H_INFLATED(+{dh:F0}mm)");
                double dr = ws.Last3DRigid.ReachMult - ws.LastTemplate.ReachMult;
                if (dr <= -0.15) ws.Flags.Add($"REACH_DROP({dr:+0.00;-0.00}x)");
            }
            if (ws.Bursts.Count > 0)
            {
                double maxStamPctPerRd = ws.Bursts.Max(b => b.Rounds > 0 ? b.StamDrainPct / b.Rounds : 0.0);
                double maxEndSplit = ws.Bursts.Max(b => Math.Abs(b.EndSplit));
                BurstCapture? badLowEShock = ws.Bursts
                    .Where(b => b.ActiveFreeRecoilJ > 0.0 && b.ActiveFreeRecoilJ < 5.0 && Math.Abs(b.PeakShock) > 1.8)
                    .OrderByDescending(b => Math.Abs(b.PeakShock))
                    .FirstOrDefault();
                if (badLowEShock != null)
                    ws.Flags.Add($"LOW_E_SHOCK({Math.Abs(badLowEShock.PeakShock):F2}d/{badLowEShock.ActiveFreeRecoilJ:F1}J)");
                if (maxStamPctPerRd > 4.0)
                    ws.Flags.Add($"STAM_HIGH({maxStamPctPerRd:F1}%/rd)");
                if (maxEndSplit > 0.25)
                    ws.Flags.Add($"ENDSPLIT({maxEndSplit:F2}d)");
            }
        }

        // Per-weapon burst summary table
        Console.WriteLine("--- Per-Weapon Telemetry & Burst Summary ---");
        Console.WriteLine(
            $"{"Weapon",-22} {"Action",-14} {"M",4} {"Er",5} {"h3D",5} {"Bst",3} {"Air",3} " +
            $"{"PkP",5} {"PkZ",5} {"PkSh",5} {"MaxCl",6} {"Stm%/r",6} {"EndSp",5} Flags");
        Console.WriteLine(new string('-', 123));

        foreach (WeaponSummary ws in weapons.Values.OrderByDescending(w => w.Bursts.Count).ThenBy(w => w.Name, StringComparer.Ordinal))
        {
            SynthCapture? rig = ws.Last3DRigid ?? ws.LastTemplate;
            string wName = ws.Name.Length > 22 ? ws.Name.Substring(0, 22) : ws.Name;
            string act = Shorten(ws.Action, 14);
            double m = rig?.MassKg ?? 0.0;
            double er = rig?.FreeRecoilJ ?? 0.0;
            double h = rig?.BoreHmMm ?? 0.0;

            if (ws.Bursts.Count == 0)
            {
                Console.WriteLine(
                    $"{wName,-22} {act,-14} {m,4:F1} {er,5:F1} {h,5:F1} {0,3} {0,3} " +
                    $"{"-",5} {"-",5} {"-",5} {"-",6} {"-",6} {"-",5} {string.Join(" ", ws.Flags)}");
                continue;
            }

            int airCount = ws.Bursts.Count(b => b.IsAir);
            double pkP = ws.Bursts.Max(b => b.PeakHandP);
            double pkZ = ws.Bursts.Max(b => b.PeakHandZMm);
            double pkSh = ws.Bursts.Max(b => Math.Abs(b.PeakShock));
            double maxCl = ws.Bursts.Max(b => b.NetClimb);
            double meanStamPctRd = ws.Bursts.Sum(b => b.StamDrainPct) / Math.Max(1, ws.Bursts.Sum(b => b.Rounds));
            double maxEs = ws.Bursts.Max(b => Math.Abs(b.EndSplit));

            Console.WriteLine(
                $"{wName,-22} {act,-14} {m,4:F1} {er,5:F1} {h,5:F1} {ws.Bursts.Count,3} {airCount,3} " +
                $"{pkP,5:F2} {pkZ,5:F1} {pkSh,5:F2} {maxCl,6:F2} {meanStamPctRd,6:F2} {maxEs,5:F2} {string.Join(" ", ws.Flags)}");
        }

        // Template vs 3D-Rigid jump table
        var rigPairs = weapons.Values.Where(w => w.LastTemplate != null && w.Last3DRigid != null).ToList();
        if (rigPairs.Count > 0)
        {
            Console.WriteLine("\n--- Template -> 3D-Rigid Rig Jumps ---");
            Console.WriteLine(
                $"{"Weapon",-22} {"h_Tpl",6} {"h_3D",6} {"dh",6} {"Drop3D",7} {"Rch_T",6} {"Rch_3",6} {"Ip_T",5} {"Ip_3",5} {"ADS3",5} {"Hold",5}");
            Console.WriteLine(new string('-', 95));
            foreach (WeaponSummary ws in rigPairs.OrderByDescending(w => Math.Abs(w.Last3DRigid!.BoreHmMm - w.LastTemplate!.BoreHmMm)))
            {
                var t = ws.LastTemplate!;
                var r = ws.Last3DRigid!;
                string wName = ws.Name.Length > 22 ? ws.Name.Substring(0, 22) : ws.Name;
                double dh = r.BoreHmMm - t.BoreHmMm;
                string dropStr = r.ButtpadDropMm >= 0.0 ? $"{r.ButtpadDropMm:F0}mm" : "-";
                Console.WriteLine(
                    $"{wName,-22} {t.BoreHmMm,5:F1}m {r.BoreHmMm,5:F1}m {dh,+5:F1}m {dropStr,7} " +
                    $"{t.ReachMult,5:F2}x {r.ReachMult,5:F2}x {t.Ip,5:F2} {r.Ip,5:F2} {r.AdsMult,4:F2}x {r.HoldSec,4:F0}s");
            }
        }

        if (verbose)
        {
            Console.WriteLine("\n--- Individual Bursts ---");
            foreach (WeaponSummary ws in weapons.Values.Where(w => w.Bursts.Count > 0))
            {
                foreach (BurstCapture b in ws.Bursts)
                {
                    Console.WriteLine(
                        $"  {ws.Name,-20} {b.Rounds,2}rd {(b.IsAds ? "ADS" : "Hip")} {(b.IsAir ? "AIR" : "GND")} | " +
                        $"P={b.PeakHandP:F2}d Z={b.PeakHandZMm:F1}mm Sh={b.PeakShock:F2}d Cl={b.NetClimb:F2}d " +
                        $"Stam=-{b.StamDrainPts:F1}pts ({b.StamDrainPct:F1}%, {(b.Rounds > 0 ? b.StamDrainPct / b.Rounds : 0.0):F2}%/rd) EndSp={b.EndSplit:+0.00;-0.00}d");
                }
            }

            if (totalAmmoSwaps > 0)
            {
                Console.WriteLine($"\n--- Live Ammo Swaps ({totalAmmoSwaps}) ---");
                foreach (WeaponSummary ws in weapons.Values.Where(w => w.AmmoSwaps.Count > 0))
                {
                    Console.WriteLine($"  {ws.Name}: {string.Join(" -> ", ws.AmmoSwaps)}");
                }
            }
        }

        return errors.Count > 0 ? 1 : 0;
    }

    private static double ParseD(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;

    private static string Shorten(string s, int max)
    {
        if (string.IsNullOrEmpty(s)) return "-";
        return s.Length <= max ? s : s.Substring(0, max);
    }
}
