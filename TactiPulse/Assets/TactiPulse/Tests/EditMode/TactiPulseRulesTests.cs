using System.Collections.Generic;
using NUnit.Framework;
using TactiPulse.Combat;
using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;

namespace TactiPulse.Tests
{
    public sealed class RunClockTests
    {
        [Test]
        public void Preview_HandsOver_ToExecute_WithFullExecuteBudget()
        {
            var clock = new TactiPulseRunClock(3f, 40f);
            clock.Tick(2.9f, false, false);
            Assert.AreEqual(RunPhase.Preview, clock.Phase);
            clock.Tick(0.2f, false, false);
            Assert.AreEqual(RunPhase.Execute, clock.Phase);
            Assert.AreEqual(40f, clock.TimeRemaining, 1e-4f);
        }

        [Test]
        public void Extraction_And_Death_AreIgnored_DuringPreview()
        {
            var clock = new TactiPulseRunClock(3f, 40f);
            clock.Tick(0.1f, true, true);
            Assert.AreEqual(RunPhase.Preview, clock.Phase);
            Assert.AreEqual(RunOutcome.None, clock.Outcome);
        }

        // Outcome passed as int: the enum is internal and test methods are public.
        [TestCase(true, false, (int)RunOutcome.Extracted)]
        [TestCase(false, true, (int)RunOutcome.EnergyDepleted)]
        [TestCase(true, true, (int)RunOutcome.Extracted)]
        public void Execute_Ends_WithExpectedOutcome(bool extracted, bool depleted, int expectedOutcome)
        {
            var expected = (RunOutcome)expectedOutcome;
            var clock = new TactiPulseRunClock(0.1f, 40f);
            clock.Tick(0.2f, false, false);
            clock.Tick(1f, extracted, depleted);
            Assert.AreEqual(RunPhase.Results, clock.Phase);
            Assert.AreEqual(expected, clock.Outcome);
        }

        [Test]
        public void Timer_RunningOut_EndsWithTimeExpired_AndClampsToZero()
        {
            var clock = new TactiPulseRunClock(0.1f, 5f);
            clock.Tick(0.2f, false, false);
            clock.Tick(6f, false, false);
            Assert.AreEqual(RunOutcome.TimeExpired, clock.Outcome);
            Assert.AreEqual(0f, clock.TimeRemaining);
        }

        [Test]
        public void Results_IsTerminal_UntilRestart()
        {
            var clock = new TactiPulseRunClock(0.1f, 5f);
            clock.Tick(0.2f, false, false);
            clock.Tick(0.1f, true, false);
            clock.Tick(10f, false, true);
            Assert.AreEqual(RunOutcome.Extracted, clock.Outcome);
            clock.Restart(2f, 30f);
            Assert.AreEqual(RunPhase.Preview, clock.Phase);
            Assert.AreEqual(RunOutcome.None, clock.Outcome);
            Assert.AreEqual(2f, clock.TimeRemaining);
        }
    }

    public sealed class ScoringTests
    {
        [Test]
        public void EmptyRun_ScoresZero()
        {
            Assert.AreEqual(0, TactiPulseScoreRules.Score(new RunStats()));
        }

        [Test]
        public void Score_SumsEveryDocumentedComponent()
        {
            var stats = new RunStats
            {
                CoresSecured = 2, TimeRemainingBanked = 12.9f, HostilesEliminated = 3, TurretsDisabled = 1,
                PerfectParries = 2, NoDamageArenas = 1, EnergyLost = 10f
            };
            var expected = 2 * TactiPulseScoreRules.CoreSecured + 12 * TactiPulseScoreRules.PerSecondRemaining
                           + 3 * TactiPulseScoreRules.HostileEliminated + TactiPulseScoreRules.TurretDisabled
                           + 2 * TactiPulseScoreRules.PerfectParry + TactiPulseScoreRules.NoDamageArena
                           - 10 * (int)TactiPulseScoreRules.PenaltyPerEnergyLost;
            Assert.AreEqual(expected, TactiPulseScoreRules.Score(stats));
        }

        [Test]
        public void Penalties_NeverDriveScoreBelowZero()
        {
            Assert.AreEqual(0, TactiPulseScoreRules.Score(new RunStats { EnergyLost = 500f }));
        }

