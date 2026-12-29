# Physically Accurate Recoil - Backlog & Future Roadmap

Items intentionally deferred from the current pass so core gunplay, 3D X-Ray clarity, code modularity, and documentation ship cleanly first.

## 1. Total Thermal Mechanic Overhaul

- Model real barrel, chamber, and suppressor thermal state from EFT's live weapon heat (`MalfState.Overheat` and firing cadence) instead of a quick one-line multiplier.
- Separate thermal behavior by barrel profile (thin pencil vs heavy bull/fluted barrels) and suppressor type (high-heat baffled cans vs cooler flow-through cans).
- Drive gas expansion / cyclic rate / Stage 2 bolt-carrier velocity ramp as chamber and baffle temperatures climb during sustained fire.
- Model heat dissipation curves (convection cooling between bursts, open handguard vs enclosed shroud cooling) and optional thermal sway/mirage feedback.
- Round energy, barrel length and burnt gas consideration.

## 2. 2D Modding Spray Preview Stance & Posture Switcher

- Add clickable stance and posture pills (`Stand`, `Crouch`, `Prone`, `Bipod`, `Hip`, `L-Swap`) to the header of the docked 2D spray preview card in Weapon Modding and Edit Preset.
- Let players compare how heavy LMGs, long-LOP sniper builds, canted foregrips, and short CQB carbines behave across stances directly inside the modding screen without entering the Hideout range.

## 3. Smart X-Ray Auto-Fade When Scoped (PiP ADS)

- Add an F12 toggle to automatically fade out the Main-Camera 3D Physics X-Ray overlay whenever aiming through a magnified PiP optic (and restore it cleanly on un-ADS), preventing overlay clutter inside zoomed reticles during live testing.

## 4. WebGL 3D Visualizer Polish (`docs/visualizer.html`)

- Add interactive Stock Length-of-Pull (LOP) and Foregrip axial-slide sliders mirroring live `WeaponCustomizer` geometry changes right in the browser.
- Sync the browser demo with the latest rigid `HandsHierarchy` palm-center anchors and add presets showcasing `M1A S.A.S.S.` (cramped vs extended LOP), `SA-1` (over-bore carry handle), and unmodded vs kitted `PKM`.
- Publish via GitHub Pages so players can open the interactive PAR vs Vanilla 3D physics comparison directly from the README and release pages.

## 5. Optional BSG De-Quirk (Full Realism Mode)

- Add an optional full-realism profile that strips remaining base-game stat quirks and arcade balance compromises (e.g. flat stat bleed-in, artificial weapon-class bounds, and vanilla ergonomic/sway shortcuts) for players wanting an uncompromised physical simulation.

## 6. Forward Blast Shroud / Diffuser Rework

- Rework forward blast diffusers and shrouds (`Lantac BMD`, `Ferfrans CRD`, `SureFire Warden`, linear comps) so they earn a clear tactical niche instead of feeling like flat downgrades over open brakes (e.g. indoor CQB concussion/ear-shock relief, cleaner sight-picture smoke/flash suppression, and clearer brake-vs-shroud trade-offs).

## 7. Investigate Base-Game Flash-Hiding Mechanics

- Reverse-engineer how the base game's muzzle flash, smoke, and `MuzzleManager` particle scaling differentiate `FlashHider`, `MuzzleBrake`, `BlastDiffuser`, and `Suppressor` devices so true flash hiders and shrouds deliver tangible visual sight-picture benefits during rapid fire.

## 8. Differentiate Individual Buttpads

- Move beyond generic rubber-buttpad bonuses by differentiating thin vs thick pads, material softness, and physical LOP extension (for example `6516e9d7e239bd0c487e3766` Daniel Defense TCS 20mm Buttpad vs `6516e9bc5901745209404287` Daniel Defense TCS 12mm Buttpad, and `5cc700cae4a949035e43ba72` FN P90 standard buttpad vs `5cc700d4e4a949000f0f0f28` FN P90 Damage Industries buttpad) in shoulder-slip damping, cheek-shock cushioning, and Length of Pull.

## 9. Suppression & Supersonic Crack Overhaul

- Overhaul suppressor acoustics and AI detection behavior so supersonic rounds (`v > ~343 m/s`) fired through a suppressor still produce an authentic supersonic ballistic crack rather than behaving nearly silent like vanilla, giving genuinely subsonic calibers and loads (`9x39`, `.300 BLK` subsonic, `7.62x39 US`, `.45 ACP`, `9x19` subsonic) a distinct stealth advantage.

## 10. Stances Mod Compatibility

