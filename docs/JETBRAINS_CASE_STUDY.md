# JetBrains workflow case study

How the TactiPulse team used JetBrains Rider, JetBrains Air and AI-assisted development to build a
Unity booth game. Sections marked `[TEAM]` must be written from your own experience — judges assess
the real workflow, so do not keep generic text there.

## 1. Setup
- Unity 6.6 project opened in **JetBrains Rider** via `com.unity.ide.rider` (External Script Editor).
- Source on GitHub; three-person module ownership described in [TEAM_MODULES.md](TEAM_MODULES.md).
- `[TEAM]` How JetBrains Air and Codex were connected to the repository.

## 2. Architecture that made assisted work safe
The codebase was shaped so changes could be reviewed and verified quickly:

| Layer | Where | Why it helped |
|---|---|---|
| Pure rules | `Scripts/Core` (`TactiPulse` assembly) | No scene objects; every rule is unit-testable. |
| Arena + difficulty data | `TactiPulseArenaStages`, `TactiPulseDifficulty` | Balancing is a data change, not a code change. |
| Presentation | `Scripts/Presentation` | Theme tokens and widget kit restyle every screen in one place. |
| Gameplay partials | `TactiPulseArena3D.*.cs` | Stages, booth flow, effects and test hooks are separate files with clear ownership. |
| Tests | `Tests/EditMode`, `Tests/PlayMode` | 53 rule, locomotion and art-setup test cases + 17 end-to-end scene tests gate every change. |

## 3. Rider in daily use
`[TEAM]` Concrete examples, e.g.:
- Navigating Unity event functions and partial classes.
- Running EditMode/PlayMode tests from Rider's Unit Test explorer.
- Debugging Play mode by attaching Rider to the Unity editor.
- Refactorings used (rename, extract method, move type) and inspections that caught bugs.

## 4. JetBrains Air and Codex
`[TEAM]` For each, describe a real task: what you asked, what it produced, what you changed, and how you verified it (tests, play session, code review).

## 5. Verification loop
1. Change rules or data.
2. Run EditMode tests (`-runTests -testPlatform EditMode`), 53 test cases in seconds.
3. Run PlayMode booth tests for input and resets.
4. Build Web headless (`TactiPulse > Build Web` or `-executeMethod TactiPulse.EditorTools.TactiPulseWebBuild.Build`).
5. Play the browser build.

## 6. What worked and what we'd change
`[TEAM]`

## 7. Results
- Three arenas, three difficulties, full booth flow, under three minutes per run.
- 70 project tests (53 EditMode + 17 PlayMode) passing at submission.
- `[TEAM]` Time saved or quality gained, with honest numbers if you have them.
