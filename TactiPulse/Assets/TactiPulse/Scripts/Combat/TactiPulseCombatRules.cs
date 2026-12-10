using System.Collections.Generic;
using UnityEngine;

namespace TactiPulse.Combat
{
    /// <summary>
    /// Pure combat calculations shared by the player, enemies, hazards, and
    /// projectiles. This is the primary seam for gameplay tests and balancing.
    /// </summary>
    internal static class TactiPulseCombatRules
    {
        internal static float ApplyDamage(float energy, float damage)
        {
            return Mathf.Max(0f, energy - Mathf.Max(0f, damage));
        }

        internal static bool Contains(IReadOnlyList<Bounds> volumes, Vector3 point, float sampleHeight)
        {
            var sample = new Vector3(point.x, sampleHeight, point.z);
            for (var i = 0; i < volumes.Count; i++)
                if (volumes[i].Contains(sample)) return true;
            return false;
        }

        internal static bool TryGetFirstHit(IReadOnlyList<Bounds> volumes, Vector3 from, Vector3 to,
            out Vector3 hitPoint)
        {
            var flatFrom = new Vector3(from.x, 0.5f, from.z);
            var flatTo = new Vector3(to.x, 0.5f, to.z);
            var delta = flatTo - flatFrom;
            var distance = delta.magnitude;
            hitPoint = flatTo;
            if (distance < 0.001f) return false;

            var ray = new Ray(flatFrom, delta / distance);
            var nearest = distance + 1f;
            var found = false;
            for (var i = 0; i < volumes.Count; i++)
            {
                if (!volumes[i].IntersectRay(ray, out var entry) || entry > distance || entry >= nearest) continue;
                nearest = entry;
                found = true;
            }

            if (found) hitPoint = ray.GetPoint(nearest);
            return found;
        }
    }
}
