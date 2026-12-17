using System.Collections.Generic;
using UnityEngine;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// An animated soldier. Legs and upper body are separate layers of one sheet, so a character can
    /// run one way while aiming another. Speed and stride come from how far its owner really moved.
    /// Sheet layout (Art/Characters/*_Sheet): 16 columns of headings, 22.5 degrees apart, and rows of
    /// 8 running legs, 1 standing legs, aim, fire, 2 reload, 2 falling, 1 down.
    /// </summary>
    internal sealed class TactiPulseCharacter
    {
        private const int Headings = 16;
        private const int FrameSize = 192;
        private const float PixelsPerUnit = FrameSize / 2.4f;
        private const int RunFrames = 8, StandRow = 8, AimRow = 9, FireRow = 10, ReloadRow = 11, FallRow = 13;
        private const float StrideLength = 1.76f;       // Floor covered by one full run cycle, so feet do not slide.
        private const float FireSeconds = 0.07f;
        private const float FlinchSeconds = 0.22f;
        private const float FallFrameSeconds = 0.09f;
        private const float DownSeconds = 2.2f;

        private static readonly Dictionary<string, Sprite[]> Sheets = new();

        private readonly Transform owner;
        private readonly Transform body;
        private readonly Transform upperBody;
        private readonly SpriteRenderer legs;
        private readonly SpriteRenderer upper;
        private readonly SpriteRenderer shadow;
        private readonly Sprite[] frames;
        private readonly float scale;
        private Vector3 lastPosition;
        private Vector3 heading = Vector3.forward;
        private float speed;
        private float stride;
        private float fireTimer;
        private float flinchTimer;
        private float downTime = -1f;
        private Vector3 fallHeading;

        internal Transform Body => body;
        internal Vector3 BaseScale { get; }
        internal bool Down => downTime >= 0f;
        internal bool Gone => downTime > DownSeconds;
        internal float Speed => speed;

        /// <summary>True on the frame a foot lands.</summary>
        internal bool Stepped { get; private set; }

        internal TactiPulseCharacter(Transform owner, string sheet, float scale)
        {
            this.owner = owner;
            this.scale = scale;
            frames = LoadSheet(sheet);
            lastPosition = owner.position;
            shadow = Layer("Contact Shadow", owner, 11);
            var soft = TactiPulseHud.Load("Characters/Soft");
            if (soft != null) shadow.sprite = Sprite.Create(soft, new Rect(0f, 0f, soft.width, soft.height), new Vector2(0.5f, 0.5f), soft.width);
            shadow.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            shadow.transform.localScale = new Vector3(1.15f, 1.15f, 1f) * scale;
            shadow.color = new Color(0f, 0f, 0f, 0.55f);

            body = new GameObject(sheet).transform;
            body.SetParent(owner, false);
            // Stretching the height cancels the squash from looking down at an upright picture.
            BaseScale = new Vector3(scale, scale / Mathf.Cos(Core.TactiPulseArenaConfig.CameraPitch * Mathf.Deg2Rad), scale);
            body.localScale = BaseScale;
            legs = Layer("Legs", body, 20);
            upper = Layer("Upper Body", body, 21);
            upperBody = upper.transform;
        }

        private static SpriteRenderer Layer(string label, Transform parent, int order)
        {
            var layer = new GameObject(label);
            layer.transform.SetParent(parent, false);
            var renderer = layer.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        private static Sprite[] LoadSheet(string sheet)
        {
            if (Sheets.TryGetValue(sheet, out var cached) && cached[0] != null) return cached;
            var texture = TactiPulseHud.Load("Characters/" + sheet);
            if (texture == null) return null;
            var rows = texture.height / FrameSize;
            var sprites = new Sprite[rows * Headings];
            for (var i = 0; i < sprites.Length; i++)
                sprites[i] = Sprite.Create(texture,
                    new Rect(i % Headings * FrameSize, texture.height - (i / Headings + 1) * FrameSize, FrameSize, FrameSize),
                    new Vector2(0.5f, 0.27f), PixelsPerUnit, 0u, SpriteMeshType.FullRect);
            Sheets[sheet] = sprites;
            return sprites;
        }

        internal static int HeadingIndex(Vector3 direction) =>
            Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 360f) / (360f / Headings)) % Headings;

        private Sprite Frame(int row, Vector3 direction) => frames[row * Headings + HeadingIndex(direction)];

        internal void Fire() => fireTimer = FireSeconds;

        internal void Flinch() => flinchTimer = FlinchSeconds;

        /// <summary>Fall on the back, facing whoever fired.</summary>
        internal void Fall(Vector3 towardsShooter)
        {
            if (Down) return;
            towardsShooter.y = 0f;
            fallHeading = towardsShooter.sqrMagnitude > 0.01f ? towardsShooter : owner.forward;
            downTime = 0f;
        }

        internal void StandUp()
        {
            downTime = -1f;
            flinchTimer = fireTimer = speed = 0f;
            lastPosition = owner.position;
            Tint(Color.white);
        }

        /// <param name="aim">Where the upper body points.</param>
        /// <param name="reload">0 to 1 while reloading, otherwise negative.</param>
        /// <param name="order">Sorting order: nearer characters are drawn over farther ones.</param>
        internal void Tick(float deltaTime, Vector3 aim, float reload, int order, bool calm)
        {
            if (frames == null) return;
            legs.sortingOrder = order;
            upper.sortingOrder = order + 1;
            body.rotation = Quaternion.Euler(0f, Core.TactiPulseArenaConfig.CameraYaw, 0f);
            body.localScale = BaseScale;
            shadow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Stepped = false;
            if (Down)
            {
                TickDown(deltaTime);
                return;
            }

            var moved = owner.position - lastPosition;
            moved.y = 0f;
            lastPosition = owner.position;
            if (moved.magnitude > 1.5f) moved = Vector3.zero;       // Placed at a new spot, not walking there.
            var now = deltaTime > 0f ? moved.magnitude / deltaTime : 0f;
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-22f * deltaTime));
            if (moved.sqrMagnitude > 1e-6f) heading = moved.normalized;
            var running = speed > 0.4f;

            // Running away from the aim direction means running backwards: same legs, played in reverse.
            var backwards = running && Vector3.Dot(heading, aim) < -0.2f;
            var before = Mathf.FloorToInt(stride * 2f);
            if (running) stride = Mathf.Repeat(stride + (backwards ? -1f : 1f) * moved.magnitude / (StrideLength * scale), 1f);
            Stepped = running && Mathf.FloorToInt(stride * 2f) != before;
            legs.sprite = running
                ? Frame(Mathf.Min(RunFrames - 1, Mathf.FloorToInt(stride * RunFrames)), backwards ? -heading : heading)
                : Frame(StandRow, aim);

            fireTimer = Mathf.Max(0f, fireTimer - deltaTime);
            upper.enabled = true;
            upper.sprite = Frame(fireTimer > 0f ? FireRow : reload >= 0f ? ReloadRow + (reload < 0.5f ? 0 : 1) : AimRow, aim);
            var bob = running ? Mathf.Abs(Mathf.Sin(stride * Mathf.PI * 2f)) * 0.05f : 0.012f * Mathf.Sin(Time.time * 2.4f + owner.position.x);

            // Being hit: a red flash, a quick shake and a squash.
            flinchTimer = Mathf.Max(0f, flinchTimer - deltaTime);
            var hurt = flinchTimer / FlinchSeconds;
            var shake = calm ? 0f : Mathf.Sin(flinchTimer * 90f) * 0.07f * hurt;
            body.localPosition = Vector3.zero;
            upperBody.localPosition = new Vector3(shake, bob - 0.06f * hurt, 0f);
            Tint(Color.Lerp(Color.white, new Color(1f, 0.32f, 0.28f), hurt));
        }

        private void TickDown(float deltaTime)
        {
            downTime += deltaTime;
            var frame = Mathf.Min(2, Mathf.FloorToInt(downTime / FallFrameSeconds));
            legs.sprite = Frame(FallRow + frame, fallHeading);
            upper.enabled = false;
            body.localPosition = Vector3.zero;
            legs.sortingOrder = 13;         // Others step over the fallen.
            Tint(Color.white);
        }

        /// <summary>Fade a fallen hostile away after it has been seen.</summary>
        internal void FadeOut()
        {
            var alpha = Mathf.Clamp01((DownSeconds - downTime) / 0.6f);
            legs.color = new Color(1f, 1f, 1f, alpha);
            shadow.color = new Color(0f, 0f, 0f, 0.55f * alpha);
        }

        private void Tint(Color color)
        {
            legs.color = color;
            upper.color = color;
        }
    }
}
