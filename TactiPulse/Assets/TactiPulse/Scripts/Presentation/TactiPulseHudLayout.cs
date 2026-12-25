using UnityEngine;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// Where the in-game HUD sits, in virtual UI pixels. The arena is a slanted diamond on screen:
    /// soldiers reach the top left and bottom right, so the HUD keeps to the other two corners.
    /// </summary>
    internal static class TactiPulseHudLayout
    {
        /// <summary>Space above the arena that the camera keeps free for the timer.</summary>
        internal const float TopInset = 64f;

        internal static Rect Timer(float width) => new(width * 0.5f - 70f, 20f, 140f, 42f);
        internal static Rect Status(float width) => new(width - 332f, 22f, 300f, 74f);
        internal static Rect Combo(float width) => new(width - 202f, 100f, 170f, 40f);
        internal static Rect Energy(float height) => new(32f, height - 108f, 170f, 70f);
        internal static Rect Ammo(float height) => new(212f, height - 108f, 170f, 70f);
    }
}
