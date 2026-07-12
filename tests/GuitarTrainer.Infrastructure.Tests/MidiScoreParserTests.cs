using GuitarTrainer.Infrastructure.FileIO;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class MidiScoreParserTests
    {
        [Fact]
        public async Task MidiRoundTrip_TitleIsFileName()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);
            var filePath = Path.Combine(tempDir, "scale_test.mid");

            try
            {
                TestMidiGenerator.GenerateScaleExercise(filePath);

                var parser = new MidiScoreParser();
                var score = await parser.ParseAsync(filePath);

                Assert.Equal("scale_test", score.Title);
                Assert.True(score.Notes.Count > 0);
            }
            finally
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
