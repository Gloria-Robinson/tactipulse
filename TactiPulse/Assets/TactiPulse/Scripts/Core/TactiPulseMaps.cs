using UnityEngine;

namespace TactiPulse.Core
{
    internal enum MapWeather { Dust, Embers, Rain, Fog, Snow, Confetti }

    /// <summary>
    /// A location with its own arena. All maps share the stage rules (how many threats, how fast,
    /// how long), so scores stay comparable; each map decides where everything stands.
    /// Positions match the pre-rendered art in Resources/Art/Arenas, so move both together.
    /// </summary>
    internal sealed class ArenaMap
    {
        internal string Id;                 // Art file name in Resources/Art/Maps and Resources/Art/Arenas.
        internal string Name;
        internal string Mood;
        internal MapWeather Weather;
        internal string KeyLight;           // Hex colour of the main light.
        internal string Backdrop;           // Hex colour around the arena.
        internal bool Mirrored;             // Spawn on the right, extraction on the left.
        internal (Vector3 Center, Vector3 Size)[] Cover = { };
        internal int[] RoundCover = { };                     // Cover entries with a rounded shape.
        internal Vector3[][] Patrols = { };                  // By EnemySpec.Slot.
        internal Vector3[] Hazards = { };                    // By HazardSpec.Slot.
        internal (Vector3 From, Vector3 To)[] Gates = { };   // By LaserGateSpec.Slot.
        internal (Vector3 Position, Vector3 Direction)[] Turrets = { };
        internal Vector3[] Mines = { };                      // Each arena uses the first N it needs.
        internal (Vector3 From, Vector3 To) Slider;
        internal Vector3[] Consoles = { };                   // Switches that turn a laser off, by LaserGateSpec.Slot.
        internal Vector3[] Barrels = { };
        internal Vector3[] Ammo = { };
        internal Vector3 Medkit;
        internal Vector3 Intel;                              // Bonus chip, always somewhere dangerous.

        internal Vector3 Spawn => Side(TactiPulseArenaConfig.PlayerSpawn);
        internal Vector3 Extraction => Side(TactiPulseArenaConfig.ExtractionPosition);
        internal Vector3 ExtractionTrigger => Side(TactiPulseArenaConfig.ExtractionTriggerPosition);

        private Vector3 Side(Vector3 point) => Mirrored ? new Vector3(-point.x, point.y, point.z) : point;

        internal LaserGateSpec Place(LaserGateSpec spec) => new()
        {
            From = Gates[spec.Slot].From, To = Gates[spec.Slot].To, Slot = spec.Slot,
            Period = spec.Period, OnSeconds = spec.OnSeconds, Phase = spec.Phase
        };

        internal HazardSpec Place(HazardSpec spec) => new()
            { Center = Hazards[spec.Slot], Slot = spec.Slot, Radius = spec.Radius, Cycle = spec.Cycle, LiveSeconds = spec.LiveSeconds };

        internal TurretSpec Place(TurretSpec spec) => new()
            { Position = Turrets[spec.Slot].Position, Direction = Turrets[spec.Slot].Direction, Slot = spec.Slot, Interval = spec.Interval };

        internal SlidingCoverSpec Place(SlidingCoverSpec spec) => new()
            { From = Slider.From, To = Slider.To, Size = spec.Size, Speed = spec.Speed };
    }

    internal static class TactiPulseMaps
    {
        private static Vector3 P(float x, float z) => new(x, 0f, z);

        private static (Vector3, Vector3) C(float x, float z, float width, float depth, float height) =>
            (new Vector3(x, 0f, z), new Vector3(width, height, depth));

