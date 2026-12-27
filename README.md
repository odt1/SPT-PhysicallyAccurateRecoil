# Physically Accurate Recoil

Replaces the base game's flat-percentage recoil stats and invisible auto-compensation with a real-time 240 Hz firearm physics simulation for SPT 4.1.x (`EscapeFromTushonka.exe`).

Instead of guns climbing on arbitrary stat curves and magically pulling themselves back down mid-spray, recoil now comes from actual physics: bullet weight, muzzle velocity, propellant gas, gun mass, weight distribution, operating mechanism, muzzle gas redirection, stock anchor, grip reach, and how you are standing. When your gun kicks up, **you** pull the mouse down to bring it back on target.

---

## The Short Version

- **Real 3-stage gun physics**: Every shot simulates bullet + propellant gas kick, the reciprocating bolt carrier slamming rearward, and the bolt returning into battery. A piston AK, a DI AR-15, a roller-delayed MP5, a downward-bolt Vector, a balanced-action rifle, a straight-blowback SMG, and a bolt-action sniper all feel mechanically distinct.
- **Mass & inertia actually matter**: Heavy barrels, loaded drums, and suppressors genuinely make a rifle climb less instead of relying on fake `-Recoil%` stacking. Meta builds feel noticeably better without ever turning into zero-recoil laser beams.
- **Gas-only muzzle devices + blast diffusers**: Muzzle brakes and compensators redirect propellant gas (huge effect on high-pressure 5.56 / 7.62 / .338 rifles, tiny effect on subsonic 9x39 / .45 ACP). Clamping a forward blast diffuser (Lantac BMD, Ferfrans CRD, SureFire Warden) over a brake trades most of the brake's gas cut for softer side blast and extra muzzle weight.
- **Real 3D gun geometry & WeaponCustomizer physics**: Measures your actual equipped gun prefab in 3D space. If you use **Tyfon's WeaponCustomizer**, sliding a foregrip farther forward increases leverage, extending a stock shifts rotational inertia, and raising a stock comb lowers the bore-to-shoulder lever arm (with sensible anti-exploit clamps).
- **Pure manual control by default**: Ships in **Pure Physics (CS)** mode (0% auto-recovery, 0% in-burst auto-comp, 100% raw camera climb, RPG recoil skills OFF) so guns behave predictably from Level 1 to Level 51. Prefer some help? Switch presets live in F12 to **Hybrid** or **Classic Assist**, backed by **Compensation-Aware** mouse control so pulling down never causes post-burst floor dives.
- **Built-in F8 Physics Inspector & Live Recoil Visualizer**: Press **F8** in the Hideout or in raid to inspect your build's kick energy, muzzle flip, shoulder lock, hand control, attachment breakdown, and a live 2D XY recoil scope that plots raw recoil vs your actual compensated aim, your mouse pull-down and side counter-strokes, active assists, and live skill/stance multipliers.
- **Local player only & safe by design**: AI bots stay untouched on vanilla recoil. Toggle the mod on/off live in F12 in the Hideout to compare directly against the base game at any time.

---

## How It Differs From the Base Game

| Area | Base Game | Physically Accurate Recoil |
| --- | --- | --- |
| **Where recoil comes from** | Hidden weapon stats (`RecoilForceUp` / `Back`), dispersion curves, and additive `-Recoil%` part stacking. | Real bullet + propellant gas momentum, gun weight, rotational inertia tensor, bore-to-shoulder lever arm, and 3-stage bolt cycle. |
| **Full-auto sprays** | Automatic in-burst stabilization and post-burst auto-recovery pull your aim back down for you. | 100% manual mouse pull-down by default (**Pure Physics (CS)**), with optional **Hybrid** and **Classic Assist** presets if you want help. |
| **Muzzle brakes & comps** | Flat `-Recoil%` reduction regardless of ammo speed or gas pressure. | Gas-only redirection: strong on supersonic rifles, minimal on subsonic rounds; pure flash hiders cut flash, not kick. |
| **Suppressors & blast diffusers** | Generic `-Recoil%` stat bonus. | Baffled cans trap more gas (higher bolt snap / backpressure), flow-through cans cycle cleaner with less gas cut, and forward blast diffusers (BMD / CRD / Warden) attenuate inner brakes while cutting side blast. |
| **Stocks, bullpups & handguns** | Flat stat modifiers across all weapon classes. | Shoulder-pocket lock vs unstocked push-pull vs handgun wrist pivot; drop-comb vs inline bore axis; realistic bullpup weight distribution; clip-on pistol stocks genuinely anchor the gun. |
| **Foregrips & WeaponCustomizer** | Pure stat sticks; moving parts in WeaponCustomizer is cosmetic. | Measures real 3D hand-to-hand reach and stock comb/length deltas, so physical part placement changes recoil control live. |
| **RPG Skills** | Always active, making Level 51 guns behave completely differently from Level 1. | **OFF by default** for consistent gunplay (neutral trained-operator baseline); toggle RecoilControl and Weapon Class skills on live in F12 anytime. |
| **Frame rate & FOV** | Sensitive to game tick rate and viewmodel FOV scaling. | 240 Hz FPS-invariant physics substeps with automatic FOV-normalized rearward kickback. |

