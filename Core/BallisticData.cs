using System;

namespace PhysicallyAccurateRecoil.Core;

/// <summary>
/// Physical specifications for a cartridge family, keyed by EFT Caliber strings.
/// Pure .NET (zero EFT/Unity dependencies) so the entire catalog and sanitizer can be
/// transferred directly to SPT 5 and verified offline via `Tests --audit-db <items.json>`.
/// </summary>
public readonly struct CaliberSpec
{
    public readonly string CanonicalKey;
    public readonly string DisplayName;
    public readonly string[] MatchTokens;
    public readonly double DefaultBulletMassG;
    public readonly double DefaultVelocityMps;
    public readonly double DefaultCartridgeWeightKg;
    public readonly double DefaultDiameterMm;
    public readonly bool IsSmoothbore;
    public readonly bool IsPistolCaliber;

    /// <summary>
    /// Physical upper muzzle kinetic energy bound (J) for guarding BSG copy-pasted heavy bullet
    /// masses (e.g. .300 BLK 9.3g @ 853 m/s = 3,383 J). Set to 0 to disable energy-based mass capping
    /// for calibers whose mass values are trustworthy and speed differences are intentional gameplay tuning.
    /// </summary>
    public readonly double MaxCaseEnergyJ;

    /// <summary>
    /// Optional mass threshold (g) above which MaxCaseEnergyJ mass capping activates.
    /// Prevents intentional high-velocity meme rounds with accurate bullet mass (e.g. 19.4g .50 AE Bull)
    /// from losing their real bullet mass while still catching copy-pasted overweight bullets (e.g. 26.4g Hawk).
    /// </summary>
    public readonly double EnergyCapMinMassG;

    /// <summary>
    /// Hard projectile mass ceiling (g) for payloads where a mod copied full cartridge weight into
    /// BulletMassGram (e.g. 25x59mm 250g cartridge vs 132g projectile). 0 = no caliber-specific ceiling.
    /// </summary>
    public readonly double MaxProjectileMassG;

    /// <summary>
    /// Physical case propellant capacity ceiling (g). Prevents high-velocity gameplay buffs or DB bugs
    /// from synthesizing physically impossible powder charges (e.g. 44 grains inside a .300 BLK case).
    /// </summary>
    public readonly double MaxPowderMassG;

    /// <summary>
    /// Expected nominal bore diameter (mm) used only to detect copy-pasted wrong-caliber templates
    /// (e.g. .45 ACP Match/RIP cloned from 9x19 with 9.00mm diameter and 7.46g mass). 0 = unchecked.
    /// </summary>
    public readonly double MinPlausibleDiameterMm;

    /// <summary>
    /// Standard SAAMI/CIP test barrel length (inches) at which <see cref="DefaultVelocityMps"/> and EFT's
    /// cartridge <c>InitialSpeed</c> are rated. Used for first-principles interior-ballistics barrel-length scaling.
    /// </summary>
    public readonly double TestBarrelIn;

    public CaliberSpec(
        string canonicalKey,
        string displayName,
        string[] matchTokens,
        double defaultBulletMassG,
        double defaultVelocityMps,
        double defaultCartridgeWeightKg,
        double defaultDiameterMm,
        bool isSmoothbore,
        bool isPistolCaliber,
        double maxCaseEnergyJ,
        double maxPowderMassG,
        double energyCapMinMassG = 0.0,
        double maxProjectileMassG = 0.0,
        double minPlausibleDiameterMm = 0.0,
        double testBarrelIn = 16.0)
    {
        CanonicalKey = canonicalKey;
        DisplayName = displayName;
        MatchTokens = matchTokens;
        DefaultBulletMassG = defaultBulletMassG;
        DefaultVelocityMps = defaultVelocityMps;
        DefaultCartridgeWeightKg = defaultCartridgeWeightKg;
        DefaultDiameterMm = defaultDiameterMm;
        IsSmoothbore = isSmoothbore;
        IsPistolCaliber = isPistolCaliber;
        MaxCaseEnergyJ = maxCaseEnergyJ;
        MaxPowderMassG = maxPowderMassG;
        EnergyCapMinMassG = energyCapMinMassG;
        MaxProjectileMassG = maxProjectileMassG;
        MinPlausibleDiameterMm = minPlausibleDiameterMm;
        TestBarrelIn = testBarrelIn;
    }
}