        [Test]
        public void DifficultyMultiplier_ScalesTheTotal()
        {
            var stats = new RunStats { CoresSecured = 1 };
            Assert.AreEqual(1500, TactiPulseScoreRules.Score(stats, 1.5f));
        }

        [Test]
        public void Streak_GrowsBonus_AndBreaksOnHit()
        {
            var stats = new RunStats();
            stats.RegisterStreakAction();   // streak 1: +0
            stats.RegisterStreakAction();   // streak 2: +25
            stats.RegisterStreakAction();   // streak 3: +50
            Assert.AreEqual(3 * TactiPulseScoreRules.StreakStepBonus, stats.StreakBonus);
            stats.BreakStreak();
            Assert.AreEqual(0, stats.Streak);
            Assert.AreEqual(3, stats.BestStreak);
        }

        [Test]
        public void Streak_IsCapped()
        {
            var stats = new RunStats();
            for (var i = 0; i < 50; i++) stats.RegisterStreakAction();
            Assert.AreEqual(TactiPulseScoreRules.StreakCap, stats.Streak);
        }
    }

    public sealed class TitleTests
    {
        private const int Arenas = 3;

        [Test]
        public void FlawlessFullClear_IsUntouchable()
        {
            var title = TactiPulseTitles.For(new RunStats { CoresSecured = 3 }, Arenas);
            Assert.AreEqual("UNTOUCHABLE", title.Name);
        }

        [Test]
        public void FullClear_WithLowDamage_IsClutchArchitect()
        {
            var title = TactiPulseTitles.For(new RunStats { CoresSecured = 3, HitsTaken = 2, EnergyLost = 25f }, Arenas);
            Assert.AreEqual("CLUTCH ARCHITECT", title.Name);
        }

        [Test]
        public void RuleOrder_PrefersParrySpecialist_OverCoreRunner()
        {
            var title = TactiPulseTitles.For(new RunStats { CoresSecured = 3, EnergyLost = 80f, PerfectParries = 6 }, Arenas);
            Assert.AreEqual("PARRY SPECIALIST", title.Name);
        }

        [Test]
        public void EveryRun_GetsATitle_WithEvidence()
        {
            var title = TactiPulseTitles.For(new RunStats(), Arenas);
            Assert.AreEqual("RECRUIT", title.Name);
            Assert.IsNotEmpty(title.Evidence);
        }
    }

    public sealed class LeaderboardTests
    {
        private static LeaderboardEntry Entry(string name, int score, int cores = 3, long time = 0) =>
            new() { Nickname = name, Score = score, Cores = cores, Timestamp = time };

        [Test]
        public void Submit_RanksByScore_AndReportsPointsToNextRank()
        {
            var board = new List<LeaderboardEntry> { Entry("A", 5000), Entry("B", 3000) };
            var rank = TactiPulseLeaderboard.Submit(board, Entry("C", 4000), out var points);
            Assert.AreEqual(2, rank);
            Assert.AreEqual(1001, points);
        }

        [Test]
        public void FirstPlace_NeedsZeroPoints()
        {
            var board = new List<LeaderboardEntry> { Entry("A", 100) };
            Assert.AreEqual(1, TactiPulseLeaderboard.Submit(board, Entry("B", 900), out var points));
            Assert.AreEqual(0, points);
        }

        [Test]
        public void Ties_BreakOnCores_ThenEarlierRun()
        {
            var board = new List<LeaderboardEntry> { Entry("Early", 1000, 2, time: 1) };
            Assert.AreEqual(1, TactiPulseLeaderboard.Submit(board, Entry("MoreCores", 1000, 3, time: 5), out _));
            Assert.AreEqual(3, TactiPulseLeaderboard.Submit(board, Entry("Late", 1000, 2, time: 9), out var points));
            Assert.AreEqual(1, points);
        }

        [Test]
        public void Board_KeepsTopTen_ButStillRanksLowerRuns()
        {
            var board = new List<LeaderboardEntry>();
            for (var i = 0; i < TactiPulseLeaderboard.MaxEntries; i++)
                TactiPulseLeaderboard.Submit(board, Entry($"P{i}", 1000 + i * 100), out _);
            var rank = TactiPulseLeaderboard.Submit(board, Entry("Low", 10), out var points);
            Assert.AreEqual(TactiPulseLeaderboard.MaxEntries + 1, rank);
            Assert.AreEqual(991, points);
            Assert.AreEqual(TactiPulseLeaderboard.MaxEntries, board.Count);
        }
    }