---

## How to Build Guns, What to Look Out For & Gameplay FAQ

### How to Build Guns Now
Forget staring at the inventory screen's Vertical/Horizontal Recoil numbers - those are the base game's flat percentages and no longer drive your gun. Open the **F8 Physics Inspector** in the Hideout instead and watch **Kick Energy**, **Muzzle Flip**, **Shoulder Lock**, and **Hand Control** as you swap parts.

- **Match your muzzle device to your caliber**:
  - **High-pressure supersonic rifles** (`5.56`, `5.45`, `7.62x39`, `7.62x51`, `6.8x51`, `.338`): A real multi-chamber **muzzle brake** (DTK-1, DGN762B, JP Tactical, GK-02, etc.) gives the biggest recoil cut (~25-40% total impulse) at the cost of louder, punchier blast shock.
  - **Compensators** trade a little rearward gas reduction for downward push at the muzzle to flatten vertical flip (factory ported pistol barrels like G17/G18C comp also count as compensators).
  - **Suppressors** tame recoil through both gas trapping and added front-end weight. **Baffled cans** cut more kick but add bolt backpressure (snappier bolt slam), while **flow-through cans** (SLX68, HUXWRX/OSS, Print-X, Ventum, Velos) cycle much cleaner with slightly less impulse cut.
  - **Subsonic & low-gas rounds** (`9x39`, `.45 ACP`, subsonic `9x19`, `12ga` shells): Propellant gas is a small slice of total kick, so muzzle brakes do far less here - gun mass, stock alignment, and foregrip leverage matter much more.
  - **Pure flash hiders** (A2 birdcage, 3-prong/4-prong, KX3) hide muzzle flash; they barely reduce recoil.
- **Weight & barrel length work for you**: Heavy barrels, loaded drums, and heavy cans genuinely reduce permanent climb through mass and rotational inertia. Longer barrels also uncork at lower muzzle pressure than short SBRs, and your gun actually gets slightly livelier as a heavy drum mag empties shot by shot.
- **Stocks care about geometry, not just `-Recoil%`**: Any solid unfolded **inline** stock (AR buffer tube, precision chassis, AK-to-AR adapter) already anchors well (~84-95% coupling) with a low bore lever arm. **Drop-comb** stocks sit lower and flip more; **wire/skeleton folders** flex slightly more; **folded/stockless** setups lose shoulder anchoring completely. Adding a clip-on pistol stock (like GLR-17 or APB wire stock) genuinely anchors a handgun into your shoulder.
- **Foregrips, long rails & WeaponCustomizer**: Pushing your support hand farther forward on a longer handguard boosts leverage against both flip and horizontal drift. With **Tyfon's WeaponCustomizer**, sliding a foregrip forward, extending a stock, or raising the stock comb closer to the bore line all improve real handling (within anti-exploit clamps).
- **Ergonomics & adjustable gas blocks**: Ergonomics gives a subtle handling stiffness bonus (high-ergo rifles feel crisper without beating real physics), and genuinely **adjustable gas blocks** (JP GS-5/6, SPEAR, SCAR, FAL, SVDS, HK417, etc.) noticeably soften bolt slam, especially on suppressed rifles.

