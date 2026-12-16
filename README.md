# TactiPulse

**See the danger. Choose a route. Survive the execution.**

TactiPulse is a short, browser-based esports challenge for fans at a Cloud9 event booth. Each player gets a few seconds to study a tactical arena before the simulation goes live. They must remember the safe route, move toward the core, parry incoming attacks, avoid hazards, and decide when a risky shortcut is worth taking.

A complete run contains three increasingly difficult arenas and lasts less than three minutes. The controls are intentionally simple, but strong scores require observation, timing, movement, and fast decisions.

TactiPulse is being created for **Category 3: Event Mini Game** in the [Cloud9 x JetBrains: Sky's The Limit Hackathon 2026](https://cloud9.devpost.com/).

## Why this game works at an event booth

- A first-time player can understand the objective in seconds.
- A run is short enough to keep a booth queue moving.
- Preview information creates a real memory and decision-making challenge.
- Timing-based parries and route choices give skilled players room to improve.
- Immediate results and a local leaderboard encourage “one more run.”
- The game works in a browser and does not require the player to create an account.

## The game in one round

Every arena alternates between two clear states:

### 1. Preview

For approximately three seconds, the arena becomes a holographic tactical display. The player can inspect:

- the core location;
- the available routes and cover;
- upcoming explosions and rotating lasers;
- projectile emitters and predicted attack paths;
- optional high-risk pickups or shortcuts.

The player cannot simply follow permanent arrows. They must read the arena, choose a plan, and remember the useful information before it disappears.

### 2. Execute

The solid arena returns and the timer starts. Most preview information is removed. The player must:

- move through the arena and reach the core;
- avoid explosions, laser sweeps, and other telegraphed hazards;
- parry marked projectiles inside a precise timing window;
- use cover or disable emitters when that is safer than rushing;
- decide whether extra points are worth additional risk.

Securing the core completes the arena. Failing the timer or losing all energy ends the run. The next arena introduces tighter timing, less obvious routes, or overlapping threats rather than adding complicated controls.

## Complete player journey

1. **Welcome** — enter a nickname and see the controls and one-sentence objective.
2. **Arena 1: Learn** — understand Preview, movement, hazards, and core capture.
3. **Arena 2: Adapt** — combine route memory with parry timing and cover.
4. **Arena 3: Clutch** — solve the hardest layout under overlapping pressure.
5. **Results** — receive a score, supporting statistics, and an earned performance title.
6. **Leaderboard** — compare the run with other booth players and see the points needed to move up.

The booth operator can reset the experience immediately for the next visitor. The core game and leaderboard are designed to work without a continuous internet connection.

## Current playable controls

- **Move:** `WASD` or arrow keys
- **Aim:** mouse
- **Fire:** left mouse button, `Space`, or `F`
- **Parry cyan shots (Arena 2+):** `Q` or right mouse button
- **After a run:** `R` retries with the same nickname, `Enter` hands over to the next player
- **Welcome screen:** type a nickname, pick a difficulty (`Up`/`Down` or click: Recruit, Operative, Elite), `Tab` to search a country (optional, remembered for the booth), `Enter` to start
- **Settings:** `M` toggles sound, `V` toggles reduced effects (no screen shake, softer flashes); hold `Ctrl` on the welcome screen. Both are remembered.
- **Booth operator:** `F10` returns to the welcome screen at any time, `Shift+F12` clears the leaderboard

Difficulty is a multiplier profile over the authored arenas (`Scripts/Core/TactiPulseDifficulty.cs`): preview length, time limit, enemy fire rate, shot speed, damage taken and a score multiplier (Recruit x0.75, Operative x1, Elite x1.5). Every profile keeps the worst-case run under three minutes. Leaderboard rows show country and difficulty.

Score values and performance-title rules live in `Scripts/Core/TactiPulseScoring.cs`; arena tuning lives in `Scripts/Core/TactiPulseArenaStages.cs`.

The arena is a 3D gritty sci-fi training facility seen through a tilted perspective tactical camera: PBR metal deck plates, rusted cover, concrete bulkheads, real-time shadows, practical lights, fog, HDRI reflections and a post-processing stack (tonemapping, bloom, colour grading, vignette). The operative and the hostiles are armoured CC0 Quaternius humanoids animated with the CC0 Quaternius Universal Animation Library: they idle, walk and jog at their real ground speed, raise and fire their rifles, flinch when hit and play a death animation. The operative stays inside the arena and cannot pass through the three authored cover volumes. Hostiles patrol, face their travel or firing direction, stop shooting when cover blocks line of sight, and fire red projectiles when the player is exposed. Player and hostile projectiles collide with cover. Movement has weight: the operative accelerates, brakes, slides along cover, and can aim with the mouse in one direction while moving in another; the legs turn toward the travel direction while the torso stays on the aim, moving away from the aim plays the walk backwards, and strafing and backpedalling are slower than running forward. Hostiles ease through their patrol corners, track the operative while strafing, and hold fire until their rifle is on target. Every shot has a muzzle flash that lights the scene, gun smoke, a spent energy cell that bounces on the deck, a camera kick and a layered report with room echo; hits throw sparks and leave scorch marks on cover. Barricades are chest high, so the cover visibly stops rifle-height shots. Dust drifts in the light, steam vents from a pipe and a floor grate, a fluorescent tube flickers (not with reduced effects), and the bay-door alarm beacon turns from amber to mint once the arena is clear. Standing inside a red hazard disc drains suit energy continuously; the damage area is exactly the drawn disc. After all hostiles are eliminated, reach the green extraction core to finish the arena.

Gamepad input may be added after keyboard play is stable. Mobile touch controls are not part of the first hackathon scope.

## Automated tests

Game rules live in the `TactiPulse` assembly as plain C# with no scene objects, and are covered by 53 EditMode test cases (43 test methods, two of them parameterised) in `Assets/TactiPulse/Tests/EditMode`: run clock transitions, score components and multipliers, streaks, title rule order, leaderboard ranking and tie-breaks, the three-minute limit for every difficulty, arena difficulty ordering, country search, menu layout at common resolutions, cover hit detection, ground-plane hit/hazard radius checks, locomotion rules (hip turn and backpedal with hysteresis, strafe and backpedal speed, the hostile fire cone), frame-time statistics, and that the art library is complete and its post-processing profile is an asset with bloom (so build stripping keeps it).

A further 17 PlayMode tests in `Assets/TactiPulse/Tests/PlayMode` load the real scenes and drive them with simulated keyboard input: the operative, hostiles, deck and extraction core are 3D meshes with no sprites (booth and prototype scenes), hostiles hold rifles instead of standing in a T-pose, rifle fire eliminates a hostile, a hazard drains energy only inside its visible disc, movement accelerates and brakes, the operative keeps aiming while strafing and backpedalling, sustained fire reuses pooled effects without leaking materials, the facility's dust, steam and alarm beacon are live, WASD and arrow movement, preview freeze, arena progression, a full run landing on the leaderboard, and every reset path (`Enter`, `R`, `F10`, `Shift+F12`). Real booth scores are backed up and restored around each test. (Unity's test runner also reports two Input System package integration tests in the PlayMode run.)

