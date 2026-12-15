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
    /// Playable oblique 3D arena built from the CC0 Quaternius Modular Sci-Fi MegaKit.
    /// The Behance reference remains the visual language for the helmet HUD.
    /// </summary>
    public sealed class TactiPulseArena3D : MonoBehaviour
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
        private Transform playerVisual;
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
        private Texture2D pixel;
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
        private readonly TactiPulseRunClock runClock =
            new(TactiPulseArenaConfig.PreviewDuration, TactiPulseArenaConfig.ExecuteDuration);

        private sealed class Enemy
        {
            public Transform Root;
            public Renderer[] Renderers;
            public Transform Visual;
            public Vector3 Anchor;
            public Vector3[] PatrolPoints;
            public int PatrolIndex;
            public float MoveSpeed;
            public float FireTimer;
            public int Health = 3;
            public bool Alive = true;
            public LineRenderer TargetLine;
            public LineRenderer PatrolPreview;
        }

        private sealed class Pulse
        {
            public Transform Root;
            public Vector3 Velocity;
            public float Life;
            public bool Friendly;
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
            BuildLighting();
            BuildArena();
            BuildPlayer();
            BuildEnemies();
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            shotCooldown = Mathf.Max(0f, shotCooldown - Time.deltaTime);
            impactTimer = Mathf.Max(0f, impactTimer - Time.deltaTime);
            reticleKick = Mathf.MoveTowards(reticleKick, 0f, Time.deltaTime * 5.8f);
            hitMarkerTimer = Mathf.Max(0f, hitMarkerTimer - Time.deltaTime);
            runClock.Tick(Time.deltaTime, missionComplete, health <= 0f);
            if (runClock.Phase == RunPhase.Execute)
            {
                UpdatePlayer();
                UpdateEnemies();
                UpdatePulses();
            }
            UpdatePreviewOverlay();
            if (runClock.Phase == RunPhase.Results && RestartPressed())
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            UpdateGroundMarkers();
            UpdateCharacterBillboards();
            UpdateCombatFx();
            UpdateCamera();
        }

        private void BuildMaterials()
        {
            floorMaterial = MakeMaterial("Deck", Hex("0B1513"), 0.1f);
            wallMaterial = MakeMaterial("Astra Walls", Hex("18231F"), 0.18f);
            // Lighter armor values keep the physical blockers readable over the
            // dark baked arena deck at every output resolution.
            coverMaterial = MakeLitMaterial("Armor Graphite", Hex("40504B"), 0.64f, 0.56f);
            playerMaterial = MakeTexturedLitMaterial("Operative Armor",
                Resources.Load<Texture2D>("Characters/Textures/T_Superhero_Male_Light"), Hex("DDFBF0"), 0.24f, 0.4f);
            enemyMaterial = MakeLitMaterial("Hostile Carapace", Hex("8B2428"), 0.12f, 0.34f);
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
            arenaCamera.orthographic = true;
            arenaCamera.orthographicSize = 5.35f;
            arenaCamera.nearClipPlane = 0.1f;
            arenaCamera.farClipPlane = 120f;
            arenaCamera.clearFlags = CameraClearFlags.SolidColor;
            arenaCamera.backgroundColor = Ink;
            arenaCamera.allowDynamicResolution = false;
            arenaCamera.allowMSAA = true;
            arenaCamera.transform.position = new Vector3(0f, 18f, -3.8f);
            arenaCamera.transform.rotation = Quaternion.Euler(78f, 0f, 0f);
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
            var arenaTexture = Resources.Load<Texture2D>("Art/TactiPulseArena");
            var deck = GameObject.CreatePrimitive(PrimitiveType.Plane);
            deck.name = "Approved Top-Down Arena Deck";
            deck.transform.SetParent(transform, false);
            deck.transform.position = new Vector3(0f, -0.06f, 0f);
            deck.transform.localScale = new Vector3(1.8f, 1f, 1.0125f);
            var deckRenderer = deck.GetComponent<Renderer>();
            deckRenderer.sharedMaterial = MakeTexturedMaterial("Approved Arena Art", arenaTexture);
            var deckCollider = deck.GetComponent<Collider>();
            if (deckCollider != null) Destroy(deckCollider);

            // Real raised cover is aligned to the three blocks painted into the approved arena art.
            // The same bounds drive movement, projectile collision and enemy line-of-sight.
            AddCoverBlock("North Barricade", new Vector3(-0.85f, 0f, 1.65f), new Vector3(3.0f, 0.52f, 0.92f));
            AddCoverBlock("West Barricade", new Vector3(-3.45f, 0f, -0.55f), new Vector3(0.92f, 0.52f, 2.05f));
            AddCoverBlock("South Barricade", new Vector3(2.35f, 0f, -1.55f), new Vector3(2.85f, 0.52f, 0.92f));

            AddHazardZone(new Vector3(0.35f, 0f, -0.15f), 1.05f);
            BuildExtractionDevice(TactiPulseArenaConfig.ExtractionPosition);
        }

        private void AddHazardZone(Vector3 center, float radius)
        {
            hazardBounds.Add(new Bounds(new Vector3(center.x, 0.5f, center.z),
                new Vector3(radius * 2.75f, 2f, radius * 2.75f)));
            CreateGameplaySprite("Critical Hazard Projection", Resources.Load<Texture2D>("Art/Gameplay/HazardZone"),
                center + Vector3.up * 0.055f, 1.16f, 7);
        }

        private void BuildExtractionDevice(Vector3 center)
        {
            CreateGameplaySprite("Extraction Core Assembly", Resources.Load<Texture2D>("Art/Gameplay/ExtractionCore"),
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
            playerVisual = CreateCharacterSprite(root.transform, "Operative Combat Render",
                Resources.Load<Texture2D>("Art/Characters/Operative_TopDown"), 520f, 0.55f);
            var muzzle = new GameObject("Operative Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0.5f, 0.78f, 0.72f);
            weapon = muzzle.transform;
            weaponRestPosition = weapon.localPosition;
        }

        private void BuildEnemies()
        {
            var hostileTexture = Resources.Load<Texture2D>("Art/Characters/Hostile_TopDown");
            // Keep combatants inside the playable deck so their silhouettes never collide with the HUD frame.
            var positions = new[] { new Vector3(-4.85f, 0f, 2.25f), new Vector3(0.7f, 0f, 2.55f), new Vector3(4.75f, 0f, -1.85f) };
            var patrolRoutes = new[]
            {
                new[] { new Vector3(-4.85f, 0f, 2.25f), new Vector3(-3.75f, 0f, 3.25f), new Vector3(-5.65f, 0f, 3.45f), new Vector3(-6.2f, 0f, 1.55f) },
                new[] { new Vector3(0.7f, 0f, 2.55f), new Vector3(2.35f, 0f, 3.35f), new Vector3(3.65f, 0f, 2.25f), new Vector3(1.8f, 0f, 0.65f) },
                new[] { new Vector3(4.75f, 0f, -1.85f), new Vector3(5.75f, 0f, -3.35f), new Vector3(4.15f, 0f, -3.85f), new Vector3(4.2f, 0f, -0.35f) }
            };
            for (var i = 0; i < positions.Length; i++)
            {
                var root = new GameObject($"Hostile Soldier {i + 1}");
                root.transform.SetParent(transform, false);
                root.transform.position = positions[i];
                var visual = CreateCharacterSprite(root.transform, $"Hostile Combat Render {i + 1}",
                    hostileTexture, 520f, 0.78f + i * 0.012f);
                var enemy = new Enemy
                {
                    Root = root.transform,
                    Renderers = root.GetComponentsInChildren<Renderer>(true),
                    Visual = visual,
                    Anchor = positions[i],
                    PatrolPoints = patrolRoutes[i],
                    PatrolIndex = 1,
                    MoveSpeed = 0.78f + i * 0.12f,
                    FireTimer = 1.2f + i * 0.55f
                };
                enemy.TargetLine = CreateTargetLine($"Hostile {i + 1} Targeting Beam");
                enemy.TargetLine.enabled = false;
                enemy.PatrolPreview = CreatePatrolPreview($"Hostile {i + 1} Patrol Preview", patrolRoutes[i]);
                enemies.Add(enemy);
            }
        }

        private Transform CreateCharacterSprite(Transform owner, string label, Texture2D texture, float pixelsPerUnit, float scale)
        {
            if (texture == null) return null;
            var spriteObject = new GameObject(label);
            spriteObject.transform.SetParent(owner, false);
            spriteObject.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            spriteObject.transform.localScale = Vector3.one * scale;
            var renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.06f), pixelsPerUnit, 0u, SpriteMeshType.FullRect);
            renderer.sortingOrder = 20;
            return spriteObject.transform;
        }

        private void UpdateCharacterBillboards()
        {
            if (arenaCamera == null) return;
            var facing = Quaternion.LookRotation(-arenaCamera.transform.forward, arenaCamera.transform.up);
            if (playerVisual != null)
            {
                playerVisual.rotation = facing;
                var playerRenderer = playerVisual.GetComponent<SpriteRenderer>();
                if (playerRenderer != null && Mathf.Abs(player.forward.x) > 0.08f)
                    playerRenderer.flipX = player.forward.x < 0f;
            }
            foreach (var enemy in enemies)
            {
                if (enemy.Visual == null) continue;
                enemy.Visual.rotation = facing;
                var enemyRenderer = enemy.Visual.GetComponent<SpriteRenderer>();
                if (enemyRenderer != null && Mathf.Abs(enemy.Root.forward.x) > 0.08f)
                    enemyRenderer.flipX = enemy.Root.forward.x < 0f;
            }
        }

        private void UpdatePlayer()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            var move = Vector3.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.z += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.z -= 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
            if (move.sqrMagnitude > 1f) move.Normalize();
            var candidate = player.position + move * (TactiPulseArenaConfig.PlayerMoveSpeed * Time.deltaTime);
            // Keep the whole character silhouette inside the illuminated deck,
            // not merely its ground pivot inside the outer HUD frame.
            candidate.x = Mathf.Clamp(candidate.x, TactiPulseArenaConfig.PlayerMinX, TactiPulseArenaConfig.PlayerMaxX);
            candidate.z = Mathf.Clamp(candidate.z, TactiPulseArenaConfig.PlayerMinZ, TactiPulseArenaConfig.PlayerMaxZ);
            if (!Blocked(candidate)) player.position = candidate;

            // The red projection is a damaging field, not solid cover.  Suit
            // energy drains continuously for as long as the operative remains
            // anywhere inside its visible boundary.
            if (InsideHazard(player.position))
            {
                health = TactiPulseCombatRules.ApplyDamage(health,
                    TactiPulseArenaConfig.HazardEnergyPerSecond * Time.deltaTime);
                impactTimer = Mathf.Max(impactTimer, 0.055f);
            }

            var aim = move.sqrMagnitude > 0.01f ? move : player.forward;
            var mouse = Mouse.current;
            if (mouse != null && move.sqrMagnitude < 0.01f)
            {
                var ray = arenaCamera.ScreenPointToRay(mouse.position.ReadValue());
                var plane = new Plane(Vector3.up, Vector3.zero);
                if (plane.Raycast(ray, out var distance))
                {
                    var point = ray.GetPoint(distance);
                    var direction = point - player.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.05f) aim = direction.normalized;
                }
            }
            if (aim.sqrMagnitude > 0.01f) player.rotation = Quaternion.LookRotation(aim, Vector3.up);
            if (weapon != null)
            {
                var recoil = Mathf.Sin(reticleKick * Mathf.PI) * 0.2f;
                weapon.localPosition = weaponRestPosition + Vector3.back * recoil;
                weapon.localRotation = Quaternion.Euler(-reticleKick * 8f, 0f, 0f);
            }

            if ((keyboard.spaceKey.isPressed || keyboard.fKey.isPressed ||
                 (mouse != null && mouse.leftButton.isPressed)) && shotCooldown <= 0f)
            {
                shotCooldown = TactiPulseArenaConfig.PlayerShotCooldown;
                reticleKick = 1f;
                SpawnPulse(weapon.position + player.forward * 0.7f, player.forward, true);
            }

            if ((player.position - TactiPulseArenaConfig.ExtractionTriggerPosition).sqrMagnitude <
                TactiPulseArenaConfig.ExtractionTriggerRadiusSquared && ActiveEnemyCount == 0)
                missionComplete = true;
        }

        private bool Blocked(Vector3 point)
        {
            return TactiPulseCombatRules.Contains(coverBounds, point, 0f);
        }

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
                    var next = Vector3.MoveTowards(enemy.Root.position, patrolTarget, enemy.MoveSpeed * Time.deltaTime);
                    var patrolDirection = next - enemy.Root.position;
                    next.x = Mathf.Clamp(next.x, -8.0f, 8.0f);
                    next.z = Mathf.Clamp(next.z, -4.75f, 4.75f);
                    if (!Blocked(next))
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
                enemy.FireTimer = 2.5f + Random.Range(0.35f, 0.9f);
                SpawnPulse(enemy.Root.position + Vector3.up * 0.9f + toPlayer.normalized * 0.55f, toPlayer.normalized, false);
            }
        }

        private void SpawnPulse(Vector3 origin, Vector3 direction, bool friendly)
        {
            // Keep combat VFX compact and readable from the tactical camera.  The
            // reference uses narrow, fast bolts with a pin-point muzzle flash,
            // not a screen-spanning beam or expanding energy sphere.
            var projectileColor = friendly ? Hex("FFF1C2") : Hex("FF493D");
            var pulse = CreatePrimitive(PrimitiveType.Cube, friendly ? "Operative Pulse" : "Hostile Pulse", transform,
                origin, new Vector3(0.035f, 0.035f, friendly ? 0.24f : 0.2f),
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
            pulses.Add(new Pulse { Root = pulse.transform, Velocity = direction * (friendly ? 16f : 10f), Life = 1.35f, Friendly = friendly });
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
                        if (!enemy.Alive || (enemy.Root.position - pulse.Root.position).sqrMagnitude > 0.7f) continue;
                        enemy.Health--;
                        hitMarkerTimer = 0.24f;
                        if (enemy.Health <= 0)
                        {
                            enemy.Alive = false;
                            if (enemy.TargetLine != null) enemy.TargetLine.enabled = false;
                            SpawnAirBurst(enemy.Root.position + Vector3.up * 0.42f, Red, 0.11f, 0.8f);
                            enemy.Root.gameObject.SetActive(false);
                        }
                        else SpawnAirBurst(pulse.Root.position + Vector3.up * 0.15f, Red, 0.075f, 0.55f);
                        SpawnAirBurst(pulse.Root.position, Hex("FFF2D0"), 0.18f, 3.8f);
                        remove = true;
                        break;
                    }
                }
                else if (!remove && !pulse.Friendly && (player.position + Vector3.up - pulse.Root.position).sqrMagnitude < 0.65f)
                {
                    health = TactiPulseCombatRules.ApplyDamage(health,
                        TactiPulseArenaConfig.HostileProjectileDamage);
                    impactTimer = 0.3f;
                    SpawnAirBurst(player.position + Vector3.up * 0.42f, Red, 0.075f, 0.5f);
                    remove = true;
                }
                if (!remove) continue;
                Destroy(pulse.Root.gameObject);
                pulses.RemoveAt(i);
            }
        }

        private void UpdateCamera()
        {
            if (arenaCamera == null || player == null) return;
            var target = new Vector3(player.position.x * 0.035f, 18f, -3.8f + player.position.z * 0.035f);
            arenaCamera.transform.position = Vector3.Lerp(arenaCamera.transform.position, target, Time.deltaTime * 2f);
            arenaCamera.transform.rotation = Quaternion.Euler(78f, 0f, 0f);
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

        private static bool RestartPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && (keyboard.rKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame);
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
            line.material = MakeLineMaterial(Red);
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
            var scale = Mathf.Max(0.55f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            var width = Screen.width / scale;
            var height = Screen.height / scale;
            DrawFrame(width, height);
            GUI.Label(new Rect(width * 0.5f - 220f, 18f, 440f, 20f), "SECURITY LVL 03  |  COMBAT LINK ACTIVE", microStyle);
            GUI.Label(new Rect(width * 0.5f - 140f, 37f, 280f, 42f), HudTimerText(), titleStyle);
            GUI.Label(new Rect(32f, 29f, 300f, 18f), "TACTIPULSE.OS // ARENA 01", microStyle);
            GUI.Label(new Rect(width - 332f, 29f, 300f, 18f), $"HOSTILES {ActiveEnemyCount:00} // SIGNAL STABLE", microStyle);
            DrawPanel(new Rect(32f, height - 108f, 310f, 70f), Mint, $"SUIT ENERGY  {health:000}");
            DrawPanel(new Rect(width - 252f, height - 108f, 220f, 70f), ActiveEnemyCount == 0 ? Lime : Red,
                ActiveEnemyCount == 0 ? "REACH EXTRACTION" : "THREATS ACTIVE");
            GUI.Label(new Rect(width * 0.5f - 260f, height - 55f, 520f, 28f),
                "MOVE // WASD    AIM // MOUSE    FIRE // CLICK OR SPACE", microStyle);
            DrawWorldLabel(player, "OPERATIVE 01", Mint, width, height, scale);
            for (var i = 0; i < enemies.Count; i++)
                if (enemies[i].Alive) DrawWorldLabel(enemies[i].Root, $"HOSTILE {i + 1:00}", Red, width, height, scale);
            DrawAimReticle(width, height, scale);
            if (impactTimer > 0f)
            {
                var danger = Red.WithAlpha(impactTimer * 1.8f);
                DrawRect(new Rect(0f, 0f, width, 8f), danger);
                DrawRect(new Rect(0f, height - 8f, width, 8f), danger);
                DrawRect(new Rect(0f, 0f, 8f, height), danger);
                DrawRect(new Rect(width - 8f, 0f, 8f, height), danger);
            }
            DrawPhaseOverlay(width, height);
            GUI.matrix = previous;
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
            var center = new Rect(width * 0.5f - 300f, height * 0.5f - 70f, 600f, 90f);
            if (runClock.Phase == RunPhase.Preview)
            {
                DrawPanel(new Rect(width * 0.5f - 230f, 92f, 460f, 52f), Mint, "TACTICAL PREVIEW // MEMORISE PATROL ROUTES");
                return;
            }
            if (runClock.Phase != RunPhase.Results) return;

            DrawRect(new Rect(0f, 0f, width, height), Ink.WithAlpha(0.55f));
            var headline = runClock.Outcome switch
            {
                RunOutcome.Extracted => "EXTRACTED",
                RunOutcome.EnergyDepleted => "SIGNAL LOST",
                _ => "TIME EXPIRED"
            };
            GUI.Label(center, headline, titleStyle);
            GUI.Label(new Rect(width * 0.5f - 300f, height * 0.5f + 20f, 600f, 22f),
                $"TIME {runClock.ExecuteElapsed:0.0}s   //   ENERGY {health:000}   //   HOSTILES LEFT {ActiveEnemyCount}",
                microStyle);
            GUI.Label(new Rect(width * 0.5f - 300f, height * 0.5f + 50f, 600f, 22f),
                "PRESS R OR ENTER TO RESTART", microStyle);
        }

        private void DrawAimReticle(float width, float height, float scale)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var mousePosition = mouse.position.ReadValue();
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

        private void DrawWorldLabel(Transform target, string label, Color color, float width, float height, float scale)
        {
            if (target == null || arenaCamera == null) return;
            var screen = arenaCamera.WorldToScreenPoint(target.position);
            if (screen.z <= 0f) return;
            var x = screen.x / scale;
            var y = height - screen.y / scale;
            var rect = new Rect(Mathf.Clamp(x - 58f, 24f, width - 140f), Mathf.Clamp(y - 38f, 72f, height - 142f), 116f, 18f);
            var previous = GUI.color;
            GUI.color = color;
            GUI.Label(rect, label, microStyle);
            DrawRect(new Rect(rect.x + 24f, rect.y + 16f, rect.width - 48f, 2f), color.WithAlpha(0.72f));
            GUI.color = previous;
        }

        private void InitializeGui()
        {
            if (pixel == null) pixel = Texture2D.whiteTexture;
            if (titleStyle != null) return;
            var font = Resources.Load<Font>("Fonts/Oswald");
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = White }
            };
            microStyle = new GUIStyle(titleStyle) { fontSize = 12, normal = { textColor = Mint } };
            numberStyle = new GUIStyle(titleStyle) { fontSize = 18, alignment = TextAnchor.MiddleLeft };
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

        private void DrawPanel(Rect rect, Color accent, string label)
        {
            DrawRect(rect, Ink.WithAlpha(0.84f));
            DrawRect(new Rect(rect.x, rect.y, rect.width, 2f), accent.WithAlpha(0.9f));
            DrawRect(new Rect(rect.x, rect.y, 2f, rect.height), accent.WithAlpha(0.55f));
            DrawRect(new Rect(rect.x + 12f, rect.y + 14f, 64f, 8f), accent);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 31f, rect.width - 24f, 28f), label, numberStyle);
        }

        private void DrawRect(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, pixel);
            GUI.color = previous;
        }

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
