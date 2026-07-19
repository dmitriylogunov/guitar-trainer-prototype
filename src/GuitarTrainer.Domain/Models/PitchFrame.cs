namespace GuitarTrainer.Domain.Models
{
    /// <summary>
    /// One monophonic pitch estimate produced from a single realtime analysis
    /// window (see IRealtimePitchDetector). Unlike DetectedNote this is an
    /// instantaneous reading, not a note event with a duration.
    /// </summary>
    public record PitchFrame
    {
        public float FrequencyHz { get; init; }

        /// <summary>Nearest equal-tempered MIDI note.</summary>
        public int MidiNote { get; init; }

        /// <summary>Deviation from MidiNote in cents, -50..+50.</summary>
        public float CentsOffset { get; init; }

        /// <summary>Periodicity confidence 0..1 (1 - CMNDF minimum for YIN).</summary>
        public float Clarity { get; init; }

        /// <summary>Seconds since monitoring started; stamped by the streaming layer.</summary>
        public double TimestampSeconds { get; init; }

        public string NoteName
        {
            get
            {
                string[] noteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
                int octave = (MidiNote / 12) - 1;
                return $"{noteNames[MidiNote % 12]}{octave}";
            }
        }
    }
}
