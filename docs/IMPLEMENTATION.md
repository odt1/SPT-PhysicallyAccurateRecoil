# Physically Accurate Recoil - Implementation Guide

This document explains how Physically Accurate Recoil works under the hood, what every subsystem changes, and why each architectural decision was made, written in plain language. For the full table of ammo database guards and SPT 5 porting steps, see [BALLISTICS_AND_DATA_NOTES.md](BALLISTICS_AND_DATA_NOTES.md). For deferred roadmap items, see [TODO.md](TODO.md).

---

## 1. Big-Picture Architecture

The repository is split into three cleanly separated projects so the physics engine never depends on Unity or EFT internals:

1. **[Core/](../Core/)** (`ODT-PhysicallyAccurateRecoil.Core.dll`): Pure `.NET Standard 2.1` library with **zero** Unity or EFT references. Houses all SI data models ([Models.cs](../Core/Models.cs)), ballistic catalogs and ammo guards ([BallisticData.cs](../Core/BallisticData.cs)), pure-.NET part classifiers ([PartClassificationRules.cs](../Core/PartClassificationRules.cs)), JSONC override registry ([PartRuleRegistry.cs](../Core/PartRuleRegistry.cs), [SimpleJson.cs](../Core/SimpleJson.cs), [Core/Rules/00-base.jsonc](../Core/Rules/00-base.jsonc)), physics synthesis ([PhysicsSynthesizer.cs](../Core/PhysicsSynthesizer.cs)), the 240 Hz simulator ([RecoilSimulator.cs](../Core/RecoilSimulator.cs)), two-arm PMC biomechanics ([SupportArmBiomechanics.cs](../Core/SupportArmBiomechanics.cs)), 3D handling / stamina / walk-drag solver ([WeaponHandlingModel.cs](../Core/WeaponHandlingModel.cs)), and offline UI burst preview calibration ([WeaponUiPreview.cs](../Core/WeaponUiPreview.cs)).
2. **[Client/](../Client/)** (`ODT-PhysicallyAccurateRecoil.dll`): Thin BepInEx 5 adapter split cleanly by responsibility:
   - **Bootstrap & Config**: [Plugin.cs](../Client/Plugin.cs), [RecoilSettings.cs](../Client/Config/RecoilSettings.cs), [ConfigurationManagerAttributes.cs](../Client/Config/ConfigurationManagerAttributes.cs).
   - **Harmony Hooks**: [RecoilPatches.cs](../Client/Patches/RecoilPatches.cs) (30 verified patches covering shooting, handling, arm stamina, walk motion, weapon inspection, stock folding, and 3D previews).
   - **Synthesis & Geometry**: [EftWeaponSynthesizer.cs](../Client/Synthesis/EftWeaponSynthesizer.cs), [RigOverlay3DCapture.cs](../Client/Synthesis/RigOverlay3DCapture.cs), [GripPoseAnalyzer.cs](../Client/Synthesis/GripPoseAnalyzer.cs), [WeaponArchetypeDatabase.cs](../Client/Synthesis/WeaponArchetypeDatabase.cs), [WeaponCustomizerBridge.cs](../Client/Synthesis/WeaponCustomizerBridge.cs).
   - **Runtime**: [RecoilController.cs](../Client/Runtime/RecoilController.cs) (partial: core loop, canted/lean roll coupling, handling/stamina/walk-drag hooks), [LiveHandTracker.cs](../Client/Runtime/LiveHandTracker.cs) (partial: rigid `HandsHierarchy` live IK palm sampling), [RecoilVisualizerBuffer.cs](../Client/Runtime/RecoilVisualizerBuffer.cs) (partial: burst summary and 2D visualizer ring buffers).
   - **UI & Overlays**: [WeaponInspectorUi.cs](../Client/UI/WeaponInspectorUi.cs), [ModdingSprayPreviewOverlay.cs](../Client/UI/ModdingSprayPreviewOverlay.cs), [Weapon3DPhysicsOverlay.cs](../Client/UI/Weapon3DPhysicsOverlay.cs), [PhysicsDebugHud.cs](../Client/UI/PhysicsDebugHud.cs).
3. **[Tests/](../Tests/)** ([Tests/Program.cs](../Tests/Program.cs)): Standalone verification runner executing full physics conservation, FPS invariance, 3D CoM/handling/stamina/walk-drag, two-arm biomechanics, canted/prone lean roll, live CoM depletion, side-load roll, X-Ray optimal guides, gunrun weapon calibrations (M249, Desert Eagle .50 AE, P90, M700 tower, Mosin Carbine & 220mm Obrez), JSONC overrides, NaN/Inf fuzzing, live `Mono.Cecil` verification of all 30 Harmony patches and private UI fields against `Assembly-CSharp.dll`, plus offline `--audit-invariants`, `--audit-physics`, `--analyze-log`, `--audit-db`, and `--audit-mods` CLI auditors.

