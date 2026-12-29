# Physically Accurate Recoil

Replaces the base game's flat-percentage recoil stats, invisible auto-compensation, and arbitrary ergonomics/stamina formulas with a real-time 240 Hz 3D firearm physics and biomechanics simulation for SPT 4.1.x (`EscapeFromTushonka.exe`).

Instead of guns climbing on arbitrary stat curves and magically pulling themselves back down mid-spray, recoil, handling, sway, arm stamina, and stance control now come from actual physics: bullet weight, muzzle velocity, propellant gas, live gun mass, true 3D Center of Mass and rotational inertia, operating mechanism, muzzle gas redirection, stock geometry, two-arm PMC posture, canted sights and lean angles, and live ammo depletion. When your gun kicks up, **you** pull the mouse down to bring it back on target.

---

## The Short Version

- **Real 3-stage gun physics**: Every shot simulates bullet + propellant gas kick, the reciprocating bolt carrier slamming rearward, and the bolt returning into battery at 240 Hz. A piston AK, a DI AR-15, a roller-delayed MP5, a downward-bolt Vector, a balanced-action rifle, a straight-blowback SMG, and a single-stage bolt-action sniper all feel mechanically distinct.
- **True 3D Center of Mass, handling & live ammo depletion**: Every mounted attachment is measured in 3D space around your bore axis and buttpad. Heavy front ends increase pitch/yaw inertia and cantilever arm torque; tall stacked optics become genuinely top-heavy and wobbly in roll; low-slung magazines and underbarrels act like a stabilizing keel; asymmetric side-rail loads pull yaw and twist roll; and emptying a heavy 100-round belt box or drum live shifts your 3D CoM and lightens ADS hold drain shot by shot.
- **Unified Two-Arm PMC Biomechanics**: Models both your left support arm and right firing arm from real PMC skeleton measurements across standing, crouch, prone, mounted, bipod, hip-fire, and left-shoulder swaps. Foregrip distance, stock Length of Pull (LOP), pistol grip ergonomics, and `WeaponCustomizer` slides place your arms into real tucked, optimal, or overextended elbow zones instead of acting as flat stat sticks.
- **Canted sights & Q/E lean roll coupling**: Aiming through a 45-degree canted red dot or leaning left/right (including prone side-rolls) rotates recoil forces cleanly into your canted receiver and leaned horizon plane.
- **Torque-based arm stamina & directional walk-and-shoot**: Standing ADS stamina drain scales from your gun's real gravity cantilever torque (anchored around ~20 s standing ADS at Strength 0, ~30-35 s at mid Strength for a loaded PKM, and ~55 s for an M4A1) plus optional dynamic firing drain per shot. Firing a heavy rifle while walking forward creates genuine rearward recoil drag, while walking backward kicks harder than bracing forward.
- **Gas-only muzzle devices, blast diffusers & no laser magic**: Muzzle brakes and compensators redirect propellant gas (huge effect on high-pressure 5.56 / 7.62 / .338 rifles, tiny effect on subsonic 9x39 / .45 ACP). Clamping a forward blast diffuser (Lantac BMD, Ferfrans CRD, SureFire Warden) over a brake trades most of the brake's gas cut for softer blast shock. Switching on a laser pointer no longer grants magical hip-fire recoil reduction.
- **Tunable realism + gameplay parity**: Real physics drives the core simulation, while a tunable **Part Stat Influence** slider (0% Pure Sim, 100% balanced default, 150% strong progression) lets foregrip styles (Vertical / Hybrid / Angled / 45-deg / Enclosed), stocks, handguards, pistol grips, rubber buttpads, enhanced buffer tubes, and upper receivers all keep meaningful build diversity.
- **In-game Weapon Inspector UI, 2D Spray Preview & 3D Physics X-Ray**: The item Inspector, Weapon Modding, and Edit Preset screens display live PAR physics bars, plain-English attachment role cards, a live 2D spray pattern preview, and an interactive **3D Physics X-Ray Rig** (available in preview screens and live on the Main Camera) with clickable layer filters, Compact/Full mode, UI scaling, and green 3D optimal support-reach and stock-LOP brackets.
- **Pure manual control by default**: Ships in **Pure Physics (CS)** mode (0% auto-recovery, 0% in-burst auto-comp, 100% raw camera climb, RPG recoil skills OFF) so guns behave predictably from Level 1 to Level 51. Prefer some help? Switch presets live in F12 to **Hybrid** or **Classic Assist**, backed by **Compensation-Aware** mouse control so pulling down never causes post-burst floor dives.
- **Local player only & safe by design**: AI bots stay untouched on vanilla recoil. Toggle the mod on/off live in F12 in the Hideout to compare directly against the base game at any time.

