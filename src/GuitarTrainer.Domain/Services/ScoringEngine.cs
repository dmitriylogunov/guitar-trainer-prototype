using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Services
{
    public class ScoringEngine : IScoringEngine
    {
        public AnalysisResult AnalyzePerformance(
            MusicScore expectedScore,
            List<DetectedNote> detectedNotes,
            ScoringParameters parameters)
        {
            var result = new AnalysisResult
            {
                ScoreBreakdown = new ScoreBreakdown
                {
                    TotalExpectedNotes = expectedScore.Notes.Count
                }
            };

            // Match detected notes to expected notes
            var matches = MatchNotes(expectedScore.Notes, detectedNotes, parameters);
            result.NoteMatches = matches;

            // Find unmatched notes
            var matchedExpected = new HashSet<Note>(matches.Select(m => m.ExpectedNote));
            var matchedDetected = new HashSet<DetectedNote>(matches.Select(m => m.DetectedNote));

            result.MissedExpectedNotes = expectedScore.Notes
                .Where(n => !matchedExpected.Contains(n))
                .ToList();

            result.UnmatchedDetectedNotes = detectedNotes
                .Where(n => !matchedDetected.Contains(n))
                .ToList();

            // Calculate statistics
            CalculateScoreBreakdown(result, parameters);
            CalculateTimingStatistics(result);
            
            // Calculate overall score
            result.OverallScore = CalculateOverallScore(result.ScoreBreakdown, parameters);

            return result;
        }

        private List<NoteMatch> MatchNotes(
            List<Note> expectedNotes,
            List<DetectedNote> detectedNotes,
            ScoringParameters parameters)
        {
            var matches = new List<NoteMatch>();
            var unmatchedDetected = new List<DetectedNote>(detectedNotes);

            foreach (var expected in expectedNotes)
            {
                // Find best matching detected note
                DetectedNote? bestMatch = null;
                float bestScore = 0;
                float bestOffset = float.MaxValue;

                foreach (var detected in unmatchedDetected)
                {
                    // Check if same pitch
                    if (detected.MidiNote != expected.MidiNote)
                        continue;

                    // Calculate timing offset
                    var offset = detected.StartTime - expected.StartTime;
                    var absOffset = Math.Abs(offset);

                    // Check if within maximum tolerance
                    if (absOffset > parameters.MaxTimingTolerance)
                        continue;

                    // Calculate score based on timing accuracy
                    var score = CalculateNoteScore(absOffset, parameters);
                    
                    if (score > bestScore || (score == bestScore && absOffset < Math.Abs(bestOffset)))
                    {
                        bestMatch = detected;
                        bestScore = score;
                        bestOffset = offset;
                    }
                }

                if (bestMatch != null)
                {
                    matches.Add(new NoteMatch
                    {
                        ExpectedNote = expected,
                        DetectedNote = bestMatch,
                        TimingOffset = bestOffset,
                        Score = bestScore,
                        Quality = DetermineMatchQuality(Math.Abs(bestOffset), parameters)
                    });

                    unmatchedDetected.Remove(bestMatch);
                }
            }

            return matches;
        }

        private float CalculateNoteScore(float timingOffset, ScoringParameters parameters)
        {
            if (timingOffset <= parameters.PerfectTimingTolerance)
                return parameters.PerfectScoreMultiplier;
            else if (timingOffset <= parameters.GoodTimingTolerance)
                return parameters.GoodScoreMultiplier;
            else if (timingOffset <= parameters.FairTimingTolerance)
                return parameters.FairScoreMultiplier;
            else
                return parameters.PoorScoreMultiplier;
        }

        private MatchQuality DetermineMatchQuality(float timingOffset, ScoringParameters parameters)
        {
            if (timingOffset <= parameters.PerfectTimingTolerance)
                return MatchQuality.Perfect;
            else if (timingOffset <= parameters.GoodTimingTolerance)
                return MatchQuality.Good;
            else if (timingOffset <= parameters.FairTimingTolerance)
                return MatchQuality.Fair;
            else
                return MatchQuality.Poor;
        }

        private void CalculateScoreBreakdown(AnalysisResult result, ScoringParameters parameters)
        {
            var breakdown = result.ScoreBreakdown;
            
            breakdown.CorrectNotes = result.NoteMatches.Count;
            breakdown.MissedNotes = result.MissedExpectedNotes.Count;
            breakdown.ExtraNotes = result.UnmatchedDetectedNotes.Count;

            // Pitch accuracy (percentage of expected notes that were played with correct pitch)
            breakdown.PitchAccuracy = breakdown.TotalExpectedNotes > 0
                ? (float)breakdown.CorrectNotes / breakdown.TotalExpectedNotes
                : 0;

            // Timing accuracy (average score of matched notes)
            breakdown.TimingAccuracy = result.NoteMatches.Any()
                ? result.NoteMatches.Average(m => m.Score)
                : 0;

            // Note coverage
            breakdown.NoteCoverage = breakdown.TotalExpectedNotes > 0
                ? (float)breakdown.CorrectNotes / breakdown.TotalExpectedNotes
                : 0;

            // Extra notes penalty
            breakdown.ExtraNotesPenalty = breakdown.ExtraNotes * parameters.ExtraNotePenalty;
        }

        private void CalculateTimingStatistics(AnalysisResult result)
        {
            var stats = result.TimingStats;
            
            if (!result.NoteMatches.Any())
                return;

            var offsets = result.NoteMatches.Select(m => m.TimingOffset).ToList();
            
            // Basic statistics
            stats.AverageOffset = offsets.Average();
            stats.StandardDeviation = CalculateStandardDeviation(offsets);
            
            // Categorize timing
            stats.EarlyNotes = offsets.Count(o => o < -0.05f);
            stats.LateNotes = offsets.Count(o => o > 0.05f);
            stats.OnTimeNotes = offsets.Count(o => Math.Abs(o) <= 0.05f);
            
            // Quality distribution
            stats.QualityDistribution = result.NoteMatches
                .GroupBy(m => m.Quality)
                .ToDictionary(g => g.Key, g => g.Count());
        }

        private float CalculateStandardDeviation(List<float> values)
        {
            if (values.Count < 2) return 0;
            
            var avg = values.Average();
            var sumOfSquares = values.Sum(v => (v - avg) * (v - avg));
            return (float)Math.Sqrt(sumOfSquares / (values.Count - 1));
        }

        private float CalculateOverallScore(ScoreBreakdown breakdown, ScoringParameters parameters)
        {
            // Weighted average of different components
            var score = 
                breakdown.PitchAccuracy * parameters.PitchWeight +
                breakdown.TimingAccuracy * parameters.TimingWeight +
                breakdown.NoteCoverage * parameters.CoverageWeight;
            
            // Apply penalties
            score -= breakdown.ExtraNotesPenalty;
            score -= breakdown.MissedNotes * parameters.MissedNotePenalty;
            
            // Ensure score is between 0 and 1
            return Math.Max(0, Math.Min(1, score));
        }
    }
}