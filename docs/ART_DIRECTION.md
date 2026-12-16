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

- The arena is a 3D URP scene with a readable elevated tactical camera.
- Use humanoid character meshes for the operative and hostile squad; avoid flat character billboards for the primary combatants.
- Frame the combat footprint as an urban training district with low-rise facades, street props, cover and readable lanes.
- Keep the first environment pass lightweight and procedural; replace blockout geometry with licensed, optimized environment assets as they are approved.
- Use Shader Graph for the preview grid, scan wipe, emissive borders, and damage vignette where supported by the active URP renderer.
- Use Unity's Particle System for parry rings, reflected trails, impacts, and the core-secured pulse.
- Use TextMesh Pro for all interface text.
- Build HUD components as reusable prefabs with nine-sliced original panel sprites.
- Keep gameplay telegraphs in world space and persistent HUD information in a screen-space canvas.
- Use a shared design-token asset for palette, typography sizes, spacing, animation timings, and glow intensity.

The first human-character pass uses the included Quaternius Universal Base Characters (CC0) models. These are stylized base meshes, not photorealistic tactical soldiers. The final art pass should add licensed tactical clothing, weapons, PBR materials and a higher-detail urban environment without changing the game rules.

## Required first-pass assets

1. Player triangle sprite and parry ring
2. Core sprite with idle and secured states
3. Emitter sprite with charge and disabled states
4. Explosion, laser, and projectile telegraphs
5. Three cover-block silhouettes
6. Preview-grid material
7. Score, timer, combo, and energy HUD prefabs
8. Results cards and leaderboard rows
9. Warning, parry, core, route, and damage icons
10. Screen transitions for Preview, Execute, Damage, and Core Secured

## Acceptance criteria

- A first-time observer can identify the player, objective, danger, and parryable attack without reading instructions.
- The Preview and Execute states are visibly different within one frame.
- The HUD never obscures a valid route or active hazard.
- Screens remain readable at 16:9 desktop and common booth resolutions.
- Color-blind players can distinguish gameplay states using shape and motion.
- All source files, fonts, icons, textures, and audio are original or included under documented compatible licenses.
