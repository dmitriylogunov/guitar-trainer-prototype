using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Infrastructure.Exercises
{
    public class BuiltInExerciseProvider : IExerciseProvider
    {
        private readonly IReadOnlyList<Exercise> _exercises;

        public BuiltInExerciseProvider()
        {
            _exercises = new List<Exercise>
            {
                BuildCMajorScale(),
                BuildAMinorPentatonic(),
                BuildEMinorPentatonic(),
                BuildOpenChordsGCD(),
                BuildTwinkleTwinkle(),
                BuildOdeToJoy()
            };
        }

        public IReadOnlyList<Exercise> GetAll() => _exercises;

        public Exercise? GetById(string id) => _exercises.FirstOrDefault(e => e.Id == id);

        private static Exercise BuildCMajorScale()
        {
            var score = new MusicScore { Title = "C Major Scale", Tempo = 80 };
            AddQuarterNotes(score, new[] { 48, 50, 52, 53, 55, 57, 59, 60, 59, 57, 55, 53, 52, 50, 48 });

            return new Exercise
            {
                Id = "c-major-scale",
                Name = "C Major Scale",
                Category = ExerciseCategory.Scale,
                Difficulty = ExerciseDifficulty.Beginner,
                Description = "C major scale, one octave, ascending then descending.",
                Score = score
            };
        }

        private static Exercise BuildAMinorPentatonic()
        {
            var score = new MusicScore { Title = "A Minor Pentatonic", Tempo = 80 };
            AddQuarterNotes(score, new[] { 45, 48, 50, 52, 55, 57, 55, 52, 50, 48, 45 });

            return new Exercise
            {
                Id = "a-minor-pentatonic",
                Name = "A Minor Pentatonic",
                Category = ExerciseCategory.Scale,
                Difficulty = ExerciseDifficulty.Beginner,
                Description = "A minor pentatonic scale, ascending then descending.",
                Score = score
            };
        }

        private static Exercise BuildEMinorPentatonic()
        {
            var score = new MusicScore { Title = "E Minor Pentatonic", Tempo = 100 };
            AddQuarterNotes(score, new[] { 40, 43, 45, 47, 50, 52, 50, 47, 45, 43, 40 });

            return new Exercise
            {
                Id = "e-minor-pentatonic",
                Name = "E Minor Pentatonic",
                Category = ExerciseCategory.Scale,
                Difficulty = ExerciseDifficulty.Intermediate,
                Description = "E minor pentatonic scale, ascending then descending.",
                Score = score
            };
        }

        private static Exercise BuildOpenChordsGCD()
        {
            var score = new MusicScore { Title = "Open Chords: G - C - D", Tempo = 70 };
            var measureDuration = score.TimeSignature.Numerator * score.TimeSignature.BeatDuration(score.Tempo);

            int[][] chords =
            {
                new[] { 43, 47, 50, 55, 59 }, // G
                new[] { 48, 52, 55, 60, 64 }, // C
                new[] { 50, 57, 62, 66 },     // D
                new[] { 43, 47, 50, 55, 59 }  // G
            };

            for (int measure = 0; measure < chords.Length; measure++)
            {
                var startTime = measure * measureDuration;
                foreach (var midi in chords[measure])
                {
                    score.Notes.Add(new Note { MidiNote = midi, StartTime = startTime, Duration = measureDuration });
                }
            }

            return new Exercise
            {
                Id = "open-chords-g-c-d",
                Name = "Open Chords: G - C - D",
                Category = ExerciseCategory.Chords,
                Difficulty = ExerciseDifficulty.Beginner,
                Description = "Whole-bar strums through G, C, D and back to G.",
                Score = score
            };
        }

        private static Exercise BuildTwinkleTwinkle()
        {
            var score = new MusicScore { Title = "Twinkle, Twinkle, Little Star", Tempo = 90 };
            AddMelodyNotes(score, new (int Midi, float Beats)[]
            {
                (48, 1), (48, 1), (55, 1), (55, 1), (57, 1), (57, 1), (55, 2),
                (53, 1), (53, 1), (52, 1), (52, 1), (50, 1), (50, 1), (48, 2)
            });

            return new Exercise
            {
                Id = "twinkle-twinkle",
                Name = "Twinkle, Twinkle, Little Star",
                Category = ExerciseCategory.Melody,
                Difficulty = ExerciseDifficulty.Beginner,
                Description = "The opening two phrases of Twinkle, Twinkle, Little Star.",
                Score = score
            };
        }

        private static Exercise BuildOdeToJoy()
        {
            var score = new MusicScore { Title = "Ode to Joy", Tempo = 90 };
            AddMelodyNotes(score, new (int Midi, float Beats)[]
            {
                (52, 1), (52, 1), (53, 1), (55, 1), (55, 1), (53, 1), (52, 1), (50, 1),
                (48, 1), (48, 1), (50, 1), (52, 1), (52, 1.5f), (50, 1), (50, 2)
            });

            return new Exercise
            {
                Id = "ode-to-joy",
                Name = "Ode to Joy",
                Category = ExerciseCategory.Melody,
                Difficulty = ExerciseDifficulty.Intermediate,
                Description = "The opening phrase of Beethoven's Ode to Joy.",
                Score = score
            };
        }

        private static void AddQuarterNotes(MusicScore score, int[] midi)
        {
            var beatDuration = 60f / score.Tempo;
            for (int i = 0; i < midi.Length; i++)
            {
                score.Notes.Add(new Note
                {
                    MidiNote = midi[i],
                    StartTime = i * beatDuration,
                    Duration = beatDuration * 0.9f
                });
            }
        }

        private static void AddMelodyNotes(MusicScore score, (int Midi, float Beats)[] notes)
        {
            var beatDuration = 60f / score.Tempo;
            var cursor = 0f;
            foreach (var (midi, beats) in notes)
            {
                score.Notes.Add(new Note
                {
                    MidiNote = midi,
                    StartTime = cursor,
                    Duration = beats * beatDuration * 0.9f
                });
                cursor += beats * beatDuration;
            }
        }
    }
}
