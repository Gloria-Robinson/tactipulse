using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// The facility's post-processing look, defined once. The art setup writes it
    /// into a VolumeProfile asset (URP only keeps the post shaders it can find in
    /// profile assets at build time, so a profile built only at runtime loses
    /// bloom in players), and the game clones that asset at runtime.
    /// </summary>
    public static class TactiPulsePostProfile
    {
        /// <summary>Adds any missing effects and sets every value. Safe to run repeatedly on the same profile.</summary>
        public static void Populate(VolumeProfile profile)
        {
            Get<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);   // Keeps the mint/red signal hues true.

            var bloom = Get<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(0.85f, 1f, 0.95f));

            var color = Get<ColorAdjustments>(profile);
            color.postExposure.Override(0.45f);
            color.contrast.Override(22f);
            color.saturation.Override(-6f);
            color.colorFilter.Override(new Color(0.94f, 1f, 0.98f));

            var split = Get<SplitToning>(profile);
            split.shadows.Override(new Color(0.16f, 0.32f, 0.32f));
            split.highlights.Override(new Color(1f, 0.86f, 0.7f));
            split.balance.Override(-15f);

            var vignette = Get<Vignette>(profile);
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.01f, 0.03f, 0.03f));

            var grain = Get<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.22f);

            Get<ChromaticAberration>(profile).intensity.Override(0.08f);
        }

        /// <summary>A private copy, so runtime toggles (reduced effects) never write into the asset.</summary>
        public static VolumeProfile Clone(VolumeProfile source)
        {
            var copy = Object.Instantiate(source);
            copy.components = source.components.Select(Object.Instantiate).ToList();
            return copy;
        }

        private static T Get<T>(VolumeProfile profile) where T : VolumeComponent =>
            profile.TryGet(out T component) ? component : profile.Add<T>();
    }
}
