using UnityEngine;

namespace TactiPulse.Presentation
{
    internal enum Sfx
    {
        Shot, EnemyShot, HitMarker, Kill, PlayerHit, Parry, Mine, CoreSecured,
        Tick, ExecuteStart, RunComplete, RunFailed, LowEnergy, Click,
        Footstep, Casing, Impact
    }

    /// <summary>
    /// Procedurally synthesised sound effects: no audio assets to license or import,
    /// and identical behaviour in Editor, desktop and Web builds.
    /// </summary>
    internal sealed class TactiPulseAudio
    {
        private const int SampleRate = 44100;
        private const int Voices = 8;
        private readonly AudioSource[] voices = new AudioSource[Voices];
        private int nextVoice;
        private readonly AudioClip[] clips;
        private readonly float[] volumes;
        private uint noiseState = 0x9E3779B9u;

        internal bool Muted { get; set; }

        internal TactiPulseAudio(GameObject host)
        {
            // Several voices so overlapping shots each get their own pitch.
            for (var i = 0; i < Voices; i++)
            {
                voices[i] = host.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].spatialBlend = 0f;
            }
            var count = System.Enum.GetValues(typeof(Sfx)).Length;
            clips = new AudioClip[count];
            volumes = new float[count];
            Build(Sfx.Shot, 0.42f, 0.5f, Gunshot(crack: 0.9f, bodyFrom: 150f, bodyTo: 52f, zapFrom: 2300f, zapTo: 520f, tail: 0.5f));
            Build(Sfx.EnemyShot, 0.46f, 0.3f, Gunshot(crack: 0.6f, bodyFrom: 110f, bodyTo: 40f, zapFrom: 1300f, zapTo: 260f, tail: 0.6f));
            Build(Sfx.Impact, 0.22f, 0.32f, Impact());
            Build(Sfx.Footstep, 0.09f, 0.16f, Footstep());
            Build(Sfx.Casing, 0.2f, 0.07f, t => (Sine(3150f, t) * 0.5f + Sine(4720f, t) * 0.35f + Sine(6230f, t) * 0.2f)
                                                * Decay(t, 0.2f, 3f));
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
        }

        /// <summary>Plays on the next voice; <paramref name="pitchJitter"/> varies pitch by up to that fraction.</summary>
        internal void Play(Sfx sfx, float volumeScale = 1f, float pitchJitter = 0f)
        {
            if (Muted) return;
            var voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            if (voice == null) return;
            voice.pitch = 1f + (pitchJitter > 0f ? (Noise() * pitchJitter) : 0f);
            voice.PlayOneShot(clips[(int)sfx], volumes[(int)sfx] * volumeScale);
        }

        /// <summary>
        /// A pulse-rifle report: a noise crack for the transient, a falling sine for
        /// the body, a short energy zap, then a low-passed tail with two early
        /// reflections for the hard-walled facility.
        /// </summary>
        private System.Func<float, float> Gunshot(float crack, float bodyFrom, float bodyTo, float zapFrom, float zapTo, float tail)
        {
            var crackFilter = 0f;
            var tailFilter = 0f;
            float Dry(float t, float n)
            {
                var c = t < 0.02f ? (n - crackFilter) * crack * Decay(t, 0.02f, 2f) : 0f;   // High-passed crack.
                var body = Sine(Sweep(t, 0.12f, bodyFrom, bodyTo), t) * Decay(t, 0.14f, 1.6f) * 0.9f;
                var zap = Sine(Sweep(t, 0.07f, zapFrom, zapTo), t) * Decay(t, 0.07f, 1.5f) * 0.28f;
                return c + body + zap;
            }
            return t =>
            {
                var n = Noise();
                crackFilter += (n - crackFilter) * 0.35f;
                tailFilter += (n - tailFilter) * 0.06f;   // Low-passed noise: the room's rumble.
                var wet = tailFilter * tail * Decay(t, 0.42f, 2.2f);
                var echo = (t > 0.065f ? Dry(t - 0.065f, n) * 0.28f : 0f) + (t > 0.14f ? Dry(t - 0.14f, n) * 0.12f : 0f);
                return Dry(t, n) + wet + echo;
            };
        }

        private System.Func<float, float> Impact()
        {
            var filter = 0f;
            return t =>
            {
                var n = Noise();
                filter += (n - filter) * 0.12f;
                var thud = Sine(Sweep(t, 0.1f, 180f, 60f), t) * Decay(t, 0.1f, 1.5f) * 0.7f;
                var crackle = (t < 0.06f ? n : filter) * Decay(t, 0.22f, 2f) * 0.55f;
                return thud + crackle;
            };
        }

        private System.Func<float, float> Footstep()
        {
            var filter = 0f;
            return t =>
            {
                filter += (Noise() - filter) * 0.18f;
                return (filter * 1.4f + Sine(85f, t) * 0.5f) * Decay(t, 0.09f, 2.5f);
            };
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

        private float Noise()
        {
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            return noiseState / (float)uint.MaxValue * 2f - 1f;
        }
    }
}
