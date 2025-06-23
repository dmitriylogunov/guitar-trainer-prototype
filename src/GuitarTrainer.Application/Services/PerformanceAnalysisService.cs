using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Application.Services
{
    public class PerformanceAnalysisService
    {
        private readonly IAudioAnalyzer _audioAnalyzer;
        private readonly IScoringEngine _scoringEngine;
        private readonly IScoreParser _scoreParser;

        public PerformanceAnalysisService(
            IAudioAnalyzer audioAnalyzer,
            IScoringEngine scoringEngine,
            IScoreParser scoreParser)
        {
            _audioAnalyzer = audioAnalyzer;
            _scoringEngine = scoringEngine;
            _scoreParser = scoreParser;
        }

        public async Task<AnalysisResult> AnalyzePerformanceAsync(
            string scoreFilePath,
            string audioFilePath,
            ScoringParameters? parameters = null)
        {
            var startTime = DateTime.Now;

            // Parse the score
            var musicScore = await _scoreParser.ParseAsync(scoreFilePath);

            // Analyze the audio
            var detectedNotes = await _audioAnalyzer.AnalyzeAsync(audioFilePath);

            // Score the performance
            var result = _scoringEngine.AnalyzePerformance(
                musicScore, 
                detectedNotes, 
                parameters ?? new ScoringParameters());

            result.ProcessingTime = DateTime.Now - startTime;
            return result;
        }

        public async Task<AnalysisResult> AnalyzePerformanceAsync(
            MusicScore musicScore,
            string audioFilePath,
            ScoringParameters? parameters = null)
        {
            var startTime = DateTime.Now;

            // Analyze the audio
            var detectedNotes = await _audioAnalyzer.AnalyzeAsync(audioFilePath);

            // Score the performance
            var result = _scoringEngine.AnalyzePerformance(
                musicScore, 
                detectedNotes, 
                parameters ?? new ScoringParameters());

            result.ProcessingTime = DateTime.Now - startTime;
            return result;
        }

        public async Task<AnalysisResult> AnalyzePerformanceAsync(
            MusicScore musicScore,
            float[] audioData,
            int sampleRate,
            ScoringParameters? parameters = null)
        {
            var startTime = DateTime.Now;

            // Analyze the audio
            var detectedNotes = await _audioAnalyzer.AnalyzeAsync(audioData, sampleRate);

            // Score the performance
            var result = _scoringEngine.AnalyzePerformance(
                musicScore, 
                detectedNotes, 
                parameters ?? new ScoringParameters());

            result.ProcessingTime = DateTime.Now - startTime;
            return result;
        }
    }
}