using System.Collections.Generic;
using TactiPulse.Combat;
using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TactiPulse
{
    /// <summary>
    /// Multi-arena run: loads each <see cref="ArenaStage"/> and drives its
    /// obstacles (pulsing hazards, laser gates, turrets, mines, sliding cover)
    /// plus the parry mechanic.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const float LaserDrainPerSecond = 45f;
        private const float LaserHalfWidth = 0.28f;
        private const float MineTriggerRadius = 0.5f;
        private const float MineDamage = 20f;
        private const float TurretShotSpeed = 8f;
        private const int TurretHealth = 3;
        private const float ParryRadius = 1.35f;
        private const float ParryCooldown = 0.45f;
        private const float UnitSpacing = 0.75f;
        // Drawn and damaging radius of a hazard field relative to its authored radius.
        // Matches the footprint of the original projected hazard art.
        private const float HazardFieldScale = 1.375f;

        private sealed class HazardZone
        {
            public HazardSpec Spec;
            public float FieldRadius;
            public Renderer Renderer;
            public bool Live;
            public bool Hurting;
            public Light Glow;
            public LineRenderer Edge;
        }

        private sealed class LaserGate
        {
            public LaserGateSpec Spec;
            public LineRenderer Beam;
            public bool On;
        }

        private sealed class Turret
        {
            public TurretSpec Spec;
            public Transform Root;
            public float Timer;
            public int Health = TurretHealth;
            public bool Alive = true;
        }

        private sealed class Mine
        {
            public Transform Root;
            public bool Armed = true;
        }

        private sealed class SlidingCover
        {
            public SlidingCoverSpec Spec;
            public Transform Root;
            public int BoundsIndex;
            public float Progress;
            public float Direction = 1f;
        }

        private readonly List<HazardZone> hazards = new();
        private readonly List<LaserGate> gates = new();
        private readonly List<Turret> turrets = new();
        private readonly List<Mine> mines = new();
        private readonly List<SlidingCover> slidingCover = new();
        private Transform stageRoot;
        private int stageIndex;
        private int staticCoverCount;
        private float parryCooldown;
        private float parryFlashTimer;

        private ArenaStage Stage => TactiPulseArenaStages.All[stageIndex];
        private bool IsFinalStage => stageIndex >= TactiPulseArenaStages.All.Length - 1;

        private void LoadStage(int index)
        {
            stageIndex = index;
            if (staticCoverCount == 0) staticCoverCount = coverBounds.Count;
            if (stageRoot != null) Destroy(stageRoot.gameObject);
            stageRoot = new GameObject($"Arena {index + 1:00} {Stage.Name}").transform;
            stageRoot.SetParent(transform, false);

            foreach (var enemy in enemies)
            {
                if (enemy.TargetLine != null) Destroy(enemy.TargetLine.gameObject);
                if (enemy.PatrolPreview != null) Destroy(enemy.PatrolPreview.gameObject);
                if (enemy.Root != null) Destroy(enemy.Root.gameObject);
            }
            enemies.Clear();
            foreach (var pulse in pulses) ReleasePulse(pulse);
            pulses.Clear();
            ClearCombatDebris();
            playerVelocity = Vector3.zero;
            hazards.Clear();
            gates.Clear();
            turrets.Clear();
            mines.Clear();
            slidingCover.Clear();
            coverBounds.RemoveRange(staticCoverCount, coverBounds.Count - staticCoverCount);

            missionComplete = false;
            player.position = TactiPulseArenaConfig.PlayerSpawn;
            BuildEnemies(Stage.Enemies);
            foreach (var spec in Stage.Hazards) BuildHazard(spec);
            foreach (var spec in Stage.Gates) BuildGate(spec);
            foreach (var spec in Stage.Turrets) BuildTurret(spec);
            foreach (var position in Stage.Mines) BuildMine(position);
            foreach (var spec in Stage.SlidingCover) BuildSlidingCover(spec);
            runClock.Restart(Stage.PreviewSeconds * profile.PreviewScale, Stage.ExecuteSeconds * profile.ExecuteScale);
            if (index > 0) StartTransition();
        }

        private void BuildEnemies(EnemySpec[] specs)
        {
            var maleModel = Resources.Load<GameObject>("Characters/Superhero_Male_FullBody");
            var femaleModel = Resources.Load<GameObject>("Characters/Superhero_Female_FullBody");
            for (var i = 0; i < specs.Length; i++)
            {
                var spec = specs[i];
                var root = new GameObject($"Hostile Soldier {i + 1}");
                root.transform.SetParent(stageRoot, false);
                root.transform.position = spec.Patrol[0];
                var model = i % 2 == 0 ? maleModel : femaleModel;
                var visual = CreateCharacterModel(root.transform, $"Hostile 3D Character {i + 1}", model,
                    HostileHeight, enemyMaterial);
                var enemy = new Enemy
                {
                    Root = root.transform,
                    Renderers = root.GetComponentsInChildren<Renderer>(true),
                    Visual = visual,
                    Anchor = spec.Patrol[0],
                    PatrolPoints = spec.Patrol,
                    PatrolIndex = 1,
                    MoveSpeed = spec.MoveSpeed,
                    FireTimer = 1.2f + i * 0.55f
                };
                ArmHostile(enemy);
                enemy.TargetLine = CreateTargetLine($"Hostile {i + 1} Targeting Beam");
                enemy.TargetLine.enabled = false;
                enemy.PatrolPreview = CreatePatrolPreview($"Hostile {i + 1} Patrol Preview", spec.Patrol);
                enemies.Add(enemy);
            }
        }

        private void BuildHazard(HazardSpec spec)
        {
            var hazardMaterial = MakeMaterial("Hazard Projection", Hex("8C2025"), 0.48f);
            // The same radius draws the field and drives the damage check, so the
            // operative is hurt exactly inside the red disc and nowhere else.
            var fieldRadius = spec.Radius * HazardFieldScale;
            var field = CreatePrimitive(PrimitiveType.Cylinder, "Critical Hazard Projection", stageRoot,
                spec.Center + Vector3.up * 0.04f,
                new Vector3(fieldRadius * 2f, 0.035f, fieldRadius * 2f), hazardMaterial);
            // A bright emitter ring marks the exact damage edge; the disc inside stays a dim projection.
            var edge = CreateTargetLine("Hazard Edge");
            edge.transform.SetParent(stageRoot, false);
            edge.loop = true;
            edge.widthMultiplier = 0.07f;
            edge.positionCount = 56;
            for (var i = 0; i < edge.positionCount; i++)
            {
                var angle = i * Mathf.PI * 2f / edge.positionCount;
                edge.SetPosition(i, spec.Center + new Vector3(Mathf.Cos(angle) * fieldRadius, 0.075f, Mathf.Sin(angle) * fieldRadius));
            }
            hazards.Add(new HazardZone
            {
                Spec = spec,
                FieldRadius = fieldRadius,
                Edge = edge,
                Renderer = field.GetComponent<Renderer>(),
                Glow = AddPointLight("Hazard Glow", spec.Center + Vector3.up * 0.6f, Hex("FF3B30"), 6f,
                    fieldRadius * 2.4f, stageRoot)
            });
        }

        private void BuildGate(LaserGateSpec spec)
        {
            var beam = CreateTargetLine("Laser Gate");
            beam.transform.SetParent(stageRoot, false);
            beam.widthMultiplier = 0.09f;
            beam.material = MakeLineMaterial(new Color(3.2f, 3.2f, 3.2f, 1f));   // HDR so the beam blooms.
            beam.SetPosition(0, spec.From + Vector3.up * 0.3f);
            beam.SetPosition(1, spec.To + Vector3.up * 0.3f);
            CreateBox("Laser Emitter", spec.From + Vector3.up * 0.2f, Vector3.one * 0.3f, redMaterial).transform.SetParent(stageRoot, true);
            CreateBox("Laser Emitter", spec.To + Vector3.up * 0.2f, Vector3.one * 0.3f, redMaterial).transform.SetParent(stageRoot, true);
            AddSolid(spec.From, new Vector3(0.36f, 0f, 0.36f));
            AddSolid(spec.To, new Vector3(0.36f, 0f, 0.36f));
            gates.Add(new LaserGate { Spec = spec, Beam = beam });
        }

        private void BuildTurret(TurretSpec spec)
        {
            var body = CreateBox("Wall Turret", spec.Position + Vector3.up * 0.3f, new Vector3(0.55f, 0.6f, 0.55f), enemyMaterial);
            body.transform.SetParent(stageRoot, true);
            body.transform.rotation = Quaternion.LookRotation(spec.Direction, Vector3.up);
            CreatePrimitive(PrimitiveType.Cube, "Turret Barrel", body.transform, new Vector3(0f, 0.1f, 0.6f),
                new Vector3(0.25f, 0.25f, 0.7f), redMaterial);
            AddSolid(spec.Position, new Vector3(0.6f, 0f, 0.6f));
            turrets.Add(new Turret { Spec = spec, Root = body.transform, Timer = spec.Interval });
        }

        private void BuildMine(Vector3 position)
        {
            var mine = CreatePrimitive(PrimitiveType.Cylinder, "Proximity Mine", stageRoot,
                position + Vector3.up * 0.05f, new Vector3(0.42f, 0.02f, 0.42f), redMaterial);
            mines.Add(new Mine { Root = mine.transform });
        }

        private void BuildSlidingCover(SlidingCoverSpec spec)
        {
            var block = CreateBox("Sliding Cover", spec.From + Vector3.up * spec.Size.y * 0.5f, spec.Size, coverMaterial);
            block.transform.SetParent(stageRoot, true);
            coverBounds.Add(new Bounds(new Vector3(spec.From.x, 0.5f, spec.From.z), new Vector3(spec.Size.x, 2.4f, spec.Size.z)));
            slidingCover.Add(new SlidingCover { Spec = spec, Root = block.transform, BoundsIndex = coverBounds.Count - 1 });
        }

        /// <summary>Runs every frame; threats only hurt during Execute.</summary>
        private void UpdateObstacles()
        {
            var phase = runClock.Phase;
            var executing = phase == RunPhase.Execute;
            var t = executing ? runClock.ExecuteElapsed : 0f;
            parryCooldown = Mathf.Max(0f, parryCooldown - Time.deltaTime);
            parryFlashTimer = Mathf.Max(0f, parryFlashTimer - Time.deltaTime);

            foreach (var hazard in hazards)
            {
                var cycle = hazard.Spec.Cycle;
                var local = cycle > 0f ? Mathf.Repeat(t, cycle) : 0f;
                hazard.Live = cycle <= 0f || local >= cycle - hazard.Spec.LiveSeconds;
                var warning = cycle > 0f && !hazard.Live && local >= cycle - hazard.Spec.LiveSeconds - 0.6f;
                hazard.Hurting = hazard.Live && executing;
                var pulse = Mathf.PingPong(elapsed * 6f, 1f);
                if (hazard.Renderer != null)
                    hazard.Renderer.material.color = !executing || hazard.Live ? Hex("5A1418")
                        : warning ? Color.Lerp(Hex("2A0D10"), Hex("6E2018"), pulse)
                        : Hex("1E0B0D");
                if (hazard.Edge != null)
                {
                    var edgeColor = !executing || hazard.Live ? Hex("FF3B30") * 2.4f
                        : warning ? Color.Lerp(Hex("552024"), Hex("FF8A4F") * 2.2f, pulse)
                        : Hex("4A1A1E");
                    hazard.Edge.startColor = hazard.Edge.endColor = edgeColor;
                }
                if (hazard.Glow != null)
                    hazard.Glow.intensity = !executing || hazard.Live ? 7f : warning ? 1f + pulse * 5f : 0.4f;
            }

            foreach (var gate in gates)
            {
                var local = Mathf.Repeat(t + gate.Spec.Phase, gate.Spec.Period);
                gate.On = executing && local < gate.Spec.OnSeconds;
                var warning = executing && !gate.On && local > gate.Spec.Period - 0.5f;
                var color = !executing ? Mint.WithAlpha(0.8f)
                    : gate.On ? Red.WithAlpha(0.95f)
                    : warning ? Red.WithAlpha(0.3f + Mathf.PingPong(elapsed * 8f, 0.3f))
                    : Red.WithAlpha(0.08f);
                gate.Beam.startColor = color;
                gate.Beam.endColor = color;
                gate.Beam.widthMultiplier = gate.On ? 0.11f : 0.04f;
                if (gate.On && DistanceToSegment(player.position, gate.Spec.From, gate.Spec.To) < LaserHalfWidth)
                {
                    TakeDamage(LaserDrainPerSecond * Time.deltaTime, false);
                    impactTimer = Mathf.Max(impactTimer, 0.08f);
                }
            }

            foreach (var mine in mines)
            {
                // Mines are only visible in Preview: memorise them.
                mine.Root.gameObject.SetActive(mine.Armed && phase != RunPhase.Execute);
                if (!executing || !mine.Armed) continue;
                var offset = player.position - mine.Root.position;
                offset.y = 0f;
                if (offset.sqrMagnitude > MineTriggerRadius * MineTriggerRadius) continue;
                mine.Armed = false;
                TakeDamage(MineDamage, true);
                audio.Play(Sfx.Mine);
                AddTrauma(0.7f);
                impactTimer = 0.4f;
                SpawnAirBurst(mine.Root.position + Vector3.up * 0.3f, Red, 0.3f, 4f);
                SpawnCombatFx(mine.Root.position, Red, 0.4f, 3f);
            }

            foreach (var slider in slidingCover)
            {
                var spec = slider.Spec;
                var span = Mathf.Max(0.01f, Vector3.Distance(spec.From, spec.To));
                if (executing)
                {
                    var nextProgress = slider.Progress + slider.Direction * spec.Speed / span * Time.deltaTime;
                    if (nextProgress > 1f || nextProgress < 0f)
                    {
                        slider.Direction = -slider.Direction;
                        nextProgress = Mathf.Clamp01(nextProgress);
                    }
                    // Never slide into a unit: wait until the path is clear.
                    if (!UnitInside(Vector3.Lerp(spec.From, spec.To, nextProgress), spec.Size))
                        slider.Progress = nextProgress;
                }
                var center = Vector3.Lerp(spec.From, spec.To, slider.Progress);
                slider.Root.position = center + Vector3.up * spec.Size.y * 0.5f;
                coverBounds[slider.BoundsIndex] = new Bounds(new Vector3(center.x, 0.5f, center.z),
                    new Vector3(spec.Size.x, 2.4f, spec.Size.z));
            }

            if (!executing) return;
            foreach (var turret in turrets)
            {
                if (!turret.Alive) continue;
                turret.Timer -= Time.deltaTime;
                if (turret.Timer > 0f) continue;
                turret.Timer = turret.Spec.Interval * profile.FireIntervalScale;
                SpawnPulse(turret.Root.position + Vector3.up * 0.4f + turret.Spec.Direction * 0.7f,
                    turret.Spec.Direction, false, false, TurretShotSpeed * profile.ProjectileSpeedScale);
            }
        }

        /// <summary>Friendly shots damage turrets; returns true when one was hit.</summary>
        private bool TryHitTurret(Vector3 point)
        {
            foreach (var turret in turrets)
            {
                if (!turret.Alive) continue;
                var offset = turret.Root.position - point;
                offset.y = 0f;
                if (offset.sqrMagnitude > 0.5f) continue;
                hitMarkerTimer = 0.24f;
                audio.Play(turret.Health <= 1 ? Sfx.Kill : Sfx.HitMarker);
                if (--turret.Health <= 0)
                {
                    turret.Alive = false;
                    stats.TurretsDisabled++;
                    stats.RegisterStreakAction();
                    SpawnAirBurst(turret.Root.position + Vector3.up * 0.4f, Red, 0.25f, 3f);
                    turret.Root.gameObject.SetActive(false);
                }
                return true;
            }
            return false;
        }

        /// <summary>Q or right mouse reflects nearby cyan shots back as friendly fire.</summary>
        private void TryParry(Keyboard keyboard, Mouse mouse)
        {
            if (Stage.ParryEveryNthShot <= 0 || parryCooldown > 0f) return;
            var pressed = keyboard.qKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            if (!pressed) return;
            parryCooldown = ParryCooldown;
            foreach (var pulse in pulses)
            {
                if (pulse.Friendly || !pulse.Parryable) continue;
                var offset = pulse.Root.position - (player.position + Vector3.up);
                offset.y = 0f;
                if (offset.sqrMagnitude > ParryRadius * ParryRadius) continue;
                var back = -pulse.Velocity.normalized;
                pulse.Friendly = true;
                pulse.Parryable = false;
                pulse.Velocity = back * 16f;
                pulse.Life = 1.35f;
                pulse.Root.rotation = Quaternion.LookRotation(back, Vector3.up);
                stats.PerfectParries++;
                stats.RegisterStreakAction();
                parryFlashTimer = 0.35f;
                audio.Play(Sfx.Parry);
                SpawnAirBurst(pulse.Root.position, Cyan, 0.3f, 4f);
            }
        }

        private bool InsideHazard(Vector3 point)
        {
            foreach (var hazard in hazards)
                if (hazard.Hurting && TactiPulseCombatRules.WithinFlatRadius(hazard.Spec.Center, point, hazard.FieldRadius))
                    return true;
            return false;
        }

        private void AddSolid(Vector3 center, Vector3 size)
        {
            coverBounds.Add(new Bounds(new Vector3(center.x, 0.5f, center.z), new Vector3(size.x, 2.4f, size.z)));
        }

        private bool UnitInside(Vector3 center, Vector3 size)
        {
            var bounds = new Bounds(new Vector3(center.x, 0.5f, center.z),
                new Vector3(size.x + UnitSpacing, 2.4f, size.z + UnitSpacing));
            if (bounds.Contains(new Vector3(player.position.x, 0.5f, player.position.z))) return true;
            foreach (var enemy in enemies)
                if (enemy.Alive && bounds.Contains(new Vector3(enemy.Root.position.x, 0.5f, enemy.Root.position.z)))
                    return true;
            return false;
        }

        /// <summary>True when a point would overlap another living unit.</summary>
        private bool CrowdedByUnit(Vector3 point, Transform self)
        {
            var minSqr = UnitSpacing * UnitSpacing;
            if (self != player && FlatSqr(point, player.position) < minSqr &&
                FlatSqr(point, player.position) < FlatSqr(self.position, player.position)) return true;
            foreach (var enemy in enemies)
            {
                if (!enemy.Alive || enemy.Root == self) continue;
                if (FlatSqr(point, enemy.Root.position) < minSqr &&
                    FlatSqr(point, enemy.Root.position) < FlatSqr(self.position, enemy.Root.position)) return true;
            }
            return false;
        }

        private static float FlatSqr(Vector3 a, Vector3 b)
        {
            var d = a - b;
            d.y = 0f;
            return d.sqrMagnitude;
        }

        private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            var p = new Vector2(point.x, point.z);
            var s = new Vector2(a.x, a.z);
            var e = new Vector2(b.x, b.z);
            var d = e - s;
            var along = d.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - s, d) / d.sqrMagnitude);
            return Vector2.Distance(p, s + d * along);
        }
    }
}
