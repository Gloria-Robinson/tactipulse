using TactiPulse.Core;
using TactiPulse.Presentation;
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

        internal string MenuScreenName => menuScreen.ToString();
        internal int MapIndex => selectedMap;
        internal MusicTrack CurrentMusic => music.Track;

        internal void ChooseMapForTests(int index) => ChooseMap(index);

        internal static void ResetMapForTests() => selectedMap = 0;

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

        internal int LoadedRounds => ammo.Loaded;
        internal int SpareRounds => ammo.Reserve;
        internal bool IsReloading => ammo.Reloading;
        internal bool IsCelebrating => Celebrating;
        internal RoutePlan Route => route;
        internal RunStats Stats => stats;

        internal void SkipCelebrationForTests() => celebrationTimer = 0f;

        internal void HurtForTests(float amount) => TakeDamage(amount, true);

        internal Vector2 ScreenPointForTests(Vector3 point) => arenaCamera.WorldToScreenPoint(point);

        /// <summary>Settles the camera at once for a screen shape, without shake or easing.</summary>
        internal void FrameForTests(float aspect)
        {
            reducedEffects = true;
            shakeOffset = Vector3.zero;
            arenaCamera.aspect = aspect;
            UpdateCamera();
        }

        /// <summary>World point -> virtual UI pixels, measured from the top left like the HUD.</summary>
        internal Vector2 HudPointForTests(Vector3 point, Vector2 canvas)
        {
            var view = arenaCamera.WorldToViewportPoint(point);
            return new Vector2(view.x * canvas.x, (1f - view.y) * canvas.y);
        }

        internal Vector3 ExitPositionForTests => extractionDevice.position;

        internal void PlacePlayerForTests(Vector3 position) => player.position = position;

        internal bool LaserDisabled(int index) => gates[index].Disabled;

        internal int HostilesLeft => ActiveEnemyCount;

        internal Vector3[] LivingUnitPositionsForTests()
        {
            var count = 1;
            foreach (var enemy in enemies) if (enemy.Alive) count++;
            var positions = new Vector3[count];
            positions[0] = player.position;
            var i = 1;
            foreach (var enemy in enemies)
                if (enemy.Alive) positions[i++] = enemy.Root.position;
            return positions;
        }

        internal bool UnitOverlapsCoverForTests(Vector3 point) => Blocked(point);

        internal bool UnitInsideFloorForTests(Vector3 point) => UnitOnFloor(point);
    }
}
