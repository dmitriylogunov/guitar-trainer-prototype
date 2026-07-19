using GuitarTrainer.Domain.Models;
using Xunit;

namespace GuitarTrainer.Domain.Tests
{
    public class TrainingBeatTests
    {
        private static Note N(int midi, float start, float duration = 0.5f) =>
            new() { MidiNote = midi, StartTime = start, Duration = duration };

        [Fact]
        public void GroupIntoBeats_ChordNotesCluster()
        {
            var beats = TrainingBeat.GroupIntoBeats(new[]
            {
                N(60, 0.00f),
                N(64, 0.02f),
                N(67, 1.00f)
            });

            Assert.Equal(2, beats.Count);
            Assert.True(beats[0].IsChord);
            Assert.Equal(2, beats[0].Notes.Count);
            Assert.False(beats[1].IsChord);
            Assert.Single(beats[1].Notes);
            Assert.Equal(67, beats[1].Notes[0].MidiNote);
            Assert.Equal(0, beats[0].Index);
            Assert.Equal(1, beats[1].Index);
        }

        [Fact]
        public void GroupIntoBeats_SortsByStartTime()
        {
            var beats = TrainingBeat.GroupIntoBeats(new[]
            {
                N(67, 1.0f),
                N(60, 0.0f),
                N(64, 0.5f)
            });

            Assert.Equal(3, beats.Count);
            Assert.Equal(0.0f, beats[0].StartTime);
            Assert.Equal(0.5f, beats[1].StartTime);
            Assert.Equal(1.0f, beats[2].StartTime);
            Assert.Equal(new[] { 60, 64, 67 }, beats.Select(b => b.Notes[0].MidiNote));
        }

        [Fact]
        public void GroupIntoBeats_EmptyScore_NoBeats()
        {
            var beats = TrainingBeat.GroupIntoBeats(Enumerable.Empty<Note>());

            Assert.Empty(beats);
        }
    }
}
