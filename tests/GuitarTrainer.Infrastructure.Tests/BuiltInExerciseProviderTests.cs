using GuitarTrainer.Domain.Models;
using GuitarTrainer.Infrastructure.Exercises;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class BuiltInExerciseProviderTests
    {
        private readonly BuiltInExerciseProvider _provider = new();

        [Fact]
        public void GetAll_ReturnsSixExercises()
        {
            var exercises = _provider.GetAll();

            Assert.Equal(6, exercises.Count);
            Assert.Equal(exercises.Count, exercises.Select(e => e.Id).Distinct().Count());
            Assert.All(exercises, e => Assert.False(string.IsNullOrEmpty(e.Id)));
        }

        [Fact]
        public void GetById_KnownId_ReturnsExercise()
        {
            var exercise = _provider.GetById("c-major-scale");

            Assert.NotNull(exercise);
            Assert.Equal(ExerciseCategory.Scale, exercise!.Category);
        }

        [Fact]
        public void GetById_UnknownId_ReturnsNull()
        {
            Assert.Null(_provider.GetById("nope"));
        }

        [Fact]
        public void AllScores_HaveNotesAndPositiveTempo()
        {
            foreach (var exercise in _provider.GetAll())
            {
                Assert.True(exercise.Score.Notes.Count > 0, $"{exercise.Id} has no notes");
                Assert.True(exercise.Score.Tempo > 0, $"{exercise.Id} has non-positive tempo");
                Assert.True(exercise.Score.Duration > 0, $"{exercise.Id} has non-positive duration");
            }
        }

        [Fact]
        public void CMajorScale_PitchSequenceCorrect()
        {
            var exercise = _provider.GetById("c-major-scale")!;
            var notes = exercise.Score.Notes.OrderBy(n => n.StartTime).ToList();

            Assert.Equal(new[] { 48, 50, 52, 53, 55, 57, 59, 60 }, notes.Take(8).Select(n => n.MidiNote));

            var beatDuration = 60f / exercise.Score.Tempo;
            for (int i = 1; i < notes.Count; i++)
            {
                Assert.True(notes[i].StartTime > notes[i - 1].StartTime);
                Assert.Equal(beatDuration, notes[i].StartTime - notes[i - 1].StartTime, 0.001f);
            }
        }

        [Fact]
        public void ChordExercise_HasSimultaneousNotes()
        {
            var exercise = _provider.GetById("open-chords-g-c-d")!;
            var chords = exercise.Score.GetChords();

            Assert.Contains(chords, c => c.Count >= 4);
        }

        [Fact]
        public void AllNotes_InGuitarRange()
        {
            foreach (var exercise in _provider.GetAll())
            {
                foreach (var note in exercise.Score.Notes)
                {
                    Assert.InRange(note.MidiNote, 40, 84);
                }
            }
        }
    }
}
