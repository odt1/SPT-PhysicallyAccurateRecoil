# Physically Accurate Recoil - Implementation Guide

This document explains how Physically Accurate Recoil works under the hood, what every piece of the mod changes, and why each decision was made, written in plain language. For the full table of ammo database guards and SPT 5 porting steps, see [BALLISTICS_AND_DATA_NOTES.md](BALLISTICS_AND_DATA_NOTES.md).

---

## 1. Big-Picture Architecture

The repository is deliberately split into three small, cleanly separated projects so the physics engine never gets tangled up with Unity or Escape from Tarkov internals:

1. **[Core/](../Core/)** (`ODT-PhysicallyAccurateRecoil.Core.dll`): Pure .NET Standard 2.1 with **zero** Unity or EFT references. Holds all data models, ballistic catalogs, ammo sanity guards, part classification rules, physics synthesis, and the 240 Hz recoil simulator. Because it has no game dependencies, it runs directly in unit tests and can transfer verbatim to SPT 5.
2. **[Client/](../Client/)** (`ODT-PhysicallyAccurateRecoil.dll`): Thin BepInEx 5 client adapter. Reads the local player's equipped weapon, attachments, 3D bones, and operator state, hooks EFT's recoil and rotation methods with 10 Harmony patches, feeds the Core simulator, writes results back into EFT's viewmodel and camera, and draws the F8 Physics Inspector & Live Recoil Visualizer.
3. **[Tests/](../Tests/)**: Standalone console test runner verifying 1,195 assertions across physics conservation, FPS invariance, live weapon regressions, NaN/Inf fuzzing, visualizer telemetry, offline database auditing (`--audit-db`), and live `Assembly-CSharp.dll` Harmony target verification via Mono.Cecil.

```mermaid
flowchart LR
    A["Equipped Weapon, Mods, Ammo & 3D Bones"] --> B["EftWeaponSynthesizer + PartClassificationRules + BallisticCatalog"]
    B --> C["PhysicsSynthesizer (SI WeaponPhysicsSnapshot)"]
    D["Operator Stance, Stamina, Injuries, Skills"] --> E["240 Hz RecoilSimulator (3-Stage Pulses + Burgers Torso Yield + Uncoupled Assists)"]
    C --> E
    F["Player.Rotate (Mouse Pull-Down / Side Strokes)"] --> E
    E --> G["NewRecoilShotEffect (Hand Z/Pitch/Yaw/Roll + Camera Cheek Shock)"]
    E --> H["MovementContext.Rotation (Plastic Camera Climb / Yaw Drift)"]
    E --> I["F8 PhysicsDebugHud & Live 2D Recoil Visualizer"]
```

---

## 2. Reading Weapons, Attachments & 3D Geometry

### Operating-Action Archetypes ([WeaponArchetypeDatabase.cs](../Client/Synthesis/WeaponArchetypeDatabase.cs))
EFT's item database does not store how a firearm cycles mechanically (direct impingement vs long-stroke piston vs roller-delayed blowback vs downward-redirected bolt), nor its bolt carrier mass, carrier height above the bore, or whether it is a bullpup. `WeaponArchetypeDatabase` fills in those physical traits in three layers:
- **Vanilla curated table (`VanillaByTemplateId`)**: Covers vanilla EFT 0.16.9 / SPT 4.1.7 weapons grouped onto reusable firearm-family templates (`Ar15Di`, `Ar10Di`, `ShortPiston556/308`, `Ak545/762`, `BalancedRifle`, `Val9x39`, `LmgLongPiston`, `LmgIntermediatePiston`, `RollerSmg`, `BlowbackSmg`, `VectorSuperV`, `BoltRifle`, `ShotgunPump/Semi/Auto`, and pistol action families).
- **Isolated third-party mod table (`ThirdPartyByTemplateId`)**: Keeps optional IDs for popular weapon packs separate so they stay easy to audit or prune.
- **Universal fallback classifier**: Any unknown or future modded gun resolves automatically from its weapon class, caliber, fire modes, and name tokens without needing a hardcoded ID. For example, unknown `machinegun` weapons split automatically by caliber so 5.56/5.45 SAWs (like an M249) get lighter intermediate-caliber bolt mass (`0.48 kg`, `108 mm` travel) instead of inheriting a 7.62x54R PKM's heavy `0.72 kg` / `130 mm` carrier.
- **Automatic vanilla bypasses**: Stationary HMGs, underbarrel and standalone grenade launchers, flare pistols, rocket launchers, and toy guns bypass to vanilla automatically so we never interfere with non-firearms.