### What to Look Out For
- **Blast diffusers over brakes**: Mounting a **Lantac BMD**, **Ferfrans CRD**, or **SureFire Warden** over a brake redirects the brake's side gas jets forward. You give up most of the open brake's gas cut in exchange for much softer side blast shock and extra muzzle weight - run the open brake for flattest recoil, or clamp the diffuser on for softer head punch.
- **Pure manual spray control by default**: In default **Pure Physics (CS)** mode, your gun will keep climbing until you pull down, and it will stay where recoil pushed it when you stop firing. If you prefer automatic mid-spray stabilization or post-burst re-centering, switch **Control Preset** to **Hybrid** or **Classic Assist** in F12.
- **Stance & body condition make a huge difference**: Crouching, going prone, mounting, and deploying a **bipod** massively cut climb and bounce. Firing while **moving**, **point-firing**, **low on arm stamina**, or with a **fractured/blacked arm** visibly hurts control (watch the live `Posture` multipliers on the F8 HUD).
- **No-stock rifles & shotguns kick hard**: Stripping or folding the stock on a rifle or 12ga shotgun removes shoulder coupling - expect noticeably bigger muzzle flip, sideways bounce, and heavy rearward punch.
- **Ammo swaps change recoil immediately**: Switching between lightweight supersonic loads, heavy subsonics, flechettes, and magnum buckshot changes kick energy and gas fraction on the fly. If a wrong-caliber mag is seated in a shared-mag rifle (e.g. a `6.8x51` drum in a `7.62x51` rifle), the mod detects the mismatch and falls back cleanly to the weapon's own caliber.

### Gameplay Changes & FAQ
- **Does this affect AI bots?** No. Only the local player uses the physics engine; AI bots stay on vanilla recoil.
- **What happened to my Recoil Control and Weapon skills?** Both RPG skill toggles default to **OFF** so guns behave consistently from Level 1 to Level 51. You can turn **Enable RecoilControl Skill** and **Enable Weapon Skill** ON live in F12 at any time and watch their exact multipliers in the F8 Visualizer.
- **Why does a fully built meta gun still kick?** No attachment can erase bullet momentum, and stocks/foregrips/ergo follow realistic diminishing returns so every build stays grounded instead of turning into a zero-recoil laser beam. If you want lighter or punchier recoil overall, adjust **Global Recoil Multiplier** or **Vertical Climb Multiplier** in F12 Advanced settings.
- **Does this change bullet spread, MOA, or ballistics?** No. Bullet speed, drop, damage, MOA, and shotgun pellet spread stay 100% owned by the base game and your other mods. This mod only drives how the gun and camera kick.
- **What does Compensation-Aware Mouse Control do?** When game assists (`Auto-Recovery` or `In-Burst Auto-Comp`) are enabled, manually pulling down subtracts from the pending assist buffer first so letting go of the trigger never dives your aim into the floor, and unwinds any gun-vs-camera tilt at exact `1:1` mouse sensitivity when `Camera Climb Transfer < 100%`. In default **Pure Physics (CS)** mode, your mouse input passes through 100% raw and unmodified.
- **Can I compare against the base game without restarting?** Yes. Go into the Hideout Shooting Range, press **F12**, and toggle **Enable Mod** on and off live.
- **How can I see what my skills, settings, and mouse control are doing?** Press **F8** to open the Live Recoil Visualizer. Fire hands-off first (orange **Raw** and cyan **Aim** trails overlap), then fire while pulling down and countering horizontally to see the green **Mouse** vector, **Down** / **Side** stroke meters, purple **Assist** pull-back, and live **Skill** / **Posture** multipliers react in real time.

---

## New Systems Overview

### 1. 3-Stage Firearm Physics & Operating Actions
Every shot splits its physical impulse across three real-time stages integrated at 240 Hz:
- **Stage 1 (Bullet + Propellant Gas)**: Instantaneous rearward impulse and upward rotational torque around your shoulder pocket (or wrists on a handgun), minus downward compensator port torque.
- **Stage 2 (Bolt Carrier Bottom-Out)**: Delayed rearward slam when the reciprocating bolt carrier or slide reaches the back of the receiver, scaled by operating action, suppressor backpressure, and adjustable gas blocks.
- **Stage 3 (Bolt Return)**: Forward impulse as the bolt strips the next round and closes into battery.

All three stages strictly conserve total angular momentum, and rifling spin-up adds subtle roll torque on rifled barrels (zero on smoothbore shotguns).

### 2. Mass, Rotational Inertia & Postural Yield
- Your weapon's live total weight (including ammo depleting shot by shot from your magazine!) and 3D component layout determine how much the gun resists flipping and drifting.
- Small elastic deflections stay absorbed in your arms and wrists, while heavier pushes yield your upper body backward cleanly with zero single-shot downward undershoot.
- Unstocked handguns pivot crisply in your wrists with a firm two-hand lateral hold instead of pitching your whole torso into the ceiling, while stockless rifles/shotguns rely on two-hand push-pull resistance and kick dramatically harder than stocked builds.
- Stance and operator state dynamically reshape stiffness, damping, and climb rate across **Standing**, **Crouched**, **Prone**, **Mounted**, **Bipod**, **Point-Fire (Hip)**, **Moving**, **Low Stamina**, and **Injured Arms**.

