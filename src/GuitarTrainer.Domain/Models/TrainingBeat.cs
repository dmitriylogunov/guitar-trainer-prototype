namespace GuitarTrainer.Domain.Models
{
    /// <summary>
    /// One step of a training run: a single note, or all the notes of a chord
    /// struck together. Beats are stepped through at the user's own pace.
    /// </summary>
    public class TrainingBeat
    {
        public int Index { get; set; }
        public List<Note> Notes { get; set; } = new();
        public bool IsChord => Notes.Count > 1;
        public float StartTime { get; set; }

        /// <summary>
        /// Sorts notes by start time and clusters those starting within the
        /// chord tolerance of the cluster's first note (same tolerance as
        /// <see cref="Note.IsChordWith"/>).
        /// </summary>
        public static List<TrainingBeat> GroupIntoBeats(IEnumerable<Note> notes)
        {
            var beats = new List<TrainingBeat>();
            foreach (var note in notes.OrderBy(n => n.StartTime))
            {
                if (beats.Count > 0 && beats[^1].Notes[0].IsChordWith(note))
                {
                    beats[^1].Notes.Add(note);
                }
                else
                {
                    beats.Add(new TrainingBeat
                    {
                        Index = beats.Count,
                        StartTime = note.StartTime,
                        Notes = new List<Note> { note }
                    });
                }
            }
            return beats;
        }
    }
}
