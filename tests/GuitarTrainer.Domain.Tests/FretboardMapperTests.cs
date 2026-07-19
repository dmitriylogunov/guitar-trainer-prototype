using System.Collections.Generic;
using System.Linq;
using GuitarTrainer.Domain.Models;
using GuitarTrainer.Domain.Services;
using Xunit;

namespace GuitarTrainer.Domain.Tests
{
    public class FretboardMapperTests
    {
        private readonly FretboardMapper _mapper = new();

        private static List<Note> Notes(params int[] midi)
        {
            var list = new List<Note>();
            for (int i = 0; i < midi.Length; i++)
                list.Add(new Note { MidiNote = midi[i], StartTime = i * 0.5f, Duration = 0.4f });
            return list;
        }

        private static List<Note> Chord(params int[] midi)
        {
            return midi.Select(m => new Note { MidiNote = m, StartTime = 0f, Duration = 1f }).ToList();
        }

        [Fact]
        public void OpenLowE_MapsToString6Fret0()
        {
            var notes = Notes(40);
            _mapper.AssignPositions(notes);
            Assert.Equal(6, notes[0].StringNumber);
            Assert.Equal(0, notes[0].FretNumber);
        }

        [Fact]
        public void CandidatesFor_MiddleC()
        {
            var candidates = _mapper.CandidatesFor(60);
            Assert.Equal(new[] { (2, 1), (3, 5), (4, 10) }, candidates);
        }

        [Fact]
        public void CMajorScale_StaysInOpenPosition()
        {
            var notes = Notes(48, 50, 52, 53, 55, 57, 59, 60);
            _mapper.AssignPositions(notes);
            Assert.All(notes, n =>
            {
                Assert.True(n.StringNumber >= 1);
                Assert.InRange(n.FretNumber, 0, 3);
            });
        }

        [Fact]
        public void ChordNotes_GetDistinctStrings()
        {
            var notes = Chord(48, 52, 55, 60, 64);
            _mapper.AssignPositions(notes);

            var strings = notes.Select(n => n.StringNumber).ToList();
            Assert.Equal(5, strings.Distinct().Count());

            var frettedFrets = notes.Where(n => n.FretNumber > 0).Select(n => n.FretNumber).ToList();
            if (frettedFrets.Count > 0)
                Assert.True(frettedFrets.Max() - frettedFrets.Min() <= 4);
        }

        [Fact]
        public void PreassignedPosition_Respected()
        {
            var note = new Note { MidiNote = 60, StartTime = 0f, Duration = 1f, StringNumber = 4, FretNumber = 10 };
            _mapper.AssignPositions(new List<Note> { note });
            Assert.Equal(4, note.StringNumber);
            Assert.Equal(10, note.FretNumber);
        }

        [Fact]
        public void NoteBelowRange_LeftUnassigned()
        {
            var notes = Notes(35, 48);
            _mapper.AssignPositions(notes);
            Assert.Equal(-1, notes[0].StringNumber);
            Assert.Equal(-1, notes[0].FretNumber);
            Assert.True(notes[1].StringNumber >= 1);
            Assert.True(notes[1].FretNumber >= 0);
        }

        [Fact]
        public void MovementCost_KeepsPositionLocal()
        {
            var notes = Notes(55, 57, 59);
            _mapper.AssignPositions(notes);
            Assert.All(notes, n => Assert.InRange(n.FretNumber, 0, 4));
        }

        [Fact]
        public void SameNoteRepeated_SamePosition()
        {
            var notes = Notes(48, 48, 48);
            _mapper.AssignPositions(notes);
            Assert.Equal(notes[0].StringNumber, notes[1].StringNumber);
            Assert.Equal(notes[1].StringNumber, notes[2].StringNumber);
            Assert.Equal(notes[0].FretNumber, notes[1].FretNumber);
            Assert.Equal(notes[1].FretNumber, notes[2].FretNumber);
        }
    }
}