Run them from **Window > General > Test Runner**, or headless:

```bash
Unity -batchmode -nographics -projectPath TactiPulse -runTests -testPlatform EditMode -testResults editmode.xml
Unity -batchmode -nographics -projectPath TactiPulse -runTests -testPlatform PlayMode -testResults playmode.xml
```

## Web build

Requires the **WebGL Build Support** module for Unity 6000.6.12f1. Build from **TactiPulse > Build Web**, or headless:

```bash
Unity -batchmode -nographics -projectPath TactiPulse -buildTarget WebGL -executeMethod TactiPulse.EditorTools.TactiPulseWebBuild.Build
```

The build lands in `TactiPulse/Builds/WebGL` (git-ignored). It uses Gzip with a decompression fallback, so any static host works. To play locally: `python3 -m http.server 8080` inside that folder, then open http://127.0.0.1:8080.

## Submission materials

- [docs/DEMO_VIDEO_SCRIPT.md](docs/DEMO_VIDEO_SCRIPT.md): timed shot list for the under-three-minute video
- [docs/DEVPOST_SUBMISSION.md](docs/DEVPOST_SUBMISSION.md): Devpost form draft
- [docs/JETBRAINS_CASE_STUDY.md](docs/JETBRAINS_CASE_STUDY.md): JetBrains workflow case study draft

