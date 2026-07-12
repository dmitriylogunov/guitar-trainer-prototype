using System.IO.Compression;
using GuitarTrainer.Domain.Models;
using GuitarTrainer.Infrastructure.FileIO;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class MusicXmlScoreParserTests
    {
        private static string FixturePath(string name)
            => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

        private static MusicScore Parse(string fixture)
            => new MusicXmlScoreParser().ParseAsync(FixturePath(fixture)).GetAwaiter().GetResult();

        [Fact]
        public void CanParse_Extensions()
        {
            var parser = new MusicXmlScoreParser();
            Assert.True(parser.CanParse(".musicxml"));
            Assert.True(parser.CanParse(".xml"));
            Assert.True(parser.CanParse(".mxl"));
            Assert.True(parser.CanParse(".MusicXml"));
            Assert.True(parser.CanParse(".MXL"));
            Assert.False(parser.CanParse(".mid"));
        }

        [Fact]
        public void Scale_ParsesEightNotes()
        {
            var score = Parse("scale.musicxml");

            Assert.Equal(8, score.Notes.Count);
            Assert.Equal(60, score.Notes.First().MidiNote);
            Assert.Equal(72, score.Notes.Last().MidiNote);
            Assert.Equal("C Major Scale", score.Title);

            // tempo 100 -> 0.6 s per quarter note
            Assert.Equal(0.0, score.Notes[0].StartTime, 2);
            Assert.Equal(0.6, score.Notes[1].StartTime, 2);
            Assert.Equal(1.2, score.Notes[2].StartTime, 2);
        }

        [Fact]
        public void Chord_NotesShareStartTime()
        {
            var score = Parse("chord.musicxml");

            var atZero = score.Notes.Where(n => Math.Abs(n.StartTime) < 0.001f).ToList();
            Assert.Equal(3, atZero.Count);
            Assert.Equal(3, atZero.Select(n => n.MidiNote).Distinct().Count());

            // The single note after the chord + a rest must start later than the chord.
            var single = score.Notes.Last();
            Assert.True(single.StartTime > 0.001f);
        }

        [Fact]
        public void TiedNotes_MergeIntoOne()
        {
            var score = Parse("tied.musicxml");

            Assert.Equal(2, score.Notes.Count);
            var tied = score.Notes.First();
            Assert.Equal(60, tied.MidiNote);
            // Two tied half notes (1.0 s each at default 120 BPM) merge to 2.0 s.
            Assert.Equal(2.0, tied.Duration, 2);
        }

        [Fact]
        public void TabHints_PopulateStringFret()
        {
            var score = Parse("tab.musicxml");

            Assert.Equal(2, score.Notes.Count);
            Assert.Equal(5, score.Notes[0].StringNumber);
            Assert.Equal(3, score.Notes[0].FretNumber);
            Assert.Equal(4, score.Notes[1].StringNumber);
            Assert.Equal(2, score.Notes[1].FretNumber);
        }

        [Fact]
        public void Tempo_DefaultsTo120_WhenAbsent()
        {
            var score = Parse("chord.musicxml");
            Assert.Equal(120.0, score.Tempo, 2);
        }

        [Fact]
        public void Mxl_ParsesViaContainer()
        {
            var mxlPath = BuildMxl("scale.musicxml");
            try
            {
                var score = new MusicXmlScoreParser().ParseAsync(mxlPath).GetAwaiter().GetResult();

                Assert.Equal(8, score.Notes.Count);
                Assert.Equal(60, score.Notes.First().MidiNote);
                Assert.Equal(72, score.Notes.Last().MidiNote);
            }
            finally
            {
                File.Delete(mxlPath);
            }
        }

        private static string BuildMxl(string innerFixture)
        {
            var container =
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                "<container><rootfiles>" +
                "<rootfile full-path=\"score.xml\" media-type=\"application/vnd.recordare.musicxml+xml\"/>" +
                "</rootfiles></container>";

            var mxlPath = Path.Combine(Path.GetTempPath(), $"musicxml-test-{Guid.NewGuid():N}.mxl");
            using (var archive = ZipFile.Open(mxlPath, ZipArchiveMode.Create))
            {
                var containerEntry = archive.CreateEntry("META-INF/container.xml");
                using (var writer = new StreamWriter(containerEntry.Open()))
                    writer.Write(container);

                var scoreEntry = archive.CreateEntry("score.xml");
                using (var scoreStream = scoreEntry.Open())
                using (var src = File.OpenRead(FixturePath(innerFixture)))
                    src.CopyTo(scoreStream);
            }
            return mxlPath;
        }
    }
}
