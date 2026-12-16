using TactiPulse.Core;
using TactiPulse.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TactiPulse
{
    /// <summary>
    /// Sound, screen feedback and accessibility settings.
    /// M toggles sound, V toggles reduced effects (no shake, softer flashes); both persist.
    /// </summary>
    public sealed partial class TactiPulseArena3D
    {
        private const string MutedKey = "TactiPulse.Settings.Muted";
        private const string ReducedFxKey = "TactiPulse.Settings.ReducedEffects";
        private const float LowEnergyThreshold = 30f;

        private TactiPulseAudio audio;
        private bool reducedEffects;
        private float trauma;
        private Vector3 shakeOffset;
        private Vector3 appliedShake;
        private float coreFlashTimer;
        private float executeFlashTimer;
        private float lowEnergyBeepTimer;
        private float transitionTimer;
        private RunPhase lastPhase = RunPhase.Preview;
        private int lastPreviewSecond = -1;

        private void InitializeFx()
        {
            audio = new TactiPulseAudio(gameObject) { Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1 };
            reducedEffects = PlayerPrefs.GetInt(ReducedFxKey, 0) == 1;
        }

        private float FlashScale => reducedEffects ? 0.35f : 1f;

        private void UpdateFx()
        {
            var keyboard = Keyboard.current;
            // On the welcome screen M and V are typed into the nickname, so Ctrl is required there.
            if (keyboard != null && (!onWelcome || keyboard.ctrlKey.isPressed))
            {
                if (keyboard.mKey.wasPressedThisFrame)
                {
                    audio.Muted = !audio.Muted;
                    PlayerPrefs.SetInt(MutedKey, audio.Muted ? 1 : 0);
                    audio.Play(Sfx.Click);
                }
                if (keyboard.vKey.wasPressedThisFrame)
                {
                    reducedEffects = !reducedEffects;
                    PlayerPrefs.SetInt(ReducedFxKey, reducedEffects ? 1 : 0);
                ApplyReducedEffectsToPost();
                    audio.Play(Sfx.Click);
                }
            }

            transitionTimer = Mathf.Max(0f, transitionTimer - Time.deltaTime);
            coreFlashTimer = Mathf.Max(0f, coreFlashTimer - Time.deltaTime);
            executeFlashTimer = Mathf.Max(0f, executeFlashTimer - Time.deltaTime);
            trauma = Mathf.Max(0f, trauma - Time.deltaTime * 2.2f);
            shakeOffset = reducedEffects || trauma <= 0f ? Vector3.zero
                : new Vector3(Mathf.PerlinNoise(elapsed * 24f, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, elapsed * 24f) - 0.5f)
                  * (trauma * trauma * 0.6f);

            shakeOffset += cameraKick;
            UpdateAmbientEffects();

            if (onWelcome || runRecorded) return;
            var phase = runClock.Phase;
            if (phase == RunPhase.Preview)
            {
                var second = Mathf.CeilToInt(runClock.TimeRemaining);
                if (second != lastPreviewSecond && second <= 3) audio.Play(Sfx.Tick);
                lastPreviewSecond = second;
            }
            if (phase == RunPhase.Execute && lastPhase == RunPhase.Preview)
            {
                audio.Play(Sfx.ExecuteStart);
                executeFlashTimer = 0.45f;
            }
            lastPhase = phase;

            if (phase == RunPhase.Execute && health > 0f && health < LowEnergyThreshold)
            {
                lowEnergyBeepTimer -= Time.deltaTime;
                if (lowEnergyBeepTimer <= 0f)
                {
                    audio.Play(Sfx.LowEnergy);
                    lowEnergyBeepTimer = Mathf.Lerp(0.35f, 0.9f, health / LowEnergyThreshold);
                }
            }
        }

        /// <summary>Fade in from ink with a scan line; used whenever the screen changes.</summary>
        private void StartTransition() => transitionTimer = TactiPulseTheme.TransitionSeconds;

        private void AddTrauma(float amount) => trauma = Mathf.Min(1f, trauma + amount);

        private void OnArenaCleared()
        {
            coreFlashTimer = 0.7f;
            audio.Play(Sfx.CoreSecured);
            SpawnCombatFx(TactiPulseArenaConfig.ExtractionPosition, Lime, 0.6f, 7f);
            SpawnAirBurst(TactiPulseArenaConfig.ExtractionPosition + Vector3.up * 0.4f, Lime, 0.4f, 5f);
            lastPreviewSecond = -1;
        }

        private void OnRunEnded()
        {
            // How smoothly the run actually played, for booth operators and the browser smoke test.
            if (frameStats.Count > 0) Debug.Log($"[TactiPulse] Run frame time: {frameStats.Summary()}");
            frameStats.Reset();
            audio.Play(runClock.Outcome == RunOutcome.Extracted ? Sfx.RunComplete : Sfx.RunFailed);
            StartTransition();
            if (runClock.Outcome == RunOutcome.Extracted) coreFlashTimer = 1f;
            else AddTrauma(0.6f);
        }

        private void DrawScreenFx(float width, float height)
        {
            if (coreFlashTimer > 0f)
            {
                var gold = Lime.WithAlpha(coreFlashTimer * 0.35f * FlashScale);
                DrawRect(new Rect(0f, 0f, width, height), gold);
            }
            if (executeFlashTimer > 0f)
            {
                // Mint scan wipe sweeping down the screen as the arena goes live.
                var progress = 1f - executeFlashTimer / 0.45f;
                DrawRect(new Rect(0f, height * progress - 6f, width, 12f), Mint.WithAlpha(0.8f * FlashScale));
                DrawRect(new Rect(0f, 0f, width, height), Mint.WithAlpha(executeFlashTimer * 0.18f * FlashScale));
            }
            if (!onWelcome && !runRecorded && runClock.Phase == RunPhase.Execute && health > 0f && health < LowEnergyThreshold)
            {
                var pulse = (0.25f + Mathf.PingPong(elapsed * 2.5f, 0.35f)) * FlashScale;
                DrawRect(new Rect(0f, 0f, 14f, height), Red.WithAlpha(pulse));
                DrawRect(new Rect(width - 14f, 0f, 14f, height), Red.WithAlpha(pulse));
                GUI.Label(new Rect(32f, height - 140f, 310f, 24f), "ENERGY CRITICAL", microStyle);
            }
            var settings = $"M // SOUND {(audio.Muted ? "OFF" : "ON")}    V // REDUCED EFFECTS {(reducedEffects ? "ON" : "OFF")}";
            GUI.Label(new Rect(width * 0.5f - 260f, height - 30f, 520f, 20f), onWelcome ? "CTRL+" + settings.Replace("    V", "    CTRL+V") : settings, microStyle);
        }
    }
}
