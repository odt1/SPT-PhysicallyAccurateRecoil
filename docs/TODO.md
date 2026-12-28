# Physically Accurate Recoil - Backlog & Future Roadmap

Items intentionally deferred from the current pass so core gunplay, 3D X-Ray clarity, code modularity, and documentation ship cleanly first.

## 1. Total Thermal Mechanic Overhaul

- Model real barrel, chamber, and suppressor thermal state from EFT's live weapon heat (`MalfState.Overheat` and firing cadence) instead of a quick one-line multiplier.
- Separate thermal behavior by barrel profile (thin pencil vs heavy bull/fluted barrels) and suppressor type (high-heat baffled cans vs cooler flow-through cans).
- Drive gas expansion / cyclic rate / Stage 2 bolt-carrier velocity ramp as chamber and baffle temperatures climb during sustained fire.
- Model heat dissipation curves (convection cooling between bursts, open handguard vs enclosed shroud cooling) and optional thermal sway/mirage feedback.

## 2. 2D Modding Spray Preview Stance & Posture Switcher

- Add clickable stance and posture pills (`Stand`, `Crouch`, `Prone`, `Bipod`, `Hip`, `L-Swap`) to the header of the docked 2D spray preview card in Weapon Modding and Edit Preset.
- Let players compare how heavy LMGs, long-LOP sniper builds, canted foregrips, and short CQB carbines behave across stances directly inside the modding screen without entering the Hideout range.

## 3. Smart X-Ray Auto-Fade When Scoped (PiP ADS)

- Add an F12 toggle to automatically fade out the Main-Camera 3D Physics X-Ray overlay whenever aiming through a magnified PiP optic (and restore it cleanly on un-ADS), preventing overlay clutter inside zoomed reticles during live testing.

## 4. WebGL 3D Visualizer Polish (`docs/visualizer.html`)

- Add interactive Stock Length-of-Pull (LOP) and Foregrip axial-slide sliders mirroring live `WeaponCustomizer` geometry changes right in the browser.
- Sync the browser demo with the latest rigid `HandsHierarchy` palm-center anchors and add presets showcasing `M1A S.A.S.S.` (cramped vs extended LOP), `SA-1` (over-bore carry handle), and unmodded vs kitted `PKM`.
- Publish via GitHub Pages so players can open the interactive PAR vs Vanilla 3D physics comparison directly from the README and release pages.
