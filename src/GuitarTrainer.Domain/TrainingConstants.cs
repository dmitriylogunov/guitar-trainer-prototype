namespace GuitarTrainer.Domain
{
    /// <summary>
    /// App-level tuning constants for training mode. UI and services must read
    /// from here rather than inlining these numbers.
    /// </summary>
    public static class TrainingConstants
    {
        /// <summary>Chord notes accumulate: the beat completes when every expected
        /// note has been heard within this rolling window.</summary>
        public const float ChordAccumulationWindowSeconds = 0.5f;

        /// <summary>Consecutive identical realtime pitch frames required before a
        /// single-note beat accepts (or rejects) the pitch.</summary>
        public const int SingleNoteDebounceFrames = 2;

        /// <summary>How often the polyphonic chord detector runs Basic Pitch over
        /// its rolling buffer.</summary>
        public const float ChordInferenceIntervalSeconds = 0.25f;

        /// <summary>A detected note counts as "active" when its end falls within
        /// this many trailing seconds of the rolling buffer.</summary>
        public const float ActiveNoteTailSeconds = 0.6f;
    }
}
