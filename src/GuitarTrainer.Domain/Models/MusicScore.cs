namespace GuitarTrainer.Domain.Models
{
    public class MusicScore
    {
        public string Title { get; set; } = "Untitled";
        public string Composer { get; set; } = "";
        public float Tempo { get; set; } = 120; // BPM
        public TimeSignature TimeSignature { get; set; } = new(4, 4);
        public List<Note> Notes { get; set; } = new();
        public List<Measure> Measures { get; set; } = new();
        public float Duration => Notes.Any() ? Notes.Max(n => n.EndTime) : 0;

        public List<List<Note>> GetChords(float chordTolerance = 0.05f)
        {
            var chords = new List<List<Note>>();
            var processedNotes = new HashSet<Note>();

            foreach (var note in Notes.OrderBy(n => n.StartTime))
            {
                if (processedNotes.Contains(note))
                    continue;

                var chord = Notes
                    .Where(n => !processedNotes.Contains(n) && n.IsChordWith(note, chordTolerance))
                    .ToList();

                if (chord.Any())
                {
                    chords.Add(chord);
                    foreach (var chordNote in chord)
                        processedNotes.Add(chordNote);
                }
            }

            return chords;
        }

        public List<Note> GetNotesInTimeRange(float startTime, float endTime)
        {
            return Notes
                .Where(n => n.StartTime >= startTime && n.StartTime < endTime)
                .OrderBy(n => n.StartTime)
                .ToList();
        }
    }

    public class TimeSignature
    {
        public int Numerator { get; set; }
        public int Denominator { get; set; }

        public TimeSignature(int numerator, int denominator)
        {
            Numerator = numerator;
            Denominator = denominator;
        }

        public float BeatDuration(float tempo)
        {
            return 60f / tempo * (4f / Denominator);
        }

        public override string ToString() => $"{Numerator}/{Denominator}";
    }

    public class Measure
    {
        public int Number { get; set; }
        public float StartTime { get; set; }
        public float Duration { get; set; }
        public List<Note> Notes { get; set; } = new();
    }
}