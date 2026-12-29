# Physically Accurate Recoil - How It Works

This guide explains how **Physically Accurate Recoil (PAR)** simulates firearm recoil, weapon handling, arm stamina, and posture biomechanics from first principles. It is written to be read and studied without opening a single source file: every physical quantity, unit, and design choice is explained in plain English the first time it appears, with optional file pointers at the end of each section if you want to inspect the underlying code.

For the full table of ammo database corrections and SPT 5 porting notes, see [BALLISTICS_AND_DATA_NOTES.md](BALLISTICS_AND_DATA_NOTES.md). For deferred ideas and backlog items, see [TODO.md](TODO.md).

---

## 1. Physical Quantities & Coordinate System

Everything in PAR is calculated in standard metric (SI) units rather than arbitrary video-game percentages. Learning these ten quantities once makes the entire rest of the system intuitive:

| Quantity | Symbol / Unit | Plain-English Meaning |
| --- | --- | --- |
| **Weapon Mass** | `M` (`kg`) | Live total mass of the gun, attachments, magazine, and remaining rounds. Heavier guns accelerate more slowly when fired, reducing kick velocity and felt shock. |
| **Ejecta & Powder Mass** | `m_ej`, `m_p` (`g` or `kg`) | Everything blasted out the muzzle: the bullet (plus shot wad on shotguns) and the burning propellant charge that accelerates behind it as hot gas. |
| **Muzzle Velocity** | `v` (`m/s`) | Speed of the projectile leaving the barrel, scaled physically from the gun's actual barrel length rather than RPG weapon buffs. |
| **Recoil Impulse** | `P` (`N*s`) | Total rearward push delivered to the gun per shot (`mass x velocity`). For scale: `5.7x28` is ~`2.2 N*s`, `9x19` is ~`3.6 N*s`, `5.56x45` is ~`6.0 N*s`, `7.62x51` is ~`11 N*s`, 12-gauge slug is ~`14-17 N*s`, and `.50 BMG` is ~`31 N*s`. |
| **Free Recoil Energy** | `E_r` (`J`, Joules) | Kinetic energy kicked into a free-floating gun (`P^2 / (2 * M)`). Measures how hard the stock actually hits your shoulder (`0.7 J` on a P90, `4.7 J` on an M4A1, `15-35 J` on 12-gauge or `.338` rifles, `31-76 J` on `.408`/`.50` anti-materiel rifles). |
| **Bore-Axis Lever Arm** | `h` (`mm`) | Vertical height of the barrel centerline above the shoulder pocket (or above your wrist pivot on an unstocked pistol). Because recoil pushes straight back along the barrel while your shoulder braces below it, muzzle flip torque equals `Impulse x h`. Lower `h` means less climb. |
| **Center of Mass** | `CoM` (`cm`) | Balance point of the loaded weapon in weapon-local coordinates: **`+X`** = right of the barrel, **`+Y`** = above the barrel, **`+Z`** = forward from the rear of the buttpad toward the muzzle. |
| **Rotational Inertia** | `I_pitch`, `I_yaw`, `I_roll` (`kg*m^2`) | Resistance to rotating up/down (pitch), left/right (yaw), or twisting around the barrel (roll). Inertia grows with `mass x distance^2` from the pivot, so adding 300 g at the muzzle resists muzzle flip (and slows aiming!) far more than adding 300 g inside the receiver. |
| **Standing Cantilever Torque** | `Bal` (`N*m`) | Gravity trying to pull the muzzle toward the floor when held standing offhand (`M * 9.81 * CoM_Z`). A light M4A1 sits around `13-16 N*m`; a loaded PKM sits around `55-61 N*m`. |
| **Length of Pull & Support Reach** | `LOP`, `reach` (`cm`) | **LOP** is the distance from the rear buttpad to your firing hand; **reach** is how far forward your support hand grips ahead of your firing hand. Together they determine both elbow angles on the operator's skeleton. |

```mermaid
flowchart LR
    A["1. Inspect Weapon, Attachments, Ammo & 3D Meshes"] --> B["2. Synthesize SI Physics Snapshot (Momentum, 3D Mass/Inertia, Arm Geometry)"]
    C["Player State (Stance, Stamina, Injuries, Lean, Canted Sight, Live Hands)"] --> D["3. Step 240 Hz Rigid-Body & Biomechanics Simulation"]
    B --> D
    B --> E["3D Weapon Handling, Torque Arm Stamina & Walk Drag"]
    F["Mouse Input (Pull-Down & Side Compensation)"] --> D
    D --> G["In-Game Recoil, Camera Climb & Visual Kick"]
    E --> H["ADS Speed, Sway, Aim Stamina & Walk Speed"]
    B --> I["Weapon Inspector, 2D Spray Preview, Native 3D X-Ray & Alt+F8 HUD"]
```

