using UnityEngine;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// Reusable immediate-mode HUD widget kit built only from <see cref="TactiPulseTheme"/> tokens.
    /// Every screen (HUD, welcome, results, leaderboard) composes these widgets so the
    /// visual language stays consistent and is restyled in one place.
    /// </summary>
    internal sealed class TactiPulseHud
    {
        private readonly Texture2D pixel = Texture2D.whiteTexture;

        internal GUIStyle Hero { get; }
        internal GUIStyle Title { get; }
        internal GUIStyle Micro { get; }
        internal GUIStyle Number { get; }
        internal GUIStyle Heading { get; }
        internal GUIStyle Caption { get; }
        internal GUIStyle Field { get; }
        internal GUIStyle Button { get; }
        internal GUIStyle Row { get; }

        /// <summary>Must be constructed inside OnGUI (GUI.skin is only valid there).</summary>
        internal TactiPulseHud(Font font)
        {
            Title = new GUIStyle(GUI.skin.label)
            {
                font = font, fontSize = TactiPulseTheme.Type.Title, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter, normal = { textColor = TactiPulseTheme.White }
            };
            Hero = new GUIStyle(Title) { fontSize = TactiPulseTheme.Type.Hero };
            Micro = new GUIStyle(Title) { fontSize = TactiPulseTheme.Type.Micro, normal = { textColor = TactiPulseTheme.Mint } };
            Number = new GUIStyle(Title) { fontSize = TactiPulseTheme.Type.Number, alignment = TextAnchor.MiddleLeft };
            Heading = new GUIStyle(Title)
            {
                fontSize = TactiPulseTheme.Type.Heading, alignment = TextAnchor.MiddleLeft,
                normal = { textColor = TactiPulseTheme.Mint }
            };
            Caption = new GUIStyle(Title)
            {
                fontSize = TactiPulseTheme.Type.Caption, fontStyle = FontStyle.Normal,
                normal = { textColor = TactiPulseTheme.Mint.WithAlpha(0.8f) }
            };
            Field = new GUIStyle(Title)
            {
                fontSize = TactiPulseTheme.Type.Field, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(16, 16, 0, 0),
                normal = { textColor = TactiPulseTheme.White, background = null },
                focused = { textColor = TactiPulseTheme.White, background = null },
                hover = { textColor = TactiPulseTheme.White, background = null }
            };
            Button = new GUIStyle(Title) { fontSize = TactiPulseTheme.Type.Button };
            Row = new GUIStyle(Title)
            {
                fontSize = TactiPulseTheme.Type.Row, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft
            };
        }

        internal void Rect(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, pixel);
            GUI.color = previous;
        }

        private void Border(Rect rect, Color color, float bottom = TactiPulseTheme.Space.Keyline)
        {
            var k = TactiPulseTheme.Space.Keyline;
            Rect(new Rect(rect.x, rect.y, rect.width, k), color);
            Rect(new Rect(rect.x, rect.yMax - bottom, rect.width, bottom), color);
            Rect(new Rect(rect.x, rect.y, k, rect.height), color);
            Rect(new Rect(rect.xMax - k, rect.y, k, rect.height), color);
        }

        /// <summary>In-game HUD panel: accent bar plus a single value line.</summary>
        internal void Panel(Rect rect, Color accent, string label)
        {
            Rect(rect, TactiPulseTheme.Ink.WithAlpha(0.84f));
            Rect(new Rect(rect.x, rect.y, rect.width, 2f), accent.WithAlpha(0.9f));
            Rect(new Rect(rect.x, rect.y, 2f, rect.height), accent.WithAlpha(0.55f));
            Rect(new Rect(rect.x + 12f, rect.y + 14f, 64f, 8f), accent);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 31f, rect.width - 24f, 28f), label, Number);
        }

        /// <summary>Menu card with keylines and clipped-corner accents.</summary>
        internal void Card(Rect rect, Color accent)
        {
            var c = TactiPulseTheme.Space.CornerAccent;
            Rect(rect, TactiPulseTheme.Ink.WithAlpha(0.9f));
            Border(rect, accent.WithAlpha(0.35f));
            Rect(new Rect(rect.x, rect.y, c, 3f), accent);
            Rect(new Rect(rect.x, rect.y, 3f, c), accent);
            Rect(new Rect(rect.xMax - c, rect.yMax - 3f, c, 3f), accent);
            Rect(new Rect(rect.xMax - 3f, rect.yMax - c, 3f, c), accent);
        }

        internal void FieldFrame(Rect rect, bool focused)
        {
            Rect(rect, Color.black.WithAlpha(0.45f));
            Rect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f),
                focused ? TactiPulseTheme.Lime : TactiPulseTheme.Mint.WithAlpha(0.45f));
        }

        /// <summary>Selectable option/button; returns true when clicked.</summary>
        internal bool Option(Rect rect, string label, string sublabel, bool selected, bool interactive = true)
        {
            var e = Event.current;
            var hovered = rect.Contains(e.mousePosition);
            Rect(rect, selected ? TactiPulseTheme.Lime.WithAlpha(0.22f)
                : hovered ? TactiPulseTheme.Mint.WithAlpha(0.12f) : Color.black.WithAlpha(0.4f));
            Border(rect, selected ? TactiPulseTheme.Lime : TactiPulseTheme.Mint.WithAlpha(0.35f), selected ? 3f : 1f);
            var hasSub = !string.IsNullOrEmpty(sublabel);
            GUI.Label(new Rect(rect.x, rect.y + (hasSub ? 6f : 0f), rect.width, hasSub ? 26f : rect.height), label, Button);
            if (hasSub) GUI.Label(new Rect(rect.x, rect.y + 30f, rect.width, 18f), sublabel, Caption);
            if (!interactive || e.type != EventType.MouseDown || !hovered) return false;
            e.Use();
            return true;
        }

        /// <summary>
        /// Screen transition: ink fades out from full with a mint scan line sweeping down.
        /// <paramref name="remaining"/> counts down from TransitionSeconds to 0.
        /// </summary>
        internal void Transition(float width, float height, float remaining, bool reduced)
        {
            if (remaining <= 0f) return;
            var t = Mathf.Clamp01(remaining / TactiPulseTheme.TransitionSeconds);
            Rect(new Rect(0f, 0f, width, height), TactiPulseTheme.Ink.WithAlpha(t * t));
            if (reduced) return;
            var y = height * (1f - t);
            Rect(new Rect(0f, y - 2f, width, 4f), TactiPulseTheme.Mint.WithAlpha(0.85f * t));
            Rect(new Rect(0f, y - 30f, width, 28f), TactiPulseTheme.Mint.WithAlpha(0.08f * t));
        }
    }
}
