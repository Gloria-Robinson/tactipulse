using TactiPulse.Core;
using System.Collections.Generic;
using TactiPulse.Presentation;
using UnityEngine;

namespace TactiPulse
{
    /// <summary>
    /// Weapon and impact feedback: muzzle flash, smoke, spent cells that bounce on
    /// the deck, sparks, scorch marks, footstep dust and the camera kick.
    /// Nothing here allocates per shot. Particles come from four shared systems,
    /// flashes and pulses are pooled, materials are cached, and scorch marks reuse
    /// a fixed ring. A booth runs for hours, so a per-shot leak would add up.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const int ScorchCapacity = 28;
        private const float ScorchHold = 6f;
        private const float ScorchFade = 4f;

        private ParticleSystem sparks;
        private ParticleSystem smoke;
        private ParticleSystem spentCells;
        private ParticleSystem footDust;
        private readonly Dictionary<(string, Color, float), Material> sharedMaterials = new();
        private readonly Stack<Pulse> pulsePool = new();
        private readonly Dictionary<FxKind, Stack<CombatFx>> fxPool = new();
        private readonly Transform[] scorchMarks = new Transform[ScorchCapacity];
        private readonly Renderer[] scorchRenderers = new Renderer[ScorchCapacity];
        private readonly float[] scorchAge = new float[ScorchCapacity];
        private int nextScorch;
        private MaterialPropertyBlock fxBlock;
        private readonly List<(float at, Sfx sfx, float volume)> delayedSfx = new();
        private readonly TactiPulseFrameStats frameStats = new();
        private Vector3 cameraKick;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private enum FxKind { Burst, Ring, Streak }

        private void BuildCombatEffects()
        {
            fxBlock = new MaterialPropertyBlock();
            if (art == null || art.FxGlow == null || art.FxSmoke == null) return;

            var glow = new Material(art.FxGlow) { name = "Spark Glow" };
            glow.SetColor(BaseColorId, new Color(4.5f, 4.5f, 4.5f, 1f));   // HDR so sparks bloom.
            sparks = CreateEmitter("Impact Sparks", glow, 600, gravity: 1.4f);
            var sparkRenderer = sparks.GetComponent<ParticleSystemRenderer>();
            sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            sparkRenderer.velocityScale = 0.035f;
            sparkRenderer.lengthScale = 1.2f;
            FadeOut(sparks, 0.5f, 1f);

            smoke = CreateEmitter("Gun Smoke", art.FxSmoke, 300, gravity: -0.03f);
            FadeOut(smoke, 0.35f, 1.9f);
            var drag = smoke.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.25f;
            drag.dampen = 0.2f;

            footDust = CreateEmitter("Footstep Dust", art.FxSmoke, 200, gravity: 0f);
            FadeOut(footDust, 0.3f, 2.2f);

            if (art.Brass != null) spentCells = BuildSpentCells(art.Brass);
        }

        private ParticleSystem CreateEmitter(string label, Material material, int capacity, float gravity)
        {
            var emitterObject = new GameObject(label);
            emitterObject.transform.SetParent(transform, false);
            var system = emitterObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            var emission = system.emission;
            emission.enabled = false;   // Everything is emitted on demand.
            var shape = system.shape;
            shape.enabled = false;
            var renderer = emitterObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
            return system;
        }

