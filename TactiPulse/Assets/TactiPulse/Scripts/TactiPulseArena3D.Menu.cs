using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;

namespace TactiPulse
{
    /// <summary>
    /// Front end: Home -> Choose a map -> Loadout (nickname, difficulty, country) -> run.
    /// Every screen works with the mouse, or with arrows, Enter and Esc.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private enum MenuScreen { Home, Maps, Loadout }

        private enum MenuPanel { None, HowToPlay, Settings }

        private const float MenuInputDelay = 0.2f;
        private const float HomeArenaSeconds = 7f;

        private static readonly (string Label, string Icon)[] HomeItems =
        {
            ("ENTER ARENA", "Play"), ("HOW TO PLAY", "Keys"), ("SETTINGS", "Gear")
        };

        private static readonly (string Key, string Action)[] Controls =
        {
            ("WASD", "MOVE"), ("SHIFT", "DASH THROUGH SHOTS, LASERS AND MINES"), ("MOUSE", "AIM"), ("HOLD E", "TURN A LASER OFF AT ITS SWITCH"),
            ("CLICK", "FIRE  (SPACE OR F)"), ("Q", "PARRY CYAN SHOTS  (RIGHT CLICK)"), ("R", "RELOAD"), ("DRAG", "DRAW YOUR ROUTE IN PREVIEW")
        };

        private static readonly (string Key, string Action)[] SteerControls =
        {
            ("R CLICK", "RUN TO THE POINTER  (W)"), ("SHIFT", "DASH THROUGH SHOTS, LASERS AND MINES"), ("MOUSE", "STEER AND AIM"), ("HOLD E", "TURN A LASER OFF AT ITS SWITCH"),
            ("CLICK", "FIRE  (SPACE OR F)"), ("Q", "PARRY CYAN SHOTS"), ("R", "RELOAD"), ("DRAG", "DRAW YOUR ROUTE IN PREVIEW")
        };

        private static readonly (string Key, string Action)[] PadControls =
        {
            ("L STICK", "MOVE"), ("A", "DASH THROUGH SHOTS, LASERS AND MINES"), ("R STICK", "AIM"), ("HOLD Y", "TURN A LASER OFF AT ITS SWITCH"),
            ("RT", "FIRE"), ("B", "PARRY CYAN SHOTS"), ("X", "RELOAD"), ("L STICK", "DRAW YOUR ROUTE IN PREVIEW")
        };

        private MenuScreen menuScreen = MenuScreen.Home;
        private MenuPanel menuPanel = MenuPanel.None;
        private int homeFocus;
        private int settingsFocus;
        private int mapFocus = -1;
        private float menuOpenedAt;
        private Vector2 lastMenuMouse;

        private bool TypingNickname => onWelcome && menuScreen == MenuScreen.Loadout;

        /// <summary>Blocks a held Enter from skipping straight through several screens.</summary>
        private bool MenuReady => elapsed - menuOpenedAt >= MenuInputDelay;

        private void OpenMenu(MenuScreen screen)
        {
            menuScreen = screen;
            menuPanel = MenuPanel.None;
            menuOpenedAt = elapsed;
            mapFocus = selectedMap;
            welcomeFocus = 0;
            GUI.FocusControl(null);
            audio.Play(Sfx.Click);
            StartTransition();
        }

        private void DrawMenu(float width, float height)
        {
            InitializeMenuStyles();
            switch (menuScreen)
            {
                case MenuScreen.Home: DrawHome(width, height); break;
                case MenuScreen.Maps: DrawMapSelect(width, height); break;
                default: DrawLoadout(width, height); break;
            }
        }

        private void DrawMapBackdrop(float width, float height, float darkness)
        {
            var screen = new Rect(0f, 0f, width, height);
            DrawRect(screen, TactiPulseTheme.Coal);
            hud.Image(screen, "Arenas/" + Map.Id, Color.white.WithAlpha(1f - darkness));
            DrawWeather(width, height, 0.6f);
        }

        // ----- Home: a live arena under a tactical scan -----

