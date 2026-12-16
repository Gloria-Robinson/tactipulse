using System.Collections.Generic;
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
        internal GUIStyle Display { get; }
        internal GUIStyle Eyebrow { get; }
        internal GUIStyle Note { get; }
        internal GUIStyle MenuItem { get; }

        private static readonly Dictionary<string, Texture2D> Art = new();
        private static Texture2D fade;
        private static Texture2D glow;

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
            Display = new GUIStyle(Title) { fontSize = 46, alignment = TextAnchor.MiddleLeft, normal = { textColor = TactiPulseTheme.Bone } };
            Eyebrow = new GUIStyle(Heading) { fontSize = 14, normal = { textColor = TactiPulseTheme.Signal } };
            Note = new GUIStyle(Caption) { fontSize = 14, alignment = TextAnchor.MiddleLeft, normal = { textColor = TactiPulseTheme.Ash } };
            MenuItem = new GUIStyle(Title) { fontSize = 22, alignment = TextAnchor.MiddleLeft, normal = { textColor = TactiPulseTheme.Bone } };
        }

        // ----- Menu widgets -----

        /// <summary>Menu art from Resources/Art, loaded once and shared across scene reloads.</summary>
        internal static Texture2D Load(string path)
        {
            if (Art.TryGetValue(path, out var texture) && texture != null) return texture;
            texture = Resources.Load<Texture2D>("Art/" + path);
            Art[path] = texture;
            return texture;
        }

        internal void Image(Rect rect, string path, Color tint, ScaleMode mode = ScaleMode.ScaleAndCrop)
        {
            var texture = Load(path);
            if (texture == null) return;
            var previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, texture, mode);
            GUI.color = previous;
        }

        internal void Icon(Rect rect, string icon, Color tint) => Image(rect, "Menu/Icon_" + icon, tint, ScaleMode.ScaleToFit);

        /// <summary>Colour that is solid at the bottom of the rect and clear at the top.</summary>
        internal void FadeUp(Rect rect, Color color) => Fade(rect, color, new Rect(0f, 0f, 1f, 1f));

        /// <summary>Colour that is solid at the top of the rect and clear at the bottom.</summary>
        internal void FadeDown(Rect rect, Color color) => Fade(rect, color, new Rect(0f, 1f, 1f, -1f));

        private static void Fade(Rect rect, Color color, Rect uv)
        {
            if (fade == null) fade = BuildTexture(1, 64, (_, y) => Mathf.SmoothStep(1f, 0f, y));
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTextureWithTexCoords(rect, fade, uv);
            GUI.color = previous;
        }

        /// <summary>Soft round blob for fog, embers and light.</summary>
        internal void Glow(Rect rect, Color color)
        {
            if (glow == null)
                glow = BuildTexture(64, 64, (x, y) =>
                    Mathf.SmoothStep(1f, 0f, new Vector2(x * 2f - 1f, y * 2f - 1f).magnitude));
            Tinted(rect, glow, color);
        }

        private static void Tinted(Rect rect, Texture texture, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill);
            GUI.color = previous;
        }

        private static Texture2D BuildTexture(int width, int height, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha((x + 0.5f) / width, (y + 0.5f) / height)));
            texture.Apply();
            return texture;
        }

        internal static bool Clicked(Rect rect, bool interactive = true)
        {
            var e = Event.current;
            if (!interactive || e.type != EventType.MouseDown || e.button != 0 || !rect.Contains(e.mousePosition)) return false;
            e.Use();
            return true;
        }

        /// <summary>Primary action: clipped-corner plate with an icon and a label.</summary>
        internal bool Plate(Rect rect, string label, string icon, bool enabled = true, bool interactive = true)
        {
            var hovered = enabled && interactive && rect.Contains(Event.current.mousePosition);
            var tint = !enabled ? TactiPulseTheme.Ash.WithAlpha(0.22f) : hovered ? TactiPulseTheme.Bone : TactiPulseTheme.Signal;
            Image(rect, "Menu/Plate", tint, ScaleMode.StretchToFill);
            var ink = enabled ? TactiPulseTheme.Coal : TactiPulseTheme.Ash.WithAlpha(0.8f);
            var style = new GUIStyle(MenuItem) { fontSize = 24, normal = { textColor = ink } };
            var textWidth = style.CalcSize(new GUIContent(label)).x;
            var iconSize = string.IsNullOrEmpty(icon) ? 0f : 24f;
            var start = rect.x + (rect.width - textWidth - iconSize - (iconSize > 0f ? 16f : 0f)) * 0.5f;
            if (iconSize > 0f) Icon(new Rect(start, rect.center.y - iconSize * 0.5f, iconSize, iconSize), icon, ink);
            GUI.Label(new Rect(start + (iconSize > 0f ? iconSize + 16f : 0f), rect.y, textWidth + 8f, rect.height), label, style);
            return Clicked(rect, interactive && enabled);
        }

        /// <summary>Square outlined icon button.</summary>
        internal bool IconButton(Rect rect, string icon, bool interactive = true)
        {
            var hovered = interactive && rect.Contains(Event.current.mousePosition);
            Rect(rect, Color.black.WithAlpha(hovered ? 0.7f : 0.4f));
            Border(rect, hovered ? TactiPulseTheme.Signal : TactiPulseTheme.Bone.WithAlpha(0.35f));
            var inset = rect.width * 0.26f;
            Icon(new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f), icon, TactiPulseTheme.Bone);
            return Clicked(rect, interactive);
        }

        /// <summary>Wide map picture with its name; returns true when clicked.</summary>
        internal bool MapBanner(Rect rect, string art, string name, string mood)
        {
            var hovered = rect.Contains(Event.current.mousePosition);
            Picture(rect, art, new Rect(0.12f, 0.3f, 0.76f, 0.4f), hovered ? Color.white : new Color(0.85f, 0.85f, 0.85f, 1f));
            FadeUp(new Rect(rect.x, rect.y + rect.height * 0.3f, rect.width, rect.height * 0.7f), TactiPulseTheme.Coal.WithAlpha(0.95f));
            GUI.Label(new Rect(rect.x + 18f, rect.yMax - 62f, rect.width - 36f, 34f), name, new GUIStyle(Display) { fontSize = 26 });
            GUI.Label(new Rect(rect.x + 18f, rect.yMax - 31f, rect.width - 36f, 20f), mood, Note);
            Frame(rect, TactiPulseTheme.Signal.WithAlpha(hovered ? 0.9f : 0.35f), 1f);
            return Clicked(rect);
        }

        /// <summary>Draw part of a picture; uv is measured from the bottom left.</summary>
        internal void Picture(Rect rect, string path, Rect uv, Color tint)
        {
            var texture = Load(path);
            if (texture == null) return;
            var previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(rect, texture, uv);
            GUI.color = previous;
        }

        /// <summary>Short brackets on the four corners of a rect.</summary>
        internal void Brackets(Rect rect, Color color, float length, float thickness)
        {
            for (var i = 0; i < 4; i++)
            {
                var right = i % 2 == 1;
                var bottom = i > 1;
                var x = right ? rect.xMax : rect.x;
                var y = bottom ? rect.yMax : rect.y;
                Rect(new Rect(right ? x - length : x, bottom ? y - thickness : y, length, thickness), color);
                Rect(new Rect(right ? x - thickness : x, bottom ? y - length : y, thickness, length), color);
            }
        }

        /// <summary>Ten-step level bar; returns the clicked level (0..1) or -1.</summary>
        internal float Level(Rect rect, float value, bool interactive = true)
        {
            const int steps = 10;
            var width = (rect.width - (steps - 1) * 4f) / steps;
            for (var i = 0; i < steps; i++)
                Rect(new Rect(rect.x + i * (width + 4f), rect.y, width, rect.height),
                    i < Mathf.RoundToInt(value * steps) ? TactiPulseTheme.SignalDeep : TactiPulseTheme.Bone.WithAlpha(0.14f));
            var mouse = Event.current.mousePosition.x;
            return Clicked(rect, interactive) ? Mathf.Ceil((mouse - rect.x) / rect.width * steps) / steps : -1f;
        }

        internal void KeyCap(Rect rect, string label)
        {
            Rect(rect, Color.black.WithAlpha(0.5f));
            Frame(rect, TactiPulseTheme.Bone.WithAlpha(0.45f), 1f);
            GUI.Label(rect, label, new GUIStyle(Button) { fontSize = 16, normal = { textColor = TactiPulseTheme.Bone } });
        }

        internal void Frame(Rect rect, Color color, float thickness)
        {
            Rect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Rect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Rect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Rect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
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

        /// <summary>Menu card: dark glass, hairline frame and an accent rule on top.</summary>
        internal void Card(Rect rect, Color accent)
        {
            Rect(rect, TactiPulseTheme.Coal.WithAlpha(0.86f));
            Border(rect, TactiPulseTheme.Bone.WithAlpha(0.16f));
            Rect(new Rect(rect.x, rect.y, rect.width, 2f), accent);
        }

        internal void FieldFrame(Rect rect, bool focused)
        {
            Rect(rect, Color.black.WithAlpha(0.55f));
            Border(rect, TactiPulseTheme.Bone.WithAlpha(focused ? 0.4f : 0.18f));
            if (focused) Rect(new Rect(rect.x, rect.yMax - 3f, rect.width, 3f), TactiPulseTheme.SignalDeep);
        }

        /// <summary>Selectable option; returns true when clicked.</summary>
        internal bool Option(Rect rect, string label, string sublabel, bool selected, bool interactive = true)
        {
            var hovered = interactive && rect.Contains(Event.current.mousePosition);
            Rect(rect, selected ? TactiPulseTheme.SignalDeep.WithAlpha(0.9f) : hovered ? TactiPulseTheme.Bone.WithAlpha(0.1f) : Color.black.WithAlpha(0.45f));
            Border(rect, selected ? TactiPulseTheme.Signal : TactiPulseTheme.Bone.WithAlpha(hovered ? 0.6f : 0.22f));
            var hasSub = !string.IsNullOrEmpty(sublabel);
            GUI.Label(new Rect(rect.x, rect.y + (hasSub ? 6f : 0f), rect.width, hasSub ? 26f : rect.height), label, Button);
            if (hasSub)
                GUI.Label(new Rect(rect.x, rect.y + 31f, rect.width, 18f), sublabel,
                    new GUIStyle(Note) { alignment = TextAnchor.MiddleCenter, normal = { textColor = selected ? Color.white : TactiPulseTheme.Ash } });
            return Clicked(rect, interactive);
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