---

## How It Differs From the Base Game

| Area | Base Game | Physically Accurate Recoil |
| --- | --- | --- |
| **Where recoil comes from** | Hidden weapon stats (`RecoilForceUp` / `Back`), dispersion curves, and additive `-Recoil%` part stacking. | Real bullet + propellant gas momentum, live 3D weight distribution, rotational inertia tensor, bore-to-shoulder lever arm, and 3-stage bolt cycle. |
| **Full-auto sprays** | Automatic in-burst stabilization and post-burst auto-recovery pull your aim back down for you. | 100% manual mouse pull-down by default (**Pure Physics (CS)**), with optional **Hybrid** and **Classic Assist** presets if you want help. |
| **Ergonomics, sway & arm stamina** | Flat ergonomics sum and fixed weight-based ADS drain; towering optics stacks feel identical to low red dots. | Real 3D inertia handling speed, top-heavy vs keel roll sway, rail clutter penalty, cantilever gravity torque arm stamina, and per-shot dynamic firing drain. |
| **Foregrips, stocks & WeaponCustomizer** | Pure stat sticks; moving parts in WeaponCustomizer is cosmetic. | Continuous 3D foregrip pose analysis (Vertical / Hybrid / Angled / 45-deg / Enclosed), real PMC left/right elbow biomechanics, stock LOP fit, and live WeaponCustomizer geometry updates. |
| **Muzzle brakes, comps & cans** | Flat `-Recoil%` reduction regardless of ammo speed or gas pressure. | Gas-only redirection: strong on supersonic rifles, minimal on subsonic rounds; baffled vs flow-through cans; outer blast diffusers attenuate inner brakes; pure flash hiders cut flash, not kick. |
| **Canted sights, lean & lasers** | Canted sights and leans barely couple recoil planes; turning on a laser magically shrinks hip-fire recoil; stacking flashlights reduces recoil. | True canted receiver and lean roll coupling; disabling laser hip-fire magic; rail clutter and off-axis mass penalize stacking lights/lasers instead of buffing recoil. |
| **Weapon Inspector & Modding** | Flat Vertical/Horizontal Recoil bars that do not show how parts actually behave. | Live PAR recoil, flip, handling, hold-time, and control bars with plain-English hover tooltips, docked 2D spray preview, and interactive 3D Physics X-Ray with optimal hand/LOP guides. |
| **RPG Skills** | Always active, making Level 51 guns behave completely differently from Level 1. | **OFF by default** for consistent gunplay (neutral trained-operator baseline); toggle RecoilControl and Weapon Class skills on live in F12 anytime. |
| **Frame rate & FOV** | Sensitive to game tick rate and viewmodel FOV scaling. | 240 Hz FPS-invariant physics substeps with automatic FOV-normalized rearward kickback. |

---

## How to Build Guns, What to Look Out For & Gameplay FAQ