### Ammo Reading & Self-Disabling Sanity Guards ([BallisticData.cs](../Core/BallisticData.cs), [EftWeaponSynthesizer.cs](../Client/Synthesis/EftWeaponSynthesizer.cs))
- On equip, we inspect `weapon.CurrentAmmoTemplate` (with a `weapon.GetCurrentMagazine()?.FirstRealAmmo()` fallback for `CylinderMagazine` revolvers/shotguns when `Cartridges` is null).
- **Cross-caliber magazine guard**: If a multi-caliber mag holds the wrong caliber for the gun (such as a `.300 BLK` STANAG mag in a `5.56` rifle or a `6.8x51` SR-25 drum in a `7.62x51` X-17), we reject the mismatched round and fall back to the weapon's own caliber rather than synthesizing wrong-caliber physics.
- **Condition-gated ammo sanitizer (`AmmoDataSanitizer`)**: Covers 31 vanilla + 9 custom calibers in `BallisticCatalog`. Rather than hardcoding template IDs, every rule checks an explicit physical contradiction (e.g., `0.5 * m * v^2` exceeding physical cartridge case energy, wrong-caliber bullet diameter from copy-pasted templates, `0.09g` shotgun pellet typos, full-shell weight pasted into `BulletMassGram`, `0g` rubber batons, or airsoft BBs). If a future update fixes an item upstream, the rule automatically stops firing.
- We intentionally trust EFT's live `weapon.TotalWeight` and `weapon.SpeedFactor` so felt recoil always matches the actual weight in your hands and the actual velocity your bullets fly at in game.

### Pure-.NET Part Classification Rules ([PartClassificationRules.cs](../Core/PartClassificationRules.cs))
All attachment classification logic lives in `Core` with zero EFT/Unity types so it can be audited offline against any `items.json`:
- **Outermost muzzle tree priority**: Every muzzle device receives a priority tier: `4` True Silencer -> `3` Forward Blast Diffuser (`IsBlastDiffuserShroud`) -> `2` Open Muzzle Brake / Compensator -> `1` Active Flash Hider / `muzzleCombo` -> `0` Bare Thread Protector / Mounting Adapter. The highest-priority (then deepest) device governs gas physics while the entire tree's weight stays in `MuzzleWeightKg`, and the highest-priority inner covered device is recorded cleanly for HUD/log diagnostics (e.g. `BMD 762 over [DGN762B]`).
- **Blast diffuser shrouds**: Recognizes forward blast-forwarding shrouds (`Lantac BMD`, `Ferfrans CRD`, `SureFire Warden`, linear compensators, blast regulators/shields/jackets) while excluding bare mounting adapters (`BMD A3`) and barrel handguard shrouds (`UZI vented barrel shroud`). Checked before brake brand tokens so `Lantac BMD` never gets misclassified as an open `Lantac` brake.
- **Suppressor and brake edge cases**: Separates true low-backpressure flow-through cans (`SLX68`, `HUXWRX`, `OSS`, `Print-X`, `Ventum`, `Velos`) from conventional baffled cans; catches modded barrels erroneously parented as `Silencer` (like `Colt RO991 13.8"`); catches open brakes mistakenly tagged `muzzleModType=silencer`; keeps active brakes nerfed down to `-0.5%` by `ItemPropertyBackport` alive instead of mistaking them for thread caps; and separates pure flash hiders (`USGI A2`, 3-prong/4-prong, `SF3P`, `KX3`, etc.) from actual brakes because EFT's `EMuzzleType` enum has no flash-hider entry.
- **Factory ported/compensated pistol barrels**: Recognizes integral compensated barrels with no child muzzle slot (`G17 comp`, `G18C comp`) down to `-0.5%` recoil so `ItemPropertyBackport` tweaks (like `-2.9%` on `G18C comp`) still receive proper compensator physics.
- **Exact barrel length parsing**: `TryParseBarrelLengthInches` parses metric (`508mm`, `750мм`) and imperial (`14.5 inch`, `23.5-inch`, `13.8"`) barrel specs directly from template/localized names while strictly rejecting caliber strings (`< 65 mm` or preceded by `x`/`×`). Across all 174 vanilla barrels, 174/174 parse cleanly (`4.0"` to `29.7"`), keeping uncorking gas pressure accurate even when suppressors are mounted or mods alter barrel `Velocity%`.
- **Stock subtree & chassis isolation**: Walks only `mod_stock*` subtrees (ignoring `Stock`-parented accessories mounted on `mod_tactical*` rails), rejects non-buttstock accessories/pistol grips/end caps even if `HasShoulderContact` is true, requires stripped rifle chassis and bare buffer tubes to have a populated child buttstock slot (while allowing optional rubber buttpads on complete stocks), recognizes thumbhole rifle stocks parented as `PistolGrip`, classifies precision folding stocks (`T-5000M`, `AXMC`, `TRG`, `SCAR`, `SPEAR`) as rigid `Inline` instead of flimsy wire folders, and gives clip-on pistol stocks (`GLR-17`, `APB`) realistic wire/clip coupling vs full `Inline` for heavy carbine conversion chassis.
- **Foregrips & adjustable gas blocks**: Ignores carry handles parented as `Foregrip`, and only credits genuinely adjustable gas blocks (`JP GS-5/6`, `SPEAR`, `MCX`, `SCAR`, `FAL`, `SVDS`, `HK417`, `Superlative`, etc.) while ignoring fixed low-profile blocks and heavy AK gas-tube handguards.