### 3. Smart Attachment Physics & WeaponCustomizer Support
- **Muzzle tree priority**: Outermost device rules apply automatically. A QD suppressor seals an inner brake/adapter, and an outer forward blast diffuser (Lantac BMD, Ferfrans CRD, SureFire Warden) overrides the brake underneath it while keeping its tip mass. Factory ported pistol barrels (like G17/G18C comp barrels) receive compensator credit automatically.
- **Exact barrel-length uncorking**: Reads real barrel lengths (`508mm`, `14.5 inch`, `750mm`, etc.) with 3D rigid geometry fallback so short SBRs produce sharper blast and higher gas pressure than long rifle barrels, even when balance mods change barrel velocity stats.
- **Adjustable gas blocks**: Genuine adjustable blocks (JP GS-5/6, SPEAR, SCAR, FAL, SVDS, HK417, etc.) soften bolt-carrier harshness, while fixed low-profile blocks and heavy AK gas-tube handguards are ignored properly.
- **WeaponCustomizer live geometry**: Moving a foregrip, rail mount, or stock in **Tyfon's WeaponCustomizer** updates your live support-hand reach, stock length of pull, and comb height right in the Hideout (clamped so extreme meme drags cannot create zero-recoil exploits).

### 4. Control Presets & Compensation-Aware Mouse Control
Gameplay assists are strictly separated from the underlying firearm physics (and never alter Shot 1):
- **Pure Physics (CS)** *(default)*: `0%` Auto-Recovery, `0%` In-Burst Auto-Comp, `100%` Camera Climb Transfer. Your mouse input is 100% untouched raw passthrough.
- **Hybrid**: `50%` Auto-Recovery, `30%` In-Burst Auto-Comp, `100%` Camera Climb Transfer. Mild assistance after your human reaction delay while keeping full manual pull-down feel.
- **Classic Assist**: `85%` Auto-Recovery, `75%` In-Burst Auto-Comp, `75%` Camera Climb Transfer. Closer to the base game's automatic stabilization and camera/gun split, driven by real physics underneath.
- **Custom**: Dial every assist slider independently.
- **Compensation-Aware Mouse Control** *(ON by default)*: Tracks the exact mouse pull-down and side counter-strokes you make. Whenever assists are active, pulling down manually cancels the uncompensated assist buffer first so letting go of the trigger never yanks your aim into the floor, and unwinds any gun-vs-camera split at exact `1:1` mouse sensitivity.

### 5. F8 Physics Inspector & Live Recoil Visualizer
Press **F8** (rebindable in F12) to open the on-screen inspector without obstructing your center sight picture:
- **Build Physics bars**: Instant visual meters for **Kick Energy (J)**, **Muzzle Flip**, **Shoulder Lock**, and **Hand Control**, plus live **WeaponCustomizer** placement callouts.
- **Plain-English attachment summary**: Shows exactly what your muzzle device, stock, foregrip, and operating cycle are doing.
- **Shooting Telemetry & A/B comparison**: Keeps your **LAST** burst and **Prev** burst on screen side by side so you can swap a muzzle brake, stock, or ammo type in the Hideout and compare climb, flip, side bounce, and kickback immediately.
- **2D XY Recoil & Compensation Scope**: Plots your **Raw Recoil Path** (orange) against your **Actual Compensated Aim Path** (cyan) with per-shot impact dots, a **Green Mouse Vector** showing your pull-down and side counter-strokes, a **Purple Assist Vector** when game assists pull back, and a **Yellow Split Link** whenever elastic flip or `< 100%` camera transfer separates gun and camera.
- **Live Compensation, Assist, Skill & Posture Meters**: Real-time **Down** pull-down cancellation bar, center-zero bidirectional **Side** (`L <-- | --> R`) mouse-stroke bar, **CompAware** buffer unwind readout, assist pull-back bars, reaction-delay timer, and live effective multipliers for **RecoilControl**, **Weapon Skill**, **Posture**, and any custom **F12** dials.

### 6. Modded Weapon & Ammo Sanity Guards
Works automatically with modded weapons and calibers (including `WTT-Armory`, `WTT-ContentBackport`, and `ItemPropertyBackport`). Condition-gated physical sanity guards catch broken upstream database values (such as 0.09g shotgun pellet typos, copy-pasted wrong-caliber bullet masses, or impossible powder charges) while staying synced with intentional in-game muzzle speeds and weights.

