# Physically Accurate Recoil

**A state-of-the-art rigid-body and biomechanics recoil simulation for SPT 4.1.x (`EscapeFromTushonka.exe`).**

Real-world bullet mass, muzzle velocity, and propellant gas pressure with gas-redirecting muzzle devices and suppressor backpressure, live 3D weapon Center of Mass and rotational inertia, 3-stage reciprocating bolt kick, a 3D stock and two-arm PMC posture solver, and pure manual recoil control are just the highlights.

Replaces the base game's flat-percentage recoil stats, invisible auto-compensation, and arbitrary ergonomics/stamina formulas with a 240 Hz physical simulation. When your gun kicks up, **you** pull the mouse down to bring it back on target.

**Every weapon earns its own personality naturally.** A 1200 RPM Glock 18C, a 750 RPM wooden AVT-40, a KRISS Vector, an AK-50, and a KS-23M feel completely different not because of hand-tuned magic arcade curves and stats, but from their mass, cycle, geometry, and cartridge that force them to - and your hands and eyes figure each one out within two shots.

### [Try the Interactive 3D Browser Demo](https://odt1.github.io/SPT-PhysicallyAccurateRecoil/visualizer.html)

---

## The Short Version

- **3-stage 240 Hz firearm physics**: Every shot simulates bullet + propellant gas impulse, bolt-carrier slam, and return into battery. DI, piston, blowback, roller-delayed, Vector Super-V, balanced-action, reciprocating-barrel (M107A1/ASh-12), constant-recoil (AN-94/AA-12), and single-stage bolt actions all cycle with distinct mechanics.
- **Ammo choice is a real strategic tradeoff**: Hot high-velocity AP and magnum loads pack more powder, energy, and gas pressure for sharper kick, while softer low-pressure or subsonic rounds shoot dramatically flatter - running milder ammo for laser-steady control is an actual tactical choice now, just like real life (recoil only; trajectory and damage stay on the base game's ballistics).
- **Live 3D balance, handling & arm stamina**: Every attachment's 3D position shapes Center of Mass, rotational inertia, top-heavy roll wobble, keel stability, ADS speed, torque-based arm stamina, dynamic firing drain, and live mag/belt depletion as you shoot.
- **Two-arm PMC biomechanics & WeaponCustomizer**: Models both arms from real PMC skeleton geometry across standing, crouch, prone, mounted, bipod, hip-fire, canted 45-deg sights, Q/E leans, and left-shoulder swaps. Sliding a grip or stock in `WeaponCustomizer` physically fits the gun to your operator.
- **Gas-only muzzles, no silencer double-dipping & zero laser magic**: Brakes and comps redirect real propellant gas (huge on supersonic rifles, minimal on subsonic `.45` / `9x39`). Mounting a silencer over a brake/adapter seals it inside the blast chamber like real life (finally ending brake+silencer double/triple-dipping), baffled vs flow-through cans trade cut against backpressure, blast diffusers soften shock, and laser pointers no longer grant telekinetic hip-fire buffs.
- **Pure manual control by default**: Ships in **Pure Physics (CS)** mode (0% auto-comp, 0% auto-recovery, RPG recoil skills OFF). Switch live in F12 to **Hybrid** or **Classic Assist** (with **Compensation-Aware** mouse control so pulling down never floor-dives), and dial **Part Stat Influence** from `0%` Pure Sim to `150%`.
- **In-game 2D Spray Preview & 3D Physics X-Ray**: Live physics bars, plain-English attachment role cards, docked spray plots, and an interactive 3D X-Ray Rig (`Alt+F9`) with live forces, 3D CoM, and green optimal hand-reach / stock-LOP brackets.
- **Local player only & instant A/B toggle**: AI bots stay untouched on vanilla recoil. Toggle the mod on/off live in F12 in the Hideout to compare against the base game anytime.

---

## How It Differs From the Base Game

| Area | Virgin Base Game | Chad Physically Accurate Recoil |
| --- | --- | --- |
| **Recoil model** | Hidden `RecoilForceUp` spreadsheets and stacking `-Recoil%` stat sticks until a rifle turns into a laser. | 240 Hz Newtonian rigid-body impulse: real bullet + gas momentum, bore-to-shoulder lever arm, 3D inertia tensor, and 3-stage bolt cycle. |
| **Full-auto control** | Holds LMB and waits for the invisible auto-compensation fairy to pull the barrel back down mid-spray. | 100% manual mouse pull-down in **Pure Physics (CS)** mode, with optional **Hybrid** and **Classic Assist** presets if you want help. |
| **Operating actions** | Every gun kicks on the same generic one-stage impulse curve. | DI, piston, blowback, roller-delayed, downward-bolt Vector, balanced action, reciprocating-barrel M107A1/ASh-12, constant-recoil AN-94/AA-12, and bolt actions each feel mechanically distinct. |
| **Muzzle devices** | Flat `-Recoil%` bonus regardless of ammo velocity or pressure; flash hiders cut kick; screwing a silencer over a brake double/triple-dips their stats into a meta abomination. | Gas-only fluid mechanics: brakes tame supersonic rifles and barely touch subsonics; mounting a silencer seals the inner brake inside the blast chamber like real life; baffled vs flow-through cans trade gas cut for backpressure during the 2nd stage kick; blast diffusers trade brake cut for softer shock; flash hiders simply hide flash. |
| **Ammo choice** | Highest-penetration AP round is always the default no-brainer; ammo recoil is a tiny arbitrary +/-% modifier. | More powder = more energy = more gas pressure = more recoil. Hot AP and magnum loads visibly kick harder while softer or subsonic loads shoot far flatter, making low-recoil ammo a genuine strategic choice. |
| **Optics, balance & arm stamina** | A 2 kg thermal skyscraper handles like a micro red dot; ADS stamina is a flat weight lookup. | True 3D Center of Mass: tall optic stacks become top-heavy and wobbly in roll, low magazines act as a stabilizing keel, standing stamina tracks real gravity torque (Nm) + firing drain, and emptying belts lightens your gun shot by shot. |
| **Foregrips, stocks & WeaponCustomizer** | Pure stat sticks; sliding a grip or extending a stock in WeaponCustomizer is cosmetic. | Continuous 3D grip-pose analysis + real PMC left/right elbow biomechanics and stock Length of Pull. Sliding parts in WeaponCustomizer physically refits the rifle to your PMC. |
| **Canted sights, leans & movement** | Canted red dots and Q/E leans ignore receiver tilt; walking backward while mag-dumping a PKM feels fine. | Rotates recoil cleanly into canted receiver and leaned horizon planes; heavy sprays physically push against forward walk and punish walking backward. |
| **Lights & lasers** | Flips on a 5 mW laser pointer for magical hip-fire recoil reduction; stacks flashlights to reduce recoil further. | Lasers only point at things. Stacking flashlights adds real front-end rail clutter and asymmetric yaw/roll torque. |
| **RPG skills & Modding UI** | Level 1 and Level 51 shoot two different games; Inspector shows two opaque numbers. | Neutral trained-operator baseline (RPG skills OFF by default, toggleable anytime); live Inspector physics bars, 2D spray plots, and interactive 3D X-Ray with optimal hand/LOP guides. |
| **Frame rate & FOV** | Recoil feel drifts with tick rate and viewmodel FOV scaling. | FPS-invariant 240 Hz analytical substeps with automatic FOV-normalized rearward kickback. |

---

## How to Build Guns, What to Look Out For & Gameplay FAQ

### How to Build Guns Now
Open any gun in the **Inspector**, **Weapon Modding**, or **Edit Preset** screen - PAR replaces the old flat recoil readout with live physics bars, plain-English attachment role summaries, a docked **2D Spray Preview**, and the **3D Physics X-Ray Rig** (toggleable with the on-screen pill or `Alt+F9`).

- **Pick your ammo for recoil, not just penetration**: More powder means more muzzle energy, higher gas pressure, and sharper recoil - just like real life. Hot high-velocity AP or magnum rounds punch noticeably harder in full-auto, while softer, lighter, or subsonic loads stay dramatically calmer and flatter. Running milder ammo for laser-tight spray control is a real tactical tradeoff now (note: PAR simulates recoil only; bullet drop, velocity in flight, and damage remain handled by the base game).
- **Use the 3D X-Ray optimal brackets to fit your gun**: Enable the **X-Ray** pill in Weapon Modding or Inspect to see green **`[=== OPT ===]`** brackets along the forend (your PMC's natural support-hand elbow sweet spot) and along the buttstock (optimal Length of Pull), plus a red **`MAX`** mark where a stretched hand locks out at 180 degrees. With **Tyfon's WeaponCustomizer**, you can literally slide a stock or foregrip straight into the green bracket to fit your rifle to your PMC.
- **Pick foregrips for a real job, not just one meta number**:
  - **Vertical & stubby grips** give stronger vertical climb control and pull-back leverage.
  - **Angled grips & handstops** stay lighter, keep your support hand closer to the bore line for crisp horizontal tracking and faster handling.
  - **45-degree canted grips** (like the Zenit RK-1/B-25U) shine specifically during standing sprays, wrist comfort, and off-shoulder swaps.
  - **Enclosed thumb-hole grips** (like the Hera CQR) trade extra bulk for strong two-hand rotational stability.
- **Match your muzzle device to your caliber**:
  - **High-pressure supersonic rifles** (`5.56`, `5.45`, `7.62x39`, `7.62x51`, `6.8x51`, `.338`): A real multi-chamber **muzzle brake** (DTK-1, DGN762B, JP Tactical, GK-02, etc.) gives the biggest recoil cut (~25-40% total impulse) at the cost of sharper blast shock.
  - **Compensators** trade a little rearward gas reduction for downward push at the muzzle to flatten vertical flip (factory ported pistol barrels like G17/G18C comp also count automatically).
  - **Suppressors** tame recoil through both gas trapping and added front-end weight. **Baffled cans** cut more kick but add bolt backpressure (snappier bolt slam), while **flow-through cans** (SLX68, HUXWRX/OSS, Print-X, Ventum, Velos) cycle much cleaner with slightly less impulse cut.
  - **Subsonic & low-gas rounds** (`9x39`, `.45 ACP`, subsonic `9x19`, `12ga` shells): Propellant gas is a small slice of total kick, so muzzle brakes do far less here - gun mass, stock alignment, and foregrip leverage matter much more.
  - **Pure flash hiders** (A2 birdcage, 3-prong/4-prong, KX3) hide muzzle flash; they barely reduce recoil.
- **Watch your 3D balance, not just total kg**:
  - Weight out at the muzzle reduces climb, but stretches your **Standing Balance Torque (Nm)**, slows ADS snap, and drains arm stamina faster.
  - Tall optics stacks raise your 3D Center of Mass above the receiver, triggering **Top-Heavy** roll wobble and extra holding fatigue; lower mounts, lightweight optics, or supported stances (crouch, prone, mount, bipod) tame that roll torque.
  - Low-slung magazines and underbarrel weight create a stabilizing **Keel** effect that calms roll wobble.
  - Piling flashlights and lasers onto one side rail creates **Rail Clutter** and asymmetric side-load yaw/roll pull instead of giving free recoil reduction.
- **Stocks, rubber buttpads, buffers & gas blocks**:
  - **Inline** stocks align closest to the bore axis; **drop-comb** stocks flip more; **wire/skeleton** folders flex slightly more; **folded/stockless** setups lose shoulder lock completely. Adding a clip-on pistol stock (GLR-17, APB) genuinely anchors a handgun into your shoulder.
  - **Rubber buttpads** (6G15U, MOE RBP, DD TCS, etc.) cushion cheek shock and shoulder slip; **enhanced buffer tubes** soften AR bolt cycle harshness; genuinely **adjustable gas blocks** (JP GS-5/6, SPEAR, SCAR, FAL, SVDS, HK417, etc.) noticeably tame bolt slam, especially suppressed.

### What to Look Out For
- **Blast diffusers over brakes**: Mounting a **Lantac BMD**, **Ferfrans CRD**, or **SureFire Warden** over a brake redirects the brake's side gas jets forward. You give up most of the open brake's gas cut in exchange for much softer side blast shock and extra muzzle weight - run the open brake for flattest recoil, or clamp the diffuser on for softer head punch.
- **Pure manual spray control by default**: In default **Pure Physics (CS)** mode, your gun will keep climbing until you pull down, and it will stay where recoil pushed it when you stop firing. If you prefer automatic mid-spray stabilization or post-burst re-centering, switch **Control Preset** to **Hybrid** or **Classic Assist** in F12.
- **Stance, movement, arm stamina & injuries matter**: Crouching, going prone, mounting, and deploying a **bipod** massively cut climb and bounce. Firing heavy guns standing drains arm stamina dynamically; walking backward while shooting fights your stability harder than pushing forward; and low stamina or a fractured/blacked arm visibly hurts control.
- **No-stock rifles & shotguns kick hard**: Stripping or folding the stock on a rifle or 12ga shotgun removes shoulder coupling - expect noticeably bigger muzzle flip, sideways bounce, and heavy rearward punch.
- **Ammo swaps & emptying mags update live**: Switching between lightweight supersonic loads, heavy subsonics, flechettes, and magnum buckshot changes kick energy immediately, and burning through a heavy LMG belt box or drum live shifts your 3D CoM and lightens ADS fatigue. Wrong-caliber rounds seated in shared magazines are caught automatically and fall back cleanly to the weapon's own caliber.

### Gameplay Changes & FAQ
- **Does this affect AI bots?** No. Only the local player uses the physics engine; AI bots stay on vanilla recoil.
- **What happened to my Recoil Control and Weapon skills?** Both RPG skill toggles default to **OFF** so guns behave consistently from Level 1 to Level 51. You can turn **Enable RecoilControl Skill** and **Enable Weapon Skill** ON live in F12 at any time and watch their exact multipliers on the Alt+F8 HUD.
- **Can I turn off base-game stat bleed-in for pure physics?** Yes. Set the **Part Stat Influence** slider in F12 `01. General` to `0%` for Pure Physical Sim (only mass, inertia, 3D geometry, gas redirection, grip shape, rubber buttpads, hydraulic buffers, and adjustable gas blocks matter). Leave it at `100%` (default) for balanced realism + build diversity.
- **Does this change bullet spread, MOA, or ballistics?** No. Bullet speed, drop, damage, MOA, and shotgun pellet spread stay 100% owned by the base game and your other mods.
- **What does Compensation-Aware Mouse Control do?** When game assists (`Auto-Recovery` or `In-Burst Auto-Comp`) are enabled, manually pulling down subtracts from the pending assist buffer first so letting go of the trigger never dives your aim into the floor, and unwinds any gun-vs-camera tilt at exact `1:1` mouse sensitivity when `Camera Climb Transfer < 100%`. In default **Pure Physics (CS)** mode, your mouse input passes through 100% raw and unmodified.
- **Can I reset everything to clean defaults after tweaking sliders?** Yes. Open F12 -> `01. General` and click **Reset All PAR Settings to Defaults**.
- **Can I compare against the base game without restarting?** Yes. Go into the Hideout Shooting Range, press **F12**, and toggle **Enable Mod** on and off live.

---

## Systems Overview

### 1. 3-Stage Firearm Physics & Operating Actions
Every shot splits its physical impulse across three real-time stages integrated analytically at 240 Hz:
- **Stage 1 (Bullet + Propellant Gas)**: Instantaneous rearward impulse and upward rotational torque around your shoulder pocket (or wrists on a handgun), minus downward compensator port torque.
- **Stage 2 (Bolt Carrier Bottom-Out)**: Delayed rearward slam when the reciprocating bolt carrier or slide reaches the back of the receiver, scaled by operating action, suppressor backpressure, enhanced buffer tubes, and adjustable gas blocks (skipped cleanly on single-stage manual bolt-action rifles).
- **Stage 3 (Bolt Return)**: Forward impulse as the bolt strips the next round and closes into battery.

All three stages strictly conserve total angular momentum (`0.000%` leak), rifling spin-up adds subtle roll torque on rifled barrels (zero on smoothbore shotguns), and asymmetric lateral CoM adds real side-load yaw and roll kick.

### 2. True 3D Mass Points, Handling Inertia, Arm Stamina & Walk Drag
- Every mounted part's measured 3D mesh center contributes to live 3D CoM `(X, Y, Z)` and full principal inertia `(I_pitch, I_yaw, I_roll)` around the buttpad shoulder pivot.
- **3D Handling & Sway**: ADS speed, horizontal/vertical inertia drag, roll cant sway, and aim-in settle follow real rotational inertia, top-heavy inverted-pendulum torque, below-bore keel stability, and rail clutter.
- **Live CoM Depletion**: Firing down a heavy drum or LMG belt box continuously recalculates 3D CoM, cantilever torque, and live ADS hold drain without stutters, and moves the gold CoM marker live in Main-Camera X-Ray.
- **Torque-Based Arm Stamina & Dynamic Firing Drain**: Standing ADS hold time follows a Rohmert endurance curve driven by real cantilever torque (`~20 s` at Strength 0 / `~30-35 s` at mid Strength for a loaded PKM, `~55 s` for a standard M4A1) while keeping native Strength skill, stims, crouch/prone/mount/bipod, and arm injuries working natively. Firing adds tunable dynamic stamina drain per shot down to a soft floor so prolonged heavy sprays exhaust your arms naturally.
- **Directional Walk-and-Shoot Drag**: Heavy recoil impulses push back against forward walking velocity proportionally to momentum, while walking backward shifts balance rearward and kicks harder than stepping into the shot.

### 3. Unified Two-Arm PMC Biomechanics & Rigid Live IK
- Computes left support-arm and right firing-arm elbow geometry from real PMC body proportions across right-shoulder ADS, hip-fire, and left-shoulder swaps.
- Latches live left and right palm centers directly from the PMC's unscaled `HandsHierarchy` skeleton in raid/Hideout so non-standard grips (over-barrel carry handles, AK magwell holds, PKM handholds, WeaponCustomizer slides) feed directly into real-time torque, leverage, and elbow comfort.

### 4. Canted Sight & Q/E Lean Roll Coupling
- Reads live canted optic rotation (`45 deg` canted red dots) and Q/E lean roll (`SmoothedTilt * PossibleTilt`) every tick.
- Rotates bore-plane pitch/yaw recoil torques into the canted receiver plane and rotates world-horizon camera climb cleanly into your leaned horizon without any feedback loop from transient elastic roll chatter.

### 5. In-Game Weapon Inspector, 2D Spray Preview & 3D Physics X-Ray
- **Unified Weapon Inspector & Mod Cards**: Replaces or supplements flat vanilla recoil bars with PAR Vertical/Horizontal recoil, Kick Energy, Muzzle Flip, Standing Balance Torque, ADS Hold Time, Shoulder Lock, and Hand Control bars with plain-English hover tooltips and live green/red part comparison diffs.
- **Docked 2D Spray Preview**: Shows simulated 10-round auto (or semi/bolt) dispersion plots right inside Weapon Modding and Edit Preset, updating live as you swap attachments or drag parts with WeaponCustomizer.
- **Interactive 3D Physics X-Ray Rig (`Alt+F9` or preview pill)**: Works both in Inspect / Weapon Modding / Edit Preset previews and live on the **Main Camera** in Hideout/raid:
  - **Compact Everyday Mode** (ON by default) keeps callout tags short and hides noisy per-part weight labels; click **Full** on the X-Ray bar anytime for deep engineering numbers.
  - **Clickable Layer Filters** (`Bore`, `Forces`, `BCG`, `CoM`, `Parts`, `Hands`, `Guides`, `Anim`, `Full`) and **`-` / `+` UI & Text Scale** (`0.6x` to `1.8x`) right on the preview overlay (and mirrored in F12), with static non-animated X-Ray by default, clean segmented bullet/gas/mitigation bars, decoupled `Hands` vs `Guides`, and the Inspector toggle pill hidden by default so it never covers item weight.
  - **3D Optimal Hand & Stock-LOP Guides**: Green `[=== OPT ===]` support-hand elbow zone + red `MAX` 180-degree reach cap along the forend, plus green `[=== LOP ===]` stock bracket along the rear axis.
  - **Smart Anti-Overlap & HUD Safe Zones**: Automatically separates colliding callouts vertically and keeps Main-Camera tags off your bottom-left health HUD, bottom-right ammo counter, and bottom legend strip.

### 6. Physics Inspector & Live Recoil Visualizer (`Alt+F8`)
Press **Alt+F8** (rebindable in F12) in Hideout or raid to inspect live build stats, side-by-side **LAST** vs **Prev** burst A/B telemetry, and the live **2D XY Recoil & Compensation Scope** plotting Raw Recoil (orange), Actual Compensated Aim (cyan), Green Mouse pull-down/side counter-strokes, Purple Assist vectors, Yellow gun/camera split, and live Skill/Posture multipliers.

### 7. Extensible Modder Override System (`overrides/*.jsonc`)
All built-in weapon archetypes, custom caliber rules, and part classification overrides live in clean JSON-with-comments files inside `BepInEx/plugins/ODT-PhysicallyAccurateRecoil/overrides/`. Third-party weapon and mod authors can drop their own `*.jsonc` or `*.json` file into `overrides/` (loaded alphabetically on top of `00-base.jsonc`) with zero code changes or file conflicts. See `overrides/README.txt` for the schema.

---

## Installation & Quick Start

1. Download the release ZIP and extract it into your SPT 4.1.x root folder (next to `EscapeFromTushonka.exe`) so you end up with `BepInEx/plugins/ODT-PhysicallyAccurateRecoil/` containing `ODT-PhysicallyAccurateRecoil.dll`, `ODT-PhysicallyAccurateRecoil.Core.dll`, and the `overrides/` folder.
2. Launch the game and inspect any rifle or hop into the **Hideout Shooting Range** (recommended for your first test).
3. Click the **X-Ray** pill in Weapon Modding / Inspect (or press **Alt+F9**) to inspect your 3D balance and optimal hand/LOP brackets, and press **Alt+F8** on the range to open the Physics Inspector & Live Recoil Visualizer.
4. Press **F12** to switch presets, toggle **Enable Mod** live against the base game, adjust UI/X-Ray options, enable optional RPG skills, or expand **Advanced settings** to tune every multiplier and curve.

---

## F12 Settings Overview

- **01. General**: `Enable Mod`, `Control Preset`, `Part Stat Influence`, `Show Physics Debug HUD`, `Show Recoil Visualizer in HUD`, `Debug HUD Toggle Hotkey` (`Alt+F8`), and one-click `Reset All PAR Settings to Defaults`.
- **02. Game Assists (Uncoupled)**: `Auto-Recovery`, `In-Burst Auto-Compensation`, `Camera Climb Transfer`, `Compensation-Aware Mouse Control`.
- **03. Handling, Stamina & Movement**: `Enable Physics Handling & 3D Sway`, `Handling Inertia Scale (ADS Speed)`, `3D Mass Swing & Roll Sway Scale`, `Enable Physics Arm Stamina`, `ADS Holding Stamina Scale`, `Dynamic Firing Stamina Drain`, `Firing Stamina Soft Floor` *(Advanced)*, `Recoil Counters Forward Walk`, `Recoil Forward-Walk Drag Scale`.
- **04. Operator & Skills**: `Enable RecoilControl Skill`, `Enable Weapon Skill`, `Torso Compliance`, `Disable Vanilla Laser Hipfire Magic`.
- **05. In-Game Weapon UI & X-Ray**: `Rework Weapon Inspector & Modding UI`, `Recoil Bar Format`, `Show Expanded Physics Bars`, `Show Modding 2D Spray Preview`, `Show Attachment PAR Roles`, `Show 3D Physics X-Ray Overlay`, `Show 3D X-Ray on Main Camera (FPS)`, `Show 3D X-Ray Button in Inspector`, `3D Physics X-Ray Toggle Hotkey` (`Alt+F9`), `X-Ray UI & Text Scale`, `X-Ray Compact Mode (Everyday)`, `X-Ray Animate BCG Stroke`, `X-Ray Layer: Bore Axis Guide`, `X-Ray Show Optimal Hand & LOP Guides`, and individual layer toggles (`Muzzle Forces`, `Bolt Carrier (BCG)`, `3D Center of Mass`, `Part Mass Bubbles`, `Hands & Shoulder Lever`).
- **06. Advanced Multipliers** *(Advanced)*: Orthogonal physics dials (`Global Recoil`, `Vertical Climb`, `Horizontal Yaw`, `Rearward Kickback (Z)`, `Camera Punch (Cheek Shock)`, `Bolt Carrier (Stage 2/3)`, `Muzzle Brake Efficiency`, `Suppressor Backpressure`, `Stock Coupling`, `Foregrip & Support-Hand Leverage`, `3D Grip Pose Specialization`, `WeaponCustomizer Position Influence`, `Horizontal Random Scatter`, `Shoulder Lateral Drift`, `Standing Balance, CoM & Rail Clutter`, `Support-Arm Elbow & Reach Biomechanics`, `Stance Bonus`, `Point-Fire (Hip-Fire) Penalty`, `Movement Recoil Penalty`).
- **08. Diagnostics** *(Advanced)*: `Debug HUD X Position`, `Debug HUD Y Position`, and `Verbose Synthesis Logging` (also enables raw SI and live rig telemetry lines at the bottom of the Alt+F8 HUD).

---

## Compatibility & Safety

- **Recommended / Compatible**: Works seamlessly with **ODT-EngineFixes** (smooth 144+ FPS viewmodel interpolation works out of the box), **Tyfon's WeaponCustomizer** (automatic soft integration), **FOVFix**, **ItemPropertyBackport**, and third-party weapon/ammo packs (`WTT-Armory`, `WTT-ContentBackport`, etc.).
- **FIKA 4.x Co-op & Headless**: Compatible out of the box with no companion plugin required (safe across Host, Peer, Spectator, FreeCam, Map Transit, Reconnect, and mixed lobbies; default hotkeys use `Alt+F8` / `Alt+F9` so they never collide with FIKA's `F8` extract or `F9` FreeCam keys). On FIKA Headless clients the plugin stays automatically dormant with 0 patches installed, so you do not need to install it there; if your FIKA server enforces client mod whitelisting, add `"com.odt.physicallyaccuraterecoil"` to `client.mods.optional` (or `required`) and keep matching builds across players.
- **Avoid stacking other recoil overhauls**: Do not run another mod's recoil overhaul module (such as Realism's recoil module) alongside Physically Accurate Recoil. The plugin logs a warning on startup if it detects another recoil-modifying plugin.
- **Automatic vanilla bypasses**: Stationary HMGs, underbarrel and standalone grenade launchers, signal flare pistols, rocket launchers, and toy guns automatically bypass to vanilla.
- **Fail-safe protection**: All simulation math is NaN/Inf-guarded, and if any unexpected runtime error ever occurs repeatedly, the plugin cleanly restores vanilla recoil and latches itself off until your next weapon equip or raid.

---

## Current Status (Brutally Honest)

Physically Accurate Recoil is in **active beta (`0.3.0`)**. The core 240 Hz rigid-body simulation, 3D mass/inertia rig, two-arm posture solver, and safety fail-safes are stable and heavily tested, **but** this is not a finished, set-and-forget 1.0 release yet. Here is where things actually stand:

- **Built and tuned primarily on one modded SPT 4.1.7 install**: Hundreds of vanilla and popular modded weapons (`WTT-Armory`, `WTT-ContentBackport`, etc.) have been audited and live-tested, and built-in data guards catch the worst broken mod stats automatically. Even so, exotic third-party weapons, unusual custom 3D meshes, or extreme cursed builds can still surface quirks until reported or given an entry in `overrides/*.jsonc`.
- **In-game X-Ray and Inspector UI still have rough edges**: The 3D Physics X-Ray overlay works well for fitting grips/stocks and inspecting balance, but it can still draw on top of attachment dropdown menus in Weapon Modding / Edit Preset and gets confused if you open multiple Weapon Inspector windows at once. Treat it as a functional engineering overlay rather than polished AAA UI.
- **FIKA 4.x support is statically audited, not battle-tested in long co-op campaigns**: Headless early-exit, Spectator/FreeCam gating, lifecycle cleanup, and non-conflicting default hotkeys (`Alt+F8` / `Alt+F9`) are implemented against FIKA 4.x, but live multi-player co-op testing across mixed lobbies is still light.
- **Known base-game blind spots PAR does not fix yet**:
  - **Weapon mounting (V-mount)** still leans on the base game's overly generous mounted state, which makes resting a bare gun on a ledge (especially with "mount anywhere" mods) feel far too flat.
  - **Flash hiders and forward blast shrouds** do not yet overhaul the base game's muzzle-flash/smoke visuals, and **supersonic rounds through suppressors** still use vanilla stealth acoustics.
  - **Barrel/suppressor heat curves**, **double-action vs single-action trigger pull**, and **exterior ballistics** (bullet flight speed, drop, MOA, penetration) are untouched - PAR owns recoil, 3D handling, and arm stamina only.
- **Muscle-memory shock by design**: Default **Pure Physics (CS)** mode turns off all invisible auto-compensation and auto-recovery. If you expect the base game to pull full-auto sprays down for you, the first few magazines will feel brutal until you either pull down manually or switch to **Hybrid** in F12.
- **Overlay overhead**: The 240 Hz physics loop itself is negligible in raid, but keeping the Main-Camera 3D X-Ray (`Alt+F9`) or the live `Alt+F8` HUD open all raid adds IMGUI rendering overhead - use them on the Hideout range or for quick checks, not as permanent HUD clutter.

---

## Potential Roadmap

Everything below is exploratory and subject to change based on testing and feedback, with no ETAs or promises.

### Core Physics & Biomechanics
- **Internal shoulder-brace stamina**: A fast-recovering shoulder fatigue reserve (optionally scaled by Strength) separate from arm-holding stamina - short controlled bursts stay identical to now, while long high-energy magdumps progressively soften shoulder bracing and loosen control.
- **3D-mesh precalculated muzzle gas solver**: Offline port-geometry and gas-deflection tables computed directly from 3D muzzle models, capturing real downward top-port push, asymmetric slant brakes, and measured suppressor chamber volume rather than category estimates.
- **Total thermal mechanics overhaul**: Live barrel, chamber, and suppressor heat driven by round energy, barrel profile, and baffled vs flow-through cans, feeding gas expansion, bolt speed, cooling curves, and heat mirage.
- **V-mount (weapon mounting) overhaul**: Surface- and support-aware mounting physics distinguishing bare ledge/wall rests from loaded bipods and braced prone so mounting stops turning every gun into a zero-recoil laser.
- **Double-action vs single-action triggers**: Heavier pre-break trigger disturbance on double-action revolvers and DA/SA first shots vs crisp single-action breaks.
- **Per-model buttpad differentiation & optional Full Realism mode**: Distinct cushioning, softness, and length-of-pull differences between specific buttpad models, plus an optional pure-realism profile that strips remaining base-game stat quirks.

### Attachments, Audio & Handling Utility
- **Expanded Ergonomics utility**: Modest, realistic ergo scaling for reload speed, magazine/chamber checks, malfunction clears, tactical leaning, and sprint-to-fire recovery so high-ergo builds pay off beyond ADS comfort.
- **Blast shroud & flash-hider rework**: Investigate and hook base-game muzzle flash and smoke scaling so flash hiders and forward blast shrouds earn genuine sight-picture and CQB concussion niches.
- **Suppression & supersonic crack overhaul**: Authentic supersonic ballistic cracks through suppressors so genuinely subsonic rounds (`9x39`, `.300 BLK` subsonic, `.45 ACP`, subsonic `9x19`) gain a real stealth advantage.

### UI, X-Ray & Ecosystem
- **X-Ray UI polish**: Fix modding dropdown layering and multi-window Weapon Inspector ownership, add a stance/posture switcher to the docked 2D Spray Preview, and add optional X-Ray auto-fade while zoomed into PiP optics.
- **WebGL visualizer polish**: Add live interactive stock-length and foregrip-position sliders, more showcase builds, and hosted browser access via GitHub Pages.
- **Third-party Stances mod compatibility**: Sync custom posture heights and tactical ready states cleanly with stance mods.
- **True Ballistics overhaul (far future)**: Long-term vision extending the same first-principles approach to real barrel-driven muzzle velocity, exterior flight drag/drop, energy falloff, and cartridge parity.

---

## Documentation & Building From Source

- [docs/IMPLEMENTATION.md](docs/IMPLEMENTATION.md): Plain-language technical breakdown of every system, physics calculation, Harmony hook, and design choice.
- [docs/BALLISTICS_AND_DATA_NOTES.md](docs/BALLISTICS_AND_DATA_NOTES.md): Full catalog of condition-gated database guards, intentional game-sync disparities, and SPT 5 porting/audit instructions.
- [Interactive 3D Browser Demo](https://odt1.github.io/SPT-PhysicallyAccurateRecoil/visualizer.html) ([docs/visualizer.html](docs/visualizer.html)): Standalone interactive 3D WebGL comparison visualizer (run live in your browser or open locally to compare PAR vs base-game recoil side by side).

To build from source, you need the **.NET 10 SDK** and an **SPT 4.1.7+** install. Everything else the build needs is included in this repository (pass `-p:SptPath="D:\Games\SPT"`, set `SPT_PATH`, or copy `Spt.User.props.example` to `Spt.User.props` if your install is not in `C:\Games\SPT`):

```powershell
# Run the full physics, biomechanics, classifier, and live Harmony verification suite
dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj

# Run strict mathematical & physical regression invariants
dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj -- --audit-invariants --strict

# Audit the full canonical + vanilla arsenal physics calibration matrix
dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj -- --audit-physics

# Audit all items in an SPT items.json database offline
dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj -- --audit-db "<path-to-items.json>"

# Audit all installed third-party server mods (add --strict to fail on unresolved fallbacks)
dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj -- --audit-mods "<path-to-SPT_Runtime\user\mods>"

# Build and deploy client plugin (add -p:SptDeploy=false if the game is running)
dotnet build Client\PhysicallyAccurateRecoil.Client.csproj

# Build Release, run tests, and package dist/ODT-PhysicallyAccurateRecoil-<ver>.zip
pwsh tools\package.ps1
```

## License

Apache-2.0 (see [LICENSE](LICENSE) and [NOTICE](NOTICE)).