public readonly struct SanitizedAmmoResult
{
    public readonly double EjectaKg;
    public readonly double PowderKg;
    public readonly double SanitizedProjectileGrams;
    public readonly double WadGrams;
    public readonly bool WasSanitized;
    public readonly string RuleTag;
    public readonly double EffectiveVelocityMps;

    public SanitizedAmmoResult(
        double ejectaKg,
        double powderKg,
        double sanitizedProjectileGrams,
        double wadGrams,
        bool wasSanitized,
        string ruleTag,
        double effectiveVelocityMps = 0.0)
    {
        EjectaKg = ejectaKg;
        PowderKg = powderKg;
        SanitizedProjectileGrams = sanitizedProjectileGrams;
        WadGrams = wadGrams;
        WasSanitized = wasSanitized;
        RuleTag = ruleTag;
        EffectiveVelocityMps = effectiveVelocityMps;
    }
}

/// <summary>
/// Table-driven catalog of all vanilla EFT (31) and known modded (9 WTT) calibers.
/// Ordered most-specific first so substring matching never collides across related calibers.
/// </summary>
public static class BallisticCatalog
{
    public static readonly CaliberSpec DefaultFallback = new(
        "Caliber556x45NATO", "5.56x45", new[] { "556x45", "556" },
        defaultBulletMassG: 4.0, defaultVelocityMps: 900.0, defaultCartridgeWeightKg: 0.012, defaultDiameterMm: 5.56,
        isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 1900.0, maxPowderMassG: 1.85);