### Rigid Unscaled 3D Geometry & WeaponCustomizer Bridge ([EftWeaponSynthesizer.cs](../Client/Synthesis/EftWeaponSynthesizer.cs), [WeaponCustomizerBridge.cs](../Client/Synthesis/WeaponCustomizerBridge.cs))
- Measuring bone positions in Unity world space breaks in EFT because `RibcageScaleCurrent` compresses the weapon hierarchy dynamically with FOV and animations. Instead, `TryGetRigidTransformRelativeTo` walks `localPosition` and `localRotation` up to `HandsContainer.Weapon` while completely ignoring `localScale`.
- **Muzzle distance (`L_muz`)**: When a `PistolGrip` bone exists, we measure exact rigid `PistolGrip -> Fireport` distance and add the physical shoulder-behind-grip offset (`28 cm` conventional stocked, `33 cm` bullpup, `10 cm` stockless, `8 cm` unstocked pistol). When a gun has an integral grip (`!hasPistolGripBone`), we project `Fireport` from `weapon_root` and shift `-18 cm` forward when a long rifle/shotgun has no effective buttstock (`fpDot > 0.55`, such as a stockless `MP-153` whose `weapon_root` stays at the absent buttpad) so stockless guns never measure longer than stocked ones.
- **Live foregrip reach**: Projects the equipped `Foregrip` bone (plus any moved ancestor rail mount!) relative to `PistolGrip` along the barrel axis so longer handguards and forward grip placements directly increase hand leverage.
- **Soft-reflection WeaponCustomizer integration**: `WeaponCustomizerBridge` probes `Tyfon.WeaponCustomizer` via reflection (zero hard DLL dependency, re-probed in `Plugin.Start()` after all plugins finish loading) and reads each bone's unscaled parent-local `Position - OriginalPosition` delta. Stock axial shifts extend or shorten rotational inertia, stock vertical shifts raise or lower the bore-to-shoulder lever arm `h`, and both are clamped (`±10 cm` axial, `±15 mm` vertical by default, tunable in F12) to prevent zero-recoil floating-part exploits.
- **Deferred prefab mount retry**: Because EFT finishes attaching the new weapon prefab to `HandsContainer` a frame or two after `SubscribeToWeapon`, `RecoilController.OnUnityUpdate` retries rigid 3D sampling for up to 15 frames and stops immediately once `3D-Rigid` resolves (or after 2 mounted frames so integral-grip pistols never spam resynths).

---

## 3. Physics Synthesis ([PhysicsSynthesizer.cs](../Core/PhysicsSynthesizer.cs))