    public sealed class DifficultyTests
    {
        [Test]
        public void EveryDifficulty_KeepsTheRun_UnderThreeMinutes()
        {
            foreach (var profile in DifficultyProfile.All)
                Assert.Less(profile.MaxRunSeconds(), 180f, profile.Label);
        }

        [Test]
        public void Difficulties_AreOrdered_FromEasiestToHardest()
        {
            var all = DifficultyProfile.All;
            for (var i = 1; i < all.Length; i++)
            {
                Assert.Less(all[i].PreviewScale, all[i - 1].PreviewScale);
                Assert.Less(all[i].FireIntervalScale, all[i - 1].FireIntervalScale);
                Assert.Greater(all[i].DamageScale, all[i - 1].DamageScale);
                Assert.Greater(all[i].ScoreMultiplier, all[i - 1].ScoreMultiplier);
            }
        }
    }

    public sealed class ArenaStageTests
    {
        [Test]
        public void Arenas_GetHarder_InOrder()
        {
            var stages = TactiPulseArenaStages.All;
            Assert.AreEqual(3, stages.Length);
            for (var i = 1; i < stages.Length; i++)
            {
                Assert.LessOrEqual(stages[i].PreviewSeconds, stages[i - 1].PreviewSeconds);
                Assert.Less(stages[i].EnemyFireInterval, stages[i - 1].EnemyFireInterval);
                Assert.GreaterOrEqual(stages[i].Enemies.Length, stages[i - 1].Enemies.Length);
            }
        }

        [Test]
        public void SpawnPoints_And_Mines_AreInsideThePlayableDeck()
        {
            foreach (var stage in TactiPulseArenaStages.All)
            {
                foreach (var enemy in stage.Enemies)
                    foreach (var point in enemy.Patrol)
                        AssertInsideDeck(point, stage.Name);
                foreach (var mine in stage.Mines) AssertInsideDeck(mine, stage.Name);
            }
        }

        private static void AssertInsideDeck(Vector3 point, string stage)
        {
            Assert.That(point.x, Is.InRange(-8f, 8f), stage);
            Assert.That(point.z, Is.InRange(-4.75f, 4.75f), stage);
        }
    }

    public sealed class CountryTests
    {
        [Test]
        public void TwoLetterCode_FindsExactCountryFirst()
        {
            Assert.AreEqual("TZ", TactiPulseCountries.Search("tz", 4)[0].Code);
        }

        [Test]
        public void NamePrefix_IsCaseInsensitive()
        {
            Assert.AreEqual("Tanzania", TactiPulseCountries.Search("TAN", 4)[0].Name);
        }

        [Test]
        public void Search_RespectsLimit_AndHandlesEmptyQuery()
        {
            Assert.LessOrEqual(TactiPulseCountries.Search("a", 4).Count, 4);
            Assert.IsEmpty(TactiPulseCountries.Search("   ", 4));
        }

        [Test]
        public void Browse_StartsAtCurrentCountry_AndWrapsBothWays()
        {
            Assert.AreEqual("TZ", TactiPulseCountries.Browse("TZ", 0, 3)[0].Code);
            var last = TactiPulseCountries.All[TactiPulseCountries.All.Length - 1].Code;
            Assert.AreEqual(TactiPulseCountries.All[0].Code, TactiPulseCountries.Browse(last, 1, 1)[0].Code);
            Assert.AreEqual(last, TactiPulseCountries.Browse(TactiPulseCountries.All[0].Code, -1, 1)[0].Code);
            Assert.AreEqual(TactiPulseCountries.All[0].Code, TactiPulseCountries.Browse("", 0, 1)[0].Code);
        }

        [Test]
        public void CountryCodes_AreUnique()
        {
            var seen = new HashSet<string>();
            foreach (var country in TactiPulseCountries.All)
                Assert.IsTrue(seen.Add(country.Code), country.Code);
        }
    }