    public static readonly CaliberSpec[] Calibers =
    {
        // --- Smoothbore Shotguns (SAAMI/CIP standard 20" test barrel) ---
        new("Caliber12g", "12ga", new[] { "12g", "12/70", "12x70" },
            defaultBulletMassG: 32.0, defaultVelocityMps: 405.0, defaultCartridgeWeightKg: 0.050, defaultDiameterMm: 18.5,
            isSmoothbore: true, isPistolCaliber: false, maxCaseEnergyJ: 0.0, maxPowderMassG: 2.35, testBarrelIn: 20.0),
        new("Caliber20g", "20ga", new[] { "20g", "20/70", "20x70" },
            defaultBulletMassG: 24.0, defaultVelocityMps: 410.0, defaultCartridgeWeightKg: 0.036, defaultDiameterMm: 15.6,
            isSmoothbore: true, isPistolCaliber: false, maxCaseEnergyJ: 0.0, maxPowderMassG: 1.65,
            maxProjectileMassG: 24.0, testBarrelIn: 20.0),
        new("Caliber23x75", "23x75mm", new[] { "23x75" },
            defaultBulletMassG: 50.0, defaultVelocityMps: 350.0, defaultCartridgeWeightKg: 0.080, defaultDiameterMm: 23.0,
            isSmoothbore: true, isPistolCaliber: false, maxCaseEnergyJ: 0.0, maxPowderMassG: 3.40, testBarrelIn: 20.0),

        // --- Heavy Payload / Anti-Materiel & Magnum Sniper (Vanilla + WTT) ---
        new("Caliber25x59", "25x59mm", new[] { "25x59" },
            defaultBulletMassG: 132.0, defaultVelocityMps: 425.0, defaultCartridgeWeightKg: 0.250, defaultDiameterMm: 25.0,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 0.0, maxPowderMassG: 14.0,
            maxProjectileMassG: 135.0, testBarrelIn: 18.0),
        new("Caliber127x99", ".50 BMG", new[] { "127x99", "50bmg" },
            defaultBulletMassG: 43.0, defaultVelocityMps: 880.0, defaultCartridgeWeightKg: 0.115, defaultDiameterMm: 12.95,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 20500.0, maxPowderMassG: 16.5, testBarrelIn: 29.0),
        new("Caliber1036x77", ".408 CheyTac", new[] { "1036x77", "408" },
            defaultBulletMassG: 27.0, defaultVelocityMps: 974.0, defaultCartridgeWeightKg: 0.068, defaultDiameterMm: 10.36,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 13500.0, maxPowderMassG: 10.5, testBarrelIn: 29.0),
        new("Caliber86x63", ".338 NM", new[] { "86x63", "338nm", "338 norm" },
            defaultBulletMassG: 19.4, defaultVelocityMps: 845.0, defaultCartridgeWeightKg: 0.042, defaultDiameterMm: 8.60,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 7400.0, maxPowderMassG: 5.90, testBarrelIn: 24.0),
        new("Caliber86x70", ".338 LM", new[] { "86x70", "338" },
            defaultBulletMassG: 16.2, defaultVelocityMps: 900.0, defaultCartridgeWeightKg: 0.044, defaultDiameterMm: 8.60,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 7600.0, maxPowderMassG: 6.20, testBarrelIn: 24.0),
        new("Caliber762x67B", ".300 Win Mag", new[] { "762x67" },
            defaultBulletMassG: 12.3, defaultVelocityMps: 910.0, defaultCartridgeWeightKg: 0.032, defaultDiameterMm: 7.82,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 6200.0, maxPowderMassG: 5.20, testBarrelIn: 24.0),
        new("Caliber93x64", "9.3x64mm", new[] { "93x64" },
            defaultBulletMassG: 17.0, defaultVelocityMps: 760.0, defaultCartridgeWeightKg: 0.036, defaultDiameterMm: 9.30,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 6000.0, maxPowderMassG: 4.80, testBarrelIn: 24.0),

        // --- Full-Power Rifles ---
        new("Caliber792x57", "7.92x57mm", new[] { "792x57" },
            defaultBulletMassG: 12.8, defaultVelocityMps: 780.0, defaultCartridgeWeightKg: 0.026, defaultDiameterMm: 8.22,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 4400.0, maxPowderMassG: 3.40, testBarrelIn: 24.0),
        new("Caliber762x54R", "7.62x54R", new[] { "762x54" },
            defaultBulletMassG: 9.8, defaultVelocityMps: 840.0, defaultCartridgeWeightKg: 0.024, defaultDiameterMm: 7.92,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 4300.0, maxPowderMassG: 3.40, testBarrelIn: 24.0),
        new("Caliber762x51", "7.62x51", new[] { "762x51" },
            defaultBulletMassG: 9.5, defaultVelocityMps: 833.0, defaultCartridgeWeightKg: 0.024, defaultDiameterMm: 7.82,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 4000.0, maxPowderMassG: 3.20, testBarrelIn: 20.0),
        new("Caliber784x49", ".308 ME", new[] { "784x49" },
            defaultBulletMassG: 9.75, defaultVelocityMps: 838.0, defaultCartridgeWeightKg: 0.024, defaultDiameterMm: 7.84,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 3900.0, maxPowderMassG: 3.10, testBarrelIn: 24.0),
        new("Caliber68x51", "6.8x51", new[] { "68x51" },
            defaultBulletMassG: 8.7, defaultVelocityMps: 914.0, defaultCartridgeWeightKg: 0.022, defaultDiameterMm: 6.80,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 4100.0, maxPowderMassG: 2.95, testBarrelIn: 16.0),
        new("Caliber127x55", "12.7x55mm", new[] { "127x55" },
            defaultBulletMassG: 33.0, defaultVelocityMps: 300.0, defaultCartridgeWeightKg: 0.056, defaultDiameterMm: 12.70,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 0.0, maxPowderMassG: 2.30, testBarrelIn: 13.0),

        // --- Intermediate & Special Rifles ---
        new("Caliber366TKM", ".366 TKM", new[] { "366" },
            defaultBulletMassG: 13.5, defaultVelocityMps: 600.0, defaultCartridgeWeightKg: 0.022, defaultDiameterMm: 9.55,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 2450.0, maxPowderMassG: 2.00, testBarrelIn: 20.0),
        new("Caliber762x39", "7.62x39", new[] { "762x39" },
            defaultBulletMassG: 7.9, defaultVelocityMps: 715.0, defaultCartridgeWeightKg: 0.016, defaultDiameterMm: 7.92,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 2450.0, maxPowderMassG: 1.95, testBarrelIn: 16.3),
        new("Caliber762x35", ".300 BLK", new[] { "762x35" },
            defaultBulletMassG: 9.3, defaultVelocityMps: 605.0, defaultCartridgeWeightKg: 0.015, defaultDiameterMm: 7.82,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 1950.0, maxPowderMassG: 1.45, testBarrelIn: 11.0),
        new("Caliber58x42", "5.8x42mm", new[] { "58x42" },
            defaultBulletMassG: 4.6, defaultVelocityMps: 880.0, defaultCartridgeWeightKg: 0.012, defaultDiameterMm: 5.80,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 2250.0, maxPowderMassG: 1.85, testBarrelIn: 16.0),
        new("Caliber556x45NATO", "5.56x45", new[] { "556x45", "556" },
            defaultBulletMassG: 4.0, defaultVelocityMps: 900.0, defaultCartridgeWeightKg: 0.012, defaultDiameterMm: 5.56,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 1900.0, maxPowderMassG: 1.85, testBarrelIn: 16.0),
        new("Caliber545x39", "5.45x39", new[] { "545x39", "545" },
            defaultBulletMassG: 3.4, defaultVelocityMps: 890.0, defaultCartridgeWeightKg: 0.010, defaultDiameterMm: 5.60,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 1750.0, maxPowderMassG: 1.65, testBarrelIn: 16.3),
        new("Caliber9x39", "9x39mm", new[] { "9x39" },
            defaultBulletMassG: 16.0, defaultVelocityMps: 290.0, defaultCartridgeWeightKg: 0.023, defaultDiameterMm: 9.25,
            isSmoothbore: false, isPistolCaliber: false, maxCaseEnergyJ: 1100.0, maxPowderMassG: 0.85, testBarrelIn: 8.0),

        // --- PDW / High-Velocity Small Bore ---
        new("Caliber57x28", "5.7x28mm", new[] { "57x28" },
            defaultBulletMassG: 2.0, defaultVelocityMps: 650.0, defaultCartridgeWeightKg: 0.006, defaultDiameterMm: 5.70,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 545.0, maxPowderMassG: 0.58, testBarrelIn: 10.4),
        new("Caliber46x30", "4.6x30mm", new[] { "46x30" },
            defaultBulletMassG: 2.0, defaultVelocityMps: 680.0, defaultCartridgeWeightKg: 0.007, defaultDiameterMm: 4.65,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 600.0, maxPowderMassG: 0.55, testBarrelIn: 7.1),

        // --- Magnum Handgun / Lever-Action ---
        new("Caliber127x33", ".50 AE", new[] { "127x33" },
            defaultBulletMassG: 19.4, defaultVelocityMps: 440.0, defaultCartridgeWeightKg: 0.032, defaultDiameterMm: 12.70,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 2150.0, maxPowderMassG: 2.40,
            energyCapMinMassG: 22.0, testBarrelIn: 6.0),
        new("Caliber11x33R", ".44 Mag", new[] { "11x33" },
            defaultBulletMassG: 15.55, defaultVelocityMps: 445.0, defaultCartridgeWeightKg: 0.024, defaultDiameterMm: 10.90,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 2400.0, maxPowderMassG: 1.75,
            minPlausibleDiameterMm: 10.50, testBarrelIn: 6.5),
        new("Caliber9x33R", ".357 Mag", new[] { "9x33" },
            defaultBulletMassG: 10.2, defaultVelocityMps: 420.0, defaultCartridgeWeightKg: 0.017, defaultDiameterMm: 9.07,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 1350.0, maxPowderMassG: 1.15, testBarrelIn: 6.0),

        // --- Service Pistol & SMG Calibers ---
        new("Caliber1143x23ACP", ".45 ACP", new[] { "1143x23", "1143" },
            defaultBulletMassG: 14.9, defaultVelocityMps: 270.0, defaultCartridgeWeightKg: 0.021, defaultDiameterMm: 11.43,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 680.0, maxPowderMassG: 0.70,
            minPlausibleDiameterMm: 10.00, testBarrelIn: 5.0),
        new("Caliber9x21", "9x21mm", new[] { "9x21" },
            defaultBulletMassG: 6.7, defaultVelocityMps: 410.0, defaultCartridgeWeightKg: 0.013, defaultDiameterMm: 9.02,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 800.0, maxPowderMassG: 0.65, testBarrelIn: 4.7),
        new("Caliber762x25TT", "7.62x25 TT", new[] { "762x25" },
            defaultBulletMassG: 5.5, defaultVelocityMps: 430.0, defaultCartridgeWeightKg: 0.011, defaultDiameterMm: 7.85,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 0.0, maxPowderMassG: 0.65, testBarrelIn: 4.6),
        new("Caliber9x19PARA", "9x19mm", new[] { "9x19" },
            defaultBulletMassG: 7.5, defaultVelocityMps: 380.0, defaultCartridgeWeightKg: 0.011, defaultDiameterMm: 9.02,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 750.0, maxPowderMassG: 0.55, testBarrelIn: 4.5),
        new("Caliber9x18PM", "9x18 PM", new[] { "9x18" },
            defaultBulletMassG: 6.1, defaultVelocityMps: 315.0, defaultCartridgeWeightKg: 0.010, defaultDiameterMm: 9.27,
            isSmoothbore: false, isPistolCaliber: true, maxCaseEnergyJ: 520.0, maxPowderMassG: 0.40, testBarrelIn: 3.7),
    };