```mermaid
flowchart LR
    A["Equipped Weapon, Mods, Ammo, 3D Meshes & Live IK"] --> B["EftWeaponSynthesizer + GripPoseAnalyzer + PartRuleRegistry"]
    B --> C["PhysicsSynthesizer (SI Snapshot + 3D Mass/Inertia + TwoArmRig)"]
    D["Stance, Stamina, Injuries, Skills, Canted Sight & Q/E Lean"] --> E["240 Hz RecoilSimulator (3-Stage Pulses + Burgers Yield + Uncoupled Assists)"]
    C --> E
    C --> W["WeaponHandlingModel (3D Sway, ADS Speed, Torque Stamina, Walk Drag)"]
    F["Player.Rotate (Mouse Pull-Down / Side Strokes)"] --> E
    E --> G["NewRecoilShotEffect + MovementContext.Rotation"]
    W --> H["ProceduralWeaponAnimation + Physical.Aim + MovementContext.DirectApplyMotion"]
    C --> I["WeaponInspectorUi + 2D Spray Preview + 3D Physics X-Ray + Alt+F8 HUD"]
```

---

## 2. Reading Weapons, Attachments, JSONC Rules & 3D Geometry

### Operating-Action Archetypes & JSONC Override Registry ([WeaponArchetypeDatabase.cs](../Client/Synthesis/WeaponArchetypeDatabase.cs), [PartRuleRegistry.cs](../Core/PartRuleRegistry.cs))
EFT's item database does not store operating mechanism (DI, short-stroke piston, long-stroke piston, roller-delayed, downward Vector, balanced action, blowback, bolt action), carrier mass, carrier height above bore, or bullpup geometry. Resolution follows four ordered layers:
1. **External JSONC overrides (`overrides/*.jsonc`, `overrides/*.json`)**: Loaded alphabetically from the plugin's `overrides/` folder on top of `00-base.jsonc` via a zero-dependency comment-stripping parser ([SimpleJson.cs](../Core/SimpleJson.cs)). Third-party modders can add new weapons, custom calibers, muzzle categories, adjustable gas blocks, foregrip overrides, and stock overrides by dropping a single `.jsonc` file with no merge conflicts.
2. **Vanilla curated table (`VanillaByTemplateId`)**: Covers vanilla EFT 0.16.9 / SPT 4.1.7 weapons mapped to reusable firearm-family archetypes.
3. **Third-party mod overrides**: Shipped cleanly inside `overrides/00-base.jsonc` (31 curated entries covering popular weapon packs) instead of bloating C# switch tables.
4. **Universal fallback classifier**: Any unrecognized weapon resolves automatically from class, caliber, fire modes, and name tokens (for example splitting intermediate-caliber 5.56/5.45 SAWs from heavy 7.62x54R MMGs). Stationary HMGs, grenade launchers, flare pistols, rocket launchers, and toy guns automatically bypass to vanilla.

### Ammo Reading & Self-Disabling Sanity Guards ([BallisticData.cs](../Core/BallisticData.cs))
- Reads `weapon.CurrentAmmoTemplate` (with `GetCurrentMagazine()?.FirstRealAmmo()` fallback for `CylinderMagazine` revolvers/shotguns), rejecting mismatched cross-caliber magazines cleanly.
- `AmmoDataSanitizer` covers 31 vanilla + 9 custom calibers (plus any `overrides/*.jsonc` calibers) using condition-gated physical contradiction checks (cartridge case energy ceiling, bullet diameter mismatch, `0.09 g` shotgun pellet typos, full-shell mass pasted as `BulletMassGram`, `0 g` rubber batons, airsoft BBs). If an upstream item is fixed later, the guard stops firing automatically.
- Live `weapon.TotalWeight` is trusted directly so felt recoil stays synchronized with inventory weight, while physical muzzle velocity is derived from cartridge baseline speed and measured barrel length relative to each caliber's SAAMI/CIP `TestBarrelIn` via `BallisticCatalog.ComputePhysicalMuzzleVelocity` (immune to arbitrary barrel `Velocity%` / `weapon.SpeedFactor` RPG buffs and nerfs).

