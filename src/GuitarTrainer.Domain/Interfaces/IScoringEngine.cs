using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Interfaces
{
    public interface IScoringEngine
    {
        AnalysisResult AnalyzePerformance(
            MusicScore expectedScore, 
            List<DetectedNote> detectedNotes, 
            ScoringParameters parameters);
    }
}