        private void DrawHome(float width, float height)
        {
            var open = menuPanel == MenuPanel.None;
            DrawScannedArena(width, height);
            if (open) HandleHomeKeys();

            if (hud.IconButton(new Rect(28f, 26f, 42f, 42f), audio.Muted ? "SoundOff" : "SoundOn", open)) ToggleMute();
            if (hud.IconButton(new Rect(width - 70f, 26f, 42f, 42f), "Fullscreen", open)) Screen.fullScreen = !Screen.fullScreen;

            // Title across the top centre.
            var cx = width * 0.5f;
            hud.Image(new Rect(cx - 260f, 40f, 520f, 96f), "Menu/Title", Color.white, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(cx - 350f, 138f, 700f, 22f), "SEE THE DANGER   /   CHOOSE A ROUTE   /   SURVIVE THE EXECUTION",
                new GUIStyle(captionStyle) { fontSize = 15 });

            // Command bar along the bottom.
            var bar = new Rect(0f, height - 118f, width, 118f);
            DrawRect(bar, TactiPulseTheme.Coal.WithAlpha(0.9f));
            DrawRect(new Rect(0f, bar.y, width, 1f), TactiPulseTheme.Signal.WithAlpha(0.5f));
            var mouseMoved = Event.current.type == EventType.Repaint && Event.current.mousePosition != lastMenuMouse;
            if (mouseMoved) lastMenuMouse = Event.current.mousePosition;
            const float itemWidth = 236f;
            var start = cx - (HomeItems.Length * itemWidth + (HomeItems.Length - 1) * 16f) * 0.5f;
            for (var i = 0; i < HomeItems.Length; i++)
            {
                var rect = new Rect(start + i * (itemWidth + 16f), bar.y + 26f, itemWidth, 62f);
                // Hover moves the highlight only when the mouse really moved, so it never fights the arrow keys.
                if (open && mouseMoved && rect.Contains(Event.current.mousePosition)) homeFocus = i;
                if (DrawHomeItem(rect, HomeItems[i].Label, HomeItems[i].Icon, homeFocus == i, open)) ActivateHomeItem(i);
            }
            if (menuPanel == MenuPanel.HowToPlay) DrawHowToPlay(width, height);
            else if (menuPanel == MenuPanel.Settings) DrawSettings(width, height);
        }

        /// <summary>Arenas cycle behind the title: hologram ahead of the scan line, real arena behind it.</summary>
        private void DrawScannedArena(float width, float height)
        {
            DrawRect(new Rect(0f, 0f, width, height), TactiPulseTheme.Coal);
            var maps = TactiPulseMaps.All;
            var step = elapsed / HomeArenaSeconds;
            var index = Mathf.FloorToInt(step) % maps.Length;
            var sweep = reducedEffects ? 1f : Mathf.Clamp01(Mathf.Repeat(step, 1f) * 2.2f);
            var map = maps[index];

            // Fill the screen with the picture, keeping its proportions.
            const float artAspect = TactiPulseArenaConfig.ArtWidth / TactiPulseArenaConfig.ArtHeight;
            var uv = width / height > artAspect
                ? new Rect(0f, (1f - artAspect * height / width) * 0.5f, 1f, artAspect * height / width)
                : new Rect((1f - width / height / artAspect) * 0.5f, 0f, width / height / artAspect, 1f);
            var line = width * sweep;
            var art = "Arenas/" + map.Id;
            hud.Picture(new Rect(0f, 0f, line, height), art, new Rect(uv.x, uv.y, uv.width * sweep, uv.height), new Color(0.82f, 0.82f, 0.82f, 1f));
            if (sweep < 1f)
            {
                var holo = new Rect(line, 0f, width - line, height);
                hud.Picture(holo, art, new Rect(uv.x + uv.width * sweep, uv.y, uv.width * (1f - sweep), uv.height), new Color(0.12f, 0.62f, 0.5f, 1f));
                for (var x = Mathf.Ceil(line / 48f) * 48f; x < width; x += 48f) DrawRect(new Rect(x, 0f, 1f, height), TactiPulseTheme.Signal.WithAlpha(0.1f));
                for (var y = 24f; y < height; y += 48f) DrawRect(new Rect(line, y, width - line, 1f), TactiPulseTheme.Signal.WithAlpha(0.1f));
                DrawRect(new Rect(line - 26f, 0f, 26f, height), TactiPulseTheme.Signal.WithAlpha(0.08f));
                DrawRect(new Rect(line - 1f, 0f, 2f, height), TactiPulseTheme.Signal);
            }

            // Dark bands keep the title and captions readable over any arena.
            DrawRect(new Rect(0f, 0f, width, 60f), TactiPulseTheme.Coal.WithAlpha(0.92f));
            hud.FadeDown(new Rect(0f, 60f, width, 190f), TactiPulseTheme.Coal.WithAlpha(0.92f));
            hud.FadeUp(new Rect(0f, height - 258f, width, 140f), TactiPulseTheme.Coal.WithAlpha(0.85f));

            GUI.Label(new Rect(28f, height - 172f, 400f, 20f), $"NOW SCANNING  {index + 1:00} / {maps.Length:00}", headingStyle);
            GUI.Label(new Rect(28f, height - 154f, 500f, 32f), map.Name, new GUIStyle(hud.MenuItem) { fontSize = 24 });
            var best = online.HasBoard && online.Entries.Count > 0 ? online.Entries[0] : leaderboard.Count > 0 ? leaderboard[0] : null;
            var right = new GUIStyle(hud.MenuItem) { fontSize = 24, alignment = TextAnchor.MiddleRight };
            GUI.Label(new Rect(width - 428f, height - 172f, 400f, 20f), "SCORE TO BEAT",
                new GUIStyle(headingStyle) { alignment = TextAnchor.MiddleRight, normal = { textColor = TactiPulseTheme.Gold } });
            GUI.Label(new Rect(width - 528f, height - 154f, 500f, 32f), best == null ? "BE THE FIRST" : $"{best.Nickname}   {best.Score:N0}", right);
        }