### Pure-.NET Part Classification & Continuous 3D Foregrip Pose ([PartClassificationRules.cs](../Core/PartClassificationRules.cs), [GripPoseAnalyzer.cs](../Client/Synthesis/GripPoseAnalyzer.cs))
- **Outermost muzzle tree priority**: `4` True Silencer -> `3` Forward Blast Diffuser (`Lantac BMD`, `Ferfrans CRD`, `SureFire Warden`, linear comps) -> `2` Open Muzzle Brake / Compensator -> `1` Flash Hider / `muzzleCombo` -> `0` Thread Cap / Adapter. The highest-priority (then deepest) device drives gas physics while every device in the tree keeps its mass in `MuzzleWeightKg`.
- **Suppressors, brakes & ported pistol barrels**: Separates flow-through cans (`SLX68`, `HUXWRX`, `OSS`, `Print-X`, `Ventum`, `Velos`) from baffled cans; catches barrels parented as `Silencer`; preserves active brakes nerfed down to `-0.5%` by balance mods; recognizes integral compensated pistol barrels (`G17 comp`, `G18C comp`); and parses exact barrel lengths (`174/174` vanilla barrels and `25/25` tested modded barrels) while rejecting caliber tokens.
- **Stocks, chassis, rubber buttpads & enhanced buffers**: Walks only `mod_stock*` subtrees, validates stripped chassis / bare buffer tubes require a child buttstock, recognizes thumbhole stocks parented as `PistolGrip`, separates precision folding stocks (`Inline`) from flimsy wire folders, gives clip-on pistol stocks (`GLR-17`, `APB`) realistic coupling, credits rubber recoil buttpads (`6G15U`, `MOE RBP`, `DD TCS`, etc.) for cheek-shock and slip damping, and credits enhanced buffer tubes and genuinely adjustable gas blocks (`JP GS-5/6`, `SPEAR`, `SCAR`, `FAL`, `SVDS`, `HK417`, etc.) for Stage-2 carrier smoothing.
- **Continuous 3D foregrip pose analysis (`GripPoseAnalyzer`)**: Inspects the foregrip prefab's actual `LeftHand` bone pose/bounds to produce continuous `AngledBias` (`-1` Vertical to `+1` Angled), `Cant45Score` (e.g. `Zenit RK-1/B-25U`), and `EnclosedScore` (e.g. `Hera CQR`) metrics with zero artificial classification cliffs, falling back smoothly to name/template heuristics offline.

### Rigid Unscaled 3D Geometry, Mass Points & WeaponCustomizer Bridge ([EftWeaponSynthesizer.cs](../Client/Synthesis/EftWeaponSynthesizer.cs), [RigOverlay3DCapture.cs](../Client/Synthesis/RigOverlay3DCapture.cs), [WeaponCustomizerBridge.cs](../Client/Synthesis/WeaponCustomizerBridge.cs))
- All 3D coordinates are sampled in unscaled weapon-local space (`TryGetRigidTransformRelativeTo` walks `localPosition` and `localRotation` ignoring `localScale`) so EFT's dynamic `RibcageScaleCurrent` FOV compression never distorts lengths or mass coordinates.
- **Shared firing-hand anchor (`TryResolveFiringHandAnchor`)**: Single 5-priority resolver (`HandsHierarchy` right-palm IK -> `mod_pistol_grip` bone -> receiver grip heuristic -> `weapon_root` -> fireport fallback) shared by both physics synthesis and 3D X-Ray overlay capture.
- **True 3D per-part mass distribution (`MassDistribution3D`)**: Projects every mounted `Mod` prefab's combined `Renderer` bounds center into bore-aligned coordinates `(X = right, Y = up, Z = forward from buttpad)`, computing exact `SumMx/My/Mz`, `SumMxx/Myy/Mzz`, magazine `(MagX, MagY, MagZ)`, and above-bore / below-bore / off-axis mass totals.
- **Soft-reflection WeaponCustomizer bridge**: Reads unscaled parent-local `Position - OriginalPosition` deltas from `Tyfon.WeaponCustomizer` (zero hard DLL dependency) so sliding foregrips, extending stocks, or raising cheek combs updates live reach, LOP, inertia, bore offset, 2D spray preview, and 3D X-Ray brackets immediately within F12 safety clamps.

---

## 3. Physics Synthesis & Two-Arm Biomechanics ([PhysicsSynthesizer.cs](../Core/PhysicsSynthesizer.cs), [SupportArmBiomechanics.cs](../Core/SupportArmBiomechanics.cs))

`PhysicsSynthesizer.Synthesize` transforms weapon, ammo, mod, and 3D mass inputs into an immutable SI `WeaponPhysicsSnapshot`:

1. **Momentum & Gas Uncorking**: Computes `p_bullet = m_ej * v`, thermodynamically bounded propellant gas momentum with a smooth velocity exit-speed ramp (`1080..1480 m/s`), and caliber-referenced barrel-length uncorking ratio (`barrelIn / testBarrelIn`) separating bounded axial gas impulse from short-barrel muzzle blast concussion.
2. **True 3D CoM, Inertia Tensor & Balance**:
   - Sums exact parallel-axis `I_pitch`, `I_yaw`, and `I_roll` from `MassDistribution3D` (falling back smoothly to slot geometry offline) plus WeaponCustomizer stock shifts and distributed barrel rod inertia (`m * L^2 / 12`).
   - Computes `StandingCantileverNm = weaponMassKg * 9.81 * comZMeters`, `StandingOverload`, and `RailClutterLoad` (penalizing stacked tactical lights/lasers instead of buffing recoil).
   - **Bore-centered above/below/lateral balance**: Uses the hand-cradle roll axis `rollAxisDropM = Math.Min(boreOffsetM, 0.020)` so bare drop-comb rifles do not incur phantom top-heaviness. Above-support CoM drives smooth, cliff-free `TopHeavyLoad` (blending `rollBulkExcess` continuously from `0` across `8..30 mm`); below-support CoM drives `KeelStabilityBonus`; and lateral `ComXMeters` drives real asymmetric yaw lever `AsymYawLeverM = -ComX * 0.60`.
