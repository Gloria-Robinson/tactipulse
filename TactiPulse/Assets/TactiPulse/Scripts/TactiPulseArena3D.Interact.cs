using System.Collections.Generic;
using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TactiPulse
{
    /// <summary>
    /// Things the player can use: the drawn route, ammo and reload, dash, crates, health packs,
    /// bonus chips, exploding barrels and the switches that turn lasers off.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const float PropPixelsPerUnit = 288f / 1.7f;    // Art/Items is rendered 1.7 units wide.
        private const float RouteCursorSpeed = 8f;
        private const float RouteFadeSeconds = 2.5f;

        private enum PickupKind { Ammo, Medkit, Intel }

        private sealed class Pickup
        {
            public PickupKind Kind;
            public Transform Root;
            public Transform Visual;
            public LineRenderer Ring;
            public bool Taken;
            public float ReturnsIn;
        }

        private sealed class Barrel
        {
            public Transform Root;
            public SpriteRenderer Renderer;
            public int BoundsIndex;
            public bool Alive = true;
            public float Fuse = -1f;
        }

        private sealed class LaserSwitch
        {
            public LaserGate Gate;
            public Transform Root;
            public SpriteRenderer Renderer;
            public LineRenderer Ring;
            public float Progress;
        }

        private readonly List<Pickup> pickups = new();
        private readonly List<Barrel> barrels = new();
        private readonly List<LaserSwitch> switches = new();
        private readonly AmmoClip ammo = new();
        private readonly RoutePlan route = new();
        private LineRenderer routeLine;
        private Vector3 routeCursor;
        private bool routeStroke;
        private TrailRenderer dashTrail;
        private Vector3 dashDirection;
        private float dashTimer;
        private float dashCooldown;

        private bool Dashing => dashTimer > 0f;

        // ----- Building -----

        private void BuildInteractions()
        {
            pickups.Clear();
            barrels.Clear();
            switches.Clear();
            ammo.StartArena();
            dashTimer = dashCooldown = 0f;
            for (var i = 0; i < Mathf.Min(Stage.AmmoCrates, Map.Ammo.Length); i++) BuildPickup(PickupKind.Ammo, Map.Ammo[i]);
            BuildPickup(PickupKind.Medkit, Map.Medkit);
            BuildPickup(PickupKind.Intel, Map.Intel);
            for (var i = 0; i < Mathf.Min(Stage.Barrels, Map.Barrels.Length); i++) BuildBarrel(Map.Barrels[i]);
            foreach (var gate in gates) BuildSwitch(gate, Map.Consoles[gate.Spec.Slot]);

            route.Clear();
            routeStroke = false;
            routeCursor = Map.Spawn;
            if (routeLine == null)
            {
                routeLine = CreateTargetLine("Drawn Route");
                routeLine.numCornerVertices = 3;
            }
            routeLine.positionCount = 0;
        }

        private SpriteRenderer CreateProp(string label, string art, Vector3 position)
        {
            var root = new GameObject(label);
            root.transform.SetParent(stageRoot, false);
            root.transform.position = position;
            var visual = new GameObject(label + " Sprite");
            visual.transform.SetParent(root.transform, false);
            // Upright towards the camera like the characters, so cover hides it correctly.
            visual.transform.rotation = Quaternion.Euler(0f, TactiPulseArenaConfig.CameraYaw, 0f);
            visual.transform.localScale = new Vector3(1f, 1f / Mathf.Cos(TactiPulseArenaConfig.CameraPitch * Mathf.Deg2Rad), 1f);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = PropSprite(art);
            renderer.sortingOrder = 14;
            return renderer;
        }

        private static Sprite PropSprite(string art)
        {
            var texture = TactiPulseHud.Load("Items/" + art);
            return texture == null ? null : Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.28f), PropPixelsPerUnit, 0u, SpriteMeshType.FullRect);
        }

        private LineRenderer CreateRing(Vector3 center, float radius, Color color)
        {
            const int sides = 24;
            var ring = CreateTargetLine("Floor Ring");
            ring.transform.SetParent(stageRoot, false);
            ring.loop = true;
            ring.widthMultiplier = 0.05f;
            ring.positionCount = sides;
            for (var i = 0; i < sides; i++)
            {
                var angle = i * Mathf.PI * 2f / sides;
                ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0.05f, Mathf.Sin(angle) * radius));
            }
            ring.startColor = ring.endColor = color;
            return ring;
        }

        private static Color PickupColor(PickupKind kind) =>
            kind == PickupKind.Medkit ? TactiPulseTheme.Signal : TactiPulseTheme.Gold;

        private void BuildPickup(PickupKind kind, Vector3 position)
        {
            var art = kind == PickupKind.Ammo ? "AmmoCrate" : kind == PickupKind.Medkit ? "Medkit" : "Intel";
            var renderer = CreateProp(kind + " Pickup", art, position);
            pickups.Add(new Pickup
            {
                Kind = kind, Root = renderer.transform.parent, Visual = renderer.transform,
                Ring = CreateRing(position, 0.55f, PickupColor(kind))
            });
        }

        private void BuildBarrel(Vector3 position)
        {
            var renderer = CreateProp("Fuel Barrel", "Barrel", position);
            AddSolid(position, new Vector3(0.6f, 0f, 0.6f));
            barrels.Add(new Barrel { Root = renderer.transform.parent, Renderer = renderer, BoundsIndex = coverBounds.Count - 1 });
        }

        private void BuildSwitch(LaserGate gate, Vector3 position)
        {
            var renderer = CreateProp("Laser Switch", "ConsoleOn", position);
            switches.Add(new LaserSwitch
            {
                Gate = gate, Root = renderer.transform.parent, Renderer = renderer, Ring = CreateRing(position, 0.6f, TactiPulseTheme.Red)
            });
        }

        // ----- Every frame -----

        private void UpdateInteractions()
        {
            if (onWelcome) return;
            var executing = runClock.Phase == RunPhase.Execute;
            if (runClock.Phase == RunPhase.Preview) DrawRoute();
            UpdateRouteLine();
            dashTrail.emitting = executing && Dashing;
            if (executing)
            {
                route.Visit(player.position);
                if (ammo.Tick(Time.deltaTime)) audio.Play(Sfx.ReloadDone);
                if (reloadPressed && ammo.StartReload()) audio.Play(Sfx.Reload);
                dashCooldown = Mathf.Max(0f, dashCooldown - Time.deltaTime);
            }

            foreach (var pickup in pickups)
            {
                if (pickup.Taken)
                {
                    if (!executing || pickup.Kind != PickupKind.Ammo) continue;
                    pickup.ReturnsIn -= Time.deltaTime;
                    if (pickup.ReturnsIn > 0f) continue;
                    ShowPickup(pickup, true);
                }
                var lift = reducedEffects ? 0.06f : 0.1f + 0.08f * Mathf.Sin(elapsed * 3f + pickup.Root.position.x);
                pickup.Visual.localPosition = new Vector3(0f, lift, 0f);
                pickup.Ring.startColor = pickup.Ring.endColor =
                    PickupColor(pickup.Kind).WithAlpha(0.45f + Mathf.PingPong(elapsed * 0.9f, 0.45f));
                if (executing && FlatSqr(player.position, pickup.Root.position) <
                    TactiPulseInteractionRules.PickupRadius * TactiPulseInteractionRules.PickupRadius) Collect(pickup);
            }
            UpdateBarrels(executing);
            UpdateSwitches(executing);
        }

        private void ShowPickup(Pickup pickup, bool visible)
        {
            pickup.Taken = !visible;
            pickup.Root.gameObject.SetActive(visible);
            pickup.Ring.enabled = visible;
        }

        private void Collect(Pickup pickup)
        {
            switch (pickup.Kind)
            {
                case PickupKind.Ammo:
                    if (!ammo.AddCrate()) return;
                    pickup.ReturnsIn = TactiPulseInteractionRules.CrateRespawnSeconds;
                    if (ammo.Loaded == 0) ammo.StartReload();
                    audio.Play(Sfx.Ammo);
                    Callout($"+{AmmoClip.CrateRounds} AMMO", TactiPulseTheme.Gold);
                    break;
                case PickupKind.Medkit:
                    if (health >= 100f) return;         // Leave it for later instead of wasting it.
                    health = Mathf.Min(100f, health + TactiPulseInteractionRules.MedkitEnergy);
                    audio.Play(Sfx.Heal);
                    Callout("ENERGY RESTORED", TactiPulseTheme.Signal);
                    break;
                default:
                    stats.IntelCollected++;
                    audio.Play(Sfx.Chip);
                    Callout($"BONUS CHIP  +{TactiPulseScoreRules.IntelChip}", TactiPulseTheme.Gold);
                    break;
            }
            SpawnCombatFx(pickup.Root.position, PickupColor(pickup.Kind), 0.3f, 4f);
            ShowPickup(pickup, false);
        }

        private void UpdateBarrels(bool executing)
        {
            foreach (var barrel in barrels)
            {
                if (!barrel.Alive) continue;
                barrel.Renderer.sortingOrder = DepthOrder(barrel.Root.position);
                if (!executing || barrel.Fuse < 0f) continue;
                barrel.Fuse -= Time.deltaTime;
                if (barrel.Fuse <= 0f) Explode(barrel);
            }
        }

        /// <summary>Any shot sets a barrel off; returns true when one was hit.</summary>
        private bool TryHitBarrel(Vector3 point)
        {
            foreach (var barrel in barrels)
            {
                if (!barrel.Alive || FlatSqr(barrel.Root.position, point) > 0.3f) continue;
                Explode(barrel);
                return true;
            }
            return false;
        }

        private void Explode(Barrel barrel)
        {
            barrel.Alive = false;
            barrel.Root.gameObject.SetActive(false);
            coverBounds[barrel.BoundsIndex] = new Bounds(new Vector3(0f, -100f, 0f), Vector3.zero);
            var center = barrel.Root.position;
            audio.Play(Sfx.Mine);
            AddTrauma(0.65f);
            SpawnCombatFx(center, Hex("FF8A3C"), 0.8f, 9f);
            SpawnAirBurst(center + Vector3.up * 0.4f, Hex("FFD28A"), 0.7f, 8f);
            SpawnAirBurst(center + Vector3.up * 0.7f, Hex("FF5A2C"), 0.45f, 6f);

            var downed = 0;
            foreach (var enemy in enemies)
            {
                if (!enemy.Alive || !InBlast(center, enemy.Root.position)) continue;
                enemy.Health -= TactiPulseInteractionRules.BlastDamage;
                if (enemy.Health > 0) continue;
                EliminateEnemy(enemy);
                downed++;
            }
            foreach (var turret in turrets)
            {
                if (!turret.Alive || FlatSqr(center, turret.Root.position) > Squared(TactiPulseInteractionRules.BlastRadius)) continue;
                DisableTurret(turret);
                downed++;
            }
            if (downed > 0) Callout(downed > 1 ? $"BOOM  x{downed}" : "BOOM", Hex("FF8A3C"));
            if (InBlast(center, player.position) && !Dashing)
            {
                TakeDamage(TactiPulseInteractionRules.BlastPlayerDamage, true);
                audio.Play(Sfx.PlayerHit);
                impactTimer = 0.4f;
            }
            foreach (var other in barrels)
                if (other.Alive && other.Fuse < 0f && FlatSqr(center, other.Root.position) < Squared(TactiPulseInteractionRules.BlastRadius + 0.4f))
                    other.Fuse = TactiPulseInteractionRules.BlastFuseSeconds;
        }

        private static float Squared(float value) => value * value;

        private bool InBlast(Vector3 center, Vector3 target) =>
            FlatSqr(center, target) < Squared(TactiPulseInteractionRules.BlastRadius) && !TryGetCoverHit(center, target, out _);

        private void UpdateSwitches(bool executing)
        {
            foreach (var control in switches)
            {
                control.Renderer.sortingOrder = DepthOrder(control.Root.position);
                if (control.Gate.Disabled) continue;
                var close = executing && NearSwitch(control);
                control.Ring.startColor = control.Ring.endColor = (close ? TactiPulseTheme.Signal : TactiPulseTheme.Red)
                    .WithAlpha(0.5f + Mathf.PingPong(elapsed, 0.4f));
                var change = Time.deltaTime / TactiPulseInteractionRules.SwitchHoldSeconds;
                control.Progress = Mathf.Clamp01(control.Progress + (close && useHeld ? change : -change));
                if (control.Progress < 1f) continue;
                control.Gate.Disabled = true;
                control.Ring.enabled = false;
                control.Renderer.sprite = PropSprite("ConsoleOff");
                stats.LasersDisabled++;
                Combo(true);
                audio.Play(Sfx.SwitchOff);
                Callout($"LASER OFF  +{TactiPulseScoreRules.LaserDisabled}", TactiPulseTheme.Signal);
            }
        }

        private bool NearSwitch(LaserSwitch control) =>
            FlatSqr(player.position, control.Root.position) < Squared(TactiPulseInteractionRules.SwitchRadius);

        // ----- Moving and shooting -----

        /// <summary>Walk or dash, sliding along walls instead of sticking to them.</summary>
        private void MovePlayer(Vector3 move)
        {
            dashTimer = Mathf.Max(0f, dashTimer - Time.deltaTime);
            detourTimer -= Time.deltaTime;
            if (detourTimer <= 0f) detourSide = 0;
            if (dashPressed && dashCooldown <= 0f)
            {
                dashDirection = move.sqrMagnitude > 0.01f ? move.normalized : player.forward;
                dashTimer = TactiPulseInteractionRules.DashSeconds;
                dashCooldown = TactiPulseInteractionRules.DashCooldown;
                audio.Play(Sfx.Dash);
                AddTrauma(0.1f);
                for (var i = 0; i < 5; i++) StepDust(player.position);
            }
            var travel = Dashing ? dashDirection * TactiPulseInteractionRules.DashSpeed : move * TactiPulseArenaConfig.PlayerMoveSpeed;
            travel *= Time.deltaTime;
            // Short steps, so a dash never jumps through thin cover.
            var steps = Mathf.Max(1, Mathf.CeilToInt(travel.magnitude / 0.12f));
            for (var i = 0; i < steps; i++)
            {
                var step = travel / steps;
                if (TryStep(step)) continue;
                if (!Dashing && TryDetour(step)) continue;
                if (!TryStep(new Vector3(step.x, 0f, 0f)) && !TryStep(new Vector3(0f, 0f, step.z))) break;
            }
        }

        /// <summary>
        /// Walk around an obstacle: take the smallest turn that is free, and keep to the same side
        /// until the way ahead has been clear for a moment.
        /// </summary>
        private bool TryDetour(Vector3 step)
        {
            if (steerInput.y <= 0f) return false;
            var start = player.position;
            if (detourSide == 0) detourSide = ShorterSide(step);
            detourTimer = DetourSeconds;
            for (var side = 0; side < 2; side++)
            {
                for (var turn = 25f; turn <= 125f; turn += 20f)
                    if (TryStep(Quaternion.Euler(0f, turn * detourSide, 0f) * step) && FlatSqr(start, player.position) > 1e-7f) return true;
                detourSide = -detourSide;
            }
            return false;
        }

        /// <summary>Look along both sides of the obstacle and pick the one that opens up first.</summary>
        private int ShorterSide(Vector3 step)
        {
            var ahead = step.normalized;
            var right = new Vector3(ahead.z, 0f, -ahead.x);
            for (var offset = 0.2f; offset < 4f; offset += 0.2f)
            {
                var front = player.position + ahead * 0.5f;
                if (OnFloor(front + right * offset) && !Blocked(front + right * offset)) return 1;
                if (OnFloor(front - right * offset) && !Blocked(front - right * offset)) return -1;
            }
            return 1;
        }

        private static bool OnFloor(Vector3 point) => ClampToFloor(point) == new Vector3(point.x, 0f, point.z);

        private bool TryStep(Vector3 step)
        {
            if (step.sqrMagnitude < 1e-8f) return false;
            var candidate = player.position + step;
            // Keep the whole character silhouette inside the arena floor, not just its feet.
            candidate.x = Mathf.Clamp(candidate.x, TactiPulseArenaConfig.PlayerMinX, TactiPulseArenaConfig.PlayerMaxX);
            candidate.z = Mathf.Clamp(candidate.z, TactiPulseArenaConfig.PlayerMinZ, TactiPulseArenaConfig.PlayerMaxZ);
            // Allow escaping when sliding cover moves onto the operative.
            if (Blocked(candidate) && !Blocked(player.position) || CrowdedByUnit(candidate, player)) return false;
            player.position = candidate;
            return true;
        }

        private void FireWeapon()
        {
            if (!fireHeld || fireLocked || shotCooldown > 0f || ammo.Reloading) return;
            shotCooldown = TactiPulseArenaConfig.PlayerShotCooldown;
            if (!ammo.TryFire())
            {
                if (ammo.StartReload()) audio.Play(Sfx.Reload);
                else
                {
                    shotCooldown = 0.35f;
                    audio.Play(Sfx.DryFire);
                }
                return;
            }
            reticleKick = 1f;
            // Start the shot at the body when a wall is right in front, so it never passes through.
            var muzzle = weapon.position + player.forward * (MuzzleReach - 0.1f);
            playerCharacter.Fire();
            SpawnPulse(TryGetCoverHit(player.position, muzzle, out _) ? weapon.position : muzzle, player.forward, true);
            audio.Play(Sfx.Shot);
            if (ammo.Loaded == 0 && ammo.StartReload()) audio.Play(Sfx.Reload);
        }

        /// <summary>Reward a hostile shot that came close and missed.</summary>
        private void CheckCloseCall(Pulse pulse)
        {
            if (pulse.Passed) return;
            var distance = Mathf.Sqrt(FlatSqr(pulse.Root.position, player.position));
            if (distance < pulse.Closest)
            {
                pulse.Closest = distance;
                return;
            }
            if (pulse.Closest > TactiPulseInteractionRules.CloseCallRadius || distance < pulse.Closest + 0.25f) return;
            pulse.Passed = true;
            stats.RegisterCloseCall();
            Combo(false, true);
            audio.Play(Sfx.CloseCall);
            Callout("CLOSE CALL", TactiPulseTheme.Signal);
        }

        // ----- Route drawing (Preview) -----

        private void DrawRoute()
        {
            fireLocked = fireHeld;
            if (usingPad)
            {
                if (parryPressed) route.Clear();
                if (moveInput == Vector2.zero) return;
                if (route.Points.Count == 0)
                {
                    routeCursor = Map.Spawn;
                    route.Begin(Map.Spawn);
                }
                routeCursor = ClampToFloor(routeCursor + ScreenToFloor(moveInput) * (RouteCursorSpeed * Time.deltaTime));
                route.DrawTo(routeCursor, Map.ExtractionTrigger, Blocked);
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null || !MouseOnFloor(out var point)) return;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                routeStroke = true;
                route.Begin(Map.Spawn);
            }
            if (!mouse.leftButton.isPressed) routeStroke = false;
            if (routeStroke) route.DrawTo(ClampToFloor(point), Map.ExtractionTrigger, Blocked);
        }

        private static Vector3 ClampToFloor(Vector3 point) => new(
            Mathf.Clamp(point.x, TactiPulseArenaConfig.PlayerMinX, TactiPulseArenaConfig.PlayerMaxX), 0f,
            Mathf.Clamp(point.z, TactiPulseArenaConfig.PlayerMinZ, TactiPulseArenaConfig.PlayerMaxZ));

        /// <summary>Bright while drawing, then fades early in Execute: the route has to be remembered.</summary>
        private void UpdateRouteLine()
        {
            var alpha = runClock.Phase == RunPhase.Preview ? 1f
                : runClock.Phase == RunPhase.Execute ? 1f - runClock.ExecuteElapsed / RouteFadeSeconds : 0f;
            routeLine.enabled = alpha > 0f && route.Started;
            if (!routeLine.enabled) return;
            routeLine.widthMultiplier = 0.11f;
            routeLine.startColor = TactiPulseTheme.Signal.WithAlpha(alpha);
            routeLine.endColor = (route.ReachesExit ? TactiPulseTheme.Signal : TactiPulseTheme.Gold).WithAlpha(alpha);
            if (routeLine.positionCount == route.Points.Count) return;
            routeLine.positionCount = route.Points.Count;
            for (var i = 0; i < route.Points.Count; i++) routeLine.SetPosition(i, route.Points[i] + Vector3.up * 0.12f);
        }

        // ----- HUD -----

        private void DrawInteractionHud(float width, float height, float scale)
        {
            var preview = runClock.Phase == RunPhase.Preview;
            foreach (var pickup in pickups)
            {
                if (pickup.Taken) continue;
                var wanted = pickup.Kind == PickupKind.Ammo ? ammo.Low : pickup.Kind == PickupKind.Medkit && health < 50f;
                if (!preview && !wanted) continue;
                var label = pickup.Kind == PickupKind.Ammo ? "AMMO" : pickup.Kind == PickupKind.Medkit ? "HEALTH" : "BONUS";
                DrawWorldLabel(pickup.Root, 1.35f, label, PickupColor(pickup.Kind), width, height, scale);
            }
            if (!preview)
                foreach (var enemy in enemies)
                    if (enemy.Alive && enemy.AlertTimer > 0f)
                        DrawWorldLabel(enemy.Root, 3f, "!", TactiPulseTheme.Gold, width, height, scale);
            foreach (var control in switches)
            {
                if (control.Gate.Disabled) continue;
                var close = !preview && NearSwitch(control);
                if (preview) DrawWorldLabel(control.Root, 1.7f, "LASER SWITCH", Hex("FF6B62"), width, height, scale);
                else if (close)
                    DrawWorldLabel(control.Root, 1.7f, control.Progress > 0f ? $"TURNING OFF {control.Progress * 100f:0}%"
                        : $"HOLD {KeyHint("E", "Y")}  LASER OFF", TactiPulseTheme.Signal, width, height, scale);
            }
            if (preview) return;

            // Ammo beside the energy panel.
            var rect = new Rect(212f, height - 108f, 170f, 70f);
            DrawPanel(rect, ammo.Empty || ammo.Low ? Red : TactiPulseTheme.Gold,
                ammo.Reloading ? "RELOADING" : ammo.Empty ? "NO AMMO" : $"AMMO  {ammo.Loaded} / {ammo.Reserve}");
            var pip = (rect.width - 100f) / AmmoClip.MagazineSize;
            for (var i = 0; i < AmmoClip.MagazineSize; i++)
                DrawRect(new Rect(rect.x + 86f + i * pip, rect.y + 13f, pip - 2f, 10f),
                    TactiPulseTheme.Bone.WithAlpha(i < (ammo.Reloading ? ammo.ReloadProgress * AmmoClip.MagazineSize : ammo.Loaded) ? 0.95f : 0.16f));

            // Dash charge under the energy panel's accent.
            var ready = 1f - dashCooldown / TactiPulseInteractionRules.DashCooldown;
            DrawRect(new Rect(32f, height - 35f, 170f, 4f), TactiPulseTheme.Bone.WithAlpha(0.15f));
            DrawRect(new Rect(32f, height - 35f, 170f * ready, 4f), ready >= 1f ? TactiPulseTheme.Signal : TactiPulseTheme.Ash);
        }
    }
}