        private bool DrawHomeItem(Rect rect, string label, string icon, bool focused, bool interactive)
        {
            if (focused) hud.Image(rect, "Menu/Plate", TactiPulseTheme.Signal, ScaleMode.StretchToFill);
            else hud.Brackets(rect, TactiPulseTheme.Signal.WithAlpha(0.45f), 12f, 1f);
            var ink = focused ? TactiPulseTheme.Coal : TactiPulseTheme.Bone;
            var style = new GUIStyle(hud.MenuItem) { fontSize = 22, normal = { textColor = ink } };
            var textWidth = style.CalcSize(new GUIContent(label)).x;
            var x = rect.center.x - (textWidth + 36f) * 0.5f;
            hud.Icon(new Rect(x, rect.center.y - 12f, 24f, 24f), icon, ink);
            GUI.Label(new Rect(x + 36f, rect.y, textWidth + 8f, rect.height), label, style);
            return TactiPulseHud.Clicked(rect, interactive);
        }

        private void HandleHomeKeys()
        {
            if (!MenuKey(out var key)) return;
            switch (key)
            {
                case KeyCode.LeftArrow: homeFocus = (homeFocus + HomeItems.Length - 1) % HomeItems.Length; break;
                case KeyCode.RightArrow: homeFocus = (homeFocus + 1) % HomeItems.Length; break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    if (MenuReady) ActivateHomeItem(homeFocus);
                    UseMenuKey();
                    return;
                default: return;
            }
            audio.Play(Sfx.Click);
            UseMenuKey();
        }

        private void ActivateHomeItem(int index)
        {
            homeFocus = index;
            if (index == 0)
            {
                OpenMenu(MenuScreen.Maps);
                return;
            }
            menuPanel = index == 1 ? MenuPanel.HowToPlay : MenuPanel.Settings;
            menuOpenedAt = elapsed;
            audio.Play(Sfx.Click);
        }

        // ----- Panels over Home -----

        private Rect BeginPanel(float width, float height, Vector2 size, string title)
        {
            DrawRect(new Rect(0f, 0f, width, height), Color.black.WithAlpha(0.72f));
            var card = new Rect((width - size.x) * 0.5f, (height - size.y) * 0.5f, size.x, size.y);
            DrawRect(card, TactiPulseTheme.Coal);
            DrawCard(card, TactiPulseTheme.Signal);
            GUI.Label(new Rect(card.x + 36f, card.y + 26f, size.x - 120f, 46f), title, new GUIStyle(hud.Display) { fontSize = 34 });
            var dismissed = MenuKey(out var key) && key == KeyCode.Escape;
            if (dismissed) UseMenuKey();
            if (hud.IconButton(new Rect(card.xMax - 70f, card.y + 26f, 42f, 42f), "Close") || dismissed)
            {
                menuPanel = MenuPanel.None;
                audio.Play(Sfx.Click);
            }
            return card;
        }

