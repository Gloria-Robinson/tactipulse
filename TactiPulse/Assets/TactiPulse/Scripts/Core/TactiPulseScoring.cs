using System.Collections.Generic;
using UnityEngine;

namespace TactiPulse.Core
{
    /// <summary>Evidence recorded during a run. Every score and title is derived from these counts.</summary>
    internal sealed class RunStats
    {
        internal int CoresSecured;
        internal float TimeRemainingBanked;     // Seconds left on the clock at each extraction, summed.
        internal int HostilesEliminated;
        internal int TurretsDisabled;
        internal int PerfectParries;
        internal int HitsTaken;                 // Discrete hits: projectiles and mines.
        internal float EnergyLost;
        internal int NoDamageArenas;
        internal int Streak;
        internal int BestStreak;
        internal int StreakBonus;
        internal int IntelCollected;
        internal int LasersDisabled;
        internal int CloseCalls;
        internal int RouteBonus;                // Summed RoutePlan.Bonus of every cleared arena.

        /// <summary>Kills, parries, barrels and switches pay more the longer the combo; taking a hit breaks it.</summary>
        internal void RegisterStreakAction()
        {
            Streak = Mathf.Min(Streak + 1, TactiPulseScoreRules.StreakCap);
            BestStreak = Mathf.Max(BestStreak, Streak);
            StreakBonus += TactiPulseScoreRules.StreakStepBonus * (Streak - 1);
        }

        /// <summary>Hits and close calls keep the combo growing but pay nothing by themselves.</summary>
        internal void ExtendStreak()
        {
            Streak = Mathf.Min(Streak + 1, TactiPulseScoreRules.StreakCap);
            BestStreak = Mathf.Max(BestStreak, Streak);
        }

        internal void RegisterCloseCall()
        {
            CloseCalls++;
            ExtendStreak();
        }

        internal void BreakStreak() => Streak = 0;
    }

    /// <summary>The one place score values live; results screen and docs read from here.</summary>
    internal static class TactiPulseScoreRules
    {
        internal const int CoreSecured = 1000;
        internal const int PerSecondRemaining = 10;
        internal const int HostileEliminated = 100;
        internal const int TurretDisabled = 200;
        internal const int PerfectParry = 150;
        internal const int NoDamageArena = 500;
        internal const int StreakStepBonus = 25;
        internal const int StreakCap = 10;
        internal const int IntelChip = 250;
        internal const int LaserDisabled = 100;
        internal const int CloseCall = 20;
        internal const int CloseCallCap = 20;       // Dodging forever must not beat finishing fast.
        internal const int RouteFollowed = 300;     // Per arena, for walking the whole drawn route.
        internal const float PenaltyPerEnergyLost = 2f;

        /// <summary>Base points from evidence, scaled by the difficulty multiplier.</summary>
        internal static int Score(RunStats s, float difficultyMultiplier = 1f)
        {
            var total = s.CoresSecured * CoreSecured
                        + Mathf.FloorToInt(s.TimeRemainingBanked) * PerSecondRemaining
                        + s.HostilesEliminated * HostileEliminated
                        + s.TurretsDisabled * TurretDisabled
                        + s.PerfectParries * PerfectParry
                        + s.NoDamageArenas * NoDamageArena
                        + s.StreakBonus
                        + s.IntelCollected * IntelChip
                        + s.LasersDisabled * LaserDisabled
                        + Mathf.Min(s.CloseCalls, CloseCallCap) * CloseCall
                        + s.RouteBonus
                        - Mathf.RoundToInt(s.EnergyLost * PenaltyPerEnergyLost);
            return Mathf.Max(0, Mathf.RoundToInt(total * difficultyMultiplier));
        }
    }

    internal readonly struct PerformanceTitle
    {
        internal readonly string Name;
        internal readonly string Evidence;
        internal PerformanceTitle(string name, string evidence) { Name = name; Evidence = evidence; }
    }

    /// <summary>Deterministic, ordered title table: the first rule that matches wins.</summary>
    internal static class TactiPulseTitles
    {
        private sealed class Rule
        {
            internal string Name;
            internal System.Func<RunStats, int, bool> Matches;
            internal System.Func<RunStats, int, string> Evidence;
        }

        private static readonly List<Rule> Rules = new()
        {
            new Rule { Name = "UNTOUCHABLE", Matches = (s, n) => s.CoresSecured == n && s.HitsTaken == 0 && s.EnergyLost < 1f,
                Evidence = (s, n) => $"ALL {n} CORES // ZERO DAMAGE" },
            new Rule { Name = "CLUTCH ARCHITECT", Matches = (s, n) => s.CoresSecured == n && s.EnergyLost <= 40f,
                Evidence = (s, n) => $"ALL {n} CORES // ONLY {s.EnergyLost:0} ENERGY LOST" },
            new Rule { Name = "PARRY SPECIALIST", Matches = (s, n) => s.PerfectParries >= 5,
                Evidence = (s, n) => $"{s.PerfectParries} PERFECT PARRIES" },
            new Rule { Name = "CORE RUNNER", Matches = (s, n) => s.CoresSecured == n,
                Evidence = (s, n) => $"ALL {n} CORES SECURED" },
            new Rule { Name = "BREACHER", Matches = (s, n) => s.CoresSecured >= 2,
                Evidence = (s, n) => $"{s.CoresSecured} CORES SECURED" },
            new Rule { Name = "SHARPSHOOTER", Matches = (s, n) => s.HostilesEliminated + s.TurretsDisabled >= 4,
                Evidence = (s, n) => $"{s.HostilesEliminated} HOSTILES + {s.TurretsDisabled} TURRETS DOWN" },
            new Rule { Name = "RECRUIT", Matches = (s, n) => true,
                Evidence = (s, n) => $"{s.CoresSecured} CORES // KEEP TRAINING" }
        };

        internal static PerformanceTitle For(RunStats stats, int arenaCount)
        {
            foreach (var rule in Rules)
                if (rule.Matches(stats, arenaCount))
                    return new PerformanceTitle(rule.Name, rule.Evidence(stats, arenaCount));
            return new PerformanceTitle("RECRUIT", "");
        }
    }
}
