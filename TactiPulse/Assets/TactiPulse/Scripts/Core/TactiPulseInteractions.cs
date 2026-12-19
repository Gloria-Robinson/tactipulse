using System;
using System.Collections.Generic;
using UnityEngine;

namespace TactiPulse.Core
{
    /// <summary>Tuning for everything the player can use in an arena.</summary>
    internal static class TactiPulseInteractionRules
    {
        internal const float PickupRadius = 0.85f;
        internal const float CrateRespawnSeconds = 9f;      // Crates return, so nobody is stuck without ammo.
        internal const float MedkitEnergy = 35f;

        internal const float SwitchRadius = 1.2f;
        internal const float SwitchHoldSeconds = 0.7f;

        internal const float BlastRadius = 1.9f;
        internal const int BlastDamage = 3;                 // Enough to eliminate one hostile.
        internal const float BlastPlayerDamage = 25f;
        internal const float BlastFuseSeconds = 0.14f;      // Delay when one barrel sets off another.

        internal const float DashSeconds = 0.16f;
        internal const float DashSpeed = 17f;
        internal const float DashCooldown = 1.2f;

        internal const float CloseCallRadius = 1.3f;        // A shot passing this near without hitting.
        internal const float ComboSeconds = 5f;             // Time to land the next action.
        internal const float MultiKillSeconds = 3.5f;
    }

    /// <summary>Magazine plus spare rounds. Holds no Unity objects so tests can drive it directly.</summary>
    internal sealed class AmmoClip
    {
        internal const int MagazineSize = 12;
        internal const int StartReserve = 24;
        internal const int MaxReserve = 48;
        internal const int CrateRounds = 18;
        internal const float ReloadSeconds = 1.1f;

        private float reloadLeft;

        internal int Loaded { get; private set; } = MagazineSize;
        internal int Reserve { get; private set; } = StartReserve;
        internal bool Reloading => reloadLeft > 0f;
        internal bool Empty => Loaded == 0 && Reserve == 0;
        internal bool Low => Loaded + Reserve <= 6;
        internal float ReloadProgress => Reloading ? 1f - reloadLeft / ReloadSeconds : 1f;

        /// <summary>Every arena starts with a full magazine; saved-up spare rounds are kept.</summary>
        internal void StartArena()
        {
            Loaded = MagazineSize;
            Reserve = Mathf.Max(Reserve, StartReserve);
            reloadLeft = 0f;
        }

        internal bool TryFire()
        {
            if (Reloading || Loaded == 0) return false;
            Loaded--;
            return true;
        }

        internal bool StartReload()
        {
            if (Reloading || Loaded == MagazineSize || Reserve == 0) return false;
            reloadLeft = ReloadSeconds;
            return true;
        }

        /// <summary>Returns true on the frame the reload finishes.</summary>
        internal bool Tick(float deltaTime)
        {
            if (!Reloading) return false;
            reloadLeft -= deltaTime;
            if (reloadLeft > 0f) return false;
            reloadLeft = 0f;
            var rounds = Mathf.Min(MagazineSize - Loaded, Reserve);
            Loaded += rounds;
            Reserve -= rounds;
            return true;
        }

        internal bool AddCrate()
        {
            if (Reserve >= MaxReserve) return false;
            Reserve = Mathf.Min(MaxReserve, Reserve + CrateRounds);
            return true;
        }
    }

    /// <summary>
    /// The path drawn during Preview. It earns a bonus only when it leads to the exit, and the bonus
    /// grows with how much of it the player really walked.
    /// </summary>
    internal sealed class RoutePlan
    {
        internal const float Spacing = 0.4f;
        internal const float FollowRadius = 0.9f;
        internal const float ExitRadius = 1.6f;
        internal const int MaxPoints = 160;

        private readonly List<Vector3> points = new();
        private readonly List<bool> walked = new();
        private int walkedCount;
        private Vector3 last;

        internal IReadOnlyList<Vector3> Points => points;
        internal bool Started => points.Count > 1;
        internal bool ReachesExit { get; private set; }
        internal float Progress => points.Count == 0 ? 0f : walkedCount / (float)points.Count;
        internal int Bonus => ReachesExit ? Mathf.RoundToInt(TactiPulseScoreRules.RouteFollowed * Progress) : 0;

        internal void Clear()
        {
            points.Clear();
            walked.Clear();
            walkedCount = 0;
            ReachesExit = false;
        }

        internal void Begin(Vector3 start)
        {
            Clear();
            Append(start);
            last = start;
        }

        /// <summary>Extend the line evenly. Parts over cover are left out because nobody can walk there.</summary>
        internal void DrawTo(Vector3 target, Vector3 exit, Func<Vector3, bool> blocked)
        {
            if (points.Count == 0 || ReachesExit) return;
            while (points.Count < MaxPoints)
            {
                var step = target - last;
                step.y = 0f;
                if (step.magnitude < Spacing) return;
                last += step.normalized * Spacing;
                if (blocked == null || !blocked(last)) Append(last);
                var gap = exit - last;
                gap.y = 0f;
                if (gap.magnitude > ExitRadius) continue;
                ReachesExit = true;
                return;
            }
        }

        internal void Visit(Vector3 position)
        {
            for (var i = 0; i < points.Count; i++)
            {
                if (walked[i]) continue;
                var gap = points[i] - position;
                gap.y = 0f;
                if (gap.sqrMagnitude > FollowRadius * FollowRadius) continue;
                walked[i] = true;
                walkedCount++;
            }
        }

        private void Append(Vector3 point)
        {
            points.Add(point);
            walked.Add(false);
        }
    }
}
