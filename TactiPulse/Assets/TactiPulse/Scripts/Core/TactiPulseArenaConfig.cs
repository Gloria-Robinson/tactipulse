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
        internal const float HostileHitRadiusSquared = 0.36f;      // Measured on the floor, about body width.

        internal static readonly Vector3 PlayerSpawn = new(-5.55f, 0f, -2.55f);
        internal static readonly Vector3 ExtractionPosition = new(7.0f, 0f, 3.65f);
        internal static readonly Vector3 ExtractionTriggerPosition = new(7.1f, 0f, 3.7f);

        // View direction. The arena art is rendered from exactly this angle, so change both together.
        internal const float CameraPitch = 52f;
        internal const float CameraYaw = -20f;
        internal const float ArtWidth = 27f;            // World units covered by one arena picture.
        internal const float ArtHeight = ArtWidth * 1352f / 2400f;
        internal const float ArtRaise = 0.9f;           // Picture centre above the arena centre, along the view's up axis.

        internal const float PlayerMinX = -7.2f;
        internal const float PlayerMaxX = 7.2f;
        internal const float PlayerMinZ = -4.05f;
        internal const float PlayerMaxZ = 4.05f;
        // Body radius on the floor. Cover collision and the walkable deck both use it,
        // so a soldier's silhouette stays off crates and inside the arena edge.
        internal const float UnitRadius = 0.2f;
        internal const float UnitMinX = PlayerMinX + UnitRadius;
        internal const float UnitMaxX = PlayerMaxX - UnitRadius;
        internal const float UnitMinZ = PlayerMinZ + UnitRadius;
        internal const float UnitMaxZ = PlayerMaxZ - UnitRadius;
        internal const float ExtractionTriggerRadiusSquared = 1.25f;
    }
}
