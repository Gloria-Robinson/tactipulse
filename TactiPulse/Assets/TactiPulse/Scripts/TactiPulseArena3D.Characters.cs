using System.Collections.Generic;
using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;

namespace TactiPulse
{
    /// <summary>Animates the operative and hostiles, with the dust, sparks and knockback around them.</summary>
    public sealed partial class TactiPulseArena3D
    {
        private const float GunHeight = 1.4f;
        private const float MuzzleReach = 0.8f;
        private const float AimHeight = 1f;          // The pointer aims at bodies, not at the floor behind them.
        private const float WalkResponse = 15f;         // Reaches full speed, and stops, in about 0.07 seconds.
        private const float FallenSeconds = 1.1f;       // See the operative go down before the results card.

        private sealed class Puff
        {
            public Transform Root;
            public SpriteRenderer Renderer;
            public Vector3 Velocity;
            public Color Color;
            public float Life;
            public float MaxLife;
            public float Size;
            public float Growth;
        }

        private readonly List<Puff> puffs = new();
        private readonly List<TactiPulseCharacter> fallen = new();
        private TactiPulseCharacter playerCharacter;
        private Vector3 walk;

        private bool OperativeFalling => runRecorded && runClock.Outcome != RunOutcome.Extracted && elapsed - runEndedAt < FallenSeconds;

        private static int DepthOrder(Vector3 position) => 400 - Mathf.RoundToInt(Vector3.Dot(position, ViewForward) * 12f) * 2;

        private void UpdateCharacters()
        {
            var executing = runClock.Phase == RunPhase.Execute && !onWelcome;
            var aim = player.forward;
            if (Celebrating) aim = pose == 1 ? Quaternion.Euler(0f, elapsed * (reducedEffects ? 180f : 480f), 0f) * Vector3.forward : ScreenToFloor(Vector2.down);
            playerCharacter.Tick(Time.deltaTime, aim, executing && ammo.Reloading ? ammo.ReloadProgress : -1f, DepthOrder(player.position), reducedEffects);
            ApplyPose();
            if (playerCharacter.Stepped && executing)
            {
                audio.Play(Sfx.Step, Random.Range(0.75f, 1.1f));
                StepDust(player.position);
            }
            foreach (var enemy in enemies)
            {
                if (!enemy.Alive) continue;
                enemy.AlertTimer = Mathf.Max(0f, enemy.AlertTimer - Time.deltaTime);
                enemy.Character.Tick(Time.deltaTime, enemy.Root.forward, -1f, DepthOrder(enemy.Root.position), reducedEffects);
                if (enemy.Character.Stepped && executing) StepDust(enemy.Root.position);
            }
            for (var i = fallen.Count - 1; i >= 0; i--)
            {
                fallen[i].Tick(Time.deltaTime, Vector3.forward, -1f, 0, reducedEffects);
                fallen[i].FadeOut();
                if (!fallen[i].Gone) continue;
                Destroy(fallen[i].Body.parent.gameObject);
                fallen.RemoveAt(i);
            }
            UpdatePuffs();
        }

        private void HitEnemy(Enemy enemy, Vector3 direction)
        {
            enemy.Character.Flinch();
            Sparks(enemy.Root.position + Vector3.up * 0.9f, Hex("FFC27A"), 5);
            var pushed = ClampUnitToFloor(enemy.Root.position + direction.normalized * 0.14f);
            if (!Blocked(pushed) && !CrowdedByUnit(pushed, enemy.Root)) enemy.Root.position = pushed;
        }

        /// <summary>Leave the body on the floor for a moment; the hostile itself is already out of play.</summary>
        private void DropEnemy(Enemy enemy)
        {
            var remains = new GameObject("Fallen Hostile").transform;
            remains.SetParent(stageRoot, false);
            remains.position = enemy.Root.position;
            var character = new TactiPulseCharacter(remains, "Hostile_Sheet", HostileScale);
            character.Fall(player.position - enemy.Root.position);
            fallen.Add(character);
            Sparks(enemy.Root.position + Vector3.up * 0.8f, Hex("FF8A5C"), 9);
            for (var i = 0; i < 4; i++) StepDust(enemy.Root.position);
        }

        private void ClearCharacterFx()
        {
            foreach (var puff in puffs) Destroy(puff.Root.gameObject);
            puffs.Clear();
            fallen.Clear();             // Their objects belong to the old stage and go with it.
            walk = Vector3.zero;
            playerCharacter?.StandUp();
        }

        // ----- Dust and sparks -----

        private void StepDust(Vector3 position)
        {
            if (reducedEffects) return;
            AddPuff(position + new Vector3(Random.Range(-0.15f, 0.15f), 0.08f, Random.Range(-0.1f, 0.1f)),
                new Vector3(Random.Range(-0.3f, 0.3f), 0.35f, Random.Range(-0.3f, 0.3f)), Hex("E6D6BC").WithAlpha(0.34f), 0.45f, 0.26f, 0.7f);
        }

        private void Sparks(Vector3 position, Color color, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = Random.Range(0f, Mathf.PI * 2f);
                var force = Random.Range(1.2f, 3.4f);
                AddPuff(position, new Vector3(Mathf.Cos(angle) * force, Random.Range(0.6f, 2.6f), Mathf.Sin(angle) * force),
                    color, Random.Range(0.16f, 0.32f), 0.17f, -0.3f);
            }
        }

        private void AddPuff(Vector3 position, Vector3 velocity, Color color, float life, float size, float growth)
        {
            var sprite = SoftSprite();
            if (sprite == null) return;
            var root = new GameObject("Puff");
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            root.transform.rotation = arenaCamera.transform.rotation;
            root.transform.localScale = Vector3.one * size;
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = DepthOrder(position) + 2;
            puffs.Add(new Puff
            {
                Root = root.transform, Renderer = renderer, Velocity = velocity, Color = color,
                Life = life, MaxLife = life, Size = size, Growth = growth
            });
        }

        private Sprite softSprite;

        private Sprite SoftSprite()
        {
            if (softSprite != null) return softSprite;
            var texture = TactiPulseHud.Load("Characters/Soft");
            if (texture != null)
                softSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
            return softSprite;
        }

        private void UpdatePuffs()
        {
            for (var i = puffs.Count - 1; i >= 0; i--)
            {
                var puff = puffs[i];
                puff.Life -= Time.deltaTime;
                if (puff.Life <= 0f)
                {
                    Destroy(puff.Root.gameObject);
                    puffs.RemoveAt(i);
                    continue;
                }
                var left = puff.Life / puff.MaxLife;
                puff.Root.position += puff.Velocity * Time.deltaTime;
                puff.Root.localScale = Vector3.one * Mathf.Max(0.02f, puff.Size + puff.Growth * (1f - left) * puff.Size);
                puff.Renderer.color = puff.Color.WithAlpha(puff.Color.a * left);
            }
        }
    }
}
