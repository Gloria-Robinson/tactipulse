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
        private const string MouseSteeringKey = "TactiPulse.Settings.MouseSteering";
        private const string MusicVolumeKey = "TactiPulse.Settings.MusicVolume";
        private const string SoundVolumeKey = "TactiPulse.Settings.SoundVolume";
        private const float LowEnergyThreshold = 30f;

        private TactiPulseAudio audio;
        private TactiPulseMusic music;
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
            audio = new TactiPulseAudio(gameObject)
            {
                Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1,
                Volume = PlayerPrefs.GetFloat(SoundVolumeKey, 1f)
            };
            music = TactiPulseMusic.Shared;
            music.Muted = audio.Muted;
            music.Volume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.7f);
            reducedEffects = PlayerPrefs.GetInt(ReducedFxKey, 0) == 1;
            mouseSteering = PlayerPrefs.GetInt(MouseSteeringKey, 1) == 1;
        }

        private float FlashScale => reducedEffects ? 0.35f : 1f;

        private void UpdateFx()
        {
            var keyboard = Keyboard.current;
            // While a nickname is being typed M and V are letters, so Ctrl is required there.
            if (keyboard != null && (!TypingNickname || keyboard.ctrlKey.isPressed))
            {
                if (keyboard.mKey.wasPressedThisFrame)
                    ToggleMute();
                if (keyboard.vKey.wasPressedThisFrame)
                    ToggleReducedEffects();
            }

            music.Play(onWelcome || runRecorded ? MusicTrack.Menu : MusicTrack.Combat);
            music.Ducked = !onWelcome && !runRecorded && runClock.Phase == RunPhase.Preview;

            transitionTimer = Mathf.Max(0f, transitionTimer - Time.deltaTime);
            coreFlashTimer = Mathf.Max(0f, coreFlashTimer - Time.deltaTime);
            executeFlashTimer = Mathf.Max(0f, executeFlashTimer - Time.deltaTime);
            trauma = Mathf.Max(0f, trauma - Time.deltaTime * 2.2f);
            shakeOffset = reducedEffects || trauma <= 0f ? Vector3.zero
                : new Vector3(Mathf.PerlinNoise(elapsed * 24f, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, elapsed * 24f) - 0.5f)
                  * (trauma * trauma * 0.6f);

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

        private void ToggleMute()
        {
            audio.Muted = !audio.Muted;
            music.Muted = audio.Muted;
            PlayerPrefs.SetInt(MutedKey, audio.Muted ? 1 : 0);
            audio.Play(Sfx.Click);
        }

        private void ToggleReducedEffects()
        {
            reducedEffects = !reducedEffects;
            PlayerPrefs.SetInt(ReducedFxKey, reducedEffects ? 1 : 0);
            audio.Play(Sfx.Click);
        }

        private void ToggleMouseSteering()
        {
            mouseSteering = !mouseSteering;
            PlayerPrefs.SetInt(MouseSteeringKey, mouseSteering ? 1 : 0);
            audio.Play(Sfx.Click);
        }

        private void SetMusicVolume(float value)
        {
            music.Volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicVolumeKey, music.Volume);
            audio.Play(Sfx.Click);
        }

        private void SetSoundVolume(float value)
        {
            audio.Volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SoundVolumeKey, audio.Volume);
            audio.Play(Sfx.Click);
        }

        /// <summary>Fade in from ink with a scan line; used whenever the screen changes.</summary>
        private void StartTransition() => transitionTimer = TactiPulseTheme.TransitionSeconds;

        private void AddTrauma(float amount) => trauma = Mathf.Min(1f, trauma + amount);

        private void OnArenaCleared()
        {
            coreFlashTimer = 0.7f;
            audio.Play(Sfx.CoreSecured);
            SpawnCombatFx(Map.Extraction, Lime, 0.6f, 7f);
            SpawnAirBurst(Map.Extraction + Vector3.up * 0.4f, Lime, 0.4f, 5f);
            lastPreviewSecond = -1;
            Cheer(0.9f);
            stats.RouteBonus += route.Bonus;
            if (route.Bonus > 0) Callout($"ROUTE {route.Progress * 100f:0}%  +{route.Bonus}", TactiPulseTheme.Signal);
        }

        private void OnRunEnded()
        {
            audio.Play(runClock.Outcome == RunOutcome.Extracted ? Sfx.RunComplete : Sfx.RunFailed);
            if (runClock.Outcome == RunOutcome.Extracted) StartTransition();
            runEndedAt = elapsed;
            if (runClock.Outcome != RunOutcome.Extracted)
            {
                playerCharacter.Fall(player.forward);
                AddTrauma(0.6f);
                return;
            }
            coreFlashTimer = 1f;
            StartCelebration();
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
            if (onWelcome || runRecorded) return;      // Menus have their own settings panel.
            var settings = $"M // SOUND {(audio.Muted ? "OFF" : "ON")}    V // REDUCED EFFECTS {(reducedEffects ? "ON" : "OFF")}";
            GUI.Label(new Rect(width * 0.5f - 260f, height - 30f, 520f, 20f), settings, microStyle);
        }
    }
}
