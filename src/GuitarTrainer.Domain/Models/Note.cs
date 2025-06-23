namespace GuitarTrainer.Domain.Models
{
    public class Note
    {
        public int MidiNote { get; set; }
        public float StartTime { get; set; }
        public float Duration { get; set; }
        public float Velocity { get; set; } = 1.0f;
        public int StringNumber { get; set; } = -1; // -1 means not specified
        public int FretNumber { get; set; } = -1; // -1 means not specified

        public float EndTime => StartTime + Duration;
        
        public string NoteName => GetNoteName(MidiNote);
        
        public int Octave => (MidiNote / 12) - 1;
        
        public float Frequency => 440.0f * (float)Math.Pow(2.0, (MidiNote - 69) / 12.0);

        private static string GetNoteName(int midiNote)
        {
            string[] noteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            int octave = (midiNote / 12) - 1;
            int noteIndex = midiNote % 12;
            return $"{noteNames[noteIndex]}{octave}";
        }

        public bool IsChordWith(Note other, float timeTolerance = 0.05f)
        {
            return Math.Abs(StartTime - other.StartTime) < timeTolerance;
        }
    }
}