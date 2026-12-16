using TactiPulse.Core;
using UnityEngine;

namespace TactiPulse
{
    /// <summary>
    /// Read-only state and shortcuts for PlayMode tests (internal, visible only to test assemblies).
    /// Shortcuts skip menu typing and timers; movement, input and resets run through real game code.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        internal bool IsOnWelcome => onWelcome;
        internal bool IsRunRecorded => runRecorded;
        internal RunPhase Phase => runClock.Phase;
        internal int StageIndex => stageIndex;
        internal float Energy => health;
        internal Vector3 PlayerPosition => player.position;
        internal string Nickname => nickname;
        internal Difficulty CurrentDifficulty => profile.Level;
        internal int ActiveHostiles => ActiveEnemyCount;
        internal Vector3 HostilePosition(int index) => enemies[index].Root.position;
        internal Vector3 PlayerVelocity => playerGroundVelocity;
        internal Vector3 PlayerFacing => player.forward;
        internal TactiPulse.Presentation.TactiPulseCharacterRig PlayerRig => playerRig;

        /// <summary>Aims as a mouse would, independently of movement; null returns aiming to the game.</summary>
        internal void SetAimForTests(Vector3? direction) => aimOverrideForTests = direction?.normalized;

        /// <summary>Moves and turns the operative; firing, projectiles and hits still run through game code.</summary>
        internal void PlacePlayerForTests(Vector3 position, Vector3 facing)
        {
            player.position = position;
            if (facing.sqrMagnitude > 0.0001f) player.rotation = Quaternion.LookRotation(facing, Vector3.up);
        }

        internal void StartRunForTests(string playerName, Difficulty difficulty)
        {
            nickname = playerName;
            profile = DifficultyProfile.For(difficulty);
            onWelcome = false;
            LoadStage(0);
        }

        /// <summary>Ends Preview immediately so the arena goes live.</summary>
        internal void SkipPreviewForTests()
        {
            if (runClock.Phase == RunPhase.Preview) runClock.Tick(runClock.TimeRemaining + 0.01f, false, false);
        }

        /// <summary>Marks the current arena extracted; the next Update records it like a real extraction.</summary>
        internal void ForceExtractionForTests() => missionComplete = true;

        internal void ForceEnergyDepletedForTests() => health = 0f;
    }
}
