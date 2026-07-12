using GuitarTrainer.Domain.Models;
using Xunit;

namespace GuitarTrainer.Domain.Tests
{
    public class MusicScoreTests
    {
        [Fact]
        public void MusicScore_Duration_IsMaxEndTime()
        {
            var score = new MusicScore
            {
                Notes = new List<Note>
                {
                    new Note { MidiNote = 60, StartTime = 0f, Duration = 2.0f },
                    new Note { MidiNote = 62, StartTime = 1.0f, Duration = 2.5f }
                }
            };

            Assert.Equal(3.5f, score.Duration, 0.001f);
        }

        [Fact]
        public void MusicScore_Duration_EmptyScore_IsZero()
        {
            var score = new MusicScore();
            Assert.Equal(0f, score.Duration);
        }

        [Fact]
        public void GetChords_GroupsSimultaneousNotes()
        {
            var score = new MusicScore
            {
                Notes = new List<Note>
                {
                    new Note { MidiNote = 48, StartTime = 1.0f, Duration = 1f },
                    new Note { MidiNote = 52, StartTime = 1.0f, Duration = 1f },
                    new Note { MidiNote = 55, StartTime = 1.0f, Duration = 1f },
                    new Note { MidiNote = 60, StartTime = 2.0f, Duration = 1f }
                }
            };

            var chords = score.GetChords();

            Assert.Equal(2, chords.Count);
            Assert.Equal(3, chords.Single(c => c[0].StartTime == 1.0f).Count);
            Assert.Single(chords.Single(c => c[0].StartTime == 2.0f));
        }

        [Fact]
        public void BeatDuration_4_4_At120Bpm()
        {
            var timeSignature = new TimeSignature(4, 4);
            Assert.Equal(0.5f, timeSignature.BeatDuration(120));
        }
    }
}