3. **Muzzle, Stock, Part-Parity & Operating Cycle**: Applies outermost gas-only muzzle physics, diminishing-return stock coupling (`Inline` / `DropComb` / `WireOrFolding` / `FoldedOrNone` / pistol wrist pivot), tunable `PartParityScale` (`0%` Pure Sim to `150%`) for foregrip/handguard/pistol-grip/upper-receiver stat bleed-in, and 3-stage BCG pulse profiles (with single-stage zero-BCG handling for manual bolt-action rifles).
4. **Two-Arm PMC Biomechanics (`SupportArmBiomechanics`)**:
   - Models upper-arm (`0.2965 m`, `LUpperarm -> LForearm1`) and forearm-to-grip (`0.3210 m`, `LForearm1 -> GripCenter`, max grip span `0.6175 m`, practical buttpad-to-grip Z `~73.4 cm`) triangles from real EFT `skeleton.bundle` measurements for both the **left support arm** (sweet-spot elbow `115..138 deg`, physical lockout cap at `180 deg`) and **right firing arm** (stock LOP fit, cramped vs long LOP trade-offs, pistol-grip wrist ergonomics).
   - Dynamically re-evaluates for right-shoulder ADS, hip-fire, and left-shoulder swaps (including 45-deg canted grip off-shoulder synergy and live `HandsHierarchy` palm overrides).
   - Exposes closed-form inverse solvers (`TryComputeSupportReachZones` and `TryComputeOptimalLopBand`) used directly by the 3D X-Ray overlay to draw accurate green optimal brackets and the red `180 deg` max-reach cap along any gun.

---

## 4. Real-Time 240 Hz Simulator & Handling / Stamina / Walk Model ([RecoilSimulator.cs](../Core/RecoilSimulator.cs), [WeaponHandlingModel.cs](../Core/WeaponHandlingModel.cs))

### 240 Hz Analytical Pulse Integration & Conservation
- `Step(dt, isTriggerHeld)` integrates raised-cosine force pulses analytically over fixed `1 / 240 s` substeps in a pre-allocated 64-slot ring buffer (zero heap allocations, `0.000000 deg` drift across 50/60/240 Hz).
- Strictly conserves `Stage 1 + Stage 2 + Stage 3` angular momentum (`0.000%` leak), adds rifling spin torque on rifled barrels, and adds asymmetric side-load roll impulse (`pTot * ComXMeters * 0.22`) whenever heavy off-axis side gear sits off centerline.
- **45-deg Canted Sight & Q/E Lean Coupling**: `FireShot` rotates Stage 1/2/3 bore-plane pitch/yaw torques by `PhysicsOperatorState.ReceiverCantRad` so canted-sight recoil kicks cleanly up-and-sideways along the canted receiver axis (with zero feedback loop from elastic roll chatter), while `RecoilController.TryHandleFixedUpdate` rotates world-horizon `MovementContext.Rotation` camera climb by `LeanRollRad` (and inverse-rotates clamp feedback).
- **Live Ammo & 3D CoM Depletion**: `UpdateAmmoAndWeight` updates live `AmmoMassKg` and calls `RecomputeSnapshot()`, recomputing full 3D `(CoM_x, CoM_y, CoM_z)`, `StandingCantileverNm`, and inertia tensor on the fly. Whenever depleted ammo mass crosses `>= 0.10 kg`, `RecoilController` refreshes live handling/sway/stamina targets smoothly.
- **Uncoupled Assists & Compensation-Aware Mouse Control**: `InBurstAutoComp` waits for human reaction delay (`~150 ms`) so Shot 1 is mathematically invariant; `FilterExternalMouseInput` unwinds assist/torso buffers before camera rotation for exact `1:1` mouse feel and zero post-burst floor dives, while `PurePhysicsCS` passes mouse input through 100% raw.

