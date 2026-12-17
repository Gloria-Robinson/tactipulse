using UnityEngine;

namespace TactiPulse.Presentation
{
    internal enum Sfx
    {
        Shot, EnemyShot, HitMarker, Kill, PlayerHit, Parry, Mine, CoreSecured,
        Tick, ExecuteStart, RunComplete, RunFailed, LowEnergy, Click,
        Reload, ReloadDone, DryFire, Ammo, Heal, Chip, Dash, CloseCall, SwitchOff, Cheer, BigCheer, Step
    }

    /// <summary>
    /// Procedurally synthesised sound effects: no audio assets to license or import,
    /// and identical behaviour in Editor, desktop and Web builds.
    /// </summary>
    internal sealed class TactiPulseAudio
    {
        private const int SampleRate = 44100;
        private readonly AudioSource source;
        private readonly AudioClip[] clips;
        private readonly float[] volumes;
        private uint noiseState = 0x9E3779B9u;

        internal bool Muted { get; set; }
        internal float Volume { get; set; } = 1f;

        internal TactiPulseAudio(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            var count = System.Enum.GetValues(typeof(Sfx)).Length;
            clips = new AudioClip[count];
            volumes = new float[count];
            Build(Sfx.Shot, 0.09f, 0.35f, t => Square(Sweep(t, 0.09f, 1250f, 520f), t) * Decay(t, 0.09f));
            Build(Sfx.EnemyShot, 0.14f, 0.18f, t => Saw(Sweep(t, 0.14f, 420f, 180f), t) * Decay(t, 0.14f));
            Build(Sfx.HitMarker, 0.06f, 0.3f, t => Sine(1900f, t) * Decay(t, 0.06f));
            Build(Sfx.Kill, 0.32f, 0.45f, t => (Square(Sweep(t, 0.32f, 700f, 90f), t) * 0.6f + Noise() * 0.4f) * Decay(t, 0.32f));
            Build(Sfx.PlayerHit, 0.22f, 0.55f, t => (Noise() * 0.7f + Sine(95f, t) * 0.5f) * Decay(t, 0.22f));
            Build(Sfx.Parry, 0.35f, 0.5f, t => (Sine(1760f, t) + Sine(2640f, t) * 0.5f) * Decay(t, 0.35f));
            Build(Sfx.Mine, 0.7f, 0.7f, t => (Noise() * 0.8f + Sine(Sweep(t, 0.7f, 120f, 35f), t)) * Decay(t, 0.7f));
            Build(Sfx.CoreSecured, 0.75f, 0.5f, t => Sine(Arpeggio(t, 0.75f, 523f, 659f, 784f, 1047f), t) * Decay(t, 0.75f, 2f));
            Build(Sfx.Tick, 0.05f, 0.25f, t => Sine(880f, t) * Decay(t, 0.05f));
            Build(Sfx.ExecuteStart, 0.4f, 0.45f, t => Square(Sweep(t, 0.4f, 220f, 880f), t) * Decay(t, 0.4f, 1.5f));
            Build(Sfx.RunComplete, 1.1f, 0.5f, t => Sine(Arpeggio(t, 1.1f, 392f, 523f, 659f, 1047f), t) * Decay(t, 1.1f, 1.5f));
            Build(Sfx.RunFailed, 0.9f, 0.5f, t => Saw(Sweep(t, 0.9f, 330f, 70f), t) * Decay(t, 0.9f, 1.5f));
            Build(Sfx.LowEnergy, 0.12f, 0.3f, t => Sine(440f, t) * Decay(t, 0.12f));
            Build(Sfx.Click, 0.03f, 0.25f, t => Square(1200f, t) * Decay(t, 0.03f));
            Build(Sfx.Reload, 0.2f, 0.4f, t => (Noise() * 0.5f + Square(t < 0.1f ? 240f : 340f, t) * 0.5f) * Decay(Mathf.Repeat(t, 0.1f), 0.06f));
            Build(Sfx.ReloadDone, 0.12f, 0.45f, t => (Noise() * 0.4f + Square(620f, t) * 0.5f) * Decay(t, 0.12f, 2f));
            Build(Sfx.DryFire, 0.04f, 0.35f, t => Square(180f, t) * Decay(t, 0.04f));
            Build(Sfx.Ammo, 0.22f, 0.45f, t => Square(Arpeggio(t, 0.22f, 330f, 494f), t) * Decay(t, 0.22f));
            Build(Sfx.Heal, 0.5f, 0.5f, t => Sine(Arpeggio(t, 0.5f, 440f, 554f, 659f, 880f), t) * Decay(t, 0.5f));
            Build(Sfx.Chip, 0.4f, 0.45f, t => Sine(Arpeggio(t, 0.4f, 988f, 1319f, 1976f), t) * Decay(t, 0.4f));
            Build(Sfx.Dash, 0.18f, 0.35f, t => Noise() * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f)));
            Build(Sfx.CloseCall, 0.16f, 0.35f, t => Sine(Sweep(t, 0.16f, 900f, 1500f), t) * Decay(t, 0.16f));
            Build(Sfx.SwitchOff, 0.45f, 0.45f, t => Saw(Sweep(t, 0.45f, 520f, 60f), t) * Decay(t, 0.45f));
            Build(Sfx.Step, 0.07f, 0.16f, t => (Noise() * 0.45f + Sine(Sweep(t, 0.07f, 150f, 70f), t)) * Decay(t, 0.07f, 2f));
            Build(Sfx.Cheer, 1.3f, 0.5f, Crowd(1.3f));
            Build(Sfx.BigCheer, 3.2f, 0.75f, Crowd(3.2f));
        }

        internal void Play(Sfx sfx, float volumeScale = 1f)
        {
            if (Muted || source == null) return;
            source.PlayOneShot(clips[(int)sfx], volumes[(int)sfx] * volumeScale * Volume);
        }

        private void Build(Sfx sfx, float seconds, float volume, System.Func<float, float> wave)
        {
            var samples = new float[Mathf.CeilToInt(seconds * SampleRate)];
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)SampleRate;
                var attack = Mathf.Clamp01(t / 0.004f);   // Avoid clicks at sample start.
                samples[i] = Mathf.Clamp(wave(t) * attack, -1f, 1f);
            }
            var clip = AudioClip.Create($"TactiPulse {sfx}", samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            clips[(int)sfx] = clip;
            volumes[(int)sfx] = volume;
        }

        private static float Sine(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t);
        private static float Square(float frequency, float t) => Sine(frequency, t) >= 0f ? 0.6f : -0.6f;
        private static float Saw(float frequency, float t) => (Mathf.Repeat(frequency * t, 1f) * 2f - 1f) * 0.6f;
        private static float Decay(float t, float length, float power = 1f) => Mathf.Pow(1f - Mathf.Clamp01(t / length), power);
        private static float Sweep(float t, float length, float from, float to) => Mathf.Lerp(from, to, Mathf.Clamp01(t / length));

        private static float Arpeggio(float t, float length, params float[] notes)
        {
            var index = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / length * notes.Length));
            return notes[index];
        }

        /// <summary>A crowd: filtered noise that swells, with a slow flutter like many voices.</summary>
        private System.Func<float, float> Crowd(float length)
        {
            float bright = 0f, dull = 0f;
            return t =>
            {
                bright += (Noise() - bright) * 0.2f;
                dull += (bright - dull) * 0.05f;
                var swell = Mathf.Clamp01(t / 0.15f) * Decay(t, length, 1.2f);
                return (bright - dull) * 2.4f * swell * (0.8f + 0.2f * Sine(6f, t));
            };
        }

        private float Noise()
        {
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            return noiseState / (float)uint.MaxValue * 2f - 1f;
        }
    }
}
