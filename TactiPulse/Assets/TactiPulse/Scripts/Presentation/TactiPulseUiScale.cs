using UnityEngine;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// Maps any screen to a virtual canvas of at least 1280x720 UI pixels, so layouts
    /// authored at 1280x720 fit every common booth display without overlap.
    /// </summary>
    internal static class TactiPulseUiScale
    {
        internal const float ReferenceWidth = 1280f;
        internal const float ReferenceHeight = 720f;
        internal const float MinScale = 0.55f;

        /// <summary>Widest menu layout: setup card + gutter + leaderboard card.</summary>
        internal const float MenuLayoutWidth = 1120f;
        internal const float MenuLayoutHeight = 640f;

        internal static float Scale(float screenWidth, float screenHeight) =>
            Mathf.Max(MinScale, Mathf.Min(screenWidth / ReferenceWidth, screenHeight / ReferenceHeight));

        internal static Vector2 VirtualSize(float screenWidth, float screenHeight)
        {
            var scale = Scale(screenWidth, screenHeight);
            return new Vector2(screenWidth / scale, screenHeight / scale);
        }
    }
}