        private void DrawHowToPlay(float width, float height)
        {
            var card = BeginPanel(width, height, new Vector2(920f, 596f), "HOW TO PLAY");
            var x = card.x + 36f;
            var steps = new[]
            {
                ("PREVIEW", "You get about five seconds. Remember the threats and draw a path to the exit."),
                ("EXECUTE", "Most of that disappears. Use cover, shoot barrels and take out every hostile."),
                ("EXTRACT", "Reach the green core before the timer or your energy runs out.")
            };
            for (var i = 0; i < steps.Length; i++)
            {
                var y = card.y + 98f + i * 56f;
                GUI.Label(new Rect(x, y, 130f, 40f), steps[i].Item1, new GUIStyle(hud.MenuItem) { normal = { textColor = TactiPulseTheme.Signal } });
                GUI.Label(new Rect(x + 140f, y, card.width - 210f, 40f), steps[i].Item2,
                    new GUIStyle(hud.Note) { fontSize = 18, normal = { textColor = TactiPulseTheme.Bone } });
            }
            DrawRect(new Rect(x, card.y + 276f, card.width - 72f, 1f), TactiPulseTheme.Bone.WithAlpha(0.18f));
            var controls = usingPad ? PadControls : mouseSteering ? SteerControls : Controls;
            for (var i = 0; i < controls.Length; i++)
            {
                var cell = new Rect(x + i % 2 * 330f, card.y + 296f + i / 2 * 52f, 300f, 40f);
                hud.KeyCap(new Rect(cell.x, cell.y, 84f, 40f), controls[i].Key);
                GUI.Label(new Rect(cell.x + 102f, cell.y, 416f, 40f), controls[i].Action, new GUIStyle(hud.Note) { fontSize = 17 });
            }
            var tips = new (string Art, string Text)[]
                { ("AmmoCrate", "AMMO  +18"), ("Medkit", "ENERGY  +35"), ("Intel", "BONUS  +250"), ("Barrel", "SHOOT IT") };
            for (var i = 0; i < tips.Length; i++)
            {
                var at = new Vector2(x + i * 212f, card.y + 508f);
                hud.Picture(new Rect(at.x, at.y, 64f, 64f), "Items/" + tips[i].Art, new Rect(0.2f, 0.1f, 0.6f, 0.66f), Color.white);
                GUI.Label(new Rect(at.x + 72f, at.y + 12f, 140f, 40f), tips[i].Text, new GUIStyle(hud.MenuItem) { fontSize = 17 });
            }
        }

        private void DrawSettings(float width, float height)
        {
            var toggleOrStep = 0;
            if (MenuKey(out var key))
            {
                if (key == KeyCode.UpArrow || key == KeyCode.DownArrow)
                {
                    settingsFocus = Mathf.Clamp(settingsFocus + (key == KeyCode.DownArrow ? 1 : -1), 0, 4);
                    UseMenuKey();
                }
                else if (key == KeyCode.LeftArrow) { toggleOrStep = -1; UseMenuKey(); }
                else if (key == KeyCode.RightArrow || (key == KeyCode.Return && MenuReady)) { toggleOrStep = 1; UseMenuKey(); }
            }

            var card = BeginPanel(width, height, new Vector2(680f, 476f), "SETTINGS");
            var labels = new[] { "MUSIC", "SOUND EFFECTS", "ALL SOUND", "REDUCED EFFECTS", "MOUSE STEERING" };
            for (var i = 0; i < labels.Length; i++)
            {
                var row = new Rect(card.x + 24f, card.y + 100f + i * 66f, card.width - 48f, 56f);
                if (settingsFocus == i) DrawRect(row, TactiPulseTheme.Bone.WithAlpha(0.06f));
                GUI.Label(new Rect(row.x + 14f, row.y, 240f, row.height), labels[i], hud.MenuItem);
                var control = new Rect(row.xMax - 334f, row.y + 12f, 320f, 32f);
                var step = settingsFocus == i ? toggleOrStep : 0;
                if (i < 2)
                {
                    var value = i == 0 ? music.Volume : audio.Volume;
                    var clicked = hud.Level(control, value);
                    if (clicked < 0f && step == 0) continue;
                    var next = clicked >= 0f ? clicked : value + step * 0.1f;
                    if (i == 0) SetMusicVolume(next);
                    else SetSoundVolume(next);
                    settingsFocus = i;
                    continue;
                }
                var on = i == 2 ? !audio.Muted : i == 3 ? reducedEffects : mouseSteering;
                var pick = -1;
                if (DrawOption(new Rect(control.x, control.y - 4f, 156f, 40f), "ON", "", on)) pick = 1;
                if (DrawOption(new Rect(control.x + 164f, control.y - 4f, 156f, 40f), "OFF", "", !on)) pick = 0;
                if (pick >= 0) settingsFocus = i;
                if (step == 0 && (pick < 0 || pick == 1 == on)) continue;
                if (i == 2) ToggleMute();
                else if (i == 3) ToggleReducedEffects();
                else ToggleMouseSteering();
            }
            GUI.Label(new Rect(card.x + 38f, card.yMax - 38f, card.width - 76f, 20f),
                settingsFocus == 4 ? "ON: WASD FOLLOWS THE POINTER    OFF: WASD FOLLOWS THE SCREEN"
                    : "REDUCED EFFECTS TURNS OFF SCREEN SHAKE, WEATHER AND BRIGHT FLASHES", hud.Note);
        }