---

## 2. Where Recoil Comes From: Ballistics, Gas & Barrel Length

Recoil obeys Newton's third law: every gram of bullet and propellant gas accelerated forward out of the barrel pushes the firearm backward with equal and opposite momentum.

### Bullet Momentum vs. Propellant Gas Momentum
A shot's total rearward impulse is the sum of two distinct parts:

1. **Projectile impulse (`p_bullet = ejecta_mass * muzzle_velocity`)**: Solid mass leaving the barrel. No muzzle brake or suppressor can ever cancel bullet momentum because the bullet exits straight through the hole.
2. **Propellant gas impulse (`p_gas = powder_mass * gas_exit_velocity`)**: After the bullet leaves the muzzle, pressurized gas behind it uncorks like a rocket nozzle at roughly `1,080` to `1,480 m/s` (faster on high-pressure supersonic rifles, slower on low-pressure subsonic rounds).

This single split explains why real-world attachments behave the way they do:
- A supersonic `5.56x45` rifle round gets roughly **38-42%** of its total recoil from muzzle gas, so a good muzzle brake can cut overall kick dramatically.
- A subsonic `.45 ACP` pistol round (heavy 14.9 g lead slug at 280 m/s) is **87% bullet mass and only 13% gas**, so even a heavy suppressor can only trim ~3-4% off total recoil.

### Barrel Length & Interior Ballistics
In the base game, arbitrary weapon or barrel `Velocity%` RPG bonuses can make two rifles shooting the exact same cartridge from the exact same barrel length differ by 25-35% in muzzle speed. PAR ignores those RPG velocity overrides for recoil physics and instead computes true physical muzzle velocity from each caliber's standard **SAAMI/CIP test barrel length**:
- **Longer barrels** give expanding powder more time to push the bullet, smoothly increasing bullet velocity while slightly lowering uncorking gas pressure.
- **Shorter barrels** (like an 8-inch AKS-74U or a sawed-off 220 mm Mosin Obrez) sacrifice bullet velocity while uncorking much hotter, higher-pressure gas at the muzzle. That raises **blast concussion** (which unsettles stockless wrists and boosts cheek shock) without inventing phantom momentum.

### Condition-Gated Ammo Sanity Guards
Because third-party mods and occasional base-game entries contain data errors (such as a `0.09 g` single-pellet shotgun typo, full-cartridge weight pasted into bullet mass, or a `.45 ACP` round cloned from `9x19` stats), an automatic sanitizer checks 40+ calibers using physical contradiction rules (case energy ceilings, bullet-diameter mismatches, shotgun shell-fill bounds, and airsoft/rubber-baton exceptions). Keyword checks inspect both the localized display name and the canonical internal template name so all 17 game locales get identical ballistics. Whenever an upstream data bug is fixed, the guard stops firing automatically.

*Code pointers: [BallisticData.cs](../Core/BallisticData.cs), [PhysicsSynthesizer.cs](../Core/PhysicsSynthesizer.cs).*

---

## 3. Three-Stage Recoil & Operating Mechanisms

A bolt-action rifle kicks once when fired. A self-loading rifle, SMG, or pistol kicks **three separate times** per shot as its bolt carrier cycles back and forth inside the receiver:

1. **Stage 1 (`0` to `2.5 ms`) - Firing & Uncorking**: The bullet and gas exit the muzzle, pushing the gun backward and pitching the muzzle up. Simultaneously, the bolt carrier begins accelerating rearward, absorbing a fraction of the initial strike while it travels backward inside the gun.
2. **Stage 2 (`~17` to `35 ms`) - Carrier Bottom-Out**: The moving steel bolt carrier slams into the rear buffer or trunnion, delivering a second crisp rearward punch and pitching impulse. Higher carrier height above the bore makes this punch flip the muzzle harder.
3. **Stage 3 (`~45` to `95 ms`) - Return Into Battery**: The compressed recoil spring drives the bolt forward to chamber the next round, nudging the muzzle slightly downward as it locks shut.

Across all three stages, **total angular momentum is conserved to `0.000%` error**: reciprocating mass never creates or destroys recoil; it reshapes *when* and *how sharply* the force arrives.

### All 11 Simulated Operating Actions
Because the game's item database does not specify how a gun cycles, PAR maps every weapon (via external JSONC overrides, a curated vanilla table, and an automatic class/caliber fallback) to one of 11 mechanical action families:

| Action Family | Real Examples | Mechanical Character |
| --- | --- | --- |
| **Direct Impingement** | M4A1, HK416-adjacent ARs, SR-25 | Gas vents straight into an inline bolt carrier (`~0.34 kg`, centered on the bore line). Smooth, rhythmic impulse; sensitive to suppressor backpressure (`+75%` bolt drive scaling). |
| **Short-Stroke Piston** | SCAR, MCX, SPEAR, G36, SVT/AVT-40, Desert Eagle | Lighter operating rod taps the carrier quickly (`~24 ms` bottom-out). Snappier, slightly sharper cycle than DI; sensitive to suppressor backpressure (`+75%`). |
| **Long-Stroke Piston** | AK-74, AKM, PKM, RPD, AS VAL, Saiga-12 | Heavy full-length piston + carrier (`~0.45-0.78 kg`) sitting higher above the bore, bottoming out harder around `30 ms` for unmistakable rhythmic thump and chatter. |
| **Balanced Action** | AN-94, AEK-971 | Counter-moving balance rod cancels most of Stage 2 and Stage 3 carrier slam, producing an unusually flat mechanical cycle while keeping honest bullet + gas recoil. |
| **Short-Recoil Barrel** | M107A1 (.50 BMG), ASh-12 | Heavy barrel and bolt recoil rearward together over a long cushioned stroke (`~32 ms` bottom-out, wide impulse duration), noticeably softening peak shock without erasing raw cartridge momentum. |
| **Constant Recoil** | AA-12, Ultimax | Extra-long open-bolt spring travel absorbs carrier energy before it can slam the rear wall, cutting peak bottom-out shock dramatically. |
| **Straight Blowback** | FN P90, PPSh-41, UZI, UMP, Kedr | Unlocked breech: ~80% of total shot impulse drives a heavy solid steel bolt straight back (`0.42-0.54 kg`), creating rapid high-RPM sight buzz with mild suppressor backpressure (`+15%`). |
| **Roller-Delayed Blowback** | MP5, MP5SD, MP9 | Mechanical rollers delay bolt opening and stretch the cycle (`~26 ms`, smooth `16 ms` bottom-out), yielding a calm, refined SMG pulse (moderate `+45%` backpressure sensitivity). |
| **Redirected Bolt (Super-V)** | KRISS Vector (9mm / `.45`) | Angled slider redirects carrier mass *downward* (`-15 mm` below bore). Almost eliminates upward muzzle climb, turning heavy `.45 ACP` full-auto into a fast, straight-back 1,100 RPM shoulder buzz. |
| **Tilting-Barrel Short Recoil** | Glock, M9A3, 92FS, USP, MK23 | Fast, snappy handgun slide cycle (`~11 ms` bottom-out) coupled directly to the shooter's wrists. |
| **Manual / Bolt Action** | Mosin, M700, AXMC, TRG M10, MP-133, KS-23 | Locked breech with zero Stage 2/3 bolt cycling: 100% of momentum arrives cleanly in Stage 1. |

*Code pointers: [WeaponArchetypeDatabase.cs](../Client/Synthesis/WeaponArchetypeDatabase.cs), [PhysicsSynthesizer.cs](../Core/PhysicsSynthesizer.cs), [PartRuleRegistry.cs](../Core/PartRuleRegistry.cs).*

---

## 4. How Attachments Physically Change Your Weapon

Instead of summing arbitrary `-Recoil%` modifiers from every slot until a gun becomes a zero-recoil laser, every attachment slot modifies the specific physical parameter it governs in real life.

### Muzzle Devices: Outermost Priority & Gas-Only Redirection
When muzzle parts are chained together (such as a suppressor mounted on top of a muzzle brake QD adapter), the **outermost active device** governs gas flow, while all parts in the stack contribute their real weight to the barrel tip. Mounting a silencer over a brake physically seals the brake inside the blast chamber - eliminating the base game's double- and triple-dipping exploit!

Devices are prioritized from outermost/highest (`4` Silencer -> `3` Blast Diffuser -> `2` Brake/Compensator -> `1` Flash Hider -> `0` Thread Cap/Adapter):
- **Muzzle Brakes**: Side baffles deflect high-pressure propellant gas sideways/rearward. A smooth Hill curve cleanly separates modest OEM/WWII slotted brakes (cutting ~29-37% of gas impulse, such as AK-74M or AVT-40) from modern multi-baffle competition tank brakes (~65-75% gas cut, such as DTK-1 or JP Tactical) and massive swept-back `.408`/`.50` anti-materiel brakes (up to 100% gas cancellation), at the price of **+45% blast concussion** and minimal downward porting.
- **Compensators**: Top-ported devices (including integral ported pistol barrels like the Glock 18C) cut less axial gas (capped at `45%` so they never outperform open brakes on axial gas) while generating strong **downward muzzle torque** that directly fights upward climb.
- **Baffled Suppressors vs. Flow-Through Suppressors**: Baffled cans trap more propellant gas (up to `50%` gas cut, `-78%` blast concussion) but create substantial **gas backpressure** (`>= 28%`), accelerating the bolt carrier harder on gas-operated rifles. Flow-through cans (HUXWRX, SLX68, Ventum, Velos) cut slightly less gas (up to `36%`) while slashing backpressure (`~7%`), keeping bolt slam calm and clean.
- **Forward Blast Diffusers** (Lantac BMD, Ferfrans CRD, SureFire Warden): Wrap over an inner brake to funnel gas forward, sacrificing most of the brake's gas cut (`8-24%`) in exchange for cutting side concussion by `35%`.
- **Flash Hiders & Thread Caps**: Minimal gas reduction (`<= 10%` on flash hiders, `0%` on thread caps); flash hiders slightly soften muzzle blast (`-12%`).