    public sealed class ResolutionTests
    {
        // Common booth, laptop and monitor resolutions, including 4:3 and 16:10.
        [TestCase(1280, 720)]
        [TestCase(1366, 768)]
        [TestCase(1600, 900)]
        [TestCase(1920, 1080)]
        [TestCase(2560, 1440)]
        [TestCase(3840, 2160)]
        [TestCase(1440, 900)]
        [TestCase(1920, 1200)]
        [TestCase(1024, 768)]
        public void MenuLayout_FitsOnScreen(int width, int height)
        {
            var size = TactiPulseUiScale.VirtualSize(width, height);
            Assert.GreaterOrEqual(size.x, TactiPulseUiScale.MenuLayoutWidth + 2 * 40f, "horizontal margin");
            Assert.GreaterOrEqual(size.y, TactiPulseUiScale.MenuLayoutHeight, "vertical fit");
        }

        [Test]
        public void ReferenceResolution_IsUnscaled()
        {
            Assert.AreEqual(1f, TactiPulseUiScale.Scale(1280, 720));
        }
    }

    public sealed class CombatRulesTests
    {
        [Test]
        public void Damage_ClampsAtZero_AndIgnoresNegativeDamage()
        {
            Assert.AreEqual(0f, TactiPulseCombatRules.ApplyDamage(10f, 25f));
            Assert.AreEqual(10f, TactiPulseCombatRules.ApplyDamage(10f, -5f));
        }

        [Test]
        public void CoverBetween_TwoPoints_IsDetected()
        {
            var cover = new List<Bounds> { new(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 2f, 1f)) };
            Assert.IsTrue(TactiPulseCombatRules.TryGetFirstHit(cover, new Vector3(-3f, 0f, 0f), new Vector3(3f, 0f, 0f), out var hit));
            Assert.AreEqual(-0.5f, hit.x, 1e-3f);
            Assert.IsFalse(TactiPulseCombatRules.TryGetFirstHit(cover, new Vector3(-3f, 0f, 2f), new Vector3(3f, 0f, 2f), out _));
        }

        [Test]
        public void FlatRadius_IgnoresHeight_AndIsRoundNotSquare()
        {
            var center = new Vector3(1f, 0f, 1f);
            Assert.IsTrue(TactiPulseCombatRules.WithinFlatRadius(center, new Vector3(1.4f, 1.2f, 1f), 0.5f),
                "a chest-height bolt above a floor pivot still counts");
            Assert.IsTrue(TactiPulseCombatRules.WithinFlatRadius(center, new Vector3(1.5f, 0f, 1f), 0.5f), "edge is inside");
            Assert.IsFalse(TactiPulseCombatRules.WithinFlatRadius(center, new Vector3(1.4f, 0f, 1.4f), 0.5f),
                "the corner of the bounding square is outside the circle");
        }
    }
}

namespace TactiPulse.Tests
{
    public sealed class ArtLibraryTests
    {
        [Test]
        public void ArtLibrary_IsCompleteForTheFacilityLook()
        {
            var art = TactiPulseArtLibrary.Load();
            Assert.IsNotNull(art, "Resources/TactiPulseArtLibrary is missing; run TactiPulse/Configure Art");
            Assert.IsTrue(art.HasAnimation, "every humanoid clip is assigned");
            Assert.IsNotNull(art.DeckMetal);
            Assert.IsNotNull(art.CoverMetal);
            Assert.IsNotNull(art.WallPanel);
            Assert.IsNotNull(art.Concrete);
            Assert.IsNotNull(art.Reflection);
        }

        [Test]
        public void PostProfile_IsAnAssetWithBloom_SoBuildStrippingKeepsIt()
        {
            // URP strips post shaders it cannot find in a VolumeProfile asset under Assets/.
            // A profile that exists only at runtime silently loses bloom in every player build.
            var profile = TactiPulseArtLibrary.Load()?.PostProfile;
            Assert.IsNotNull(profile, "the art library references the post-processing profile");
            StringAssert.StartsWith("Assets/", UnityEditor.AssetDatabase.GetAssetPath(profile));
            Assert.IsTrue(profile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom) && bloom.IsActive(),
                "the profile asset has an active bloom override");
        }
    }
}

namespace TactiPulse.Tests
{
    public sealed class LocomotionTests
    {
        private static readonly Vector3 North = Vector3.forward;

        [Test]
        public void MovingTowardTheAim_KeepsHipsStraight_AndWalksForward()
        {
            var (yaw, backpedal) = TactiPulseLocomotion.Legs(North, North, false);
            Assert.AreEqual(0f, yaw, 0.01f);
            Assert.IsFalse(backpedal);
        }