`PhysicsSynthesizer.Synthesize` turns the archetype, ammo, and mod inputs into a single immutable `WeaponPhysicsSnapshot` in SI units (`kg`, `m`, `s`, `N*s`, `N*m*s`, `J`):

1. **Mass breakdown**: Starts from live `TotalWeaponWeightKg`, subtracts barrel, muzzle tree, stock, and live magazine ammo mass (clamped safely) to isolate core chassis mass without double-counting.
2. **Momentum (`p_tot = p_bullet + p_gas`)**:
   - Bullet momentum is simply `ejectaMass * actualVelocity`.
   - Propellant gas mass is estimated thermodynamically from muzzle kinetic energy and bounded by the cartridge's physical case capacity (`MaxPowderMassG`), with a smooth continuous gas exit velocity ramp (`1080..1480 m/s` across `320..850 m/s`, fixed `1220 m/s` for smoothbore shotguns) so there are zero step cliffs across ammo speeds.
   - Shorter barrels than the archetype's reference barrel uncork at higher pressure (`(barrelIn / refBarrelIn)^-0.28`), creating sharper gas impulse and blast.
3. **Rotational inertia tensor (`I_p`, `I_y`, `I_r`)**: Sums `m_i * r_i^2` for stock, core receiver, loaded magazine, distributed barrel rod, and tip-mounted muzzle weight at `L_muz`, shifting the pivot by WeaponCustomizer stock extension. Bullpups pull core/mag closer to the shoulder while keeping distributed chassis and barrel inertia realistic.
4. **Gas-only muzzle physics**:
   - **MuzzleBrake**: Multi-chamber rearward-angled baffles can deflect gas up to `95%` (tunable up to `130%` for rearward deflection), cutting `~25-40%` total impulse on high-gas supersonic rifles while increasing side blast (`1.45x`).
   - **Compensator**: Moderate gas cut plus upward-vented port torque (`compPortFrac * pGasRaw * L_muz`), capped at `85%` of bore torque so extreme sliders can never force a muzzle downward.
   - **Suppressor vs FlowSuppressor**: Baffled cans trap/cool more gas (larger impulse cut, higher bolt backpressure); flow-through cans vent forward cleanly (smaller impulse cut, minimal backpressure). Both add muzzle-tip mass to `I_p`/`I_y` and sharply reduce muzzle blast.
   - **BlastDiffuser**: Outer forward shroud (BMD / CRD / Warden) channels side-baffle jets forward, retaining only modest expansion damping (`~12-24%` gas cut -> `~4-8%` total impulse cut), zero comp torque, zero backpressure, and `0.65x` blast concussion (less than half of an open brake).
   - **FlashHider**: Minimal gas redirection (`<=10%` gas cut) and mild blast softening.
5. **Stock coupling & bore lever arm (`h`)**:
   - Stock quality uses realistic diminishing returns (default baseline `84%` for a basic unfolded stock scaling smoothly toward `95%` on top stocks) so upgrading stocks matters without turning meta builds into laser guns.
   - `Inline` stocks align closest to the bore axis, `DropComb` adds `+7 mm`, `WireOrFolding` adds `+5 mm` and flexes slightly (`0.86x` coupling), `FoldedOrNone` carbines drop to `5%` coupling with `+22 mm` push-pull pivot, and bare handguns pivot around the locked wrists (`+20 mm` below web-of-hand height over bore, `0%` shoulder coupling).
   - Raising a stock comb in WeaponCustomizer directly reduces `h`.
6. **Hand leverage & ergonomics**: Combines normalized support-hand reach (`±14%` half-span, with a `+5 cm` forward grip-offset adjustment for bullpups), diminishing foregrip leverage, and a subtle ergonomics handling factor (`±12%` half-span by default).
7. **Operating action 3-stage BCG profile**: Computes carrier rearward impulse (`Stage 2`), return impulse (`Stage 3`), bottom-out time, duration, return time, and carrier pitch lever for all 9 `ActionType`s. Carrier speed scales gently with cartridge impulse (so subsonic rounds cycle softer than magnums), scales with suppressor backpressure and adjustable gas-block cuts, and uses realistic `<45 ms` pistol slide return timing so 1200 RPM machine pistols complete each cycle before the next shot.