### How to Build Guns Now
Open any gun in the **Inspector**, **Weapon Modding**, or **Edit Preset** screen - PAR replaces the old flat recoil readout with live physics bars, plain-English attachment role summaries, a docked **2D Spray Preview**, and the **3D Physics X-Ray Rig** (toggleable with the on-screen pill or `F9`).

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
- **What happened to my Recoil Control and Weapon skills?** Both RPG skill toggles default to **OFF** so guns behave consistently from Level 1 to Level 51. You can turn **Enable RecoilControl Skill** and **Enable Weapon Skill** ON live in F12 at any time and watch their exact multipliers on the F8 HUD.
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
- **Interactive 3D Physics X-Ray Rig (`F9` or preview pill)**: Works both in Inspect / Weapon Modding / Edit Preset previews and live on the **Main Camera** in Hideout/raid:
  - **Compact Everyday Mode** (ON by default) keeps callout tags short and hides noisy per-part weight labels; click **Full** on the X-Ray bar anytime for deep engineering numbers.
  - **Clickable Layer Filters** (`Bore`, `Forces`, `BCG`, `CoM`, `Parts`, `Hands`, `Guides`, `Anim`, `Full`) and **`-` / `+` UI & Text Scale** (`0.6x` to `1.8x`) right on the preview overlay (and mirrored in F12), with static non-animated X-Ray by default, clean segmented bullet/gas/mitigation bars, decoupled `Hands` vs `Guides`, and the Inspector toggle pill hidden by default so it never covers item weight.
  - **3D Optimal Hand & Stock-LOP Guides**: Green `[=== OPT ===]` support-hand elbow zone + red `MAX` 180-degree reach cap along the forend, plus green `[=== LOP ===]` stock bracket along the rear axis.
  - **Smart Anti-Overlap & HUD Safe Zones**: Automatically separates colliding callouts vertically and keeps Main-Camera tags off your bottom-left health HUD, bottom-right ammo counter, and bottom legend strip.

### 6. F8 Physics Inspector & Live Recoil Visualizer
Press **F8** (rebindable in F12) in Hideout or raid to inspect live build stats, side-by-side **LAST** vs **Prev** burst A/B telemetry, and the live **2D XY Recoil & Compensation Scope** plotting Raw Recoil (orange), Actual Compensated Aim (cyan), Green Mouse pull-down/side counter-strokes, Purple Assist vectors, Yellow gun/camera split, and live Skill/Posture multipliers.

### 7. Extensible Modder Override System (`overrides/*.jsonc`)
All built-in weapon archetypes, custom caliber rules, and part classification overrides live in clean JSON-with-comments files inside `BepInEx/plugins/ODT-PhysicallyAccurateRecoil/overrides/`. Third-party weapon and mod authors can drop their own `*.jsonc` or `*.json` file into `overrides/` (loaded alphabetically on top of `00-base.jsonc`) with zero code changes or file conflicts. See `overrides/README.txt` for the schema.

---

## Installation & Quick Start

1. Download the release ZIP and extract it into your SPT 4.1.x root folder (next to `EscapeFromTushonka.exe`) so you end up with `BepInEx/plugins/ODT-PhysicallyAccurateRecoil/` containing `ODT-PhysicallyAccurateRecoil.dll`, `ODT-PhysicallyAccurateRecoil.Core.dll`, and the `overrides/` folder.
2. Launch the game and inspect any rifle or hop into the **Hideout Shooting Range** (recommended for your first test).
3. Click the **X-Ray** pill in Weapon Modding / Inspect (or press **F9**) to inspect your 3D balance and optimal hand/LOP brackets, and press **F8** on the range to open the Physics Inspector & Live Recoil Visualizer.
4. Press **F12** to switch presets, toggle **Enable Mod** live against the base game, adjust UI/X-Ray options, enable optional RPG skills, or expand **Advanced settings** to tune every multiplier and curve.

---

## F12 Settings Overview

