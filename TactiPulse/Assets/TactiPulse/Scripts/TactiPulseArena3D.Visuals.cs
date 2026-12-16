using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TactiPulse
{
    /// <summary>
    /// Look of the arena: a gritty sci-fi training facility. PBR surfaces from the
    /// art library, a cinematic post-processing stack, fog and HDRI reflections,
    /// practical lights and the facility shell that frames the combat deck.
    /// None of this changes gameplay volumes.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private TactiPulseArtLibrary art;
        private Material concreteMaterial;
        private Material pipeMaterial;
        private Material amberMaterial;
        private Volume postVolume;
        private FilmGrain filmGrain;
        private Light flickeringLight;
        private Transform beaconPivot;
        private Light beaconLight;
        private Renderer beaconLens;
        private float flickerUntil;
        private float nextFlicker = 6f;
        private ChromaticAberration chromaticAberration;

        /// <summary>Instance of a library surface tiled for the size of the object it covers.</summary>
        private Material Surface(Material template, Vector2 tiling, Material fallback)
        {
            if (template == null) return fallback;
            var material = new Material(template) { name = $"{template.name} {tiling.x:0.#}x{tiling.y:0.#}" };
            material.mainTextureScale = tiling;
            return material;
        }

        private void BuildPostProcessing()
        {
            var cameraData = arenaCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.renderShadows = true;
            cameraData.antialiasing = AntialiasingMode.None;      // 4x MSAA from the pipeline asset.

            var volumeObject = new GameObject("Post Processing Volume");
            volumeObject.transform.SetParent(transform, false);
            postVolume = volumeObject.AddComponent<Volume>();
            postVolume.isGlobal = true;
            VolumeProfile profile;
            if (art != null && art.PostProfile != null)
                profile = TactiPulsePostProfile.Clone(art.PostProfile);
            else
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                TactiPulsePostProfile.Populate(profile);
            }
            postVolume.sharedProfile = profile;
            profile.TryGet(out filmGrain);
            profile.TryGet(out chromaticAberration);
            ApplyReducedEffectsToPost();
        }

        /// <summary>Reduced effects also removes grain and fringing, not only shake and flashes.</summary>
        private void ApplyReducedEffectsToPost()
        {
            if (filmGrain != null) filmGrain.active = !reducedEffects;
            if (chromaticAberration != null) chromaticAberration.active = !reducedEffects;
        }

        private void BuildAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Hex("0B1715");
            RenderSettings.fogDensity = 0.008f;
            if (art != null && art.Reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = art.Reflection;
                RenderSettings.reflectionIntensity = 0.55f;
            }
        }

        /// <summary>Cool overhead fluorescents, a mint glow over extraction and warm work lights at the back wall.</summary>
        private void BuildPracticalLights()
        {
            for (var i = 0; i < 4; i++)
            {
                var fluorescent = AddPointLight("Overhead Fluorescent", new Vector3(-6f + i * 4f, 3.2f, 0.4f), Hex("CFEFFF"), 16f, 9f);
                if (i == 2) flickeringLight = fluorescent;
            }
            AddPointLight("Extraction Glow", TactiPulseArenaConfig.ExtractionPosition + Vector3.up * 0.9f, Hex("7CFFB8"), 6f, 4f);
            AddPointLight("Back Wall Work Light West", new Vector3(-7.5f, 2.6f, 6.2f), Hex("FFB566"), 12f, 7f);
            AddPointLight("Back Wall Work Light East", new Vector3(7.5f, 2.6f, 6.2f), Hex("FFB566"), 12f, 7f);
        }

        private Light AddPointLight(string label, Vector3 position, Color color, float intensity, float range, Transform parent = null)
        {
            var lightObject = new GameObject(label);
            lightObject.transform.SetParent(parent != null ? parent : transform, false);
            lightObject.transform.position = position;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>
        /// The facility shell around the deck: concrete floor, a tall back wall with
        /// pillars, pipes, signage light bars and side bulkheads. Everything sits
        /// outside the playable area and outside the camera's view of the deck.
        /// </summary>
        private void BuildFacility()
        {
            concreteMaterial = Surface(art != null ? art.Concrete : null, new Vector2(10f, 6f), wallMaterial);
            pipeMaterial = MakeLitMaterial("Painted Pipe", Hex("2C3B3A"), 0.7f, 0.55f);
            amberMaterial = MakeMaterial("Amber Work Light", Hex("FFB25C"), 1.6f);

            CreatePrimitive(PrimitiveType.Cube, "Facility Floor", transform,
                new Vector3(0f, -0.36f, 1f), new Vector3(44f, 0.1f, 30f), concreteMaterial);

            // Back wall: the backdrop the camera looks at beyond the deck.
            var backWall = Surface(art != null ? art.WallPanel : null, new Vector2(10f, 2f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Facility Back Wall", transform,
                new Vector3(0f, 2.2f, 7.4f), new Vector3(30f, 5f, 0.5f), backWall);
            for (var x = -12f; x <= 12f; x += 4f)
            {
                CreatePrimitive(PrimitiveType.Cube, "Structural Pillar", transform,
                    new Vector3(x, 2.2f, 7.0f), new Vector3(0.55f, 5f, 0.45f), gunMetalMaterial);
                CreatePrimitive(PrimitiveType.Cube, "Pillar Signal Light", transform,
                    new Vector3(x, 1.6f, 6.76f), new Vector3(0.08f, 1.4f, 0.03f), mintMaterial);
            }
            for (var row = 0; row < 3; row++)
            {
                var pipe = CreatePrimitive(PrimitiveType.Cylinder, "Coolant Pipe", transform,
                    new Vector3(0f, 3.1f + row * 0.32f, 6.95f - row * 0.06f), new Vector3(0.16f, 15f, 0.16f), pipeMaterial);
                pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            CreatePrimitive(PrimitiveType.Cube, "Back Wall Warning Bar", transform,
                new Vector3(0f, 0.95f, 7.13f), new Vector3(26f, 0.07f, 0.03f), amberMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Bay Door", transform,
                new Vector3(0f, 1.55f, 7.12f), new Vector3(4.6f, 3.1f, 0.06f), Surface(art != null ? art.CoverMetal : null, new Vector2(2f, 1.5f), coverMaterial));
            CreatePrimitive(PrimitiveType.Cube, "Bay Door Frame Light", transform,
                new Vector3(0f, 3.16f, 7.08f), new Vector3(4.8f, 0.06f, 0.04f), redMaterial);

            // Side bulkheads recede into the fog and close the space.
            for (var side = -1; side <= 1; side += 2)
            {
                CreatePrimitive(PrimitiveType.Cube, "Facility Side Bulkhead", transform,
                    new Vector3(side * 12.5f, 1.6f, 1f), new Vector3(0.5f, 3.8f, 13f), backWall);
                for (var z = -4f; z <= 6f; z += 3.3f)
                    CreatePrimitive(PrimitiveType.Cube, "Bulkhead Rib", transform,
                        new Vector3(side * 12.2f, 1.6f, z), new Vector3(0.3f, 3.8f, 0.35f), gunMetalMaterial);
                CreatePrimitive(PrimitiveType.Cube, "Bulkhead Light Strip", transform,
                    new Vector3(side * 12.22f, 2.9f, 1f), new Vector3(0.03f, 0.06f, 12f), mintMaterial);
            }

            BuildFloorMarkings();

            // Kerb lights trace the edge of the deck and separate it from the floor.
            for (var side = -1; side <= 1; side += 2)
            {
                CreatePrimitive(PrimitiveType.Cube, "Deck Kerb Light", transform,
                    new Vector3(0f, -0.08f, side * 5.16f), new Vector3(18.2f, 0.04f, 0.05f), mintMaterial);
                CreatePrimitive(PrimitiveType.Cube, "Deck Kerb Light", transform,
                    new Vector3(side * 9.06f, -0.08f, 0f), new Vector3(0.05f, 0.04f, 10.3f), mintMaterial);
            }
        }

        /// <summary>
        /// Painted markings give the deck a sense of scale: panel seams, an amber
        /// safety line inside the edge and a striped pad under the extraction core.
        /// </summary>
        private void BuildFloorMarkings()
        {
            var seam = MakeLitMaterial("Deck Panel Seam", Hex("0C1112"), 0.6f, 0.3f);
            var paint = MakeLitMaterial("Safety Paint", Hex("C0912F"), 0.1f, 0.35f);
            var dark = MakeLitMaterial("Stripe Paint", Hex("151718"), 0.1f, 0.3f);
            for (var x = -6f; x <= 6f; x += 3f)
                CreatePrimitive(PrimitiveType.Cube, "Deck Panel Seam", transform,
                    new Vector3(x, 0.002f, 0f), new Vector3(0.04f, 0.006f, 10.1f), seam);
            for (var z = -3f; z <= 3f; z += 3f)
                CreatePrimitive(PrimitiveType.Cube, "Deck Panel Seam", transform,
                    new Vector3(0f, 0.002f, z), new Vector3(17.9f, 0.006f, 0.04f), seam);

            const float inset = 0.45f;
            for (var side = -1; side <= 1; side += 2)
            {
                CreatePrimitive(PrimitiveType.Cube, "Safety Line", transform,
                    new Vector3(0f, 0.004f, side * (5.1f - inset)), new Vector3(18f - inset * 2f, 0.006f, 0.07f), paint);
                CreatePrimitive(PrimitiveType.Cube, "Safety Line", transform,
                    new Vector3(side * (9f - inset), 0.004f, 0f), new Vector3(0.07f, 0.006f, 10.2f - inset * 2f), paint);
            }

            var pad = TactiPulseArenaConfig.ExtractionPosition;
            CreatePrimitive(PrimitiveType.Cube, "Extraction Pad", transform,
                new Vector3(pad.x, 0.003f, pad.z), new Vector3(1.9f, 0.006f, 1.9f), dark);
            for (var i = -4; i <= 4; i++)
            {
                var stripe = CreatePrimitive(PrimitiveType.Cube, "Extraction Pad Stripe", transform,
                    new Vector3(pad.x + i * 0.2f, 0.005f, pad.z), new Vector3(0.09f, 0.006f, 1.9f), paint);
                stripe.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                var s = stripe.transform.localScale;
                // Keep the rotated stripes inside the pad.
                stripe.transform.localScale = new Vector3(s.x, s.y, Mathf.Max(0.2f, 1.9f * 1.41f - Mathf.Abs(i) * 0.56f));
            }
        }

        /// <summary>Dust in the light, steam venting from a pipe and a floor grate, and the bay-door alarm beacon.</summary>
        private void BuildAmbientEffects()
        {
            BuildBeacon();
            if (art == null || art.FxGlow == null || art.FxSmoke == null) return;

            var moteMaterial = new Material(art.FxGlow) { name = "Dust Mote Glow" };
            moteMaterial.SetColor("_BaseColor", new Color(0.9f, 0.88f, 0.82f, 1f));
            var motes = CreateEmitter("Floating Dust", moteMaterial, 400, gravity: 0f);
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // Duration is only settable while stopped.
            var main = motes.main;
            main.loop = true;
            main.duration = 10f;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.startColor = new Color(1f, 0.95f, 0.86f, 0.28f);
            var emission = motes.emission;
            emission.enabled = true;
            emission.rateOverTime = 11f;
            var shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 1.7f, 1f);
            shape.scale = new Vector3(20f, 3f, 12f);
            var noise = motes.noise;
            noise.enabled = true;
            noise.strength = 0.06f;
            noise.frequency = 0.25f;
            FadeIn(motes);
            motes.Clear();
            motes.Play();

            BuildSteamVent("Coolant Pipe Leak", new Vector3(4.6f, 3.25f, 6.78f), Quaternion.Euler(30f, 180f, 0f), 0.9f);
            BuildSteamVent("Floor Grate Steam", new Vector3(-7.6f, 0f, 6.1f), Quaternion.Euler(-90f, 0f, 0f), 1.2f);
        }

        /// <summary>Particles fade in and out over their life so the ambient dust never pops.</summary>
        private static void FadeIn(ParticleSystem system)
        {
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
        }

        /// <summary>Steam that vents in bursts: on for about a second in every six.</summary>
        private void BuildSteamVent(string label, Vector3 position, Quaternion direction, float strength)
        {
            var vent = CreateEmitter(label, art.FxSmoke, 120, gravity: -0.06f);
            vent.transform.SetPositionAndRotation(position, direction);
            vent.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = vent.main;
            main.loop = true;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * strength, 1.4f * strength);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startColor = new Color(0.82f, 0.88f, 0.88f, 0.2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = vent.emission;
            emission.enabled = true;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(30f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.62f, 0f), new Keyframe(0.66f, 1f),
                new Keyframe(0.82f, 1f), new Keyframe(0.86f, 0f), new Keyframe(1f, 0f)));
            var shape = vent.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.05f;
            FadeOut(vent, 0.4f, 2.4f);
            vent.Play();
        }

        private void BuildBeacon()
        {
            var housing = CreatePrimitive(PrimitiveType.Cylinder, "Alarm Beacon Housing", transform,
                new Vector3(0f, 3.32f, 6.98f), new Vector3(0.26f, 0.06f, 0.26f), gunMetalMaterial);
            housing.transform.localRotation = Quaternion.identity;
            var lens = CreatePrimitive(PrimitiveType.Sphere, "Alarm Beacon Lens", transform,
                new Vector3(0f, 3.44f, 6.98f), new Vector3(0.2f, 0.18f, 0.2f), SharedMaterial("Beacon Lens", Color.white, 0f));
            lens.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beaconLens = lens.GetComponent<Renderer>();
            beaconPivot = new GameObject("Alarm Beacon Pivot").transform;
            beaconPivot.SetParent(transform, false);
            beaconPivot.position = new Vector3(0f, 3.44f, 6.98f);
            var spot = new GameObject("Alarm Beacon Light").transform;
            spot.SetParent(beaconPivot, false);
            spot.localRotation = Quaternion.Euler(28f, 0f, 0f);
            beaconLight = spot.gameObject.AddComponent<Light>();
            beaconLight.type = LightType.Spot;
            beaconLight.spotAngle = 38f;
            beaconLight.innerSpotAngle = 18f;
            beaconLight.range = 14f;
            beaconLight.intensity = 26f;
            beaconLight.shadows = LightShadows.None;
        }

        private void UpdateAmbientEffects()
        {
            if (beaconPivot != null)
            {
                // Amber while hostiles are up; mint once the arena is clear and extraction is open.
                var clear = !onWelcome && runClock.Phase == RunPhase.Execute && ActiveEnemyCount == 0;
                var color = clear ? Hex("7CFFB8") : Hex("FFA43A");
                beaconPivot.Rotate(0f, (clear ? 140f : 220f) * Time.deltaTime, 0f, Space.World);
                beaconLight.color = color;
                SetFxColor(beaconLens, color * 2.6f);
            }
            if (flickeringLight == null) return;
            // A failing tube: every so often a burst of stutters. Off with reduced effects (photosensitivity).
            if (reducedEffects)
            {
                flickeringLight.intensity = 16f;
                return;
            }
            if (elapsed > nextFlicker)
            {
                flickerUntil = elapsed + Random.Range(0.25f, 0.7f);
                nextFlicker = elapsed + Random.Range(5f, 11f);
            }
            flickeringLight.intensity = elapsed < flickerUntil && Random.value > 0.45f ? Random.Range(1f, 5f) : 16f;
        }
    }
}