---

## 4. Real-Time 240 Hz Simulator ([RecoilSimulator.cs](../Core/RecoilSimulator.cs))

### FPS-Invariant Analytical Integration
- Each `Step(dt, isTriggerHeld)` advances in fixed `1 / 240 s` substeps using an exact closed-form integral of raised-cosine force pulses over `[t0, t1]` stored in a pre-allocated 64-slot ring buffer (zero heap allocations).
- Because the pulse area is integrated analytically rather than point-sampled, firing at 50 Hz (EFT `FixedUpdate`), 60 Hz, or 240 Hz produces mathematically identical trajectories (`0.000000°` drift).

### Strict Momentum Conservation & Biomechanics
- **Angular momentum conservation**: When an internal bolt carrier accelerates rearward to `p_bcg` at height `bcgLever`, Newton's 3rd Law applies an equal forward reaction `-p_bcg * bcgLever` during Stage 1. Summing `Stage 1 + Stage 2 + Stage 3` torque equals `p_tot * h - compTorque` with `0.000%` leak across every operating action.
- **Arm & shoulder dynamics**: Separate physically calibrated stiffness and inertia parameters handle unstocked handguns (crisp wrist pitch flip + firm two-hand lateral yaw triangle), stockless carbines (two-hand push-pull stiffness), and shouldered rifles. Stance multipliers (`Standing`, `Crouched`, `Prone`, `Mounted`, `Bipod`, `Hip-fire`, `Moving`, `ArmInjured`, `Stamina`) adjust effective mass, stiffness, pure damping ratio, and postural yield cleanly so braced positions stay crisp rather than sluggishly overdamped.
- **Velocity-space Burgers torso yield + Bingham threshold**: Converts sustained muzzle deflection into permanent camera/torso climb without single-shot downward undershoot. A postural yield threshold and rotational inertia resistance term ensure heavier, higher-inertia rifles genuinely climb less permanently than lightweight carbines, and unstocked pistols absorb most recoil elastically in the wrists instead of pitching your torso backward.
- **Cheek-weld / blast head shock**: A separate critically damped 3.2 Hz transient driven by rearward shoulder acceleration and muzzle blast gives a crisp visual head punch without ever drifting your aim point.

### Uncoupled Assists, Compensation-Aware Control & Optional Skills
- **Strictly uncoupled assists**: `InBurstAutoComp` only ramps in after the shooter's human reaction delay (`~150 ms` neutral baseline) during active bursts, so Shot 1 is mathematically identical at `0%` and `100%` assist. `AutoRecovery` only runs after trigger release. In `PurePhysicsCS` (`AutoRecovery == 0%`), settled torso climb silently folds into `_aimPitch`/`_aimYaw` so switching presets live later never yanks your camera.
- **Compensation-Aware mouse control (`FilterExternalMouseInput`)**: Whenever the player moves the mouse opposite current recoil climb/drift, `FilterExternalMouseInput` unwinds `_torsoPitch`/`_torsoYaw` and `_uncompPitch`/`_uncompYaw` first. That stops `AutoRecovery` from pulling into the floor after you already pulled down manually, and when `CameraClimbScale < 100%`, it splits the movement between lowering the hand tilt (`1 - camScale`) and rotating the camera (`camScale + remainder`) so total muzzle movement stays an exact `1:1` match to your mouse. At `CameraClimbScale == 100%`, camera deltas pass through 100% unmodified.
- **Optional RPG skills**: `EnableRecoilControl` (tightens horizontal yaw scatter, shortens reaction delay, increases torso bracing) and `EnableWeaponSkill` (increases grip stiffness, adds bonus ergonomics, speeds sight recovery) both default to **OFF** so every weapon behaves consistently from Level 1 to Level 51 unless you opt in.

---

## 5. EFT Runtime Hooks & Safety ([RecoilPatches.cs](../Client/Patches/RecoilPatches.cs), [RecoilController.cs](../Client/Runtime/RecoilController.cs))

### The 10 Harmony Patches

