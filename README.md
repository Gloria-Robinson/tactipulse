# TactiPulse

**A fast-paced esports reflex and decision-making challenge.**

TactiPulse is a short event mini-game designed for fans visiting an esports booth. Players react to visual signals, avoid decoys, make quick tactical decisions, and finish with a clutch challenge. A complete session is designed to take approximately one to two minutes.

The project is being created for **Category 3: Event Mini Game** in the [Cloud9 x JetBrains: Sky's The Limit Hackathon 2026](https://cloud9.devpost.com/).

## Project status

TactiPulse is currently in pre-production. The Unity project, WebGL development environment, Unity Cloud project, and Git repository have been configured. Gameplay design and implementation will begin after the concept and visual direction are finalized.

## Planned game flow

1. **Start screen** — enter a player nickname and review the one-line instructions.
2. **Reaction round** — hit blue signals, avoid red decoys, and earn speed bonuses.
3. **Tactical round** — choose between three actions before the decision timer expires.
4. **Clutch round** — combine reactions, decoys, tactical decisions, and streak bonuses.
5. **Results screen** — show score, accuracy, reaction time, best streak, and playstyle.
6. **Local leaderboard** — retain the best booth scores without requiring an internet connection.

Planned playstyles include Strategist, Aggressor, Guardian, and Precision Specialist.

## Technology

- Unity 6.6 (`6000.6.12f1`)
- Universal Render Pipeline with the Universal 2D template
- C#
- Web Build Support for browser deployment
- JetBrains Rider
- JetBrains Air with Codex for agent-assisted development and code review
- Unity Cloud project for team collaboration
- GitHub for source control

## Getting started

### Requirements

- Unity Hub
- Unity Editor `6000.6.12f1` for your operating system and processor
- Web Build Support module
- Git
- JetBrains Rider is recommended

### Open the project

1. Clone the repository:

   ```bash
   git clone git@github.com:Gloria-Robinson/tactipulse.git
   cd tactipulse
   ```

2. Open Unity Hub.
3. Select **Projects → Add/Open**.
4. Choose the `TactiPulse` folder inside the repository.
5. Allow Unity to import packages and generate the local `Library` directory.

The `Library`, `Temp`, `Logs`, build output, and IDE-generated files must not be committed.

## Repository structure

```text
tactipulse/
├── TactiPulse/
│   ├── Assets/              # Scenes, scripts, art, audio, and game assets
│   ├── Packages/            # Unity package manifest and lock file
│   └── ProjectSettings/     # Shared Unity project configuration
├── .gitignore
└── README.md
```

## Design principles

- A first-time player should understand the game immediately.
- A full run should take no more than two minutes.
- Every session should reset cleanly for the next booth visitor.
- Core gameplay and the local leaderboard should work without internet access.
- Targets, interface elements, audio, names, and presentation will be original.
- The project will not reuse Riot Games characters, maps, artwork, music, or other protected IP.

## Collaboration

The Unity Cloud project is named **TactiPulse** under the **TactiPulse Studio** organization. Source code and Unity assets are shared through this GitHub repository. Contributors should commit Unity assets together with their corresponding `.meta` files.

Before starting work:

```bash
git pull --rebase origin main
```

Create focused commits, avoid committing generated Unity folders, and confirm that the project opens without console errors before pushing.

## Roadmap

- [ ] Finalize the gameplay specification and visual direction
- [ ] Implement the start and reset flow
- [ ] Build the reaction round
- [ ] Build the tactical round
- [ ] Build the clutch round
- [ ] Add scoring, streaks, statistics, and deterministic playstyles
- [ ] Add an offline local leaderboard and second-monitor view
- [ ] Add original visual and audio feedback
- [ ] Test booth controls, display sizes, and full reset behavior
- [ ] Produce and deploy the WebGL build
- [ ] Record the public demonstration video
- [ ] Complete the Devpost submission and AI workflow case study

## Hackathon deliverables

The final submission will include:

- A working WebGL or judge-accessible build
- Public source code and original assets
- Installation and running instructions
- An open-source license at the repository root
- A feature description and methodology write-up
- An explanation of the JetBrains tools used
- A public demonstration video of no more than three minutes

## License

An open-source license will be added before the hackathon submission.