---

## Installation & Quick Start

1. Download the release ZIP and extract it into your SPT 4.1.x root folder (next to `EscapeFromTushonka.exe`) so you end up with `BepInEx/plugins/ODT-PhysicallyAccurateRecoil/ODT-PhysicallyAccurateRecoil.dll` (and `ODT-PhysicallyAccurateRecoil.Core.dll`).
2. Launch the game and hop into the **Hideout Shooting Range** (recommended for your first test).
3. Press **F8** to open the Physics Inspector and Live Recoil Visualizer.
4. Press **F12** to switch presets, toggle **Enable Mod** live against the base game, enable optional RPG skills, or expand **Advanced settings** to tune every physics multiplier and curve.

---

## F12 Settings Overview

- **01. General**: `Enable Mod`, `Control Preset`, `Show Physics Debug HUD`, `Show Recoil Visualizer in HUD`, `Debug HUD Toggle Hotkey` (`F8`).
- **02. Game Assists (Uncoupled)**: `Auto-Recovery`, `In-Burst Auto-Compensation`, `Camera Climb Transfer`, `Compensation-Aware Mouse Control`.
- **03. Operator & Skills**: `Enable RecoilControl Skill`, `Enable Weapon Skill`, `Torso Compliance`.
- **04. Advanced Multipliers** *(Advanced)*: Master and per-channel dials (`Global`, `Vertical Climb`, `Horizontal Yaw`, `Rearward Kickback Z`, `Camera Punch`, `Bolt Carrier`, `Muzzle Brake`, `Compensator`, `Suppressor Backpressure`, `Stock Coupling`, `Foregrip Leverage`, `WeaponCustomizer Influence`).
- **05. Advanced Tuning** *(Advanced)*: Underlying curves, gas ceilings, stock quality baselines, pistol forearm inertia, rapid-fire grip shift, and WeaponCustomizer safety clamps.
- **06. Diagnostics** *(Advanced)*: HUD X/Y coordinates and `Verbose Synthesis Logging` (also enables two compact raw SI telemetry lines at the bottom of the F8 HUD).

---

## Compatibility & Safety

- **Recommended / Compatible**: Works seamlessly with **ODT-EngineFixes** (smooth 144+ FPS viewmodel interpolation works out of the box), **Tyfon's WeaponCustomizer** (automatic soft integration), **FOVFix**, **ItemPropertyBackport**, and weapon/ammo packs (`WTT-Armory`, `WTT-ContentBackport`, etc.).
- **Avoid stacking other recoil overhauls**: Do not run another mod's recoil overhaul module (such as Realism's recoil module) alongside Physically Accurate Recoil. The plugin logs a warning on startup if it detects another recoil-modifying plugin.
- **Automatic vanilla bypasses**: Stationary HMGs, underbarrel and standalone grenade launchers, signal flare pistols, rocket launchers, and toy guns automatically bypass to vanilla.
- **Fail-safe protection**: All simulation math is NaN/Inf-guarded, and if any unexpected runtime error ever occurs repeatedly, the plugin cleanly restores vanilla recoil and latches itself off until your next weapon equip or raid.

---

## Documentation & Building From Source

- [docs/IMPLEMENTATION.md](docs/IMPLEMENTATION.md): Plain-language technical breakdown of every system, physics calculation, Harmony hook, and design choice.
- [docs/BALLISTICS_AND_DATA_NOTES.md](docs/BALLISTICS_AND_DATA_NOTES.md): Full catalog of condition-gated database guards, intentional game-sync disparities, and SPT 5 porting/audit instructions.

To build from source, you need the **.NET 10 SDK** and an **SPT 4.1.7+** install. Everything else the build needs is included in this repository (pass `-p:SptPath="D:\Games\SPT"`, set `SPT_PATH`, or copy `Spt.User.props.example` to `Spt.User.props` if your install is not in `C:\Games\SPT`):

```powershell
# Run the full 1,195-assertion physics, classifier, and live Harmony verification suite
dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj

# Audit all items in an SPT items.json database offline
dotnet run --project Tests\PhysicallyAccurateRecoil.Tests.csproj -- --audit-db "<path-to-items.json>"

# Build and deploy client plugin (add -p:SptDeploy=false if the game is running)
dotnet build Client\PhysicallyAccurateRecoil.Client.csproj

# Build Release, run tests, and package dist/ODT-PhysicallyAccurateRecoil-<ver>.zip
pwsh tools\package.ps1
```

## License

MIT (see [LICENSE](LICENSE)).