## Scoring and replay value

The score rewards more than raw reaction speed. A player can improve by learning routes, timing parries, avoiding damage, collecting risk rewards, and finishing with time remaining.

Planned score components include:

- cores secured;
- time remaining;
- perfect parries;
- disabled emitters;
- optional risk pickups;
- combo or streak bonuses;
- no-damage arena bonuses;
- damage penalties.

The exact values will live in one shared configuration so the game, results screen, tests, and documentation always use the same rules.

## Evidence-based results

Every claim on the results screen must be supported by events recorded during the run. Scores, statistics, leaderboard messages, and performance titles are never assigned randomly.

- **Cores secured** — completed arenas whose core was reached before the execution timer expired.
- **Perfect parries** — valid inputs inside the configured perfect-parry window around predicted impact time.
- **Hits taken** — accepted damage events after invulnerability and duplicate-collision checks.
- **Route efficiency** — `shortest valid route distance / actual distance travelled × 100`, capped at 100% and calculated for completed arenas.
- **Final score** — the documented rewards earned during the run minus documented penalties.
- **Points to the next rank** — the difference between the player's score and the relevant leaderboard score, using consistent tie-breaking rules.

Performance titles come from a deterministic, ordered rule table. For example, **Clutch Architect** can require all three cores plus a defined route-efficiency threshold. The results screen will display the supporting measurements so the player understands both the title and how to improve.

## Visual direction

TactiPulse uses a dark, competitive science-fiction interface inspired by Ilia Shorin's [UI/UX Game Concept | SCI-FI GAME](https://www.behance.net/gallery/218751523/UIUX-Game-Concept-SCI-FI-GAME).

The project owner has confirmed that permission was received to use this reference. The permission record should be retained for hackathon review, and any reference material or source asset must be used only within the scope granted by its creator.

The reference informs the complete visual system:

- dark environments with restrained green and mint illumination;
- condensed tactical typography and strong information hierarchy;
- clipped technical frames, thin keylines, scan lines, and HUD clusters;
- holographic Preview overlays and wireframe analysis graphics;
- cyan parry feedback, gold objectives, and coral critical warnings;
- responsive transitions, pulses, glitches, and impact effects;
- compact results cards that connect every title to visible evidence.

The goal is a coherent game experience, not a collection of decorative screens. During **Preview**, the arena becomes a mint holographic analysis layer. During **Execute**, decorative information recedes so hazards and movement remain readable. A perfect parry creates the brightest cyan moment; damage uses a short coral edge warning; securing a core sends a gold pulse through the arena.

Detailed implementation notes, palette values, shape language, and accessibility rules are in [docs/ART_DIRECTION.md](docs/ART_DIRECTION.md).

## Accessibility and booth readability

- Color is never the only gameplay signal.
- Objectives, hazards, parryable attacks, and the player use different shapes and motion.
- Essential text remains readable from several feet away on a 16:9 display.
- The HUD must not cover a valid route or active threat.
- Effects are brief and controlled so scan lines, glow, and glitches do not hide gameplay.
- Audio reinforces important events but is not required to understand them.

## Technology

- Unity 6.6 (`6000.6.12f1`)
- Universal Render Pipeline with the 3D Universal renderer (soft shadows, SSAO, 4x MSAA, HDR) and a runtime post-processing volume. `TactiPulse/Configure 3D Renderer` sets this up and every build runs it
- C# for gameplay and application logic; the arena, characters, cover, hazards and effects are built at runtime from primitives, CC0 FBX models and CC0 PBR materials
- Humanoid animation through the Playables API (`TactiPulseCharacterRig`): a locomotion mixer under an upper-body weapon layer. `TactiPulse/Configure Art` sets up the importers, avatars, clips and materials and every build runs it
- Runtime effects use `LineRenderer`, `TrailRenderer`, short-lived point lights and emissive primitives (no Shader Graph or Particle System assets yet)
- Immediate-mode GUI (`TactiPulseHud`) with the Oswald font for the HUD, menus, results and leaderboard (no TextMesh Pro or UI prefabs yet)
- Unity Input System for keyboard and mouse
- Web Build Support for browser deployment
- JetBrains Rider as the primary C# IDE
- JetBrains Air with Codex for assisted development and change review
- Unity Cloud for the shared organization and project
- GitHub for source control and collaboration

