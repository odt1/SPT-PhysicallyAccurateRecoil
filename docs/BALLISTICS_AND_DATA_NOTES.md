# Ballistics, Database Guards & SPT 5 Porting Notes

This document records the exact boundary between **condition-gated database guards** (automatically applied by Physically Accurate Recoil when BSG or modded item templates contain physical contradictions) and **intentional in-game disparities** that PAR deliberately keeps in sync with what EFT actually shoots in game.

All data catalogs and classification rules live in pure .NET (zero EFT/Unity dependencies) under [Core/BallisticData.cs](../Core/BallisticData.cs) and [Core/PartClassificationRules.cs](../Core/PartClassificationRules.cs), with third-party mod weapon overrides isolated in [Core/Rules/00-base.jsonc](../Core/Rules/00-base.jsonc) (`overrides/00-base.jsonc`) loaded through [Core/PartRuleRegistry.cs](../Core/PartRuleRegistry.cs).

---

## 1. Condition-Gated Database Guards (Auto-Disable If Fixed Upstream)

Every guard checks a concrete physical contradiction rather than hardcoding template IDs, so if BSG or a mod author fixes an item in SPT 5, the rule automatically stops triggering.

| Rule Tag | Trigger Condition | Known SPT 4.1.7 / Modded Offenders | Physical Repair |
|---|---|---|---|
| `case-E-cap` | Non-shotgun `0.5 * m * v^2 > CaliberSpec.MaxCaseEnergyJ` (and `m >= EnergyCapMinMassG` when set) | `.300 BLK` (`Whisper`, `CBJ`, `V-Max` copy-pasted `9.30g`); `5.7x28` (`SS198LF`, `SS190`, `L191`, `SS197SR` copy-pasted `4.00g`); `7.62x39 MAI AP` (`7.90g @ 875 m/s`); `5.56` (`Warmageddon`, `MK 255` `5.00g @ 936 m/s`); `.366 AP-M` (`18.0g @ 602 m/s`); `.50 AE` (`Hawk JSP`, `Copper` `26g @ 465 m/s`) | Caps effective bullet mass to `2 * E_max / v^2`, recovering realistic projectile mass automatically. |
| `cal-clone-under` | `BulletDiameterMm < MinPlausibleDiameterMm` and `BulletMassGram < 0.72 * DefaultBulletMassG` | `.45 ACP Match FMJ` & `.45 RIP` (cloned `9x19 PSO`: `7.46g`, `9.00mm`); `WTT-Armory` `.44 Magnum` (cloned `.357`: `10.2g`, `10.09mm`) | Restores plausible cartridge projectile mass without touching real lightweight full-diameter rounds. |
| `proj-mass-cap` | `BulletMassGram > MaxProjectileMassG` | `WTT-Armory` `25x59mm` (`250g` full-cartridge mass copied from 40mm into bullet field) | Caps to realistic `135g` projectile mass. |
| `pow-cap` | Thermodynamic `E_b / jPerG > MaxPowderMassG` | Hot/overpressured gameplay rounds (`12.7x55 PS12B`, `.50 AE FMJ Bull`, `12g AP-20`, `.300 BLK` supersonic) | Bounds propellant charge to physical cartridge case capacity without modifying bullet mass or velocity. |
| `sg-pellet-typo` / `sg-pellet-cap` | Shotgun `rawG < 8g` or `count > 1 && rawG < 0.36 * shellG` | `12g 7mm` (`0.09g x 8`), `5.25mm`, `Flechette`, `Piranha`, `20g 5.6/6.2mm`, `23x75 Shrapnel-10/25` (real `8.5mm Magnum` `0.458` & `6.5mm Express` `0.394` pass untouched) | Reconstructs full shot payload (`0.54-0.60 * shellWeight`) plus `2.5g` plastic wad. |
| `sg-rubber-baton` | Shotgun `BulletMassGram <= 0.01`, `v <= 300 m/s`, name matches `volna`/`rubber` | `23x75 Volna-R` (`0g x 8`, `80g` shell) | Assigns realistic `18g` rubber baton (`+ 2.5g` wad) instead of `52g` buckshot. |
| `sg-20g-flechette-clone` | `Caliber20g`, multi-pellet `rawG > 22g`, name matches `flechette` | `20/70 Flechette` (cloned `20/70 7.5mm` `3.50g x 8 = 28g`) | Scales payload to `0.50 * shellWeight` (~17.5g darts + wad). |
| `sg-shell-in-bullet` | Shotgun `rawG > 0.85 * shellG` | `23x75 Barrikada` (`80g` full shell weight), `12g Dual Sabot` (`45g`), `20g Star/Poleva-6u` | Caps projectile mass to `0.65 * shellWeight` (~52g real steel slug on Barrikada). |
| `toy-bb` | Non-shotgun `v < 120 m/s`, `0 < rawG < 0.5g` | `5.56 Airsoft 6mm BB` (`0.02g @ 70 m/s`, `Weight=20g`) | Keeps realistic `0.20g` plastic BB instead of falling back to `38%` of cartridge weight (`7.6g`). |

---

## 2. Intentional Game-Sync Disparities (Kept In Sync With EFT / Mods)

These items diverge from real-world ballistics or weights because of deliberate BSG or mod gameplay tuning. PAR intentionally trusts the cartridge's base `InitialSpeed` (scaled from actual barrel length via first-principles interior ballistics rather than arbitrary barrel `Velocity%` RPG buffs) and equipped `weapon.TotalWeight` so felt recoil stays faithful to the caliber, barrel length, and gun weight in your hands:

- **`12.7x55 PS12B` & `PS12A` velocity (`570 m/s` / `870 m/s`)**: BSG's own description calls `PS12B` *"18 gram subsonic"* (real STs-130 / PS-12B is `~300 m/s`), but BSG gave it `570 m/s` (`2,924 J`) in game for flat mid-range ballistics. PAR keeps the `18g @ 570 m/s` bullet impulse in sync with EFT's trajectory while bounding propellant charge to `2.30g` (physical `12.7x55` case limit).
- **`6.8x51 FMJ` velocity (`9.07g @ 899 m/s`)**: BSG gave civilian all-brass `FMJ` a slightly heavier bullet and near-identical velocity to 80,000 psi military `Hybrid` (`8.70g @ 914 m/s`), so `FMJ` kicks slightly harder in game than in real life (where civilian brass 135gr sits near `~795 m/s`).
- **`WTT-ContentBackport` `.50 AE FMJ Bull` (`19.4g @ 635 m/s`) & `7.62x25 TT M855A1/M995` (`3.4-4.0g @ 900-940 m/s`)**: Intentional lore/event overpressure and sabot loads. PAR preserves their real bullet masses and high in-game muzzle speeds while capping propellant mass to physical case capacity (`2.40g` / `0.65g`).
- **Mild single-round mass offsets (`9x19 FMJ M882` `5.40g` vs real `8.04g`; `5.45 7N40` `3.65g` vs real `4.20g`; `9x21 7U4` `6.70g` vs real `~10g`; `4.6x30 AP SX` `1.60g` vs real `2.0g`)**: Plausible lightweight bullet masses that do not violate physical bounds, so PAR leaves them untouched.
- **BSG / Mod Weapon Base `Velocity` (`SpeedFactor`) Quirks**: EFT assigns unusual base weapon/barrel velocity modifiers (`RSh-12` & `CR 50DS` `+20%`; `PP-19-01` / `Saiga-9` / `PPSh-41` `-17.9%`; Western SMGs `+13-14%` vs `MPX 8"` `-12.3%`; red `SI ARE` buffer tube `+2%`), and `ItemPropertyBackport` mutates 125 barrel velocities (`Mosin 514mm` `-19%` vs `M700 20"` `+10%`). Instead of trusting `weapon.SpeedFactor`, PAR derives physical muzzle velocity via `BallisticCatalog.ComputePhysicalMuzzleVelocity` from the cartridge's baseline velocity and measured barrel length relative to each caliber's SAAMI/CIP `TestBarrelIn`, keeping equal-barrel rifles consistent while barrel-length uncorking pressure stays physically accurate regardless of `Velocity%` edits.
- **BSG / Mod Weapon Weights**: EFT base weights occasionally diverge from real life (`ASh-12` receiver `5.10 kg` -> `~8.5 kg` loaded vs real `~6.8 kg`; `SPEAR 6.8` bare parts `2.45 kg` vs real `3.80 kg`; `WTT-Armory` `Wages of Sin` `2.93 kg` empty 20" AR vs real `~4.3 kg`). PAR reads live `weapon.TotalWeight` directly so recoil always matches the inventory weight shown to the player.
- **Upstream Shotgun Spread Bug (`shotgunDispersion` vs `ShotgunDispersion`)**: EFT deserializes lowercase `shotgunDispersion` (`20`) after uppercase `ShotgunDispersion` (`1`) when both keys exist, and SPT Core `PostDbLoadService.FixShotgunDispersions` only patches the 4 hardcoded IDs in `core.json`. Integral-barrel modded shotguns like `WTT-ContentBackport`'s `Saiga-12K FA RL` (`6981d72ed009ad83920da43a`) keep `20x` spread (~22 deg cone) unless fixed on the server side. PAR does not modify bullet spread.
- **Runtime Ergonomics Mods (`SkillsExtended`, `SkillEffectsExtended`)**: Both mods mutate `WeaponTemplate.Ergonomics` / mod ergonomics at runtime. Because PAR reads `weapon.ErgonomicsTotal` (with a small default `+/-12%` influence), those skill bonuses subtly affect handling even when PAR's own skill toggles are OFF.

---

## 3. Porting & Auditing on SPT 5 (`C:\Projects\SPT5`)

When porting Physically Accurate Recoil to SPT 5:

1. Copy [Core/](../Core/) verbatim (zero Unity/EFT dependencies; all ballistic tables, guards, and part-classification rules transfer untouched).
2. Run the built-in offline database audit tool against SPT 5's `items.json` (auto-discovers `locales/global/en.json` if omitted):
   ```powershell
   dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj -- --audit-db "C:\Projects\SPT5\...\SPT_Data\database\templates\items.json"
   ```
3. Review the audit report:
   - Any SPT 4 sanitizer rule that **stops appearing** was fixed upstream by BSG (safe to leave as a no-op guard or prune).
   - Any **unknown calibers** printed at the top should be added to `BallisticCatalog.Calibers` in [Core/BallisticData.cs](../Core/BallisticData.cs).
   - Review new SPT 5 weapons/attachments against `VanillaByTemplateId` in [Client/Synthesis/WeaponArchetypeDatabase.cs](../Client/Synthesis/WeaponArchetypeDatabase.cs) and third-party entries in [Core/Rules/00-base.jsonc](../Core/Rules/00-base.jsonc) (`--audit-mods --strict`).
4. Run the full verification, invariant audit, and live Harmony signature check against SPT 5's `Assembly-CSharp.dll`:
   ```powershell
   $env:SPT_PATH = 'C:\Games\SPT5'; dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj; dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj -- --audit-invariants --strict
   ```