| Patch | Target Method | What It Does |
| --- | --- | --- |
| `ShotEffectorSubscribePatch` | `ShotEffector.SubscribeToWeapon` (Postfix) | Binds local player, derives live Unity axis signs, checks special-weapon bypasses, and runs initial weapon synthesis + deferred 3D mount retry. |
| `ShotEffectorParamsChangedPatch` | `ShotEffector.OnWeaponParametersChanged` (Postfix) | Re-synthesizes live when you fold/unfold a stock, swap a suppressor, reload a different mag, or edit parts mid-session. |
| `FirearmShotPrefixPatch` | `Player.FirearmController.Shot` (Prefix) | Hands off the exact fired `AmmoTemplate` and double-barrel `multiShot` flag to `AddRecoilForce` (zero-alloc fast path for the active weapon). |
| `FirearmLauncherShotPatch` | `Player.FirearmController.LauncherShot` (Prefix) | Marks underbarrel/grenade launcher shots to bypass cleanly to vanilla. |
| `NewRecoilAddForcePatch` | `NewRecoilShotEffect.AddRecoilForce` (Prefix) | Intercepts local-player shot impulse, depletes fired cartridge mass without LINQ tree walks, handles duplets and hyperburst scales, and queues the 3-stage physics shot. |
| `NewRecoilFixedUpdatePatch` | `NewRecoilShotEffect.FixedUpdate` (Prefix) | Suppresses secondary `WeaponRecoil` curves, polls stance/stamina/injury/skills, steps the 240 Hz simulator, writes FOV-normalized recoil vectors, applies plastic camera climb with clamp feedback, and feeds burst/visualizer buffers. |
| `PwaSuppressCameraFollowPatch` | `ProceduralWeaponAnimation.AddHandRecoilRotateToCamera` (Prefix) | Stops vanilla ADS camera from double-rotating on top of our `HandRotationRecoil.Current`. |
| `PwaClearPreviousWeaponPatch` | `ProceduralWeaponAnimation.ClearPreviousWeapon` (Postfix) | Restores vanilla `WeaponRecoil`, clears transient state, and resets HUD/visualizer when holstering to melee, meds, grenades, or leaving the Hideout range. |
| `PlayerRotatePatch` | `Player.Rotate` (Prefix + Postfix) | Measures exact post-sensitivity, post-zoom, post-clamp player mouse movement for `CompensationAware` filtering and live HUD mouse-stroke telemetry. |
| `GameWorldDisposeResetPatch` | `GameWorld.Dispose` (Prefix) | Cleanly resets all session references and restores vanilla state when exiting a raid or Hideout. |

### Key Integration & Safety Choices
- **Works natively with ODT-EngineFixes**: We intentionally keep EFT's `NewRecoilShotEffect` instance in place and write directly into `HandPositionRecoil.Current`, `HandRotationRecoil.Current`, and `CameraRotationRecoil.Current`. That lets ODT-EngineFixes `ViewmodelInterpolation` smoothly interpolate recoil to 144+ FPS and avoids vanilla's unchecked downcast NREs.
- **Preserves sway, tremor, and concussion**: We never clear `HandRotationRecoil.Offset`, which is owned by `BreathEffector` and `HandShakeEffector`.
- **FOV-invariant rearward kickback**: Divides `HandPositionRecoil` Z by live `player.RibcageScaleCurrent` so visual rearward kickback looks identical across FOV 50..75 and `FOVFix`.
- **Camera rotation clamp feedback**: After writing plastic climb to `MovementContext.Rotation`, we measure what EFT actually applied (important when prone, mounted, or hitting vertical pitch caps) and feed any clipped excess back via `Simulator.ClipAppliedCameraDelta` so phantom climb can never build up or cause downward dives.
- **Auto-derived axis mapping**: Reads EFT's own `ShotRecoilProcessValues` on equip so Unity axis indices and signs always match the live game prefab.
- **Zero-allocation hot paths & circuit breaker**: Non-local players/AI exit on a single `ReferenceEquals` check; per-shot ammo weight subtracts incrementally instead of calling EFT's LINQ `TotalWeight`; arm fractures scan `ActiveHealthController.Effects` directly without LINQ closures; and 5 consecutive caught exceptions cleanly restore vanilla `WeaponRecoil` and latch off until the next weapon equip or raid.

---