- Audit and integrate compatibility with third-party Stances / tactical posture mods (custom crouch heights, high/low ready, point-shooting or stance overrides) so PAR's `StanceProfile`, two-arm biomechanics, and `LiveHandTracker` stay accurate without fighting mod-driven posture transforms.

## 11. Extended Ergonomics Gameplay Utility

- Expand Ergonomics beyond ADS comfort and sway polish into broader weapon-handling and manipulation speed where build ergonomics genuinely shines: reload speed, magazine checks, chamber checks, malfunction inspection/clearing, fire-mode switching, faster tactical leaning, crisper run-and-gun / sprint-to-fire recovery, and smoother shoulder/sight transitions.
- Keep animation speed scaling within a tight realistic band (e.g. ~0.88x to 1.14x across 0-100 ergo, layered cleanly with Weapon Mastery / Mag Drills) so animations and audio cues stay synced and FIKA-safe without turning high-ergo builds into arcade speed-reloads.

## 12. V-Mount (Weapon Mounting) Overhaul

- Reverse-engineer BSG's native V-mount state machine (`Player.MovementContext.PlayerAnimator`, `WeaponMounting`, surface contact type: horizontal ledge rest vs vertical wall/cover brace vs prone/deployed bipod, contact point along the handguard vs bare barrel vs bipod legs, and how third-party "mount anywhere" mods spoof or trigger mounted state).
- Replace the overly generous flat recoil/yield collapse on generic `Mounted` stances with surface- and support-type-aware physics: resting a bare handguard or pistol on a window ledge or vertical doorway should damp gravity sway and part of vertical climb while still transmitting rearward shoulder kick, bolt chatter, and lateral bounce (and penalizing barrel-on-hard-cover hop), reserving near-zero climb for true loaded bipods (`BipodLoaded`) and braced prone positions so "mount anywhere" mods cannot turn every weapon into a zero-recoil laser.

## 13. True Ballistics Overhaul (Long-Term Vision)

- Long-term scope-up beyond recoil into a unified first-principles interior and exterior ballistics model matching PAR's physics engine: real barrel-length muzzle velocity driving actual projectile flight speed, gravity drop, drag/ballistic coefficient, energy/penetration falloff at distance, supersonic-to-transonic transition, suppressor freebore boost, and real-world cartridge parity across vanilla and modded calibers.

## 14. Double-Action vs Single-Action Trigger & First-Shot Mechanics

- Model real mechanical differences between double-action (DA) and single-action (SA) triggers on revolvers (`Chiappa Rhino`, `RSh-12`, `MTs-255`) and DA/SA pistols (`Beretta M9A3`, `M92FS`, `CZ 75`, `USP`, `P226R`, `PM`, `APS`, `MP-443`): heavier DA trigger-pull disturbance / pre-break lateral pull on first shot or DA revolver strings vs crisp SA break after hammer cocking or slide cycling.
- Inspect EFT's native `DoubleActionAccuracyPenalty`, `SingleAction` / `DoubleAction` fire-mode state, and hammer-cock animation hooks so PAR's pre-shot and first-shot feel stays synced with the gun's real trigger state.

## 15. X-Ray UI Layering & Multi-Window Fixes

- Fix X-Ray overlay ownership and clipping when multiple Weapon Inspector windows are open at the same time (each inspect window should track its own preview camera/viewport bounds cleanly instead of overlapping or fighting over a single shared overlay).
- Fix X-Ray overlay rendering order and viewport clipping in Weapon Modding / Edit Preset so X-Ray labels, guides, and toolbar chrome sit behind attachment dropdown menus and part lists rather than covering interactive modding UI.

## 16. 3D-Mesh Precalculated Muzzle Gas Fluid Dynamics

- Build an offline 3D geometry / reduced-order fluid-dynamics solver over every muzzle attachment mesh (extracted from game AssetBundles) and export precalculated per-device directional gas-redirection tables (`Fx`, `Fy`, `Fz`, baffle capture efficiency, chamber volume, and backpressure) as drop-in `.jsonc` data.
- Account for game-mesh realities cleanly: use open-port solid-angle raycasting and baffle-normal deflection for brakes, compensators, slant cuts, and flash hiders (capturing real downward top-port push and asymmetric lateral ports like the AKM slant brake), and combine measured external hull volume with suppressor architecture (`baffle` vs `flow-through`) for closed-shell suppressor meshes that lack interior baffle geometry.
- Keep the existing runtime classifier (or an optional fast lightweight mesh fallback) active for unseen third-party modded muzzle devices.

## 17. Internal Shoulder Brace Stamina (Sustained High-Energy Magdump Fatigue)

