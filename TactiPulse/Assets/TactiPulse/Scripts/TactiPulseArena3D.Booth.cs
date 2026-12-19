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
    /// Booth flow: nickname (loadout) screen, evidence-based run stats, results card,
    /// offline leaderboard and operator reset.
    /// Controls: Enter starts / next player, R retries with the same nickname,
    /// F10 returns to the home screen at any time, Shift+F12 clears the leaderboard.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const int NicknameMaxLength = 12;
        private const float RetryDelay = 0.6f;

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
        private TactiPulseOnlineBoard online;
        private string lastRunId;
        private int finalScore;
        private int finalRank;
        private int pointsToNextRank;
        private PerformanceTitle finalTitle;
        private List<LeaderboardEntry> leaderboard = new();

        private void InitializeBooth()
        {
            leaderboard = TactiPulseLeaderboard.Load();
            online = TactiPulseOnlineBoard.Shared;
            online.Refresh();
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
            playerCharacter.Flinch();
            Sparks(player.position + Vector3.up, Hex("FF7A5C"), 6);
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
                Id = System.Guid.NewGuid().ToString(),
                Nickname = nickname,
                Score = finalScore,
                Cores = stats.CoresSecured,
                Country = countryCode,
                Difficulty = profile.Label,
                Map = Map.Name,
                Timestamp = System.DateTime.UtcNow.Ticks
            };
            finalRank = TactiPulseLeaderboard.Submit(leaderboard, entry, out pointsToNextRank);
            TactiPulseLeaderboard.Save(leaderboard);
            lastRunId = entry.Id;
            online.Submit(entry);
        }

        private void UpdateBoothInput()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            if (keyboard != null && keyboard.f10Key.wasPressedThisFrame) NextPlayer();
            if (keyboard != null && keyboard.f12Key.wasPressedThisFrame && keyboard.shiftKey.isPressed)
            {
                TactiPulseLeaderboard.Clear();
                leaderboard.Clear();
            }
            if (!runRecorded) return;
            if (Celebrating)
            {
                UpdateCelebrationInput(keyboard, pad);
                return;
            }
            // R also reloads, so a press left over from the fight must not restart the run.
            if (elapsed - runEndedAt < RetryDelay) return;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame || pad != null && pad.buttonNorth.wasPressedThisFrame)
            {
                retryNickname = nickname;
                retryDifficulty = profile.Level;
                retryCountry = countryCode;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            else if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) ||
                     pad != null && pad.startButton.wasPressedThisFrame)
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
            heroStyle = new GUIStyle(hud.Hero) { normal = { textColor = TactiPulseTheme.Bone } };
            headingStyle = hud.Eyebrow;
            captionStyle = new GUIStyle(hud.Note) { alignment = TextAnchor.MiddleCenter };
            fieldStyle = hud.Field;
            buttonStyle = hud.Button;
            rowStyle = hud.Row;
        }

        private void DrawCard(Rect rect, Color accent) => hud.Card(rect, accent);

        private void DrawField(Rect rect, bool focused) => hud.FieldFrame(rect, focused);

        private bool DrawOption(Rect rect, string label, string sublabel, bool selected, bool interactive = true) =>
            hud.Option(rect, label, sublabel, selected, interactive);

        /// <summary>Last step before a run: nickname, difficulty and country, over the chosen map.</summary>
        private void DrawLoadout(float width, float height)
        {
            GUI.skin.settings.selectionColor = TactiPulseTheme.SignalDeep.WithAlpha(0.45f);
            GUI.skin.settings.cursorColor = TactiPulseTheme.Signal;
            DrawMapBackdrop(width, height, 0.62f);

            var e = Event.current;
            var keyDown = MenuKey(out var key);
            if (keyDown && key == KeyCode.Escape)
            {
                UseMenuKey();
                OpenMenu(MenuScreen.Maps);
                return;
            }
            if (keyDown && key == KeyCode.Tab)
            {
                welcomeFocus = 1 - welcomeFocus;
                UseMenuKey();
            }

            // Layout: setup card on the left, chosen map and leaderboard on the right.
            const float gap = 24f;
            var left = (width - TactiPulseUiScale.MenuLayoutWidth) * 0.5f;
            var top = Mathf.Max(28f, (height - TactiPulseUiScale.MenuLayoutHeight) * 0.5f);
            if (hud.IconButton(new Rect(left, top + 8f, 46f, 46f), "Back"))
            {
                OpenMenu(MenuScreen.Maps);
                return;
            }
            GUI.Label(new Rect(left + 66f, top - 2f, 600f, 20f), $"{Map.Name}  //  {Map.Mood}", headingStyle);
            GUI.Label(new Rect(left + 66f, top + 12f, 600f, 56f), "IDENTIFY YOURSELF", hud.Display);

            var setup = new Rect(left, top + 86f, 640f, 472f);
            var side = new Rect(setup.xMax + gap, setup.y, TactiPulseUiScale.MenuLayoutWidth - 640f - gap, setup.height);
            DrawCard(setup, TactiPulseTheme.Signal);
            var x = setup.x + 32f;
            var inner = setup.width - 64f;

            // Nickname: the one thing every visitor must fill in, so it is the largest control.
            GUI.Label(new Rect(x, setup.y + 22f, inner, 20f), "NICKNAME", headingStyle);
            GUI.Label(new Rect(x, setup.y + 22f, inner, 20f), $"{nickname.Length}/{NicknameMaxLength}",
                new GUIStyle(hud.Note) { alignment = TextAnchor.MiddleRight });
            var nickRect = new Rect(x, setup.y + 48f, inner, 64f);
            DrawField(nickRect, welcomeFocus == 0);
            if (e.type == EventType.MouseDown && nickRect.Contains(e.mousePosition)) welcomeFocus = 0;
            var nickStyle = new GUIStyle(fieldStyle) { fontSize = 34 };
            GUI.SetNextControlName("Nickname");
            nickname = GUI.TextField(nickRect, nickname, NicknameMaxLength, nickStyle).ToUpperInvariant();
            if (string.IsNullOrEmpty(nickname))
                GUI.Label(nickRect, "TYPE YOUR NAME", new GUIStyle(nickStyle) { normal = { textColor = TactiPulseTheme.Ash.WithAlpha(0.45f) } });

            // Difficulty.
            GUI.Label(new Rect(x, setup.y + 134f, inner, 20f), "DIFFICULTY", headingStyle);
            if (keyDown && welcomeFocus == 0 && (key == KeyCode.UpArrow || key == KeyCode.DownArrow))
            {
                var step = key == KeyCode.DownArrow ? 1 : -1;
                profile = DifficultyProfile.All[Mathf.Clamp((int)profile.Level + step, 0, DifficultyProfile.All.Length - 1)];
                audio.Play(Sfx.Click);
                UseMenuKey();
            }
            var count = DifficultyProfile.All.Length;
            var optionWidth = (inner - 12f * (count - 1)) / count;
            for (var i = 0; i < count; i++)
            {
                var option = DifficultyProfile.All[i];
                var rect = new Rect(x + i * (optionWidth + 12f), setup.y + 160f, optionWidth, 58f);
                if (DrawOption(rect, option.Label, $"SCORE x{option.ScoreMultiplier:0.##}", option == profile))
                {
                    profile = option;
                    audio.Play(Sfx.Click);
                }
            }
            GUI.Label(new Rect(x, setup.y + 224f, inner, 20f),
                $"{profile.Blurb}  //  MAX RUN {profile.MaxRunSeconds():0}s", hud.Note);

            // Country (optional) with a dropdown of matches.
            GUI.Label(new Rect(x, setup.y + 264f, inner, 20f), "COUNTRY", headingStyle);
            GUI.Label(new Rect(x, setup.y + 264f, inner, 20f), "OPTIONAL", new GUIStyle(hud.Note) { alignment = TextAnchor.MiddleRight });
            var searchRect = new Rect(x, setup.y + 290f, inner, 50f);
            DrawField(searchRect, welcomeFocus == 1);
            if (e.type == EventType.MouseDown && searchRect.Contains(e.mousePosition)) welcomeFocus = 1;
            // Focused with nothing typed: browse the full list from the current country.
            var browsing = welcomeFocus == 1 && string.IsNullOrWhiteSpace(countryQuery);
            if (keyDown && browsing && (key == KeyCode.DownArrow || key == KeyCode.UpArrow))
            {
                countryBrowseOffset += key == KeyCode.DownArrow ? 1 : -1;
                UseMenuKey();
            }
            var matches = browsing
                ? TactiPulseCountries.Browse(countryCode, countryBrowseOffset, CountrySuggestions)
                : welcomeFocus == 1 ? TactiPulseCountries.Search(countryQuery, CountrySuggestions) : new List<Country>();
            if (browsing) countryHighlight = 0;
            countryHighlight = Mathf.Clamp(countryHighlight, 0, Mathf.Max(0, matches.Count - 1));
            if (keyDown && welcomeFocus == 1 && matches.Count > 0)
            {
                if (!browsing && key == KeyCode.DownArrow) { countryHighlight = (countryHighlight + 1) % matches.Count; UseMenuKey(); }
                else if (!browsing && key == KeyCode.UpArrow) { countryHighlight = (countryHighlight + matches.Count - 1) % matches.Count; UseMenuKey(); }
                else if (key == KeyCode.Return || key == KeyCode.KeypadEnter)
                {
                    SelectCountry(matches[countryHighlight]);
                    UseMenuKey();
                    return;
                }
            }

            // Start button (drawn before the dropdown so the dropdown sits on top).
            var ready = !string.IsNullOrWhiteSpace(nickname);
            var dropdownOpen = matches.Count > 0;
            var startClicked = hud.Plate(new Rect(x, setup.yMax - 96f, inner, 68f),
                ready ? "START RUN" : "TYPE A NICKNAME TO START", ready ? "Play" : "", ready, !dropdownOpen);

            GUI.SetNextControlName("Country");
            var query = GUI.TextField(searchRect, countryQuery, 24, fieldStyle);
            if (string.IsNullOrEmpty(query))
            {
                var chosen = TactiPulseCountries.TryFind(countryCode, out var country);
                var hint = welcomeFocus == 1 ? "TYPE TO FILTER, OR USE UP / DOWN"
                    : chosen ? $"{country.Code}   {country.Name.ToUpperInvariant()}" : "CHOOSE A COUNTRY";
                var lit = chosen && welcomeFocus != 1;
                GUI.Label(searchRect, hint, new GUIStyle(fieldStyle)
                    { fontSize = 20, normal = { textColor = lit ? TactiPulseTheme.Bone : TactiPulseTheme.Ash.WithAlpha(0.6f) } });
            }
            if (query != countryQuery) countryHighlight = 0;
            countryQuery = query;
            for (var i = 0; i < matches.Count; i++)
            {
                var row = new Rect(x, searchRect.yMax + i * 34f, inner, 34f);
                DrawRect(row, i == countryHighlight ? TactiPulseTheme.SignalDeep : TactiPulseTheme.Coal);
                GUI.Label(new Rect(row.x + 16f, row.y, row.width - 32f, row.height),
                    $"{matches[i].Code}    {matches[i].Name.ToUpperInvariant()}", rowStyle);
                if (e.type == EventType.MouseDown && row.Contains(e.mousePosition))
                {
                    SelectCountry(matches[i]);
                    e.Use();
                }
            }
            if (matches.Count > 0)
                hud.Frame(new Rect(x, searchRect.yMax, inner, matches.Count * 34f), TactiPulseTheme.Bone.WithAlpha(0.3f), 1f);
            GUI.FocusControl(welcomeFocus == 0 ? "Nickname" : "Country");

            // Chosen map, click to change it.
            var banner = new Rect(side.x, side.y, side.width, 128f);
            if (hud.MapBanner(banner, "Arenas/" + Map.Id, Map.Name, Map.Mood))
            {
                OpenMenu(MenuScreen.Maps);
                return;
            }
            GUI.Label(new Rect(banner.x, banner.yMax - 32f, banner.width - 18f, 20f), "CHANGE MAP",
                new GUIStyle(headingStyle) { alignment = TextAnchor.MiddleRight });
            DrawLeaderboard(new Rect(side.x, banner.yMax + 16f, side.width, side.height - banner.height - 16f), -1);

            GUI.Label(new Rect(left, setup.yMax + 16f, TactiPulseUiScale.MenuLayoutWidth, 20f),
                usingPad ? "STICK  CHANGE LETTERS      Y  RANDOM NAME      LB / RB  DIFFICULTY      A  START      B  MAPS"
                    : "ENTER  START      TAB  NAME / COUNTRY      UP / DOWN  DIFFICULTY      ESC  MAPS", captionStyle);

            var submit = startClicked || keyDown && (key == KeyCode.Return || key == KeyCode.KeypadEnter);
            if (!submit || !ready || !MenuReady) return;
            nickname = nickname.Trim();
            onWelcome = false;
            GUI.FocusControl(null);
            LoadStage(0);       // Re-time the first arena for the chosen difficulty.
            StartTransition();
            if (keyDown) UseMenuKey();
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
            DrawMapBackdrop(width, height, 0.72f);
            var extracted = runClock.Outcome == RunOutcome.Extracted;
            var headline = runClock.Outcome switch
            {
                RunOutcome.Extracted => "RUN COMPLETE",
                RunOutcome.EnergyDepleted => "SIGNAL LOST",
                _ => "TIME EXPIRED"
            };
            var cx = width * 0.5f;
            var card = new Rect(cx - 560f, 56f, 640f, 608f);
            var board = new Rect(card.xMax + 24f, 56f, 456f, 608f);
            DrawCard(card, extracted ? Lime : Red);
            var x = card.x + 32f;
            var inner = card.width - 64f;
            var who = string.IsNullOrEmpty(countryCode) ? nickname : $"{nickname}  [{countryCode}]";

            GUI.Label(new Rect(x, card.y + 22f, inner, 20f), $"{who}  //  {profile.Label}  //  {Map.Name}", headingStyle);
            GUI.Label(new Rect(x, card.y + 46f, inner, 44f), headline,
                new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleLeft, normal = { textColor = extracted ? Lime : Red } });
            GUI.Label(new Rect(x, card.y + 84f, inner, 64f), $"{finalScore:N0}",
                new GUIStyle(heroStyle) { alignment = TextAnchor.MiddleLeft });
            GUI.Label(new Rect(x, card.y + 154f, inner, 18f), $"POINTS  //  SCORE x{profile.ScoreMultiplier:0.##} {profile.Label}",
                new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleLeft });

            var titleRect = new Rect(x, card.y + 184f, inner, 60f);
            DrawRect(titleRect, TactiPulseTheme.Bone.WithAlpha(0.07f));
            DrawRect(new Rect(titleRect.x, titleRect.y, 3f, titleRect.height), TactiPulseTheme.SignalDeep);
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
                ("BEST COMBO", $"x{stats.BestStreak}", $"+{stats.StreakBonus:N0}"),
                ("ROUTES FOLLOWED", "", $"+{stats.RouteBonus:N0}"),
                ("CHIPS / LASERS / DODGES", $"{stats.IntelCollected} / {stats.LasersDisabled} / {stats.CloseCalls}",
                    $"+{stats.IntelCollected * TactiPulseScoreRules.IntelChip + stats.LasersDisabled * TactiPulseScoreRules.LaserDisabled + Mathf.Min(stats.CloseCalls, TactiPulseScoreRules.CloseCallCap) * TactiPulseScoreRules.CloseCall:N0}"),
                ("ENERGY LOST  //  HITS", $"{stats.EnergyLost:0}  //  {stats.HitsTaken}",
                    $"-{Mathf.RoundToInt(stats.EnergyLost * TactiPulseScoreRules.PenaltyPerEnergyLost):N0}")
            };
            var left = new GUIStyle(rowStyle);
            var mid = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleCenter };
            var right = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleRight };
            for (var i = 0; i < lines.Length; i++)
            {
                var row = new Rect(x, card.y + 258f + i * 29f, inner, 27f);
                if (i % 2 == 0) DrawRect(row, TactiPulseTheme.Bone.WithAlpha(0.05f));
                GUI.Label(new Rect(row.x + 10f, row.y, 260f, row.height), lines[i].label, left);
                GUI.Label(new Rect(row.x + 260f, row.y, 140f, row.height), lines[i].value, mid);
                GUI.Label(new Rect(row.xMax - 130f, row.y, 120f, row.height), lines[i].points, right);
            }

            // Same list as the board beside it: online when connected, otherwise this computer's.
            var rank = finalRank;
            var toNext = pointsToNextRank;
            if (online.HasBoard) rank = TactiPulseLeaderboard.Standing(online.Entries, lastRunId, finalScore, out toNext);
            var rankText = rank <= 1 ? "RANK #1  //  TOP OF THE BOARD"
                : rank > TactiPulseLeaderboard.MaxEntries ? $"{toNext:N0} PTS TO REACH THE TOP {TactiPulseLeaderboard.MaxEntries}"
                : $"RANK #{rank}  //  {toNext:N0} PTS TO PASS #{rank - 1}";
            GUI.Label(new Rect(x, card.yMax - 82f, inner, 22f), rankText, headingStyle);
            GUI.Label(new Rect(x, card.yMax - 50f, inner, 22f), usingPad ? "Y  RETRY SAME SETTINGS      START  NEXT PLAYER"
                    : "R  RETRY SAME SETTINGS      ENTER  NEXT PLAYER",
                new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleLeft });

            DrawLeaderboard(board, finalRank);
        }

        private void DrawLeaderboard(Rect area, int highlightRank)
        {
            InitializeMenuStyles();
            DrawCard(area, TactiPulseTheme.Bone.WithAlpha(0.5f));
            var x = area.x + 24f;
            var inner = area.width - 48f;
            // The shared board shows as soon as it has loaded; offline the booth's own board is used.
            var shared = online.HasBoard;
            var entries = shared ? online.Entries : leaderboard;
            GUI.Label(new Rect(x, area.y + 22f, inner, 20f), shared ? "ONLINE LEADERBOARD" : "BOOTH LEADERBOARD", headingStyle);
            var header = new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleLeft };
            var columns = new[] { 0f, 44f, 86f, inner - 120f, inner - 70f };
            var modeX = inner - 210f;
            var y = area.y + 52f;
            GUI.Label(new Rect(x + columns[0], y, 40f, 18f), "#", header);
            GUI.Label(new Rect(x + columns[1], y, 40f, 18f), "CC", header);
            GUI.Label(new Rect(x + columns[2], y, 160f, 18f), "PLAYER", header);
            GUI.Label(new Rect(x + modeX, y, 80f, 18f), "MODE", header);
            GUI.Label(new Rect(x + columns[3], y, 50f, 18f), "CORES", header);
            GUI.Label(new Rect(x + inner - 70f, y, 70f, 18f), "SCORE", new GUIStyle(header) { alignment = TextAnchor.MiddleRight });
            DrawRect(new Rect(x, y + 22f, inner, 1f), TactiPulseTheme.Bone.WithAlpha(0.25f));

            if (entries.Count == 0)
            {
                GUI.Label(new Rect(x, y + 60f, inner, 60f), "NO RUNS YET\nBE THE FIRST ON THE BOARD", captionStyle);
                return;
            }
            var rowHeight = Mathf.Min(32f, (area.yMax - y - 40f) / TactiPulseLeaderboard.MaxEntries);
            var right = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleRight };
            for (var i = 0; i < entries.Count && i < TactiPulseLeaderboard.MaxEntries; i++)
            {
                var entry = entries[i];
                var row = new Rect(x - 8f, y + 30f + i * rowHeight, inner + 16f, rowHeight - 2f);
                var mine = shared ? highlightRank > 0 && entry.Id == lastRunId : i + 1 == highlightRank;
                if (mine) DrawRect(row, TactiPulseTheme.SignalDeep.WithAlpha(0.75f));
                else if (i % 2 == 0) DrawRect(row, TactiPulseTheme.Bone.WithAlpha(0.05f));
                GUI.Label(new Rect(x + columns[0], row.y, 40f, row.height), $"{i + 1:00}", rowStyle);
                GUI.Label(new Rect(x + columns[1], row.y, 40f, row.height), string.IsNullOrEmpty(entry.Country) ? "--" : entry.Country, rowStyle);
                GUI.Label(new Rect(x + columns[2], row.y, modeX - columns[2] - 8f, row.height), entry.Nickname, rowStyle);
                GUI.Label(new Rect(x + modeX, row.y, 84f, row.height), entry.Difficulty ?? "", header);
                GUI.Label(new Rect(x + columns[3], row.y, 50f, row.height), $"{entry.Cores}/{TactiPulseArenaStages.All.Length}", rowStyle);
                GUI.Label(new Rect(x + inner - 90f, row.y, 90f, row.height), $"{entry.Score:N0}", right);
            }
        }
    }
}
