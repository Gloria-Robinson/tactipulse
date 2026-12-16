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
- `../Resources/Art/TactiPulseArena.png` — clean arena background used by the current playable build.
- `../Resources/Art/TactiPulseOperative.png` — original player operative.
- `../Resources/Art/TactiPulseHostile.png` — original hostile operative.

## Integrated 3D arena slice

The downloaded Standard MegaKit was verified as CC0 and a focused subset is now stored under
`../Resources/SciFiKit/`. The playable `TactiPulseArena3D` scene uses:

- `Platform_Squares` and `Platform_Metal` for the combat deck.
- `WallAstra_Straight_Flat` and the Astra corner module for the perimeter.
- `Prop_Crate3`, `Prop_Crate4`, and `Prop_Barrel_Large` as physical cover.
- `Prop_Computer` and `Prop_Light_Floor` for the extraction terminal and signal lighting.
- `Alien_Cyclop` and `Alien_Scolitex` as the first 3D hostile silhouettes.

The original license is preserved at `../../ThirdParty/Quaternius/License_Standard.txt`.

The CC0 Universal Base Characters pack is also integrated under `../Resources/Characters/`.
`Superhero_Male_FullBody` is now the operative's humanoid rig, with additional project-owned
helmet, visor, chest armor, and pulse-rifle geometry layered on top. Its license is preserved at
`../../ThirdParty/QuaterniusUniversalCharacters/License_Standard.txt`.


## Human-character and urban-environment first pass

The current visual implementation now instantiates the included CC0 humanoid FBX models for the operative and hostile squad instead of the former flat character sprites. A procedural urban perimeter blockout adds low-rise facades, lit windows, road markings, a utility-van silhouette and concrete barriers. This is a lightweight placeholder environment intended to establish scale and composition; it is not a photorealistic town asset pack.

Next art pass:
- replace or upgrade the base humanoids with licensed tactical operative and soldier models;
- add rigged locomotion, aiming, firing, hit and defeat animations;
- replace procedural facades and vehicle silhouettes with a compatible URP urban environment pack;
- verify WebGL memory, draw calls, texture compression and shader compatibility;
- preserve all third-party license files and record asset provenance.