### Stocks, Bore Lever Arm (`h`) & Continuous Buttpad Differentiation
A stock does two critical jobs: it locks the gun's mass into your shoulder (**Stock Coupling**, from `0%` unstocked pistol and `5%` folded/stockless carbine up to `~96%` precision stocks) and it sets the vertical distance **`h`** between the barrel and your shoulder pocket:
- **Inline stocks** (AR-15 buffer tubes, SCAR, bullpups): Straight recoil path into the shoulder (`h ~ 18-21 mm`, low lateral slip `4.5 mm`, low cheek shock).
- **Drop-comb stocks** (traditional wood/polymer rifle and shotgun stocks like AKM, SKS, Mosin, AVT-40): Comb drops below the bore (`+11.5 mm` extra vertical offset -> `h ~ 31-34 mm`), increasing natural upward muzzle leverage.
- **Wire & underfolder stocks** (AKMS underfolder, AKS-74 triangle, collapsing wire SMG stocks): Narrow metal buttplate with weaker shoulder lock (`0.86x` coupling), high toe drop (`+11 mm` on rifles), and extra lateral play (`7.5 mm`), so flimsy wire folders always kick harder than solid wood stocks.
- **Rubber Buttpads**: Rather than a flat on/off bonus, buttpad softness ramps continuously (`8%` to `100%`) with pad strength: thin `-1%` OEM endplates (P90 standard pad, Daniel Defense TCS 12 mm) contribute modest cushioning (`~27%`), thicker `-2%` aftermarket pads (P90 Damage Industries, DD TCS 20 mm) double that benefit (`~54%`), and thick `-4%..-5%` rubber pads (AK GP-25) reach full cushioning (`100%`) for cheek-shock reduction, shoulder damping, and slip resistance. Crucially, the 3D geometry scanner also measures each pad's **actual physical thickness** (`+9 mm` to `+41 mm` real Length of Pull extension directly from the 3D mesh!).

### Foregrips, Adjustable Gas Blocks, Buffer Tubes & Part Parity
- **Continuous 3D Foregrip Pose**: Rather than binary categories, PAR inspects the foregrip's actual 3D `LeftHand` grip pose to compute continuous scores for **Angled Bias** (`-1.0` pure vertical broomhandle to `+1.0` horizontal angled grip), **45-Degree Cant** (such as the Zenit RK-1/B-25U), and **Enclosed Thumbhole** (such as the Hera CQR). Vertical grips favor vertical climb control; angled grips favor horizontal yaw discipline; canted grips reduce lateral drift and synergize with off-shoulder swaps.
- **Adjustable Gas Blocks & Enhanced/Hydraulic Buffers**: Genuinely adjustable gas blocks (`JP GS-5/6`, `SPEAR`, `SCAR`, `FAL`, `SVDS`, etc.) bleed off excess gas to calm Stage 2 bolt slam (especially noticeable with baffled suppressors). Enhanced and hydraulic buffer tubes further damp and lengthen the Stage 2 bottom-out pulse.
- **Tunable Part Parity (`PartParityScale`, default `100%`)**: At `0%` (Pure Sim), every attachment of a given physical class uses its pure physical class baseline so base-game `-Recoil%` RPG numbers have zero effect. At `100%` (default), vanilla part stats smoothly differentiate quality *within* each slot's physical laws without breaking realism.

*Code pointers: [PartClassificationRules.cs](../Core/PartClassificationRules.cs), [GripPoseAnalyzer.cs](../Client/Synthesis/GripPoseAnalyzer.cs), [PhysicsSynthesizer.cs](../Core/PhysicsSynthesizer.cs).*

---

## 5. True 3D Mass Distribution & Two-Arm PMC Biomechanics