- **01. General**: `Enable Mod`, `Control Preset`, `Part Stat Influence`, `Show Physics Debug HUD`, `Show Recoil Visualizer in HUD`, `Debug HUD Toggle Hotkey` (`F8`), and one-click `Reset All PAR Settings to Defaults`.
- **02. Game Assists (Uncoupled)**: `Auto-Recovery`, `In-Burst Auto-Compensation`, `Camera Climb Transfer`, `Compensation-Aware Mouse Control`.
- **03. Handling, Stamina & Movement**: `Enable Physics Handling & 3D Sway`, `Handling Inertia Scale (ADS Speed)`, `3D Mass Swing & Roll Sway Scale`, `Enable Physics Arm Stamina`, `ADS Holding Stamina Scale`, `Dynamic Firing Stamina Drain`, `Firing Stamina Soft Floor` *(Advanced)*, `Recoil Counters Forward Walk`, `Recoil Forward-Walk Drag Scale`.
- **04. Operator & Skills**: `Enable RecoilControl Skill`, `Enable Weapon Skill`, `Torso Compliance`, `Disable Vanilla Laser Hipfire Magic`.
- **05. In-Game Weapon UI & X-Ray**: `Rework Weapon Inspector & Modding UI`, `Recoil Bar Format`, `Show Expanded Physics Bars`, `Show Modding 2D Spray Preview`, `Show Attachment PAR Roles`, `Show 3D Physics X-Ray Overlay`, `Show 3D X-Ray on Main Camera (FPS)`, `Show 3D X-Ray Button in Inspector`, `3D Physics X-Ray Toggle Hotkey` (`F9`), `X-Ray UI & Text Scale`, `X-Ray Compact Mode (Everyday)`, `X-Ray Animate BCG Stroke`, `X-Ray Layer: Bore Axis Guide`, `X-Ray Show Optimal Hand & LOP Guides`, and individual layer toggles (`Muzzle Forces`, `Bolt Carrier (BCG)`, `3D Center of Mass`, `Part Mass Bubbles`, `Hands & Shoulder Lever`).
- **06. Advanced Multipliers** *(Advanced)*: Orthogonal physics dials (`Global Recoil`, `Vertical Climb`, `Horizontal Yaw`, `Rearward Kickback (Z)`, `Camera Punch (Cheek Shock)`, `Bolt Carrier (Stage 2/3)`, `Muzzle Brake Efficiency`, `Suppressor Backpressure`, `Stock Coupling`, `Foregrip & Support-Hand Leverage`, `3D Grip Pose Specialization`, `WeaponCustomizer Position Influence`, `Horizontal Random Scatter`, `Shoulder Lateral Drift`, `Standing Balance, CoM & Rail Clutter`, `Support-Arm Elbow & Reach Biomechanics`, `Stance Bonus`, `Point-Fire (Hip-Fire) Penalty`, `Movement Recoil Penalty`).
- **08. Diagnostics** *(Advanced)*: `Debug HUD X Position`, `Debug HUD Y Position`, and `Verbose Synthesis Logging` (also enables raw SI and live rig telemetry lines at the bottom of the F8 HUD).

---

## Compatibility & Safety

- **Recommended / Compatible**: Works seamlessly with **ODT-EngineFixes** (smooth 144+ FPS viewmodel interpolation works out of the box), **Tyfon's WeaponCustomizer** (automatic soft integration), **FOVFix**, **ItemPropertyBackport**, and third-party weapon/ammo packs (`WTT-Armory`, `WTT-ContentBackport`, etc.).
- **Avoid stacking other recoil overhauls**: Do not run another mod's recoil overhaul module (such as Realism's recoil module) alongside Physically Accurate Recoil. The plugin logs a warning on startup if it detects another recoil-modifying plugin.
- **Automatic vanilla bypasses**: Stationary HMGs, underbarrel and standalone grenade launchers, signal flare pistols, rocket launchers, and toy guns automatically bypass to vanilla.
- **Fail-safe protection**: All simulation math is NaN/Inf-guarded, and if any unexpected runtime error ever occurs repeatedly, the plugin cleanly restores vanilla recoil and latches itself off until your next weapon equip or raid.

---

## Documentation, Backlog & Building From Source

- [docs/IMPLEMENTATION.md](docs/IMPLEMENTATION.md): Plain-language technical breakdown of every system, physics calculation, Harmony hook, and design choice.
- [docs/BALLISTICS_AND_DATA_NOTES.md](docs/BALLISTICS_AND_DATA_NOTES.md): Full catalog of condition-gated database guards, intentional game-sync disparities, and SPT 5 porting/audit instructions.
- [docs/TODO.md](docs/TODO.md): Planned roadmap and backlog items (Thermal Overhaul, Modding Stance Switcher, PiP X-Ray Auto-Fade, WebGL Visualizer Polish).
- [docs/visualizer.html](docs/visualizer.html): Standalone interactive 3D WebGL comparison visualizer (open directly in any browser to compare PAR vs base-game recoil side by side).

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