- Add a dedicated fast-recovering internal shoulder-brace stamina reserve (distinct from EFT's slower `HandsStamina` arm-hold endurance, optionally scaled by the PMC's Strength skill) that drains from cumulative absorbed shoulder recoil energy (`J` / `N*s`) during sustained fire and recovers quickly between bursts.
- Keep short controlled bursts (and low-energy SMG / 5.56 strings) 100% identical to current crisp behavior, while long high-energy magdumps (`7.62x51`, `6.8x51`, `7.62x54R`, `12ga`, standing LMG belts) progressively soften shoulder spring stiffness (`kP0`, `kZ0`, `tauCapP`) and loosen yaw discipline as the shoulder fatigues.
- Scale drain naturally with stance support (prone / loaded bipod offloads energy to the ground for near-zero fatigue), muzzle braking, and buttpad cushioning, with F12 tuning dials and a clear gauge on the PAR telemetry HUD.

## 18. Preflight 0.3.0 Generalization & Polish Backlog (B1-B10)

- **B1 (Continuous StockCoupling Unification)**: Replace the 14-way three-class (`unstockedPistol` / `stocklessCarbine` / stocked) ternary branches in `RecoilSimulator` with continuous functions of `StockCoupling` (`0.0` to `1.0`) so stocked pistols, wire/underfolder stocks, stockless carbines, and full buttstocks share a single smooth physical law with zero class discontinuities.
- **B2 (Stockless Carbine Shove Smoothing & Lean-In Check)**: Replace the piecewise `_vz > 0 ? 155 : 205` N step in `stocklessCarbine` rearward arm-shove breakaway with a smooth velocity-blended transition and verify standing lean-in equilibrium behavior for unstocked carbines.
- **B3 (WeaponHandlingModel Cleanup)**: Revisit the unstocked pistol `minSwayFloor` (`0.96`), include shoulder-referenced cantilever torque in firing stamina `braceTorqueTerm` for stockless carbines, replace the hard `0.55` clamp in `ComputeForwardWalkDragFraction` with smooth `Tanh` saturation, and clean up unused parameters (`rawErgonomics` in `EvaluateHandling`, `isCantedSight`).
- **B4 (SupportArmBiomechanics Smoothness)**: Refine the stockless reach window and smooth out slope kinks around `sweetPeak` and the piecewise extension/elbow knees (`ext = 0.92`, `elbowDeg = 115 / 154`) using C^1 curves.
- **B5 (Zero-Recovery / Split-Camera Drift Audit)**: Audit and eliminate subtle aim drift when `AutoRecovery == 0` and `CameraClimbScale < 1.0` during post-burst `_torsoPitch` alignment into `_aimPitch`.
- **B6 (ConstantRecoil + Hydraulic Buffer `durBottom` Cap)**: Fix the `Math.Min(0.032, durBottom * bufferDurMult)` cap in `PhysicsSynthesizer` so equipping a hydraulic buffer (`1.35x`) never shortens a `40 ms` `ConstantRecoil` stroke down to `32 ms`.
- **B7 (RecoilSimulator State & Idle Hygiene)**: Align `Reset()` and `ClearTransientState()` (including `LastStage1N`/`LastStage2N`/`LastStage3N` zeroing) and unify `IsIdle()` checks with `_physBraceTime`, `_sustainedShoulderN`, and active efforts so idle fast-exit conditions stay consistent.
- **B8 (Reach-Ceiling Unification & `00-base.jsonc` Consolidation)**: Unify synthesis reach-ceiling constants (`0.52 m` vs `0.56 m`) across `PhysicsSynthesizer` and `SupportArmBiomechanics`, and consolidate duplicate or overlapping token entries in `Core/Rules/00-base.jsonc`.
- **B9 (Client Runtime Polish)**: Refresh idle HUD and inspector labels on stance/fold changes, harden `AirborneDebouncer` against steep stair descents, verify `Alt+F9` toggle behavior, and deduplicate double `UpdateAttributes` rebuilds triggered by stock folding.
- **B10 (Client Runtime Tests & RaidLogAnalyzer Grouping)**: Add pure-logic unit tests for `Client` synthesis/tracker helpers and update `RaidLogAnalyzer` to group metrics per weapon build signature instead of flattening mixed builds of the same weapon.

---

## Completed

- **FIKA 4.x & Headless Client Compatibility Audit**: Completed full static audit against `Fika.Core 2.4.7`, `Fika.Headless 1.5.4`, and `Fika-Server-CSharp`; added dormant Headless/batchmode early-exit (`0` patches), Spectator/FreeCam POV+alive gating, `HandsStamina.ForceMode`-only dynamic drain check, `GameWorld.Dispose` and `FoldableComponent.SetFolded` scoping, `OnDestroy` unpatch, and `Alt+F8` / `Alt+F9` default hotkeys.
