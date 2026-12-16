using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TactiPulse
{
    /// <summary>
    /// Phase 1 vertical slice: preview one arena, execute a route through cover and
    /// a timed hazard, then report a win or loss and support a full replay.
    /// </summary>
    public sealed class TactiPulsePrototype : MonoBehaviour
    {
        private enum RunState { Preview, Execute, Results }
        private enum ResultReason { None, CoreSecured, TimeExpired, EnergyDepleted }

        // Exact reference palette: pale green, critical red, signal lime, near-black.
        private static readonly Color DeepInk = Hex("040C09");
        private static readonly Color PanelBlack = Hex("07110D");
        private static readonly Color AnalysisMint = Hex("4AC792");
        private static readonly Color PlayerCyan = Hex("8DE6CB");
        private static readonly Color ObjectiveGold = Hex("80BA01");
        private static readonly Color DangerCoral = Hex("C92022");
        private static readonly Color SoftWhite = Hex("EEF2EF");
        private static readonly Color MutedSlate = Hex("315247");
        private static readonly Vector2 PlayerStart = new(-6.7f, -2.8f);
        private static readonly Vector2 CorePosition = new(6.45f, 2.65f);

        [Header("Round timing")]
        [SerializeField] private float previewDuration = 3f;
        [SerializeField] private float executeDuration = 22f;
        [SerializeField] private float movementSpeed = 5.3f;

        [Header("Player and hazard")]
        [SerializeField] private int maxEnergy = 3;
        [SerializeField] private float playerRadius = 0.34f;
        [SerializeField] private float hazardCycleDuration = 3.1f;
        [SerializeField] private float hazardWarningDuration = 0.9f;
        [SerializeField] private float hazardActiveDuration = 0.6f;

        private readonly List<Renderer> previewOnly = new();
        private readonly List<LineRenderer> previewLines = new();
        private readonly List<Rect> coverBounds = new();
        private readonly List<Renderer> coverRenderers = new();
        private readonly List<LineRenderer> coverEdges = new();
        private readonly List<Hostile> hostiles = new();
        private readonly List<Projectile> projectiles = new();

        private Camera mainCamera;
        private Transform player;
        private Transform core;
        private Renderer playerRenderer;
        private Renderer coreRenderer;
        private Renderer coreGlowRenderer;
        private Hazard hazard;
        private Material lineMaterial;
        private Material deckMaterial;
        private Material plateMaterial;
        private Material coverMaterial;
        private Material mintMaterial;
        private Material enemyMaterial;
        private Material objectiveMaterial;
        private Transform playerVisual;
        private Vector3 playerVisualBasePosition;

        private RunState state;
        private ResultReason resultReason;
        private float stateTimer;
        private float stateElapsed;
        private float hazardCycleTimer;
        private float damageFeedbackTimer;
        private int energy;

        private GUIStyle eyebrowStyle;
        private GUIStyle eyebrowStyleCentered;
        private GUIStyle timerStyle;
        private GUIStyle bodyStyle;
        private GUIStyle bodyStyleCentered;
        private GUIStyle resultTitleStyle;
        private GUIStyle resultReasonStyle;
        private GUIStyle microStyle;
        private GUIStyle hudNumberStyle;
        private Texture2D whiteTexture;
        private Texture2D diamondTexture;
        private Font oswaldFont;
        private float uiWidth;
        private float uiHeight;
        private bool runtimeReady;
        private bool playerIsMoving;

        private sealed class Hostile
        {
            public Transform Transform;
            public Renderer Renderer;
            public LineRenderer AimLine;
            public Transform Visual;
            public Vector3 VisualBasePosition;
            public Vector2 SpawnPosition;
            public float ShotTimer;
            public float ShotInterval;
            public float Phase;
        }

        private sealed class Projectile
        {
            public Transform Transform;
            public Renderer Renderer;
            public Vector2 Velocity;
            public float Life;
        }

        private sealed class Hazard
        {
            public Transform Transform;
            public Renderer Ring;
            public Renderer Marker;
            public float Radius;
            public bool DamageAcceptedThisCycle;
            public bool IsWarning;
            public bool IsActive;
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            BuildPrototype();
            if (runtimeReady) StartRun();
        }

        private void Update()
        {
            if (!runtimeReady || hazard == null || hazard.Ring == null || hazard.Marker == null ||
                player == null || core == null)
            {
                return;
            }

            ReadInput();
            UpdateState();
            UpdateHazard();
            UpdateHostiles();
            UpdateProjectiles();
            UpdateCoreFeedback();
            UpdateCharacterMotion();
            damageFeedbackTimer = Mathf.Max(0f, damageFeedbackTimer - Time.deltaTime);
        }

        private void BuildPrototype()
        {
            mainCamera = Camera.main;
            if (mainCamera == null)
            {
                var cameraObject = new GameObject("Main Camera");
                mainCamera = cameraObject.AddComponent<Camera>();
                cameraObject.tag = "MainCamera";
            }

            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 5.35f;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 120f;
            mainCamera.transform.position = new Vector3(0f, 18f, -3.8f);
            mainCamera.transform.rotation = Quaternion.Euler(78f, 0f, 0f);
            mainCamera.backgroundColor = DeepInk;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;

            if (Shader.Find("Universal Render Pipeline/Lit") == null && Shader.Find("Standard") == null)
            {
                Debug.LogError("TactiPulse requires a lit 3D shader.");
                enabled = false;
                return;
            }

            BuildMaterials();
            BuildLighting();
            BuildEnvironment();
            BuildArenaFrame();
            BuildGrid();
            BuildCover();
            BuildRoutePreview();
            BuildHazard();
            BuildPlayer();
            BuildHostiles();
            BuildCore();
            runtimeReady = true;
        }

        private void BuildMaterials()
        {
            deckMaterial = MakeLitMaterial("Prototype Tactical Deck", Hex("0B1513"), 0.22f, 0.48f);
            plateMaterial = MakeLitMaterial("Prototype Deck Plate", Hex("14211E"), 0.38f, 0.52f);
            coverMaterial = MakeLitMaterial("Prototype Armor", Hex("40504B"), 0.58f, 0.5f);
            enemyMaterial = MakeLitMaterial("Prototype Hostile Armor", Hex("8B2428"), 0.12f, 0.34f);
            objectiveMaterial = MakeLitMaterial("Prototype Objective", ObjectiveGold, 0.24f, 0.62f);
            mintMaterial = MakeMaterial("Prototype Mint Signal", AnalysisMint, 0.8f);
            lineMaterial = MakeMaterial("Prototype Signal Lines", AnalysisMint, 0.7f);
        }

        private void BuildLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("71998D");
            RenderSettings.ambientEquatorColor = Hex("1B302B");
            RenderSettings.ambientGroundColor = Hex("07110E");
            RenderSettings.ambientIntensity = 0.78f;

            var lightObject = new GameObject("Prototype Arena Key Light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Hex("B9F5E2");
            light.intensity = 1.5f;
            light.shadows = LightShadows.Soft;
        }

        private void BuildEnvironment()
        {
            CreateMesh(PrimitiveType.Cube, "Tactical Prototype Deck", new Vector3(0f, -0.18f, 0f),
                new Vector3(16.4f, 0.36f, 8.6f), deckMaterial);
            CreateDeckPlate("Deck Plate West", new Vector2(-5.2f, -0.45f), new Vector2(4.5f, 5.9f), -8f);
            CreateDeckPlate("Deck Plate Mid", new Vector2(-0.55f, 0.15f), new Vector2(4.25f, 6.8f), 7f);
            CreateDeckPlate("Deck Plate East", new Vector2(4.8f, -0.15f), new Vector2(4.7f, 6.1f), -5f);

            for (var x = -7; x <= 7; x += 2)
                CreateMesh(PrimitiveType.Cube, "Deck Inlay", new Vector3(x, 0.012f, 0f),
                    new Vector3(0.025f, 0.012f, 8.05f), MakeMaterial("Deck Seam", Hex("1A302A"), 0.08f));
            for (var z = -3; z <= 3; z += 2)
                CreateMesh(PrimitiveType.Cube, "Deck Inlay", new Vector3(0f, 0.012f, z),
                    new Vector3(16.1f, 0.012f, 0.025f), MakeMaterial("Deck Seam", Hex("1A302A"), 0.08f));

            BuildEnvironmentProps();
            var dust = new[]
            {
                new Vector2(-6.9f, 3.15f), new Vector2(-5.8f, 2.55f), new Vector2(-4.3f, -3.1f),
                new Vector2(-3.6f, 3.35f), new Vector2(-1.7f, -2.85f), new Vector2(-0.4f, 2.9f),
                new Vector2(0.8f, -3.25f), new Vector2(2.1f, 3.4f), new Vector2(3.5f, -2.8f),
                new Vector2(5.2f, 3.1f), new Vector2(6.65f, -2.15f), new Vector2(7.1f, 1.7f)
            };
            for (var i = 0; i < dust.Length; i++)
            {
                var size = i % 3 == 0 ? 0.045f : 0.025f;
                CreateMesh(PrimitiveType.Cube, $"Signal Dust {i:00}", ToWorld(dust[i], 0.025f),
                    new Vector3(size, size, size), mintMaterial);
            }
        }

        private void BuildEnvironmentProps()
        {
            SpawnModel(Resources.Load<GameObject>("SciFiKit/Props/Prop_Crate3"), "Northwest Supply Crate",
                new Vector2(-7.35f, 3.55f), new Vector3(0.9f, 0.9f, 0.9f), coverMaterial);
            SpawnModel(Resources.Load<GameObject>("SciFiKit/Props/Prop_Computer"), "Northeast Control Console",
                new Vector2(7.35f, 3.5f), new Vector3(0.95f, 1.1f, 0.75f), plateMaterial);
            SpawnModel(Resources.Load<GameObject>("SciFiKit/Props/Prop_Barrel_Large"), "Southwest Fuel Drum",
                new Vector2(-7.35f, -3.5f), new Vector3(0.85f, 1.1f, 0.85f), enemyMaterial);
            SpawnModel(Resources.Load<GameObject>("SciFiKit/Props/Prop_Crate4"), "Southeast Supply Crate",
                new Vector2(7.35f, -3.5f), new Vector3(0.9f, 0.9f, 0.9f), coverMaterial);
        }

        private void CreateDeckPlate(string objectName, Vector2 position, Vector2 scale, float rotation)
        {
            var shadow = CreateMesh(PrimitiveType.Cube, $"{objectName} Shadow", ToWorld(position + new Vector2(0.12f, -0.15f), 0.01f),
                new Vector3(scale.x, 0.025f, scale.y), MakeMaterial("Deck Plate Shadow", Color.black, 0f));
            shadow.transform.rotation = Quaternion.Euler(0f, rotation, 0f);
            var plate = CreateMesh(PrimitiveType.Cube, objectName, ToWorld(position, 0.025f),
                new Vector3(scale.x, 0.045f, scale.y), plateMaterial);
            plate.transform.rotation = Quaternion.Euler(0f, rotation, 0f);
            CreateLoopLine($"{objectName} Seam", RotatedRectanglePoints(position, scale, rotation),
                AnalysisMint.WithAlpha(0.24f), 0.018f, -14);
        }

        private void BuildArenaFrame()
        {
            CreateMesh(PrimitiveType.Cube, "North Arena Wall", new Vector3(0f, 0.34f, 4.28f),
                new Vector3(16.4f, 0.68f, 0.24f), plateMaterial);
            CreateMesh(PrimitiveType.Cube, "South Arena Wall", new Vector3(0f, 0.34f, -4.28f),
                new Vector3(16.4f, 0.68f, 0.24f), plateMaterial);
            CreateMesh(PrimitiveType.Cube, "East Arena Wall", new Vector3(8.08f, 0.34f, 0f),
                new Vector3(0.24f, 0.68f, 8.4f), plateMaterial);
            CreateMesh(PrimitiveType.Cube, "West Arena Wall", new Vector3(-8.08f, 0.34f, 0f),
                new Vector3(0.24f, 0.68f, 8.4f), plateMaterial);
            CreateMesh(PrimitiveType.Cube, "North Mint Light Strip", new Vector3(0f, 0.72f, 4.12f),
                new Vector3(15.8f, 0.04f, 0.035f), mintMaterial);
            CreateMesh(PrimitiveType.Cube, "South Mint Light Strip", new Vector3(0f, 0.72f, -4.12f),
                new Vector3(15.8f, 0.04f, 0.035f), mintMaterial);

            CreateLoopLine("Arena Border", new[]
            {
                new Vector3(-8.2f, -4.35f), new Vector3(8.2f, -4.35f),
                new Vector3(8.2f, 4.35f), new Vector3(-8.2f, 4.35f)
            }, MutedSlate.WithAlpha(0.62f), 0.05f);
            CreateLoopLine("Inner Keyline", new[]
            {
                new Vector3(-7.92f, -4.06f), new Vector3(7.92f, -4.06f),
                new Vector3(7.92f, 4.06f), new Vector3(-7.92f, 4.06f)
            }, AnalysisMint.WithAlpha(0.18f), 0.025f);
        }

        private void BuildGrid()
        {
            for (var x = -7; x <= 7; x++)
            {
                previewLines.Add(CreateLine($"Grid V {x}", new[]
                {
                    new Vector3(x, -4f), new Vector3(x, 4f)
                }, AnalysisMint.WithAlpha(0.09f), 0.012f));
            }

            for (var y = -4; y <= 4; y++)
            {
                previewLines.Add(CreateLine($"Grid H {y}", new[]
                {
                    new Vector3(-7.9f, y), new Vector3(7.9f, y)
                }, AnalysisMint.WithAlpha(0.09f), 0.012f));
            }
        }

        private void BuildCover()
        {
            CreateBlock("Cover A", new Vector2(-2.6f, 1.75f), new Vector2(2.3f, 0.7f));
            CreateBlock("Cover B", new Vector2(1.15f, -1.55f), new Vector2(2.6f, 0.72f));
            CreateBlock("Cover C", new Vector2(4.25f, 1.25f), new Vector2(1.25f, 1.8f));
        }

        private void CreateBlock(string objectName, Vector2 position, Vector2 scale)
        {
            coverBounds.Add(new Rect(position - scale * 0.5f, scale));
            CreateMesh(PrimitiveType.Cube, $"{objectName} Shadow",
                ToWorld(position + new Vector2(0.1f, -0.13f), 0.035f),
                new Vector3(scale.x + 0.18f, 0.04f, scale.y + 0.18f), MakeMaterial("Cover Shadow", Color.black, 0f));
            var block = CreateMesh(PrimitiveType.Cube, objectName, ToWorld(position, 0.58f),
                new Vector3(scale.x, 1.16f, scale.y), coverMaterial);
            coverRenderers.Add(block.GetComponent<Renderer>());
            CreateMesh(PrimitiveType.Cube, $"{objectName} Signal Trim", ToWorld(position, 1.18f),
                new Vector3(scale.x * 0.9f, 0.04f, scale.y * 0.9f), mintMaterial);

            coverEdges.Add(CreateLoopLine($"{objectName} Edge", RectanglePoints(position, scale),
                AnalysisMint.WithAlpha(0.6f), 0.04f));
            var accentPosition = position + new Vector2(-scale.x * 0.34f, scale.y * 0.32f);
            coverEdges.Add(CreateLine($"{objectName} Accent", new[]
            {
                new Vector3(accentPosition.x - scale.x * 0.12f, accentPosition.y, 1.2f),
                new Vector3(accentPosition.x + scale.x * 0.12f, accentPosition.y, 1.2f)
            }, AnalysisMint.WithAlpha(0.92f), 0.06f));
        }

        private void BuildRoutePreview()
        {
            var route = CreateLine("Suggested Route", new[]
            {
                new Vector3(-6.7f, -2.8f), new Vector3(-4.8f, -2.1f),
                new Vector3(-3.35f, -0.45f), new Vector3(-0.8f, 0.35f),
                new Vector3(1.55f, 1.75f), new Vector3(3.2f, 2.8f),
                new Vector3(6.45f, 2.65f)
            }, AnalysisMint.WithAlpha(0.8f), 0.06f);
            route.textureMode = LineTextureMode.Tile;
            previewLines.Add(route);

            foreach (var point in new[]
                     {
                         new Vector2(-4.8f, -2.1f), new Vector2(-0.8f, 0.35f),
                         new Vector2(1.55f, 1.75f), new Vector2(3.2f, 2.8f)
                     })
            {
                var node = CreateMesh(PrimitiveType.Cylinder, "Route Node", ToWorld(point, 0.035f),
                    new Vector3(0.14f, 0.025f, 0.14f), mintMaterial);
                previewOnly.Add(node.GetComponent<Renderer>());
            }
        }

        private void BuildHazard()
        {
            var position = new Vector2(2.35f, 0.05f);
            const float radius = 1.18f;
            var hazardRoot = new GameObject("Timed Hazard").transform;
            hazardRoot.SetParent(transform, false);
            hazardRoot.position = ToWorld(position, 0f);
            var ring = CreateMesh(PrimitiveType.Cylinder, "Timed Hazard Ring", ToWorld(position, 0.035f),
                new Vector3(radius * 2f, 0.025f, radius * 2f), MakeMaterial("Hazard Projection", DangerCoral, 0.38f));
            ring.transform.SetParent(hazardRoot, true);
            var marker = CreateMesh(PrimitiveType.Cylinder, "Timed Hazard Warning", ToWorld(position, 0.09f),
                new Vector3(0.34f, 0.08f, 0.34f), MakeMaterial("Hazard Marker", DangerCoral, 0.9f));
            marker.transform.SetParent(hazardRoot, true);
            hazard = new Hazard
            {
                Transform = hazardRoot,
                Ring = ring.GetComponent<Renderer>(),
                Marker = marker.GetComponent<Renderer>(),
                Radius = radius
            };
            previewOnly.Add(ring.GetComponent<Renderer>());
            previewOnly.Add(marker.GetComponent<Renderer>());
        }

        private void BuildPlayer()
        {
            var playerRoot = new GameObject("Player Operative");
            playerRoot.transform.SetParent(transform, false);
            playerRoot.transform.position = ToWorld(PlayerStart, 0f);
            player = playerRoot.transform;
            var model = Resources.Load<GameObject>("Characters/Superhero_Male_FullBody");
            playerVisual = CreateCharacterModel(player, "Operative 3D Character", model,
                new Vector3(0.82f, 1.65f, 0.82f), MakeLitMaterial("Operative Armor", PlayerCyan, 0.24f, 0.4f));
            if (playerVisual != null)
            {
                playerVisualBasePosition = playerVisual.localPosition;
                playerRenderer = playerVisual.GetComponentInChildren<Renderer>(true);
            }
            var halo = CreateMesh(PrimitiveType.Cylinder, "Player Signal Halo", ToWorld(PlayerStart, 0.035f),
                new Vector3(1.4f, 0.02f, 1.4f), MakeMaterial("Operative Signal", PlayerCyan, 0.3f));
            halo.transform.SetParent(player, true);
            previewOnly.Add(halo.GetComponent<Renderer>());
        }

        private void BuildHostiles()
        {
            var maleModel = Resources.Load<GameObject>("Characters/Superhero_Male_FullBody");
            var femaleModel = Resources.Load<GameObject>("Characters/Superhero_Female_FullBody");
            var spawns = new[]
            {
                new Vector2(-4.9f, 2.65f),
                new Vector2(0.2f, 2.85f),
                new Vector2(5.45f, -1.7f)
            };

            for (var i = 0; i < spawns.Length; i++)
            {
                var hostileRoot = new GameObject($"Hostile Operative {i + 1}");
                hostileRoot.transform.SetParent(transform, false);
                hostileRoot.transform.position = ToWorld(spawns[i], 0f);
                var model = i % 2 == 0 ? maleModel : femaleModel;
                var visual = CreateCharacterModel(hostileRoot.transform, $"Hostile 3D Character {i + 1}", model,
                    new Vector3(0.8f, 1.62f, 0.8f), enemyMaterial);
                var renderer = visual != null ? visual.GetComponentInChildren<Renderer>(true) : null;
                var halo = CreateMesh(PrimitiveType.Cylinder, $"Hostile {i + 1} Sensor", ToWorld(spawns[i], 0.035f),
                    new Vector3(1.08f, 0.02f, 1.08f), MakeMaterial("Hostile Signal", DangerCoral, 0.35f));
                halo.transform.SetParent(hostileRoot.transform, true);
                var aimLine = CreateLine($"Hostile {i + 1} Aim", new[]
                {
                    new Vector3(spawns[i].x, spawns[i].y, 0f), new Vector3(spawns[i].x, spawns[i].y, 0f)
                }, DangerCoral.WithAlpha(0.18f), 0.022f, 7);
                hostiles.Add(new Hostile
                {
                    Transform = hostileRoot.transform,
                    Renderer = renderer,
                    AimLine = aimLine,
                    Visual = visual,
                    VisualBasePosition = visual != null ? visual.localPosition : Vector3.zero,
                    SpawnPosition = spawns[i],
                    ShotTimer = 1.15f + i * 0.42f,
                    ShotInterval = 2.35f + i * 0.18f,
                    Phase = i * 1.7f
                });
            }
        }

        private void BuildCore()
        {
            var coreRoot = new GameObject("Prototype Extraction Core").transform;
            coreRoot.SetParent(transform, false);
            coreRoot.position = ToWorld(CorePosition, 0f);
            core = coreRoot;
            var baseObject = CreateMesh(PrimitiveType.Cylinder, "Core Base", ToWorld(CorePosition, 0.07f),
                new Vector3(1f, 0.12f, 1f), plateMaterial);
            baseObject.transform.SetParent(core, true);
            var glow = CreateMesh(PrimitiveType.Cylinder, "Core Glow", ToWorld(CorePosition, 0.15f),
                new Vector3(1.25f, 0.025f, 1.25f), MakeMaterial("Core Signal Ring", ObjectiveGold, 0.9f));
            glow.transform.SetParent(core, true);
            coreGlowRenderer = glow.GetComponent<Renderer>();
            var housing = CreateMesh(PrimitiveType.Cylinder, "Core", ToWorld(CorePosition, 0.42f),
                new Vector3(0.42f, 0.42f, 0.42f), objectiveMaterial);
            housing.transform.SetParent(core, true);
            coreRenderer = housing.GetComponent<Renderer>();
            var crown = CreateMesh(PrimitiveType.Cylinder, "Core Crown", ToWorld(CorePosition, 0.68f),
                new Vector3(0.62f, 0.08f, 0.62f), mintMaterial);
            crown.transform.SetParent(core, true);
        }

        private void StartRun()
        {
            state = RunState.Preview;
            resultReason = ResultReason.None;
            stateTimer = previewDuration;
            stateElapsed = 0f;
            hazardCycleTimer = 0f;
            damageFeedbackTimer = 0f;
            energy = maxEnergy;

            player.position = ToWorld(PlayerStart, 0f);
            player.rotation = Quaternion.identity;
            playerRenderer.material.color = Color.white;
            core.position = ToWorld(CorePosition, 0f);
            core.rotation = Quaternion.identity;
            core.localScale = Vector3.one;
            coreRenderer.material.color = ObjectiveGold;
            coreGlowRenderer.material.color = ObjectiveGold;

            ClearProjectiles();
            for (var i = 0; i < hostiles.Count; i++)
            {
                var hostile = hostiles[i];
                hostile.Transform.position = ToWorld(hostile.SpawnPosition, 0f);
                hostile.Transform.rotation = Quaternion.identity;
                hostile.Renderer.material.color = Color.white;
                hostile.ShotTimer = 1.15f + i * 0.42f;
                hostile.AimLine.enabled = true;
            }

            ResetHazardForPreview();
            SetPreviewVisible(true);
            SetArenaPresentation(true);
        }

        private void BeginExecution()
        {
            state = RunState.Execute;
            stateTimer = executeDuration;
            stateElapsed = 0f;
            hazardCycleTimer = 0f;
            hazard.DamageAcceptedThisCycle = false;
            hazard.IsWarning = false;
            hazard.IsActive = false;
            SetPreviewVisible(false);
            SetHazardVisible(false);
            SetArenaPresentation(false);
        }

        private void FinishRun(ResultReason reason)
        {
            state = RunState.Results;
            resultReason = reason;
            stateElapsed = 0f;
            SetPreviewVisible(false);
            SetHazardVisible(false);
            if (reason == ResultReason.CoreSecured)
            {
                coreRenderer.material.color = SoftWhite;
                coreGlowRenderer.material.color = ObjectiveGold;
                core.localScale = Vector3.one * 1.2f;
            }
        }

        private void ReadInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (state == RunState.Results &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                StartRun();
                return;
            }
            if (state != RunState.Execute) return;

            var movement = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) movement.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) movement.y -= 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) movement.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) movement.x += 1f;
            if (movement.sqrMagnitude > 1f) movement.Normalize();
            if (movement.sqrMagnitude <= 0.01f) return;

            var target = ResolveCoverCollision(ToPlanar(player.position), movement * (movementSpeed * Time.deltaTime));
            target.x = Mathf.Clamp(target.x, -7.65f, 7.65f);
            target.y = Mathf.Clamp(target.y, -3.8f, 3.8f);
            player.position = ToWorld(target, 0f);
            player.rotation = Quaternion.LookRotation(new Vector3(movement.x, 0f, movement.y), Vector3.up);
            playerIsMoving = true;
        }

        private Vector2 ResolveCoverCollision(Vector2 current, Vector2 delta)
        {
            var resolved = current;
            var horizontal = new Vector2(current.x + delta.x, current.y);
            if (!IsBlockedByCover(horizontal)) resolved.x = horizontal.x;
            var vertical = new Vector2(resolved.x, current.y + delta.y);
            if (!IsBlockedByCover(vertical)) resolved.y = vertical.y;
            return resolved;
        }

        private bool IsBlockedByCover(Vector2 position)
        {
            foreach (var bounds in coverBounds)
            {
                var closest = new Vector2(
                    Mathf.Clamp(position.x, bounds.xMin, bounds.xMax),
                    Mathf.Clamp(position.y, bounds.yMin, bounds.yMax));
                if ((position - closest).sqrMagnitude < playerRadius * playerRadius) return true;
            }
            return false;
        }

        private void UpdateState()
        {
            if (state == RunState.Results)
            {
                stateElapsed += Time.deltaTime;
                return;
            }

            stateElapsed += Time.deltaTime;
            stateTimer = Mathf.Max(0f, stateTimer - Time.deltaTime);
            if (state == RunState.Preview && stateTimer <= 0f)
            {
                BeginExecution();
                return;
            }
            if (state != RunState.Execute) return;

            if (Vector2.Distance(ToPlanar(player.position), ToPlanar(core.position)) <= 0.58f)
                FinishRun(ResultReason.CoreSecured);
            else if (energy <= 0)
                FinishRun(ResultReason.EnergyDepleted);
            else if (stateTimer <= 0f)
                FinishRun(ResultReason.TimeExpired);
        }

        private void UpdateHazard()
        {
            if (state == RunState.Preview)
            {
                var pulse = 0.34f + Mathf.PingPong(stateElapsed * 0.22f, 0.16f);
                SetHazardVisible(true);
                hazard.Ring.material.color = DangerCoral;
                hazard.Marker.material.color = DangerCoral;
                return;
            }
            if (state != RunState.Execute)
            {
                SetHazardVisible(false);
                return;
            }

            var safeDuration = Mathf.Max(0.1f, hazardCycleDuration - hazardWarningDuration - hazardActiveDuration);
            hazardCycleTimer += Time.deltaTime;
            if (hazardCycleTimer >= hazardCycleDuration)
            {
                hazardCycleTimer = Mathf.Repeat(hazardCycleTimer, hazardCycleDuration);
                hazard.DamageAcceptedThisCycle = false;
            }

            hazard.IsWarning = hazardCycleTimer >= safeDuration &&
                               hazardCycleTimer < safeDuration + hazardWarningDuration;
            hazard.IsActive = hazardCycleTimer >= safeDuration + hazardWarningDuration;
            SetHazardVisible(hazard.IsWarning || hazard.IsActive);

            if (hazard.IsWarning)
            {
                var progress = Mathf.InverseLerp(safeDuration, safeDuration + hazardWarningDuration, hazardCycleTimer);
                hazard.Ring.material.color = Color.Lerp(DangerCoral * 0.45f, DangerCoral, progress);
                hazard.Marker.material.color = Color.Lerp(DangerCoral * 0.55f, DangerCoral, progress);
                var warningDiameter = hazard.Radius * 2f * Mathf.Lerp(0.94f, 1.04f, progress);
                hazard.Ring.transform.localScale = new Vector3(warningDiameter, 0.025f, warningDiameter);
                return;
            }
            if (!hazard.IsActive) return;

            hazard.Ring.material.color = DangerCoral;
            hazard.Marker.material.color = SoftWhite;
            var activeDiameter = hazard.Radius * 2.12f;
            hazard.Ring.transform.localScale = new Vector3(activeDiameter, 0.025f, activeDiameter);
            if (!hazard.DamageAcceptedThisCycle &&
                Vector2.Distance(ToPlanar(player.position), ToPlanar(hazard.Transform.position)) < hazard.Radius + playerRadius)
            {
                hazard.DamageAcceptedThisCycle = true;
                ApplyDamage();
            }
        }

        private void UpdateHostiles()
        {
            if (player == null) return;
            foreach (var hostile in hostiles)
            {
                if (hostile.Transform == null || hostile.Renderer == null || hostile.AimLine == null) continue;
                var toPlayer = ToPlanar(player.position) - ToPlanar(hostile.Transform.position);
                if (toPlayer.sqrMagnitude > 0.001f)
                    hostile.Transform.rotation = Quaternion.LookRotation(new Vector3(toPlayer.x, 0f, toPlayer.y), Vector3.up);

                var aimAlpha = state == RunState.Execute
                    ? 0.12f + Mathf.PingPong(Time.time * 0.32f + hostile.Phase, 0.12f)
                    : 0.07f;
                hostile.AimLine.enabled = state != RunState.Results;
                hostile.AimLine.SetPosition(0, ToWorld(ToPlanar(hostile.Transform.position), 0.16f));
                hostile.AimLine.SetPosition(1, ToWorld(ToPlanar(player.position), 0.16f));
                var aimColor = DangerCoral.WithAlpha(aimAlpha);
                hostile.AimLine.startColor = aimColor;
                hostile.AimLine.endColor = aimColor.WithAlpha(0.02f);

                if (state != RunState.Execute) continue;
                hostile.ShotTimer -= Time.deltaTime;
                if (hostile.ShotTimer > 0f) continue;
                hostile.ShotTimer = hostile.ShotInterval;
                SpawnProjectile(ToPlanar(hostile.Transform.position), toPlayer.normalized);
            }
        }

        private void SpawnProjectile(Vector2 origin, Vector2 direction)
        {
            var trail = CreateMesh(PrimitiveType.Sphere, "Hostile Pulse", ToWorld(origin + direction * 0.34f, 0.25f),
                Vector3.one * 0.16f, MakeMaterial("Hostile Pulse", DangerCoral, 0.9f));
            projectiles.Add(new Projectile
            {
                Transform = trail.transform,
                Renderer = trail.GetComponent<Renderer>(),
                Velocity = direction * 7.4f,
                Life = 2.8f
            });
        }

        private void UpdateProjectiles()
        {
            for (var i = projectiles.Count - 1; i >= 0; i--)
            {
                var projectile = projectiles[i];
                if (projectile.Transform == null)
                {
                    projectiles.RemoveAt(i);
                    continue;
                }

                projectile.Life -= Time.deltaTime;
                var next = ToPlanar(projectile.Transform.position) + projectile.Velocity * Time.deltaTime;
                projectile.Transform.position = ToWorld(next, 0.25f);
                var hitPlayer = state == RunState.Execute &&
                                Vector2.Distance(next, ToPlanar(player.position)) <= playerRadius + 0.11f;
                if (hitPlayer) ApplyDamage();

                if (hitPlayer || projectile.Life <= 0f || IsBlockedByCover(next) ||
                    Mathf.Abs(next.x) > 8f || Mathf.Abs(next.y) > 4.2f)
                {
                    Destroy(projectile.Transform.gameObject);
                    projectiles.RemoveAt(i);
                }
            }
        }

        private void ApplyDamage()
        {
            if (damageFeedbackTimer > 0.06f) return;
            energy = Mathf.Max(0, energy - 1);
            damageFeedbackTimer = 0.35f;
            playerRenderer.material.color = DangerCoral;
        }

        private void ClearProjectiles()
        {
            foreach (var projectile in projectiles)
                if (projectile.Transform != null) Destroy(projectile.Transform.gameObject);
            projectiles.Clear();
        }

        private void UpdateCoreFeedback()
        {
            if (damageFeedbackTimer <= 0f && playerRenderer != null) playerRenderer.material.color = Color.white;
            if (state == RunState.Results && resultReason == ResultReason.CoreSecured) return;
            core.localScale = Vector3.one * (0.94f + Mathf.Sin(Time.time * 4f) * 0.06f);
            core.Rotate(0f, 18f * Time.deltaTime, 0f);
        }

        private void ResetHazardForPreview()
        {
            hazardCycleTimer = 0f;
            hazard.DamageAcceptedThisCycle = false;
            hazard.IsWarning = false;
            hazard.IsActive = false;
            hazard.Ring.transform.localScale = new Vector3(hazard.Radius * 2f, 0.025f, hazard.Radius * 2f);
            hazard.Ring.material.color = DangerCoral;
            hazard.Marker.material.color = DangerCoral;
            SetHazardVisible(true);
        }

        private void SetHazardVisible(bool visible)
        {
            if (hazard == null || hazard.Ring == null || hazard.Marker == null) return;
            hazard.Ring.enabled = visible;
            hazard.Marker.enabled = visible;
        }

        private void SetPreviewVisible(bool visible)
        {
            foreach (var renderer in previewOnly)
                if (renderer != null) renderer.enabled = visible;
            foreach (var line in previewLines)
                if (line != null) line.enabled = visible;
        }

        private void SetArenaPresentation(bool preview)
        {
            foreach (var renderer in coverRenderers)
                renderer.material.color = preview ? AnalysisMint : PanelBlack;
            foreach (var edge in coverEdges)
            {
                var color = preview ? AnalysisMint.WithAlpha(0.88f) : MutedSlate.WithAlpha(0.62f);
                edge.startColor = color;
                edge.endColor = color;
            }
        }

        private void OnGUI()
        {
            InitializeGui();
            var previousMatrix = GUI.matrix;
            var uiScale = Mathf.Max(0.5f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            uiWidth = Screen.width / uiScale;
            uiHeight = Screen.height / uiScale;
            DrawHud();
            if (state == RunState.Preview) DrawPreviewOverlay();
            else if (state == RunState.Execute) DrawExecuteFeedback();
            else DrawResults();
            if (damageFeedbackTimer > 0f) DrawDamageFeedback();
            GUI.matrix = previousMatrix;
        }

        private void DrawHud()
        {
            DrawHelmetFrame();

            var timerAccent = state == RunState.Execute && stateTimer <= 5f ? DangerCoral : StateAccent;
            GUI.Label(new Rect(uiWidth * 0.5f - 170f, 18f, 340f, 20f),
                state == RunState.Execute ? "SECURITY LVL 03   |   UNIT LINK 01" : "TACTICAL SIMULATION // ONLINE",
                eyebrowStyleCentered);
            DrawRect(new Rect(uiWidth * 0.5f - 118f, 42f, 236f, 1f), timerAccent.WithAlpha(0.55f));
            GUI.Label(new Rect(uiWidth * 0.5f - 90f, 45f, 180f, 40f),
                Mathf.Max(0f, stateTimer).ToString("00.0"), timerStyle);
            GUI.Label(new Rect(uiWidth * 0.5f - 80f, 79f, 160f, 16f), "MISSION CLOCK", microStyle);

            GUI.Label(new Rect(34f, 28f, 300f, 18f), "STATUS_OK // TACTIPULSE.OS", microStyle);
            GUI.Label(new Rect(34f, 47f, 300f, 18f), $"PHASE::{StateLabel}  ARENA::01", microStyle);
            GUI.Label(new Rect(uiWidth - 334f, 28f, 300f, 18f), "ANALYSING SITUATION // LIVE", microStyle);
            GUI.Label(new Rect(uiWidth - 334f, 47f, 300f, 18f), "SIGNAL STABLE  PING 0022MS", microStyle);

            DrawVitalsModule(new Rect(34f, uiHeight - 116f, 330f, 74f));
            DrawAbilityRail(new Rect(uiWidth * 0.5f - 190f, uiHeight - 112f, 380f, 82f));
            DrawLinkModule(new Rect(uiWidth - 214f, uiHeight - 130f, 180f, 92f));
            DrawCrosshair(new Vector2(uiWidth * 0.5f, uiHeight * 0.5f), timerAccent);
        }

        private void DrawHelmetFrame()
        {
            var edge = AnalysisMint.WithAlpha(0.35f);
            DrawRect(new Rect(0f, 0f, uiWidth, 12f), DeepInk.WithAlpha(0.86f));
            DrawRect(new Rect(0f, uiHeight - 14f, uiWidth, 14f), DeepInk.WithAlpha(0.9f));
            DrawRect(new Rect(0f, 0f, 12f, uiHeight), DeepInk.WithAlpha(0.82f));
            DrawRect(new Rect(uiWidth - 12f, 0f, 12f, uiHeight), DeepInk.WithAlpha(0.82f));
            for (var y = 18f; y < uiHeight - 18f; y += 16f)
                DrawRect(new Rect(18f, y, uiWidth - 36f, 1f), SoftWhite.WithAlpha(0.006f));
            DrawRect(new Rect(18f, 14f, uiWidth - 36f, 2f), edge);
            DrawRect(new Rect(18f, uiHeight - 18f, uiWidth - 36f, 2f), edge);
            DrawRect(new Rect(18f, 14f, 2f, 96f), edge);
            DrawRect(new Rect(uiWidth - 20f, 14f, 2f, 96f), edge);
            DrawRect(new Rect(18f, uiHeight - 110f, 2f, 92f), edge);
            DrawRect(new Rect(uiWidth - 20f, uiHeight - 110f, 2f, 92f), edge);
            DrawRect(new Rect(20f, 106f, 54f, 2f), edge);
            DrawRect(new Rect(uiWidth - 74f, 106f, 54f, 2f), edge);
            DrawRect(new Rect(20f, uiHeight - 110f, 54f, 2f), edge);
            DrawRect(new Rect(uiWidth - 74f, uiHeight - 110f, 54f, 2f), edge);
        }

        private void DrawVitalsModule(Rect rect)
        {
            var accent = energy <= 1 ? DangerCoral : AnalysisMint;
            GUI.Label(new Rect(rect.x, rect.y - 18f, rect.width, 16f), "V02-K GUARD // LIFE SUPPORT", microStyle);
            DrawPanel(rect, PanelBlack.WithAlpha(0.72f), accent.WithAlpha(0.7f));
            GUI.Label(new Rect(rect.x + 14f, rect.y + 8f, 60f, 30f), $"{energy * 25 + 25:000}", hudNumberStyle);
            DrawSegmentedEnergy(new Rect(rect.x + 78f, rect.y + 15f, rect.width - 96f, 17f), accent);
            DrawPulseTrace(new Rect(rect.x + 80f, rect.y + 45f, rect.width - 102f, 14f), accent);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 46f, 66f, 16f), "ENERGY", microStyle);
        }

        private void DrawAbilityRail(Rect rect)
        {
            var labels = new[] { "SCAN", "DASH", "PULSE", "ROUTE" };
            const float size = 54f;
            const float gap = 22f;
            var start = rect.center.x - (size * 4f + gap * 3f) * 0.5f;
            for (var i = 0; i < 4; i++)
            {
                var diamond = new Rect(start + i * (size + gap), rect.y + 2f, size, size);
                DrawDiamond(diamond, i == 2 ? ObjectiveGold : AnalysisMint, i == 2);
                GUI.Label(new Rect(diamond.x - 8f, diamond.y + 18f, diamond.width + 16f, 18f),
                    i == 0 ? "Q" : i == 1 ? "E" : i == 2 ? "R" : "SHIFT", eyebrowStyleCentered);
                GUI.Label(new Rect(diamond.x - 10f, diamond.yMax + 5f, diamond.width + 20f, 16f),
                    labels[i], microStyle);
            }
        }

        private void DrawDiamond(Rect rect, Color accent, bool active)
        {
            DrawTexture(rect, diamondTexture, accent.WithAlpha(0.78f));
            var inset = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
            DrawTexture(inset, diamondTexture,
                active ? accent.WithAlpha(0.32f) : PanelBlack.WithAlpha(0.94f));
        }

        private void DrawLinkModule(Rect rect)
        {
            DrawPanel(rect, PanelBlack.WithAlpha(0.76f), AnalysisMint.WithAlpha(0.72f));
            DrawCrosshair(new Vector2(rect.center.x, rect.y + 33f), AnalysisMint);
            GUI.Label(new Rect(rect.x, rect.y + 53f, rect.width, 18f), "TACTICAL LINK", eyebrowStyleCentered);
            GUI.Label(new Rect(rect.x, rect.y + 70f, rect.width, 14f), "SYNC 100%", microStyle);
        }

        private void DrawCrosshair(Vector2 center, Color accent)
        {
            const float radius = 22f;
            const float length = 13f;
            DrawRect(new Rect(center.x - radius, center.y - 1f, length, 2f), accent.WithAlpha(0.85f));
            DrawRect(new Rect(center.x + radius - length, center.y - 1f, length, 2f), accent.WithAlpha(0.85f));
            DrawRect(new Rect(center.x - 1f, center.y - radius, 2f, length), accent.WithAlpha(0.85f));
            DrawRect(new Rect(center.x - 1f, center.y + radius - length, 2f, length), accent.WithAlpha(0.85f));
            DrawRect(new Rect(center.x - 2f, center.y - 2f, 4f, 4f), SoftWhite.WithAlpha(0.9f));
        }

        private void DrawPreviewOverlay()
        {
            DrawRect(new Rect(0f, 0f, uiWidth, uiHeight),
                AnalysisMint.WithAlpha(0.035f + Mathf.PingPong(stateElapsed * 0.035f, 0.035f)));
            var progress = previewDuration <= 0f ? 1f : Mathf.Clamp01(stateElapsed / previewDuration);
            var scanX = progress * uiWidth;
            DrawRect(new Rect(scanX, 0f, 3f, uiHeight), AnalysisMint.WithAlpha(0.5f));
            DrawRect(new Rect(Mathf.Max(0f, scanX - 80f), 0f, 80f, uiHeight), AnalysisMint.WithAlpha(0.035f));
            var messageRect = new Rect(uiWidth * 0.5f - 260f, uiHeight - 142f, 520f, 46f);
            DrawTelemetryPanel(messageRect, AnalysisMint);
            GUI.Label(messageRect, "MEMORIZE COVER  //  READ THE BLAST ZONE", bodyStyleCentered);
            GUI.Label(new Rect(uiWidth * 0.5f - 230f, 116f, 460f, 34f),
                "TACTICAL ANALYSIS // ROUTE PROJECTION", bodyStyleCentered);
        }

        private void DrawExecuteFeedback()
        {
            // Unity can preserve the enum state across a hot reload while the
            // procedurally-created hazard references are being rebuilt.
            if (hazard == null || hazard.Ring == null || hazard.Marker == null)
            {
                return;
            }

            if (!hazard.IsWarning && !hazard.IsActive)
            {
                var controlsRect = uiWidth >= 1000f
                    ? new Rect(uiWidth - 410f, uiHeight - 58f, 380f, 30f)
                    : new Rect(uiWidth * 0.5f - 190f, uiHeight - 126f, 380f, 30f);
                GUI.Label(controlsRect, "MOVE  //  WASD OR ARROW KEYS", eyebrowStyleCentered);
                return;
            }

            var warningRect = new Rect(uiWidth * 0.5f - 205f, uiHeight - 142f, 410f, 48f);
            DrawTelemetryPanel(warningRect, DangerCoral);
            GUI.Label(warningRect,
                hazard.IsActive ? "DANGER  //  BLAST ACTIVE" : "WARNING  //  BLAST ZONE CHARGING",
                bodyStyleCentered);
        }

        private void DrawDamageFeedback()
        {
            var edge = DangerCoral.WithAlpha(Mathf.Clamp01(damageFeedbackTimer / 0.35f) * 0.7f);
            DrawRect(new Rect(0f, 0f, uiWidth, 9f), edge);
            DrawRect(new Rect(0f, uiHeight - 9f, uiWidth, 9f), edge);
            DrawRect(new Rect(0f, 0f, 9f, uiHeight), edge);
            DrawRect(new Rect(uiWidth - 9f, 0f, 9f, uiHeight), edge);
            GUI.Label(new Rect(uiWidth * 0.5f - 150f, 118f, 300f, 34f),
                "IMPACT  //  -1 ENERGY", bodyStyleCentered);
        }

        private void DrawResults()
        {
            DrawRect(new Rect(0f, 0f, uiWidth, uiHeight), DeepInk.WithAlpha(0.86f));
            var panelWidth = Mathf.Min(580f, uiWidth - 64f);
            var panel = new Rect(uiWidth * 0.5f - panelWidth * 0.5f,
                uiHeight * 0.5f - 145f, panelWidth, 290f);
            var won = resultReason == ResultReason.CoreSecured;
            var accent = won ? ObjectiveGold : DangerCoral;
            DrawTelemetryPanel(panel, accent);
            GUI.Label(new Rect(panel.x + 34f, panel.y + 22f, panel.width - 68f, 24f),
                won ? "MISSION COMPLETE // ARCHIVE UPDATED" : "CRITICAL STATUS // RUN TERMINATED",
                eyebrowStyleCentered);
            resultTitleStyle.normal.textColor = accent;
            GUI.Label(new Rect(panel.x + 28f, panel.y + 55f, panel.width - 56f, 58f),
                won ? "CORE SECURED" : "MISSION FAILED", resultTitleStyle);
            DrawPulseTrace(new Rect(panel.x + panel.width * 0.5f - 70f, panel.y + 119f, 140f, 14f), accent);
            GUI.Label(new Rect(panel.x + 36f, panel.y + 145f, panel.width - 72f, 40f),
                ResultDescription, resultReasonStyle);
            GUI.Label(new Rect(panel.x + 36f, panel.y + 225f, panel.width - 72f, 38f),
                "PRESS ENTER TO REPLAY", bodyStyleCentered);
        }

        private string StateLabel => state switch
        {
            RunState.Preview => "PREVIEW",
            RunState.Execute => "EXECUTE",
            _ => "RESULTS"
        };

        private Color StateAccent => state switch
        {
            RunState.Preview => AnalysisMint,
            RunState.Execute => PlayerCyan,
            _ => resultReason == ResultReason.CoreSecured ? ObjectiveGold : DangerCoral
        };

        private string ResultDescription => resultReason switch
        {
            ResultReason.CoreSecured => "You reached the objective before time expired.",
            ResultReason.TimeExpired => "Time expired before the core was secured.",
            ResultReason.EnergyDepleted => "Hostile fire depleted your suit energy.",
            _ => string.Empty
        };

        private void InitializeGui()
        {
            if (whiteTexture == null) whiteTexture = Texture2D.whiteTexture;
            if (diamondTexture == null) diamondTexture = CreateDiamondTexture();
            if (eyebrowStyle != null) return;
            oswaldFont = Resources.Load<Font>("Fonts/Oswald");
            eyebrowStyle = new GUIStyle(GUI.skin.label)
            {
                font = oswaldFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = AnalysisMint }
            };
            eyebrowStyleCentered = new GUIStyle(eyebrowStyle) { alignment = TextAnchor.MiddleCenter };
            timerStyle = new GUIStyle(GUI.skin.label)
            {
                font = oswaldFont,
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = SoftWhite }
            };
            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                font = oswaldFont,
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                normal = { textColor = SoftWhite }
            };
            bodyStyleCentered = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleCenter };
            resultTitleStyle = new GUIStyle(timerStyle) { fontSize = 36 };
            resultReasonStyle = new GUIStyle(GUI.skin.label)
            {
                font = oswaldFont,
                fontSize = 17,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = SoftWhite }
            };
            microStyle = new GUIStyle(eyebrowStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = AnalysisMint.WithAlpha(0.72f) }
            };
            hudNumberStyle = new GUIStyle(timerStyle)
            {
                fontSize = 27,
                alignment = TextAnchor.MiddleLeft
            };
        }

        private void DrawTelemetryPanel(Rect rect, Color accent)
        {
            DrawPanel(rect, PanelBlack.WithAlpha(0.91f), accent.WithAlpha(0.82f));
            DrawRect(new Rect(rect.x + 7f, rect.yMax - 5f, rect.width - 14f, 1f), accent.WithAlpha(0.2f));
            DrawRect(new Rect(rect.x + 5f, rect.y + 5f, 3f, rect.height - 10f), accent.WithAlpha(0.48f));
        }

        private void DrawSegmentedEnergy(Rect rect, Color accent)
        {
            const float gap = 6f;
            var segmentWidth = (rect.width - gap * (maxEnergy - 1)) / Mathf.Max(1, maxEnergy);
            for (var i = 0; i < maxEnergy; i++)
            {
                var segment = new Rect(rect.x + i * (segmentWidth + gap), rect.y, segmentWidth, rect.height);
                DrawRect(segment, i < energy ? accent : DeepInk.WithAlpha(0.96f));
                DrawRect(new Rect(segment.x, segment.yMax - 2f, segment.width, 2f),
                    i < energy ? SoftWhite.WithAlpha(0.35f) : MutedSlate.WithAlpha(0.35f));
            }
        }

        private void DrawPulseTrace(Rect rect, Color color)
        {
            var y = rect.center.y;
            var points = new[] { 0f, 0f, -3f, 5f, -6f, 3f, 0f, 0f };
            var step = rect.width / (points.Length - 1);
            for (var i = 0; i < points.Length - 1; i++)
            {
                var x = rect.x + i * step;
                DrawRect(new Rect(x, y + points[i], step, 1.5f), color.WithAlpha(0.62f));
            }
        }

        private void DrawPanel(Rect rect, Color fill, Color edge)
        {
            DrawRect(rect, fill);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), edge);
            DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), edge.WithAlpha(edge.a * 0.5f));
            DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), edge);
            DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), edge.WithAlpha(edge.a * 0.5f));
            DrawRect(new Rect(rect.x + 14f, rect.y, 48f, 3f), edge);
        }

        private void DrawRect(Rect rect, Color color)
        {
            if (whiteTexture == null) return;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = previous;
        }

        private void DrawTexture(Rect rect, Texture texture, Color color)
        {
            if (texture == null) return;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
            GUI.color = previous;
        }

        private static Texture2D CreateDiamondTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "TactiPulse Diamond UI"
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var nx = Mathf.Abs(x / (size - 1f) * 2f - 1f);
                var ny = Mathf.Abs(y / (size - 1f) * 2f - 1f);
                pixels[y * size + x] = nx + ny <= 1f ? Color.white : Color.clear;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private GameObject CreateMesh(PrimitiveType type, string objectName, Vector3 position, Vector3 scale,
            Material material)
        {
            var gameObject = GameObject.CreatePrimitive(type);
            gameObject.name = objectName;
            gameObject.transform.SetParent(transform, false);
            gameObject.transform.position = position;
            gameObject.transform.localScale = scale;
            gameObject.GetComponent<Renderer>().sharedMaterial = material;
            return gameObject;
        }

        private Transform CreateCharacterModel(Transform owner, string objectName, GameObject prefab,
            Vector3 targetSize, Material material)
        {
            var instance = prefab != null
                ? Instantiate(prefab, owner, false)
                : CreateMesh(PrimitiveType.Capsule, objectName, owner.position + Vector3.up * targetSize.y * 0.5f,
                    new Vector3(targetSize.x, targetSize.y * 0.5f, targetSize.z), material);
            instance.name = objectName;
            instance.transform.SetParent(owner, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return instance.transform;

            foreach (var renderer in renderers)
            {
                var materials = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (var i = 0; i < materials.Length; i++) materials[i] = material;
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

        private GameObject SpawnModel(GameObject prefab, string objectName, Vector2 position, Vector3 targetSize,
            Material material)
        {
            if (prefab == null)
                return CreateMesh(PrimitiveType.Cube, objectName, ToWorld(position, targetSize.y * 0.5f), targetSize, material);

            var instance = Instantiate(prefab, transform, false);
            instance.name = objectName;
            instance.transform.position = ToWorld(position, 0f);
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return instance;
            foreach (var renderer in renderers)
            {
                var materials = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (var i = 0; i < materials.Length; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
            }

            var bounds = CombinedBounds(renderers);
            var size = bounds.size;
            var scale = Mathf.Min(targetSize.x / Mathf.Max(0.01f, size.x),
                targetSize.z / Mathf.Max(0.01f, size.z));
            scale = Mathf.Min(scale, targetSize.y / Mathf.Max(0.01f, size.y));
            instance.transform.localScale *= scale;
            bounds = CombinedBounds(renderers);
            instance.transform.position += Vector3.up * -bounds.min.y;
            return instance;
        }

        private static Bounds CombinedBounds(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private Material MakeMaterial(string label, Color color, float emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ??
                         Shader.Find("Standard");
            var material = new Material(shader) { name = label, color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor") && emission > 0f)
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

        private static Vector3 ToWorld(Vector2 position, float height)
        {
            return new Vector3(position.x, height, position.y);
        }

        private static Vector2 ToPlanar(Vector3 position)
        {
            return new Vector2(position.x, position.z);
        }

        private void UpdateCharacterMotion()
        {
            if (playerVisual == null) return;
            playerIsMoving = playerIsMoving && state == RunState.Execute;
            var bob = playerIsMoving ? Mathf.Abs(Mathf.Sin(Time.time * 15f)) * 0.055f
                : Mathf.Sin(Time.time * 2.4f) * 0.012f;
            playerVisual.localPosition = playerVisualBasePosition + Vector3.up * bob;
            playerIsMoving = false;
            foreach (var hostile in hostiles)
            {
                if (hostile.Visual == null) continue;
                hostile.Visual.localPosition = hostile.VisualBasePosition +
                    Vector3.up * (Mathf.Sin(Time.time * 2.2f + hostile.Phase) * 0.012f);
            }
        }

        private LineRenderer CreateLine(string objectName, Vector3[] points, Color color, float width,
            int sortingOrder = 5)
        {
            var gameObject = new GameObject(objectName);
            gameObject.transform.SetParent(transform, false);
            var line = gameObject.AddComponent<LineRenderer>();
            line.material = lineMaterial;
            line.useWorldSpace = true;
            line.positionCount = points.Length;
            var worldPoints = new Vector3[points.Length];
            for (var i = 0; i < points.Length; i++)
                worldPoints[i] = ToWorld(new Vector2(points[i].x, points[i].y), 0.06f + points[i].z);
            line.SetPositions(worldPoints);
            line.startWidth = width;
            line.endWidth = width;
            line.startColor = color;
            line.endColor = color;
            line.numCapVertices = 2;
            line.sortingOrder = sortingOrder;
            return line;
        }

        private LineRenderer CreateLoopLine(string objectName, Vector3[] points, Color color, float width,
            int sortingOrder = 5)
        {
            var line = CreateLine(objectName, points, color, width, sortingOrder);
            line.loop = true;
            return line;
        }

        private static Vector3[] RectanglePoints(Vector2 center, Vector2 scale)
        {
            var half = scale * 0.5f;
            return new[]
            {
                (Vector3)(center + new Vector2(-half.x, -half.y)),
                (Vector3)(center + new Vector2(half.x, -half.y)),
                (Vector3)(center + new Vector2(half.x, half.y)),
                (Vector3)(center + new Vector2(-half.x, half.y))
            };
        }

        private static Vector3[] RotatedRectanglePoints(Vector2 center, Vector2 scale, float degrees)
        {
            var points = RectanglePoints(Vector2.zero, scale);
            var rotation = Quaternion.Euler(0f, 0f, degrees);
            for (var i = 0; i < points.Length; i++)
                points[i] = rotation * points[i] + (Vector3)center;
            return points;
        }


        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString($"#{value}", out var color);
            return color;
        }
    }

    internal static class ColorExtensions
    {
        public static Color WithAlpha(this Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
