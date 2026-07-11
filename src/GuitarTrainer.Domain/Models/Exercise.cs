namespace GuitarTrainer.Domain.Models
{
    public enum ExerciseCategory { Scale, Chords, Melody }
    public enum ExerciseDifficulty { Beginner, Intermediate, Advanced }

    public class Exercise
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public ExerciseCategory Category { get; init; }
        public ExerciseDifficulty Difficulty { get; init; }
        public string Description { get; init; } = "";
        public MusicScore Score { get; init; } = new();
    }
}
