using System.Text.Json;
using GuitarTrainer.Domain.Interfaces;

namespace GuitarTrainer.Infrastructure.Configuration
{
    /// <summary>
    /// Persists <see cref="AppSettings"/> as JSON under %APPDATA%\GuitarTrainer\settings.json.
    /// Loading never throws — a missing, unreadable or corrupt file yields defaults.
    /// </summary>
    public class JsonSettingsService : ISettingsService
    {
        private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

        private readonly string _directory;
        private readonly string _filePath;

        public AppSettings Current { get; private set; } = new();

        /// <param name="directoryOverride">Directory to store settings in; defaults to %APPDATA%\GuitarTrainer (tests pass a temp dir).</param>
        public JsonSettingsService(string? directoryOverride = null)
        {
            _directory = directoryOverride ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "GuitarTrainer");
            _filePath = Path.Combine(_directory, "settings.json");

            Load();
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_filePath))
                    return;

                var json = File.ReadAllText(_filePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null)
                    Current = loaded;
            }
            catch (Exception)
            {
                // Corrupt or unreadable settings must never block startup — fall back to defaults.
                Current = new AppSettings();
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(Current, WriteOptions));
        }
    }
}