### Reading Unscaled 3D Weapon Geometry
In first-person view, the game dynamically compresses the weapon's scale along the depth axis (`RibcageScale`) to prevent viewmodels from clipping into walls or distorting with FOV. If you sampled world-space positions naively, changing your FOV would physically shrink your gun! PAR walks unscaled parent-local bone transforms (`localPosition` and `localRotation` only) and traverses actual internal attachment socket bones (so telescoping stocks like the Benelli M3 or dust covers like the RPD measure their true extended rear face).

Every mounted attachment's combined 3D mesh bounds are projected into bore-aligned coordinates `(X, Y, Z)` to compute:
- Exact 3D **Center of Mass** `(CoM_x, CoM_y, CoM_z)`
- Exact 3D **Rotational Inertia Tensor** `(I_pitch, I_yaw, I_roll)` via the parallel-axis theorem (`m * r^2`), plus distributed barrel rod inertia (`m * L^2 / 12`)
- Dedicated **Above-Bore Optic Load** (`TopHeavyLoad`), **Below-Bore Keel Stability**, and **Side-Rail Clutter** (`RailClutterLoad`, `AsymYawLever`). Iron sights and non-optic structural mounts (handguard extensions, upper barrel bands, stock adapters) are excluded via slot-topology classification so bare iron-sight rifles never hallucinate top-heavy optic sway.
- **Live Ammo Depletion**: Whenever you fire, real cartridge mass is subtracted at the magazine's measured 3D location (`MagX, MagY, MagZ`), dynamically shifting Center of Mass, cantilever torque, and handling as a 100-round LMG box or 60-round drum empties.

### Two-Arm PMC Skeleton Biomechanics
Using exact bone lengths measured from the game's PMC skeleton (`upper arm = 29.65 cm`, `forearm to palm grip center = 32.10 cm`, `total straight-arm reach = 61.75 cm`, `practical buttpad-to-grip limit ~ 73.4 cm`), PAR solves the 3D triangle for **both arms**:

1. **Support Arm (Left Hand on Right-Shoulder Stance)**:
   - **Sweet spot (`112-136 deg` elbow bend)**: Best blend of forward leverage (longer distance from shoulder to support hand multiplies rotational control) and muscular bicep/tricep mechanical advantage.
   - **Too tucked (`< 95 deg`, e.g., very compact SMGs or magwell holds)**: Comfortable to hold up for long periods, but short rotational lever arm reduces pitch/yaw control.
   - **Over-extended (`> 166-180 deg`)**: Arm approaches straight-elbow lockout; holding endurance drops, pan sway rises, and recoil control suffers.
   - **Rear-stock holds & carry handles**: Tucking the support hand back onto the stock (`reach < 4 cm`) or gripping an over-bore carry handle reduces rotational control honestly rather than giving free rifle leverage.
2. **Firing Arm (Right Hand & Stock Length of Pull)**:
   - Measures real 3D **Length of Pull (`LOP`)** from the buttpad to the grip (`~30-37 cm` optimal). Stocks that are too short cramp the firing elbow and raise cheek shock; overly long stocks stretch your posture and slow ADS lift.
   - Re-evaluates dynamically when switching between **ADS**, **hip-fire**, and **left-shoulder swaps** (and automatically tracks live animated hand bones once draw animations settle so bare handguards and posture shifts match what you see on screen).
   - **WeaponCustomizer integration**: When **Tyfon's WeaponCustomizer** is installed, sliding a foregrip forward, extending a stock, or raising a comb updates live reach, LOP, inertia, bore height, 2D spray preview, and 3D X-Ray brackets immediately.

*Code pointers: [EftWeaponSynthesizer.cs](../Client/Synthesis/EftWeaponSynthesizer.cs), [WeaponRigGeometry.cs](../Client/Synthesis/WeaponRigGeometry.cs), [SupportArmBiomechanics.cs](../Core/SupportArmBiomechanics.cs), [LiveHandTracker.cs](../Client/Runtime/LiveHandTracker.cs), [WeaponCustomizerBridge.cs](../Client/Synthesis/WeaponCustomizerBridge.cs).*

---

## 6. The 240 Hz Recoil Simulation Engine

When you pull the trigger, PAR steps a dedicated physics engine forward at a fixed **`240 Hz` (`1 / 240 s` = `4.17 ms` substeps)**. Each Stage 1, 2, and 3 force pulse is integrated analytically over every substep using an exact raised-cosine integral inside a pre-allocated ring buffer - guaranteeing **zero frame-rate drift** (`0.000000 deg` difference between 50 FPS, 60 FPS, and 240 FPS) and zero garbage-collection allocations during combat.