    /// <summary>
    /// Computes physical muzzle velocity from cartridge baseline velocity and actual barrel length using
    /// smooth C^infinity interior-ballistics power-law scaling relative to the caliber's SAAMI/CIP test barrel.
    /// Completely immune to arbitrary BSG/mod barrel Velocity% RPG buffs and nerfs (e.g. -19% 20" Mosin vs +10% 20" M700).
    /// </summary>
    public static double ComputePhysicalMuzzleVelocity(
        double baseAmmoVelMps,
        double barrelLengthIn,
        double fallbackRefBarrelIn,
        bool isSmoothbore,
        bool hasCalSpec,
        in CaliberSpec spec)
    {
        double testBarrelIn = (hasCalSpec && spec.TestBarrelIn > 1.0)
            ? spec.TestBarrelIn
            : SafeMath.FiniteClamp(fallbackRefBarrelIn, 1.8, 36.0, 16.0);
        double safeBarrelIn = SafeMath.FiniteClamp(barrelLengthIn, 1.8, 36.0, testBarrelIn);
        double ratio = safeBarrelIn / Math.Max(1.8, testBarrelIn);

        bool smooth = isSmoothbore || (hasCalSpec && spec.IsSmoothbore);
        bool pistol = hasCalSpec && spec.IsPistolCaliber;

        double exp;
        double minMult;
        double maxMult;
        if (smooth)
        {
            exp = 0.10;
            minMult = 0.86;
            maxMult = 1.08;
        }
        else if (pistol)
        {
            // Smooth C^1 blend from service pistol (<=380 m/s, exp=0.13) to magnum handgun (>=450 m/s, exp=0.16)
            // so there is zero non-monotonic cliff across 415 m/s.
            double magBlend = SupportArmBiomechanics.SmoothStep01((baseAmmoVelMps - 380.0) / 70.0);
            exp = 0.13 + 0.03 * magBlend;
            minMult = 0.82;
            maxMult = 1.20;
        }
        else
        {
            // Smooth C^1 blend from subsonic rifle (<=320 m/s, exp=0.08) to supersonic rifle (>=400 m/s, exp=0.19)
            // so there is zero non-monotonic velocity cliff across 350 m/s on short barrels.
            double superBlend = SupportArmBiomechanics.SmoothStep01((baseAmmoVelMps - 320.0) / 80.0);
            exp = 0.08 + 0.11 * superBlend;
            minMult = 0.88 - 0.16 * superBlend;
            maxMult = 1.08 + 0.07 * superBlend;
        }

        double velMult = SafeMath.Clamp(Math.Pow(ratio, exp), minMult, maxMult);
        return SafeMath.Clamp(baseAmmoVelMps * velMult, 60.0, 1800.0);
    }

