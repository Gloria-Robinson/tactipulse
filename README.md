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

## Controls

The final browser control scheme will remain small and visible on the welcome screen:

- **Move:** keyboard directional controls
- **Parry/interact:** one action key
- **Pause:** one menu key

Gamepad input may be added after keyboard play is stable. Mobile touch controls are not part of the first hackathon scope.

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
- Universal Render Pipeline using the Universal 2D template
- C# for gameplay and application logic
- Shader Graph for the holographic grid, scan wipe, emissive borders, and damage vignette
- Unity Particle System for parries, trails, impacts, and core pulses
- TextMesh Pro and reusable Unity UI prefabs for the HUD
- Web Build Support for browser deployment
- JetBrains Rider as the primary C# IDE
- JetBrains Air with Codex for assisted development and change review
- Unity Cloud for the shared organization and project
- GitHub for source control and collaboration

Using Rider and JetBrains Air is part of the documented hackathon workflow; it does not replace Unity. Unity renders and runs the game, Rider edits the C# project, and GitHub stores the shared source and assets.

## Project status

TactiPulse is in pre-production. The Unity 6.6 2D URP project, Web module, Unity Cloud project, Git repository, core concept, scoring evidence model, and visual direction have been prepared. Gameplay implementation has not started yet.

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

`Library`, `Temp`, `Logs`, build output, and IDE-generated files must not be committed.

## Repository structure

```text
tactipulse/
├── TactiPulse/
│   ├── Assets/              # Scenes, scripts, art, audio, UI, and game assets
│   ├── Packages/            # Unity package manifest and lock file
│   └── ProjectSettings/     # Shared Unity project configuration
├── docs/
│   └── ART_DIRECTION.md     # Visual system and Unity implementation direction
├── .gitignore
└── README.md
```

## Collaboration

The Unity Cloud project is named **TactiPulse** under the **TactiPulse Studio** organization. Source code and Unity assets are shared through this GitHub repository. Contributors must commit Unity assets together with their corresponding `.meta` files.

Before starting work:

```bash
git pull --rebase origin main
```

Use focused commits, do not commit generated Unity folders, and confirm that the project opens without console errors before pushing. Never commit passwords, access tokens, private email messages, or the creator's permission record to a public repository unless publication was explicitly authorized.

## Scope and roadmap

- [x] Configure the Unity project and browser build module
- [x] Establish the gameplay concept and visual direction
- [x] Define evidence-based results and deterministic titles
- [ ] Create the reusable visual tokens, HUD prefabs, and screen transitions
- [ ] Implement player movement, energy, damage, and reset behavior
- [ ] Implement Preview and Execute state management
- [ ] Build the three arena challenges
- [ ] Add parry timing, hazards, emitters, cover, and risk pickups
- [ ] Add scoring, run statistics, and performance-title rules
- [ ] Add the offline local leaderboard and booth reset flow
- [ ] Add visual effects, sound feedback, and accessibility settings
- [ ] Test keyboard controls, Web builds, common resolutions, and full resets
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

An open-source license will be added before submission. Unless explicitly covered by that license, third-party reference material and creator-provided assets retain their original ownership and permission terms.
