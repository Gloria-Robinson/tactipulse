# TactiPulse visual resource plan

Behance screenshots supplied by the project owner remain the primary visual reference. Third-party resources are implementation inputs only and must be restyled to the approved graphite, emerald, red, and lime art direction.

## Selected resources

- **Quaternius Modular Sci-Fi MegaKit (Standard)** — modular floors, walls, doors, columns, and props for the arena. CC0 1.0. Original: https://quaternius.com/packs/modularscifimegakit.html
- **Quaternius Sci-Fi Essentials Kit** — weapons, robots, enemies, and sci-fi props. Verify the license file included with the selected download before importing. Original: https://quaternius.com/
- **Quaternius Universal Base Characters (Standard)** — rigged humanoid bases for the player and hostile operatives. CC0 1.0. Original: https://quaternius.com/packs/universalbasecharacters.html
- **Quaternius Universal Animation Library** — locomotion, combat, idle, and weapon animations for retargeting. Verify the included license file before importing. Original: https://quaternius.com/

## Deferred resources

- HoloShield, TexturePanner, and RadialProgressBar are useful references, but their original implementations target older Unity pipelines. Recreate the required effects in Unity 6/URP or port only after an isolated compatibility test.

## Project-owned assets

- `TactiPulseArenaTarget.png` — approved gameplay target.
- The 2D sprite concept art that used to live in `../Resources/Art/` (arena, operative, hostile,
  top-down characters, hazard and extraction sprites) was removed once the game became fully 3D;
  it remains in git history.

## Integrated 3D arena slice

The downloaded Standard MegaKit was verified as CC0 and a focused subset is now stored under
`../Resources/SciFiKit/`. The playable `TactiPulseArena3D` scene uses:

- `Prop_Crate3`, `Prop_Crate4`, `Prop_Barrel_Large` and `Prop_Computer` as corner props.

The deck, perimeter walls, cover blocks and extraction core are now built from primitives at
runtime. The unused `Platform_*`, `WallAstra_*`, `Prop_Light_Floor` and `Alien_*` models and the
unused `T_Superhero_Male_Light` texture were removed so that builds ship only what the game loads.

The original license is preserved at `../../ThirdParty/Quaternius/License_Standard.txt`.

The CC0 Universal Base Characters pack is also integrated under `../Resources/Characters/`.
`Superhero_Male_FullBody` is the operative and the hostiles (imported as Humanoid), with
project-owned helmet, visor, chest rig, backpack, pads and rifles attached to the bones at runtime. Its license is preserved at
`../../ThirdParty/QuaterniusUniversalCharacters/License_Standard.txt`.

## Gritty facility pass (CC0)

- **Quaternius Universal Animation Library (Standard)**, CC0 1.0, from
  https://quaternius.itch.io/universal-animation-library. `UAL1_Standard.fbx` (22.7 MB, 43 clips)
  is stored under `../ThirdParty/QuaterniusUAL/` with its `License_Standard.txt`. The game uses
  `Idle_Loop`, `Walk_Loop`, `Jog_Fwd_Loop`, `Pistol_Idle_Loop`, `Pistol_Aim_Neutral`,
  `Pistol_Shoot`, `Hit_Chest` and `Death01`, retargeted through Humanoid avatars. The file is
  large for plain git; consider Git LFS before committing it.
- **Poly Haven textures and HDRI**, CC0 1.0, provenance and authors in
  `../ThirdParty/PolyHaven/LICENSE.txt`: `metal_plate` (deck), `green_metal_rust` (cover),
  `metal_plate_02` (wall panels), `concrete_floor_worn_001` (facility floor) at 1K, and
  `hangar_interior` (1K HDR, reflections). They live under `../Art/`; the metal/roughness/AO
  maps were repacked into URP's mask layout (R metallic, G occlusion, A smoothness).
- `Editor/TactiPulseArtSetup.cs` configures the importers, builds the materials under
  `../Art/Materials/` and writes `../Resources/TactiPulseArtLibrary.asset`, the only path by
  which runtime code reaches these assets.