### 3D Handling, Torque Arm Stamina & Directional Walk-and-Shoot ([WeaponHandlingModel.cs](../Core/WeaponHandlingModel.cs))
- **`EvaluateHandling`**: Converts live `(I_pitch, I_yaw, I_roll)`, `StandingCantileverNm`, `TopHeavyLoad`, `KeelStabilityBonus`, `RailClutterLoad`, and live two-arm biomechanics into ADS speed, pitch/yaw/roll sway multipliers, aim-in settle sway, and subtle heavy-gun spring overshoot, scaled cleanly across stances (Standing / Crouch / Prone / Mounted / Bipod) with clean identity bypass when `HandlingInertiaScale == 0` or `MassSwingSwayScale == 0`.
- **`ComputeAdsHoldingDrainPerSec` & `ComputePhysicalAimMass`**: Maps standing gravity torque + top-heavy wrist load onto a Rohmert super-linear endurance curve calibrated to `~20 s` standing ADS at Strength 0 (`~30-35 s` at mid Strength) for an unmodded loaded PKM (`~61 Nm`) and `~55 s` for a standard M4A1 (`~16.5 Nm`), then converts that rate back into the equivalent `mass` argument for EFT's native `Physical.Aim(float mass)` so Strength skill, stims, arm injuries, crouch/prone, and mounting continue working 100% natively.
- **Dynamic Firing Stamina Drain**: Deducts tunable per-shot arm stamina proportional to shot impulse and cantilever load down to a configurable soft floor (`10%` default) so prolonged standing sprays fatigue your arms without completely zeroing stamina on a single burst.
- **Directional Walk-and-Shoot Drag (`ComputeWalkRecoilDragFactor`)**: Projects the player's horizontal velocity onto weapon forward aim; moving forward while firing heavy rounds applies rearward momentum drag to `MovementContext.DirectApplyMotion`, while walking backward shifts balance rearward and increases climb/bounce.

---

## 5. EFT Runtime Hooks, Live IK & Safety ([RecoilPatches.cs](../Client/Patches/RecoilPatches.cs), [RecoilController.cs](../Client/Runtime/RecoilController.cs), [LiveHandTracker.cs](../Client/Runtime/LiveHandTracker.cs))

### All 30 Verified Harmony Patches

