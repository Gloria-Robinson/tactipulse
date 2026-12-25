using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TactiPulse.PlayTests
{
    /// <summary>
    /// End-to-end checks in the real booth scene: keyboard controls through the Input System,
    /// arena progression, leaderboard recording and every booth reset path.
    /// </summary>
    public sealed class TactiPulseBoothPlayTests : InputTestFixture
    {
        private const string Scene = "TactiPulseArena3D";
        private Keyboard keyboard;
        private List<LeaderboardEntry> savedBoard;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            savedBoard = TactiPulseLeaderboard.Load();      // Never lose a real booth's scores.
            TactiPulseLeaderboard.Clear();
            TactiPulseArena3D.ResetMapForTests();
        }

        public override void TearDown()
        {
            if (savedBoard.Count > 0) TactiPulseLeaderboard.Save(savedBoard);
            else TactiPulseLeaderboard.Clear();
            base.TearDown();
        }

        private static IEnumerator LoadBooth()
        {
            SceneManager.LoadScene(Scene);
            yield return null;
            yield return null;
        }

        private static TactiPulseArena3D Arena() => Object.FindFirstObjectByType<TactiPulseArena3D>();

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        /// <summary>Queue a key tap so the game sees wasPressedThisFrame on the next frame.</summary>
        private IEnumerator Tap(KeyControl key)
        {
            Press(key, queueEventOnly: true);
            yield return Frames(2);
            Release(key, queueEventOnly: true);
            yield return Frames(2);
        }

        private IEnumerator Hold(KeyControl key, float seconds)
        {
            Press(key);
            yield return new WaitForSeconds(seconds);
            Release(key);
            yield return null;
        }

        private static IEnumerator StartLiveRun(string name, Difficulty difficulty = Difficulty.Operative)
        {
            yield return LoadBooth();
            Arena().StartRunForTests(name, difficulty);
            Arena().SkipPreviewForTests();
            yield return Frames(2);
            Assert.AreEqual(RunPhase.Execute, Arena().Phase);
        }

        [UnityTest]
        public IEnumerator Booth_OpensOnWelcomeScreen_AndPreviewIsFrozen()
        {
            yield return LoadBooth();
            Assert.IsTrue(Arena().IsOnWelcome);
            Assert.AreEqual("Home", Arena().MenuScreenName);
            var spawn = Arena().PlayerPosition;
            yield return Hold(keyboard.dKey, 0.3f);
            Assert.AreEqual(spawn, Arena().PlayerPosition, "the operative must not move before the run starts");
        }

        [UnityTest]
        public IEnumerator Keyboard_WasdMovesTheOperative()
        {
            yield return StartLiveRun("MOVER");
            var start = Arena().PlayerPosition;
            yield return Hold(keyboard.dKey, 0.35f);
            Assert.Greater(Arena().PlayerPosition.x, start.x + 0.5f, "D moves right");
            var afterRight = Arena().PlayerPosition;
            yield return Hold(keyboard.wKey, 0.35f);
            Assert.Greater(Arena().PlayerPosition.z, afterRight.z + 0.5f, "W moves up");
            var afterUp = Arena().PlayerPosition;
            yield return Hold(keyboard.aKey, 0.35f);
            Assert.Less(Arena().PlayerPosition.x, afterUp.x - 0.5f, "A moves left");
        }

        [UnityTest]
        public IEnumerator EveryMap_RunsAllThreeArenas()
        {
            for (var map = 0; map < TactiPulseMaps.All.Length; map++)
            {
                yield return LoadBooth();
                Arena().ChooseMapForTests(map);
                Arena().StartRunForTests("MAPS", Difficulty.Operative);
                Assert.AreEqual(TactiPulseMaps.All[map].Mirrored, Arena().PlayerPosition.x > 0f, "mirrored maps spawn on the right");
                for (var arena = 0; arena < TactiPulseArenaStages.All.Length; arena++)
                {
                    Arena().SkipPreviewForTests();
                    yield return Frames(3);
                    Assert.AreEqual(100f, Arena().Energy, $"{TactiPulseMaps.All[map].Name} arena {arena + 1} must not hurt the player at spawn");
                    Arena().ForceExtractionForTests();
                    yield return Frames(2);
                }
                Assert.IsTrue(Arena().IsRunRecorded);
                Assert.AreEqual(TactiPulseMaps.All[map].Name, TactiPulseLeaderboard.Load()[0].Map);
                TactiPulseLeaderboard.Clear();
            }
        }

        private static readonly float[] ScreenShapes = { 4f / 3f, 16f / 10f, 16f / 9f, 21f / 9f };

        [UnityTest]
        public IEnumerator LiveCamera_ShowsSoldiersAndExit_ClearOfTheHud()
        {
            var problems = new List<string>();
            for (var map = 0; map < TactiPulseMaps.All.Length; map++)
            {
                yield return LoadBooth();
                Arena().ChooseMapForTests(map);
                Arena().StartRunForTests("VIEW", Difficulty.Operative);
                for (var stage = 0; stage < TactiPulseArenaStages.All.Length; stage++)
                {
                    Arena().SkipPreviewForTests();
                    yield return Frames(3);
                    foreach (var aspect in ScreenShapes)
                    {
                        Arena().FrameForTests(aspect);
                        var place = $"{TactiPulseMaps.All[map].Name} arena {stage + 1} at {aspect:0.00}";
                        CheckVisible(Arena().ExitPositionForTests, 0.5f, aspect, place + " exit", problems);
                        foreach (var unit in Arena().LivingUnitPositionsForTests())
                            CheckVisible(unit, 2.35f, aspect, place + " soldier", problems);
                    }
                    Arena().ForceExtractionForTests();
                    yield return Frames(2);
                }
                TactiPulseLeaderboard.Clear();
            }
            Assert.IsEmpty(problems, $"{problems.Count} hidden:\n" + string.Join("\n", problems));
        }

        [UnityTest]
        public IEnumerator LiveCamera_KeepsPlayerAndExitVisible_FromEveryCorner([Values(0, 1)] int map)
        {
            yield return LoadBooth();
            Arena().ChooseMapForTests(map);
            Arena().StartRunForTests("CORNER", Difficulty.Operative);
            Arena().SkipPreviewForTests();
            yield return Frames(2);
            var problems = new List<string>();
            foreach (var x in new[] { TactiPulseArenaConfig.UnitMinX, TactiPulseArenaConfig.UnitMaxX })
                foreach (var z in new[] { TactiPulseArenaConfig.UnitMinZ, TactiPulseArenaConfig.UnitMaxZ })
                    foreach (var aspect in ScreenShapes)
                    {
                        Arena().PlacePlayerForTests(new Vector3(x, 0f, z));
                        Arena().FrameForTests(aspect);
                        var place = $"map {map}, player at {x:0.0},{z:0.0}, {aspect:0.00}";
                        CheckVisible(Arena().PlayerPosition, 2.35f, aspect, place + " player", problems);
                        CheckVisible(Arena().ExitPositionForTests, 0.5f, aspect, place + " exit", problems);
                    }
            Assert.IsEmpty(problems, $"{problems.Count} hidden:\n" + string.Join("\n", problems));
        }

        /// <summary>Feet, chest and head must be on screen and outside every HUD block.</summary>
        private static void CheckVisible(Vector3 feet, float height, float aspect, string what, List<string> problems)
        {
            var canvas = TactiPulseUiScale.VirtualSize(1080f * aspect, 1080f);
            var screen = new Rect(Vector2.zero, canvas);
            var blocks = new[]
            {
                TactiPulseHudLayout.Timer(canvas.x), TactiPulseHudLayout.Status(canvas.x),
                TactiPulseHudLayout.Energy(canvas.y), TactiPulseHudLayout.Ammo(canvas.y)
            };
            for (var i = 0; i < 3; i++)
            {
                var point = Arena().HudPointForTests(feet + Vector3.up * (height * i * 0.5f), canvas);
                var hidden = !screen.Contains(point);
                foreach (var block in blocks) hidden |= block.Contains(point);
                if (!hidden) continue;
                problems.Add($"{what} at {point}");
                return;
            }
        }

        [UnityTest]
        public IEnumerator Retry_KeepsTheMap_AndMusicFollowsTheScreen()
        {
            yield return LoadBooth();
            Assert.AreEqual(MusicTrack.Menu, Arena().CurrentMusic);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length, "exactly one listener, or nothing is audible");
            Arena().ChooseMapForTests(1);
            Arena().StartRunForTests("DJ", Difficulty.Operative);
            Arena().SkipPreviewForTests();
            yield return Frames(2);
            Assert.AreEqual(MusicTrack.Combat, Arena().CurrentMusic);
            Arena().ForceEnergyDepletedForTests();
            yield return Frames(3);
            Assert.AreEqual(MusicTrack.Menu, Arena().CurrentMusic);
            yield return new WaitForSeconds(0.7f);      // R is ignored briefly because it also reloads.
            yield return Tap(keyboard.rKey);
            yield return Frames(2);
            Assert.AreEqual(1, Arena().MapIndex);
        }

        [UnityTest]
        public IEnumerator Keyboard_ArrowKeysAlsoMoveTheOperative()
        {
            yield return StartLiveRun("ARROWS");
            var start = Arena().PlayerPosition;
            yield return Hold(keyboard.rightArrowKey, 0.35f);
            Assert.Greater(Arena().PlayerPosition.x, start.x + 0.5f);
        }

        [UnityTest]
        public IEnumerator RightMouse_RunsToThePointer_AndStopsThere()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return StartLiveRun("STEER");
            var start = Arena().PlayerPosition;
            Set(mouse.position, Arena().ScreenPointForTests(start + new Vector3(1.5f, 0f, 1f)));
            Press(mouse.rightButton);
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(Arena().PlayerPosition.x, start.x + 0.3f);
            Assert.Greater(Arena().PlayerPosition.z, start.z + 0.1f);
        }

        [UnityTest]
        public IEnumerator Shooting_UsesAmmo_AndRReloads()
        {
            yield return StartLiveRun("AMMO");
            yield return Hold(keyboard.spaceKey, 0.5f);
            var left = Arena().LoadedRounds;
            Assert.Less(left, AmmoClip.MagazineSize);
            yield return Tap(keyboard.rKey);
            Assert.IsTrue(Arena().IsReloading);
            yield return new WaitForSeconds(AmmoClip.ReloadSeconds + 0.2f);
            Assert.AreEqual(AmmoClip.MagazineSize, Arena().LoadedRounds);
            Assert.AreEqual(AmmoClip.StartReserve - (AmmoClip.MagazineSize - left), Arena().SpareRounds);
        }

        [UnityTest]
        public IEnumerator Pickups_RefillAmmoAndEnergy()
        {
            yield return StartLiveRun("PICKUP");
            Arena().HurtForTests(40f);
            var hurt = Arena().Energy;
            Arena().PlacePlayerForTests(TactiPulseMaps.All[0].Medkit);
            yield return Frames(3);
            Assert.Greater(Arena().Energy, hurt + 20f);
            var spare = Arena().SpareRounds;
            Arena().PlacePlayerForTests(TactiPulseMaps.All[0].Ammo[0]);
            yield return Frames(3);
            Assert.AreEqual(Mathf.Min(AmmoClip.MaxReserve, spare + AmmoClip.CrateRounds), Arena().SpareRounds);
        }

        [UnityTest]
        public IEnumerator RandomWalkDashFight_NeverLeavesFloorOrOverlapsCover()
        {
            var rng = new System.Random(19);
            var moveKeys = new[] { keyboard.wKey, keyboard.aKey, keyboard.sKey, keyboard.dKey };
            for (var map = 0; map < TactiPulseMaps.All.Length; map++)
            {
                yield return LoadBooth();
                Arena().ChooseMapForTests(map);
                Arena().StartRunForTests("STRESS", Difficulty.Recruit);
                for (var arena = 0; arena < TactiPulseArenaStages.All.Length; arena++)
                {
                    if (Arena().IsRunRecorded)
                    {
                        Arena().StartRunForTests("STRESS", Difficulty.Recruit);
                        yield return Frames(2);
                        for (var skip = 0; skip < arena; skip++)
                        {
                            Arena().SkipPreviewForTests();
                            yield return Frames(2);
                            Arena().ForceExtractionForTests();
                            yield return Frames(2);
                        }
                    }
                    Arena().SkipPreviewForTests();
                    yield return Frames(2);
                    AssertUnitsClear($"{TactiPulseMaps.All[map].Name} arena {arena + 1} spawn");
                    KeyControl held = null;
                    for (var step = 0; step < 48; step++)
                    {
                        if (held != null) Release(held, queueEventOnly: true);
                        held = moveKeys[rng.Next(moveKeys.Length)];
                        Press(held, queueEventOnly: true);
                        if (rng.Next(5) == 0) Press(keyboard.leftShiftKey, queueEventOnly: true);
                        if (rng.Next(3) == 0) Press(keyboard.spaceKey, queueEventOnly: true);
                        yield return Frames(2);
                        if (rng.Next(5) == 0) Release(keyboard.leftShiftKey, queueEventOnly: true);
                        if (rng.Next(3) == 0) Release(keyboard.spaceKey, queueEventOnly: true);
                        AssertUnitsClear($"{TactiPulseMaps.All[map].Name} arena {arena + 1} step {step}");
                    }
                    if (held != null) Release(held, queueEventOnly: true);
                    Release(keyboard.leftShiftKey, queueEventOnly: true);
                    Release(keyboard.spaceKey, queueEventOnly: true);
                    yield return Frames(1);
                    if (Arena().Phase == RunPhase.Execute) Arena().ForceExtractionForTests();
                    yield return Frames(2);
                }
            }
        }

        private static void AssertUnitsClear(string label)
        {
            foreach (var point in Arena().LivingUnitPositionsForTests())
            {
                Assert.IsTrue(Arena().UnitInsideFloorForTests(point), $"{label}: {point} left the floor");
                Assert.IsFalse(Arena().UnitOverlapsCoverForTests(point), $"{label}: {point} overlapped cover");
            }
        }

        [UnityTest]
        public IEnumerator Shift_DashesFurtherThanWalking()
        {
            yield return StartLiveRun("DASH");
            var start = Arena().PlayerPosition;
            Press(keyboard.dKey, queueEventOnly: true);
            yield return Tap(keyboard.leftShiftKey);
            yield return new WaitForSeconds(0.2f);
            Release(keyboard.dKey, queueEventOnly: true);
            Assert.Greater(Vector3.Distance(start, Arena().PlayerPosition), 1.8f);
        }

        [UnityTest]
        public IEnumerator HoldingE_TurnsTheLaserOff()
        {
            yield return StartLiveRun("SWITCH", Difficulty.Recruit);
            Arena().ForceExtractionForTests();
            yield return Frames(2);
            Arena().SkipPreviewForTests();
            yield return Frames(2);
            Arena().PlacePlayerForTests(TactiPulseMaps.All[0].Consoles[0]);
            yield return Hold(keyboard.eKey, TactiPulseInteractionRules.SwitchHoldSeconds + 0.3f);
            Assert.IsTrue(Arena().LaserDisabled(0));
        }

        [UnityTest]
        public IEnumerator Controller_DrawsARoute_MovesAndFires()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            yield return LoadBooth();
            Arena().StartRunForTests("PAD", Difficulty.Recruit);
            yield return Frames(2);
            Set(pad.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(Arena().Route.Started);
            Arena().SkipPreviewForTests();
            yield return Frames(2);
            var start = Arena().PlayerPosition;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(Arena().PlayerPosition.x, start.x + 0.4f);
            Press(pad.rightTrigger);
            yield return new WaitForSeconds(0.2f);
            Assert.Less(Arena().LoadedRounds, AmmoClip.MagazineSize);
        }

        [UnityTest]
        public IEnumerator Extraction_AdvancesToNextArena_InPreview()
        {
            yield return StartLiveRun("RUNNER");
            Arena().ForceExtractionForTests();
            yield return Frames(2);
            Assert.AreEqual(1, Arena().StageIndex);
            Assert.AreEqual(RunPhase.Preview, Arena().Phase);
            Assert.IsFalse(Arena().IsRunRecorded);
        }

        [UnityTest]
        public IEnumerator FullRun_IsRecorded_ThenEnterResetsForNextPlayer()
        {
            yield return StartLiveRun("CHAMP", Difficulty.Elite);
            for (var arena = 0; arena < TactiPulseArenaStages.All.Length; arena++)
            {
                Arena().SkipPreviewForTests();
                yield return Frames(2);
                Arena().ForceExtractionForTests();
                yield return Frames(2);
            }
            Assert.IsTrue(Arena().IsRunRecorded);
            var board = TactiPulseLeaderboard.Load();
            Assert.AreEqual(1, board.Count);
            Assert.AreEqual("CHAMP", board[0].Nickname);
            Assert.AreEqual(3, board[0].Cores);
            Assert.AreEqual("ELITE", board[0].Difficulty);

            Assert.IsTrue(Arena().IsCelebrating, "a full clear earns a victory pose");
            Arena().SkipCelebrationForTests();
            yield return new WaitForSeconds(0.7f);
            yield return Tap(keyboard.enterKey);
            yield return Frames(2);
            Assert.IsTrue(Arena().IsOnWelcome, "Enter hands the booth to the next player");
            Assert.AreEqual("", Arena().Nickname);
            Assert.AreEqual(1, TactiPulseLeaderboard.Load().Count, "scores survive the reset");
        }

        [UnityTest]
        public IEnumerator Retry_KeepsNicknameAndDifficulty_AndRestartsAtArenaOne()
        {
            yield return StartLiveRun("RETRY", Difficulty.Recruit);
            Arena().ForceEnergyDepletedForTests();
            yield return Frames(2);
            Assert.IsTrue(Arena().IsRunRecorded);

            yield return new WaitForSeconds(0.7f);      // R is ignored briefly because it also reloads.
            yield return Tap(keyboard.rKey);
            yield return Frames(2);
            Assert.IsFalse(Arena().IsOnWelcome);
            Assert.AreEqual("RETRY", Arena().Nickname);
            Assert.AreEqual(Difficulty.Recruit, Arena().CurrentDifficulty);
            Assert.AreEqual(0, Arena().StageIndex);
            Assert.AreEqual(100f, Arena().Energy, "energy is fully restored");
        }

        [UnityTest]
        public IEnumerator OperatorF10_ResetsToWelcome_MidRun()
        {
            yield return StartLiveRun("MIDRUN");
            Arena().ForceExtractionForTests();
            yield return Frames(2);
            yield return Tap(keyboard.f10Key);
            yield return Frames(2);
            Assert.IsTrue(Arena().IsOnWelcome);
            Assert.AreEqual(0, Arena().StageIndex);
        }

        [UnityTest]
        public IEnumerator OperatorShiftF12_ClearsTheLeaderboard()
        {
            yield return StartLiveRun("WIPE");
            Arena().ForceEnergyDepletedForTests();
            yield return Frames(2);
            Assert.AreEqual(1, TactiPulseLeaderboard.Load().Count);
            Press(keyboard.leftShiftKey, queueEventOnly: true);
            yield return Frames(2);
            yield return Tap(keyboard.f12Key);
            Release(keyboard.leftShiftKey, queueEventOnly: true);
            yield return Frames(1);
            Assert.AreEqual(0, TactiPulseLeaderboard.Load().Count);
        }
    }
}
