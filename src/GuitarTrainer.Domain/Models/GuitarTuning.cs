namespace GuitarTrainer.Domain.Models
{
    public class GuitarTuning
    {
        // Index 0 = string 1 (high E). Standard tuning by default.
        public int[] OpenStringMidi { get; }

        public GuitarTuning(int[] openStringMidi)
        {
            OpenStringMidi = openStringMidi;
        }

        public static GuitarTuning Standard => new(new[] { 64, 59, 55, 50, 45, 40 });
    }
}
