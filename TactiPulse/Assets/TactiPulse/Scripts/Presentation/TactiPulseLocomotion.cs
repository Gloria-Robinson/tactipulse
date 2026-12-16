using UnityEngine;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// How a character's legs follow its movement while the torso keeps aiming.
    /// The animation library only has forward walk and jog cycles, so sideways
    /// movement turns the hips toward the travel direction (the spine twists back
    /// to the aim), and movement away from the aim plays the cycle in reverse.
    /// </summary>
    public static class TactiPulseLocomotion
    {
        /// <summary>Furthest the hips turn away from the aim before the torso twist would look broken.</summary>
        public const float MaxHipYaw = 75f;
        /// <summary>Hysteresis band: start backpedalling past this angle, stop below <see cref="ForwardAngle"/>.</summary>
        public const float BackpedalAngle = 115f;
        public const float ForwardAngle = 95f;

        /// <summary>
        /// Hip yaw in degrees relative to the facing (positive turns right) and whether
        /// the walk cycle runs backwards. <paramref name="wasBackpedalling"/> keeps the
        /// choice stable when moving near the sideways boundary.
        /// </summary>
        public static (float hipYaw, bool backpedal) Legs(Vector3 facing, Vector3 movement, bool wasBackpedalling)
        {
            facing.y = 0f;
            movement.y = 0f;
            if (facing.sqrMagnitude < 1e-6f || movement.sqrMagnitude < 1e-6f) return (0f, false);
            var angle = Vector3.SignedAngle(facing, movement, Vector3.up);
            var backpedal = Mathf.Abs(angle) > (wasBackpedalling ? ForwardAngle : BackpedalAngle);
            var legAngle = backpedal ? Mathf.DeltaAngle(0f, angle - 180f) : angle;
            return (Mathf.Clamp(legAngle, -MaxHipYaw, MaxHipYaw), backpedal);
        }

        public const float StrafeSpeedScale = 0.88f;
        public const float BackpedalSpeedScale = 0.72f;

        /// <summary>
        /// Fraction of full speed for moving in <paramref name="movement"/> while facing
        /// <paramref name="facing"/>: full toward the aim, slower sideways, slowest backwards.
        /// </summary>
        public static float SpeedScale(Vector3 facing, Vector3 movement)
        {
            facing.y = 0f;
            movement.y = 0f;
            if (facing.sqrMagnitude < 1e-6f || movement.sqrMagnitude < 1e-6f) return 1f;
            var alignment = Vector3.Dot(facing.normalized, movement.normalized);
            return alignment >= 0f ? Mathf.Lerp(StrafeSpeedScale, 1f, alignment)
                : Mathf.Lerp(StrafeSpeedScale, BackpedalSpeedScale, -alignment);
        }

        /// <summary>True when a shooter's facing is within <paramref name="toleranceDegrees"/> of its target.</summary>
        public static bool IsFacing(Vector3 facing, Vector3 toTarget, float toleranceDegrees)
        {
            facing.y = 0f;
            toTarget.y = 0f;
            if (facing.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f) return false;
            return Vector3.Angle(facing, toTarget) <= toleranceDegrees;
        }
    }
}
