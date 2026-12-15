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
        private int countryBrowseOffset;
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

        private GUIStyle heroStyle;
        private GUIStyle headingStyle;
        private GUIStyle captionStyle;
        private GUIStyle fieldStyle;
        private GUIStyle buttonStyle;
        private GUIStyle rowStyle;

        private void InitializeMenuStyles()
        {
            if (heroStyle != null) return;
            heroStyle = new GUIStyle(titleStyle) { fontSize = 60 };
            headingStyle = new GUIStyle(titleStyle) { fontSize = 13, alignment = TextAnchor.MiddleLeft, normal = { textColor = Mint } };
            captionStyle = new GUIStyle(titleStyle) { fontSize = 13, fontStyle = FontStyle.Normal, normal = { textColor = Mint.WithAlpha(0.8f) } };
            fieldStyle = new GUIStyle(titleStyle)
            {
                fontSize = 24, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(16, 16, 0, 0),
                normal = { textColor = White, background = null }, focused = { textColor = White, background = null },
                hover = { textColor = White, background = null }
            };
            buttonStyle = new GUIStyle(titleStyle) { fontSize = 18 };
            rowStyle = new GUIStyle(titleStyle) { fontSize = 15, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft };
        }

        /// <summary>Dark card with a keyline border and clipped-corner accents.</summary>
        private void DrawCard(Rect rect, Color accent)
        {
            DrawRect(rect, Ink.WithAlpha(0.9f));
            var line = accent.WithAlpha(0.35f);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), line);
            DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), line);
            DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), line);
            DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), line);
            DrawRect(new Rect(rect.x, rect.y, 28f, 3f), accent);
            DrawRect(new Rect(rect.x, rect.y, 3f, 28f), accent);
            DrawRect(new Rect(rect.xMax - 28f, rect.yMax - 3f, 28f, 3f), accent);
            DrawRect(new Rect(rect.xMax - 3f, rect.yMax - 28f, 3f, 28f), accent);
        }

        private void DrawField(Rect rect, bool focused)
        {
            DrawRect(rect, Color.black.WithAlpha(0.45f));
            DrawRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), focused ? Lime : Mint.WithAlpha(0.45f));
        }

        /// <summary>Selectable option button; returns true when clicked.</summary>
        private bool DrawOption(Rect rect, string label, string sublabel, bool selected, bool interactive = true)
        {
            var e = Event.current;
            var hovered = rect.Contains(e.mousePosition);
            DrawRect(rect, selected ? Lime.WithAlpha(0.22f) : hovered ? Mint.WithAlpha(0.12f) : Color.black.WithAlpha(0.4f));
            var border = selected ? Lime : Mint.WithAlpha(0.35f);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), border);
            DrawRect(new Rect(rect.x, rect.yMax - (selected ? 3f : 1f), rect.width, selected ? 3f : 1f), border);
            DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), border);
            DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), border);
            var hasSub = !string.IsNullOrEmpty(sublabel);
            GUI.Label(new Rect(rect.x, rect.y + (hasSub ? 6f : 0f), rect.width, hasSub ? 26f : rect.height), label, buttonStyle);
            if (hasSub) GUI.Label(new Rect(rect.x, rect.y + 30f, rect.width, 18f), sublabel, captionStyle);
            if (!interactive || e.type != EventType.MouseDown || !hovered) return false;
            e.Use();
            return true;
        }

        private void DrawWelcome(float width, float height)
        {
            InitializeMenuStyles();
            GUI.skin.settings.selectionColor = Mint.WithAlpha(0.35f);
            GUI.skin.settings.cursorColor = Lime;
            DrawRect(new Rect(0f, 0f, width, height), Ink.WithAlpha(0.88f));

            var e = Event.current;
            var keyDown = e.type == EventType.KeyDown;
            if (keyDown && e.keyCode == KeyCode.Tab)
            {
                welcomeFocus = 1 - welcomeFocus;
                e.Use();
            }

            // Hero.
            var cx = width * 0.5f;
            GUI.Label(new Rect(cx - 400f, 34f, 800f, 70f), "TACTIPULSE", heroStyle);
            GUI.Label(new Rect(cx - 400f, 102f, 800f, 22f),
                "SEE THE DANGER  //  CHOOSE A ROUTE  //  SURVIVE THE EXECUTION", captionStyle);

            // Layout: setup card on the left, leaderboard on the right.
            const float gap = 24f;
            var setup = new Rect(cx - 560f, 146f, 640f, 440f);
            var board = new Rect(setup.xMax + gap, 146f, 1120f - 640f - gap, 440f);
            DrawCard(setup, Lime);
            var x = setup.x + 32f;
            var inner = setup.width - 64f;

            // 01 Nickname.
            GUI.Label(new Rect(x, setup.y + 22f, inner, 20f), "01  //  NICKNAME", headingStyle);
            var nickRect = new Rect(x, setup.y + 46f, inner, 50f);
            DrawField(nickRect, welcomeFocus == 0);
            if (e.type == EventType.MouseDown && nickRect.Contains(e.mousePosition)) welcomeFocus = 0;
            GUI.SetNextControlName("Nickname");
            nickname = GUI.TextField(nickRect, nickname, NicknameMaxLength, fieldStyle).ToUpperInvariant();
            if (string.IsNullOrEmpty(nickname))
                GUI.Label(new Rect(nickRect.x + 16f, nickRect.y, inner, nickRect.height), "TYPE YOUR NAME",
                    new GUIStyle(fieldStyle) { normal = { textColor = Mint.WithAlpha(0.35f) } });

            // 02 Difficulty.
            GUI.Label(new Rect(x, setup.y + 122f, inner, 20f), "02  //  DIFFICULTY", headingStyle);
            if (keyDown && welcomeFocus == 0 && (e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow))
            {
                var step = e.keyCode == KeyCode.DownArrow ? 1 : -1;
                profile = DifficultyProfile.All[Mathf.Clamp((int)profile.Level + step, 0, DifficultyProfile.All.Length - 1)];
                audio.Play(Sfx.Click);
                e.Use();
            }
            var count = DifficultyProfile.All.Length;
            var optionWidth = (inner - 12f * (count - 1)) / count;
            for (var i = 0; i < count; i++)
            {
                var option = DifficultyProfile.All[i];
                var rect = new Rect(x + i * (optionWidth + 12f), setup.y + 146f, optionWidth, 56f);
                if (DrawOption(rect, option.Label, $"SCORE x{option.ScoreMultiplier:0.##}", option == profile))
                {
                    profile = option;
                    audio.Play(Sfx.Click);
                }
            }
            GUI.Label(new Rect(x, setup.y + 208f, inner, 20f),
                $"{profile.Blurb}  //  MAX RUN {profile.MaxRunSeconds():0}s", captionStyle);

            // 03 Country (optional) with a dropdown of matches.
            var countryHeading = TactiPulseCountries.TryFind(countryCode, out var chosen)
                ? $"03  //  COUNTRY  —  {chosen.Code}  {chosen.Name.ToUpperInvariant()}" : "03  //  COUNTRY  (OPTIONAL)";
            GUI.Label(new Rect(x, setup.y + 246f, inner, 20f), countryHeading, headingStyle);
            var searchRect = new Rect(x, setup.y + 270f, inner, 50f);
            DrawField(searchRect, welcomeFocus == 1);
            if (e.type == EventType.MouseDown && searchRect.Contains(e.mousePosition)) welcomeFocus = 1;
            // Focused with nothing typed: browse the full list from the current country.
            var browsing = welcomeFocus == 1 && string.IsNullOrWhiteSpace(countryQuery);
            if (keyDown && browsing && (e.keyCode == KeyCode.DownArrow || e.keyCode == KeyCode.UpArrow))
            {
                countryBrowseOffset += e.keyCode == KeyCode.DownArrow ? 1 : -1;
                e.Use();
            }
            var matches = browsing
                ? TactiPulseCountries.Browse(countryCode, countryBrowseOffset, CountrySuggestions)
                : welcomeFocus == 1 ? TactiPulseCountries.Search(countryQuery, CountrySuggestions) : new List<Country>();
            if (browsing) countryHighlight = 0;
            countryHighlight = Mathf.Clamp(countryHighlight, 0, Mathf.Max(0, matches.Count - 1));
            if (keyDown && welcomeFocus == 1 && matches.Count > 0)
            {
                if (!browsing && e.keyCode == KeyCode.DownArrow) { countryHighlight = (countryHighlight + 1) % matches.Count; e.Use(); }
                else if (!browsing && e.keyCode == KeyCode.UpArrow) { countryHighlight = (countryHighlight + matches.Count - 1) % matches.Count; e.Use(); }
                else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    SelectCountry(matches[countryHighlight]);
                    e.Use();
                    return;
                }
            }

            // Start button and footer (drawn before the dropdown so the dropdown sits on top).
            var ready = !string.IsNullOrWhiteSpace(nickname);
            var startRect = new Rect(x, setup.yMax - 82f, inner, 54f);
            var dropdownOpen = matches.Count > 0;
            var startClicked = DrawOption(startRect, ready ? "START RUN  //  ENTER" : "ENTER A NICKNAME TO START", "", ready, !dropdownOpen);
            GUI.Label(new Rect(cx - 560f, setup.yMax + 18f, 1120f, 20f),
                "TAB  SWITCH FIELD    UP/DOWN  DIFFICULTY OR COUNTRY    WASD  MOVE    CLICK  FIRE    Q / RMB  PARRY", captionStyle);

            GUI.SetNextControlName("Country");
            var query = GUI.TextField(searchRect, countryQuery, 24, fieldStyle);
            if (string.IsNullOrEmpty(query))
                GUI.Label(new Rect(searchRect.x + 16f, searchRect.y, inner, searchRect.height),
                    welcomeFocus == 1 ? "TYPE TO FILTER  //  UP/DOWN TO BROWSE  //  ENTER OR CLICK TO PICK" : "CLICK OR TAB TO CHOOSE A COUNTRY",
                    new GUIStyle(fieldStyle) { fontSize = 18, normal = { textColor = Mint.WithAlpha(0.35f) } });
            if (query != countryQuery) countryHighlight = 0;
            countryQuery = query;
            for (var i = 0; i < matches.Count; i++)
            {
                var row = new Rect(x, searchRect.yMax + i * 34f, inner, 34f);
                DrawRect(row, i == countryHighlight ? Lime.WithAlpha(0.3f) : new Color(0.03f, 0.07f, 0.06f, 0.98f));
                GUI.Label(new Rect(row.x + 16f, row.y, row.width - 32f, row.height),
                    $"{matches[i].Code}    {matches[i].Name.ToUpperInvariant()}", rowStyle);
                if (e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    SelectCountry(matches[i]);
                    e.Use();
                }
            }
            GUI.FocusControl(welcomeFocus == 0 ? "Nickname" : "Country");

            DrawLeaderboard(board, -1);

            var submit = startClicked || keyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            if (!submit || !ready) return;
            nickname = nickname.Trim();
            onWelcome = false;
            LoadStage(0);       // Re-time the first arena for the chosen difficulty.
            if (e.type != EventType.Used) e.Use();
        }

        private void SelectCountry(Country country)
        {
            countryCode = country.Code;
            countryQuery = "";
            countryHighlight = 0;
            countryBrowseOffset = 0;
            welcomeFocus = 0;
            PlayerPrefs.SetString(CountryKey, countryCode);
            audio.Play(Sfx.Click);
        }

        private void DrawResultsCard(float width, float height)
        {
            InitializeMenuStyles();
            DrawRect(new Rect(0f, 0f, width, height), Ink.WithAlpha(0.88f));
            var extracted = runClock.Outcome == RunOutcome.Extracted;
            var headline = runClock.Outcome switch
            {
                RunOutcome.Extracted => "RUN COMPLETE",
                RunOutcome.EnergyDepleted => "SIGNAL LOST",
                _ => "TIME EXPIRED"
            };
            var cx = width * 0.5f;
            var card = new Rect(cx - 560f, 60f, 640f, 560f);
            var board = new Rect(card.xMax + 24f, 60f, 456f, 560f);
            DrawCard(card, extracted ? Lime : Red);
            var x = card.x + 32f;
            var inner = card.width - 64f;
            var who = string.IsNullOrEmpty(countryCode) ? nickname : $"{nickname}  [{countryCode}]";

            GUI.Label(new Rect(x, card.y + 22f, inner, 20f), $"{who}  //  {profile.Label}", headingStyle);
            GUI.Label(new Rect(x, card.y + 46f, inner, 44f), headline,
                new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleLeft, normal = { textColor = extracted ? Lime : Red } });
            GUI.Label(new Rect(x, card.y + 92f, inner, 64f), $"{finalScore:N0}",
                new GUIStyle(heroStyle) { alignment = TextAnchor.MiddleLeft });
            GUI.Label(new Rect(x, card.y + 152f, inner, 18f), $"POINTS  //  SCORE x{profile.ScoreMultiplier:0.##} {profile.Label}",
                new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleLeft });

            var titleRect = new Rect(x, card.y + 184f, inner, 60f);
            DrawRect(titleRect, Lime.WithAlpha(0.14f));
            DrawRect(new Rect(titleRect.x, titleRect.y, 3f, titleRect.height), Lime);
            GUI.Label(new Rect(titleRect.x + 18f, titleRect.y + 6f, inner, 28f), finalTitle.Name,
                new GUIStyle(buttonStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 22 });
            GUI.Label(new Rect(titleRect.x + 18f, titleRect.y + 34f, inner, 18f), finalTitle.Evidence,
                new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleLeft });

            var lines = new (string label, string value, string points)[]
            {
                ("CORES SECURED", $"{stats.CoresSecured}/{TactiPulseArenaStages.All.Length}", $"+{stats.CoresSecured * TactiPulseScoreRules.CoreSecured:N0}"),
                ("TIME BANKED", $"{Mathf.FloorToInt(stats.TimeRemainingBanked)}s", $"+{Mathf.FloorToInt(stats.TimeRemainingBanked) * TactiPulseScoreRules.PerSecondRemaining:N0}"),
                ("HOSTILES / TURRETS", $"{stats.HostilesEliminated} / {stats.TurretsDisabled}",
                    $"+{stats.HostilesEliminated * TactiPulseScoreRules.HostileEliminated + stats.TurretsDisabled * TactiPulseScoreRules.TurretDisabled:N0}"),
                ("PERFECT PARRIES", $"{stats.PerfectParries}", $"+{stats.PerfectParries * TactiPulseScoreRules.PerfectParry:N0}"),
                ("NO-DAMAGE ARENAS", $"{stats.NoDamageArenas}", $"+{stats.NoDamageArenas * TactiPulseScoreRules.NoDamageArena:N0}"),
                ("BEST STREAK", $"x{stats.BestStreak}", $"+{stats.StreakBonus:N0}"),
                ("ENERGY LOST  //  HITS", $"{stats.EnergyLost:0}  //  {stats.HitsTaken}",
                    $"-{Mathf.RoundToInt(stats.EnergyLost * TactiPulseScoreRules.PenaltyPerEnergyLost):N0}")
            };
            var left = new GUIStyle(rowStyle);
            var mid = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleCenter };
            var right = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleRight };
            for (var i = 0; i < lines.Length; i++)
            {
                var row = new Rect(x, card.y + 262f + i * 30f, inner, 28f);
                if (i % 2 == 0) DrawRect(row, Mint.WithAlpha(0.05f));
                GUI.Label(new Rect(row.x + 10f, row.y, 260f, row.height), lines[i].label, left);
                GUI.Label(new Rect(row.x + 260f, row.y, 140f, row.height), lines[i].value, mid);
                GUI.Label(new Rect(row.xMax - 130f, row.y, 120f, row.height), lines[i].points, right);
            }

            var rankText = finalRank <= 1 ? "RANK #1  //  TOP OF THE BOARD"
                : $"RANK #{finalRank}  //  {pointsToNextRank:N0} PTS TO PASS #{finalRank - 1}";
            GUI.Label(new Rect(x, card.yMax - 82f, inner, 22f), rankText, headingStyle);
            GUI.Label(new Rect(x, card.yMax - 50f, inner, 22f), "R  RETRY SAME SETTINGS      ENTER  NEXT PLAYER",
                new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleLeft });

            DrawLeaderboard(board, finalRank);
        }

        private void DrawLeaderboard(Rect area, int highlightRank)
        {
            InitializeMenuStyles();
            DrawCard(area, Mint);
            var x = area.x + 24f;
            var inner = area.width - 48f;
            GUI.Label(new Rect(x, area.y + 22f, inner, 20f), "BOOTH LEADERBOARD", headingStyle);
            var header = new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleLeft };
            var columns = new[] { 0f, 44f, 86f, inner - 120f, inner - 70f };
            var y = area.y + 52f;
            GUI.Label(new Rect(x + columns[0], y, 40f, 18f), "#", header);
            GUI.Label(new Rect(x + columns[1], y, 40f, 18f), "CC", header);
            GUI.Label(new Rect(x + columns[2], y, 160f, 18f), "PLAYER", header);
            GUI.Label(new Rect(x + columns[3], y, 50f, 18f), "CORES", header);
            GUI.Label(new Rect(x + inner - 70f, y, 70f, 18f), "SCORE", new GUIStyle(header) { alignment = TextAnchor.MiddleRight });
            DrawRect(new Rect(x, y + 22f, inner, 1f), Mint.WithAlpha(0.3f));

            if (leaderboard.Count == 0)
            {
                GUI.Label(new Rect(x, y + 60f, inner, 60f), "NO RUNS YET\nBE THE FIRST ON THE BOARD", captionStyle);
                return;
            }
            var rowHeight = Mathf.Min(32f, (area.yMax - y - 40f) / TactiPulseLeaderboard.MaxEntries);
            var right = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleRight };
            for (var i = 0; i < leaderboard.Count; i++)
            {
                var entry = leaderboard[i];
                var row = new Rect(x - 8f, y + 30f + i * rowHeight, inner + 16f, rowHeight - 2f);
                if (i + 1 == highlightRank) DrawRect(row, Lime.WithAlpha(0.22f));
                else if (i % 2 == 0) DrawRect(row, Mint.WithAlpha(0.05f));
                var level = string.IsNullOrEmpty(entry.Difficulty) ? "" : $"  {entry.Difficulty.Substring(0, 1)}";
                GUI.Label(new Rect(x + columns[0], row.y, 40f, row.height), $"{i + 1:00}", rowStyle);
                GUI.Label(new Rect(x + columns[1], row.y, 40f, row.height), string.IsNullOrEmpty(entry.Country) ? "--" : entry.Country, rowStyle);
                GUI.Label(new Rect(x + columns[2], row.y, columns[3] - columns[2] - 8f, row.height), entry.Nickname + level, rowStyle);
                GUI.Label(new Rect(x + columns[3], row.y, 50f, row.height), $"{entry.Cores}/{TactiPulseArenaStages.All.Length}", rowStyle);
                GUI.Label(new Rect(x + inner - 90f, row.y, 90f, row.height), $"{entry.Score:N0}", right);
            }
        }
    }
}
