namespace GuitarTrainer.Domain.Interfaces
{
    /// <summary>User choices that survive application restarts.</summary>
    public class AppSettings
    {
        /// <summary>Device name rather than index — indices shift when devices come and go.</summary>
        public string? InputDeviceName { get; set; }
        public double NoteThreshold { get; set; } = 0.5;
        public string Difficulty { get; set; } = "Beginner";
        public bool ClickDuringTake { get; set; } = true;
        public float MetronomeVolume { get; set; } = 0.5f;
        public string? LastExerciseId { get; set; }
        public bool ShowDebugLog { get; set; } = false;
    }

    public interface ISettingsService
    {
        AppSettings Current { get; }
        void Save();
    }
}
