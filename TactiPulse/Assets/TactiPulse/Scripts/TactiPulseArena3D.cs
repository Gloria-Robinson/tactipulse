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
        private Transform playerVisual;
        private Transform playerUpperBody;
        private Transform playerRightLeg;
        private Transform playerLeftLeg;
        private Transform weapon;
        private Vector3 weaponRestPosition;
        private Material floorMaterial;
        private Material seamMaterial;
        private Material wallMaterial;
        private Material coverMaterial;
        private Material playerMaterial;
        private Material enemyMaterial;
        private Material mintMaterial;
        private Material redMaterial;
        private Material limeMaterial;
        private Texture2D pixel;
        private TactiPulseHud hud;
        private Vector3 playerVisualBasePosition;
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
        private bool playerIsMoving;
        private readonly TactiPulseRunClock runClock = new(0f, 0f);

        private sealed class Enemy
        {
            public Transform Root;
            public Renderer[] Renderers;
            public Transform Visual;
            public Vector3 VisualBasePosition;
            public float MotionPhase;
            public bool Moving;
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
            LoadStage(0);
            StartScreenshotModeIfRequested();
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            shotCooldown = Mathf.Max(0f, shotCooldown - Time.deltaTime);
            impactTimer = Mathf.Max(0f, impactTimer - Time.deltaTime);
            reticleKick = Mathf.MoveTowards(reticleKick, 0f, Time.deltaTime * 5.8f);
            hitMarkerTimer = Mathf.Max(0f, hitMarkerTimer - Time.deltaTime);
            UpdateBoothInput();
            UpdateFx();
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
            if (runClock.Phase == RunPhase.Execute)
            {
                UpdatePlayer();
                UpdateEnemies();
                UpdatePulses();
            }
            UpdatePreviewOverlay();
            UpdateGroundMarkers();
            UpdateCharacterMotion();
            UpdateCombatFx();
            UpdateCamera();
        }

        private void BuildMaterials()
        {
            floorMaterial = MakeLitMaterial("Tactical Deck", TactiPulseTheme.Deck, 0.22f, 0.48f);
            seamMaterial = MakeMaterial("Deck Inlay", Hex("1A302A"), 0.08f);
            wallMaterial = MakeLitMaterial("Astra Walls", TactiPulseTheme.Wall, 0.38f, 0.48f);
            coverMaterial = MakeLitMaterial("Armor Graphite", TactiPulseTheme.Armor, 0.64f, 0.56f);
            playerMaterial = MakeLitMaterial("Operative Armor", TactiPulseTheme.OperativeTint, 0.24f, 0.4f);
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
            CreatePrimitive(PrimitiveType.Cube, "Tactical Arena Deck", transform,
                new Vector3(0f, -0.16f, 0f), new Vector3(18f, 0.32f, 10.2f), floorMaterial);

            for (var x = -7; x <= 7; x += 2)
                CreatePrimitive(PrimitiveType.Cube, "Deck Floor Seam", transform,
                    new Vector3(x, 0.006f, 0f), new Vector3(0.035f, 0.012f, 9.8f), seamMaterial);
            for (var z = -4; z <= 4; z += 2)
                CreatePrimitive(PrimitiveType.Cube, "Deck Floor Seam", transform,
                    new Vector3(0f, 0.006f, z), new Vector3(17.8f, 0.012f, 0.035f), seamMaterial);

            BuildArenaPerimeter();
            BuildArenaProps();

            // These are physical raised cover blocks; their bounds also drive movement,
            // projectile collision, and enemy line-of-sight.
            AddCoverBlock("North Barricade", new Vector3(-0.85f, 0f, 1.65f), new Vector3(3.0f, 0.52f, 0.92f));
            AddCoverBlock("West Barricade", new Vector3(-3.45f, 0f, -0.55f), new Vector3(0.92f, 0.52f, 2.05f));
            AddCoverBlock("South Barricade", new Vector3(2.35f, 0f, -1.55f), new Vector3(2.85f, 0.52f, 0.92f));

            BuildExtractionDevice(TactiPulseArenaConfig.ExtractionPosition);
        }

        private void BuildArenaPerimeter()
        {
            CreatePrimitive(PrimitiveType.Cube, "North Arena Wall", transform,
                new Vector3(0f, 0.28f, 4.92f), new Vector3(18f, 0.56f, 0.24f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cube, "South Arena Wall", transform,
                new Vector3(0f, 0.28f, -4.92f), new Vector3(18f, 0.56f, 0.24f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cube, "East Arena Wall", transform,
                new Vector3(8.82f, 0.28f, 0f), new Vector3(0.24f, 0.56f, 10.1f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cube, "West Arena Wall", transform,
                new Vector3(-8.82f, 0.28f, 0f), new Vector3(0.24f, 0.56f, 10.1f), wallMaterial);

            CreatePrimitive(PrimitiveType.Cube, "North Mint Light Strip", transform,
                new Vector3(0f, 0.58f, 4.77f), new Vector3(17.4f, 0.045f, 0.035f), mintMaterial);
            CreatePrimitive(PrimitiveType.Cube, "South Mint Light Strip", transform,
                new Vector3(0f, 0.58f, -4.77f), new Vector3(17.4f, 0.045f, 0.035f), mintMaterial);
            CreatePrimitive(PrimitiveType.Cube, "East Mint Light Strip", transform,
                new Vector3(8.67f, 0.58f, 0f), new Vector3(0.035f, 0.045f, 9.5f), mintMaterial);
            CreatePrimitive(PrimitiveType.Cube, "West Mint Light Strip", transform,
                new Vector3(-8.67f, 0.58f, 0f), new Vector3(0.035f, 0.045f, 9.5f), mintMaterial);
        }

        private void BuildArenaProps()
        {
            var crate = Resources.Load<GameObject>("SciFiKit/Props/Prop_Crate3");
            var crateAlt = Resources.Load<GameObject>("SciFiKit/Props/Prop_Crate4");
            var computer = Resources.Load<GameObject>("SciFiKit/Props/Prop_Computer");
            var barrel = Resources.Load<GameObject>("SciFiKit/Props/Prop_Barrel_Large");
            var propSize = new Vector3(0.8f, 0.95f, 0.8f);
            SpawnModel(crate, "Northwest Supply Crate", new Vector3(-7.65f, 0f, 3.75f),
                Quaternion.Euler(0f, 18f, 0f), propSize, coverMaterial);
            SpawnModel(computer, "Northeast Control Console", new Vector3(7.65f, 0f, 3.75f),
                Quaternion.Euler(0f, -18f, 0f), propSize, wallMaterial);
            SpawnModel(barrel, "Southwest Fuel Drum", new Vector3(-7.65f, 0f, -3.75f),
                Quaternion.identity, propSize, enemyMaterial);
            SpawnModel(crateAlt, "Southeast Supply Crate", new Vector3(7.65f, 0f, -3.75f),
                Quaternion.Euler(0f, -24f, 0f), propSize, coverMaterial);
        }

        private void BuildExtractionDevice(Vector3 center)
        {
            var core = new GameObject("Extraction Core Assembly").transform;
            core.SetParent(transform, false);
            core.position = center;
            CreatePrimitive(PrimitiveType.Cylinder, "Extraction Core Base", core,
                new Vector3(0f, 0.07f, 0f), new Vector3(1.0f, 0.14f, 1.0f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cylinder, "Extraction Core Signal Ring", core,
                new Vector3(0f, 0.16f, 0f), new Vector3(0.82f, 0.025f, 0.82f), limeMaterial);
            CreatePrimitive(PrimitiveType.Cylinder, "Extraction Core Housing", core,
                new Vector3(0f, 0.4f, 0f), new Vector3(0.42f, 0.5f, 0.42f), mintMaterial);
            CreatePrimitive(PrimitiveType.Cylinder, "Extraction Core Crown", core,
                new Vector3(0f, 0.68f, 0f), new Vector3(0.62f, 0.09f, 0.62f), limeMaterial);
        }

        private void AddCoverBlock(string label, Vector3 center, Vector3 size)
        {
            CreatePrimitive(PrimitiveType.Cube, label, transform,
                center + Vector3.up * (size.y * 0.5f), size, coverMaterial);
            CreatePrimitive(PrimitiveType.Cube, $"{label} Signal Trim", transform,
                center + Vector3.up * (size.y + 0.025f),
                new Vector3(size.x * 0.9f, 0.035f, size.z * 0.9f), mintMaterial);
            coverBounds.Add(new Bounds(new Vector3(center.x, 0.5f, center.z),
                new Vector3(size.x, 2.4f, size.z)));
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
            bounds = CombinedBounds(renderers);
            instance.transform.position += Vector3.up * (position.y - bounds.min.y);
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
            var visual = new GameObject("Operative 3D Character");
            visual.transform.SetParent(root.transform, false);
            playerVisual = visual.transform;
            playerVisualBasePosition = Vector3.zero;
            BuildOperativeLegs();
            BuildOperativeUpperBody();
            weapon = BuildOperativeRifle();
            weaponRestPosition = weapon.localPosition;
        }

        private void BuildOperativeLegs()
        {
            playerRightLeg = BuildOperativeLeg("Operative Right Leg", 0.15f);
            playerLeftLeg = BuildOperativeLeg("Operative Left Leg", -0.15f);
        }

        private Transform BuildOperativeLeg(string label, float side)
        {
            var leg = new GameObject(label).transform;
            leg.SetParent(playerVisual, false);
            leg.localPosition = new Vector3(side, 0.86f, 0f);
            CreateCapsuleSegment($"{label} Thigh", leg, Vector3.zero, new Vector3(0f, -0.34f, 0f),
                0.105f, playerMaterial);
            CreatePrimitive(PrimitiveType.Sphere, $"{label} Knee", leg, new Vector3(0f, -0.35f, 0.025f),
                new Vector3(0.2f, 0.18f, 0.2f), coverMaterial);
            CreateCapsuleSegment($"{label} Shin", leg, new Vector3(0f, -0.35f, 0.025f),
                new Vector3(0f, -0.68f, 0.045f), 0.078f, wallMaterial);
            CreatePrimitive(PrimitiveType.Cube, $"{label} Boot", leg, new Vector3(0f, -0.72f, 0.12f),
                new Vector3(0.22f, 0.15f, 0.34f), coverMaterial);
            CreatePrimitive(PrimitiveType.Cube, $"{label} Boot Signal", leg, new Vector3(0f, -0.66f, 0.22f),
                new Vector3(0.14f, 0.025f, 0.035f), mintMaterial);
            return leg;
        }

        private void BuildOperativeUpperBody()
        {
            playerUpperBody = new GameObject("Operative Upper Body").transform;
            playerUpperBody.SetParent(playerVisual, false);
            playerUpperBody.localPosition = new Vector3(0f, 0.9f, 0f);

            CreatePrimitive(PrimitiveType.Cube, "Operative Back Plate", playerUpperBody,
                new Vector3(0f, 0.11f, -0.15f), new Vector3(0.34f, 0.42f, 0.16f), coverMaterial);
            CreatePrimitive(PrimitiveType.Capsule, "Operative Torso", playerUpperBody,
                new Vector3(0f, 0.2f, 0f), new Vector3(0.4f, 0.34f, 0.3f), playerMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Operative Chest Plate", playerUpperBody,
                new Vector3(0f, 0.23f, 0.16f), new Vector3(0.39f, 0.31f, 0.1f), playerMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Operative Chest Signal", playerUpperBody,
                new Vector3(0f, 0.24f, 0.22f), new Vector3(0.08f, 0.15f, 0.025f), mintMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Operative Utility Belt", playerUpperBody,
                new Vector3(0f, -0.045f, 0.04f), new Vector3(0.4f, 0.1f, 0.32f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cylinder, "Operative Neck", playerUpperBody,
                new Vector3(0f, 0.48f, 0f), new Vector3(0.13f, 0.1f, 0.13f), wallMaterial);
            CreatePrimitive(PrimitiveType.Sphere, "Operative Helmet", playerUpperBody,
                new Vector3(0f, 0.67f, 0.015f), new Vector3(0.29f, 0.34f, 0.28f), coverMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Operative Visor", playerUpperBody,
                new Vector3(0f, 0.69f, 0.14f), new Vector3(0.25f, 0.095f, 0.13f), mintMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Operative Helmet Crest", playerUpperBody,
                new Vector3(0f, 0.84f, 0.015f), new Vector3(0.12f, 0.035f, 0.21f), playerMaterial);

            CreateOperativeArm("Operative Right", new Vector3(0.24f, 0.34f, 0.015f),
                new Vector3(0.31f, 0.2f, 0.27f), new Vector3(0.3f, 0.11f, 0.37f));
            CreateOperativeArm("Operative Left", new Vector3(-0.24f, 0.34f, 0.015f),
                new Vector3(-0.17f, 0.19f, 0.28f), new Vector3(0.13f, 0.12f, 0.51f));
        }

        private void CreateOperativeArm(string label, Vector3 shoulder, Vector3 elbow, Vector3 hand)
        {
            CreatePrimitive(PrimitiveType.Sphere, $"{label} Shoulder", playerUpperBody, shoulder,
                new Vector3(0.23f, 0.22f, 0.23f), playerMaterial);
            CreateCapsuleSegment($"{label} Upper Arm", playerUpperBody, shoulder, elbow, 0.082f, playerMaterial);
            CreatePrimitive(PrimitiveType.Sphere, $"{label} Elbow", playerUpperBody, elbow,
                new Vector3(0.17f, 0.16f, 0.17f), coverMaterial);
            CreateCapsuleSegment($"{label} Forearm", playerUpperBody, elbow, hand, 0.073f, wallMaterial);
            CreatePrimitive(PrimitiveType.Sphere, $"{label} Glove", playerUpperBody, hand,
                new Vector3(0.15f, 0.12f, 0.16f), coverMaterial);
        }

        private Transform BuildOperativeRifle()
        {
            var rifle = new GameObject("Operative Pulse Rifle").transform;
            rifle.SetParent(playerUpperBody, false);
            rifle.localPosition = new Vector3(0.3f, 0.2f, 0.37f);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Receiver", rifle, new Vector3(0f, 0.015f, 0.015f),
                new Vector3(0.17f, 0.14f, 0.34f), coverMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Barrel", rifle, new Vector3(0f, 0.025f, 0.29f),
                new Vector3(0.065f, 0.065f, 0.34f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cylinder, "Rifle Muzzle", rifle, new Vector3(0f, 0.025f, 0.48f),
                new Vector3(0.085f, 0.065f, 0.085f), wallMaterial).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Stock", rifle, new Vector3(0f, 0f, -0.22f),
                new Vector3(0.14f, 0.11f, 0.15f), coverMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Top Rail", rifle, new Vector3(0f, 0.095f, 0.04f),
                new Vector3(0.09f, 0.035f, 0.25f), wallMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Sight", rifle, new Vector3(0f, 0.15f, 0.13f),
                new Vector3(0.045f, 0.08f, 0.055f), mintMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Grip", rifle, new Vector3(0f, -0.105f, -0.075f),
                new Vector3(0.105f, 0.19f, 0.11f), coverMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Foregrip", rifle, new Vector3(-0.17f, -0.08f, 0.16f),
                new Vector3(0.085f, 0.16f, 0.09f), coverMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Energy Cell", rifle, new Vector3(0.09f, 0.015f, 0.025f),
                new Vector3(0.018f, 0.07f, 0.2f), mintMaterial);
            return rifle;
        }

        private GameObject CreateCapsuleSegment(string label, Transform parent, Vector3 start, Vector3 end,
            float radius, Material material)
        {
            var direction = end - start;
            var segment = CreatePrimitive(PrimitiveType.Capsule, label, parent, (start + end) * 0.5f,
                new Vector3(radius * 2f, direction.magnitude * 0.5f, radius * 2f), material);
            if (direction.sqrMagnitude > 0.0001f)
                segment.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
            return segment;
        }

        private Transform CreateCharacterModel(Transform owner, string label, GameObject prefab, Vector3 targetSize,
            Material material)
        {
            if (prefab == null) return null;
            var instance = Instantiate(prefab, owner, false);
            instance.name = label;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return instance.transform;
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
            scale = Mathf.Min(scale, targetSize.y / Mathf.Max(0.01f, size.y));
            instance.transform.localScale *= scale;
            bounds = CombinedBounds(renderers);
            instance.transform.position += Vector3.up * (owner.position.y - bounds.min.y);
            return instance.transform;
        }

        private void UpdateCharacterMotion()
        {
            var moving = playerIsMoving && runClock.Phase == RunPhase.Execute;
            var walkPhase = elapsed * 14f;
            if (playerVisual != null)
            {
                var bob = moving ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.065f
                    : Mathf.Sin(elapsed * 2.4f) * 0.018f;
                playerVisual.localPosition = playerVisualBasePosition + Vector3.up * bob;
            }
            var stride = moving ? Mathf.Sin(walkPhase) * 27f : 0f;
            if (playerRightLeg != null) playerRightLeg.localRotation = Quaternion.Euler(stride, 0f, 0f);
            if (playerLeftLeg != null) playerLeftLeg.localRotation = Quaternion.Euler(-stride, 0f, 0f);
            if (playerUpperBody != null)
            {
                var breath = Mathf.Sin(elapsed * 2.4f) * 0.8f;
                var pitch = moving ? 2f + Mathf.Abs(stride) * 0.035f : breath;
                var lean = moving ? Mathf.Sin(walkPhase * 0.5f) * 1.5f : 0f;
                playerUpperBody.localRotation = Quaternion.Euler(pitch, 0f, lean);
            }
            foreach (var enemy in enemies)
            {
                if (enemy.Visual == null) continue;
                var bob = enemy.Moving ? Mathf.Abs(Mathf.Sin(elapsed * 13f + enemy.MotionPhase)) * 0.055f
                    : Mathf.Sin(elapsed * 2.2f + enemy.MotionPhase) * 0.015f;
                enemy.Visual.localPosition = enemy.VisualBasePosition + Vector3.up * bob;
            }
        }

        private void UpdatePlayer()
        {
            playerIsMoving = false;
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
            // Allow escaping when sliding cover moves onto the operative.
            if ((!Blocked(candidate) || Blocked(player.position)) && !CrowdedByUnit(candidate, player))
            {
                playerIsMoving = move.sqrMagnitude > 0.001f && (candidate - player.position).sqrMagnitude > 0.0001f;
                player.position = candidate;
            }

            // The red projection is a damaging field, not solid cover.  Suit
            // energy drains continuously for as long as the operative remains
            // anywhere inside its visible boundary.
            if (InsideHazard(player.position))
            {
                TakeDamage(TactiPulseArenaConfig.HazardEnergyPerSecond * Time.deltaTime, false);
                impactTimer = Mathf.Max(impactTimer, 0.055f);
            }

            var aim = move.sqrMagnitude > 0.01f ? move : player.forward;
            var mouse = Mouse.current;
            TryParry(keyboard, mouse);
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
                audio.Play(Sfx.Shot);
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
                enemy.Moving = false;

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
                    if (!Blocked(next) && !CrowdedByUnit(next, enemy.Root))
                    {
                        enemy.Root.position = next;
                        enemy.Moving = patrolDirection.sqrMagnitude > 0.0001f;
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
                enemy.FireTimer = Stage.EnemyFireInterval * profile.FireIntervalScale + Random.Range(0f, 0.5f);
                enemy.ShotCount++;
                var parryable = Stage.ParryEveryNthShot > 0 && enemy.ShotCount % Stage.ParryEveryNthShot == 0;
                SpawnPulse(enemy.Root.position + Vector3.up * 0.9f + toPlayer.normalized * 0.55f, toPlayer.normalized,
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
                if (pulse.Friendly && TryHitTurret(pulse.Root.position))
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
                        if (!enemy.Alive || (enemy.Root.position - pulse.Root.position).sqrMagnitude > 0.7f) continue;
                        enemy.Health--;
                        hitMarkerTimer = 0.24f;
                        audio.Play(enemy.Health <= 0 ? Sfx.Kill : Sfx.HitMarker);
                        if (enemy.Health <= 0)
                        {
                            AddTrauma(0.15f);
                            enemy.Alive = false;
                            stats.HostilesEliminated++;
                            stats.RegisterStreakAction();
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
                    TakeDamage(TactiPulseArenaConfig.HostileProjectileDamage, true);
                    audio.Play(Sfx.PlayerHit);
                    AddTrauma(0.35f);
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
            var settled = arenaCamera.transform.position - appliedShake;
            arenaCamera.transform.position = Vector3.Lerp(settled, target, Time.deltaTime * 2f) + shakeOffset;
            appliedShake = shakeOffset;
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
            var scale = TactiPulseUiScale.Scale(Screen.width, Screen.height);
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            var width = Screen.width / scale;
            var height = Screen.height / scale;
            DrawFrame(width, height);
            // Menu screens own the whole display: no gameplay HUD behind them.
            if (onWelcome || runRecorded)
            {
                if (onWelcome) DrawWelcome(width, height);
                else DrawResultsCard(width, height);
                DrawScreenFx(width, height);
                hud.Transition(width, height, transitionTimer, reducedEffects);
                GUI.matrix = previous;
                return;
            }
            GUI.Label(new Rect(width * 0.5f - 220f, 18f, 440f, 20f), "SECURITY LVL 03  |  COMBAT LINK ACTIVE", microStyle);
            GUI.Label(new Rect(width * 0.5f - 140f, 37f, 280f, 42f), HudTimerText(), titleStyle);
            GUI.Label(new Rect(32f, 29f, 300f, 18f), $"TACTIPULSE.OS // ARENA {stageIndex + 1:00}/{TactiPulseArenaStages.All.Length:00} // {Stage.Name}", microStyle);
            GUI.Label(new Rect(width - 332f, 29f, 300f, 18f), $"HOSTILES {ActiveEnemyCount:00} // SIGNAL STABLE", microStyle);
            DrawPanel(new Rect(32f, height - 108f, 310f, 70f), Mint, $"SUIT ENERGY  {health:000}");
            if (!onWelcome)
            {
                GUI.Label(new Rect(32f, 52f, 300f, 30f), $"SCORE {TactiPulseScoreRules.Score(stats, profile.ScoreMultiplier):N0}", numberStyle);
                if (stats.Streak > 1)
                    GUI.Label(new Rect(width - 332f, 52f, 300f, 30f), $"STREAK x{stats.Streak}", numberStyle);
            }
            DrawPanel(new Rect(width - 252f, height - 108f, 220f, 70f), ActiveEnemyCount == 0 ? Lime : Red,
                ActiveEnemyCount == 0 ? "REACH EXTRACTION" : "THREATS ACTIVE");
            GUI.Label(new Rect(width * 0.5f - 260f, height - 55f, 520f, 28f),
                Stage.ParryEveryNthShot > 0
                    ? "MOVE // WASD   AIM // MOUSE   FIRE // CLICK OR SPACE   PARRY CYAN // Q OR RMB"
                    : "MOVE // WASD    AIM // MOUSE    FIRE // CLICK OR SPACE", microStyle);
            DrawWorldLabel(player, "OPERATIVE 01", Mint, width, height, scale);
            for (var i = 0; i < enemies.Count; i++)
                if (enemies[i].Alive) DrawWorldLabel(enemies[i].Root, $"HOSTILE {i + 1:00}", Red, width, height, scale);
            DrawAimReticle(width, height, scale);
            if (parryFlashTimer > 0f)
            {
                var flash = Cyan.WithAlpha(parryFlashTimer * 2.2f * FlashScale);
                DrawRect(new Rect(0f, 0f, width, 10f), flash);
                DrawRect(new Rect(0f, height - 10f, width, 10f), flash);
                GUI.Label(new Rect(width * 0.5f - 200f, height * 0.5f - 120f, 400f, 40f), "PERFECT PARRY", microStyle);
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
            DrawScreenFx(width, height);
            hud.Transition(width, height, transitionTimer, reducedEffects);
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
            if (runClock.Phase == RunPhase.Preview)
            {
                DrawPanel(new Rect(width * 0.5f - 260f, 92f, 520f, 52f), Mint,
                    $"ARENA {stageIndex + 1:00} {Stage.Name} // MEMORISE ROUTES, LASERS AND MINES");
                return;
            }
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