        [Test]
        public void Strafing_TurnsTheHipsTowardTheTravel_UpToTheLimit()
        {
            var (right, _) = TactiPulseLocomotion.Legs(North, Vector3.right, false);
            var (left, _) = TactiPulseLocomotion.Legs(North, Vector3.left, false);
            var (diagonal, _) = TactiPulseLocomotion.Legs(North, new Vector3(1f, 0f, 1f), false);
            Assert.AreEqual(TactiPulseLocomotion.MaxHipYaw, right, 0.01f);
            Assert.AreEqual(-TactiPulseLocomotion.MaxHipYaw, left, 0.01f);
            Assert.AreEqual(45f, diagonal, 0.01f);
        }

        [Test]
        public void MovingAwayFromTheAim_Backpedals_WithHipsFacingTheAim()
        {
            var (yaw, backpedal) = TactiPulseLocomotion.Legs(North, Vector3.back, false);
            Assert.IsTrue(backpedal);
            Assert.AreEqual(0f, yaw, 0.01f);
            // Back and to the right: walking backwards, so the hips turn front-left.
            var (diagonal, diagonalBack) = TactiPulseLocomotion.Legs(North, new Vector3(1f, 0f, -1f), false);
            Assert.IsTrue(diagonalBack);
            Assert.AreEqual(-45f, diagonal, 0.01f);
        }

        [Test]
        public void BackpedalChoice_HasHysteresis_SoItDoesNotFlickerNearSideways()
        {
            var nearSideways = Quaternion.Euler(0f, 105f, 0f) * North;
            Assert.IsFalse(TactiPulseLocomotion.Legs(North, nearSideways, false).backpedal, "not yet past the start angle");
            Assert.IsTrue(TactiPulseLocomotion.Legs(North, nearSideways, true).backpedal, "already backpedalling stays backpedalling");
        }

        [Test]
        public void SpeedScale_IsFullTowardTheAim_SlowerSideways_SlowestBackwards()
        {
            Assert.AreEqual(1f, TactiPulseLocomotion.SpeedScale(North, North), 0.001f);
            Assert.AreEqual(TactiPulseLocomotion.StrafeSpeedScale, TactiPulseLocomotion.SpeedScale(North, Vector3.right), 0.001f);
            Assert.AreEqual(TactiPulseLocomotion.BackpedalSpeedScale, TactiPulseLocomotion.SpeedScale(North, Vector3.back), 0.001f);
            Assert.AreEqual(1f, TactiPulseLocomotion.SpeedScale(North, Vector3.zero), 0.001f, "standing still is unscaled");
        }

        [Test]
        public void IsFacing_ToleratesSmallErrors_AndIgnoresHeight()
        {
            Assert.IsTrue(TactiPulseLocomotion.IsFacing(North, new Vector3(0.1f, 3f, 1f), 12f));
            Assert.IsFalse(TactiPulseLocomotion.IsFacing(North, Vector3.right, 12f));
            Assert.IsFalse(TactiPulseLocomotion.IsFacing(North, Vector3.zero, 12f));
        }
    }

    public sealed class FrameStatsTests
    {
        [Test]
        public void Summarises_AverageP95AndWorst()
        {
            var stats = new TactiPulseFrameStats();
            for (var i = 0; i < 95; i++) stats.Add(0.016f);
            for (var i = 0; i < 5; i++) stats.Add(0.050f);
            Assert.AreEqual(100, stats.Count);
            Assert.AreEqual(17.7f, stats.AverageMilliseconds, 0.01f);
            Assert.AreEqual(16f, stats.PercentileMilliseconds(0.95f), 0.01f);
            Assert.AreEqual(50f, stats.WorstMilliseconds, 0.01f);
        }

        [Test]
        public void StaysBounded_AndIgnoresInvalidSamples()
        {
            var stats = new TactiPulseFrameStats();
            stats.Add(0f);
            stats.Add(float.NaN);
            Assert.AreEqual(0, stats.Count);
            for (var i = 0; i < TactiPulseFrameStats.Capacity + 50; i++) stats.Add(0.01f);
            Assert.AreEqual(TactiPulseFrameStats.Capacity, stats.Count);
            stats.Reset();
            Assert.AreEqual(0, stats.Count);
            Assert.AreEqual(0f, stats.AverageMilliseconds);
        }
    }
}
