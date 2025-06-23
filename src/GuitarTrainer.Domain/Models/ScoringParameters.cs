namespace GuitarTrainer.Domain.Models
{
    public class ScoringParameters
    {
        // Timing tolerances in seconds
        public float PerfectTimingTolerance { get; set; } = 0.05f;  // ±50ms
        public float GoodTimingTolerance { get; set; } = 0.1f;     // ±100ms
        public float FairTimingTolerance { get; set; } = 0.2f;     // ±200ms
        public float MaxTimingTolerance { get; set; } = 0.5f;      // ±500ms

        // Scoring weights
        public float PitchWeight { get; set; } = 0.4f;
        public float TimingWeight { get; set; } = 0.4f;
        public float CoverageWeight { get; set; } = 0.2f;

        // Penalties
        public float ExtraNotePenalty { get; set; } = 0.02f; // Penalty per extra note
        public float MissedNotePenalty { get; set; } = 0.05f; // Penalty per missed note

        // Score multipliers by quality
        public float PerfectScoreMultiplier { get; set; } = 1.0f;
        public float GoodScoreMultiplier { get; set; } = 0.9f;
        public float FairScoreMultiplier { get; set; } = 0.7f;
        public float PoorScoreMultiplier { get; set; } = 0.5f;

        // Chord detection
        public float ChordTimingTolerance { get; set; } = 0.05f; // Notes within this time are considered a chord

        // Difficulty presets
        public static ScoringParameters Beginner => new()
        {
            PerfectTimingTolerance = 0.1f,
            GoodTimingTolerance = 0.2f,
            FairTimingTolerance = 0.4f,
            MaxTimingTolerance = 0.8f,
            ExtraNotePenalty = 0.01f,
            MissedNotePenalty = 0.03f
        };

        public static ScoringParameters Intermediate => new();

        public static ScoringParameters Advanced => new()
        {
            PerfectTimingTolerance = 0.03f,
            GoodTimingTolerance = 0.06f,
            FairTimingTolerance = 0.1f,
            MaxTimingTolerance = 0.3f,
            ExtraNotePenalty = 0.04f,
            MissedNotePenalty = 0.08f
        };
    }
}