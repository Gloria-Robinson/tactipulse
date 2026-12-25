# Devpost submission draft

Category: **Category 3 — Event Mini Game**, Cloud9 x JetBrains: Sky's The Limit Hackathon 2026.
Everything below is accurate to the code in this repository. Replace each `[FILL IN]` before submitting.

## Project name
TactiPulse

## Tagline
See the danger. Choose a route. Survive the execution.

## Links
- Playable build: https://tactipulse.pages.dev
- Source: https://github.com/Gloria-Robinson/tactipulse
- Demo video (public, ≤ 3:00): `[FILL IN]`

## Inspiration
Event booths need games a stranger understands in seconds but still wants to replay. Tactical shooters reward reading a situation before acting; TactiPulse compresses that into a three-minute loop: study the arena, commit to a plan, execute under pressure.

## What it does
- **Three arenas, rising difficulty (Learn → Adapt → Clutch).** Each opens with a short **Preview** that reveals hostile patrol routes, hazards, laser gates and mines, then hides most of it for the live **Execute** phase.
- **Layered threats:** patrolling hostiles with cover-aware line of sight, pulsing hazard zones, timed laser gates, destructible wall turrets, preview-only mines and sliding cover.
- **Parry:** cyan shots can be reflected with perfect timing (`Q`).
- **Difficulty and country:** Recruit, Operative or Elite scale preview time, timer, fire rate, shot speed and damage, with a matching score multiplier. Every difficulty keeps a full run under three minutes.
- **Interactive arenas:** draw your own route during the preview, dash, reload, grab ammo and health, shoot barrels, switch lasers off and chase risky bonus chips. Combos, crowd cheers and a victory pose reward good play.
- **Keyboard and mouse or game controller**, including name entry.
- **Evidence-based results:** score, performance title and a line-by-line breakdown come only from recorded events (cores, time banked, kills, turrets, parries, streaks, no-damage arenas, energy lost).
- **Booth flow:** home screen, choice of nine maps, nickname screen, offline top-10 leaderboard with country and points-to-next-rank, one-key retry or next-player reset, operator reset and clear keys.
- **Feedback and accessibility:** synthesised sound effects, screen shake, core pulse and scan transitions; mute and reduced-effects toggles; parryable shots differ by size as well as colour.

## How we built it
- **Unity 6.6 (6000.6.12f1)** with URP, built for **WebGL**.
- **C#** gameplay split into a pure rules assembly (run clock, scoring, titles, leaderboard, difficulty, countries) and a presentation layer (theme tokens, HUD widget kit, procedural audio).
- Arenas and difficulty are **data**: three authored arenas × three multiplier profiles.
- **Unity Input System** for keyboard and mouse.
- **Automated tests:** 58 EditMode tests on game rules and 22 PlayMode tests that drive the real scene with simulated keyboard input (movement, arena progression, full runs, every booth reset).
- **JetBrains tooling:** `[FILL IN — summarise from docs/JETBRAINS_CASE_STUDY.md]`

## Challenges we ran into
- Keeping three arenas × three difficulties inside a three-minute booth slot — solved by deriving every difficulty's worst-case run length from data and testing it.
- Runtime-created materials were stripped from the Web build — the build script now always includes the shaders the game loads at runtime.
- `[FILL IN — anything the team hit]`

## Accomplishments we're proud of
- Every number on the results screen is traceable to an in-game event.
- Booth-ready flow: from "next player" to playing in one key press, with scores kept offline.
- `[FILL IN]`

## What we learned
`[FILL IN]`

## What's next
- Route-efficiency statistic (shortest valid path vs. distance travelled).
- Optional risk pickups and gamepad support.
- Online leaderboard sync between booths.

## Built with
`unity` `csharp` `webgl` `urp` `unity-input-system` `nunit` `jetbrains-rider` `[FILL IN — jetbrains-air, codex, others you actually used]`

## Before submitting
- [x] Open-source license: MIT (`LICENSE`).
- [ ] Confirm third-party asset licences (Quaternius MegaKit is CC0; Behance reference permission on file).
- [ ] Deploy the build and paste the URL above.
- [ ] Upload the demo video and paste the URL above.
- [ ] Fill in the JetBrains case study.