### Two-Body Reduced-Mass Coupling
A rifle is not bolted to a rigid concrete bench; it presses against a compliant human shoulder and upper torso (~`6-8.5 kg` of coupled upper-body mass). PAR computes exact Newtonian **2-body reduced-mass rotational inertia** between the gun and your shoulder. Heavy 6 kg rifles retain their full recoil advantage over lightweight 2.6 kg carbines, while 14-16 kg anti-materiel rifles still kick realistically instead of behaving like immovable bolted cannons.

### Elastic Gun Bounce vs. Permanent Torso Climb (Lyapunov-Passive ODE)
Real recoil splits into two coupled motions:
1. **Elastic Weapon Deflection (what the gun does in your hands)**: Driven by a **Hill-type active/passive muscle torque curve**. For mild calibers (`9mm`, `5.56`, `5.45`), your arms behave like a firm linear spring that returns the barrel smoothly after each shot. For violent calibers (`.50 AE` Desert Eagle, 12-gauge slugs, `.338 LM`, sawed-off Obrez), the torque exceeds your active wrist/arm muscle ceiling and gracefully saturates, letting the muzzle jump dramatically without any artificial per-gun "breakaway" script. A dedicated **concentric return assist** helps pull the barrel back down on the return stroke (with a smooth `C^1` ramp for ultra-heavy rifles above `I_pitch = 1.35 kg*m^2`), strictly decoupled from camera climb so the system is **Lyapunov-passive** (energy can only leave the system, guaranteeing zero phantom downward dives or oscillations).
2. **Permanent Postural Climb (Maxwell-Bingham Viscoplastic Torso Yield)**: Only the position-based elastic arm torque pushes on your upper torso. Below your static postural yield threshold, your body creeps slightly (higher sub-yield creep on unstocked guns that lack a rigid shoulder stop); above that threshold, your torso yields smoothly upward into lasting camera climb.
   - **Sustained Full-Auto Bracing**: On shouldered full-auto bursts, a dedicated neuromuscular brace timer ramps smoothly in after ~`150 ms` of continuous trigger hold (adding `+28%` arm damping and `-14%` yield) and decays smoothly when you release the trigger. Pistols, semi-auto taps, and stockless carbines never receive this shoulder-brace discount.
   - **Shoulder-Shove Knockback**: High-impulse calibers (`.338 LM`, `.408 CT`, `.50 BMG`, 12-gauge duplets) push rearward past your standing lean-in brace (~`230 N`, roughly `23.5 kgf` of forward stance force), visibly rocking your upper body backward when fired standing offhand while settling effortlessly when braced prone or on a bipod.
   - **Critically-Damped Cheek Shock**: Models the crisp, short-lived visual jolt transferred through the stock into your optic/cheek weld without adding phantom climb.

### Unified Stance Profiles, Lean, Canted Sights & Movement Drag
A single unified **Stance Profile** drives both recoil bracing and weapon handling so stances never contradict each other:

| Stance | Effective Mass | Bracing Stiffness | Torso Yield | Gravity Offload (Recoil) | Gravity Offload (Handling) |
| --- | --- | --- | --- | --- | --- |
| **Standing** | `1.00x` | `1.00x` | `1.00x` | `0%` offloaded (`1.00`) | `0%` offloaded (`1.00`) |
| **Crouched** | `1.30x` | `1.32x` | `0.74x` | `55%` offloaded (`0.45`) | `35%` offloaded (`0.65`) |
| **Prone** | `1.85x` | `1.90x` | `0.42x` | `100%` offloaded (`0.00`) | `65%` offloaded (`0.35`) |
| **Mounted (Cover)** | `2.60x` | `2.75x` | `0.28x` | `100%` offloaded (`0.00`) | `65%` offloaded (`0.35`) |
| **Bipod (Loaded)** | `3.40x` | `3.50x` | `0.16x` | `100%` offloaded (`0.00`) | `75%` offloaded (`0.25`) |
| **Bipod (Unloaded)** | `2.20x` | `2.20x` | `0.38x` | `100%` offloaded (`0.00`) | `65%` offloaded (`0.35`) |

- **Canted 45-deg Sights & Q/E Leans**: Firing on a 45-degree canted sight rotates Stage 1/2/3 bore impulses by the receiver's cant angle, so the barrel naturally climbs diagonally along the tilted bore axis. Leaning (`Q`/`E` or prone side-roll) rotates applied camera climb into the leaned frame and inverse-rotates pitch clamp feedback so prone/mounted vertical limits never store phantom downward recoil.
- **Real-Time Forward-Walk Recoil Drag**: Walking forward while dumping heavy full-auto rounds pushes back directly against your forward motion proportional to live rearward shoulder force (`Newtonian thrust drag`), slowing a standing PKM spray immediately on the first rounds and releasing cleanly the moment recoil force drops. Walking backward shifts balance rearward and raises climb.

