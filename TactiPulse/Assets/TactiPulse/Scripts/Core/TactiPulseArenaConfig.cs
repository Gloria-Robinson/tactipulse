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
        internal const float PreviewDuration = 3.5f;
        internal const float ExecuteDuration = 75f;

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