    public static bool TryGetSpec(string? caliber, out CaliberSpec spec)
    {
        if (!string.IsNullOrEmpty(caliber))
        {
            // Check JSON override/extension calibers first so mod authors can add or tune any caliber cleanly.
            if (PartRuleRegistry.Current.TryGetCaliberOverride(caliber, out spec))
                return true;

            for (int i = 0; i < Calibers.Length; i++)
            {
                ref readonly CaliberSpec c = ref Calibers[i];
                if (string.Equals(caliber, c.CanonicalKey, StringComparison.OrdinalIgnoreCase))
                {
                    spec = c;
                    return true;
                }
                for (int t = 0; t < c.MatchTokens.Length; t++)
                {
                    if (caliber!.IndexOf(c.MatchTokens[t], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        spec = c;
                        return true;
                    }
                }
            }
        }
        spec = DefaultFallback;
        return false;
    }

    public static AmmoPhysicsInput CreateFallbackAmmo(string? caliber)
    {
        bool matched = TryGetSpec(caliber, out CaliberSpec spec);
        return new AmmoPhysicsInput
        {
            Name = matched ? $"{spec.DisplayName} Default" : "5.56 Default",
            Caliber = !string.IsNullOrEmpty(caliber) ? caliber! : spec.CanonicalKey,
            BulletMassGrams = spec.DefaultBulletMassG,
            ProjectileCount = 1,
            InitialSpeedMps = spec.DefaultVelocityMps,
            CartridgeWeightKg = spec.DefaultCartridgeWeightKg,
            BulletDiameterMm = spec.DefaultDiameterMm,
        };
    }
}

/// <summary>
/// Condition-gated, self-verifying sanitizer for EFT / modded ammo data.
/// Every rule checks explicit physical contradictions (copy-pasted wrong-caliber diameter,
/// impossible case kinetic energy, 0g/typo shotgun pellets, shell-mass-in-bullet-field, etc.),
/// so rules auto-disable cleanly if BSG or a mod author fixes the upstream template in SPT 5.
/// </summary>
public static class AmmoDataSanitizer
{
    public static SanitizedAmmoResult Evaluate(AmmoPhysicsInput ammo)
    {
        if (ammo == null)
            return new SanitizedAmmoResult(0.004, 0.0014, 4.0, 0.0, false, string.Empty);

        bool hasCalSpec = BallisticCatalog.TryGetSpec(ammo.Caliber, out CaliberSpec spec);
        bool isShotgun = ammo.IsShotgunCaliber() || (hasCalSpec && spec.IsSmoothbore);
        double v = SafeMath.FiniteClamp(ammo.InitialSpeedMps, 40.0, 1800.0, 400.0);
        int count = Math.Max(1, Math.Min(64, ammo.ProjectileCount));
        double bm = SafeMath.FiniteClamp(ammo.BulletMassGrams, 0.0, 300.0, 0.0);
        double shellG = SafeMath.FiniteClamp(ammo.CartridgeWeightKg, 0.0, 0.500, 0.012) * 1000.0;
        double dia = SafeMath.FiniteClamp(ammo.BulletDiameterMm, 0.0, 40.0, 0.0);
        string name = ammo.Name ?? string.Empty;
        string templateName = ammo.TemplateName ?? string.Empty;

        // Explicit override bypass (used by unit tests / sandbox presets)
        if (ammo.OverrideEjectaGrams.HasValue && SafeMath.IsFinite(ammo.OverrideEjectaGrams.Value) && ammo.OverrideEjectaGrams.Value > 0.0)
        {
            double wadOvr = SafeMath.FiniteClamp(ammo.WadMassGrams, 0.0, 10.0, 0.0);
            double ejKgOvr = SafeMath.Clamp((ammo.OverrideEjectaGrams.Value + wadOvr) * 1e-3, 0.0005, 0.200);
            double mpOvr = ComputePowderKg(ejKgOvr, v, isShotgun, hasCalSpec, in spec, out _);
            return new SanitizedAmmoResult(ejKgOvr, mpOvr, ammo.OverrideEjectaGrams.Value, wadOvr, false, string.Empty, v);
        }

        double rawG = bm * count;
        string ruleTag = string.Empty;
        double wadG = 0.0;

        if (isShotgun)
        {
            wadG = ammo.WadMassGrams > 0.0 && SafeMath.IsFinite(ammo.WadMassGrams)
                ? SafeMath.Clamp(ammo.WadMassGrams, 0.0, 10.0)
                : 2.5;

            bool looksRubberBaton = bm <= 0.01
                && v <= 300.0
                && (ContainsAnyName(name, templateName, "volna")
                    || ContainsAnyName(name, templateName, "wave_r")
                    || ContainsAnyName(name, templateName, "wave-r")
                    || ContainsAnyName(name, templateName, "rubber")
                    || ContainsAnyName(name, templateName, "волна")
                    || ContainsAnyName(name, templateName, "резин"));

            bool looks20gClonedFlechette = count > 1
                && hasCalSpec && spec.CanonicalKey == "Caliber20g"
                && rawG > 22.0
                && (ContainsAnyName(name, templateName, "flechette") || ContainsAnyName(name, templateName, "флешет"));

            // Threshold 0.36 preserves real 12/70 8.5mm Magnum 00 buckshot (8 x 3.38g = 27.04g / 59g = 0.458)
            // and 6.5mm Express (0.394), while catching BSG decimal typos (< 8g: 7mm, Flechette, Piranha)
            // and genuinely undersized 20ga (0.29-0.31) / 4-gauge 23x75 Shrapnel clones (0.338).
            bool multiPelletUndersized = count > 1 && shellG > 15.0 && rawG < 0.36 * shellG;

            if (looksRubberBaton)
            {
                rawG = 18.0;
                ruleTag = "sg-rubber-baton";
            }
            else if (looks20gClonedFlechette)
            {
                rawG = SafeMath.Clamp(shellG * 0.50, 14.0, 20.0);
                ruleTag = "sg-20g-flechette-clone";
            }
            else if (rawG < 8.0 || multiPelletUndersized)
            {
                bool wasTypo = rawG < 8.0;
                double fillFrac = (hasCalSpec && spec.CanonicalKey == "Caliber23x75") ? 0.60 : 0.54;
                rawG = shellG > 15.0 ? SafeMath.Clamp(shellG * fillFrac, 12.0, 62.0) : 26.0;
                ruleTag = wasTypo ? "sg-pellet-typo" : "sg-pellet-cap";
            }
            else if (shellG > 15.0 && rawG > 0.78 * shellG)
            {
                // Guard shells where BSG put full shell or impossible sabot mass into BulletMassGram
                // (e.g. 23x75 Barrikada 80g/80g -> 52g, 12/70 .50 BMG sabot 45g/55g = 81.8% -> 35.8g,
                // while preserving real heavy 12ga slugs like Grizzly-40 40g/55g = 72.7% and Lead 36.6g/50g = 73.2%).
                rawG = SafeMath.Clamp(shellG * 0.65, 18.0, 60.0);
                ruleTag = "sg-shell-in-bullet";
            }

            // Hard per-gauge payload ceiling (e.g. 20/70 7.5mm BSG copy-paste 8x3.5g=28g -> 24g realistic 20ga load).
            if (hasCalSpec && spec.MaxProjectileMassG > 0.0 && rawG > spec.MaxProjectileMassG)
            {
                rawG = spec.MaxProjectileMassG;
                ruleTag = AppendTag(ruleTag, "proj-mass-cap");
            }

            double ejectaKg = SafeMath.Clamp((rawG + wadG) * 1e-3, 0.005, 0.160);
            double powderKg = ComputePowderKg(ejectaKg, v, isShotgun: true, hasCalSpec, in spec, out bool powClamped);
            if (powClamped)
                ruleTag = AppendTag(ruleTag, "pow-cap");
            return new SanitizedAmmoResult(ejectaKg, powderKg, rawG, wadG, !string.IsNullOrEmpty(ruleTag), ruleTag, v);
        }

        // --- Non-shotgun cartridges ---
        // Rule 1: Ultra-low-velocity plastic/toy projectiles (e.g. 6mm Airsoft BB: 0.02g @ 70 m/s, Weight=20g)
        // Must NOT trigger the missing-mass cartridge-weight fallback!
        bool isToyBb = v < 120.0 && rawG > 0.0 && rawG < 0.5
            && (ContainsAnyName(name, templateName, "bb") || ContainsAnyName(name, templateName, "airsoft") || v < 90.0);

        if (isToyBb)
        {
            rawG = SafeMath.Clamp(Math.Max(0.20, rawG), 0.12, 0.50);
            ruleTag = "toy-bb";
        }
        else if (rawG < 0.05)
        {
            // Missing BulletMassGram fallback for broken custom ammo
            rawG = shellG > 2.0 ? SafeMath.Clamp(shellG * 0.38, 1.5, 50.0) : (hasCalSpec ? spec.DefaultBulletMassG : 5.0);
            ruleTag = "missing-mass";
        }
        else if (hasCalSpec)
        {
            // Rule 2: Hard projectile ceiling (e.g. 25x59mm 250g full cartridge mass -> 135g real HEDP projectile)
            if (spec.MaxProjectileMassG > 0.0 && rawG > spec.MaxProjectileMassG)
            {
                rawG = spec.MaxProjectileMassG;
                ruleTag = AppendTag(ruleTag, "proj-mass-cap");
            }

            // Rule 3: Wrong-caliber diameter copy-paste under-mass (and cloned under-velocity) guard.
            // Catches BSG .45 Match/RIP cloned from 9x19 (Dia=9.00mm, BM=7.46g) & WTT .44 Mag cloned from .357
            // (Dia=10.09mm, BM=10.2g, Weight=20g, v=369 m/s). Restores the true caliber baseline mass (not a fraction
            // of a likewise-cloned shell weight) and floors non-subsonic cloned velocity before powder estimation.
            if (spec.MinPlausibleDiameterMm > 0.0
                && dia > 1.0 && dia < spec.MinPlausibleDiameterMm
                && rawG < spec.DefaultBulletMassG * 0.72)
            {
                rawG = spec.DefaultBulletMassG;
                ruleTag = AppendTag(ruleTag, "cal-clone-under");

                bool looksSubsonic = ContainsAnyName(name, templateName, "subsonic")
                    || ContainsAnyName(name, templateName, "whisper")
                    || ContainsAnyName(name, templateName, "quiet")
                    || ContainsAnyName(name, templateName, " us")
                    || ContainsAnyName(name, templateName, "_us")
                    || ContainsAnyName(name, templateName, "ус");
                if (!looksSubsonic && spec.DefaultVelocityMps > 0.0 && v < spec.DefaultVelocityMps * 0.90)
                {
                    v = spec.DefaultVelocityMps;
                    ruleTag = AppendTag(ruleTag, "vel-floor");
                }
                else if (spec.DefaultVelocityMps > 0.0 && v > spec.DefaultVelocityMps * 1.15)
                {
                    // Also restore velocity when a faster small-caliber template was copied into a slower
                    // heavy-caliber round (e.g. BSG .45 ACP FMJ cloned from 9x19 @ 340 m/s -> 270 m/s).
                    v = spec.DefaultVelocityMps;
                    ruleTag = AppendTag(ruleTag, "vel-cap");
                }
            }

            // Rule 4: Physical case-energy upper mass conservation guard: m_eff = min(m, 2 * E_max / v^2)
            if (spec.MaxCaseEnergyJ > 0.0 && (spec.EnergyCapMinMassG <= 0.0 || rawG >= spec.EnergyCapMinMassG))
            {
                double rawEnergyJ = 0.5 * (rawG * 1e-3) * v * v;
                if (rawEnergyJ > spec.MaxCaseEnergyJ)
                {
                    double cappedG = (2.0 * spec.MaxCaseEnergyJ / (v * v)) * 1000.0;
                    if (cappedG < rawG)
                    {
                        rawG = SafeMath.Clamp(cappedG, 1.0, rawG);
                        ruleTag = AppendTag(ruleTag, "case-E-cap");
                    }
                }
            }
        }

        double ejKg = SafeMath.Clamp(rawG * 1e-3, 0.00015, 0.200);
        double powKg = ComputePowderKg(ejKg, v, isShotgun: false, hasCalSpec, in spec, out bool powderCapped);
        if (powderCapped)
            ruleTag = AppendTag(ruleTag, "pow-cap");

        return new SanitizedAmmoResult(ejKg, powKg, rawG, 0.0, !string.IsNullOrEmpty(ruleTag), ruleTag, v);
    }