### Pure Manual Control & Compensation-Aware Mouse Filtering
By default (**Pure Physics / CS** preset), auto-recovery is **`0%`**, in-burst auto-compensation is **`0%`**, RPG recoil skills are **OFF**, and your mouse passes through **100% raw**. If you enable optional **Hybrid** or **Classic Assist** presets in F12:
- In-burst auto-comp waits for human reaction time (`~150 ms`), leaving Shot 1 mathematically identical across presets.
- **Compensation-Aware mouse input** unwinds any active assist/recovery buffers whenever you manually pull down, preserving exact `1:1` mouse feel and preventing the classic base-game bug where releasing the trigger after pulling down yanks your crosshair into the dirt.

*Code pointers: [RecoilSimulator.cs](../Core/RecoilSimulator.cs), [StanceProfile.cs](../Core/StanceProfile.cs).*

---

## 7. 3D Weapon Handling, Torque Arm Stamina & Firing Fatigue

Recoil is only half of how a gun feels; the other half is how heavy, balanced, or clumsy it feels to hoist, swing, and hold on target.

### 3D Inertia & Balance Handling (`ADS Speed`, `Sway` & `Spring Overshoot`)
PAR normalizes each gun's live pitch/yaw rotational inertia and standing cantilever torque against a standard `3.6-3.8 kg` M4A1 baseline (`I_pitch ~ 0.58 kg*m^2`, `Bal ~ 13.0 N*m`) through a smooth **`C^1` concave effort curve** (`1 + (r - 1) * r^(p - 1)` for `r > 1`), ensuring zero harsh threshold cliffs and zero overshoot on mid-weight rifles:
- **Heavy / front-heavy builds and top-heavy optic towers** slow ADS lift, increase rotational pitch/yaw/roll sway, increase aim-in settle wobble, and slightly soften the weapon's rotational sway spring (updating the game's cached spring constants immediately via `BetterSpring.Cache()`).
- **Folded / Stockless Rifles (Honest Shoulder-Span Shift)**: Folding a stock shifts the weapon's local recoil pivot ~`24 cm` forward onto the grip, which would naively halve its local cantilever torque and inertia. PAR adds the exact **Steiner parallel-axis inertia shift** and `+24 cm` shoulder-to-grip gravity torque back during handling and stamina evaluation, so folding a heavy rifle's stock never grants a fake ADS speed or stamina buff.
- **Unstocked Pistols**: Already receive maximum native ADS agility from the base game, so PAR disables extra lightweight ADS speed double-dipping to keep pistol snapping crisp rather than instant.

### Torque-Based Standing Arm Stamina (Rohmert Endurance Curve)
Instead of draining arm stamina purely by total weight and ergonomics, PAR feeds standing isometric cantilever torque plus top-heavy wrist load into a **Rohmert super-linear muscle endurance curve** calibrated to real human holding fatigue at Strength 0 (with higher Strength naturally scaling endurance upward):
- **Pistol (~3 N*m):** ~`94 s` standing ADS
- **P90 (~10 N*m):** ~`71 s` standing ADS
- **M4A1 (~16.5 N*m):** ~`55 s` standing ADS
- **SPEAR (~31 N*m):** ~`35 s` standing ADS
- **Loaded PKM (~61 N*m):** ~`20 s` at Strength 0 (~`30-35 s` at mid Strength)
- **Cursed M700 Optic Tower (~44 N*m + 100% TopH):** ~`18 s` standing ADS

PAR translates that drain rate back into the equivalent `mass` input to the game's native `Physical.Aim(mass)` method, so Strength skill, stims, fractured/blacked arms, crouch, prone, and mounting all keep working natively. Firing also deducts dynamic per-shot arm stamina scaled by recoil impulse and stance load down to a configurable `10%` soft floor.

*Code pointers: [WeaponHandlingModel.cs](../Core/WeaponHandlingModel.cs), [RecoilController.cs](../Client/Runtime/RecoilController.cs).*

---

## 8. Game Integration, UI Overlays & Offline Verification

