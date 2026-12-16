# TactiPulse team modules

TactiPulse is developed by three people. Each person owns one module with a small interface and keeps its implementation local. The shared `TactiPulseArena3D` behaviour coordinates the modules; it must not become the permanent home for every new feature.

## Developer 1 — Core / Arena

**Location:** `TactiPulse/Assets/TactiPulse/Scripts/Core/`, arena scenes, and editor scene-building tools.

Owns:

- arena configuration and spawn positions;
- run state, mission start/failure/completion, and reset;
- Preview/Execute state transitions and timers;
- extraction rules and progression between arenas;
- scene composition and build settings.

Interface to the other modules: stable arena state and configuration values. Combat should not decide scene progression, and Presentation should not change mission state.

Before hand-off, test scene load, restart, mission completion, arena bounds, and that the correct scene is enabled for builds.

## Developer 2 — Combat / AI

**Location:** `TactiPulse/Assets/TactiPulse/Scripts/Combat/` and gameplay portions of the runtime coordinator while migration is completed.

Owns:

- player movement and aiming rules;
- enemy patrol, facing, targeting, and firing;
- projectiles, damage, hazard drain, and health;
- cover collision and line-of-sight blocking;
- weapon timing, hit detection, parry, and combat balancing.

Interface to the other modules: combat inputs and deterministic combat results. Combat can request visual feedback but must not draw the HUD or choose colors.

Before hand-off, test movement at all arena edges, every side of each blocker, shots into and around cover, enemy patrols, hazard energy drain, player damage, enemy damage, and extraction unlock after all hostiles are defeated.

## Developer 3 — Presentation / UX

**Location:** `TactiPulse/Assets/TactiPulse/Scripts/Presentation/`, `Art/`, `Resources/TactiPulseArtLibrary.asset`, `Resources/Fonts/`, and presentation portions of the runtime coordinator while migration is completed.

Owns:

- approved arena, character, hazard, extraction, and HUD art;
- theme colors, typography, layout, reticle, hit marker, targeting indicators;
- muzzle flash, projectile trail, impacts, damage feedback, and animation polish;
- 3D character pose, camera framing and visual resolution across Full HD, QHD, 4K and 4:3;
- accessibility and gameplay readability.

Interface to the other modules: display state and short feedback requests. Presentation reads gameplay state; it does not calculate damage, enemy health, or mission completion.

Before hand-off, test 1920×1080, 2560×1440, and 3840×2160; confirm that soldiers stand upright and hold their rifles, the whole deck stays in frame, hazard discs match their damage area, blockers match the arena, no permanent rings appear under soldiers, and combat effects never hide the player or target.

## Shared workflow

1. Pull `main` before starting.
2. Create a branch named `feature/<module>-<change>`.
3. Change one primary module per branch.
4. Commit Unity assets with their `.meta` files.
5. Do not commit `Library`, `Temp`, `Logs`, builds, downloaded ZIPs, or entire source asset packs.
6. Add concise test steps to the pull request.
7. The owner of an affected module reviews the pull request before merge.

If work crosses modules, agree on the interface first. One developer changes the providing module; the other consumes that interface in a separate commit. This keeps the seam reviewable and prevents three people from repeatedly editing the same file.

## Current migration note

The first vertical slice began as one fast prototype in `TactiPulseArena3D.cs`. Module extraction is now in progress:

- tuning and arena constants have moved to `Core/TactiPulseArenaConfig.cs`;
- deterministic damage and volume/raycast calculations have moved to `Combat/TactiPulseCombatRules.cs`;
- shared visual tokens have moved to `Presentation/TactiPulseTheme.cs`.

New work belongs in its module. Existing runtime methods can be moved out incrementally while preserving the playable scene.