        /// <summary>Particles fade to transparent and grow from <paramref name="startScale"/> to <paramref name="endScale"/>.</summary>
        private static void FadeOut(ParticleSystem system, float startScale, float endScale)
        {
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, startScale, 1f, endScale));
        }

        /// <summary>Brass cells that bounce on the deck and stop spinning as they slow down.</summary>
        private ParticleSystem BuildSpentCells(Material brass)
        {
            var system = CreateEmitter("Spent Energy Cells", brass, 160, gravity: 1f);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            var source = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            renderer.mesh = source.GetComponent<MeshFilter>().sharedMesh;
            Destroy(source);
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var main = system.main;
            main.startSize3D = true;
            main.startRotation3D = true;

            var floor = new GameObject("Spent Cell Floor Plane").transform;
            floor.SetParent(transform, false);
            floor.position = new Vector3(0f, 0.012f, 0f);
            var collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.SetPlane(0, floor);
            collision.bounce = 0.32f;
            collision.dampen = 0.45f;
            collision.radiusScale = 0.6f;
            collision.lifetimeLoss = 0f;

            var spin = system.rotationBySpeed;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.range = new Vector2(0f, 3f);
            spin.x = new ParticleSystem.MinMaxCurve(Mathf.Deg2Rad * 900f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            spin.y = new ParticleSystem.MinMaxCurve(Mathf.Deg2Rad * 300f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            spin.z = new ParticleSystem.MinMaxCurve(Mathf.Deg2Rad * 700f, AnimationCurve.Linear(0f, 0f, 1f, 1f));

            var size = system.sizeOverLifetime;   // Shrink away at the very end instead of popping.
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            return system;
        }

        /// <summary>Flash, light, smoke, ejected cell and sound for one shot from <paramref name="muzzle"/>.</summary>
        private void MuzzleFeedback(Vector3 muzzle, Vector3 direction, Transform shooter, bool friendly, bool parryable)
        {
            var flash = friendly ? Hex("FFD084") : parryable ? Cyan : Hex("FF6A3D");
            SpawnAirBurst(muzzle, flash, friendly ? 0.11f : 0.12f, 0.6f, lightRange: 3.2f, lightIntensity: 4.5f);
            SpawnStreak(muzzle + direction * 0.16f, direction, flash);
            if (smoke != null)
            {
                for (var i = 0; i < 2; i++)
                    smoke.Emit(new ParticleSystem.EmitParams
                    {
                        position = muzzle + direction * (0.05f + i * 0.08f),
                        velocity = direction * Random.Range(0.25f, 0.6f) + Vector3.up * Random.Range(0.1f, 0.3f),
                        startSize = Random.Range(0.09f, 0.14f),
                        startLifetime = Random.Range(0.6f, 0.9f),
                        startColor = new Color(0.7f, 0.72f, 0.7f, 0.32f)
                    }, 1);
            }
            if (spentCells != null && shooter != null)
            {
                var right = shooter.right;
                spentCells.Emit(new ParticleSystem.EmitParams
                {
                    position = muzzle - direction * 0.32f + right * 0.05f,
                    velocity = right * Random.Range(1.3f, 2.1f) + Vector3.up * Random.Range(1.6f, 2.3f) - direction * Random.Range(0.1f, 0.5f),
                    startSize3D = new Vector3(0.024f, 0.032f, 0.024f),
                    rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), 90f),
                    startLifetime = Random.Range(4f, 5.5f),
                    startColor = Color.white
                }, 1);
                QueueSfx(Random.Range(0.32f, 0.46f), Sfx.Casing, friendly ? 1f : 0.5f);
            }
            if (friendly)
            {
                audio.Play(Sfx.Shot, 1f, 0.07f);
                KickCamera(-direction, 0.05f);
            }
            else audio.Play(Sfx.EnemyShot, parryable ? 1.3f : 0.85f, 0.08f);
        }

        /// <summary>Sparks thrown back off a surface, a little smoke, a scorch mark and the hit sound.</summary>
        private void ImpactFeedback(Vector3 point, Vector3 normal, Color color, int sparkCount, bool scorch)
        {
            if (sparks != null)
            {
                var hot = Color.Lerp(color, Color.white, 0.35f);
                for (var i = 0; i < sparkCount; i++)
                {
                    var spread = (normal + Random.insideUnitSphere * 0.85f + Vector3.up * 0.35f).normalized;
                    sparks.Emit(new ParticleSystem.EmitParams
                    {
                        position = point + normal * 0.02f,
                        velocity = spread * Random.Range(1.6f, 4.8f),
                        startSize = Random.Range(0.012f, 0.026f),
                        startLifetime = Random.Range(0.18f, 0.42f),
                        startColor = hot
                    }, 1);
                }
            }
            if (smoke != null)
                smoke.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.06f,
                    velocity = normal * 0.3f + Vector3.up * 0.25f,
                    startSize = 0.16f,
                    startLifetime = 0.9f,
                    startColor = new Color(0.5f, 0.52f, 0.5f, 0.3f)
                }, 2);
            if (scorch) PlaceScorch(point, normal);
            audio.Play(Sfx.Impact, 1f, 0.15f);
        }

        private void FootstepFeedback(Vector3 position, float speed, bool operative)
        {
            if (runClock.Phase != RunPhase.Execute) return;
            if (footDust != null)
                footDust.Emit(new ParticleSystem.EmitParams
                {
                    position = position + Vector3.up * 0.03f,
                    velocity = Random.insideUnitSphere * 0.12f + Vector3.up * 0.05f,
                    startSize = Mathf.Lerp(0.07f, 0.13f, speed / 5f),
                    startLifetime = 0.55f,
                    startColor = new Color(0.55f, 0.53f, 0.47f, 0.28f)
                }, 2);
            audio.Play(Sfx.Footstep, operative ? 1f : 0.4f, 0.12f);
        }

        private void PlaceScorch(Vector3 point, Vector3 normal)
        {
            if (art == null || art.FxScorch == null) return;
            var index = nextScorch;
            nextScorch = (nextScorch + 1) % ScorchCapacity;
            if (scorchMarks[index] == null)
            {
                var quad = CreatePrimitive(PrimitiveType.Quad, "Impact Scorch", transform, Vector3.zero, Vector3.one, art.FxScorch);
                quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                scorchMarks[index] = quad.transform;
                scorchRenderers[index] = quad.GetComponent<Renderer>();
            }
            var mark = scorchMarks[index];
            mark.gameObject.SetActive(true);
            // A quad faces -Z: point that side out of the surface.
            mark.SetPositionAndRotation(point + normal * 0.012f,
                Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            mark.localScale = Vector3.one * Random.Range(0.22f, 0.34f);
            scorchAge[index] = 0f;
            SetFxColor(scorchRenderers[index], new Color(0.02f, 0.02f, 0.02f, 0.85f));
        }

        private void UpdateScorchMarks()
        {
            for (var i = 0; i < ScorchCapacity; i++)
            {
                if (scorchMarks[i] == null || !scorchMarks[i].gameObject.activeSelf) continue;
                scorchAge[i] += Time.deltaTime;
                var fade = 1f - Mathf.Clamp01((scorchAge[i] - ScorchHold) / ScorchFade);
                if (fade <= 0f)
                {
                    scorchMarks[i].gameObject.SetActive(false);
                    continue;
                }
                SetFxColor(scorchRenderers[i], new Color(0.02f, 0.02f, 0.02f, 0.85f * fade));
            }
        }

        /// <summary>Removes every scorch mark, spent cell and spark, for a fresh arena.</summary>
        private void ClearCombatDebris()
        {
            foreach (var mark in scorchMarks)
                if (mark != null) mark.gameObject.SetActive(false);
            foreach (var system in new[] { sparks, smoke, spentCells, footDust })
                if (system != null) system.Clear();
            delayedSfx.Clear();
        }

        /// <summary>Normal of the cover face nearest to <paramref name="point"/>; faces back along the shot otherwise.</summary>
        private Vector3 CoverNormal(Vector3 point, Vector3 travel)
        {
            foreach (var bounds in coverBounds)
            {
                var expanded = bounds;
                expanded.Expand(0.05f);
                if (!expanded.Contains(new Vector3(point.x, bounds.center.y, point.z))) continue;
                var toMinX = Mathf.Abs(point.x - bounds.min.x);
                var toMaxX = Mathf.Abs(bounds.max.x - point.x);
                var toMinZ = Mathf.Abs(point.z - bounds.min.z);
                var toMaxZ = Mathf.Abs(bounds.max.z - point.z);
                var nearest = Mathf.Min(Mathf.Min(toMinX, toMaxX), Mathf.Min(toMinZ, toMaxZ));
                if (nearest == toMinX) return Vector3.left;
                if (nearest == toMaxX) return Vector3.right;
                return nearest == toMinZ ? Vector3.back : Vector3.forward;
            }
            travel.y = 0f;
            return travel.sqrMagnitude > 0.0001f ? -travel.normalized : Vector3.up;
        }

        private void QueueSfx(float delay, Sfx sfx, float volume) => delayedSfx.Add((elapsed + delay, sfx, volume));

        private void UpdateDelayedSfx()
        {
            for (var i = delayedSfx.Count - 1; i >= 0; i--)
            {
                if (delayedSfx[i].at > elapsed) continue;
                audio.Play(delayedSfx[i].sfx, delayedSfx[i].volume, 0.18f);
                delayedSfx.RemoveAt(i);
            }
        }

        /// <summary>A short push of the camera opposite to the shot; off with reduced effects.</summary>
        private void KickCamera(Vector3 direction, float metres)
        {
            if (reducedEffects) return;
            direction.y = 0f;
            cameraKick += direction.normalized * metres;
            cameraKick = Vector3.ClampMagnitude(cameraKick, 0.12f);
        }

        private void UpdateCameraKick() => cameraKick = Vector3.Lerp(cameraKick, Vector3.zero, 1f - Mathf.Exp(-16f * Time.deltaTime));

        private Material SharedMaterial(string label, Color color, float emission)
        {
            var key = (label, color, emission);
            if (!sharedMaterials.TryGetValue(key, out var material))
                sharedMaterials[key] = material = MakeMaterial(label, color, emission);
            return material;
        }

        private Material SharedLineMaterial(Color color)
        {
            var key = ("Line", color, 0f);
            if (!sharedMaterials.TryGetValue(key, out var material))
                sharedMaterials[key] = material = MakeLineMaterial(color);
            return material;
        }

        private void SetFxColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            renderer.GetPropertyBlock(fxBlock);
            fxBlock.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(fxBlock);
        }

        private CombatFx TakeFx(FxKind kind)
        {
            if (fxPool.TryGetValue(kind, out var pool) && pool.Count > 0)
            {
                var reused = pool.Pop();
                reused.Root.gameObject.SetActive(true);
                return reused;
            }
            var (type, label, material) = kind switch
            {
                FxKind.Ring => (PrimitiveType.Cylinder, "Combat Signal Burst", SharedMaterial("Combat Burst", Color.white, 0f)),
                FxKind.Streak => (PrimitiveType.Cube, "Muzzle Flash Streak", SharedMaterial("Muzzle Streak", Color.white, 0f)),
                _ => (PrimitiveType.Sphere, "Muzzle And Impact Flash", SharedMaterial("Hot Projectile Flash", Color.white, 0f))
            };
            var root = CreatePrimitive(type, label, transform, Vector3.zero, Vector3.one, material);
            root.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Light light = null;
            if (kind == FxKind.Burst)
            {
                light = root.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
            }
            return new CombatFx { Root = root.transform, Renderer = root.GetComponent<Renderer>(), Light = light, Kind = kind };
        }

        private void ReleaseFx(CombatFx fx)
        {
            fx.Root.gameObject.SetActive(false);
            if (!fxPool.TryGetValue(fx.Kind, out var pool)) fxPool[fx.Kind] = pool = new Stack<CombatFx>();
            pool.Push(fx);
        }

        private void SpawnStreak(Vector3 position, Vector3 direction, Color color)
        {
            var fx = TakeFx(FxKind.Streak);
            fx.Root.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.up) *
                                                     Quaternion.Euler(0f, 0f, Random.Range(0f, 90f)));
            fx.Root.localScale = new Vector3(0.05f, 0.05f, Random.Range(0.24f, 0.34f)) * FlashScale;
            fx.Life = fx.MaxLife = 0.05f;
            fx.Growth = 0f;
            fx.Color = color * 3.2f;
            fx.BaseIntensity = 0f;
            combatFx.Add(fx);
        }

        private Pulse TakePulse(bool friendly, bool parryable)
        {
            Pulse pulse;
            if (pulsePool.Count > 0)
            {
                pulse = pulsePool.Pop();
                pulse.Root.gameObject.SetActive(true);
            }
            else
            {
                var root = CreatePrimitive(PrimitiveType.Cube, "Pulse", transform, Vector3.zero, Vector3.one, null);
                root.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var trail = root.AddComponent<TrailRenderer>();
                trail.minVertexDistance = 0.025f;
                trail.endWidth = 0f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pulse = new Pulse { Root = root.transform, Trail = trail, Renderer = root.GetComponent<Renderer>() };
            }
            pulse.Root.name = friendly ? "Operative Pulse" : "Hostile Pulse";
            return pulse;
        }

        private void ReleasePulse(Pulse pulse)
        {
            pulse.Trail.Clear();
            pulse.Root.gameObject.SetActive(false);
            pulsePool.Push(pulse);
        }
    }
}
