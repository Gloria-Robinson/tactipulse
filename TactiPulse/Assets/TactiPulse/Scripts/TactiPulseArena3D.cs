using System.Collections.Generic;
using TactiPulse.Combat;
using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TactiPulse
{
    /// <summary>
    /// Playable arena seen from a fixed angled camera over pre-rendered 3D arena art.
    /// The Behance reference remains the visual language for the helmet HUD.
    /// </summary>
    public sealed partial class TactiPulseArena3D : MonoBehaviour
    {
        private static readonly Color Ink = TactiPulseTheme.Ink;
        private static readonly Color Mint = TactiPulseTheme.Mint;
        private static readonly Color Cyan = TactiPulseTheme.Cyan;
        private static readonly Color Red = TactiPulseTheme.Red;
        private static readonly Color Lime = TactiPulseTheme.Lime;
        private static readonly Color White = TactiPulseTheme.White;
        private static readonly Color Metal = TactiPulseTheme.Metal;

        private readonly List<Enemy> enemies = new();
        private readonly List<Pulse> pulses = new();
        private readonly List<CombatFx> combatFx = new();
        private readonly List<GroundMarker> groundMarkers = new();
        private readonly List<Bounds> coverBounds = new();
        private readonly List<Bounds> hazardBounds = new();

        private Camera arenaCamera;
        private Transform player;
        private const float OperativeScale = 1.2f;
        private const float HostileScale = 1.2f;
        private Transform weapon;
        private Vector3 weaponRestPosition;
        private Material floorMaterial;
        private Material wallMaterial;
        private Material coverMaterial;
        private Material playerMaterial;
        private Material enemyMaterial;
        private Material mintMaterial;
        private Material redMaterial;
        private Material limeMaterial;
        private const float CameraDistance = 40f;
        private const float OverviewSize = 6.7f;
        private const float OverviewRaise = 0.45f;
        private const float ArenaHalfWidth = 10.6f;
        private const float FollowSize = 5.9f;
        private const float FollowHalfWidth = 10.5f;     // Keeps the spawn and the exit on screen together.
        private const float FollowAcross = 0.25f;
        private const float FollowUp = 0.6f;
        private const float SoldierHeight = 2.6f;

        private static readonly Quaternion ViewRotation =
            Quaternion.Euler(TactiPulseArenaConfig.CameraPitch, TactiPulseArenaConfig.CameraYaw, 0f);
        private static readonly Vector3 ViewForward = ViewRotation * Vector3.forward;
        private static readonly Vector3 ViewRight = ViewRotation * Vector3.right;
        private static readonly Vector3 ViewUp = ViewRotation * Vector3.up;

        private Material deckMaterial;
        private Transform extractionDevice;
        private Light keyLight;
        private Texture2D pixel;
        private TactiPulseHud hud;
        private GUIStyle titleStyle;
        private GUIStyle microStyle;
        private GUIStyle numberStyle;
        private float health = 100f;
        private float shotCooldown;
        private float impactTimer;
        private float reticleKick;
        private float hitMarkerTimer;
        private float elapsed;
        private bool missionComplete;
        private readonly TactiPulseRunClock runClock = new(0f, 0f);

        private sealed class Enemy
        {
            public Transform Root;
            public Renderer[] Renderers;
            public TactiPulseCharacter Character;
            public float AlertTimer;        // Shows the "!" when it first sees the operative.
            public bool SeesPlayer;
            public Vector3 Anchor;
            public Vector3[] PatrolPoints;
            public int PatrolIndex;
            public float MoveSpeed;
            public float FireTimer;
            public int Health = 3;
            public bool Alive = true;
            public LineRenderer TargetLine;
            public LineRenderer PatrolPreview;
            public int ShotCount;
        }

        private sealed class Pulse
        {
            public Transform Root;
            public Vector3 Velocity;
            public float Life;
            public bool Friendly;
            public bool Parryable;
            public float Closest = 99f;     // Nearest it has been to the player, for close calls.
            public bool Passed;
        }

        private sealed class CombatFx
        {
            public Transform Root;
            public Renderer Renderer;
            public float Life;
            public float MaxLife;
            public float Growth;
            public Color Color;
        }

        private sealed class GroundMarker
        {
            public Transform Owner;
            public Transform Root;
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.antiAliasing = 4;
            BuildMaterials();
            BuildCamera();
            InitializeFx();
            BuildLighting();
            BuildArena();
            BuildPlayer();
            InitializeBooth();
            ApplyMap();
            LoadStage(0);
            StartScreenshotModeIfRequested();
        }

#if UNITY_EDITOR
        /// <summary>
        /// Saving a script during Play reloads the code and empties this object. Awake does not run
        /// again, so start the scene over instead of filling the Console with errors.
        /// </summary>
        private void OnEnable()
        {
            if (audio != null) return;
            enabled = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
#endif

        private void Update()
        {
            elapsed += Time.deltaTime;
            shotCooldown = Mathf.Max(0f, shotCooldown - Time.deltaTime);
            impactTimer = Mathf.Max(0f, impactTimer - Time.deltaTime);
            reticleKick = Mathf.MoveTowards(reticleKick, 0f, Time.deltaTime * 5.8f);
            hitMarkerTimer = Mathf.Max(0f, hitMarkerTimer - Time.deltaTime);
            ReadControls();
            UpdateBoothInput();
            UpdateFx();
            UpdateReactions();
            if (!onWelcome && !runRecorded)
            {
                runClock.Tick(Time.deltaTime, missionComplete, health <= 0f);
                if (runClock.Phase == RunPhase.Results)
                {
                    if (runClock.Outcome == RunOutcome.Extracted) OnArenaCleared();
                    RecordArenaResult();
                    if (runRecorded) OnRunEnded();
                    else LoadStage(stageIndex + 1);
                }
            }
            UpdateObstacles();
            UpdateInteractions();
            if (runClock.Phase == RunPhase.Execute)
            {
                UpdatePlayer();
                UpdateEnemies();
                UpdatePulses();
            }
            UpdatePreviewOverlay();
            UpdateGroundMarkers();
            UpdateCharacters();
            UpdateCombatFx();
            UpdateCamera();
        }

        private void BuildMaterials()
        {
            floorMaterial = MakeMaterial("Deck", TactiPulseTheme.Deck, 0.1f);
            wallMaterial = MakeMaterial("Astra Walls", TactiPulseTheme.Wall, 0.18f);
            // Lighter armor values keep the physical blockers readable over the
            // dark baked arena deck at every output resolution.
            coverMaterial = MakeLitMaterial("Armor Graphite", TactiPulseTheme.Armor, 0.64f, 0.56f);
            playerMaterial = MakeTexturedLitMaterial("Operative Armor",
                Resources.Load<Texture2D>("Characters/Textures/T_Superhero_Male_Light"), TactiPulseTheme.OperativeTint, 0.24f, 0.4f);
            enemyMaterial = MakeLitMaterial("Hostile Carapace", TactiPulseTheme.HostileCarapace, 0.12f, 0.34f);
            mintMaterial = MakeMaterial("Mint Signal", Cyan, 0.8f);
            redMaterial = MakeMaterial("Critical Signal", Red, 0.9f);
            limeMaterial = MakeMaterial("Objective Signal", Lime, 0.9f);
        }

        private Material MakeMaterial(string label, Color color, float emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ??
                         Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = label, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            return material;
        }

        private Material MakeLitMaterial(string label, Color color, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = label, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        private Material MakeTexturedLitMaterial(string label, Texture2D texture, Color tint, float metallic, float smoothness)
        {
            var material = MakeLitMaterial(label, tint, metallic, smoothness);
            if (texture == null) return material;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            return material;
        }

        private void BuildCamera()
        {
            arenaCamera = Camera.main;
            if (arenaCamera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                arenaCamera = cameraObject.AddComponent<Camera>();
            }
            // Without a listener Unity plays nothing at all, neither music nor effects.
            if (FindAnyObjectByType<AudioListener>() == null) arenaCamera.gameObject.AddComponent<AudioListener>();
            arenaCamera.orthographic = true;
            arenaCamera.orthographicSize = OverviewSize;
            arenaCamera.nearClipPlane = 0.1f;
            arenaCamera.farClipPlane = 120f;
            arenaCamera.clearFlags = CameraClearFlags.SolidColor;
            arenaCamera.backgroundColor = Ink;
            arenaCamera.allowDynamicResolution = false;
            arenaCamera.allowMSAA = true;
            arenaCamera.transform.rotation = ViewRotation;
            arenaCamera.transform.position = -ViewForward * CameraDistance;
        }

        private void BuildLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("71998D");
            RenderSettings.ambientEquatorColor = Hex("1B302B");
            RenderSettings.ambientGroundColor = Hex("07110E");
            RenderSettings.ambientIntensity = 0.78f;

            var keyObject = new GameObject("Operative Key Light");
            keyObject.transform.SetParent(transform, false);
            keyObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            var key = keyObject.AddComponent<Light>();
            keyLight = key;
            key.type = LightType.Directional;
            key.color = Hex("B9F5E2");
            key.intensity = 1.65f;
            key.shadows = LightShadows.Soft;

            var rimObject = new GameObject("Hostile Rim Light");
            rimObject.transform.SetParent(transform, false);
            rimObject.transform.rotation = Quaternion.Euler(62f, 145f, 0f);
            var rim = rimObject.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = Hex("FF555E");
            rim.intensity = 0.62f;
            rim.shadows = LightShadows.None;
        }

        private void BuildArena()
        {
            // The arena picture stands behind everything, square to the camera. The camera is
            // orthographic, so the picture lines up with world positions wherever the view moves.
            var deck = GameObject.CreatePrimitive(PrimitiveType.Quad);
            deck.name = "Arena Picture";
            deck.transform.SetParent(transform, false);
            deck.transform.rotation = ViewRotation;
            deck.transform.position = ViewForward * 30f + ViewUp * TactiPulseArenaConfig.ArtRaise;
            deck.transform.localScale = new Vector3(TactiPulseArenaConfig.ArtWidth, TactiPulseArenaConfig.ArtHeight, 1f);
            var deckRenderer = deck.GetComponent<Renderer>();
            deckMaterial = MakeTexturedMaterial("Arena Picture", null);    // ApplyMap assigns the art.
            deckMaterial.renderQueue = 1000;                               // Before the occluders.
            deckRenderer.sharedMaterial = deckMaterial;
            var deckCollider = deck.GetComponent<Collider>();
            if (deckCollider != null) Destroy(deckCollider);

            BuildExtractionDevice(TactiPulseArenaConfig.ExtractionPosition);
        }

        private void BuildExtractionDevice(Vector3 center)
        {
            extractionDevice = CreateGameplaySprite("Extraction Core Assembly", Resources.Load<Texture2D>("Art/Gameplay/ExtractionCore"),
                center + Vector3.up * 0.12f, 0.78f, 8);
        }

        private Transform CreateGameplaySprite(string label, Texture2D texture, Vector3 position, float scale,
            int sortingOrder)
        {
            if (texture == null) return null;
            var spriteObject = new GameObject(label);
            spriteObject.transform.SetParent(transform, false);
            spriteObject.transform.position = position;
            spriteObject.transform.localScale = Vector3.one * scale;
            // Environment decals lie on the deck.  Keeping them out of the
            // character billboard system prevents their lower halves from
            // intersecting and disappearing below the arena plane.
            spriteObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 512f, 0u, SpriteMeshType.FullRect);
            renderer.sortingOrder = sortingOrder;
            return spriteObject.transform;
        }

        private void AddCoverBlock(string label, Vector3 center, Vector3 size)
        {
            coverBounds.Add(new Bounds(new Vector3(center.x, 0.5f, center.z),
                new Vector3(size.x, 2.4f, size.z)));
        }

        private Material MakeTexturedMaterial(string label, Texture2D texture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            var material = new Material(shader) { name = label, color = Color.white };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            return material;
        }

        private GameObject SpawnModel(GameObject prefab, string label, Vector3 position, Quaternion rotation,
            Vector3 targetSize, Material material)
        {
            if (prefab == null) return null;
            var instance = Instantiate(prefab, position, rotation, transform);
            instance.name = label;
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return instance;
            foreach (var renderer in renderers)
            {
                var slots = Mathf.Max(1, renderer.sharedMaterials.Length);
                var materials = new Material[slots];
                for (var i = 0; i < slots; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
            }
            var bounds = CombinedBounds(renderers);
            var size = bounds.size;
            var scale = Mathf.Min(targetSize.x / Mathf.Max(0.01f, size.x),
                targetSize.z / Mathf.Max(0.01f, size.z));
            if (targetSize.y > 0.01f) scale = Mathf.Min(scale, targetSize.y / Mathf.Max(0.01f, size.y));
            instance.transform.localScale *= scale;
            return instance;
        }

        private static Bounds CombinedBounds(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private void BuildPlayer()
        {
            var root = new GameObject("TactiPulse Operative");
            root.transform.SetParent(transform);
            root.transform.position = TactiPulseArenaConfig.PlayerSpawn;
            player = root.transform;
            playerCharacter = new TactiPulseCharacter(root.transform, "Operative_Sheet", OperativeScale);
            dashTrail = root.AddComponent<TrailRenderer>();
            dashTrail.time = 0.22f;
            dashTrail.startWidth = 0.5f;
            dashTrail.endWidth = 0f;
            dashTrail.material = MakeLineMaterial(TactiPulseTheme.Signal);
            dashTrail.startColor = TactiPulseTheme.Signal.WithAlpha(0.7f);
            dashTrail.endColor = TactiPulseTheme.Signal.WithAlpha(0f);
            dashTrail.emitting = false;
            var muzzle = new GameObject("Operative Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, GunHeight, 0.1f);      // On the aim line, so shots land where the reticle points.
            weapon = muzzle.transform;
            weaponRestPosition = weapon.localPosition;
        }

        private void UpdatePlayer()
        {
            var move = WalkDirection();
            walk = Vector3.MoveTowards(walk, move, WalkResponse * Time.deltaTime);
            MovePlayer(walk);

            // The red projection is a damaging field, not solid cover.  Suit
            // energy drains continuously for as long as the operative remains
            // anywhere inside its visible boundary.
            if (InsideHazard(player.position))
            {
                TakeDamage(TactiPulseArenaConfig.HazardEnergyPerSecond * Time.deltaTime, false);
                impactTimer = Mathf.Max(impactTimer, 0.055f);
            }

            var aim = move.sqrMagnitude > 0.01f ? move : player.forward;
            TryParry();
            if (usingPad)
            {
                if (aimStick != Vector2.zero) aim = ScreenToFloor(aimStick).normalized;
            }
            else if ((move.sqrMagnitude < 0.01f || mouseAimTimer > 0f || steerInput != Vector2.zero) && MouseAtHeight(AimHeight, out var point))
            {
                // The mouse aims even while running; keyboard-only players aim where they walk.
                var direction = point - player.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.05f) aim = direction.normalized;
            }
            if (aim.sqrMagnitude > 0.01f) player.rotation = Quaternion.LookRotation(aim, Vector3.up);
            if (weapon != null)
            {
                var recoil = Mathf.Sin(reticleKick * Mathf.PI) * 0.2f;
                weapon.localPosition = weaponRestPosition + Vector3.back * recoil;
                weapon.localRotation = Quaternion.Euler(-reticleKick * 8f, 0f, 0f);
            }

            FireWeapon();

            if ((player.position - Map.ExtractionTrigger).sqrMagnitude <
                TactiPulseArenaConfig.ExtractionTriggerRadiusSquared && ActiveEnemyCount == 0)
                missionComplete = true;
        }

        private bool Blocked(Vector3 point)
        {
            return TactiPulseCombatRules.Overlaps(coverBounds, point, TactiPulseArenaConfig.UnitRadius, 0.5f);
        }

        /// <summary>Keep a soldier's body on the deck, not just the pivot.</summary>
        private static Vector3 ClampUnitToFloor(Vector3 point) => new(
            Mathf.Clamp(point.x, TactiPulseArenaConfig.UnitMinX, TactiPulseArenaConfig.UnitMaxX), 0f,
            Mathf.Clamp(point.z, TactiPulseArenaConfig.UnitMinZ, TactiPulseArenaConfig.UnitMaxZ));

        private static bool UnitOnFloor(Vector3 point) =>
            point.x >= TactiPulseArenaConfig.UnitMinX && point.x <= TactiPulseArenaConfig.UnitMaxX &&
            point.z >= TactiPulseArenaConfig.UnitMinZ && point.z <= TactiPulseArenaConfig.UnitMaxZ;

        private bool InsideHazard(Vector3 point)
        {
            return TactiPulseCombatRules.Contains(hazardBounds, point, 0.5f);
        }

        private bool TryGetCoverHit(Vector3 from, Vector3 to, out Vector3 hitPoint)
        {
            return TactiPulseCombatRules.TryGetFirstHit(coverBounds, from, to, out hitPoint);
        }

        private void UpdateEnemies()
        {
            foreach (var enemy in enemies)
            {
                if (!enemy.Alive) continue;

                // Patrol between authored arena-safe points.  This produces
                // unmistakable movement while preventing enemies from walking
                // through the same cover volumes that stop bullets.
                if (enemy.PatrolPoints != null && enemy.PatrolPoints.Length > 1)
                {
                    var patrolTarget = enemy.PatrolPoints[enemy.PatrolIndex];
                    var next = ClampUnitToFloor(Vector3.MoveTowards(enemy.Root.position, patrolTarget, enemy.MoveSpeed * Time.deltaTime));
                    var patrolDirection = next - enemy.Root.position;
                    if (!Blocked(next) && !CrowdedByUnit(next, enemy.Root))
                    {
                        enemy.Root.position = next;
                        if (patrolDirection.sqrMagnitude > 0.0001f)
                            enemy.Root.rotation = Quaternion.LookRotation(patrolDirection.normalized, Vector3.up);
                    }
                    else enemy.PatrolIndex = (enemy.PatrolIndex + 1) % enemy.PatrolPoints.Length;
                    if ((enemy.Root.position - patrolTarget).sqrMagnitude < 0.08f)
                        enemy.PatrolIndex = (enemy.PatrolIndex + 1) % enemy.PatrolPoints.Length;
                }

                var toPlayer = player.position - enemy.Root.position;
                toPlayer.y = 0f;
                var clearShot = !TryGetCoverHit(enemy.Root.position, player.position, out var coverHit);
                if (clearShot && !enemy.SeesPlayer) enemy.AlertTimer = 0.7f;
                enemy.SeesPlayer = clearShot;
                if (enemy.TargetLine != null)
                {
                    enemy.TargetLine.enabled = true;
                    enemy.TargetLine.SetPosition(0, enemy.Root.position + Vector3.up * 0.09f);
                    enemy.TargetLine.SetPosition(1, (clearShot ? player.position : coverHit) + Vector3.up * 0.09f);
                    var warning = 0.12f + Mathf.PingPong(elapsed * 0.16f, 0.08f);
                    enemy.TargetLine.startColor = Red.WithAlpha(clearShot ? warning : warning * 0.35f);
                    enemy.TargetLine.endColor = Red.WithAlpha(0.015f);
                }
                if (clearShot && toPlayer.sqrMagnitude > 0.05f)
                    enemy.Root.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                enemy.FireTimer -= Time.deltaTime;
                if (enemy.FireTimer > 0f || toPlayer.sqrMagnitude < 0.01f || !clearShot) continue;
                enemy.FireTimer = Stage.EnemyFireInterval * profile.FireIntervalScale + Random.Range(0f, 0.5f);
                enemy.ShotCount++;
                var parryable = Stage.ParryEveryNthShot > 0 && enemy.ShotCount % Stage.ParryEveryNthShot == 0;
                enemy.Character.Fire();
                SpawnPulse(enemy.Root.position + Vector3.up * GunHeight + toPlayer.normalized * Mathf.Min(MuzzleReach, toPlayer.magnitude * 0.5f), toPlayer.normalized,
                    false, parryable, Stage.EnemyProjectileSpeed * profile.ProjectileSpeedScale);
            }
        }

        private void SpawnPulse(Vector3 origin, Vector3 direction, bool friendly, bool parryable = false, float speed = 0f)
        {
            // Keep combat VFX compact and readable from the tactical camera.  The
            // reference uses narrow, fast bolts with a pin-point muzzle flash,
            // not a screen-spanning beam or expanding energy sphere.
            var projectileColor = friendly ? Hex("FFF1C2") : parryable ? Cyan : Hex("FF493D");
            var pulse = CreatePrimitive(PrimitiveType.Cube, friendly ? "Operative Pulse" : "Hostile Pulse", transform,
                // Parryable shots are larger as well as cyan, so colour is never the only signal.
                origin, parryable ? new Vector3(0.09f, 0.09f, 0.32f) : new Vector3(0.035f, 0.035f, friendly ? 0.24f : 0.2f),
                MakeMaterial(friendly ? "Operative Tracer" : "Hostile Tracer", projectileColor, 2.1f));
            pulse.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            var trail = pulse.AddComponent<TrailRenderer>();
            trail.time = friendly ? 0.085f : 0.12f;
            trail.startWidth = friendly ? 0.045f : 0.055f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.025f;
            trail.material = MakeLineMaterial(projectileColor);
            trail.startColor = projectileColor.WithAlpha(0.95f);
            trail.endColor = projectileColor.WithAlpha(0f);
            SpawnAirBurst(origin, friendly ? Hex("FFD084") : Hex("FF6A3D"), friendly ? 0.075f : 0.085f, 0.35f);
            if (!friendly) audio.Play(Sfx.EnemyShot, parryable ? 1.3f : 0.8f);
            pulses.Add(new Pulse { Root = pulse.transform, Velocity = direction * (speed > 0f ? speed : friendly ? 16f : 10f),
                Life = 1.6f, Friendly = friendly, Parryable = parryable });
        }

        private void UpdatePulses()
        {
            for (var i = pulses.Count - 1; i >= 0; i--)
            {
                var pulse = pulses[i];
                pulse.Life -= Time.deltaTime;
                var previousPosition = pulse.Root.position;
                var nextPosition = previousPosition + pulse.Velocity * Time.deltaTime;
                var coverBlocked = TryGetCoverHit(previousPosition, nextPosition, out var coverHit);
                pulse.Root.position = coverBlocked ? coverHit : nextPosition;
                // Turrets are solid, so friendly shots stop at their surface and damage them there.
                if (pulse.Friendly && TryHitTurret(pulse.Root.position) || TryHitBarrel(pulse.Root.position))
                {
                    SpawnAirBurst(pulse.Root.position, Hex("FFF2D0"), 0.18f, 3.8f);
                    Destroy(pulse.Root.gameObject);
                    pulses.RemoveAt(i);
                    continue;
                }
                var remove = pulse.Life <= 0f || Mathf.Abs(pulse.Root.position.x) > 10f || Mathf.Abs(pulse.Root.position.z) > 7f;
                if (coverBlocked)
                {
                    SpawnAirBurst(coverHit + Vector3.up * 0.48f, pulse.Friendly ? Cyan : Hex("FF493D"), 0.2f, 3.4f);
                    SpawnCombatFx(coverHit, pulse.Friendly ? Cyan : Red, 0.14f, 2.5f);
                    remove = true;
                }
                if (!remove && pulse.Friendly)
                {
                    foreach (var enemy in enemies)
                    {
                        if (!enemy.Alive || FlatSqr(enemy.Root.position, pulse.Root.position) > TactiPulseArenaConfig.HostileHitRadiusSquared) continue;
                        enemy.Health--;
                        hitMarkerTimer = 0.24f;
                        HitEnemy(enemy, pulse.Velocity);
                        audio.Play(enemy.Health <= 0 ? Sfx.Kill : Sfx.HitMarker);
                        if (enemy.Health <= 0)
                        {
                            EliminateEnemy(enemy);
                        }
                        else
                        {
                            Combo(false);
                            SpawnAirBurst(pulse.Root.position + Vector3.up * 0.15f, Red, 0.075f, 0.55f);
                        }
                        SpawnAirBurst(pulse.Root.position, Hex("FFF2D0"), 0.18f, 3.8f);
                        remove = true;
                        break;
                    }
                }
                else if (!remove && !Dashing && (player.position + Vector3.up - pulse.Root.position).sqrMagnitude < 0.65f)
                {
                    TakeDamage(TactiPulseArenaConfig.HostileProjectileDamage, true);
                    audio.Play(Sfx.PlayerHit);
                    AddTrauma(0.35f);
                    impactTimer = 0.3f;
                    SpawnAirBurst(player.position + Vector3.up * 0.42f, Red, 0.075f, 0.5f);
                    remove = true;
                }
                if (!remove)
                {
                    if (!pulse.Friendly) CheckCloseCall(pulse);
                    continue;
                }
                Destroy(pulse.Root.gameObject);
                pulses.RemoveAt(i);
            }
        }

        private void UpdateCamera()
        {
            if (arenaCamera == null || player == null) return;
            // Preview shows the whole arena; Execute moves in and follows the operative.
            var overview = onWelcome || runRecorded && !Celebrating && !OperativeFalling || runClock.Phase == RunPhase.Preview;
            var aspect = Mathf.Max(0.5f, arenaCamera.aspect);
            var wide = Mathf.Max(OverviewSize, ArenaHalfWidth / aspect);
            var size = overview ? wide : Celebrating ? 2.9f : Mathf.Min(wide, Mathf.Max(FollowSize, FollowHalfWidth / aspect));
            var focus = ViewUp * OverviewRaise;
            if (!overview)
            {
                var roomX = Mathf.Max(0f, TactiPulseArenaConfig.ArtWidth * 0.5f - size * aspect);
                var roomY = Mathf.Max(0f, TactiPulseArenaConfig.ArtHeight * 0.5f - size);
                var x = Vector3.Dot(player.position, ViewRight) * (Celebrating ? 1f : FollowAcross);
                var y = Vector3.Dot(player.position, ViewUp) * (Celebrating ? 1f : FollowUp) + (Celebrating ? 0.7f : 0.3f);
                if (!Celebrating) y = KeepFightInView(y, size, aspect);
                x = Mathf.Clamp(x, -roomX, roomX);
                y = Mathf.Clamp(y, TactiPulseArenaConfig.ArtRaise - roomY, TactiPulseArenaConfig.ArtRaise + roomY);
                focus = ViewRight * x + ViewUp * y;
            }
            var ease = reducedEffects ? 1f : 1f - Mathf.Exp(-4f * Time.deltaTime);
            var settled = arenaCamera.transform.position - appliedShake;
            arenaCamera.orthographicSize = Mathf.Lerp(arenaCamera.orthographicSize, size, ease);
            arenaCamera.transform.position = Vector3.Lerp(settled, focus - ViewForward * CameraDistance, ease) + shakeOffset;
            appliedShake = shakeOffset;
        }

        /// <summary>Moves the view up or down so the exit and every living soldier stay on screen, below the timer.</summary>
        private float KeepFightInView(float y, float size, float aspect)
        {
            var exit = Vector3.Dot(extractionDevice.position, ViewUp);
            var feet = Vector3.Dot(player.position, ViewUp);
            var highest = Mathf.Max(exit + 0.9f, feet + SoldierHeight * ViewUp.y);
            var lowest = Mathf.Min(exit - 0.4f, feet);
            foreach (var enemy in enemies)
            {
                if (!enemy.Alive) continue;
                feet = Vector3.Dot(enemy.Root.position, ViewUp);
                highest = Mathf.Max(highest, feet + SoldierHeight * ViewUp.y);
                lowest = Mathf.Min(lowest, feet);
            }
            var canvas = TactiPulseUiScale.VirtualSize(aspect * 1000f, 1000f);
            var timerSpace = TactiPulseHudLayout.TopInset / canvas.y * size * 2f;
            y = Mathf.Max(y, highest + timerSpace - size);
            return Mathf.Min(y, lowest - 0.3f + size);
        }

        private GameObject CreatePrimitive(PrimitiveType type, string label, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            var gameObject = GameObject.CreatePrimitive(type);
            gameObject.name = label;
            gameObject.transform.SetParent(parent, false);
            gameObject.transform.localPosition = localPosition;
            gameObject.transform.localScale = localScale;
            var renderer = gameObject.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            var collider = gameObject.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            return gameObject;
        }

        private GameObject CreateBox(string label, Vector3 position, Vector3 scale, Material material, Quaternion rotation = default)
        {
            if (rotation == default) rotation = Quaternion.identity;
            var box = CreatePrimitive(PrimitiveType.Cube, label, transform, position, scale, material);
            box.transform.rotation = rotation;
            return box;
        }

        private void CreateShadow(Transform owner, float radius)
        {
            var shadowMaterial = MakeMaterial("Soft Shadow", Color.black.WithAlpha(0.5f), 0f);
            var shadow = CreatePrimitive(PrimitiveType.Cylinder, "Contact Shadow", owner,
                new Vector3(0f, 0.035f, 0f), new Vector3(radius, 0.01f, radius), shadowMaterial);
            shadow.transform.SetParent(transform, true);
        }

        private void CreateSignalRing(Transform owner, float radius, Color color)
        {
            var markerRoot = new GameObject($"{owner.name} Ground Marker");
            markerRoot.transform.SetParent(transform, false);
            markerRoot.transform.position = owner.position;
            CreatePrimitive(PrimitiveType.Cylinder, "Contact Shadow", markerRoot.transform,
                new Vector3(0f, 0.03f, 0f), new Vector3(radius * 0.82f, 0.008f, radius * 0.82f),
                MakeMaterial("Soft Shadow", Color.black.WithAlpha(0.5f), 0f));
            CreatePrimitive(PrimitiveType.Cylinder, "Tactical Signal Ring", markerRoot.transform,
                new Vector3(0f, 0.045f, 0f), new Vector3(radius, 0.008f, radius), MakeMaterial("Signal Halo", color.WithAlpha(0.74f), 0.9f));
            CreatePrimitive(PrimitiveType.Cylinder, "Signal Ring Core", markerRoot.transform,
                new Vector3(0f, 0.052f, 0f), new Vector3(radius * 0.72f, 0.009f, radius * 0.72f), MakeMaterial("Signal Core", Ink.WithAlpha(0.78f), 0f));
            groundMarkers.Add(new GroundMarker { Owner = owner, Root = markerRoot.transform });
        }

        private void UpdateGroundMarkers()
        {
            foreach (var marker in groundMarkers)
            {
                if (marker.Owner == null || marker.Root == null) continue;
                marker.Root.gameObject.SetActive(marker.Owner.gameObject.activeInHierarchy);
                marker.Root.position = new Vector3(marker.Owner.position.x, 0f, marker.Owner.position.z);
            }
        }

        private void CreateDirectionChevron(Transform owner, Color color)
        {
            var marker = CreatePrimitive(PrimitiveType.Cube, "Operative Direction Marker", owner,
                new Vector3(0f, 0.065f, 1.02f), new Vector3(0.24f, 0.018f, 0.42f), MakeMaterial("Direction Signal", color, 1f));
            marker.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        }

        private LineRenderer CreatePatrolPreview(string label, Vector3[] route)
        {
            var line = CreateTargetLine(label);
            line.loop = true;
            line.widthMultiplier = 0.04f;
            line.positionCount = route.Length;
            for (var i = 0; i < route.Length; i++) line.SetPosition(i, route[i] + Vector3.up * 0.1f);
            return line;
        }

        /// <summary>Preview reveals patrol routes; they vanish once execution starts.</summary>
        private void UpdatePreviewOverlay()
        {
            var preview = runClock.Phase == RunPhase.Preview;
            var alpha = 0.55f + Mathf.PingPong(elapsed * 1.4f, 0.35f);
            foreach (var enemy in enemies)
            {
                if (enemy.PatrolPreview == null) continue;
                enemy.PatrolPreview.enabled = preview;
                enemy.PatrolPreview.startColor = Mint.WithAlpha(alpha);
                enemy.PatrolPreview.endColor = Mint.WithAlpha(alpha);
                if (!preview && runClock.Phase == RunPhase.Results && enemy.TargetLine != null)
                    enemy.TargetLine.enabled = false;
            }
        }

        private LineRenderer CreateTargetLine(string label)
        {
            var lineObject = new GameObject(label);
            lineObject.transform.SetParent(transform, false);
            var line = lineObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.025f;
            line.numCapVertices = 2;
            line.material = MakeLineMaterial(Color.white);      // The line colours below decide, untinted.
            line.startColor = line.endColor = Red;
            return line;
        }

        private Material MakeLineMaterial(Color color)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            return new Material(shader) { color = color };
        }

        private void SpawnCombatFx(Vector3 position, Color color, float size, float growth)
        {
            var root = CreatePrimitive(PrimitiveType.Cylinder, "Combat Signal Burst", transform,
                new Vector3(position.x, 0.075f, position.z), new Vector3(size, 0.008f, size), MakeMaterial("Combat Burst", color, 1f));
            combatFx.Add(new CombatFx
            {
                Root = root.transform,
                Renderer = root.GetComponent<Renderer>(),
                Life = 0.34f,
                MaxLife = 0.34f,
                Growth = growth,
                Color = color
            });
        }

        private void SpawnAirBurst(Vector3 position, Color color, float size, float growth)
        {
            var root = CreatePrimitive(PrimitiveType.Sphere, "Muzzle And Impact Flash", transform,
                position, Vector3.one * size, MakeMaterial("Hot Projectile Flash", color, 2.8f));
            var light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 0.72f;
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;
            combatFx.Add(new CombatFx
            {
                Root = root.transform,
                Renderer = root.GetComponent<Renderer>(),
                Life = 0.095f,
                MaxLife = 0.095f,
                Growth = growth,
                Color = color
            });
        }

        private void UpdateCombatFx()
        {
            for (var i = combatFx.Count - 1; i >= 0; i--)
            {
                var fx = combatFx[i];
                fx.Life -= Time.deltaTime;
                fx.Root.localScale += new Vector3(fx.Growth, 0f, fx.Growth) * Time.deltaTime;
                if (fx.Renderer != null)
                {
                    var fade = Mathf.Clamp01(fx.Life / fx.MaxLife);
                    fx.Renderer.material.color = fx.Color.WithAlpha(fade * 0.9f);
                }
                if (fx.Life > 0f) continue;
                Destroy(fx.Root.gameObject);
                combatFx.RemoveAt(i);
            }
        }

        private void OnGUI()
        {
            InitializeGui();
            DrawInterface();
            if (Event.current.type == EventType.Layout) padKey = KeyCode.None;
        }

        private void DrawInterface()
        {
            var scale = TactiPulseUiScale.Scale(Screen.width, Screen.height);
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            var width = Screen.width / scale;
            var height = Screen.height / scale;
            // Menu screens own the whole display: no gameplay HUD behind them.
            if (onWelcome || runRecorded)
            {
                if (onWelcome) DrawMenu(width, height);
                else if (Celebrating) DrawCelebration(width, height);
                else if (!OperativeFalling) DrawResultsCard(width, height);
                DrawScreenFx(width, height);
                hud.Transition(width, height, transitionTimer, reducedEffects);
                GUI.matrix = previous;
                return;
            }
            DrawWeather(width, height, 0.75f);
            // Dark bands keep the HUD readable over bright arenas such as snow.
            hud.FadeDown(new Rect(0f, 0f, width, 100f), TactiPulseTheme.Coal.WithAlpha(0.8f));
            hud.FadeUp(new Rect(0f, height - 130f, width, 130f), TactiPulseTheme.Coal.WithAlpha(0.8f));
            DrawFrame(width, height);
            var timer = TactiPulseHudLayout.Timer(width);
            GUI.Label(new Rect(timer.center.x - 140f, timer.y, 280f, timer.height), HudTimerText(), titleStyle);
            DrawStatus(TactiPulseHudLayout.Status(width));
            DrawPanel(TactiPulseHudLayout.Energy(height), health < LowEnergyThreshold ? Red : Mint, $"ENERGY  {health:000}");
            DrawRect(new Rect(118f, height - 95f, 72f, 10f), TactiPulseTheme.Bone.WithAlpha(0.16f));
            DrawRect(new Rect(118f, height - 95f, 72f * health / 100f, 10f), health < LowEnergyThreshold ? Red : Mint);
            if (runClock.Phase != RunPhase.Preview)
            {
                GUI.Label(new Rect(width * 0.5f - 230f, height - 74f, 460f, 18f), ControlsHint(true), microStyle);
                GUI.Label(new Rect(width * 0.5f - 230f, height - 54f, 460f, 18f), ControlsHint(false), microStyle);
            }
            DrawWorldLabel(extractionDevice, 1.1f, "EXIT", ActiveEnemyCount == 0 ? TactiPulseTheme.Gold : TactiPulseTheme.Ash,
                width, height, scale);
            DrawInteractionHud(width, height, scale);
            DrawWorldLabel(player, 2.35f, "OPERATIVE 01", TactiPulseTheme.Signal, width, height, scale);
            for (var i = 0; i < enemies.Count; i++)
                if (enemies[i].Alive) DrawWorldLabel(enemies[i].Root, 2.6f, $"HOSTILE {i + 1:00}", Hex("FF6B62"), width, height, scale);
            DrawAimReticle(width, height, scale);
            if (parryFlashTimer > 0f)
            {
                var flash = Cyan.WithAlpha(parryFlashTimer * 2.2f * FlashScale);
                DrawRect(new Rect(0f, 0f, width, 10f), flash);
                DrawRect(new Rect(0f, height - 10f, width, 10f), flash);
            }
            if (impactTimer > 0f)
            {
                var danger = Red.WithAlpha(impactTimer * 1.8f * FlashScale);
                DrawRect(new Rect(0f, 0f, width, 8f), danger);
                DrawRect(new Rect(0f, height - 8f, width, 8f), danger);
                DrawRect(new Rect(0f, 0f, 8f, height), danger);
                DrawRect(new Rect(width - 8f, 0f, 8f, height), danger);
            }
            DrawPhaseOverlay(width, height);
            DrawReactions(width, height);
            DrawScreenFx(width, height);
            hud.Transition(width, height, transitionTimer, reducedEffects);
            GUI.matrix = previous;
        }

        /// <summary>Arena, score and objective, together in the corner that no soldier can reach.</summary>
        private void DrawStatus(Rect rect)
        {
            var small = new GUIStyle(microStyle) { alignment = TextAnchor.MiddleRight };
            var score = new GUIStyle(numberStyle) { alignment = TextAnchor.MiddleRight };
            var clear = ActiveEnemyCount == 0;
            var objective = new GUIStyle(small) { normal = { textColor = clear ? Lime : Hex("FF6B62") } };
            var place = $"{Map.Name} // ARENA {stageIndex + 1:00}/{TactiPulseArenaStages.All.Length:00} // {Stage.Name}";
            // Dark plate: red and green text disappear on bright art such as snow.
            var plate = small.CalcSize(new GUIContent(place)).x + 18f;
            DrawRect(new Rect(rect.xMax - plate + 8f, rect.y - 2f, plate, rect.height + 2f), TactiPulseTheme.Coal.WithAlpha(0.6f));
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 18f), place, small);
            GUI.Label(new Rect(rect.x, rect.y + 21f, rect.width, 30f),
                $"SCORE {TactiPulseScoreRules.Score(stats, profile.ScoreMultiplier):N0}", score);
            GUI.Label(new Rect(rect.x, rect.y + 54f, rect.width, 18f),
                clear ? "ALL CLEAR // REACH THE EXIT" : $"HOSTILES LEFT {ActiveEnemyCount:00}", objective);
        }

        private string ControlsHint(bool first)
        {
            var parry = Stage.ParryEveryNthShot > 0;
            if (usingPad)
                return first ? "STICKS MOVE + AIM    RT FIRE    X RELOAD" : "A DASH    HOLD Y LASER SWITCH" + (parry ? "    B PARRY CYAN" : "");
            return first ? (mouseSteering ? "HOLD RIGHT CLICK OR W TO RUN TO THE POINTER    CLICK FIRE    R RELOAD"
                    : "WASD MOVE    MOUSE AIM    CLICK FIRE    R RELOAD")
                : "SHIFT DASH    HOLD E LASER SWITCH" + (parry ? "    Q PARRY CYAN" : "");
        }

        private string HudTimerText()
        {
            return runClock.Phase switch
            {
                RunPhase.Preview => $"PREVIEW {runClock.TimeRemaining:0.0}",
                RunPhase.Execute => $"{runClock.TimeRemaining:000.0}",
                _ => runClock.Outcome == RunOutcome.Extracted ? "EXTRACTED" : "RUN OVER"
            };
        }

        private void DrawPhaseOverlay(float width, float height)
        {
            if (runClock.Phase == RunPhase.Preview)
            {
                var line = route.ReachesExit ? $"ROUTE SET  //  FOLLOW IT FOR +{TactiPulseScoreRules.RouteFollowed}"
                    : route.Started ? "KEEP GOING UNTIL YOU REACH THE EXIT"
                    : $"{KeyHint("DRAG THE MOUSE", "USE THE LEFT STICK")} TO DRAW A ROUTE TO THE EXIT";
                DrawPanel(new Rect(width * 0.5f - 230f, height - 108f, 460f, 66f), route.ReachesExit ? TactiPulseTheme.Signal : TactiPulseTheme.Gold, line);
            }
        }

        private void DrawAimReticle(float width, float height, float scale)
        {
            Vector2 mousePosition;
            if (usingPad)
            {
                if (runClock.Phase == RunPhase.Preview) return;
                mousePosition = arenaCamera.WorldToScreenPoint(player.position + Vector3.up * 0.6f + player.forward * 2.8f);
            }
            else if (Mouse.current != null) mousePosition = Mouse.current.position.ReadValue();
            else return;
            var center = new Vector2(mousePosition.x / scale, height - mousePosition.y / scale);
            center.x = Mathf.Clamp(center.x, 24f, width - 24f);
            center.y = Mathf.Clamp(center.y, 76f, height - 112f);

            var breathing = Mathf.Sin(elapsed * 3.1f) * 1.5f;
            var spread = 18f + breathing + reticleKick * 13f;
            var arm = 13f;
            var color = hitMarkerTimer > 0f ? Red : White.WithAlpha(0.9f);
            var thickness = hitMarkerTimer > 0f ? 2.6f : 2f;

            DrawRect(new Rect(center.x - spread - thickness, center.y - arm, thickness, arm * 2f), color);
            DrawRect(new Rect(center.x + spread, center.y - arm, thickness, arm * 2f), color);
            DrawRect(new Rect(center.x - spread, center.y - arm - thickness, 8f, thickness), color);
            DrawRect(new Rect(center.x - spread, center.y + arm, 8f, thickness), color);
            DrawRect(new Rect(center.x + spread - 8f, center.y - arm - thickness, 8f, thickness), color);
            DrawRect(new Rect(center.x + spread - 8f, center.y + arm, 8f, thickness), color);

            DrawRotatedRect(center, new Vector2(8f, 2f), 45f, color);
            DrawRotatedRect(center, new Vector2(8f, 2f), -45f, color);

            if (hitMarkerTimer <= 0f) return;
            var hitSpread = 8f + (1f - hitMarkerTimer / 0.24f) * 5f;
            for (var i = 0; i < 4; i++)
            {
                var angle = 45f + i * 90f;
                var radians = angle * Mathf.Deg2Rad;
                var point = center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * hitSpread;
                DrawRotatedRect(point, new Vector2(9f, 2.4f), angle, Red);
            }
        }

        private void DrawRotatedRect(Vector2 center, Vector2 size, float angle, Color color)
        {
            var previousMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, center);
            DrawRect(new Rect(center.x - size.x * 0.5f, center.y - size.y * 0.5f, size.x, size.y), color);
            GUI.matrix = previousMatrix;
        }

        /// <summary>Name tag above a unit's head. Stays on the screen edge when its owner is out of view.</summary>
        private void DrawWorldLabel(Transform target, float headHeight, string label, Color color, float width, float height, float scale)
        {
            if (target == null || arenaCamera == null) return;
            var screen = arenaCamera.WorldToScreenPoint(target.position + Vector3.up * headHeight);
            if (screen.z <= 0f) return;
            var style = new GUIStyle(microStyle) { normal = { textColor = color } };
            var tagWidth = style.CalcSize(new GUIContent(label)).x + 16f;
            var x = Mathf.Clamp(screen.x / scale - tagWidth * 0.5f, 26f, width - tagWidth - 26f);
            var y = Mathf.Clamp(height - screen.y / scale - 20f, 66f, height - 142f);
            var rect = new Rect(x, y, tagWidth, 18f);
            DrawRect(rect, TactiPulseTheme.Coal.WithAlpha(0.72f));
            DrawRect(new Rect(rect.x, rect.yMax, rect.width, 2f), color);
            GUI.Label(rect, label, style);
        }

        private void InitializeGui()
        {
            if (pixel == null) pixel = Texture2D.whiteTexture;
            if (hud != null) return;
            hud = new TactiPulseHud(Resources.Load<Font>("Fonts/Oswald"));
            titleStyle = hud.Title;
            microStyle = hud.Micro;
            numberStyle = hud.Number;
        }

        private void DrawFrame(float width, float height)
        {
            var edge = Mint.WithAlpha(0.42f);
            DrawRect(new Rect(18f, 14f, width - 36f, 2f), edge);
            DrawRect(new Rect(18f, height - 18f, width - 36f, 2f), edge);
            DrawRect(new Rect(18f, 14f, 2f, 94f), edge);
            DrawRect(new Rect(width - 20f, 14f, 2f, 94f), edge);
            // The arena art already carries subtle texture; additional scanlines reduce clarity.
        }

        private void DrawPanel(Rect rect, Color accent, string label) => hud.Panel(rect, accent, label);

        private void DrawRect(Rect rect, Color color) => hud.Rect(rect, color);

        private int ActiveEnemyCount
        {
            get
            {
                var count = 0;
                foreach (var enemy in enemies) if (enemy.Alive) count++;
                return count;
            }
        }

        private static Color Hex(string value)
        {
            return ColorUtility.TryParseHtmlString($"#{value}", out var color) ? color : Color.white;
        }
    }
}