Using Rider and JetBrains Air is part of the documented hackathon workflow; it does not replace Unity. Unity renders and runs the game, Rider edits the C# project, and GitHub stores the shared source and assets.

## Project status

The full booth loop is playable in `Assets/Scenes/TactiPulseArena3D.unity` (the only scene in the Web build): welcome screen with nickname, difficulty and country; three arenas (Learn, Adapt, Clutch), each with Preview then Execute; patrolling hostiles with cover-aware line of sight; pulsing hazards, laser gates, destructible turrets, preview-only mines and sliding cover; parry; extraction; evidence-based results and titles; the offline leaderboard; retry, next-player and operator resets; mute and reduced-effects settings.

The arena, operative, hostiles, cover and extraction core are 3D. `Resources/` holds only assets the game loads. Effects are pooled (four shared particle systems, pooled pulses and flashes, cached materials, a fixed ring of scorch marks), so sustained fire allocates nothing; at the end of each run the game logs its frame times (`[TactiPulse] Run frame time: …`). The WebGL build holds 60 fps (p95 17.0 ms) in Chrome on an integrated Intel Arc GPU. `TactiPulsePrototype.unity` is the earlier Phase 1 slice and is kept for reference only.

## Getting started

### Requirements

- Unity Hub
- Unity Editor `6000.6.12f1` for your operating system and processor
- Web Build Support module
- Git
- JetBrains Rider (recommended)

### Open the project

1. Clone the repository:

   ```bash
   git clone git@github.com:Gloria-Robinson/tactipulse.git
   cd tactipulse
   ```

2. Open Unity Hub.
3. Select **Projects → Add/Open**.
4. Choose the `TactiPulse` directory inside the repository.
5. Allow Unity to import packages and create its local generated directories.
6. Open `Assets/Scenes/TactiPulseArena3D.unity` and press **Play**.

`Library`, `Temp`, `Logs`, build output, and IDE-generated files must not be committed.

### How teammates connect this Unity project

The Unity project is not transferred through a special Unity file. The shared project is the `TactiPulse/` directory stored in Git.

1. Install the exact Unity Editor version listed in `TactiPulse/ProjectSettings/ProjectVersion.txt` (`6000.6.12f1`).
2. Clone this repository, or run `git pull --rebase origin main` if it is already cloned.
3. In Unity Hub choose **Add/Open project from disk** and select the repository's `TactiPulse` directory—not the repository root and not a newly created blank project.
4. Let Unity regenerate `Library`, `Temp`, and local IDE files.
5. Open `Assets/Scenes/TactiPulseArena3D.unity`.

Do not create three separate Unity projects and copy assets between them. All three developers work from clones of the same Git repository. Scenes, scripts, project-owned art, required settings, and every matching `.meta` file are committed. Generated folders and the original downloaded asset-pack ZIPs remain local.

Unity Cloud is optional for editor services. If a teammate has access to the **TactiPulse Studio** organization, they can sign into Unity Hub with the invited Unity account and connect the opened project to the existing cloud project. Git remains the source of truth for code and assets; creating a new personal Unity Cloud project is not required.

## Repository structure and module ownership

