using GuitarTrainer.Infrastructure.Configuration;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class JsonSettingsServiceTests : IDisposable
    {
        private readonly string _tempDir;

        public JsonSettingsServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "GuitarTrainerTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch { /* best effort cleanup */ }
        }

        private string SettingsPath => Path.Combine(_tempDir, "settings.json");

        [Fact]
        public void RoundTrip_PersistsAllFields()
        {
            var writer = new JsonSettingsService(_tempDir);
            writer.Current.InputDeviceName = "Focusrite Scarlett";
            writer.Current.NoteThreshold = 0.7;
            writer.Current.Difficulty = "Advanced";
            writer.Current.ClickDuringTake = false;
            writer.Current.MetronomeVolume = 0.25f;
            writer.Current.LastExerciseId = "c-major-scale";
            writer.Current.ShowDebugLog = true;
            writer.Save();

            var reader = new JsonSettingsService(_tempDir);

            Assert.Equal("Focusrite Scarlett", reader.Current.InputDeviceName);
            Assert.Equal(0.7, reader.Current.NoteThreshold);
            Assert.Equal("Advanced", reader.Current.Difficulty);
            Assert.False(reader.Current.ClickDuringTake);
            Assert.Equal(0.25f, reader.Current.MetronomeVolume);
            Assert.Equal("c-major-scale", reader.Current.LastExerciseId);
            Assert.True(reader.Current.ShowDebugLog);
        }

        [Fact]
        public void MissingFile_YieldsDefaults()
        {
            var service = new JsonSettingsService(_tempDir);

            Assert.Equal(0.5, service.Current.NoteThreshold);
            Assert.False(service.Current.ShowDebugLog);
            Assert.True(service.Current.ClickDuringTake);
            Assert.Null(service.Current.InputDeviceName);
        }

        [Fact]
        public void CorruptJson_YieldsDefaults_NoThrow()
        {
            File.WriteAllText(SettingsPath, "{not json");

            var service = new JsonSettingsService(_tempDir);

            Assert.Equal(0.5, service.Current.NoteThreshold);
            Assert.Equal("Beginner", service.Current.Difficulty);
        }

        [Fact]
        public void Save_CreatesDirectory()
        {
            var nested = Path.Combine(_tempDir, "does", "not", "exist");

            var service = new JsonSettingsService(nested);
            service.Save();

            Assert.True(File.Exists(Path.Combine(nested, "settings.json")));
        }

        [Fact]
        public void UnknownFieldsInFile_Ignored()
        {
            File.WriteAllText(SettingsPath,
                """{"NoteThreshold": 0.8, "SomeFutureSetting": "value", "Difficulty": "Advanced"}""");

            var service = new JsonSettingsService(_tempDir);

            Assert.Equal(0.8, service.Current.NoteThreshold);
            Assert.Equal("Advanced", service.Current.Difficulty);
        }
    }
}