    private static double ComputePowderKg(
        double ejectaKg,
        double baseVelocityMps,
        bool isShotgun,
        bool hasCalSpec,
        in CaliberSpec spec,
        out bool wasCapped)
    {
        wasCapped = false;
        double eB = 0.5 * ejectaKg * baseVelocityMps * baseVelocityMps;

        double jPerG;
        if (isShotgun)
        {
            jPerG = 1220.0;
        }
        else if (hasCalSpec && spec.IsPistolCaliber)
        {
            // Pistol / PDW cartridges: smooth efficiency ramp ~1040..1150 J/g (fixes 5.7 & 9mm powder slightly low)
            double t = SafeMath.Clamp((baseVelocityMps - 260.0) / 480.0, 0.0, 1.0);
            jPerG = 1150.0 - 110.0 * t;
        }
        else
        {
            // Rifle cartridges: subsonic rifle loads lose pressure efficiency (~920 J/g);
            // standard supersonic rifles sit near ~1120 J/g (~30% ballistic efficiency).
            double t = SafeMath.Clamp((baseVelocityMps - 300.0) / 550.0, 0.0, 1.0);
            jPerG = 920.0 + 200.0 * t;
        }

        double powG = eB / jPerG;

        // Low-velocity subsonic rifle cartridges (5.45 US, 7.62 US, 9x39, 12.7x55 PS12) still need
        // minimum charge-to-bullet mass (~4.8-5.5%) to clear the barrel without squibbing.
        if (!isShotgun && baseVelocityMps >= 180.0 && baseVelocityMps < 400.0)
        {
            double minRatio = (hasCalSpec && spec.IsPistolCaliber) ? 0.042 : 0.050;
            double minPowG = ejectaKg * 1000.0 * minRatio;
            if (powG < minPowG)
                powG = minPowG;
        }

        if (hasCalSpec && spec.MaxPowderMassG > 0.0 && powG > spec.MaxPowderMassG)
        {
            powG = spec.MaxPowderMassG;
            wasCapped = true;
        }

        return SafeMath.Clamp(powG * 1e-3, 0.00002, 0.050);
    }

    private static bool ContainsAnyName(string name, string templateName, string needle)
    {
        return ContainsIgnoreCase(name, needle) || ContainsIgnoreCase(templateName, needle);
    }

    private static bool ContainsIgnoreCase(string haystack, string needle)
    {
        return !string.IsNullOrEmpty(haystack)
            && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string AppendTag(string existing, string next)
    {
        return string.IsNullOrEmpty(existing) ? next : $"{existing}+{next}";
    }
}
