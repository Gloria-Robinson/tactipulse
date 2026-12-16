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

        private Camera arenaCamera;
        private Transform player;
        private Transform playerVisual;
        private TactiPulseCharacterRig playerRig;
        private Material operativeSuitMaterial;
        private Material enemyArmourMaterial;
        private Transform weapon;
        private Material floorMaterial;
        private Material gunMetalMaterial;
        private Material coverTrimMaterial;
        private Material gunBarrelMaterial;
        private Material wallMaterial;
        private Material coverMaterial;
        private Material playerMaterial;
        private Material enemyMaterial;
        private Material mintMaterial;
        private Material redMaterial;
        private Material limeMaterial;
        private Texture2D pixel;
        private TactiPulseHud hud;
        private GUIStyle titleStyle;
        private GUIStyle microStyle;
        private GUIStyle numberStyle;
        private GUIStyle worldLabelStyle;
        private const float WorldLabelHeight = 2.05f;
        private float health = 100f;
        private float shotCooldown;
        private float impactTimer;
        private float reticleKick;
        private float hitMarkerTimer;
        private float elapsed;
        private bool missionComplete;
        private bool playerIsMoving;
        private Vector3 playerVelocity;
        private Vector3 playerGroundVelocity;
        private Transform playerMuzzle;
        private Vector2 lastMousePosition;
        private float mouseAimTimer;
        private Vector3? aimOverrideForTests;
        private readonly TactiPulseRunClock runClock = new(0f, 0f);
        private const float HostileHitRadius = 0.55f;

        // Elevated tactical camera: a tilted, narrow-FOV perspective view so cover,
        // characters and rifles read as 3D volumes while the whole deck stays framed.
        private const float CameraPitch = 54f;
        private const float CameraFieldOfView = 34f;
        // Wider than the deck's half-width (9 m) because the near edge sits closer to the lens.
        private const float CameraHalfWidthToFrame = 10.4f;
        private const float CameraHalfDepthToFrame = 6.1f;
        private const float CameraFollow = 0.035f;
        private static readonly Vector3 CameraFocus = new(0f, 0f, -0.45f);

        private sealed class Enemy
        {
            public Transform Root;
            public Renderer[] Renderers;
            public Transform Visual;
            public bool Moving;
            public Transform Muzzle;
            public TactiPulseCharacterRig Rig;
            public bool HasClearShot;
            public float DeathTimer;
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
            public float CurrentSpeed;
            public Vector3 TravelDirection = Vector3.forward;
            public Vector3 GroundVelocity;
        }

        private sealed class Pulse
        {
            public Transform Root;
            public Vector3 Velocity;
            public float Life;
            public bool Friendly;
            public bool Parryable;
            public TrailRenderer Trail;
            public Renderer Renderer;
        }

        private sealed class CombatFx
        {
            public Transform Root;
            public Renderer Renderer;
            public float Life;
            public float MaxLife;
            public float Growth;
            public Color Color;
            public Light Light;
            public float BaseIntensity;
            public FxKind Kind;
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
            art = TactiPulseArtLibrary.Load();
            BuildMaterials();
            BuildCamera();
            InitializeFx();
            BuildPostProcessing();
            BuildLighting();
            BuildAtmosphere();
            BuildArena();
            BuildFacility();
            BuildPracticalLights();
            BuildCombatEffects();
            BuildAmbientEffects();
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
                frameStats.Add(Time.unscaledDeltaTime);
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
            // PBR surfaces from the art library (Poly Haven, CC0); flat colours are the fallback.
            floorMaterial = Surface(art != null ? art.DeckMetal : null, new Vector2(12f, 6.8f),
                MakeLitMaterial("Tactical Deck", TactiPulseTheme.Deck, 0.22f, 0.48f));
            wallMaterial = Surface(art != null ? art.Concrete : null, new Vector2(8f, 0.5f),
                MakeLitMaterial("Astra Walls", TactiPulseTheme.Wall, 0.38f, 0.48f));
            coverMaterial = Surface(art != null ? art.CoverMetal : null, new Vector2(2f, 1f),
                MakeLitMaterial("Armor Graphite", TactiPulseTheme.Armor, 0.64f, 0.56f));
            coverTrimMaterial = MakeMaterial("Cover Signal Trim", Hex("3FA889"), 0f);
            gunMetalMaterial = MakeLitMaterial("Gunmetal", Hex("1E2426"), 0.85f, 0.62f);
            gunBarrelMaterial = MakeLitMaterial("Blued Barrel", Hex("0F1314"), 0.9f, 0.7f);
            playerMaterial = MakeLitMaterial("Operative Armour Plate", Hex("AFC2BC"), 0.35f, 0.58f);
            operativeSuitMaterial = MakeLitMaterial("Operative Suit", Hex("27312F"), 0.05f, 0.28f);
            enemyMaterial = MakeLitMaterial("Hostile Suit", Hex("1D1819"), 0.05f, 0.25f);
            enemyArmourMaterial = MakeLitMaterial("Hostile Armour Plate", Hex("6A1C20"), 0.4f, 0.52f);
            mintMaterial = MakeMaterial("Mint Signal", Cyan, 0.8f);
            redMaterial = MakeMaterial("Critical Signal", Red, 0.9f);
            limeMaterial = MakeMaterial("Objective Signal", Lime, 0.9f);
        }

        private Material MakeMaterial(string label, Color color, float emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ??
                         Shader.Find("Sprites/Default");
            // Signal colours go above 1.0 (HDR) in proportion to their emission so bloom makes them glow.
            var glow = 1f + Mathf.Max(0f, emission) * 0.45f;
            var hdr = new Color(color.r * glow, color.g * glow, color.b * glow, color.a);
            var material = new Material(shader) { name = label, color = hdr };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", hdr);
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
            arenaCamera.orthographic = false;
            arenaCamera.fieldOfView = CameraFieldOfView;
            arenaCamera.nearClipPlane = 0.1f;
            arenaCamera.farClipPlane = 120f;
            arenaCamera.clearFlags = CameraClearFlags.SolidColor;
            arenaCamera.backgroundColor = Ink;
            arenaCamera.allowDynamicResolution = false;
            arenaCamera.allowMSAA = true;
            arenaCamera.transform.rotation = Quaternion.Euler(CameraPitch, 0f, 0f);
            arenaCamera.transform.position = CameraRestPosition(CameraFocus);
        }

        private Vector3 CameraRestPosition(Vector3 focus) =>
            focus - Quaternion.Euler(CameraPitch, 0f, 0f) * Vector3.forward * FramedCameraDistance();

        /// <summary>
        /// Pulls the camera back on narrow screens (4:3, resized browser windows) so
        /// the deck is never cropped; wide screens are limited by the deck's depth.
        /// </summary>
        private float FramedCameraDistance()
        {
            var aspect = arenaCamera != null && arenaCamera.aspect > 0.01f ? arenaCamera.aspect : 16f / 9f;
            var halfVertical = Mathf.Tan(CameraFieldOfView * 0.5f * Mathf.Deg2Rad);
            var forWidth = CameraHalfWidthToFrame / (halfVertical * aspect);
            var forDepth = CameraHalfDepthToFrame * Mathf.Sin(CameraPitch * Mathf.Deg2Rad) / halfVertical;
            return Mathf.Max(forWidth, forDepth);
        }

        private void BuildLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("4F6E68");
            RenderSettings.ambientEquatorColor = Hex("1C2B29");
            RenderSettings.ambientGroundColor = Hex("080D0C");
            RenderSettings.ambientIntensity = 1.1f;

            var keyObject = new GameObject("Operative Key Light");
            keyObject.transform.SetParent(transform, false);
            keyObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            var key = keyObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = Hex("DDF3EE");
            key.intensity = 2.3f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.85f;
            key.shadowBias = 0.03f;
            key.shadowNormalBias = 0.25f;

            var rimObject = new GameObject("Hostile Rim Light");
            rimObject.transform.SetParent(transform, false);
            rimObject.transform.rotation = Quaternion.Euler(62f, 145f, 0f);
            var rim = rimObject.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = Hex("FF555E");
            rim.intensity = 0.55f;
            rim.shadows = LightShadows.None;
        }

        private void BuildArena()
        {
            CreatePrimitive(PrimitiveType.Cube, "Tactical Arena Deck", transform,
                new Vector3(0f, -0.16f, 0f), new Vector3(18f, 0.32f, 10.2f), floorMaterial);


            BuildArenaPerimeter();
            BuildArenaProps();

            // These are physical raised cover blocks; their bounds also drive movement,
            // projectile collision, and enemy line-of-sight.
            AddCoverBlock("North Barricade", new Vector3(-0.85f, 0f, 1.65f), new Vector3(3.0f, TactiPulseArenaConfig.CoverHeight, 0.92f));
            AddCoverBlock("West Barricade", new Vector3(-3.45f, 0f, -0.55f), new Vector3(0.92f, TactiPulseArenaConfig.CoverHeight, 2.05f));
            AddCoverBlock("South Barricade", new Vector3(2.35f, 0f, -1.55f), new Vector3(2.85f, TactiPulseArenaConfig.CoverHeight, 0.92f));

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
            // Thin emissive edges outline the block; the lit graphite top keeps its volume.
            const float trim = 0.035f;
            var top = size.y + 0.015f;
            for (var sign = -1; sign <= 1; sign += 2)
            {
                CreatePrimitive(PrimitiveType.Cube, $"{label} Signal Trim", transform,
                    center + new Vector3(0f, top, sign * (size.z - trim) * 0.5f),
                    new Vector3(size.x, 0.03f, trim), coverTrimMaterial);
                CreatePrimitive(PrimitiveType.Cube, $"{label} Signal Trim", transform,
                    center + new Vector3(sign * (size.x - trim) * 0.5f, top, 0f),
                    new Vector3(trim, 0.03f, size.z), coverTrimMaterial);
            }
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

        private const float OperativeHeight = 1.78f;
        private const float HostileHeight = 1.72f;
        // Where the rifle sits relative to the right hand, in the character's aim frame.
        private static readonly Vector3 RifleGrip = new(0.02f, 0.08f, 0.07f);

        private void BuildPlayer()
        {
            var root = new GameObject("TactiPulse Operative");
            root.transform.SetParent(transform);
            root.transform.position = TactiPulseArenaConfig.PlayerSpawn;
            player = root.transform;
            playerVisual = CreateCharacterModel(root.transform, "Operative 3D Character",
                Resources.Load<GameObject>("Characters/Superhero_Male_FullBody"), OperativeHeight, operativeSuitMaterial);
            weapon = BuildRifle("Operative Pulse Rifle", root.transform, mintMaterial);
            weapon.localScale = Vector3.one * 0.85f;
            playerRig = RigCharacter(root.transform, playerVisual, weapon, playerMaterial, mintMaterial);
            playerMuzzle = weapon.Find("Rifle Muzzle Point");
            playerRig.Footstep += (position, speed) => FootstepFeedback(position, speed, true);
        }

        /// <summary>Armour on the humanoid's bones, the weapon in its hand and the animation rig.</summary>
        private TactiPulseCharacterRig RigCharacter(Transform root, Transform model, Transform rifle,
            Material plate, Material visor)
        {
            var animator = model != null ? model.GetComponentInChildren<Animator>() : null;
            if (animator != null && animator.isHuman) AttachArmour(root, animator, plate, visor);
            var rig = root.gameObject.AddComponent<TactiPulseCharacterRig>();
            rig.Initialize(animator, art, rifle, RifleGrip);
            return rig;
        }

        /// <summary>
        /// Built in the bind pose, facing the root's forward, then parented to the
        /// bones so the plates follow every animation.
        /// </summary>
        private void AttachArmour(Transform root, Animator animator, Material plate, Material visor)
        {
            var forward = root.forward;
            var up = Vector3.up;
            var rotation = root.rotation;
            void Piece(HumanBodyBones bone, string label, PrimitiveType type, Vector3 offset, Vector3 size, Material material)
            {
                var anchor = animator.GetBoneTransform(bone);
                if (anchor == null) return;
                var piece = CreatePrimitive(type, label, transform, Vector3.zero, size, material);
                piece.transform.SetPositionAndRotation(anchor.position + rotation * offset, rotation);
                piece.transform.SetParent(anchor, true);
            }
            var chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            Piece(HumanBodyBones.Head, "Armour Helmet", PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0.005f), new Vector3(0.27f, 0.25f, 0.29f), plate);
            Piece(HumanBodyBones.Head, "Armour Visor", PrimitiveType.Cube, new Vector3(0f, 0.085f, 0.125f), new Vector3(0.2f, 0.055f, 0.06f), visor);
            Piece(chest, "Armour Chest Rig", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.1f), new Vector3(0.38f, 0.34f, 0.12f), plate);
            Piece(chest, "Armour Chest Signal", PrimitiveType.Cube, new Vector3(0.09f, 0.08f, 0.165f), new Vector3(0.07f, 0.03f, 0.02f), visor);
            Piece(chest, "Armour Backpack", PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.15f), new Vector3(0.32f, 0.36f, 0.15f), plate);
            Piece(HumanBodyBones.LeftUpperArm, "Armour Shoulder Pad", PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), new Vector3(0.17f, 0.12f, 0.18f), plate);
            Piece(HumanBodyBones.RightUpperArm, "Armour Shoulder Pad", PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), new Vector3(0.17f, 0.12f, 0.18f), plate);
            Piece(HumanBodyBones.Hips, "Armour Belt", PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.01f), new Vector3(0.36f, 0.09f, 0.25f), plate);
            Piece(HumanBodyBones.LeftLowerLeg, "Armour Knee", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.06f), new Vector3(0.12f, 0.14f, 0.06f), plate);
            Piece(HumanBodyBones.RightLowerLeg, "Armour Knee", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.06f), new Vector3(0.12f, 0.14f, 0.06f), plate);
        }

        private Transform BuildRifle(string label, Transform parent, Material accent)
        {
            var rifle = new GameObject(label).transform;
            rifle.SetParent(parent, false);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Receiver", rifle, new Vector3(0f, 0.015f, 0.015f),
                new Vector3(0.17f, 0.14f, 0.34f), gunMetalMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Barrel", rifle, new Vector3(0f, 0.025f, 0.29f),
                new Vector3(0.065f, 0.065f, 0.34f), gunBarrelMaterial);
            CreatePrimitive(PrimitiveType.Cylinder, "Rifle Muzzle", rifle, new Vector3(0f, 0.025f, 0.48f),
                new Vector3(0.085f, 0.065f, 0.085f), gunBarrelMaterial).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Stock", rifle, new Vector3(0f, 0f, -0.22f),
                new Vector3(0.14f, 0.11f, 0.15f), gunMetalMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Top Rail", rifle, new Vector3(0f, 0.095f, 0.04f),
                new Vector3(0.09f, 0.035f, 0.25f), gunBarrelMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Sight", rifle, new Vector3(0f, 0.15f, 0.13f),
                new Vector3(0.045f, 0.08f, 0.055f), accent);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Grip", rifle, new Vector3(0f, -0.105f, -0.075f),
                new Vector3(0.105f, 0.19f, 0.11f), gunMetalMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Foregrip", rifle, new Vector3(-0.17f, -0.08f, 0.16f),
                new Vector3(0.085f, 0.16f, 0.09f), gunMetalMaterial);
            CreatePrimitive(PrimitiveType.Cube, "Rifle Energy Cell", rifle, new Vector3(0.09f, 0.015f, 0.025f),
                new Vector3(0.018f, 0.07f, 0.2f), accent);
            var muzzle = new GameObject("Rifle Muzzle Point").transform;
            muzzle.SetParent(rifle, false);
            muzzle.localPosition = new Vector3(0f, 0.025f, 0.53f);
            return rifle;
        }

        private Transform CreateCharacterModel(Transform owner, string label, GameObject prefab, float height,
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
                if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            // Scale by height only: the imported bind pose is a T-pose, as wide as it is tall.
            var bounds = CombinedBounds(renderers);
            instance.transform.localScale *= height / Mathf.Max(0.01f, bounds.size.y);
            bounds = CombinedBounds(renderers);
            instance.transform.position += Vector3.up * (owner.position.y - bounds.min.y);
            return instance.transform;
        }

        private void ArmHostile(Enemy enemy)
        {
            var rifle = BuildRifle("Hostile Rifle", enemy.Root, redMaterial);
            rifle.localScale = Vector3.one * 0.85f;
            enemy.Muzzle = rifle.Find("Rifle Muzzle Point");
            enemy.Rig = RigCharacter(enemy.Root, enemy.Visual, rifle, enemyArmourMaterial, redMaterial);
            enemy.Rig.Footstep += (position, speed) => FootstepFeedback(position, speed, false);
            enemy.Renderers = enemy.Root.GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>Feeds gameplay state to the animation rigs and retires fallen hostiles after their death animation.</summary>
        private void UpdateCharacterMotion()
        {
            var executing = runClock.Phase == RunPhase.Execute;
            if (playerRig != null)
            {
                playerRig.Velocity = executing ? playerGroundVelocity : Vector3.zero;
                playerRig.Aiming = executing;
                playerRig.Recoil = reticleKick;
            }
            foreach (var enemy in enemies)
            {
                if (enemy.Rig != null && enemy.Alive)
                {
                    enemy.Rig.Velocity = executing ? enemy.GroundVelocity : Vector3.zero;
                    enemy.Rig.Aiming = executing && enemy.HasClearShot;
                }
                if (enemy.Alive || enemy.DeathTimer <= 0f) continue;
                enemy.DeathTimer -= Time.deltaTime;
                if (enemy.DeathTimer <= 0f) enemy.Root.gameObject.SetActive(false);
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
            var mouse = Mouse.current;

            // Turn toward the aim quickly but not instantly, so the body visibly swings onto a target.
            var aim = AimDirection(move, mouse);
            if (aim.sqrMagnitude > 0.01f)
                player.rotation = Quaternion.RotateTowards(player.rotation, Quaternion.LookRotation(aim, Vector3.up),
                    TactiPulseArenaConfig.PlayerTurnRate * Time.deltaTime);

            // Accelerate and brake instead of snapping to speed; moving away from the aim is slower.
            var maxSpeed = TactiPulseArenaConfig.PlayerMoveSpeed * TactiPulseLocomotion.SpeedScale(player.forward, move);
            var rate = move.sqrMagnitude > 0.01f ? TactiPulseArenaConfig.PlayerAcceleration : TactiPulseArenaConfig.PlayerDeceleration;
            playerVelocity = Vector3.MoveTowards(playerVelocity, move * maxSpeed, rate * Time.deltaTime);
            var start = player.position;
            var step = playerVelocity * Time.deltaTime;
            var target = start + step;
            // Slide along cover rather than stopping dead when only one axis is blocked.
            if (!TryMovePlayer(target) && !TryMovePlayer(new Vector3(target.x, start.y, start.z)))
                TryMovePlayer(new Vector3(start.x, start.y, target.z));
            var actual = player.position - start;
            if (Mathf.Abs(actual.x) < Mathf.Abs(step.x) * 0.5f) playerVelocity.x = 0f;
            if (Mathf.Abs(actual.z) < Mathf.Abs(step.z) * 0.5f) playerVelocity.z = 0f;
            playerGroundVelocity = Time.deltaTime > 0f ? actual / Time.deltaTime : Vector3.zero;
            playerIsMoving = actual.sqrMagnitude > 1e-7f;

            // The red projection is a damaging field, not solid cover.  Suit
            // energy drains continuously for as long as the operative remains
            // anywhere inside its visible boundary.
            if (InsideHazard(player.position))
            {
                TakeDamage(TactiPulseArenaConfig.HazardEnergyPerSecond * Time.deltaTime, false);
                impactTimer = Mathf.Max(impactTimer, 0.055f);
            }

            TryParry(keyboard, mouse);

            if ((keyboard.spaceKey.isPressed || keyboard.fKey.isPressed ||
                 (mouse != null && mouse.leftButton.isPressed)) && shotCooldown <= 0f)
            {
                shotCooldown = TactiPulseArenaConfig.PlayerShotCooldown;
                reticleKick = 1f;
                var origin = playerMuzzle != null ? playerMuzzle.position : weapon.position + player.forward * 0.7f;
                SpawnPulse(origin, player.forward, true, shooter: player);
                playerRig?.Fire();
            }

            if ((player.position - TactiPulseArenaConfig.ExtractionTriggerPosition).sqrMagnitude <
                TactiPulseArenaConfig.ExtractionTriggerRadiusSquared && ActiveEnemyCount == 0)
                missionComplete = true;
        }

        /// <summary>Moves the operative if the spot is on the deck and free; true when it moved.</summary>
        private bool TryMovePlayer(Vector3 candidate)
        {
            // Keep the whole character silhouette inside the illuminated deck,
            // not merely its ground pivot inside the outer HUD frame.
            candidate.x = Mathf.Clamp(candidate.x, TactiPulseArenaConfig.PlayerMinX, TactiPulseArenaConfig.PlayerMaxX);
            candidate.z = Mathf.Clamp(candidate.z, TactiPulseArenaConfig.PlayerMinZ, TactiPulseArenaConfig.PlayerMaxZ);
            // Allow escaping when sliding cover moves onto the operative.
            if ((Blocked(candidate) && !Blocked(player.position)) || CrowdedByUnit(candidate, player)) return false;
            player.position = candidate;
            return true;
        }

        /// <summary>
        /// The mouse aims while it is in use (moved or clicked in the last few seconds);
        /// otherwise the operative aims where it walks, so keyboard-only play still works.
        /// </summary>
        private Vector3 AimDirection(Vector3 move, Mouse mouse)
        {
            if (aimOverrideForTests.HasValue) return aimOverrideForTests.Value;
            if (mouse != null)
            {
                var position = mouse.position.ReadValue();
                if ((position - lastMousePosition).sqrMagnitude > 4f || mouse.leftButton.isPressed || mouse.rightButton.isPressed)
                    mouseAimTimer = 2.5f;
                lastMousePosition = position;
                mouseAimTimer -= Time.deltaTime;
                if (mouseAimTimer > 0f)
                {
                    var ray = arenaCamera.ScreenPointToRay(position);
                    // Aim on the plane the bolts travel in, so the cursor over a hostile's
                    // body points at that body rather than at the floor behind it.
                    var aimHeight = weapon != null ? weapon.position.y : 0f;
                    var plane = new Plane(Vector3.up, new Vector3(0f, aimHeight, 0f));
                    if (plane.Raycast(ray, out var distance))
                    {
                        var direction = ray.GetPoint(distance) - player.position;
                        direction.y = 0f;
                        if (direction.sqrMagnitude > 0.05f) return direction.normalized;
                    }
                }
            }
            return move.sqrMagnitude > 0.01f ? move : player.forward;
        }

        private bool Blocked(Vector3 point)
        {
            return TactiPulseCombatRules.Contains(coverBounds, point, 0f);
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
                var before = enemy.Root.position;

                // Patrol between authored arena-safe points.  This produces
                // unmistakable movement while preventing enemies from walking
                // through the same cover volumes that stop bullets.
                if (enemy.PatrolPoints != null && enemy.PatrolPoints.Length > 1)
                {
                    var patrolTarget = enemy.PatrolPoints[enemy.PatrolIndex];
                    // Ease into the patrol speed and through corners instead of moving at a constant rate.
                    enemy.CurrentSpeed = Mathf.MoveTowards(enemy.CurrentSpeed, enemy.MoveSpeed,
                        TactiPulseArenaConfig.HostileAcceleration * Time.deltaTime);
                    var next = Vector3.MoveTowards(enemy.Root.position, patrolTarget, enemy.CurrentSpeed * Time.deltaTime);
                    var patrolDirection = next - enemy.Root.position;
                    next.x = Mathf.Clamp(next.x, -8.0f, 8.0f);
                    next.z = Mathf.Clamp(next.z, -4.75f, 4.75f);
                    if (!Blocked(next) && !CrowdedByUnit(next, enemy.Root))
                    {
                        enemy.Root.position = next;
                        enemy.Moving = patrolDirection.sqrMagnitude > 0.0001f;
                        if (patrolDirection.sqrMagnitude > 0.0001f) enemy.TravelDirection = patrolDirection.normalized;
                    }
                    else
                    {
                        enemy.PatrolIndex = (enemy.PatrolIndex + 1) % enemy.PatrolPoints.Length;
                        enemy.CurrentSpeed = 0f;
                    }
                    if ((enemy.Root.position - patrolTarget).sqrMagnitude < 0.08f)
                    {
                        enemy.PatrolIndex = (enemy.PatrolIndex + 1) % enemy.PatrolPoints.Length;
                        enemy.CurrentSpeed *= 0.35f;
                    }
                }
                enemy.GroundVelocity = Time.deltaTime > 0f ? (enemy.Root.position - before) / Time.deltaTime : Vector3.zero;

                var toPlayer = player.position - enemy.Root.position;
                toPlayer.y = 0f;
                var clearShot = !TryGetCoverHit(enemy.Root.position, player.position, out var coverHit);
                enemy.HasClearShot = clearShot;
                if (enemy.TargetLine != null)
                {
                    enemy.TargetLine.enabled = true;
                    enemy.TargetLine.SetPosition(0, enemy.Root.position + Vector3.up * 0.09f);
                    enemy.TargetLine.SetPosition(1, (clearShot ? player.position : coverHit) + Vector3.up * 0.09f);
                    var warning = 0.12f + Mathf.PingPong(elapsed * 0.16f, 0.08f);
                    enemy.TargetLine.startColor = Red.WithAlpha(clearShot ? warning : warning * 0.35f);
                    enemy.TargetLine.endColor = Red.WithAlpha(0.015f);
                }
                // Track the operative while it is exposed, otherwise look where it walks; the legs
                // follow the patrol either way, so hostiles strafe while they aim.
                var facing = clearShot && toPlayer.sqrMagnitude > 0.05f ? toPlayer.normalized : enemy.TravelDirection;
                if (facing.sqrMagnitude > 0.01f)
                    enemy.Root.rotation = Quaternion.RotateTowards(enemy.Root.rotation, Quaternion.LookRotation(facing, Vector3.up),
                        TactiPulseArenaConfig.HostileTurnRate * Time.deltaTime);
                enemy.FireTimer -= Time.deltaTime;
                if (enemy.FireTimer > 0f || toPlayer.sqrMagnitude < 0.01f || !clearShot) continue;
                // Hold the shot until the rifle is actually on target.
                if (!TactiPulseLocomotion.IsFacing(enemy.Root.forward, toPlayer, TactiPulseArenaConfig.HostileFireCone)) continue;
                enemy.FireTimer = Stage.EnemyFireInterval * profile.FireIntervalScale + Random.Range(0f, 0.5f);
                enemy.ShotCount++;
                var parryable = Stage.ParryEveryNthShot > 0 && enemy.ShotCount % Stage.ParryEveryNthShot == 0;
                var origin = enemy.Muzzle != null ? enemy.Muzzle.position + toPlayer.normalized * 0.05f
                    : enemy.Root.position + Vector3.up * 0.9f + toPlayer.normalized * 0.55f;
                enemy.Rig?.Fire();
                SpawnPulse(origin, toPlayer.normalized,
                    false, parryable, Stage.EnemyProjectileSpeed * profile.ProjectileSpeedScale, enemy.Root);
            }
        }

        private void SpawnPulse(Vector3 origin, Vector3 direction, bool friendly, bool parryable = false, float speed = 0f,
            Transform shooter = null)
        {
            // Narrow, fast bolts readable from the tactical camera. Pulses and their
            // materials are pooled: nothing is allocated per shot.
            var projectileColor = friendly ? Hex("FFF1C2") : parryable ? Cyan : Hex("FF493D");
            var pulse = TakePulse(friendly, parryable);
            pulse.Root.SetPositionAndRotation(origin, Quaternion.LookRotation(direction, Vector3.up));
            // Parryable shots are larger as well as cyan, so colour is never the only signal.
            pulse.Root.localScale = parryable ? new Vector3(0.09f, 0.09f, 0.32f) : new Vector3(0.035f, 0.035f, friendly ? 0.24f : 0.2f);
            pulse.Renderer.sharedMaterial = SharedMaterial(friendly ? "Operative Tracer" : "Hostile Tracer", projectileColor, 2.1f);
            var trail = pulse.Trail;
            trail.time = friendly ? 0.085f : 0.12f;
            trail.startWidth = friendly ? 0.045f : 0.055f;
            trail.sharedMaterial = SharedLineMaterial(Color.white);
            trail.startColor = projectileColor.WithAlpha(0.95f);
            trail.endColor = projectileColor.WithAlpha(0f);
            trail.Clear();
            MuzzleFeedback(origin, direction, shooter, friendly, parryable);
            pulse.Velocity = direction * (speed > 0f ? speed : friendly ? 16f : 10f);
            pulse.Life = 1.6f;
            pulse.Friendly = friendly;
            pulse.Parryable = parryable;
            pulses.Add(pulse);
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
                    ImpactFeedback(pulse.Root.position, -pulse.Velocity.normalized, Hex("FFD27A"), 12, false);
                    ReleasePulse(pulse);
                    pulses.RemoveAt(i);
                    continue;
                }
                var remove = pulse.Life <= 0f || Mathf.Abs(pulse.Root.position.x) > 10f || Mathf.Abs(pulse.Root.position.z) > 7f;
                if (coverBlocked)
                {
                    var normal = CoverNormal(coverHit, pulse.Velocity);
                    SpawnAirBurst(coverHit + normal * 0.03f, pulse.Friendly ? Hex("FFD27A") : Hex("FF6A3D"), 0.12f, 2.2f,
                        lightRange: 1.6f, lightIntensity: 2.5f);
                    ImpactFeedback(coverHit, normal, pulse.Friendly ? Hex("FFC266") : Hex("FF5A3A"), 16, true);
                    remove = true;
                }
                if (!remove && pulse.Friendly)
                {
                    foreach (var enemy in enemies)
                    {
                        // Bolts fly at rifle height over a floor-level pivot: test on the ground plane.
                        if (!enemy.Alive || !TactiPulseCombatRules.WithinFlatRadius(enemy.Root.position,
                                pulse.Root.position, HostileHitRadius)) continue;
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
                            ImpactFeedback(pulse.Root.position, -pulse.Velocity.normalized, Hex("FF6A3D"), 26, false);
                            enemy.DeathTimer = 2.2f;
                            if (enemy.Rig != null) enemy.Rig.Die();
                            else enemy.Root.gameObject.SetActive(false);
                        }
                        else
                        {
                            enemy.Rig?.Hit();
                            SpawnAirBurst(pulse.Root.position + Vector3.up * 0.15f, Red, 0.075f, 0.55f);
                            ImpactFeedback(pulse.Root.position, -pulse.Velocity.normalized, Hex("FF7A4A"), 12, false);
                        }
                        SpawnAirBurst(pulse.Root.position, Hex("FFF2D0"), 0.18f, 3.8f);
                        remove = true;
                        break;
                    }
                }
                else if (!remove && !pulse.Friendly && (player.position + Vector3.up - pulse.Root.position).sqrMagnitude < 0.65f)
                {
                    TakeDamage(TactiPulseArenaConfig.HostileProjectileDamage, true);
                    playerRig?.Hit();
                    audio.Play(Sfx.PlayerHit);
                    AddTrauma(0.35f);
                    impactTimer = 0.3f;
                    SpawnAirBurst(player.position + Vector3.up * 0.42f, Red, 0.075f, 0.5f);
                    ImpactFeedback(pulse.Root.position, -pulse.Velocity.normalized, Hex("FF5A3A"), 12, false);
                    remove = true;
                }
                if (!remove) continue;
                ReleasePulse(pulse);
                pulses.RemoveAt(i);
            }
        }

        private void UpdateCamera()
        {
            if (arenaCamera == null || player == null) return;
            var focus = CameraFocus + new Vector3(player.position.x * CameraFollow, 0f, player.position.z * CameraFollow);
            var target = CameraRestPosition(focus);
            var settled = arenaCamera.transform.position - appliedShake;
            arenaCamera.transform.position = Vector3.Lerp(settled, target, Time.deltaTime * 2f) + shakeOffset;
            appliedShake = shakeOffset;
            arenaCamera.transform.rotation = Quaternion.Euler(CameraPitch, 0f, 0f);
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
            line.material = MakeLineMaterial(Color.white);
            return line;
        }

        private Material MakeLineMaterial(Color color)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            return new Material(shader) { color = color };
        }

        private void SpawnCombatFx(Vector3 position, Color color, float size, float growth)
        {
            var fx = TakeFx(FxKind.Ring);
            fx.Root.SetPositionAndRotation(new Vector3(position.x, 0.075f, position.z), Quaternion.identity);
            fx.Root.localScale = new Vector3(size, 0.008f, size);
            fx.Life = fx.MaxLife = 0.34f;
            fx.Growth = growth;
            fx.Color = color * 1.45f;
            combatFx.Add(fx);
        }

        private void SpawnAirBurst(Vector3 position, Color color, float size, float growth,
            float lightRange = 0.72f, float lightIntensity = 1.8f)
        {
            var fx = TakeFx(FxKind.Burst);
            fx.Root.SetPositionAndRotation(position, Quaternion.identity);
            fx.Root.localScale = Vector3.one * size;
            fx.Life = fx.MaxLife = 0.095f;
            fx.Growth = growth;
            fx.Color = color * 2.26f;
            fx.Light.color = color;
            fx.Light.range = lightRange;
            fx.BaseIntensity = lightIntensity * FlashScale;
            fx.Light.intensity = fx.BaseIntensity;
            combatFx.Add(fx);
        }

        private void UpdateCombatFx()
        {
            for (var i = combatFx.Count - 1; i >= 0; i--)
            {
                var fx = combatFx[i];
                fx.Life -= Time.deltaTime;
                fx.Root.localScale += new Vector3(fx.Growth, fx.Kind == FxKind.Burst ? fx.Growth : 0f, fx.Growth) * Time.deltaTime;
                var fade = Mathf.Clamp01(fx.Life / fx.MaxLife);
                SetFxColor(fx.Renderer, fx.Color * fade);
                if (fx.Light != null) fx.Light.intensity = fx.BaseIntensity * fade;
                if (fx.Life > 0f) continue;
                ReleaseFx(fx);
                combatFx.RemoveAt(i);
            }
            UpdateScorchMarks();
            UpdateDelayedSfx();
            UpdateCameraKick();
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
            // Anchor above the head so the tag never covers the standing character.
            var screen = arenaCamera.WorldToScreenPoint(target.position + Vector3.up * WorldLabelHeight);
            if (screen.z <= 0f) return;
            var x = screen.x / scale;
            var y = height - screen.y / scale;
            var rect = new Rect(Mathf.Clamp(x - 58f, 24f, width - 140f), Mathf.Clamp(y - 22f, 72f, height - 142f), 116f, 18f);
            var previous = GUI.color;
            GUI.color = color;
            // White text so GUI.color gives the exact signal colour instead of tinting mint text.
            worldLabelStyle ??= new GUIStyle(microStyle) { normal = { textColor = Color.white } };
            GUI.Label(rect, label, worldLabelStyle);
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
