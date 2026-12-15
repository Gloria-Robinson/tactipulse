namespace TactiPulse.Core
{
    internal enum RunPhase { Preview, Execute, Results }

    internal enum RunOutcome { None, Extracted, EnergyDepleted, TimeExpired }

    /// <summary>
    /// Pure Preview -> Execute -> Results state machine. Holds no Unity objects so
    /// arenas, scoring and tests can share the same timing rules.
    /// </summary>
    internal sealed class TactiPulseRunClock
    {
        private float previewDuration;
        private float executeDuration;

        internal TactiPulseRunClock(float previewDuration, float executeDuration)
        {
            this.previewDuration = previewDuration;
            this.executeDuration = executeDuration;
            Restart();
        }

        internal RunPhase Phase { get; private set; }
        internal RunOutcome Outcome { get; private set; }
        internal float TimeRemaining { get; private set; }
        internal float ExecuteElapsed => executeDuration - TimeRemaining;

        /// <summary>Start a new arena with its own preview and execute budget.</summary>
        internal void Restart(float preview, float execute)
        {
            previewDuration = preview;
            executeDuration = execute;
            Restart();
        }

        internal void Restart()
        {
            Phase = RunPhase.Preview;
            Outcome = RunOutcome.None;
            TimeRemaining = previewDuration;
        }

        /// <summary>Advance the clock. Outcome checks apply only while executing.</summary>
        internal void Tick(float deltaTime, bool extracted, bool energyDepleted)
        {
            if (Phase == RunPhase.Results) return;

            if (Phase == RunPhase.Execute)
            {
                if (extracted) { Finish(RunOutcome.Extracted); return; }
                if (energyDepleted) { Finish(RunOutcome.EnergyDepleted); return; }
            }

            TimeRemaining -= deltaTime;
            if (TimeRemaining > 0f) return;

            if (Phase == RunPhase.Preview)
            {
                Phase = RunPhase.Execute;
                TimeRemaining = executeDuration;
            }
            else
            {
                TimeRemaining = 0f;
                Finish(RunOutcome.TimeExpired);
            }
        }

        private void Finish(RunOutcome outcome)
        {
            Phase = RunPhase.Results;
            Outcome = outcome;
        }
    }
}
