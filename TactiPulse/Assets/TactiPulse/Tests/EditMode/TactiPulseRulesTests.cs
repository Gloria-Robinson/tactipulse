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

    public sealed class MapTests
    {
        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        private static bool InCover(ArenaMap map, Vector3 point)
        {
            foreach (var (center, size) in map.Cover)
                if (Mathf.Abs(point.x - center.x) < size.x * 0.5f && Mathf.Abs(point.z - center.z) < size.z * 0.5f) return true;
            return false;
        }

        private static bool BodyOverlapsCover(ArenaMap map, Vector3 point)
        {
            var radius = TactiPulseArenaConfig.UnitRadius;
            foreach (var (center, size) in map.Cover)
            {
                var closestX = Mathf.Clamp(point.x, center.x - size.x * 0.5f, center.x + size.x * 0.5f);
                var closestZ = Mathf.Clamp(point.z, center.z - size.z * 0.5f, center.z + size.z * 0.5f);
                var dx = point.x - closestX;
                var dz = point.z - closestZ;
                if (dx * dx + dz * dz <= radius * radius) return true;
            }
            return false;
        }

        private static void AssertOnPlayableFloor(Vector3 point, string label)
        {
            Assert.That(point.x, Is.InRange(TactiPulseArenaConfig.UnitMinX, TactiPulseArenaConfig.UnitMaxX), label);
            Assert.That(point.z, Is.InRange(TactiPulseArenaConfig.UnitMinZ, TactiPulseArenaConfig.UnitMaxZ), label);
        }

        [Test]
        public void EveryMap_HasUniqueNameAndArt()
        {
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var map in TactiPulseMaps.All)
            {
                Assert.IsTrue(names.Add(map.Name), map.Name);
                Assert.IsNotNull(Resources.Load<Texture2D>("Art/Arenas/" + map.Id), $"{map.Name} picture");
            }
        }

        [Test]
        public void EveryMap_SuppliesAPosition_ForEveryThreat()
        {
            foreach (var map in TactiPulseMaps.All)
                foreach (var stage in TactiPulseArenaStages.All)
                {
                    foreach (var spec in stage.Enemies) Assert.AreEqual(4, map.Patrols[spec.Slot].Length, map.Name);
                    foreach (var spec in stage.Hazards) Assert.DoesNotThrow(() => map.Place(spec), map.Name);
                    foreach (var spec in stage.Gates) Assert.DoesNotThrow(() => map.Place(spec), map.Name);
                    foreach (var spec in stage.Turrets) Assert.DoesNotThrow(() => map.Place(spec), map.Name);
                    Assert.GreaterOrEqual(map.Mines.Length, stage.Mines.Length, map.Name);
                }
        }

        [Test]
        public void NothingStartsInsideCover()
        {
            foreach (var map in TactiPulseMaps.All)
            {
                Assert.IsFalse(InCover(map, map.Spawn), $"{map.Name} spawn");
                Assert.IsFalse(BodyOverlapsCover(map, map.Spawn), $"{map.Name} spawn body");
                AssertOnPlayableFloor(map.Spawn, $"{map.Name} spawn");
                Assert.IsFalse(InCover(map, map.Extraction), $"{map.Name} exit");
                foreach (var route in map.Patrols)
                    foreach (var point in route)
                    {
                        Assert.IsFalse(InCover(map, point), $"{map.Name} patrol {point}");
                        Assert.IsFalse(BodyOverlapsCover(map, point), $"{map.Name} patrol body {point}");
                        AssertOnPlayableFloor(point, $"{map.Name} patrol {point}");
                    }
                foreach (var mine in map.Mines)
                {
                    Assert.IsFalse(InCover(map, mine), $"{map.Name} mine {mine}");
                    Assert.Greater(Flat(mine, map.Spawn), 1f, $"{map.Name} mine on the spawn");
                    Assert.Greater(Flat(mine, map.ExtractionTrigger), 1.2f, $"{map.Name} mine on the exit");
                }
            }
        }
    }

    public sealed class CharacterTests
    {
        [Test]
        public void Headings_FollowTheSheetColumns()
        {
            Assert.AreEqual(0, TactiPulseCharacter.HeadingIndex(Vector3.forward));
            Assert.AreEqual(4, TactiPulseCharacter.HeadingIndex(Vector3.right));
            Assert.AreEqual(8, TactiPulseCharacter.HeadingIndex(Vector3.back));
            Assert.AreEqual(12, TactiPulseCharacter.HeadingIndex(Vector3.left));
            Assert.AreEqual(0, TactiPulseCharacter.HeadingIndex(new Vector3(-0.05f, 0f, 1f)), "wraps around");
        }

        [Test]
        public void Sheets_KeepTheirFullSize()
        {
            foreach (var sheet in new[] { "Operative_Sheet", "Hostile_Sheet" })
            {
                var texture = Resources.Load<Texture2D>("Art/Characters/" + sheet);
                Assert.IsNotNull(texture, sheet);
                Assert.AreEqual(3072, texture.width, $"{sheet}: set Max Size to 4096 in the import settings");
                Assert.AreEqual(3072, texture.height, sheet);
            }
        }
    }

    public sealed class StandingTests
    {
        [Test]
        public void Standing_MatchesTheBoardShown()
        {
            var board = new List<LeaderboardEntry>
            {
                new() { Id = "a", Score = 2845 }, new() { Id = "b", Score = 2212 }, new() { Id = "c", Score = 2110 }
            };
            Assert.AreEqual(3, TactiPulseLeaderboard.Standing(board, "c", 2110, out var toNext));
            Assert.AreEqual(103, toNext);
            Assert.AreEqual(2, TactiPulseLeaderboard.Standing(board, "new", 2500, out toNext), "not on the board yet");
            Assert.AreEqual(346, toNext);
            Assert.AreEqual(1, TactiPulseLeaderboard.Standing(board, "new", 9000, out toNext));
            Assert.AreEqual(0, toNext);
        }
    }

    public sealed class InteractionTests
    {
        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        [Test]
        public void Reload_MovesSpareRounds_IntoTheMagazine()
        {
            var ammo = new AmmoClip();
            for (var i = 0; i < AmmoClip.MagazineSize; i++) Assert.IsTrue(ammo.TryFire());
            Assert.IsFalse(ammo.TryFire(), "an empty magazine cannot fire");
            Assert.IsTrue(ammo.StartReload());
            Assert.IsFalse(ammo.TryFire(), "no firing while reloading");
            Assert.IsTrue(ammo.Tick(AmmoClip.ReloadSeconds + 0.01f));
            Assert.AreEqual(AmmoClip.MagazineSize, ammo.Loaded);
            Assert.AreEqual(AmmoClip.StartReserve - AmmoClip.MagazineSize, ammo.Reserve);
            Assert.IsFalse(ammo.StartReload(), "a full magazine needs no reload");
        }

        [Test]
        public void Crates_RespectTheLimit()
        {
            var ammo = new AmmoClip();
            Assert.IsTrue(ammo.AddCrate());
            Assert.AreEqual(AmmoClip.StartReserve + AmmoClip.CrateRounds, ammo.Reserve);
            Assert.IsTrue(ammo.AddCrate());
            Assert.AreEqual(AmmoClip.MaxReserve, ammo.Reserve);
            Assert.IsFalse(ammo.AddCrate(), "a full reserve leaves the crate on the floor");
        }

        [Test]
        public void Route_PaysOnlyWhenItReachesTheExit_AndIsWalked()
        {
            var exit = new Vector3(6f, 0f, 0f);
            var route = new RoutePlan();
            route.Begin(Vector3.zero);
            route.DrawTo(new Vector3(2f, 0f, 0f), exit, null);
            for (var x = 0f; x <= 2f; x += 0.2f) route.Visit(new Vector3(x, 0f, 0f));
            Assert.AreEqual(0, route.Bonus, "a route that stops early pays nothing");

            route.Begin(Vector3.zero);
            route.DrawTo(exit, exit, null);
            Assert.IsTrue(route.ReachesExit);
            Assert.AreEqual(0, route.Bonus, "nothing walked yet");
            for (var x = 0f; x <= 6f; x += 0.2f) route.Visit(new Vector3(x, 0f, 0f));
            Assert.AreEqual(TactiPulseScoreRules.RouteFollowed, route.Bonus);
        }

        [Test]
        public void CloseCalls_AreCapped_InTheScore()
        {
            var stats = new RunStats();
            for (var i = 0; i < 200; i++) stats.RegisterCloseCall();
            Assert.AreEqual(TactiPulseScoreRules.CloseCallCap * TactiPulseScoreRules.CloseCall, TactiPulseScoreRules.Score(stats));
        }

        [Test]
        public void ControllerNames_CanBeTyped()
        {
            Assert.AreEqual("A", TactiPulseArena3D.EditName("", Vector2.up));
            Assert.AreEqual("B", TactiPulseArena3D.EditName("A", Vector2.up));
            Assert.AreEqual("9", TactiPulseArena3D.EditName("A", Vector2.down));
            Assert.AreEqual("BA", TactiPulseArena3D.EditName("B", Vector2.right));
            Assert.AreEqual("B", TactiPulseArena3D.EditName("BA", Vector2.left));
        }

        [Test]
        public void EveryMap_HasReachableItems()
        {
            foreach (var map in TactiPulseMaps.All)
            {
                var items = new List<Vector3> { map.Medkit, map.Intel };
                items.AddRange(map.Ammo);
                items.AddRange(map.Barrels);
                items.AddRange(map.Consoles);
                Assert.GreaterOrEqual(map.Consoles.Length, map.Gates.Length, map.Name);
                foreach (var stage in TactiPulseArenaStages.All)
                {
                    Assert.GreaterOrEqual(map.Ammo.Length, stage.AmmoCrates, map.Name);
                    Assert.GreaterOrEqual(map.Barrels.Length, stage.Barrels, map.Name);
                }
                foreach (var item in items)
                {
                    Assert.That(item.x, Is.InRange(TactiPulseArenaConfig.PlayerMinX, TactiPulseArenaConfig.PlayerMaxX), map.Name);
                    Assert.That(item.z, Is.InRange(TactiPulseArenaConfig.PlayerMinZ, TactiPulseArenaConfig.PlayerMaxZ), map.Name);
                    foreach (var (center, size) in map.Cover)
                        Assert.IsFalse(Mathf.Abs(item.x - center.x) < size.x * 0.5f && Mathf.Abs(item.z - center.z) < size.z * 0.5f, $"{map.Name} {item}");
                    foreach (var mine in map.Mines) Assert.Greater(Flat(item, mine), 1f, $"{map.Name} item on a mine");
                }
            }
        }

        [Test]
        public void ItemArt_Exists()
        {
            foreach (var art in new[] { "AmmoCrate", "Medkit", "Intel", "Barrel", "ConsoleOn", "ConsoleOff", "LaserPost", "Mine", "Barrier", "Turret0", "Turret7" })
                Assert.IsNotNull(Resources.Load<Texture2D>("Art/Items/" + art), art);
        }
    }

    public sealed class OnlineBoardTests
    {
        [Test]
        public void Address_IsTheFirstSecureLine_AndEmptyMeansOffline()
        {
            Assert.AreEqual("", TactiPulseOnlineBoard.ReadAddress("Paste the address below\n\n"));
            Assert.AreEqual("https://a.workers.dev", TactiPulseOnlineBoard.ReadAddress("note\r\nhttps://a.workers.dev/\r\n"));
            Assert.AreEqual("", TactiPulseOnlineBoard.ReadAddress("http://not-secure.example"));
        }

        [Test]
        public void Board_ReadsTheServersAnswer()
        {
            var board = TactiPulseOnlineBoard.ReadBoard("{\"entries\":[{\"id\":\"x\",\"nickname\":\"ASHA\",\"country\":\"TZ\",\"map\":\"HANGAR 9\"," +
                                                        "\"difficulty\":\"ELITE\",\"score\":9120,\"cores\":3,\"playedAt\":1797433200000}]}");
            Assert.AreEqual(1, board.Count);
            Assert.AreEqual("ASHA", board[0].Nickname);
            Assert.AreEqual(9120, board[0].Score);
            Assert.AreEqual(2026, new System.DateTime(board[0].Timestamp).Year);
            Assert.IsEmpty(TactiPulseOnlineBoard.ReadBoard("not json"));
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
        public void BodyRadius_OverlapsCover_EvenWhenThePivotIsOutside()
        {
            var cover = new List<Bounds> { new(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 2f, 1f)) };
            Assert.IsTrue(TactiPulseCombatRules.Overlaps(cover, new Vector3(0.6f, 0f, 0f), 0.2f, 0.5f),
                "a body beside the crate still overlaps");
            Assert.IsFalse(TactiPulseCombatRules.Overlaps(cover, new Vector3(0.8f, 0f, 0f), 0.2f, 0.5f),
                "clear of the crate plus body radius");
            Assert.IsTrue(TactiPulseCombatRules.Contains(cover, new Vector3(0.4f, 0f, 0f), 0.5f));
            Assert.IsFalse(TactiPulseCombatRules.Contains(cover, new Vector3(0.6f, 0f, 0f), 0.5f),
                "pivot-only checks miss the same near overlap");
        }
    }
}