        internal static readonly ArenaMap[] All =
        {
            new()
            {
                Id = "StoneTown", Name = "STONE TOWN", Mood = "LANTERN DUSK", Weather = MapWeather.Dust, KeyLight = "FFD9B0", Backdrop = "1B1628",
                Cover = new[]
                {
                    C(0.1f, 0.2f, 1.7f, 1.7f, 0.7f),
                    C(-2.9f, 1.8f, 2.6f, 0.8f, 0.7f),
                    C(3f, 1.5f, 1.2f, 2.2f, 0.62f),
                    C(-2.1f, -2.1f, 2.5f, 1.1f, 0.62f),
                    C(3f, -1.9f, 2.3f, 1.1f, 0.8f)
                },
                RoundCover = new int[] { 0 },
                Patrols = new[]
                {
                    new[] { P(-5.02f, 1.74f), P(-5.11f, 3.08f), P(-3.8f, 3.09f), P(-6f, 3.6f) },
                    new[] { P(-0.01f, 2.93f), P(0.96f, 1.68f), P(-1.14f, 3.19f), P(2.5f, 3.31f) },
                    new[] { P(4.79f, -0.96f), P(2.41f, -0.52f), P(5.64f, -0.5f), P(5.99f, -1.35f) },
                    new[] { P(5.49f, 1.65f), P(6.54f, 0.4f), P(6.35f, 1.43f), P(6.29f, 2.58f) }
                },
                Hazards = new[] { P(0.17f, -1.92f), P(4.5f, -3.03f) },
                Gates = new[] { (P(4.5f, 1.6f), P(7.2f, 1.6f)), (P(-0.38f, -4.05f), P(-0.38f, -1.95f)) },
                Turrets = new[] { (P(4.75f, 4f), Vector3.back), (P(-7.1f, 0.38f), Vector3.right) },
                Mines = new[] { P(-4.11f, 0.39f), P(3.61f, 3.3f), P(1.33f, 1.93f), P(5.25f, 0.74f) },
                Slider = (P(5.86f, -2.31f), P(5.86f, 1.85f)),
                Consoles = new[] { P(4.74f, 2.42f), P(-1.67f, -3.4f) },
                Barrels = new[] { P(-6.36f, 2.1f), P(-0.97f, 1.72f) },
                Ammo = new[] { P(-3.58f, 2.75f), P(1.85f, 3.6f) },
                Medkit = P(4.65f, -1.6f), Intel = P(-6.24f, 3.52f)
            },
            new()
            {
                Id = "Kariakoo", Name = "KARIAKOO MARKET", Mood = "MIDDAY RUSH", Weather = MapWeather.Dust, KeyLight = "FFF4DC", Backdrop = "29190B", Mirrored = true,
                Cover = new[]
                {
                    C(3.2f, 1.5f, 1.6f, 1.4f, 0.65f),
                    C(0.7f, 1.7f, 1.6f, 1.4f, 0.65f),
                    C(-3.3f, 1.3f, 1.2f, 2f, 1f),
                    C(-1.4f, -1.5f, 2.8f, 1.35f, 0.95f),
                    C(2.7f, -1.3f, 0.8f, 2.4f, 1.1f)
                },
                RoundCover = new int[] {  },
                Patrols = new[]
                {
                    new[] { P(6.46f, 2.68f), P(5.89f, 1.84f), P(4.87f, 2.07f), P(4.98f, 3.58f) },
                    new[] { P(-2.75f, 3.58f), P(0.89f, 3.51f), P(-1.6f, 2.32f), P(-1.02f, 0.91f) },
                    new[] { P(-2.13f, -3.72f), P(-5.18f, -2.76f), P(-5.62f, -0.43f), P(-5.4f, -1.39f) },
                    new[] { P(-6.58f, 2.69f), P(-6.58f, 1.4f), P(-6.44f, 0.47f), P(-5.41f, 2.85f) }
                },
                Hazards = new[] { P(0.93f, -2.07f), P(-4.63f, 2f) },
                Gates = new[] { (P(-5.19f, 1.37f), P(-5.19f, 4.05f)), (P(7.2f, 0.01f), P(4.24f, 0.01f)) },
                Turrets = new[] { (P(-4.46f, 4f), Vector3.back), (P(0.41f, -4f), Vector3.forward) },
                Mines = new[] { P(-2.23f, 3.04f), P(-0.72f, -0.19f), P(-3.9f, -1.15f), P(-6.28f, -3.17f) },
                Slider = (P(-1.12f, -0.09f), P(-1.12f, 3.06f)),
                Consoles = new[] { P(-5f, 0.51f), P(5.67f, 0.82f) },
                Barrels = new[] { P(3.88f, 2.79f), P(1.86f, 3.05f) },
                Ammo = new[] { P(0.95f, 0.31f), P(-6.32f, -1.16f) },
                Medkit = P(-4.49f, -3.51f), Intel = P(-2.63f, -3.58f)
            },
            new()
            {
                Id = "BaobabRuins", Name = "BAOBAB RUINS", Mood = "LAST LIGHT", Weather = MapWeather.Embers, KeyLight = "FFB98A", Backdrop = "190F24",
                Cover = new[]
                {
                    C(0.1f, 0.3f, 1.9f, 1.9f, 1.7f),
                    C(-3.2f, 1.3f, 0.8f, 2.8f, 0.95f),
                    C(2.9f, 2f, 2.6f, 0.8f, 0.95f),
                    C(-1.9f, -2.3f, 2.6f, 0.8f, 0.95f),
                    C(3.4f, -1.6f, 0.8f, 2.2f, 0.95f)
                },
                RoundCover = new int[] { 0 },
                Patrols = new[]
                {
                    new[] { P(-5.3f, 1.27f), P(-4.94f, 2.37f), P(-5.16f, 3.37f), P(-4.12f, 0.91f) },
                    new[] { P(0.51f, 2.88f), P(1.09f, 1.83f), P(-0.9f, 1.98f), P(-0.28f, 3.44f) },
                    new[] { P(2.75f, -3.34f), P(5.93f, -2.66f), P(5.7f, -0.74f), P(3.96f, -3.71f) },
                    new[] { P(6.03f, 1.61f), P(5.86f, 0.48f), P(6.43f, 2.82f), P(4.83f, 2.86f) }
                },
                Hazards = new[] { P(3.38f, 0.53f), P(-2.12f, 2.18f) },
                Gates = new[] { (P(4.95f, 1.23f), P(7.2f, 1.23f)), (P(-7.2f, -1.09f), P(-4.17f, -1.09f)) },
                Turrets = new[] { (P(4.57f, 4f), Vector3.back), (P(7.1f, -0.95f), Vector3.left) },
                Mines = new[] { P(6.49f, -3.55f), P(1.75f, -2.81f), P(4.47f, -1.27f), P(3.58f, 3.16f) },
                Slider = (P(6.03f, -3.35f), P(6.03f, 0.9f)),
                Consoles = new[] { P(4.73f, 2.39f), P(-4.02f, -0.3f) },
                Barrels = new[] { P(-6.11f, 0.69f), P(1.41f, 3.35f) },
                Ammo = new[] { P(0.57f, -1.39f), P(1.53f, 0.9f) },
                Medkit = P(4.97f, -3.39f), Intel = P(3.17f, -3.55f)
            },
            new()
            {
                Id = "Basecamp", Name = "KILIMANJARO CAMP", Mood = "SNOWFALL", Weather = MapWeather.Snow, KeyLight = "E4EEFF", Backdrop = "071F3A", Mirrored = true,
                Cover = new[]
                {
                    C(2.8f, 1.5f, 2.1f, 1.8f, 1f),
                    C(-2.3f, 2f, 2.1f, 1.7f, 1f),
                    C(-0.1f, -0.4f, 2f, 1.4f, 0.8f),
                    C(2f, -2.3f, 2f, 1f, 0.65f),
                    C(-3.4f, -1.5f, 1.1f, 2f, 0.65f)
                },
                RoundCover = new int[] { 0, 1, 2 },
                Patrols = new[]
                {
                    new[] { P(6.17f, 3.46f), P(3.59f, 3.16f), P(6.58f, 1.41f), P(5.51f, 2.17f) },
                    new[] { P(-0.34f, 3.59f), P(-0.47f, 2.68f), P(-0.16f, 1.48f), P(0.92f, 3.16f) },
                    new[] { P(-4.03f, -3.66f), P(-6.04f, -1.89f), P(-4.76f, -2.21f), P(-6.45f, -3.72f) },
                    new[] { P(-4.6f, 2.35f), P(-6f, 2.28f), P(-6.55f, 0.37f), P(-5.54f, 1.61f) }
                },
                Hazards = new[] { P(0.4f, 1.5f), P(-5.76f, -0.34f) },
                Gates = new[] { (P(-4.77f, 1.31f), P(-7.2f, 1.31f)), (P(7.2f, -0.8f), P(4.05f, -0.8f)) },
                Turrets = new[] { (P(-3.88f, 4f), Vector3.back), (P(7.1f, 0.47f), Vector3.left) },
                Mines = new[] { P(2.3f, -1.15f), P(-5.06f, 3.17f), P(-2.05f, -3.09f), P(0.47f, -3.58f) },
                Slider = (P(-6.25f, -2.5f), P(-6.25f, 0.17f)),
                Consoles = new[] { P(-3.91f, 1.4f), P(4.23f, 0.02f) },
                Barrels = new[] { P(2.54f, 3.12f), P(-1.44f, 3.56f) },
                Ammo = new[] { P(-0.55f, -1.65f), P(-2.65f, 0.09f) },
                Medkit = P(-3.69f, -3.56f), Intel = P(-5.51f, -3.53f)
            },
            new()
            {
                Id = "Savanna", Name = "SAVANNA STATION", Mood = "GOLDEN HOUR", Weather = MapWeather.Dust, KeyLight = "FFDCA0", Backdrop = "3A1B09",
                Cover = new[]
                {
                    C(1.5f, 1.9f, 2.7f, 1.35f, 1f),
                    C(-2.9f, 1.1f, 1.3f, 2.8f, 0.75f),
                    C(0f, -0.9f, 1.4f, 1.4f, 1.2f),
                    C(-2.3f, -2.5f, 2.6f, 0.7f, 0.6f),
                    C(3.6f, -1.4f, 1.3f, 2.4f, 0.75f)
                },
                RoundCover = new int[] { 2 },
                Patrols = new[]
                {
                    new[] { P(-3.91f, 3.53f), P(-4.43f, 2.46f), P(-6.45f, 1.23f), P(-6.03f, 2.87f) },
                    new[] { P(-0.48f, 0.64f), P(-1.41f, 2.41f), P(-0.38f, 3.25f), P(-0.7f, 1.81f) },
                    new[] { P(5.83f, -3.39f), P(4.07f, -3.71f), P(4.98f, -2.71f), P(6.41f, -2.6f) },
                    new[] { P(6.39f, 1.93f), P(6.39f, 0.52f), P(4.62f, 0.49f), P(5.29f, 2.24f) }
                },
                Hazards = new[] { P(1.57f, -1.5f), P(4.94f, 0.83f) },
                Gates = new[] { (P(5.64f, 1.13f), P(5.64f, 4.05f)), (P(-7.2f, -0.21f), P(-3.78f, -0.21f)) },
                Turrets = new[] { (P(4.97f, 4f), Vector3.back), (P(7.1f, -0.43f), Vector3.left) },
                Mines = new[] { P(3.19f, -3.44f), P(3.25f, 0.59f), P(-2.93f, -1.28f), P(-0.21f, -3.43f) },
                Slider = (P(0.78f, -3.37f), P(4.07f, -3.37f)),
                Consoles = new[] { P(4.66f, 2.62f), P(-5.51f, 0.6f) },
                Barrels = new[] { P(6.31f, -1.53f), P(-2.12f, 3.14f) },
                Ammo = new[] { P(-1.7f, 0.93f), P(2.41f, 3.43f) },
                Medkit = P(6.27f, -3.57f), Intel = P(5.17f, -2.69f)
            },
            new()
            {
                Id = "FerryPier", Name = "FERRY PIER", Mood = "SEA BREEZE", Weather = MapWeather.Fog, KeyLight = "FFEFD0", Backdrop = "06565E", Mirrored = true,
                Cover = new[]
                {
                    C(1.3f, 1.8f, 3.4f, 1.25f, 0.8f),
                    C(-2.9f, 0.3f, 1.25f, 3.2f, 0.8f),
                    C(3.5f, -1f, 1.2f, 2.2f, 0.5f),
                    C(-0.3f, -2f, 2.4f, 1.1f, 0.55f)
                },
                RoundCover = new int[] { 3 },
                Patrols = new[]
                {
                    new[] { P(6.44f, 2.87f), P(3.74f, 2.32f), P(4.79f, 2.41f), P(5.88f, 1.28f) },
                    new[] { P(-2.22f, 3.57f), P(1.09f, 3.45f), P(-0.49f, 3.21f), P(-4.2f, 2.8f) },
                    new[] { P(-3.23f, -2.01f), P(-6.47f, -2.46f), P(-5.73f, -0.36f), P(-3.01f, -3.32f) },
                    new[] { P(-6.17f, 0.47f), P(-6.19f, 1.59f), P(-6.49f, 2.79f), P(-5.1f, 2.56f) }
                },
                Hazards = new[] { P(-4.2f, -2.46f), P(4.77f, 0.5f) },
                Gates = new[] { (P(-5.2f, 0.76f), P(-5.2f, 4.05f)), (P(2.6f, -4.05f), P(2.6f, -1.69f)) },
                Turrets = new[] { (P(-4.3f, 4f), Vector3.back), (P(7.1f, -0.12f), Vector3.left) },
                Mines = new[] { P(-3.98f, 2.61f), P(-5.52f, -0.42f), P(2.23f, -0.52f), P(-2.11f, -2.22f) },
                Slider = (P(-0.4f, -3.2f), P(-5.3f, -3.2f)),
                Consoles = new[] { P(-4.35f, 0.71f), P(1.79f, -3.6f) },
                Barrels = new[] { P(4f, 3.43f), P(2f, 3.27f) },
                Ammo = new[] { P(0.5f, -0.35f), P(-2.33f, 2.53f) },
                Medkit = P(-6.41f, -3.57f), Intel = P(6.49f, 2.77f)
            },
            new()
            {
                Id = "CargoDock", Name = "CARGO DOCK", Mood = "SODIUM HAZE", Weather = MapWeather.Rain, KeyLight = "FFE2A8", Backdrop = "0E0A03",
                Cover = new[]
                {
                    C(-3.1f, 1f, 1.2f, 3f, 1.2f),
                    C(-0.6f, -1.3f, 3f, 1.2f, 1.2f),
                    C(0.9f, 2.3f, 3f, 1.2f, 1.2f),
                    C(3.6f, -1.2f, 1.2f, 3f, 1.2f)
                },
                RoundCover = new int[] {  },
                Patrols = new[]
                {
                    new[] { P(-3.7f, 3.3f), P(-5.72f, 0.91f), P(-5.17f, 2.17f), P(-5.71f, 3.43f) },
                    new[] { P(4.1f, 1.21f), P(4.08f, 2.36f), P(3.11f, 1.75f), P(2.39f, 0.66f) },
                    new[] { P(4.91f, -3.71f), P(4.87f, -0.55f), P(6.14f, -2.79f), P(5.07f, -2.09f) },
                    new[] { P(6.24f, 0.57f), P(5.25f, 0.41f), P(5.84f, 1.38f), P(6.46f, 2.71f) }
                },
                Hazards = new[] { P(2.06f, -1.62f), P(5.41f, -1.3f) },
                Gates = new[] { (P(4.98f, 1.74f), P(7.2f, 1.74f)), (P(-7.2f, -0.58f), P(-3.62f, -0.58f)) },
                Turrets = new[] { (P(5.05f, 4f), Vector3.back), (P(-7.1f, 1.86f), Vector3.right) },
                Mines = new[] { P(-3.23f, -3.57f), P(6.22f, 1.06f), P(4.28f, -3.39f), P(-2f, 3.25f) },
                Slider = (P(-0.81f, 0.96f), P(2.2f, 0.96f)),
                Consoles = new[] { P(4.77f, 2.52f), P(-4.6f, 0.24f) },
                Barrels = new[] { P(-6.5f, 3.03f), P(3.03f, 3.4f) },
                Ammo = new[] { P(-4.41f, 3.01f), P(4.7f, 0.54f) },
                Medkit = P(-1.48f, 1.75f), Intel = P(-1.6f, 0.34f)
            },
            new()
            {
                Id = "Hangar9", Name = "HANGAR 9", Mood = "NIGHT SHIFT", Weather = MapWeather.Dust, KeyLight = "E4EEFF", Backdrop = "03070C", Mirrored = true,
                Cover = new[]
                {
                    C(-0.9f, 1.7f, 3.6f, 1.35f, 1.2f),
                    C(3.2f, 0.9f, 1.4f, 2.3f, 1.2f),
                    C(0.9f, -1.9f, 2.8f, 0.8f, 0.8f),
                    C(-3.4f, -1.5f, 1.4f, 2.1f, 1.2f)
                },
                RoundCover = new int[] {  },
                Patrols = new[]
                {
                    new[] { P(6.05f, 3.02f), P(5.21f, 3.59f), P(3.86f, 2.95f), P(5.09f, 1.38f) },
                    new[] { P(0.79f, 3.43f), P(-2.5f, 2.91f), P(-3.56f, 2.93f), P(-1.85f, 3.53f) },
                    new[] { P(-4.39f, -3.61f), P(-5.98f, -1.41f), P(-6.27f, -2.82f), P(-4.84f, -0.54f) },
                    new[] { P(-5.99f, 0.61f), P(-5.57f, 1.41f), P(-5.14f, 2.29f), P(-6.29f, 2.58f) }
                },
                Hazards = new[] { P(-1.02f, 0.16f), P(3.47f, -1.5f) },
                Gates = new[] { (P(-4.7f, 1.3f), P(-7.2f, 1.3f)), (P(7.2f, -1.06f), P(4.4f, -1.06f)) },
                Turrets = new[] { (P(-3.63f, 4f), Vector3.back), (P(-7.1f, 0.31f), Vector3.right) },
                Mines = new[] { P(-3.74f, 1.43f), P(-6.47f, -1.47f), P(0.47f, -3.22f), P(-1.97f, -2.24f) },
                Slider = (P(1.36f, -0.56f), P(-2.04f, -0.56f)),
                Consoles = new[] { P(-5.48f, 0.43f), P(6.38f, -0.24f) },
                Barrels = new[] { P(-3.37f, -3.26f), P(1.74f, 3.58f) },
                Ammo = new[] { P(4f, 3.43f), P(-3.82f, 2.76f) },
                Medkit = P(1.31f, 1.33f), Intel = P(-4.83f, -3.3f)
            },
            new()
            {
                Id = "MainStage", Name = "MAIN STAGE", Mood = "LIVE FINALS", Weather = MapWeather.Confetti, KeyLight = "C4D4FF", Backdrop = "000209",
                Cover = new[]
                {
                    C(-2.8f, 1.2f, 1.1f, 3f, 1f),
                    C(2.7f, 1.1f, 1.1f, 2.8f, 1f),
                    C(0f, -0.2f, 1.6f, 1.6f, 1f),
                    C(-2.2f, -2.3f, 2.2f, 0.9f, 0.95f),
                    C(2.9f, -2.1f, 2.2f, 0.9f, 0.95f)
                },
                RoundCover = new int[] { 2 },
                Patrols = new[]
                {
                    new[] { P(-5.59f, 3.31f), P(-4.22f, 1f), P(-4.23f, 2.03f), P(-4.64f, 3.23f) },
                    new[] { P(1.06f, 1.1f), P(-1.21f, 2.28f), P(-0.26f, 2.66f), P(1.4f, 2.52f) },
                    new[] { P(5.42f, -0.67f), P(5.23f, -3.41f), P(3f, -3.66f), P(5.9f, -3.44f) },
                    new[] { P(6.46f, 1.57f), P(6.32f, 0.58f), P(5.5f, 0.96f), P(6.08f, 2.69f) }
                },
                Hazards = new[] { P(-0.96f, 1.51f), P(-0.45f, -2.67f) },
                Gates = new[] { (P(4.86f, 1.87f), P(7.2f, 1.87f)), (P(-7.2f, -0.95f), P(-3.72f, -0.95f)) },
                Turrets = new[] { (P(3.66f, 4f), Vector3.back), (P(-7.1f, 2.89f), Vector3.right) },
                Mines = new[] { P(6.44f, 0.82f), P(4.28f, -0.23f), P(1.54f, -3.22f), P(1.22f, 2.99f) },
                Slider = (P(1.99f, -1.02f), P(6.26f, -1.02f)),
                Consoles = new[] { P(4.11f, 2.17f), P(-2.89f, -0.72f) },
                Barrels = new[] { P(-6.09f, 2.25f), P(-0.62f, 3.53f) },
                Ammo = new[] { P(0.78f, -1.44f), P(5.1f, 0.76f) },
                Medkit = P(3.47f, -3.16f), Intel = P(5.89f, -3.36f)
            }
        };
    }
}
