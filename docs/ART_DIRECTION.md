# TactiPulse Art Direction

## Reference and originality

The primary visual reference is Ilia Shorin's [UI/UX Game Concept | SCI-FI GAME](https://www.behance.net/gallery/218751523/UIUX-Game-Concept-SCI-FI-GAME).

The project owner has confirmed that permission was received to use the reference. TactiPulse will use its complete visual language—including information hierarchy, restrained science-fiction atmosphere, technical framing, condensed typography, HUD placement, state changes, scan-line treatment, alert states, and motion principles—within the scope granted by the creator. Keep the permission record available for hackathon review. Do not publicly redistribute source material or claim ownership beyond what that permission allows.

## Visual statement

**A dark competitive simulation that becomes readable before it becomes decorative.**

The arena should feel like a tactical system rather than a generic neon arcade. The normal view is solid, dark, and precise. During the three-second preview, the arena temporarily transforms into a mint holographic analysis layer. Execution restores weight and contrast. Perfect parries produce the brightest visual moment in the game.

## Original palette

| Role | Color | Usage |
| --- | --- | --- |
| Deep ink | `#070B0F` | Background and negative space |
| Panel black | `#0D1519` | HUD panels and arena surfaces |
| Analysis mint | `#64E8BE` | Preview paths, scan lines, safe information |
| Player cyan | `#38CFE2` | Player, parry rings, interaction feedback |
| Objective gold | `#F6C85F` | Cores, rewards, high-value information |
| Danger coral | `#FF5C68` | Damage, explosions, critical warnings |
| Soft white | `#E9F3F1` | Primary text and neutral icons |
| Muted slate | `#72848A` | Secondary text and inactive states |

Color must never be the only signal. Danger uses circles and warning triangles, parryable attacks use rings, objectives use hexagons, and the player uses a directional triangle.

## Typography

- Use one licensed condensed sans-serif family for headings, timers, and scores.
- Use a neutral sans-serif for instructions and supporting statistics.
- Generate TextMesh Pro font assets inside Unity and include the applicable font license.
- Use uppercase sparingly for short, urgent labels such as `PREVIEW`, `EXECUTE`, and `CRITICAL`.
- Do not use tiny decorative text. Essential booth information must remain readable from several feet away.

## Gameplay states

### Preview

- Desaturate the solid arena.
- Reveal a mint wireframe grid and thin technical borders.
- Draw upcoming danger zones, laser rotations, and projectile paths.
- Place the three-second timer at the top center.
- Use a left-to-right scan wipe when entering the state.

### Execute

- Restore solid arena materials and deeper contrast.
- Keep only information needed for immediate action.
- Show score at the upper left, timer at the top center, combo at the upper right, and energy at the bottom center.
- Remove decorative overlays that compete with hazards.

### Perfect parry

- Expand a cyan ring from the player.
- Add an 80–100 ms hit pause.
- Reflect the projectile with a bright directional trail.
- Display a compact `PERFECT PARRY` label near the interaction rather than covering the arena.

### Damage and critical energy

- Use a brief coral edge vignette and directional impact indicator.
- Avoid persistent full-screen red filters.
- At one remaining energy point, pulse the energy indicator and add a restrained warning line.

### Core secured

- Turn the objective from gold to white for the instant of capture.
- Send a gold pulse through the arena geometry.
- Freeze the timer and transition quickly to the next arena.

## Shape language

- **Player:** directional triangle
- **Core:** segmented hexagon
- **Emitter:** circular module with a distinct center
- **Explosion:** broken circular boundary with warning triangle
- **Laser:** solid cone with a clear rotation arrow during Preview
- **Parryable projectile:** cyan orb with concentric ring trail
- **Cover:** heavy asymmetric blocks with a single illuminated edge
- **HUD frames:** original clipped-corner panels and thin mint keylines

The project may use diamonds and hexagons as a shared family, but it must develop its own proportions, corner cuts, spacing, and iconography.

## Unity implementation direction

The project began as a 2D sprite concept. The playable game is now a 3D URP scene; this section describes the current direction and how it is implemented today.

- Build the arena as a 3D scene viewed through a tilted, narrow-FOV perspective tactical camera that keeps the whole deck in frame at every aspect ratio.
- The setting is a gritty sci-fi training facility: worn PBR metal and concrete (Poly Haven, CC0), cool overhead fluorescents, warm work lights on the back wall, light fog and HDRI reflections, then neutral tonemapping, bloom on the signal colours, a teal-shadow / warm-highlight grade and a vignette. Reduced effects also removes film grain and chromatic aberration.
- Use animated 3D characters for the combatants, never flat billboards. Both sides are CC0 Quaternius humanoids with bone-attached armour (helmet, visor, chest rig, backpack, pads), animated with the CC0 Universal Animation Library: the operative wears pale plate with a mint visor, hostiles dark suits with oxblood plate and red visors.
- Cover, laser emitters, turrets, sliding cover and the extraction core are physical 3D volumes. Thin muted mint edges outline cover so the rusted plate keeps its volume.
- The damaging area of a hazard is exactly the disc that is drawn for it; a bright emitter ring marks its edge.
- Weapons feel physical: muzzle flash that lights the surroundings, smoke, ejected brass cells that bounce, sparks and scorch marks on impact, a small camera kick. Cover is chest high so it visibly stops rifle-height shots.
- Movement reads as weight: acceleration and braking, legs that follow the travel direction while the torso holds the aim, slower strafing and backpedalling.
- The facility is alive but calm: drifting dust, venting steam, one flickering tube (disabled by reduced effects for photosensitive players) and an alarm beacon that turns mint when extraction opens.
- Keep gameplay telegraphs in world space (patrol routes, targeting beams, laser gates, hazards) and persistent information in the screen-space HUD. World labels sit above the characters' heads.
- Keep colours in the shared theme tokens (`TactiPulseTheme`).

Planned, not yet implemented: Shader Graph preview grid and scan wipe, Particle System effects, TextMesh Pro text and HUD prefabs. Today the effects are runtime primitives, line and trail renderers and short-lived point lights, and the HUD is immediate-mode GUI with the Oswald font.

## Required first-pass assets

The original 2D sprite list (player triangle, core, emitter and cover sprites) has been replaced by runtime 3D geometry. The remaining items below are still open:

1. Preview-grid material
2. Score, timer, combo, and energy HUD prefabs
3. Warning, parry, core, route, and damage icons
4. Animated character set (idle, walk, aim, fire, hit, defeat)

## Acceptance criteria

- A first-time observer can identify the player, objective, danger, and parryable attack without reading instructions.
- The Preview and Execute states are visibly different within one frame.
- The HUD never obscures a valid route or active hazard.
- Screens remain readable at 16:9 desktop and common booth resolutions.
- Color-blind players can distinguish gameplay states using shape and motion.
- All source files, fonts, icons, textures, and audio are original or included under documented compatible licenses.
