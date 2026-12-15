using System.Collections.Generic;
using TactiPulse.Combat;
using TactiPulse.Core;
using TactiPulse.Presentation;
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

        private const string CountryKey = "TactiPulse.Settings.Country";
        private const int CountrySuggestions = 4;

        // Survive the scene reload used for "retry with the same settings".
        private static string retryNickname;
        private static Difficulty retryDifficulty = Difficulty.Operative;
        private static string retryCountry;

        private DifficultyProfile profile = DifficultyProfile.For(Difficulty.Operative);
        private string countryCode = "";
        private string countryQuery = "";
        private int countryHighlight;
        private int welcomeFocus;                 // 0 = nickname, 1 = country search.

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
            // The booth's country is remembered so most visitors only type a nickname.
            countryCode = PlayerPrefs.GetString(CountryKey, "");
            if (string.IsNullOrEmpty(retryNickname)) return;
            nickname = retryNickname;
            profile = DifficultyProfile.For(retryDifficulty);
            countryCode = retryCountry ?? countryCode;
            retryNickname = null;
            onWelcome = false;
        }

        /// <summary>Single entry point for player damage so every hit is recorded as evidence.</summary>
        private void TakeDamage(float amount, bool discreteHit)
        {
            if (amount <= 0f || health <= 0f) return;
            var before = health;
            health = TactiPulseCombatRules.ApplyDamage(health, amount * profile.DamageScale);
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
            finalScore = TactiPulseScoreRules.Score(stats, profile.ScoreMultiplier);
            finalTitle = TactiPulseTitles.For(stats, TactiPulseArenaStages.All.Length);
            var entry = new LeaderboardEntry
            {
                Nickname = nickname,
                Score = finalScore,
                Cores = stats.CoresSecured,
                Country = countryCode,
                Difficulty = profile.Label,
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
                retryDifficulty = profile.Level;
                retryCountry = countryCode;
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
            DrawRect(new Rect(0f, 0f, width, height), Ink.WithAlpha(0.85f));
            var cx = width * 0.5f - 60f;
            GUI.Label(new Rect(cx - 300f, 40f, 600f, 60f), "TACTIPULSE", titleStyle);
            GUI.Label(new Rect(cx - 320f, 98f, 640f, 22f), "SEE THE DANGER. CHOOSE A ROUTE. SURVIVE THE EXECUTION.", microStyle);
            GUI.Label(new Rect(cx - 320f, 122f, 640f, 22f),
                "3 ARENAS // STUDY EACH PREVIEW, CLEAR THE HOSTILES, REACH THE GREEN CORE", microStyle);

            var e = Event.current;
            var keyDown = e.type == EventType.KeyDown;
            if (keyDown && e.keyCode == KeyCode.Tab)
            {
                welcomeFocus = 1 - welcomeFocus;
                e.Use();
            }

            // Nickname.
            var nickRect = new Rect(cx - 150f, 186f, 300f, 40f);
            GUI.Label(new Rect(cx - 160f, 162f, 320f, 20f), "NICKNAME", microStyle);
            DrawPanel(new Rect(cx - 160f, 182f, 320f, 48f), welcomeFocus == 0 ? Lime : Mint, "");
            if (e.type == EventType.MouseDown && nickRect.Contains(e.mousePosition)) welcomeFocus = 0;
            var field = new GUIStyle(numberStyle) { alignment = TextAnchor.MiddleCenter, normal = { textColor = White } };
            GUI.SetNextControlName("Nickname");
            nickname = GUI.TextField(nickRect, nickname, NicknameMaxLength, field).ToUpperInvariant();

            // Difficulty: buttons, or Up/Down while the nickname field is focused.
            GUI.Label(new Rect(cx - 220f, 246f, 440f, 20f), "DIFFICULTY", microStyle);
            if (keyDown && welcomeFocus == 0 && (e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow))
            {
                var step = e.keyCode == KeyCode.DownArrow ? 1 : -1;
                var next = Mathf.Clamp((int)profile.Level + step, 0, DifficultyProfile.All.Length - 1);
                profile = DifficultyProfile.All[next];
                audio.Play(Sfx.Click);
                e.Use();
            }
            for (var i = 0; i < DifficultyProfile.All.Length; i++)
            {
                var option = DifficultyProfile.All[i];
                var rect = new Rect(cx - 225f + i * 152f, 268f, 144f, 40f);
                var selected = option == profile;
                DrawPanel(rect, selected ? Lime : Mint.WithAlpha(0.4f), option.Label);
                if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
                {
                    profile = option;
                    audio.Play(Sfx.Click);
                    e.Use();
                }
            }
            GUI.Label(new Rect(cx - 320f, 312f, 640f, 20f),
                $"{profile.Blurb}   //   MAX RUN {profile.MaxRunSeconds():0}s", microStyle);

            // Country: type to search, Up/Down to choose, Enter to confirm.
            var countryLabel = TactiPulseCountries.TryFind(countryCode, out var chosen)
                ? $"COUNTRY // {chosen.Code} {chosen.Name.ToUpperInvariant()}" : "COUNTRY // TYPE TO SEARCH (OPTIONAL)";
            GUI.Label(new Rect(cx - 220f, 344f, 440f, 20f), countryLabel, microStyle);
            var searchRect = new Rect(cx - 150f, 368f, 300f, 36f);
            DrawPanel(new Rect(cx - 160f, 364f, 320f, 44f), welcomeFocus == 1 ? Lime : Mint, "");
            if (e.type == EventType.MouseDown && searchRect.Contains(e.mousePosition)) welcomeFocus = 1;
            var matches = TactiPulseCountries.Search(countryQuery, CountrySuggestions);
            countryHighlight = Mathf.Clamp(countryHighlight, 0, Mathf.Max(0, matches.Count - 1));
            if (keyDown && welcomeFocus == 1 && matches.Count > 0)
            {
                if (e.keyCode == KeyCode.DownArrow) { countryHighlight = (countryHighlight + 1) % matches.Count; e.Use(); }
                else if (e.keyCode == KeyCode.UpArrow) { countryHighlight = (countryHighlight + matches.Count - 1) % matches.Count; e.Use(); }
                else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    SelectCountry(matches[countryHighlight]);
                    e.Use();
                    return;
                }
            }
            GUI.SetNextControlName("Country");
            var query = GUI.TextField(searchRect, countryQuery, 24, field);
            if (query != countryQuery) countryHighlight = 0;
            countryQuery = query;
            for (var i = 0; i < matches.Count; i++)
            {
                var row = new Rect(cx - 150f, 412f + i * 28f, 300f, 26f);
                if (i == countryHighlight) DrawRect(row, Lime.WithAlpha(0.2f));
                GUI.Label(row, $"{matches[i].Code}  {matches[i].Name.ToUpperInvariant()}", microStyle);
                if (e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    SelectCountry(matches[i]);
                    e.Use();
                }
            }
            GUI.FocusControl(welcomeFocus == 0 ? "Nickname" : "Country");

            GUI.Label(new Rect(cx - 320f, height - 92f, 640f, 22f),
                "TAB // SWITCH FIELD   UP-DOWN // DIFFICULTY OR COUNTRY   MOVE // WASD   FIRE // CLICK   PARRY // Q OR RMB", microStyle);
            GUI.Label(new Rect(cx - 320f, height - 66f, 640f, 22f),
                string.IsNullOrWhiteSpace(nickname) ? "TYPE A NICKNAME TO BEGIN" : "PRESS ENTER TO START", microStyle);
            DrawLeaderboard(new Rect(width - 400f, 110f, 370f, 300f), -1);

            var submit = keyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            if (!submit || string.IsNullOrWhiteSpace(nickname)) return;
            nickname = nickname.Trim();
            onWelcome = false;
            LoadStage(0);       // Re-time the first arena for the chosen difficulty.
            e.Use();
        }

        private void SelectCountry(Country country)
        {
            countryCode = country.Code;
            countryQuery = "";
            countryHighlight = 0;
            welcomeFocus = 0;
            PlayerPrefs.SetString(CountryKey, countryCode);
            audio.Play(Sfx.Click);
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
            GUI.Label(new Rect(left, 208f, 460f, 18f),
                $"{profile.Label} DIFFICULTY // SCORE x{profile.ScoreMultiplier:0.##}", microStyle);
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

            var who = string.IsNullOrEmpty(countryCode) ? nickname : $"{nickname} [{countryCode}]";
            var rankText = finalRank <= 1 ? $"{who} // RANK #1 ON THE BOARD"
                : $"{who} // RANK #{finalRank} // {pointsToNextRank:N0} PTS TO PASS #{finalRank - 1}";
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
                var country = string.IsNullOrEmpty(entry.Country) ? "--" : entry.Country;
                var level = string.IsNullOrEmpty(entry.Difficulty) ? "-" : entry.Difficulty.Substring(0, 1);
                GUI.Label(row, $"#{i + 1:00}  {country}  {entry.Nickname,-12}  {level}  {entry.Cores}/{TactiPulseArenaStages.All.Length}  {entry.Score,7:N0}", microStyle);
            }
        }
    }
}
