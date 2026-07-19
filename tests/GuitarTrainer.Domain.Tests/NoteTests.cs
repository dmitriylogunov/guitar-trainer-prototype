using GuitarTrainer.Domain.Models;
using Xunit;

namespace GuitarTrainer.Domain.Tests
{
    public class NoteTests
    {
        [Theory]
        [InlineData(60, "C4")]
        [InlineData(69, "A4")]
        [InlineData(40, "E2")]
        public void NoteName_MiddleC(int midiNote, string expectedName)
        {
            var note = new Note { MidiNote = midiNote };
            Assert.Equal(expectedName, note.NoteName);
        }

        [Fact]
        public void NoteFrequency_A440()
        {
            var note = new Note { MidiNote = 69 };
            Assert.InRange(note.Frequency, 440.0f - 0.01f, 440.0f + 0.01f);
        }
    }
}
