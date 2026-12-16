using System;
using System.Collections.Generic;

namespace TactiPulse.Presentation
{
    /// <summary>
    /// Frame times collected during live play and summarised when a run ends, so
    /// booth and browser builds report how smoothly they actually ran.
    /// Bounded: keeps the most recent <see cref="Capacity"/> frames.
    /// </summary>
    public sealed class TactiPulseFrameStats
    {
        public const int Capacity = 12000;   // About three minutes at 60 fps.
        private readonly float[] samples = new float[Capacity];
        private int next;

        public int Count { get; private set; }

        public void Add(float seconds)
        {
            if (seconds <= 0f || float.IsNaN(seconds)) return;
            samples[next] = seconds;
            next = (next + 1) % Capacity;
            Count = Math.Min(Count + 1, Capacity);
        }

        public void Reset()
        {
            next = 0;
            Count = 0;
        }

        public float AverageMilliseconds
        {
            get
            {
                if (Count == 0) return 0f;
                double sum = 0;
                for (var i = 0; i < Count; i++) sum += samples[i];
                return (float)(sum / Count * 1000.0);
            }
        }

        /// <summary>Frame time that <paramref name="fraction"/> of frames were at or under (nearest rank).</summary>
        public float PercentileMilliseconds(float fraction)
        {
            if (Count == 0) return 0f;
            var sorted = new List<float>(Count);
            for (var i = 0; i < Count; i++) sorted.Add(samples[i]);
            sorted.Sort();
            var rank = (int)Math.Ceiling(Math.Clamp(fraction, 0f, 1f) * Count) - 1;
            return sorted[Math.Clamp(rank, 0, Count - 1)] * 1000f;
        }

        public float WorstMilliseconds => PercentileMilliseconds(1f);

        public string Summary() =>
            $"{Count} frames, avg {AverageMilliseconds:0.0} ms ({(AverageMilliseconds > 0f ? 1000f / AverageMilliseconds : 0f):0} fps), " +
            $"p95 {PercentileMilliseconds(0.95f):0.0} ms, worst {WorstMilliseconds:0.0} ms";
    }
}
