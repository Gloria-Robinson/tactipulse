using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TactiPulse
{
    /// <summary>Combo meter, callouts, the crowd, and the victory pose before the results card.</summary>
    public sealed partial class TactiPulseArena3D
    {
        private const float CalloutSeconds = 1.2f;
        private const float CelebrationSeconds = 5f;

        private static readonly string[] Poses = { "JUMP", "SPIN", "FLEX" };

        private string calloutText = "";
        private Color calloutColor;
        private float calloutTimer;
        private float comboTimer;
        private float multiKillTimer;
        private int multiKills;
        private float celebrationTimer;
        private float runEndedAt;
        private int pose;

        private bool Celebrating => runRecorded && celebrationTimer > 0f;

        private void Callout(string text, Color color)
        {
            calloutText = text;
            calloutColor = color;
            calloutTimer = CalloutSeconds;
        }

        /// <summary>One more action in the chain. Scoring actions pay more the longer it gets.</summary>
        private void Combo(bool scoring, bool counted = false)
        {
            var before = stats.Streak;
            if (scoring) stats.RegisterStreakAction();
            else if (!counted) stats.ExtendStreak();
            comboTimer = TactiPulseInteractionRules.ComboSeconds;
            if (before < stats.Streak && (stats.Streak == 5 || stats.Streak == TactiPulseScoreRules.StreakCap))
                Cheer(0.5f + stats.Streak * 0.05f);
        }

        private void Cheer(float volume) => audio.Play(Sfx.Cheer, volume);

        private void UpdateReactions()
        {
            calloutTimer = Mathf.Max(0f, calloutTimer - Time.deltaTime);
            multiKillTimer = Mathf.Max(0f, multiKillTimer - Time.deltaTime);
            if (runClock.Phase == RunPhase.Execute && !runRecorded && comboTimer > 0f)
            {
                comboTimer -= Time.deltaTime;
                if (comboTimer <= 0f) stats.BreakStreak();
            }
            celebrationTimer = Mathf.Max(0f, celebrationTimer - Time.deltaTime);
        }

        private void EliminateEnemy(Enemy enemy)
        {
            AddTrauma(0.15f);
            enemy.Alive = false;
            stats.HostilesEliminated++;
            Combo(true);
            if (enemy.TargetLine != null) enemy.TargetLine.enabled = false;
            SpawnAirBurst(enemy.Root.position + Vector3.up * 0.42f, Red, 0.11f, 0.8f);
            DropEnemy(enemy);
            enemy.Root.gameObject.SetActive(false);

            multiKills = multiKillTimer > 0f ? multiKills + 1 : 1;
            multiKillTimer = TactiPulseInteractionRules.MultiKillSeconds;
            if (ActiveEnemyCount == 0)
            {
                Callout("ALL CLEAR  //  GO TO THE EXIT", TactiPulseTheme.Gold);
                Cheer(0.8f);
            }
            else if (multiKills > 1)
            {
                Callout(multiKills == 2 ? "DOUBLE KILL" : "TRIPLE KILL", Hex("FF8A5C"));
                Cheer(0.7f);
            }
        }

        private void DisableTurret(Turret turret)
        {
            turret.Alive = false;
            stats.TurretsDisabled++;
            Combo(true);
            SpawnAirBurst(turret.Root.position + Vector3.up * 0.4f, Red, 0.25f, 3f);
            turret.Root.gameObject.SetActive(false);
        }

        private void DrawReactions(float width, float height)
        {
            if (stats.Streak > 1)
            {
                // Combo on the side away from the score.
                var left = Map.Mirrored ? 32f : width - 202f;
                var style = new GUIStyle(numberStyle) { alignment = Map.Mirrored ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, fontSize = 24 };
                GUI.Label(new Rect(left, 50f, 170f, 32f), $"COMBO x{stats.Streak}", style);
                var fill = 170f * Mathf.Clamp01(comboTimer / TactiPulseInteractionRules.ComboSeconds);
                DrawRect(new Rect(left, 86f, 170f, 4f), TactiPulseTheme.Bone.WithAlpha(0.15f));
                DrawRect(new Rect(Map.Mirrored ? left : left + 170f - fill, 86f, fill, 4f), TactiPulseTheme.Gold);
            }
            if (calloutTimer <= 0f) return;
            var age = CalloutSeconds - calloutTimer;
            var pop = reducedEffects ? 1f : 1f + 0.5f * Mathf.Clamp01(1f - age / 0.14f);
            var alpha = Mathf.Clamp01(calloutTimer / 0.35f);
            var text = new GUIStyle(titleStyle) { fontSize = Mathf.RoundToInt(32f * pop), normal = { textColor = calloutColor.WithAlpha(alpha) } };
            var size = text.CalcSize(new GUIContent(calloutText)).x + 44f;
            var rect = new Rect((width - size) * 0.5f, 160f, size, 50f);
            DrawRect(rect, TactiPulseTheme.Coal.WithAlpha(0.72f * alpha));
            DrawRect(new Rect(rect.x, rect.yMax, size, 2f), calloutColor.WithAlpha(alpha));
            GUI.Label(rect, calloutText, text);
        }

        // ----- Victory pose -----

        private void StartCelebration()
        {
            celebrationTimer = CelebrationSeconds;
            pose = 0;
            audio.Play(Sfx.BigCheer);
        }

        private void UpdateCelebrationInput(Keyboard keyboard, Gamepad pad)
        {
            var chosen = -1;
            var skip = false;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) chosen = 0;
                if (keyboard.digit2Key.wasPressedThisFrame) chosen = 1;
                if (keyboard.digit3Key.wasPressedThisFrame) chosen = 2;
                skip = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            }
            if (pad != null)
            {
                if (pad.buttonWest.wasPressedThisFrame) chosen = 0;
                if (pad.buttonNorth.wasPressedThisFrame) chosen = 1;
                if (pad.buttonEast.wasPressedThisFrame) chosen = 2;
                skip |= pad.startButton.wasPressedThisFrame;
            }
            if (chosen >= 0)
            {
                pose = chosen;
                celebrationTimer = Mathf.Max(celebrationTimer, 3f);      // Time for a photo.
                Cheer(1f);
            }
            if (skip) celebrationTimer = 0f;
        }

        private void ApplyPose()
        {
            if (!Celebrating) return;
            var body = playerCharacter.Body;
            var speed = reducedEffects ? 0.5f : 1f;
            switch (pose)
            {
                case 0:
                    body.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(elapsed * 6f * speed)) * 0.9f);
                    break;
                case 1:
                    break;          // UpdateCharacters turns the operative on the spot.
                default:
                    body.localScale = playerCharacter.BaseScale * (1.1f + 0.1f * Mathf.Sin(elapsed * 9f * speed));
                    body.rotation *= Quaternion.Euler(0f, 0f, 9f * Mathf.Sin(elapsed * 4.5f * speed));
                    break;
            }
        }

        private void DrawCelebration(float width, float height)
        {
            InitializeMenuStyles();
            hud.FadeDown(new Rect(0f, 0f, width, 250f), TactiPulseTheme.Coal.WithAlpha(0.95f));
            hud.FadeUp(new Rect(0f, height - 210f, width, 210f), TactiPulseTheme.Coal.WithAlpha(0.95f));
            if (!reducedEffects && Event.current.type == EventType.Repaint)
                for (var i = 0; i < 70; i++)
                {
                    var fall = Mathf.Repeat(Hash(i, 11) + elapsed * (0.16f + 0.16f * Hash(i, 12)), 1f);
                    var colour = i % 3 == 0 ? TactiPulseTheme.Gold : i % 3 == 1 ? TactiPulseTheme.Signal : TactiPulseTheme.Bone;
                    DrawRotatedRect(new Vector2(Hash(i, 13) * width + Mathf.Sin(elapsed * 2f + i) * 26f, fall * (height + 40f) - 20f),
                        new Vector2(9f, 5f), elapsed * 160f + i * 40f, colour.WithAlpha(0.85f));
                }
            var counted = Mathf.Clamp01((CelebrationSeconds - celebrationTimer) / 1.1f);
            if (elapsed - runEndedAt > 1.1f) counted = 1f;
            var center = new GUIStyle(captionStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            GUI.Label(new Rect(0f, 26f, width, 70f), "VICTORY", new GUIStyle(heroStyle) { normal = { textColor = TactiPulseTheme.Gold } });
            GUI.Label(new Rect(0f, 98f, width, 30f), $"{nickname}  //  {finalTitle.Name}", new GUIStyle(buttonStyle) { fontSize = 24 });
            GUI.Label(new Rect(0f, height - 146f, width, 60f), $"{Mathf.RoundToInt(finalScore * counted):N0}", heroStyle);
            GUI.Label(new Rect(0f, height - 70f, width, 24f), usingPad
                ? $"X {Poses[0]}     Y {Poses[1]}     B {Poses[2]}     START RESULTS"
                : $"1 {Poses[0]}     2 {Poses[1]}     3 {Poses[2]}     ENTER RESULTS", center);
        }
    }
}