        // ----- Map select: one arena at a time, with its threats plotted on it -----

        private void DrawMapSelect(float width, float height)
        {
            if (mapFocus < 0) mapFocus = selectedMap;
            DrawRect(new Rect(0f, 0f, width, height), TactiPulseTheme.Coal);
            HandleMapKeys(out var confirm, out var back);

            // The arena fills the space between the header and the strip.
            const float stripHeight = 132f;
            var view = new Rect(0f, 0f, width, height - stripHeight);
            var artHeight = Mathf.Min(view.height + 60f, (width - 80f) * TactiPulseArenaConfig.ArtHeight / TactiPulseArenaConfig.ArtWidth);
            var artWidth = artHeight * TactiPulseArenaConfig.ArtWidth / TactiPulseArenaConfig.ArtHeight;
            var art = new Rect((width - artWidth) * 0.5f + 60f, view.center.y - artHeight * 0.5f + 6f, artWidth, artHeight);
            DrawRect(view, Hex(Map.Backdrop));
            hud.Picture(art, "Arenas/" + Map.Id, new Rect(0f, 0f, 1f, 1f), Color.white);
            DrawWeather(width, view.height, 0.7f);
            DrawThreatMarkers(art);

            GUI.Label(new Rect(96f, 24f, 500f, 20f), $"ARENA {mapFocus + 1:00} / {TactiPulseMaps.All.Length:00}", headingStyle);
            GUI.Label(new Rect(96f, 40f, 800f, 56f), Map.Name, hud.Display);
            GUI.Label(new Rect(96f, 92f, 500f, 22f), Map.Mood, new GUIStyle(hud.Note) { fontSize = 16 });
            back |= hud.IconButton(new Rect(32f, 34f, 46f, 46f), "Back");

            // Legend.
            var legend = new (Color Colour, string Text)[]
            {
                (TactiPulseTheme.Signal, "YOU START HERE"), (TactiPulseTheme.Gold, "EXIT CORE"), (TactiPulseTheme.Red, "HAZARD, LASER OR TURRET")
            };
            for (var i = 0; i < legend.Length; i++)
            {
                DrawRect(new Rect(34f, view.yMax - 92f + i * 26f, 12f, 12f), legend[i].Colour);
                GUI.Label(new Rect(56f, view.yMax - 97f + i * 26f, 300f, 22f), legend[i].Text, hud.Note);
            }

            if (hud.IconButton(new Rect(28f, view.center.y - 28f, 56f, 56f), "Previous")) FocusMap(Wrap(mapFocus - 1));
            if (hud.IconButton(new Rect(width - 84f, view.center.y - 28f, 56f, 56f), "Next")) FocusMap(Wrap(mapFocus + 1));
            confirm |= hud.Plate(new Rect(width - 292f, view.yMax - 84f, 260f, 60f), "DEPLOY HERE", "Play");

            DrawMapStrip(new Rect(0f, view.yMax, width, stripHeight));
            if (confirm) OpenMenu(MenuScreen.Loadout);
            else if (back) OpenMenu(MenuScreen.Home);
        }

        private static int Wrap(int index) => (index + TactiPulseMaps.All.Length) % TactiPulseMaps.All.Length;

