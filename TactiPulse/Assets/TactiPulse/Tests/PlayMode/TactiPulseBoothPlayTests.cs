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

        [UnityTest]
        public IEnumerator Hostiles_HoldRifles_InsteadOfStandingInATPose()
        {
            yield return LoadBooth();
            var hostile = GameObject.Find("Hostile Soldier 1");
            Assert.IsNotNull(hostile);
            var rifle = hostile.transform.Find("Hostile Rifle");
            Assert.IsNotNull(rifle, "each hostile carries a rifle model");
            Assert.Greater(rifle.GetComponentsInChildren<MeshRenderer>().Length, 0);

            Transform Bone(string name)
            {
                foreach (var t in hostile.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
                return null;
            }
            var rightHand = Bone("hand_r");
            var leftHand = Bone("hand_l");
            Assert.IsNotNull(rightHand, "rig bone hand_r");
            Assert.IsNotNull(leftHand, "rig bone hand_l");
            var span = rightHand.position - leftHand.position;
            span.y = 0f;
            // A T-pose puts the hands about a body height (~1.7 m) apart; a weapon stance keeps them close.
            Assert.Less(span.magnitude, 0.9f, "the arms should be in a weapon stance, not stretched out in a T-pose");
            Assert.Less(Vector3.Distance(rightHand.position, rifle.position), 0.35f, "the rifle should be in the right hand");
            Assert.IsNotNull(hostile.GetComponentInChildren<TactiPulse.Presentation.TactiPulseCharacterRig>(),
                "hostiles are driven by the animation rig");
        }

        [UnityTest]
        public IEnumerator Fire_FromTheHeldRifle_EliminatesAHostile()
        {
            yield return StartLiveRun("GUNNER");
            var operative = GameObject.Find("TactiPulse Operative");
            var rifle = operative.transform.Find("Operative Pulse Rifle");
            Assert.IsNotNull(rifle, "the operative should hold a rifle model");
            Assert.Greater(rifle.GetComponentsInChildren<MeshRenderer>().Length, 0, "the rifle should be visible geometry");

            var before = Arena().ActiveHostiles;
            Press(keyboard.spaceKey);
            var deadline = Time.time + 3f;
            while (Arena().ActiveHostiles == before && Time.time < deadline)
            {
                // Stand south of the patrolling hostile with a clear lane and face it.
                var target = Arena().HostilePosition(0);
                Arena().PlacePlayerForTests(target + new Vector3(0f, 0f, -1.8f), Vector3.forward);
                yield return null;
            }
            Release(keyboard.spaceKey);
            yield return null;
            Assert.AreEqual(before - 1, Arena().ActiveHostiles, "rifle fire should damage and eliminate a hostile");
        }

        [UnityTest]
        public IEnumerator Hazard_DrainsEnergy_OnlyInsideItsVisibleField()
        {
            yield return StartLiveRun("HAZARD");
            var field = GameObject.Find("Critical Hazard Projection");
            Assert.IsNotNull(field);
            var bounds = field.GetComponent<Renderer>().bounds;
            var center = new Vector3(bounds.center.x, 0f, bounds.center.z);
            var radius = bounds.extents.x;

            // Just beyond the drawn edge, on the diagonal where a square damage area would still reach.
            var diagonal = new Vector3(1f, 0f, 1f).normalized;
            var outside = center + diagonal * (radius + 0.15f);
            for (var t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                Arena().PlacePlayerForTests(outside, Vector3.forward);
                yield return null;
            }
            Assert.AreEqual(100f, Arena().Energy, 0.001f, "standing outside the visible field must not drain energy");

            for (var t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                Arena().PlacePlayerForTests(center + diagonal * (radius * 0.5f), Vector3.forward);
                yield return null;
            }
            Assert.Less(Arena().Energy, 100f, "standing inside the visible field drains energy");
        }

        [UnityTest]
        public IEnumerator Movement_AcceleratesAndBrakes_InsteadOfSnapping()
        {
            yield return StartLiveRun("ACCEL");
            Arena().SetAimForTests(Vector3.right);
            Press(keyboard.dKey);
            yield return null;
            var first = Arena().PlayerVelocity.magnitude;
            Assert.Greater(first, 0f, "the operative starts moving on the first frame");
            Assert.LessOrEqual(first, TactiPulseArenaConfig.PlayerAcceleration * Time.deltaTime + 0.01f,
                "speed builds up at the acceleration rate instead of snapping to full speed");

            yield return new WaitForSeconds(0.45f);
            Assert.AreEqual(TactiPulseArenaConfig.PlayerMoveSpeed, Arena().PlayerVelocity.magnitude, 0.35f, "reaches full speed");

            Release(keyboard.dKey);
            yield return null;
            var braking = Arena().PlayerVelocity.magnitude;
            Assert.Greater(braking, 0f, "momentum carries for a moment after the key is released");
            Assert.Less(braking, TactiPulseArenaConfig.PlayerMoveSpeed, "and starts dropping straight away");
            yield return new WaitForSeconds(0.3f);
            Assert.Less(Arena().PlayerVelocity.magnitude, 0.05f, "then the operative stops");
        }

        [UnityTest]
        public IEnumerator Operative_KeepsAiming_WhileStrafingAndBackpedalling()
        {
            yield return StartLiveRun("STRAFE");
            Arena().SetAimForTests(Vector3.forward);
            var start = Arena().PlayerPosition;
            Press(keyboard.dKey);
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(Vector3.Dot(Arena().PlayerFacing, Vector3.forward), 0.97f, "still aiming north while moving east");
            Assert.Greater(Arena().PlayerPosition.x, start.x + 0.8f, "moved east");
            Assert.Greater(Arena().PlayerRig.HipYaw, 30f, "the legs turn toward the travel direction");
            Assert.AreEqual(TactiPulseArenaConfig.PlayerMoveSpeed * TactiPulse.Presentation.TactiPulseLocomotion.StrafeSpeedScale,
                Arena().PlayerVelocity.magnitude, 0.35f, "strafing is a little slower than running forward");
            Release(keyboard.dKey);
            yield return new WaitForSeconds(0.3f);

            var beforeBack = Arena().PlayerPosition;
            Press(keyboard.sKey);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(Arena().PlayerRig.Backpedalling, "moving away from the aim plays the walk cycle backwards");
            Assert.Greater(Vector3.Dot(Arena().PlayerFacing, Vector3.forward), 0.97f, "still aiming north while moving south");
            Release(keyboard.sKey);
            yield return null;
            Assert.Less(Arena().PlayerPosition.z, beforeBack.z - 0.4f, "moved south");
        }

        [UnityTest]
        public IEnumerator SustainedFire_ReusesPooledEffects_WithoutLeakingMaterials()
        {
            yield return StartLiveRun("LEAK");
            // From the spawn, aim at the west barricade so shots strike cover.
            var barricade = GameObject.Find("West Barricade").transform.position;
            var toCover = barricade - Arena().PlayerPosition;
            toCover.y = 0f;
            Arena().SetAimForTests(toCover);
            Press(keyboard.spaceKey);
            yield return new WaitForSeconds(1f);   // Warm the pools up.
            var materialsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
            yield return new WaitForSeconds(2.5f);
            var materialsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;

            var cells = GameObject.Find("Spent Energy Cells").GetComponent<ParticleSystem>();
            var sparks = GameObject.Find("Impact Sparks").GetComponent<ParticleSystem>();
            Assert.Greater(cells.particleCount, 0, "each shot ejects a spent cell");
            Assert.Greater(sparks.particleCount, 0, "shots striking cover throw sparks");
            var scorched = false;
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                scorched |= renderer.name == "Impact Scorch";
            Assert.IsTrue(scorched, "impacts leave scorch marks on the cover");
            Release(keyboard.spaceKey);
            yield return null;

            // About 14 shots in the measured window, each with a pulse, trail, flashes and sparks.
            Assert.LessOrEqual(materialsAfter - materialsBefore, 2, "firing must not create materials per shot");
            var pulseObjects = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "Operative Pulse") pulseObjects++;
            Assert.LessOrEqual(pulseObjects, 12, "pulses are pooled, not created per shot");
        }

        [UnityTest]
        public IEnumerator Facility_HasLivingAtmosphere()
        {
            yield return StartLiveRun("AMBIENT");
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(GameObject.Find("Floating Dust").GetComponent<ParticleSystem>().particleCount, 20, "dust hangs in the light");
            Assert.IsNotNull(GameObject.Find("Coolant Pipe Leak"));
            Assert.IsNotNull(GameObject.Find("Floor Grate Steam"));
            var beacon = GameObject.Find("Alarm Beacon Light").GetComponent<Light>();
            var heading = beacon.transform.forward;
            yield return new WaitForSeconds(0.25f);
            Assert.Less(Vector3.Dot(heading, beacon.transform.forward), 0.99f, "the alarm beacon rotates");
            Assert.Greater(beacon.color.r, beacon.color.g, "amber while hostiles are up");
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