## 6. Configuration, F8 Inspector & Live Recoil Visualizer ([RecoilSettings.cs](../Client/Config/RecoilSettings.cs), [PhysicsDebugHud.cs](../Client/UI/PhysicsDebugHud.cs))

- **Two-way preset & slider sync**: Changing `Control Preset` updates the assist sliders in one batched save; dragging any assist slider automatically switches `Control Preset` to match (or `Custom`). On startup, `ReconcileStartupPreset` keeps hand-edited `.cfg` files consistent so F12 and the HUD never disagree.
- **Zero overhead when closed**: `Plugin` attaches a dedicated `PhysicsDebugHudBehaviour` whose `.enabled` tracks `ShowDebugHud`, so Unity skips native-to-managed `OnGUI()` dispatch completely whenever the F8 HUD is off.
- **Zero-GC HUD caching**: Static weapon/attachment/F12 strings rebuild only when `SnapshotVersion` increments; burst strings rebuild on `BurstVersion` or at `~15 Hz` while firing; dynamic posture/visualizer labels throttle to `~15 Hz`; and the 2D trace/shot buffers are fixed-size pre-allocated arrays (`240` trace samples + `100` shot markers).
- **Scale-safe 2D XY Scope & Vector Decomposition**:
  - Records both **Raw Recoil** (pure physics torso yield + elastic hand flip) and **Actual Compensated Aim** (real burst-relative camera angle from `MovementContext.Rotation` + live hand split) at 50 Hz.
  - Because `Net Muzzle = Raw Recoil - Mouse Compensation - Game Assists`, the scope draws an exact closed vector breakdown from the Raw endpoint: **Green Mouse Arrow** (your cumulative pull-down + horizontal counter-strokes) -> **Purple Assist Arrow** (`InBurstAutoComp` + `AutoRecovery`) -> **Cyan Actual Muzzle Dot**, plus a **Yellow Split Link** to the white **Camera Ring** whenever elastic bounce or `< 100%` camera transfer separates them.
  - Diagonal lines and arrows use direct `Matrix4x4.TRS` composition instead of `GUIUtility.RotateAroundPivot` so vector geometry stays pixel-exact at every `uiScale` (1080p, 1440p, 4K).
  - Mouse stroke tracking continues sampling when the Visualizer is visible even if `CompensationAware` is turned OFF, letting you compare `CompAware ON` vs `OFF` side by side on the live meters.

---

## 7. Verification Suite & Offline DB Auditor ([Tests/Program.cs](../Tests/Program.cs))

Running `dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj` executes **1,195 assertions** covering:
- Default config invariants (`PurePhysicsCS`, skills OFF, `CompensationAware` ON).
- Exact numerical parity against the original physics reference model (`M4A1`, `AK-74M`, `Saiga-12K`).
- Exact 50 Hz / 60 Hz / 240 Hz FPS invariance, `CameraClimbScale` trajectory invariance, Shot-1 assist uncoupling, and zero single-shot elastic undershoot.
- Exact `1:1` mouse sensitivity and zero permanent gun-vs-camera split across multi-burst `TarkovAssist` strings, plus raw passthrough verification in `PurePhysicsCS`.
- Exact `0.000%` Stage 1+2+3 angular momentum conservation across 6 operating actions, mass/inertia climb reduction, anti-lasergun meta calibration, pistol vs rifle kinematics, muzzle brake / flash hider / blast diffuser / baffle can / flow can ordering, bullpup inertia, smooth gas ramps, and visualizer compensation/assist/unwind telemetry.
- Full `BallisticCatalog`, `AmmoDataSanitizer`, and `PartClassificationRules` matrix (including blast diffusers, IPB `-2.9%` ported pistol barrels, and `TryParseBarrelLengthInches`).
- NaN / Infinity / alt-tab `dt` spike fuzzing across 100 shots and live `Mono.Cecil` verification of all 10 Harmony patch target signatures and injected parameter names against `C:\Games\SPT\EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll`.

Passing `--audit-db <path-to-items.json>` scans an entire EFT/SPT item database offline and reports every sanitizer hit, unknown caliber, muzzle category, blast diffuser, ported barrel, parsed barrel length (`174/174` on SPT 4.1.7), adjustable gas block, and shotgun dispersion mismatch.
