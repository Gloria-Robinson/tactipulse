using System.Collections.Generic;
using TactiPulse.Combat;
using TactiPulse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TactiPulse
{
    /// <summary>
    /// Booth flow: nickname welcome screen, evidence-based run stats, results card,
    /// offline leaderboard and operator reset.
    /// Controls: Enter starts / next player, R retries with the same nickname,
    /// F10 returns to the welcome screen at any time, Shift+F12 clears the leaderboard.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const int NicknameMaxLength = 12;

        // Survives the scene reload used for "retry with the same nickname".
        private static string retryNickname;

        private readonly RunStats stats = new();
        private string nickname = "";
        private bool onWelcome = true;
        private bool arenaDamaged;
        private bool runRecorded;
        private int finalScore;
        private int finalRank;
        private int pointsToNextRank;
        private PerformanceTitle finalTitle;
        private List<LeaderboardEntry> leaderboard = new();

        private void InitializeBooth()
        {
            leaderboard = TactiPulseLeaderboard.Load();
            if (string.IsNullOrEmpty(retryNickname)) return;
            nickname = retryNickname;
            retryNickname = null;
            onWelcome = false;
        }

        /// <summary>Single entry point for player damage so every hit is recorded as evidence.</summary>
        private void TakeDamage(float amount, bool discreteHit)
        {
            if (amount <= 0f || health <= 0f) return;
            var before = health;
            health = TactiPulseCombatRules.ApplyDamage(health, amount);
            stats.EnergyLost += before - health;
            arenaDamaged = true;
            if (!discreteHit) return;
            stats.HitsTaken++;
            stats.BreakStreak();
        }

        /// <summary>Called once whenever an arena reaches Results.</summary>
        private void RecordArenaResult()
        {
            if (runClock.Outcome == RunOutcome.Extracted)
            {
                stats.CoresSecured++;
                stats.TimeRemainingBanked += runClock.TimeRemaining;
                if (!arenaDamaged) stats.NoDamageArenas++;
            }
            arenaDamaged = false;
            if (runClock.Outcome == RunOutcome.Extracted && !IsFinalStage) return;

            runRecorded = true;
            finalScore = TactiPulseScoreRules.Score(stats);
            finalTitle = TactiPulseTitles.For(stats, TactiPulseArenaStages.All.Length);
            var entry = new LeaderboardEntry
            {
                Nickname = nickname,
                Score = finalScore,
                Cores = stats.CoresSecured,
                Timestamp = System.DateTime.UtcNow.Ticks
            };
            finalRank = TactiPulseLeaderboard.Submit(leaderboard, entry, out pointsToNextRank);
            TactiPulseLeaderboard.Save(leaderboard);
        }

        private void UpdateBoothInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f10Key.wasPressedThisFrame) NextPlayer();
            if (keyboard.f12Key.wasPressedThisFrame && keyboard.shiftKey.isPressed)
            {
                TactiPulseLeaderboard.Clear();
                leaderboard.Clear();
            }
            if (!runRecorded) return;
            if (keyboard.rKey.wasPressedThisFrame)
            {
                retryNickname = nickname;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                NextPlayer();
        }

        private static void NextPlayer()
        {
            retryNickname = null;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void DrawWelcome(float width, float height)
        {
            DrawRect(new Rect(0f, 0f, width, height), Ink.WithAlpha(0.82f));
            GUI.Label(new Rect(width * 0.5f - 300f, height * 0.5f - 190f, 600f, 60f), "TACTIPULSE", titleStyle);
            GUI.Label(new Rect(width * 0.5f - 320f, height * 0.5f - 130f, 640f, 22f),
                "SEE THE DANGER. CHOOSE A ROUTE. SURVIVE THE EXECUTION.", microStyle);
            GUI.Label(new Rect(width * 0.5f - 320f, height * 0.5f - 98f, 640f, 22f),
                "3 ARENAS // STUDY EACH PREVIEW, CLEAR THE HOSTILES, REACH THE GREEN CORE", microStyle);

            GUI.Label(new Rect(width * 0.5f - 160f, height * 0.5f - 50f, 320f, 20f), "ENTER NICKNAME", microStyle);
            var e = Event.current;
            var submit = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            GUI.SetNextControlName("Nickname");
            var field = new GUIStyle(numberStyle) { alignment = TextAnchor.MiddleCenter, normal = { textColor = White } };
            DrawPanel(new Rect(width * 0.5f - 160f, height * 0.5f - 26f, 320f, 48f), Mint, "");
            nickname = GUI.TextField(new Rect(width * 0.5f - 150f, height * 0.5f - 22f, 300f, 40f), nickname,
                NicknameMaxLength, field).ToUpperInvariant();
            GUI.FocusControl("Nickname");

            GUI.Label(new Rect(width * 0.5f - 320f, height * 0.5f + 40f, 640f, 22f),
                "MOVE // WASD   AIM // MOUSE   FIRE // CLICK OR SPACE   PARRY CYAN SHOTS // Q OR RMB", microStyle);
            GUI.Label(new Rect(width * 0.5f - 320f, height * 0.5f + 80f, 640f, 22f),
                string.IsNullOrWhiteSpace(nickname) ? "TYPE A NICKNAME TO BEGIN" : "PRESS ENTER TO START", microStyle);
            DrawLeaderboard(new Rect(width - 330f, 110f, 290f, 300f), -1);

            if (!submit || string.IsNullOrWhiteSpace(nickname)) return;
            nickname = nickname.Trim();
            onWelcome = false;
            e.Use();
        }

        private void DrawResultsCard(float width, float height)
        {
            DrawRect(new Rect(0f, 0f, width, height), Ink.WithAlpha(0.7f));
            var headline = runClock.Outcome switch
            {
                RunOutcome.Extracted => "RUN COMPLETE",
                RunOutcome.EnergyDepleted => "SIGNAL LOST",
                _ => "TIME EXPIRED"
            };
            var left = width * 0.5f - 420f;
            GUI.Label(new Rect(left, 110f, 460f, 50f), headline, titleStyle);
            GUI.Label(new Rect(left, 165f, 460f, 50f), $"{finalScore:N0}", titleStyle);
            DrawPanel(new Rect(left + 40f, 225f, 380f, 64f), Lime, finalTitle.Name);
            GUI.Label(new Rect(left, 295f, 460f, 20f), finalTitle.Evidence, microStyle);

            var lines = new[]
            {
                $"CORES SECURED {stats.CoresSecured}/{TactiPulseArenaStages.All.Length}   x{TactiPulseScoreRules.CoreSecured}",
                $"TIME BANKED {Mathf.FloorToInt(stats.TimeRemainingBanked)}s   x{TactiPulseScoreRules.PerSecondRemaining}",
                $"HOSTILES {stats.HostilesEliminated}   x{TactiPulseScoreRules.HostileEliminated}    TURRETS {stats.TurretsDisabled}   x{TactiPulseScoreRules.TurretDisabled}",
                $"PERFECT PARRIES {stats.PerfectParries}   x{TactiPulseScoreRules.PerfectParry}    NO-DAMAGE ARENAS {stats.NoDamageArenas}   x{TactiPulseScoreRules.NoDamageArena}",
                $"BEST STREAK {stats.BestStreak}   +{stats.StreakBonus}",
                $"HITS TAKEN {stats.HitsTaken}    ENERGY LOST {stats.EnergyLost:0}   -{Mathf.RoundToInt(stats.EnergyLost * TactiPulseScoreRules.PenaltyPerEnergyLost)}"
            };
            for (var i = 0; i < lines.Length; i++)
                GUI.Label(new Rect(left, 330f + i * 24f, 460f, 22f), lines[i], microStyle);

            var rankText = finalRank <= 1 ? $"{nickname} // RANK #1 ON THE BOARD"
                : $"{nickname} // RANK #{finalRank} // {pointsToNextRank:N0} PTS TO PASS #{finalRank - 1}";
            GUI.Label(new Rect(left, 485f, 460f, 22f), rankText, microStyle);
            GUI.Label(new Rect(left, 520f, 460f, 22f), "R // RETRY      ENTER // NEXT PLAYER", microStyle);
            DrawLeaderboard(new Rect(width * 0.5f + 80f, 110f, 340f, 330f), finalRank);
        }

        private void DrawLeaderboard(Rect area, int highlightRank)
        {
            DrawPanel(new Rect(area.x, area.y, area.width, 40f), Mint, "BOOTH LEADERBOARD");
            if (leaderboard.Count == 0)
            {
                GUI.Label(new Rect(area.x, area.y + 50f, area.width, 22f), "NO RUNS YET // BE THE FIRST", microStyle);
                return;
            }
            for (var i = 0; i < leaderboard.Count; i++)
            {
                var row = new Rect(area.x, area.y + 50f + i * 26f, area.width, 24f);
                if (i + 1 == highlightRank) DrawRect(row, Lime.WithAlpha(0.18f));
                var entry = leaderboard[i];
                GUI.Label(row, $"#{i + 1:00}  {entry.Nickname,-12}  {entry.Cores}/{TactiPulseArenaStages.All.Length}  {entry.Score,7:N0}", microStyle);
            }
        }
    }
}
