using UnityEngine;

namespace TactiPulse.Core
{
    internal sealed class EnemySpec
    {
        internal int Slot;                  // Which of the map's positions this one uses.
        internal Vector3[] Patrol;          // Patrol[0] is the spawn point.
        internal float MoveSpeed;
    }

    internal sealed class HazardSpec
    {
        internal int Slot;                  // Which of the map's positions this one uses.
        internal Vector3 Center;
        internal float Radius;
        internal float Cycle;               // 0 = always live.
        internal float LiveSeconds;         // Live window at the end of each cycle.
    }

    internal sealed class LaserGateSpec
    {
        internal int Slot;                  // Which of the map's positions this one uses.
        internal Vector3 From;
        internal Vector3 To;
        internal float Period;
        internal float OnSeconds;
        internal float Phase;
    }

    internal sealed class TurretSpec
    {
        internal int Slot;                  // Which of the map's positions this one uses.
        internal Vector3 Position;
        internal Vector3 Direction;
        internal float Interval;
    }

    internal sealed class SlidingCoverSpec
    {
        internal Vector3 From;
        internal Vector3 To;
        internal Vector3 Size;
        internal float Speed;
    }

    /// <summary>
    /// One arena of the run. Difficulty rises by data alone: shorter previews,
    /// faster fire, more threats and new obstacle types layered on each stage.
    /// Positions here are defaults; every <see cref="ArenaMap"/> supplies its own through the Slot numbers.
    /// </summary>
    internal sealed class ArenaStage
    {
        internal string Name;
        internal float PreviewSeconds;
        internal float ExecuteSeconds;
        internal float EnemyFireInterval;
        internal float EnemyProjectileSpeed;
        internal int ParryEveryNthShot;     // 0 = no parryable shots.
        internal EnemySpec[] Enemies = { };
        internal HazardSpec[] Hazards = { };
        internal LaserGateSpec[] Gates = { };
        internal TurretSpec[] Turrets = { };
        internal Vector3[] Mines = { };
        internal SlidingCoverSpec[] SlidingCover = { };
        internal int Barrels = 1;           // How many of the map's barrels and ammo crates are used.
        internal int AmmoCrates = 1;
    }

    internal static class TactiPulseArenaStages
    {
        private static Vector3 P(float x, float z) => new(x, 0f, z);

        private static readonly EnemySpec WestPatrol = new()
            { Slot = 0, Patrol = new[] { P(-4.85f, 2.25f), P(-3.75f, 3.25f), P(-5.65f, 3.45f), P(-6.2f, 1.55f) }, MoveSpeed = 0.8f };
        private static readonly EnemySpec NorthPatrol = new()
            { Slot = 1, Patrol = new[] { P(0.7f, 2.55f), P(2.35f, 3.35f), P(3.65f, 2.25f), P(1.8f, 0.65f) }, MoveSpeed = 0.9f };
        private static readonly EnemySpec EastPatrol = new()
            { Slot = 2, Patrol = new[] { P(4.75f, -1.85f), P(5.75f, -3.35f), P(4.15f, -3.85f), P(4.2f, -0.35f) }, MoveSpeed = 1.0f };
        private static readonly EnemySpec CoreGuard = new()
            { Slot = 3, Patrol = new[] { P(6.0f, 0.8f), P(6.4f, 2.6f), P(5.0f, 2.9f), P(5.0f, 0.9f) }, MoveSpeed = 1.15f };

        private static readonly LaserGateSpec CoreGate = new()
            { From = P(5.4f, 0.6f), To = P(5.4f, 4.05f), Period = 3f, OnSeconds = 1.5f };
        private static readonly TurretSpec NorthTurret = new()
            { Position = P(4.2f, 4.0f), Direction = Vector3.back, Interval = 1.8f };

        internal static readonly ArenaStage[] All =
        {
            new()
            {
                Name = "LEARN", PreviewSeconds = 5f, ExecuteSeconds = 40f,
                EnemyFireInterval = 3.0f, EnemyProjectileSpeed = 9f,
                Enemies = new[] { WestPatrol, EastPatrol },
                Hazards = new[] { new HazardSpec { Center = P(0.35f, -0.15f), Radius = 1.05f } }
            },
            new()
            {
                Name = "ADAPT", PreviewSeconds = 4.5f, ExecuteSeconds = 50f,
                EnemyFireInterval = 2.4f, EnemyProjectileSpeed = 10f, ParryEveryNthShot = 2,
                Enemies = new[] { WestPatrol, NorthPatrol, EastPatrol },
                Hazards = new[] { new HazardSpec { Center = P(0.35f, -0.15f), Radius = 1.05f, Cycle = 3f, LiveSeconds = 1.4f } },
                Gates = new[] { CoreGate },
                Turrets = new[] { NorthTurret },
                Mines = new[] { P(-2.0f, -2.6f), P(5.8f, 1.8f) },
                Barrels = 2
            },
            new()
            {
                Name = "CLUTCH", PreviewSeconds = 4f, ExecuteSeconds = 60f,
                EnemyFireInterval = 1.9f, EnemyProjectileSpeed = 12f, ParryEveryNthShot = 2,
                Enemies = new[] { WestPatrol, NorthPatrol, EastPatrol, CoreGuard },
                Hazards = new[]
                {
                    new HazardSpec { Center = P(0.35f, -0.15f), Radius = 1.05f, Cycle = 2.4f, LiveSeconds = 1.2f },
                    new HazardSpec { Slot = 1, Center = P(-5.3f, 0.2f), Radius = 0.7f }
                },
                Gates = new[]
                {
                    new LaserGateSpec { From = P(5.4f, 0.6f), To = P(5.4f, 4.05f), Period = 2.4f, OnSeconds = 1.3f },
                    new LaserGateSpec { Slot = 1, From = P(-7.2f, -1.0f), To = P(-3.95f, -1.0f), Period = 2.8f, OnSeconds = 1.4f, Phase = 1.2f }
                },
                Turrets = new[]
                {
                    new TurretSpec { Position = P(4.2f, 4.0f), Direction = Vector3.back, Interval = 1.5f },
                    new TurretSpec { Slot = 1, Position = P(-7.1f, -3.3f), Direction = Vector3.right, Interval = 2.0f }
                },
                Mines = new[] { P(-2.0f, -2.6f), P(5.8f, 1.8f), P(-4.6f, -1.9f), P(2.4f, 0.0f) },
                SlidingCover = new[]
                {
                    new SlidingCoverSpec { From = P(1.2f, -3.3f), To = P(6.2f, -3.3f), Size = new Vector3(0.9f, 0.52f, 0.9f), Speed = 1.6f }
                },
                Barrels = 2, AmmoCrates = 2
            }
        };
    }
}
