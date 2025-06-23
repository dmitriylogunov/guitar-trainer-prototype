namespace GuitarTrainer.Domain.Models
{
    public class AnalysisResult
    {
        public float OverallScore { get; set; }
        public ScoreBreakdown ScoreBreakdown { get; set; } = new();
        public List<NoteMatch> NoteMatches { get; set; } = new();
        public List<DetectedNote> UnmatchedDetectedNotes { get; set; } = new();
        public List<Note> MissedExpectedNotes { get; set; } = new();
        public TimingStatistics TimingStats { get; set; } = new();
        public DateTime AnalysisDate { get; set; } = DateTime.Now;
        public TimeSpan ProcessingTime { get; set; }
    }

    public class ScoreBreakdown
    {
        public float PitchAccuracy { get; set; }
        public float TimingAccuracy { get; set; }
        public float NoteCoverage { get; set; } // % of expected notes played
        public float ExtraNotesPenalty { get; set; } // Penalty for playing wrong notes
        
        public int TotalExpectedNotes { get; set; }
        public int CorrectNotes { get; set; }
        public int MissedNotes { get; set; }
        public int ExtraNotes { get; set; }
    }

    public class NoteMatch
    {
        public Note ExpectedNote { get; set; } = null!;
        public DetectedNote DetectedNote { get; set; } = null!;
        public float TimingOffset { get; set; } // Positive = late, Negative = early
        public float Score { get; set; }
        public MatchQuality Quality { get; set; }
    }

    public enum MatchQuality
    {
        Perfect,    // Within tight tolerance
        Good,       // Within normal tolerance
        Fair,       // Within loose tolerance
        Poor        // Outside tolerance but still matched
    }

    public class TimingStatistics
    {
        public float AverageOffset { get; set; }
        public float StandardDeviation { get; set; }
        public int EarlyNotes { get; set; }
        public int LateNotes { get; set; }
        public int OnTimeNotes { get; set; }
        public Dictionary<MatchQuality, int> QualityDistribution { get; set; } = new();
    }

    public class DetectedNote
    {
        public int MidiNote { get; set; }
        public float StartTime { get; set; }
        public float EndTime { get; set; }
        public float Duration => EndTime - StartTime;
        public float Confidence { get; set; }
        public float Frequency { get; set; }
        
        public string NoteName => GetNoteName(MidiNote);
        
        private static string GetNoteName(int midiNote)
        {
            string[] noteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            int octave = (midiNote / 12) - 1;
            int noteIndex = midiNote % 12;
            return $"{noteNames[noteIndex]}{octave}";
        }
    }
}