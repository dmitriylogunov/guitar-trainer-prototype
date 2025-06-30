using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Interfaces
{
    public interface IAudioAnalyzer
    {
        Task<List<DetectedNote>> AnalyzeAsync(string audioFilePath);
        Task<List<DetectedNote>> AnalyzeAsync(float[] audioData, int sampleRate);
        AudioAnalysisParameters Parameters { get; set; }
    }

    public class AudioAnalysisParameters
    {
        public float NoteThreshold { get; set; } = 0.5f;
        public float OnsetThreshold { get; set; } = 0.3f; // Lowered from 0.5 to detect more onsets
        public float MinNoteLength { get; set; } = 0.127f;
        public bool UseOnsetForNoteSplitting { get; set; } = true;
        public bool AutoApplySigmoid { get; set; } = true;
        public int OverlappingFrames { get; set; } = 30;
        public int MinFramesBetweenOnsets { get; set; } = 3; // Reduced from 5 to allow closer note splits
    }
}