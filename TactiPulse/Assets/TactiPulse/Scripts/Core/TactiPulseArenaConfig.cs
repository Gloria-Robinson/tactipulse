using UnityEngine;

namespace TactiPulse.Core
{
    /// <summary>
    /// Shared arena tuning values. Gameplay code reads this module instead of
    /// scattering balancing numbers across scene and presentation code.
    /// </summary>
    internal static class TactiPulseArenaConfig
    {
        internal const float PlayerMoveSpeed = 4.8f;
        internal const float HazardEnergyPerSecond = 18f;
        internal const float HostileProjectileDamage = 5f;
        internal const float PlayerShotCooldown = 0.18f;
        /// <summary>Metres per second gained per second: full speed in about 0.15 s.</summary>
        internal const float PlayerAcceleration = 32f;
        /// <summary>Braking is a little harder than accelerating, so stops feel planted.</summary>
        internal const float PlayerDeceleration = 40f;
        /// <summary>Degrees per second the operative turns toward the aim.</summary>
        internal const float PlayerTurnRate = 1080f;
        internal const float HostileAcceleration = 7f;
        internal const float HostileTurnRate = 420f;
        /// <summary>Hostiles hold fire until they face the operative within this many degrees.</summary>
        internal const float HostileFireCone = 12f;
        /// <summary>Barricade height: chest high, so the cover visibly stops rifle-height shots.</summary>
        internal const float CoverHeight = 1.15f;

        internal static readonly Vector3 PlayerSpawn = new(-5.55f, 0f, -2.55f);
        internal static readonly Vector3 ExtractionPosition = new(7.0f, 0f, 3.65f);
        internal static readonly Vector3 ExtractionTriggerPosition = new(7.1f, 0f, 3.7f);

        internal const float PlayerMinX = -7.2f;
        internal const float PlayerMaxX = 7.2f;
        internal const float PlayerMinZ = -4.05f;
        internal const float PlayerMaxZ = 4.05f;
        internal const float ExtractionTriggerRadiusSquared = 1.25f;
    }
}
