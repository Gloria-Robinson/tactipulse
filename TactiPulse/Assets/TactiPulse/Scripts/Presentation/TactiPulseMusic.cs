using UnityEngine;

namespace TactiPulse.Presentation
{
    internal enum MusicTrack { Menu, Combat }

    /// <summary>
    /// Two original looping tracks (Resources/Audio) that crossfade between menus and combat.
    /// The player survives scene reloads so the menu theme does not restart for every visitor.
    /// </summary>
    internal sealed class TactiPulseMusic : MonoBehaviour
    {
        private const float FadePerSecond = 1.1f;
        private const float MasterLevel = 0.55f;        // Keeps music under the sound effects.

        private static TactiPulseMusic shared;
        private AudioSource[] sources;
        private float duck = 1f;

        internal MusicTrack Track { get; private set; } = MusicTrack.Menu;
        internal float Volume { get; set; } = 0.7f;
        internal bool Muted { get; set; }

        /// <summary>Lower the music while the player studies the Preview.</summary>
        internal bool Ducked { get; set; }

        internal static TactiPulseMusic Shared
        {
            get
            {
                if (shared != null) return shared;
                var host = new GameObject("TactiPulse Music");
                DontDestroyOnLoad(host);
                shared = host.AddComponent<TactiPulseMusic>();
                return shared;
            }
        }

        private void Awake()
        {
            sources = new[] { CreateSource("Audio/MenuTheme"), CreateSource("Audio/CombatTheme") };
        }

        private AudioSource CreateSource(string path)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>(path);
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        internal void Play(MusicTrack track)
        {
            if (Track == track) return;
            Track = track;
            var source = sources[(int)track];
            if (source.clip != null) source.time = 0f;
        }

        private void Update()
        {
            var delta = Time.unscaledDeltaTime;
            duck = Mathf.MoveTowards(duck, Ducked ? 0.5f : 1f, delta * 1.5f);
            for (var i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source.clip == null) continue;
                var target = Muted || i != (int)Track ? 0f : Volume * MasterLevel * duck;
                source.volume = Mathf.MoveTowards(source.volume, target, delta * FadePerSecond);
                if (source.volume > 0f && !source.isPlaying) source.Play();
                else if (source.volume <= 0f && target <= 0f && source.isPlaying) source.Pause();
            }
        }
    }
}
