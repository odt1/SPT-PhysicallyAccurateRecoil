ODT-PhysicallyAccurateRecoil - Extensible Overrides Folder
==========================================================

Drop any number of *.jsonc (or *.json) files into this folder to extend or customize
Physically Accurate Recoil without conflicts or editing 00-base.jsonc.

How loading works:
  1. Built-in 00-base.jsonc loads first (updated automatically on mod updates).
  2. Every other *.jsonc and *.json file in this folder loads in alphabetical order
     (e.g. 10-my-weapon-pack.jsonc, 50-realism-patch.json, 99-personal.jsonc).
  3. Comments (// and /* */) and trailing commas are supported in both .jsonc and .json.
  4. Later files add to or override earlier files cleanly without replacing them.
  5. Mod updates NEVER overwrite or delete your custom override files.

Example drop-in file (save as e.g. 50-my-weapon-mod.jsonc):

{
  "schemaVersion": 1,
  "description": "Custom rules for My Weapon Pack",

  // Add or remove keyword rules (only specify lists you want to change)
  "rules": {
    "flowThroughSuppressors": {
      "add": ["my_flow_can_556"],
      "remove": []
    },
    "adjustableGasBlocks": ["my_custom_adj_block"]
  },

  // Override specific parts by EFT TemplateId (always beats automatic sensors)
  "partOverrides": {
    "660000000000000000000001": {
      "muzzleType": "MuzzleBrake",        // Bare | FlashHider | MuzzleBrake | Compensator | Suppressor | FlowSuppressor | BlastDiffuser
      "stockStyle": "Inline",             // Inline | DropComb | WireOrFolding | FoldedOrNone
      "isButtpad": false,
      "isRealButtstock": true,
      "bufferTubeTier": "Hydraulic",      // None | Standard | Enhanced | Hydraulic
      "gasBlockAdjustable": true,
      "foregripAngledBias": -0.5,         // -1.0 (pure vertical) .. 0.0 (hybrid) .. +1.0 (pure angled)
      "foregripCant45": 0.0,              // 0.0 .. 1.0 (45-deg canted anti-drift)
      "foregripEnclosed": 0.0,            // 0.0 .. 1.0 (enclosed thumbhole brace)
      "ignoreMod": false
    }
  },

  // Register custom weapon archetypes by TemplateId
  "weapons": {
    "660000000000000000000002": {
      "name": "My Custom Bullpup",
      "action": "ShortStrokePiston",      // DirectImpingement | ShortStrokePiston | LongStrokePiston | BalancedAction | ShortRecoilBarrel | ConstantRecoil | StraightBlowback | DelayedBlowback | RedirectedBolt | BoltAction | PistolTiltBarrel
      "boreOffsetMm": 19.0,
      "bcgMassKg": 0.41,
      "bcgHeightOffsetMm": 4.0,
      "bcgTravelMm": 92.0,
      "riflingTwistM": 0.178,
      "defaultStock": "Inline",
      "refBarrelIn": 16.0,
      "isSmoothbore": false,
      "isIntegrallySuppressed": false,
      "integralMuzzleType": "Bare",       // Optional non-slotted built-in brake/comp (e.g. AN-94 figure-8 brake, PPSh-41 shroud)
      "integralMuzzleRecoilPct": 0.0,
      "hasIntegralStock": false,
      "isBullpup": true,
      "allowExternalHyperburstScale": false,
      "bypassToVanilla": false
    }
  },

  // Register custom calibers
  "calibers": {
    "Caliber65Creedmoor": {
      "displayName": "6.5 Creedmoor",
      "matchTokens": ["65creedmoor", "6.5creed"],
      "defaultBulletMassG": 9.1,
      "defaultVelocityMps": 825.0,
      "defaultCartridgeWeightKg": 0.023,
      "defaultDiameterMm": 6.72,
      "isSmoothbore": false,
      "isPistolCaliber": false,
      "maxCaseEnergyJ": 3700.0,
      "maxPowderMassG": 2.95
    }
  }
}