### Repository Split
The codebase is intentionally split into three independent projects so the entire physics engine can be studied, benchmarked, and audited in ~1 second with zero Unity dependencies:
1. **[Core/](../Core/)** (`ODT-PhysicallyAccurateRecoil.Core.dll`): Pure `.NET Standard 2.1` physics, ballistics, biomechanics, handling, rules registry, and UI preview solver.
2. **[Client/](../Client/)** (`ODT-PhysicallyAccurateRecoil.dll`): Thin BepInEx 5 bridge installing **32 verified Harmony patches** across three areas:
   - **Recoil Core (10 patches)**: Weapon equip/subscribe, parameter changes (deferring 3D mesh resynthesis until reload animations settle cleanly), firing/launcher hooks, 240 Hz fixed-update step, vanilla ADS camera double-rotation suppression, holster cleanup, mouse rotation measurement, and raid-exit disposal.
   - **Handling, Stamina & Movement (7 patches)**: Vanilla breath-kick suppression, optional removal of laser-pointer hip-fire magic, ADS speed and sway-spring updates (with `BetterSpring.Cache()`), sway factor multipliers, torque-equivalent `Physical.Aim`, and forward-walk recoil drag.
   - **Inspector, Spray Preview & 3D X-Ray UI (15 patches)**: Custom weapon attributes and hover compare deltas, 2D spray preview docking, attribute icon mapping, live `WeaponPreview` 3D mesh capture/eviction, stock-fold live refresh, and `CameraImage` / `CameraViewporter` bindings for native uGUI X-Ray.
3. **[Tests/](../Tests/)**: Standalone `.NET 10` verification suite running **2,056 assertions** (conservation, FPS invariance, 3D handling, two-arm biomechanics, locale-safe ammo sanitization, live `Mono.Cecil` Harmony target verification against `Assembly-CSharp.dll`) plus **54 strict mathematical/physical invariants** (`--audit-invariants --strict`) and 4 additional CLI auditors (`--audit-physics`, `--analyze-log`, `--audit-db`, `--audit-mods`).

### In-Game Tools & Native uGUI 3D X-Ray
- **Reworked Weapon Inspector & 2D Spray Preview**: Runs the exact same `Core` physics solver offline for any inspected or hovered weapon (substituting realistic rapid-tap cadence for semi-auto shotguns and carbines whose base-game fire rate is a placeholder `30-60 RPM`), displaying plain-English Vertical Climb, Horizontal Bounce, Kick Energy, Control Lock, role badges, and a docked 2D simulated burst chart.
- **Native uGUI 3D Physics X-Ray (`Alt+F9`)**:
  - In **Item Inspector, Weapon Modding, and Edit Preset**, each preview window owns an independent native uGUI X-Ray host (`XRayMeshGraphic` emitting every vector, arrow, ring, dot, and tag box into **1 batched GPU mesh** + pooled `TextMeshProUGUI` labels reusing the game's loaded `Bender` SDF font). Because it mounts directly inside the game's own Canvas hierarchy with **no nested `Canvas`**, multiple overlapping Inspector windows occlude each other pixel-for-pixel automatically, and Weapon Modding part dropdowns and tooltips draw cleanly over the X-Ray. Stationary previews skip mesh rebuilds completely (`0.00 ms` CPU idle).
  - In **Live First-Person View** (Hideout / Raid), the overlay projects real-time CoM depletion, live IK hands, BCG pulses, and optimal hand/LOP brackets onto the main camera.
  - Across both Preview and Live modes, **off-screen 3D anchors are strictly culled** so barrel/stock/hand tags vanish cleanly whenever they swing off-screen instead of clamping along the borders, and failed capture retries back off to `0.5 s`.
- **Physics Inspector & Live Recoil Visualizer (`Alt+F8`)**: Dedicated toggleable debug HUD with fixed-size ring buffers (completely disabled when closed for zero `OnGUI` overhead) plotting raw vs. compensated aim path, mouse input, hand/camera split, and live burst metrics.
- **External JSONC Overrides (`overrides/*.jsonc`)**: Ships `00-base.jsonc` (56+ third-party weapons and 9+ modded calibers) and loads any additional user/modder `.jsonc` or `.json` files alphabetically at startup.
- **Safety & Compatibility**: Non-local players/AI exit on a single reference check; compatible with **ODT-EngineFixes** `ViewmodelInterpolation` and **FOVFix**; cleanly dormant on FIKA Headless / batchmode hosts (`0` hooks installed) and paused automatically during Spectator/FreeCam; 5 consecutive caught runtime exceptions safely restore vanilla recoil and latch off until the next equip or raid.

*Code pointers: [RecoilPatches.cs](../Client/Patches/RecoilPatches.cs), [WeaponInspectorUi.cs](../Client/UI/WeaponInspectorUi.cs), [ModdingSprayPreviewOverlay.cs](../Client/UI/ModdingSprayPreviewOverlay.cs), [Weapon3DPhysicsOverlay.cs](../Client/UI/Weapon3DPhysicsOverlay.cs), [PreviewXRayUguiHost.cs](../Client/UI/PreviewXRayUguiHost.cs), [PhysicsDebugHud.cs](../Client/UI/PhysicsDebugHud.cs), [Tests/Program.cs](../Tests/Program.cs).*
