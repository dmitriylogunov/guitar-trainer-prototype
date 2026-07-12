using GuitarTrainer.Domain.Models;
using GuitarTrainer.Domain.Services;
using Xunit;

namespace GuitarTrainer.Domain.Tests
{
    public class ScoringEngineTests
    {
        private readonly ScoringEngine _engine = new();
        private readonly ScoringParameters _parameters = new();

        private static MusicScore BuildScore(params (int Midi, float Start, float Duration)[] notes)
        {
            var score = new MusicScore();
            foreach (var n in notes)
                score.Notes.Add(new Note { MidiNote = n.Midi, StartTime = n.Start, Duration = n.Duration });
            return score;
        }

        private static List<DetectedNote> BuildDetected(params (int Midi, float Start, float Duration)[] notes)
        {
            return notes
                .Select(n => new DetectedNote { MidiNote = n.Midi, StartTime = n.Start, EndTime = n.Start + n.Duration })
                .ToList();
        }

        [Fact]
        public void PerfectPerformance_ScoresNearOne()
        {
            var score = BuildScore((60, 0f, 0.5f), (62, 0.5f, 0.5f), (64, 1.0f, 0.5f), (65, 1.5f, 0.5f));
            var detected = BuildDetected((60, 0f, 0.5f), (62, 0.5f, 0.5f), (64, 1.0f, 0.5f), (65, 1.5f, 0.5f));

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.True(result.OverallScore >= 0.95f, $"Expected >= 0.95, got {result.OverallScore}");
            Assert.Equal(4, result.NoteMatches.Count);
            Assert.Empty(result.MissedExpectedNotes);
            Assert.Empty(result.UnmatchedDetectedNotes);
        }

        [Fact]
        public void MissedNote_ReducesCoverage()
        {
            var perfectScore = BuildScore((60, 0f, 0.5f), (62, 0.5f, 0.5f), (64, 1.0f, 0.5f), (65, 1.5f, 0.5f));
            var perfectDetected = BuildDetected((60, 0f, 0.5f), (62, 0.5f, 0.5f), (64, 1.0f, 0.5f), (65, 1.5f, 0.5f));
            var perfectResult = _engine.AnalyzePerformance(perfectScore, perfectDetected, _parameters);

            var score = BuildScore((60, 0f, 0.5f), (62, 0.5f, 0.5f), (64, 1.0f, 0.5f), (65, 1.5f, 0.5f));
            var detected = BuildDetected((60, 0f, 0.5f), (62, 0.5f, 0.5f), (64, 1.0f, 0.5f));

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.Single(result.MissedExpectedNotes);
            Assert.True(result.OverallScore < perfectResult.OverallScore);
        }

        [Fact]
        public void ExtraNote_ListedAsUnmatched()
        {
            var score = BuildScore((60, 0f, 0.5f), (62, 0.5f, 0.5f));
            var detected = BuildDetected((60, 0f, 0.5f), (62, 0.5f, 0.5f), (67, 1.0f, 0.5f));

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.Single(result.UnmatchedDetectedNotes);
        }

        [Fact]
        public void WrongOctave_DoesNotMatch()
        {
            var score = BuildScore((60, 0f, 0.5f));
            var detected = BuildDetected((72, 0f, 0.5f));

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.Empty(result.NoteMatches);
        }

        [Fact]
        public void TimingOffset_WithinTolerance_Matches()
        {
            var offset = _parameters.MaxTimingTolerance / 2f;
            var score = BuildScore((60, 0f, 0.5f));
            var detected = BuildDetected((60, offset, 0.5f));

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.Single(result.NoteMatches);
            Assert.NotEqual(MatchQuality.Perfect, result.NoteMatches[0].Quality);
        }

        [Fact]
        public void TimingOffset_BeyondTolerance_DoesNotMatch()
        {
            var offset = _parameters.MaxTimingTolerance * 2f;
            var score = BuildScore((60, 0f, 0.5f));
            var detected = BuildDetected((60, offset, 0.5f));

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.Empty(result.NoteMatches);
        }

        [Fact]
        public void EmptyDetected_ScoresZeroMatches()
        {
            var score = BuildScore((60, 0f, 0.5f), (62, 0.5f, 0.5f), (64, 1.0f, 0.5f), (65, 1.5f, 0.5f));
            var detected = new List<DetectedNote>();

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.Empty(result.NoteMatches);
            Assert.Equal(4, result.MissedExpectedNotes.Count);
        }

        [Fact]
        public void EmptyScore_NoCrash()
        {
            var score = BuildScore();
            var detected = BuildDetected((60, 0f, 0.5f), (62, 0.5f, 0.5f));

            var result = _engine.AnalyzePerformance(score, detected, _parameters);

            Assert.Equal(2, result.UnmatchedDetectedNotes.Count);
        }
    }
}
