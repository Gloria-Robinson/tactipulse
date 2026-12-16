using UnityEngine;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// Visual language shared by the arena, HUD, targeting, and combat effects.
    /// Presentation changes stay out of combat rules and arena tuning.
    /// </summary>
    internal static class TactiPulseTheme
    {
        internal static readonly Color Ink = Hex("030A08");
        internal static readonly Color Mint = Hex("4AC792");
        internal static readonly Color Cyan = Hex("8DE6CB");
        internal static readonly Color Red = Hex("C92022");
        internal static readonly Color Lime = Hex("80BA01");
        internal static readonly Color White = Hex("EEF2EF");
        internal static readonly Color Metal = Hex("14211E");

        // Menu palette from docs/ART_DIRECTION.md: deep ink, analysis mint, objective gold.
        internal static readonly Color Signal = Hex("64E8BE");
        internal static readonly Color SignalDeep = Hex("17664F");
        internal static readonly Color Gold = Hex("F6C85F");
        internal static readonly Color Bone = Hex("E9F3F1");
        internal static readonly Color Ash = Hex("8CA39D");
        internal static readonly Color Coal = Hex("070B0F");

        // Environment palette (arena materials and lighting).
        internal static readonly Color Deck = Hex("0B1513");
        internal static readonly Color Wall = Hex("18231F");
        internal static readonly Color Armor = Hex("40504B");
        internal static readonly Color OperativeTint = Hex("DDFBF0");
        internal static readonly Color HostileCarapace = Hex("8B2428");

        /// <summary>Type scale in virtual 1280x720 UI pixels.</summary>
        internal static class Type
        {
            internal const int Hero = 60;
            internal const int Title = 34;
            internal const int Field = 24;
            internal const int Button = 18;
            internal const int Number = 18;
            internal const int Row = 15;
            internal const int Heading = 13;
            internal const int Caption = 13;
            internal const int Micro = 12;
        }

        /// <summary>Spacing and shape tokens shared by every HUD widget.</summary>
        internal static class Space
        {
            internal const float Gutter = 24f;
            internal const float CardPadding = 32f;
            internal const float CornerAccent = 28f;
            internal const float Keyline = 1f;
            internal const float FieldHeight = 50f;
        }

        /// <summary>Screen transition timing.</summary>
        internal const float TransitionSeconds = 0.4f;

        private static Color Hex(string value)
        {
            return ColorUtility.TryParseHtmlString($"#{value}", out var color) ? color : Color.white;
        }
    }
}
