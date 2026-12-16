using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TactiPulse.Core;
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

        [UnityTest]
        public IEnumerator ArenaCharactersAndDeck_UseThreeDimensionalMeshes()
        {
            yield return LoadBooth();
            var operative = GameObject.Find("TactiPulse Operative");
            Assert.IsNotNull(operative);
            var meshCount = operative.GetComponentsInChildren<MeshRenderer>(true).Length +
                            operative.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
            Assert.Greater(meshCount, 0,
                "the operative should be represented by a 3D model");
            Assert.AreEqual(0, operative.GetComponentsInChildren<SpriteRenderer>(true).Length,
                "the operative should not use a billboard sprite");
            var hostile = GameObject.Find("Hostile Soldier 1");
            Assert.IsNotNull(hostile);
            var hostileMeshCount = hostile.GetComponentsInChildren<MeshRenderer>(true).Length +
                                   hostile.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
            Assert.Greater(hostileMeshCount, 0, "hostiles should be represented by 3D models");
            Assert.IsNotNull(GameObject.Find("Tactical Arena Deck"), "the arena floor should be a 3D deck");
            var core = GameObject.Find("Extraction Core Assembly");
            Assert.IsNotNull(core);
            Assert.Greater(core.GetComponentsInChildren<MeshRenderer>(true).Length, 0,
                "the extraction core should be built from 3D geometry");
            Assert.AreEqual(0, Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Length,
                "arena characters and environment should not depend on picture sprites");
        }

        [UnityTest]
        public IEnumerator PrototypeCharactersAndEnvironment_UseThreeDimensionalMeshes()
        {
            SceneManager.LoadScene("TactiPulsePrototype");
            yield return null;
            yield return null;

            var operative = GameObject.Find("Player Operative");
            Assert.IsNotNull(operative);
            Assert.Greater(operative.GetComponentsInChildren<MeshRenderer>(true).Length +
                           operative.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, 0,
                "the prototype operative should use a 3D model");
            var hostile = GameObject.Find("Hostile Operative 1");
            Assert.IsNotNull(hostile);
            Assert.Greater(hostile.GetComponentsInChildren<MeshRenderer>(true).Length +
                           hostile.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, 0,
                "prototype hostiles should use 3D models");
            Assert.IsNotNull(GameObject.Find("Tactical Prototype Deck"),
                "the prototype environment should contain a 3D deck");
            Assert.AreEqual(0, Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Length,
                "the prototype should not depend on picture sprites");

            var start = operative.transform.position;
            yield return new WaitForSeconds(3.1f);
            yield return Hold(keyboard.dKey, 0.3f);
            Assert.Greater(operative.transform.position.x, start.x + 0.3f,
                "the 3D operative should move across the X/Z arena when input is pressed");
            Assert.AreEqual(start.z, operative.transform.position.z, 0.05f,
                "rightward movement should not shift the operative off the arena plane");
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
        public IEnumerator Keyboard_ArrowKeysAlsoMoveTheOperative()
        {
            yield return StartLiveRun("ARROWS");
            var start = Arena().PlayerPosition;
            yield return Hold(keyboard.rightArrowKey, 0.35f);
            Assert.Greater(Arena().PlayerPosition.x, start.x + 0.5f);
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