| Group | Patch | Target Method | Purpose |
| --- | --- | --- | --- |
| **Recoil Core (10)** | `ShotEffectorSubscribePatch` | `ShotEffector.SubscribeToWeapon` (Postfix) | Binds local player, derives Unity axis signs, checks special-weapon bypasses, runs synthesis + deferred 3D mount retry. |
| | `ShotEffectorParamsChangedPatch` | `ShotEffector.OnWeaponParametersChanged` (Postfix) | Re-synthesizes live when structural hash changes (stock fold/unfold, muzzle/mag swap, mid-session mod edit). |
| | `FirearmShotPrefixPatch` | `Player.FirearmController.Shot` (Prefix) | Passes fired `AmmoTemplate` and `multiShot` flag to `AddRecoilForce` (zero-alloc). |
| | `FirearmLauncherShotPatch` | `Player.FirearmController.LauncherShot` (Prefix) | Marks UBGL / launcher shots to bypass to vanilla. |
| | `NewRecoilAddForcePatch` | `NewRecoilShotEffect.AddRecoilForce` (Prefix) | Intercepts local shot impulse, depletes cartridge weight, triggers dynamic firing stamina drain and walk drag, queues 3-stage shot. |
| | `NewRecoilFixedUpdatePatch` | `NewRecoilShotEffect.FixedUpdate` (Prefix) | Polls stance/cant/lean/live-IK/skills, steps 240 Hz sim, writes FOV-normalized recoil, applies lean-rotated camera climb with clamp feedback, refreshes live CoM depletion handling. |
| | `PwaSuppressCameraFollowPatch` | `ProceduralWeaponAnimation.AddHandRecoilRotateToCamera` (Prefix) | Prevents vanilla ADS camera from double-rotating on top of `HandRotationRecoil.Current`. |
| | `PwaClearPreviousWeaponPatch` | `ProceduralWeaponAnimation.ClearPreviousWeapon` (Postfix) | Restores vanilla recoil/handling state and clears transient HUD/IK buffers on holster. |
| | `PlayerRotatePatch` | `Player.Rotate` (Prefix + Postfix) | Measures post-sensitivity, post-zoom mouse deltas for `CompensationAware` filtering and visualizer meters. |
| | `GameWorldDisposeResetPatch` | `GameWorld.Dispose` (Prefix) | Cleanly resets all session references, preview overlays, and vanilla state on raid/Hideout exit. |
| **Handling, Stamina & Walk (7)** | `BreathEffectorOnShotPatch` | `BreathEffector.OnShot` (Prefix) | Suppresses vanilla random breath-kick spikes when PAR drives firing kinematics. |
| | `FirearmUpdateHipInaccuracyPatch` | `Player.FirearmController.UpdateHipInaccuracy` (Postfix) | Neutralizes vanilla laser-pointer hip-fire recoil buff when `DisableVanillaLaserHipfireMagic` is enabled. |
| | `PwaUpdateWeaponVariablesPatch` | `ProceduralWeaponAnimation.UpdateWeaponVariables` (Prefix + Postfix + Finalizer) | Guards re-entrant baseline capture and applies PAR 3D handling ADS speed and heavy-gun spring damping/frequency to local PWA. |
| | `PwaUpdateSwayFactorsPatch` | `ProceduralWeaponAnimation.UpdateSwayFactors` (Postfix) | Applies 3D inertia, top-heavy/keel, and two-arm sway multipliers onto EFT's Pitch (`X`), Roll (`Y`), and Yaw (`Z`) axes. |
| | `PwaUpdateSwaySettingsPatch` | `ProceduralWeaponAnimation.UpdateSwaySettings` (Postfix) | Applies aim-in settle sway and roll sway scaling without breaking `BreathEffector` ownership. |
| | `PhysicalAimPatch` | `Physical.Aim` (Prefix) | Replaces vanilla weight argument with PAR's torque-equivalent `mass` while keeping native Strength/injury/stance scaling intact. |
| | `MovementDirectApplyMotionPatch` | `MovementContext.DirectApplyMotion` (Prefix) | Applies forward walk-and-shoot recoil momentum drag to local horizontal movement. |
| **Inspector, Spray & 3D X-Ray UI (13)** | `ItemSpecRecreateAttributeBarsPatch` | `ItemSpecificationPanel.RecreateAttributeBars` (Prefix) | Injects PAR physics attributes and attachment role badges into item inspector panels. |
| | `ItemSpecComparePatch` | `ItemSpecificationPanel.Compare` (Prefix) | Links comparison clones to base weapons and prepares comparison item context for live PAR diff bars. |
| | `CharacteristicsInstantiateFieldsPatch` | `CharacteristicsPanel.InstantiateItemFields` (Prefix + Postfix) | Injects PAR bars and attaches the docked 2D Spray Preview overlay in Weapon Modding / Edit Preset. |
| | `CharacteristicsComparePatch` | `CharacteristicsPanel.OnCompareRequired` (Postfix) | Updates 2D Spray Preview and PAR comparison overlays when hovering candidate parts. |
| | `CharacteristicsResetComparePatch` | `CharacteristicsPanel.ResetCompare` (Postfix) | Restores baseline preview when hover comparison ends. |
| | `CharacteristicsClosePatch` | `CharacteristicsPanel.Close` (Postfix) | Detaches modding preview cleanly when closing the modding screen. |
| | `ItemUpdateAttributesPatch` | `Item.UpdateAttributes` (Prefix) | Invalidates cached PAR UI synthesis snapshots whenever an item or mounted mod updates attributes. |
| | `CompactCharacteristicSetValuesPatch` | `CompactCharacteristicPanel.SetValues` (Postfix) | Formats PAR physics bar values, hover tooltips (clearing unexamined items), and better/worse delta coloring cleanly. |
| | `StaticIconsAttributeIconPatch` | `StaticIcons.GetAttributeIcon` (Prefix) | Maps custom PAR `EItemAttributeId` entries onto crisp vanilla stat icons. |
| | `WeaponPreviewPositionPatch` | `WeaponPreview.PositionGameObject` (Postfix) | Captures rigid 3D mesh mass nodes, `AssetPoolObject` validity handle, fireport, buttpad, BCG, and hand anchors for preview X-Ray and live WeaponCustomizer updates. |
| | `WeaponPreviewHidePatch` | `WeaponPreview.Hide` (Postfix) | Evicts pooled preview rigs and clears 3D X-Ray preview binding when a weapon preview hides. |
| | `FoldableSetFoldedPatch` | `FoldableComponent.SetFolded` (Postfix) | Refreshes Inspector bars, 2D Spray Preview, and 3D X-Ray immediately when folding/unfolding stock-mod folders (`SCAR`, `MCX`, `PT-1`, `AXMC`). |
| | `CameraImageInitCameraPatch` | `CameraImage.InitCamera` (Postfix) | Binds the preview render camera and viewport rectangle for pixel-exact 3D-to-2D X-Ray projection. |

### Rigid `HandsHierarchy` Live IK ([LiveHandTracker.cs](../Client/Runtime/LiveHandTracker.cs))
- Discovers `HumanLPalm` / `HumanRPalm` (falling back to forearm/hand transforms + anatomical palm-center offset) once per weapon equip inside `HandsHierarchy`.
- Projects both palms into unscaled weapon-local bore space using `TryGetRigidTransformRelativeTo` so ribcage FOV compression never corrupts measured hand positions, latches cleanly once weapon draw/transition animations settle (suppressing equip-phase flashing), and feeds live support reach and drop directly into both `RecoilSimulator`/`WeaponHandlingModel` and Main-Camera 3D X-Ray.