        private void DrawMapStrip(Rect strip)
        {
            DrawRect(strip, TactiPulseTheme.Coal);
            DrawRect(new Rect(strip.x, strip.y, strip.width, 1f), TactiPulseTheme.Signal.WithAlpha(0.5f));
            var maps = TactiPulseMaps.All;
            const float gap = 8f;
            var itemWidth = Mathf.Min(150f, (strip.width - 48f - gap * (maps.Length - 1)) / maps.Length);
            var x = strip.center.x - (itemWidth * maps.Length + gap * (maps.Length - 1)) * 0.5f;
            for (var i = 0; i < maps.Length; i++)
            {
                var rect = new Rect(x + i * (itemWidth + gap), strip.y + 16f, itemWidth, 72f);
                var chosen = i == mapFocus;
                var hovered = rect.Contains(Event.current.mousePosition);
                hud.Picture(rect, "Arenas/" + maps[i].Id, new Rect(0.1f, 0.12f, 0.8f, 0.8f), chosen || hovered ? Color.white : new Color(0.5f, 0.5f, 0.5f, 1f));
                if (chosen) hud.Frame(rect, TactiPulseTheme.Signal, 2f);
                GUI.Label(new Rect(rect.x - 4f, rect.yMax + 6f, rect.width + 8f, 20f), maps[i].Name, new GUIStyle(captionStyle)
                    { fontSize = 13, normal = { textColor = chosen ? TactiPulseTheme.Signal : TactiPulseTheme.Ash } });
                if (TactiPulseHud.Clicked(rect)) FocusMap(i);
            }
        }

        /// <summary>Plot the first arena's start, exit and threats on the picture, using the real positions.</summary>
        private void DrawThreatMarkers(Rect art)
        {
            if (Event.current.type != EventType.Repaint) return;
            var pulse = reducedEffects ? 1f : 0.75f + 0.25f * Mathf.Sin(elapsed * 4f);
            var final = TactiPulseArenaStages.All[TactiPulseArenaStages.All.Length - 1];
            var red = TactiPulseTheme.Red.WithAlpha(0.85f * pulse);
            foreach (var spec in final.Hazards) Marker(OnPicture(art, Map.Hazards[spec.Slot]), 34f, red, "!");
            foreach (var spec in final.Turrets) Marker(OnPicture(art, Map.Turrets[spec.Slot].Position), 26f, red, "T");
            foreach (var spec in final.Gates)
            {
                var from = OnPicture(art, Map.Gates[spec.Slot].From);
                var to = OnPicture(art, Map.Gates[spec.Slot].To);
                const int dashes = 12;
                for (var i = 0; i <= dashes; i++)
                {
                    var t = i / (float)dashes;
                    DrawRect(new Rect(from.x + (to.x - from.x) * t - 2f, from.y + (to.y - from.y) * t - 2.5f, 5f, 5f), red);
                }
            }
            Marker(OnPicture(art, Map.Spawn), 36f, TactiPulseTheme.Signal, "");
            Marker(OnPicture(art, Map.Extraction), 40f, TactiPulseTheme.Gold, "");
        }

        private void Marker(Vector2 at, float size, Color color, string letter)
        {
            var rect = new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size);
            DrawRect(rect, color.WithAlpha(color.a * 0.5f));
            hud.Brackets(rect, color, size * 0.32f, 2f);
            if (letter.Length > 0) GUI.Label(rect, letter, new GUIStyle(captionStyle) { fontSize = 14, normal = { textColor = Color.white } });
        }

        /// <summary>Arena position -> place on its picture, which is drawn from the game camera's angle.</summary>
        private static Vector2 OnPicture(Rect art, Vector3 point) => new(
            art.center.x + Vector3.Dot(point, ViewRight) / TactiPulseArenaConfig.ArtWidth * art.width,
            art.center.y - (Vector3.Dot(point, ViewUp) - TactiPulseArenaConfig.ArtRaise) / TactiPulseArenaConfig.ArtHeight * art.height);

        private void FocusMap(int index)
        {
            if (index == mapFocus) return;
            mapFocus = index;
            ChooseMap(index);
            audio.Play(Sfx.Click);
        }

        private void HandleMapKeys(out bool confirm, out bool back)
        {
            confirm = back = false;
            if (!MenuKey(out var key)) return;
            switch (key)
            {
                case KeyCode.LeftArrow: FocusMap(Wrap(mapFocus - 1)); break;
                case KeyCode.RightArrow: FocusMap(Wrap(mapFocus + 1)); break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter: confirm = MenuReady; break;
                case KeyCode.Escape: back = true; break;
                default: return;
            }
            UseMenuKey();
        }
    }
}
