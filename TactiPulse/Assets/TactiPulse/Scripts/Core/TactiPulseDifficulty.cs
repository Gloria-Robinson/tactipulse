namespace TactiPulse.Core
{
    internal enum Difficulty { Recruit, Operative, Elite }

    /// <summary>
    /// Difficulty as a multiplier profile over the authored arenas, so three arenas
    /// give nine tuned challenges without duplicating layout data.
    /// Every profile keeps the full run under three minutes (see MaxRunSeconds).
    /// </summary>
    internal sealed class DifficultyProfile
    {
        internal Difficulty Level;
        internal string Label;
        internal string Blurb;
        internal float PreviewScale;
        internal float ExecuteScale;
        internal float FireIntervalScale;     // > 1 = enemies fire less often.
        internal float ProjectileSpeedScale;
        internal float DamageScale;
        internal float ScoreMultiplier;

        internal static readonly DifficultyProfile[] All =
        {
            new()
            {
                Level = Difficulty.Recruit, Label = "RECRUIT", Blurb = "LONGER PREVIEW // SLOWER FIRE // LESS DAMAGE",
                PreviewScale = 1.4f, ExecuteScale = 1.05f, FireIntervalScale = 1.35f,
                ProjectileSpeedScale = 0.85f, DamageScale = 0.6f, ScoreMultiplier = 0.75f
            },
            new()
            {
                Level = Difficulty.Operative, Label = "OPERATIVE", Blurb = "THE INTENDED CHALLENGE",
                PreviewScale = 1f, ExecuteScale = 1f, FireIntervalScale = 1f,
                ProjectileSpeedScale = 1f, DamageScale = 1f, ScoreMultiplier = 1f
            },
            new()
            {
                Level = Difficulty.Elite, Label = "ELITE", Blurb = "SHORT PREVIEW // FAST FIRE // HEAVY DAMAGE // x1.5 SCORE",
                PreviewScale = 0.7f, ExecuteScale = 0.85f, FireIntervalScale = 0.75f,
                ProjectileSpeedScale = 1.2f, DamageScale = 1.4f, ScoreMultiplier = 1.5f
            }
        };

        internal static DifficultyProfile For(Difficulty level) => All[(int)level];

        /// <summary>Worst-case run length: every arena's preview plus its full execute timer.</summary>
        internal float MaxRunSeconds()
        {
            var total = 0f;
            foreach (var stage in TactiPulseArenaStages.All)
                total += stage.PreviewSeconds * PreviewScale + stage.ExecuteSeconds * ExecuteScale;
            return total;
        }
    }
}
