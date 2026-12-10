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

        private static Color Hex(string value)
        {
            return ColorUtility.TryParseHtmlString($"#{value}", out var color) ? color : Color.white;
        }
    }
}
