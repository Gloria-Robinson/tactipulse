using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// Animates a humanoid combatant with the CC0 Quaternius clips through the
    /// Playables API: a locomotion layer (idle / walk / jog) under an upper-body
    /// weapon layer (carry / aim / shoot), plus a full-body death. Keeps the weapon
    /// in the right hand, pointing where the character aims, with recoil.
    /// Gameplay only sets <see cref="Velocity"/>, <see cref="Aiming"/>, <see cref="Recoil"/>
    /// and calls <see cref="Fire"/>, <see cref="Hit"/> and <see cref="Die"/>.
    /// </summary>
    public sealed class TactiPulseCharacterRig : MonoBehaviour
    {
        private const float WalkClipSpeed = 1.35f;   // Metres per second the walk clip covers.
        private const float JogClipSpeed = 3.6f;
        private const float Blend = 10f;

        private enum Lower { Idle, Walk, Jog, Death, Count }
        private enum Upper { Carry, Aim, Shoot, Hit, Count }

        /// <summary>World-space ground velocity. Drives the stride, the leg direction and the footsteps.</summary>
        public Vector3 Velocity { get; set; }
        public float Speed => new Vector3(Velocity.x, 0f, Velocity.z).magnitude;
        /// <summary>Hip turn applied this frame, relative to the facing (positive is right).</summary>
        internal float HipYaw => hipYaw;
        internal bool Backpedalling => backpedal;
        /// <summary>Raised on each foot plant with the foot's position and the speed at the time.</summary>
        public event System.Action<Vector3, float> Footstep;
        public bool Aiming { get; set; }
        public float Recoil { get; set; }
        public bool Dead { get; private set; }

        private PlayableGraph graph;
        private AnimationMixerPlayable lower;
        private AnimationMixerPlayable upper;
        private AnimationLayerMixerPlayable layers;
        private readonly AnimationClipPlayable[] lowerClips = new AnimationClipPlayable[(int)Lower.Count];
        private readonly AnimationClipPlayable[] upperClips = new AnimationClipPlayable[(int)Upper.Count];
        private readonly float[] lowerWeights = new float[(int)Lower.Count];
        private readonly float[] upperWeights = new float[(int)Upper.Count];
        private float shootTimer;
        private float hitTimer;
        private float shootLength = 0.3f;
        private float hitLength = 0.4f;
        private float upperLayerWeight = 1f;

        private const float WalkStride = 0.72f;      // Metres between foot plants.
        private const float JogStride = 1.05f;
        private float hipYaw;
        private bool backpedal;
        private float strideDistance;
        private bool leftFootNext;
        private double walkTime;
        private double jogTime;
        private Transform hips;
        private Transform spine;
        private Transform chest;
        private Transform upperChest;
        private Transform leftFoot;
        private Transform rightFoot;

        private Transform weapon;
        private Transform hand;
        private Vector3 gripOffset;
        private bool animated;

        /// <summary>Starts the animation graph. Without clips or a humanoid avatar the character keeps its bind pose.</summary>
        public void Initialize(Animator animator, TactiPulseArtLibrary art, Transform heldWeapon, Vector3 weaponGripOffset)
        {
            weapon = heldWeapon;
            gripOffset = weaponGripOffset;
            if (animator == null) return;
            hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (animator.isHuman)
            {
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            if (art == null || !art.HasAnimation || animator.avatar == null || !animator.avatar.isHuman) return;

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create($"{name} Rig");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(graph, "Animation", animator);

            lower = AnimationMixerPlayable.Create(graph, (int)Lower.Count);
            Connect(lower, lowerClips, (int)Lower.Idle, art.Idle);
            Connect(lower, lowerClips, (int)Lower.Walk, art.Walk);
            Connect(lower, lowerClips, (int)Lower.Jog, art.Jog);
            Connect(lower, lowerClips, (int)Lower.Death, art.Death);

            upper = AnimationMixerPlayable.Create(graph, (int)Upper.Count);
            Connect(upper, upperClips, (int)Upper.Carry, art.WeaponIdle);
            Connect(upper, upperClips, (int)Upper.Aim, art.WeaponAim);
            Connect(upper, upperClips, (int)Upper.Shoot, art.WeaponShoot);
            Connect(upper, upperClips, (int)Upper.Hit, art.Hit != null ? art.Hit : art.WeaponAim);
            // The cycles are stepped by hand (see Advance) so they can run backwards.
            lowerClips[(int)Lower.Walk].SetSpeed(0d);
            lowerClips[(int)Lower.Jog].SetSpeed(0d);
            shootLength = Mathf.Max(0.15f, art.WeaponShoot.length);
            hitLength = art.Hit != null ? Mathf.Max(0.2f, art.Hit.length) : 0.3f;

            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            graph.Connect(lower, 0, layers, 0);
            graph.Connect(upper, 0, layers, 1);
            layers.SetInputWeight(0, 1f);
            layers.SetInputWeight(1, 1f);
            layers.SetLayerMaskFromAvatarMask(1, UpperBodyMask());
            output.SetSourcePlayable(layers);

            lowerWeights[(int)Lower.Idle] = 1f;
            upperWeights[(int)Upper.Carry] = 1f;
            ApplyWeights();
            graph.Play();
            animated = true;
        }

        private void Connect(AnimationMixerPlayable mixer, AnimationClipPlayable[] slots, int index, AnimationClip clip)
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            slots[index] = playable;
            graph.Connect(playable, 0, mixer, index);
        }

        private static AvatarMask UpperBodyMask()
        {
            var mask = new AvatarMask();
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, false);
            foreach (var part in new[]
                     {
                         AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm,
                         AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers
                     })
                mask.SetHumanoidBodyPartActive(part, true);
            return mask;
        }

        public void Fire()
        {
            if (!animated || Dead) return;
            upperClips[(int)Upper.Shoot].SetTime(0d);
            shootTimer = shootLength;
        }

        public void Hit()
        {
            if (!animated || Dead) return;
            upperClips[(int)Upper.Hit].SetTime(0d);
            hitTimer = hitLength;
        }

        public void Die()
        {
            if (Dead) return;
            Dead = true;
            if (!animated) return;
            var death = lowerClips[(int)Lower.Death];
            death.SetTime(0d);
            death.SetDuration(death.GetAnimationClip().length);
        }

        private void Update()
        {
            if (!animated) return;
            var dt = Time.deltaTime;
            shootTimer = Mathf.Max(0f, shootTimer - dt);
            hitTimer = Mathf.Max(0f, hitTimer - dt);

            var lowerTarget = Lower.Idle;
            if (Dead) lowerTarget = Lower.Death;
            else if (Speed > 2.2f) lowerTarget = Lower.Jog;
            else if (Speed > 0.05f) lowerTarget = Lower.Walk;
            // Legs follow the travel direction while the torso keeps the aim; away from the
            // aim the cycle runs backwards. Cycle rate matches ground speed so feet do not skate.
            var legs = TactiPulseLocomotion.Legs(transform.forward, Velocity, backpedal);
            backpedal = !Dead && Speed > 0.05f && legs.backpedal;
            var targetYaw = Dead || Speed <= 0.05f ? 0f : legs.hipYaw;
            hipYaw = Mathf.LerpAngle(hipYaw, targetYaw, 1f - Mathf.Exp(-12f * dt));
            var direction = backpedal ? -1.0 : 1.0;
            walkTime = Advance(lowerClips[(int)Lower.Walk], walkTime, direction * Mathf.Clamp(Speed / WalkClipSpeed, 0.6f, 1.6f) * dt);
            jogTime = Advance(lowerClips[(int)Lower.Jog], jogTime, direction * Mathf.Clamp(Speed / JogClipSpeed, 0.8f, 1.6f) * dt);
            TrackFootsteps(dt);

            var upperTarget = hitTimer > 0f ? Upper.Hit : shootTimer > 0f ? Upper.Shoot : Aiming ? Upper.Aim : Upper.Carry;
            var step = 1f - Mathf.Exp(-Blend * dt);
            for (var i = 0; i < lowerWeights.Length; i++)
                lowerWeights[i] = Mathf.Lerp(lowerWeights[i], i == (int)lowerTarget ? 1f : 0f, Dead ? 1f : step);
            for (var i = 0; i < upperWeights.Length; i++)
                upperWeights[i] = Mathf.Lerp(upperWeights[i], i == (int)upperTarget ? 1f : 0f, i == (int)Upper.Shoot ? 1f : step);
            upperLayerWeight = Mathf.Lerp(upperLayerWeight, Dead ? 0f : 1f, Dead ? 1f : step);
            ApplyWeights();
        }

        private static double Advance(AnimationClipPlayable clip, double time, double delta)
        {
            var length = clip.GetAnimationClip().length;
            if (length <= 0f) return 0d;
            time = (time + delta) % length;
            if (time < 0d) time += length;
            clip.SetTime(time);
            return time;
        }

        private void TrackFootsteps(float dt)
        {
            if (Dead || Speed < 0.3f)
            {
                strideDistance = 0f;
                return;
            }
            strideDistance += Speed * dt;
            var stride = Speed > 2.2f ? JogStride : WalkStride;
            if (strideDistance < stride) return;
            strideDistance -= stride;
            var foot = leftFootNext ? leftFoot : rightFoot;
            leftFootNext = !leftFootNext;
            var position = foot != null ? foot.position : transform.position;
            position.y = transform.position.y;
            Footstep?.Invoke(position, Speed);
        }

        private void ApplyWeights()
        {
            for (var i = 0; i < lowerWeights.Length; i++) lower.SetInputWeight(i, lowerWeights[i]);
            for (var i = 0; i < upperWeights.Length; i++) upper.SetInputWeight(i, upperWeights[i]);
            layers.SetInputWeight(1, upperLayerWeight);
        }

        /// <summary>After the animation pose: keep the weapon in the hand, pointed along the aim.</summary>
        private void LateUpdate()
        {
            ApplyHipTwist();
            if (weapon == null) return;
            if (Dead)
            {
                weapon.gameObject.SetActive(false);
                return;
            }
            var aim = transform.rotation;
            var kick = Mathf.Sin(Mathf.Clamp01(Recoil) * Mathf.PI) * 0.09f;
            var anchor = hand != null ? hand.position : transform.position + aim * new Vector3(0.22f, 1.25f, 0.35f);
            weapon.SetPositionAndRotation(anchor + aim * (gripOffset + Vector3.back * kick),
                aim * Quaternion.Euler(-Recoil * 6f, 0f, 0f));
        }

        /// <summary>
        /// After the animation pose: turn the hips toward the travel direction and
        /// counter-twist the spine so the shoulders, arms and weapon stay on the aim.
        /// </summary>
        private void ApplyHipTwist()
        {
            if (!animated || hips == null || Mathf.Abs(hipYaw) < 0.1f) return;
            hips.rotation = Quaternion.AngleAxis(hipYaw, Vector3.up) * hips.rotation;
            var chain = new[] { spine, chest, upperChest };
            var count = 0;
            foreach (var bone in chain) if (bone != null) count++;
            if (count == 0) return;
            foreach (var bone in chain)
                if (bone != null) bone.rotation = Quaternion.AngleAxis(-hipYaw / count, Vector3.up) * bone.rotation;
        }

        private void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
