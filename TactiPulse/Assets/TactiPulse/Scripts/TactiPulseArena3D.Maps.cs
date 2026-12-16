using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;

namespace TactiPulse
{
    /// <summary>Applies the chosen <see cref="ArenaMap"/>: arena picture, cover, light and weather.</summary>
    public sealed partial class TactiPulseArena3D
    {
        private const int WeatherParticles = 70;

        private static int selectedMap;         // Survives the reload between visitors and for retries.

        private ArenaMap Map => TactiPulseMaps.All[selectedMap];

        private readonly System.Collections.Generic.List<GameObject> occluders = new();
        private Material occluderMaterial;

        /// <summary>Always follow with LoadStage so units and obstacles use the same layout.</summary>
        private void ApplyMap()
        {
            var picture = TactiPulseHud.Load("Arenas/" + Map.Id);
            foreach (var property in new[] { "_BaseMap", "_MainTex" })
                if (deckMaterial.HasProperty(property)) deckMaterial.SetTexture(property, picture);
            if (arenaCamera != null) arenaCamera.backgroundColor = Hex(Map.Backdrop);

            // The same boxes stop movement, block shots and line of sight, and hide whoever is behind them.
            coverBounds.Clear();
            foreach (var old in occluders) Destroy(old);
            occluders.Clear();
            for (var i = 0; i < Map.Cover.Length; i++)
            {
                var (center, size) = Map.Cover[i];
                AddCoverBlock("Cover", center, size);
                AddOccluder(center, size, System.Array.IndexOf(Map.RoundCover, i) >= 0);
            }
            staticCoverCount = coverBounds.Count;

            if (extractionDevice != null) extractionDevice.position = Map.Extraction + Vector3.up * 0.12f;
            if (keyLight != null) keyLight.color = Hex(Map.KeyLight);
        }

        /// <summary>Invisible box that only writes depth, so the picture's cover can hide characters.</summary>
        private void AddOccluder(Vector3 center, Vector3 size, bool round)
        {
            if (occluderMaterial == null)
            {
                var shader = Resources.Load<Shader>("Shaders/TactiPulseOccluder");
                if (shader == null) return;
                occluderMaterial = new Material(shader) { name = "Cover Occluder" };
            }
            if (!round)
            {
                occluders.Add(CreateBox("Cover Occluder", center + Vector3.up * size.y * 0.5f, size, occluderMaterial));
                return;
            }
            // A dome follows rounded props, so it never cuts a square corner out of ground markings.
            occluders.Add(CreatePrimitive(PrimitiveType.Sphere, "Cover Occluder", transform, center,
                new Vector3(size.x * 0.9f, size.y * 1.8f, size.z * 0.9f), occluderMaterial));
        }

        private void ChooseMap(int index)
        {
            selectedMap = Mathf.Clamp(index, 0, TactiPulseMaps.All.Length - 1);
            ApplyMap();
            LoadStage(0);
        }

        /// <summary>Screen-space weather. Kept faint so it never hides a threat; off with reduced effects.</summary>
        private void DrawWeather(float width, float height, float strength)
        {
            if (reducedEffects || Event.current.type != EventType.Repaint) return;
            switch (Map.Weather)
            {
                case MapWeather.Rain:
                    for (var i = 0; i < WeatherParticles; i++)
                    {
                        var fall = Mathf.Repeat(Hash(i, 1) + elapsed * (1.5f + Hash(i, 2)), 1f);
                        var x = Hash(i, 3) * (width + 120f) - fall * 70f;
                        DrawRotatedRect(new Vector2(x, fall * (height + 60f) - 30f), new Vector2(1.2f, 22f + 16f * Hash(i, 4)), 6f,
                            TactiPulseTheme.Bone.WithAlpha((0.08f + 0.12f * Hash(i, 5)) * strength));
                    }
                    break;
                case MapWeather.Embers:
                    DrawEmbers(width, height, strength);
                    break;
                case MapWeather.Fog:
                    for (var i = 0; i < 6; i++)
                    {
                        var size = width * (0.5f + 0.25f * Hash(i, 1));
                        var x = Mathf.Repeat(Hash(i, 2) + elapsed * (0.008f + 0.01f * Hash(i, 3)), 1f) * (width + size) - size;
                        hud.Glow(new Rect(x, Hash(i, 4) * height - size * 0.25f, size, size * 0.5f), Hex(Map.KeyLight).WithAlpha(0.1f * strength));
                    }
                    break;
                case MapWeather.Snow:
                    for (var i = 0; i < WeatherParticles; i++)
                    {
                        var fall = Mathf.Repeat(Hash(i, 1) + elapsed * (0.05f + 0.06f * Hash(i, 2)), 1f);
                        var x = Hash(i, 3) * width + Mathf.Sin(elapsed * 0.7f + i) * 18f;
                        var size = 3f + 4f * Hash(i, 4);
                        hud.Glow(new Rect(x, fall * (height + 20f) - 10f, size, size), Color.white.WithAlpha(0.6f * strength));
                    }
                    break;
                case MapWeather.Confetti:
                    for (var i = 0; i < WeatherParticles / 2; i++)
                    {
                        var fall = Mathf.Repeat(Hash(i, 1) + elapsed * (0.06f + 0.05f * Hash(i, 2)), 1f);
                        var x = Hash(i, 3) * width + Mathf.Sin(elapsed + i) * 22f;
                        var colour = i % 3 == 0 ? TactiPulseTheme.Gold : i % 3 == 1 ? TactiPulseTheme.Signal : TactiPulseTheme.Bone;
                        DrawRotatedRect(new Vector2(x, fall * height), new Vector2(6f, 3f), elapsed * 90f + i * 40f, colour.WithAlpha(0.45f * strength));
                    }
                    break;
                default:
                    for (var i = 0; i < WeatherParticles / 2; i++)
                    {
                        var x = Mathf.Repeat(Hash(i, 1) + elapsed * (0.02f + 0.04f * Hash(i, 2)), 1f) * width;
                        var y = Hash(i, 3) * height + Mathf.Sin(elapsed * 0.6f + i) * 14f;
                        var size = 2f + 3f * Hash(i, 4);
                        hud.Glow(new Rect(x, y, size * 2f, size * 2f), Hex(Map.KeyLight).WithAlpha(0.35f * strength));
                    }
                    break;
            }
        }

        private void DrawEmbers(float width, float height, float strength)
        {
            for (var i = 0; i < WeatherParticles / 2; i++)
            {
                var rise = Mathf.Repeat(Hash(i, 1) + elapsed * (0.03f + 0.06f * Hash(i, 2)), 1f);
                var x = Hash(i, 3) * width + Mathf.Sin(elapsed * (0.5f + Hash(i, 4)) + i) * 24f;
                var size = 2f + 2.5f * Hash(i, 5);
                var alpha = Mathf.Sin(rise * Mathf.PI) * (0.5f + 0.4f * Mathf.Sin(elapsed * 5f + i * 2f)) * strength;
                hud.Glow(new Rect(x - size * 2f, height * (1f - rise) - size * 2f, size * 5f, size * 5f), Hex("FF7A3A").WithAlpha(alpha * 0.5f));
                DrawRect(new Rect(x, height * (1f - rise), size * 0.8f, size * 0.8f), Hex("FFB070").WithAlpha(alpha));
            }
        }

        /// <summary>Stable pseudo-random 0..1 per particle, so weather needs no per-frame state.</summary>
        private static float Hash(int index, int salt) =>
            Mathf.Repeat(Mathf.Sin(index * 12.9898f + salt * 78.233f) * 43758.5453f, 1f);
    }
}