### Safety, Compatibility & Zero-Alloc Hot Paths
- Works natively with **ODT-EngineFixes** `ViewmodelInterpolation` by writing into `NewRecoilShotEffect`'s existing `HandPositionRecoil.Current`, `HandRotationRecoil.Current`, and `CameraRotationRecoil.Current` without replacing the effector or clearing `HandRotationRecoil.Offset`.
- Normalizes rearward `HandPositionRecoil` Z by `player.RibcageScaleCurrent` for FOV/FOVFix invariance; feeds clamped `MovementContext.Rotation` deltas back via `ClipAppliedCameraDelta` (inverse-rotated by `LeanRollRad`) so prone/mounted caps never accumulate phantom climb.
- Non-local players/AI exit on a single `ReferenceEquals` check; per-shot weight subtracts incrementally without LINQ; 5 consecutive caught exceptions restore vanilla state and latch off safely until next equip or raid.
- **FIKA 4.x Co-op & Headless**: Soft-depends on `com.fika.headless` and `com.fika.core`; stays cleanly dormant on FIKA Headless / batchmode / null-graphics hosts (`0` Harmony hooks installed, `0` MonoBehaviours, no `Awake` throw so server plugin whitelists remain valid); gates `RecoilController.IsActive`, `TryHandleFixedUpdate`, live X-Ray, and the Debug HUD on `FirstPerson` POV and `HealthController.IsAlive` (pausing cleanly during FreeCam/Spectator without losing cached local refs); checks `HandsStamina.ForceMode` independently of leg stamina; scopes `GameWorld.Dispose` to `Singleton<GameWorld>.Instance` and `FoldableComponent.SetFolded` to locally tracked weapons; and defaults hotkeys to `Alt+F8` / `Alt+F9` so they never collide with FIKA's `F8` extract or `F9` FreeCam defaults.

---

## 6. Configuration, Inspector UI, 2D Spray Preview, 3D X-Ray & Alt+F8 Visualizer

### F12 Menu ([RecoilSettings.cs](../Client/Config/RecoilSettings.cs))
- Organized into 7 active ordered sections (`01. General` through `06. Advanced Multipliers`, plus `08. Diagnostics`; legacy section `07` was consolidated into orthogonal dials), promoting `05. In-Game Weapon UI & X-Ray` ahead of Advanced multipliers so everyday players can find UI/X-Ray toggles without checking Advanced Settings.
- Two-way sync between `Control Preset` and assist sliders (with startup reconciliation for hand-edited `.cfg` files), plus a one-click `Reset All PAR Settings to Defaults` `CustomDrawer` button in `01. General`.

### In-Game Inspector & 2D Spray Preview ([WeaponInspectorUi.cs](../Client/UI/WeaponInspectorUi.cs), [ModdingSprayPreviewOverlay.cs](../Client/UI/ModdingSprayPreviewOverlay.cs), [WeaponUiPreview.cs](../Core/WeaponUiPreview.cs))
- Synthesizes any inspected/modded weapon offline through `Core` (using the exact same `PhysicsSynthesizer`, `WeaponHandlingModel`, and `SupportArmBiomechanics` pipeline as live firing), runs a deterministic 10-round standing burst simulation, and projects PAR metrics onto standard EFT inspector bars with plain-English tooltips and WeaponCustomizer slide polling.

### Interactive 3D Physics X-Ray Rig ([Weapon3DPhysicsOverlay.cs](../Client/UI/Weapon3DPhysicsOverlay.cs), [RigOverlay3DCapture.cs](../Client/Synthesis/RigOverlay3DCapture.cs))
- **Two rendering modes**: Weapon preview camera (`WeaponPreview` in Inspect, Weapon Modding, and Edit Preset) and live **Main Camera** (`Camera.main` in Hideout/raid, with live CoM depletion projection along the active weapon prefab).
- **Everyday UX vs Engineering Depth**:
  - Defaults to **Compact Mode** (concise callouts, suppressed per-part `kg` micro-labels); clicking **Full** on the footer bar switches immediately to full engineering readouts.
  - **UI & Text Scale (`0.6x..1.8x`)** with clickable **`-` / `+`** stepper buttons next to the preview toggle pill.
  - **Clickable Layer Filter Chips** (`Bore`, `Forces`, `BCG`, `CoM`, `Parts`, `Hands`, `Guides`, `Anim`, `Full`) mounted cleanly on the preview footer bar and mirrored in F12, with `Guides` decoupled from `Hands`, static BCG display by default (`Anim` off), clean segmented bullet + active-gas + dashed mitigated-gas-cut bars, barrel-clipped forend guides, and the Inspector toggle pill hidden by default (`XRayShowInspectButton = false`, placed top-left when enabled so it never covers item weight).
  - **3D Optimal Hand & Stock-LOP Guides**: Projects `SupportArmBiomechanics.TryComputeSupportReachZones` and `TryComputeOptimalLopBand` into 3D weapon space as green `[=== OPT ===]` rails, red `MAX` 180-degree reach caps, and green `[=== LOP ===]` stock brackets.
  - **Zero-Alloc `OnGUI` & Smart Anti-Overlap**: Pre-formats `RigPartMassNode.WeightLabel` at capture time (zero per-frame string formatting on mass nodes), resolves vertical tag collisions in two pre-allocated passes (sorting tags by Y and pushing overlapping rects apart cleanly), and clamps Main-Camera tags away from EFT's bottom-left health widget, bottom-right ammo counter, and bottom legend bar.