```text
tactipulse/
├── TactiPulse/
│   ├── Assets/
│   │   ├── Scenes/
│   │   │   ├── TactiPulseArena3D.unity      # Current playable arena
│   │   │   └── TactiPulsePrototype.unity    # Earlier prototype scene
│   │   └── TactiPulse/
│   │       ├── Design/                      # Target image and resource plan
│   │       ├── Editor/                      # Scene builder/editor tooling
│   │       ├── Resources/
│   │       │   ├── Art/                     # Legacy 2D art, no longer referenced
│   │       │   ├── Characters/              # Focused character source assets
│   │       │   ├── Fonts/                   # HUD font and license
│   │       │   └── SciFiKit/                # Focused CC0 arena asset subset
│   │       ├── Scripts/
│   │       │   ├── Core/                    # Arena configuration and run orchestration
│   │       │   ├── Combat/                  # Damage, collision, AI and projectile rules
│   │       │   ├── Presentation/            # HUD, theme colors, audio and UI scaling
│   │       │   └── TactiPulseArena3D.cs     # Runtime coordinator being reduced during migration
│   │       └── ThirdParty/                   # Preserved third-party licenses
│   ├── Packages/                            # Unity package manifest and lock file
│   └── ProjectSettings/                     # Shared Unity project configuration
├── docs/
│   ├── ART_DIRECTION.md                     # Visual system
│   └── TEAM_MODULES.md                      # Three-person ownership and workflow
├── .gitignore
└── README.md
```

The runtime interface is deliberately divided into three modules:

1. **Core / Arena** owns scene lifecycle, arena configuration, objective state, spawn positions, and run flow.
2. **Combat / AI** owns player movement rules, enemy patrol and targeting, damage, cover collision, hazards, and projectiles.
3. **Presentation / UX** owns arena art, characters, HUD, reticle/hit marker, VFX, animation feedback, resolution, and readability.

Detailed ownership, test expectations, and safe hand-off rules are in [docs/TEAM_MODULES.md](docs/TEAM_MODULES.md).

## Collaboration

The Unity Cloud project is named **TactiPulse** under the **TactiPulse Studio** organization. Source code and Unity assets are shared through this GitHub repository. Contributors must commit Unity assets together with their corresponding `.meta` files.

Before starting work:

```bash
git pull --rebase origin main
```

Use focused commits, do not commit generated Unity folders, and confirm that the project opens without console errors before pushing. Never commit passwords, access tokens, private email messages, or the creator's permission record to a public repository unless publication was explicitly authorized.

With three developers, each person should work on a short-lived branch from `main`:

```bash
git switch main
git pull --rebase origin main
git switch -c feature/<module>-<change>
```

Prefer one module per branch. Avoid having two people edit the same Unity scene simultaneously because `.unity` YAML conflicts are difficult to review. Before handing off, commit the asset and its `.meta` file together, document how to test the change, and open a pull request rather than pushing unfinished work directly over another person's branch.

## Scope and roadmap

- [x] Configure the Unity project and browser build module
- [x] Establish the gameplay concept and visual direction
- [x] Define evidence-based results and deterministic titles
- [x] Create the reusable visual tokens, HUD widgets, and screen transitions
- [x] Implement initial player movement, energy, damage, and reset behavior
- [x] Implement Preview and Execute state management
- [x] Build the three arena challenges
- [x] Add parry timing and emitters (wall turrets), laser gates, mines and sliding cover
- [x] Add scoring, run statistics, and performance-title rules
- [x] Add the offline local leaderboard and booth reset flow
- [x] Add visual effects, sound feedback, and accessibility settings
- [x] Automated tests for keyboard controls, combat hits, hazards, arena progression and full resets
- [ ] Manual check of the Web build at common resolutions on the booth hardware
- [ ] Deploy the playable browser build
- [ ] Record a public demonstration video under three minutes
- [ ] Complete the Devpost submission and JetBrains workflow case study

## Hackathon deliverables

The final submission is planned to include:

- a working browser build or other judge-accessible build;
- public source code and assets that may legally be redistributed;
- installation and running instructions;
- an open-source license covering the repository's original code;
- a feature description, scoring methodology, and evidence explanation;
- an explanation of how JetBrains Rider, JetBrains Air, and Codex were used;
- a public end-to-end demonstration video of no more than three minutes.

## License

The project's original source code is released under the [MIT License](LICENSE).

Third-party assets keep their own terms: the Quaternius Modular Sci-Fi MegaKit, Universal Characters and Universal Animation Library are CC0 (`Assets/TactiPulse/ThirdParty/*/License_Standard.txt`), the Poly Haven textures and HDRI are CC0 (`Assets/TactiPulse/ThirdParty/PolyHaven/LICENSE.txt`), and the Oswald font is under the SIL Open Font License 1.1 (`Resources/Fonts/OFL.txt`). Creator-provided reference material is used only within the permission granted by its creator.