### Physics Inspector & Live Recoil Visualizer (`Alt+F8`) ([PhysicsDebugHud.cs](../Client/UI/PhysicsDebugHud.cs), [RecoilVisualizerBuffer.cs](../Client/Runtime/RecoilVisualizerBuffer.cs))
- Attached to its own `MonoBehaviour` disabled whenever `ShowDebugHud` is false (zero Unity `OnGUI` dispatch when closed).
- Uses fixed-size pre-allocated trace (`240`) and shot (`100`) buffers, caches static strings per `SnapshotVersion`, throttles dynamic labels to `~15 Hz`, and draws pixel-exact scale-safe vector arrows via direct `Matrix4x4.TRS` composition.

---

## 7. Verification Suite & Offline Auditors ([Tests/Program.cs](../Tests/Program.cs))

Running `dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj` runs the full offline verification suite:
- Default config invariants (`PurePhysicsCS`, skills OFF, `CompensationAware` ON) and exact Python reference parity (`M4A1`, `AK-74M`, `Saiga-12K`).
- Exact 50/60/240 Hz FPS invariance, `CameraClimbScale` invariance, Shot-1 assist uncoupling, zero elastic undershoot, exact `1:1` mouse sensitivity, `ClipAppliedCameraDelta` scaling with `CameraClimbScale < 1.0`, and raw `PurePhysicsCS` passthrough.
- Exact `0.000%` Stage 1+2+3 angular momentum conservation across 6 operating actions, single-stage bolt-action timing, mass/inertia climb reduction, anti-lasergun meta calibration, pistol vs rifle kinematics, muzzle brake/comp/diffuser/baffle/flow ordering, and bullpup inertia.
- Full `BallisticCatalog` (including smooth `ComputePhysicalMuzzleVelocity` continuity across subsonic/supersonic and service/magnum thresholds), `AmmoDataSanitizer`, `PartClassificationRules`, JSONC `PartRuleRegistry` (including partial override merges and unknown-key diagnostics), `SimpleJson` depth/escape hardening, continuous 3D `ForegripPose`, and surfaced multiplier coverage.
- True 3D CoM (`Mass3D`), Top-Heavy/Keel balance, rail clutter, standing cantilever handling & sway (plus zero-scale identity bypasses), Rohmert arm stamina + dynamic firing drain, directional walk-and-shoot drag, and unified two-arm PMC biomechanics (left/right elbows, LOP, hip-fire, left-shoulder swaps, live IK overrides).
- 45-degree canted sight roll coupling, `LeanFrameRotation` (including prone side-roll `MaxProneRollRad`), live box-mag CoM depletion + monotonic cantilever & ADS stamina relief, symmetric +/- asymmetric side-load roll kick, and closed-form X-Ray optimal support-reach / LOP bracket bounds.
- 100-shot NaN/Infinity/`dt`-spike fuzzing and live `Mono.Cecil` signature, injected-parameter, and private UI field verification of all **30 Harmony patches** and reflected fields against `C:\Games\SPT\EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll`.

Five offline CLI auditors are built into the same test binary:
- `--audit-invariants [--strict]`: Runs mathematical continuity sweeps, Lyapunov passivity, late-spray monotonicity, barrel-length momentum/blast monotonicity, 50 vs 240 Hz invariance, bullpup reach response, `VerticalClimbScale` scaling, and physical regression assertions.
- `--audit-physics [--csv <out>] [--diff <base>] [--all] [--canonical-only]`: Evaluates the canonical + `Mass3D` calibration matrix and the full vanilla SPT `ItemPresets` arsenal sweep.
- `--analyze-log [LogOutput.log] [--verbose]`: Parses PAR raid/Hideout logs (`[Synth]`, `[Geo ]`, `[Hands]`, `[AmmoSwap]`, `[Burst]`) and reports Template-vs-3D-Rigid jumps, stamina drain, and outliers.
- `--audit-db <path-to-items.json>`: Audits an entire SPT item database for ammo sanitizer triggers, unknown calibers, muzzle categories, blast diffusers, ported pistol barrels, parsed barrel lengths (`174/174` on vanilla SPT 4.1.7), adjustable gas blocks, and shotgun dispersion anomalies.
- `--audit-mods [path-to-SPT_Runtime\user\mods] [--strict]`: Scans installed third-party SPT server mods (`*.json` / `*.jsonc`) with full `itemTplToClone` resolution and reports modded weapons, stocks, muzzles/silencers, foregrips, ammo sanitizer hits, parsed modded barrel lengths, and unknown calibers (`--strict` exits non-zero on unresolved fallbacks or anomalies).
