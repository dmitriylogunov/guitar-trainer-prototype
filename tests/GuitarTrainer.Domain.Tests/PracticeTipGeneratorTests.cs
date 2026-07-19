using GuitarTrainer.Domain.Models;
using GuitarTrainer.Domain.Services;
using Xunit;

namespace GuitarTrainer.Domain.Tests
{
    public class PracticeTipGeneratorTests
    {
        /// <summary>A result that matches no rule but the default (rule 7).</summary>
        private static AnalysisResult Middling() => new()
        {
            OverallScore = 0.75f,
            ScoreBreakdown = new ScoreBreakdown
            {
                NoteCoverage = 0.9f,
                TotalExpectedNotes = 10,
                CorrectNotes = 9,
                ExtraNotes = 1
            },
            TimingStats = new TimingStatistics
            {
                AverageOffset = 0.005f,
                StandardDeviation = 0.02f,
                EarlyNotes = 3,
                LateNotes = 3,
                OnTimeNotes = 3
            }
        };

        [Fact]
        public void Tip_LowCoverage_SuggestsSlowingDown()
        {
            var r = Middling();
            r.ScoreBreakdown.NoteCoverage = 0.4f;

            Assert.Equal(PracticeTipGenerator.LowCoverageTip, PracticeTipGenerator.GenerateTip(r));
        }

        [Fact]
        public void Tip_Rushing_WhenEarlyAndNegativeOffset()
        {
            var r = Middling();
            r.TimingStats.AverageOffset = -0.06f;
            r.TimingStats.EarlyNotes = 8;
            r.TimingStats.LateNotes = 1;

            Assert.Equal(PracticeTipGenerator.RushingTip, PracticeTipGenerator.GenerateTip(r));
        }

        [Fact]
        public void Tip_Dragging_WhenLateAndPositiveOffset()
        {
            var r = Middling();
            r.TimingStats.AverageOffset = 0.06f;
            r.TimingStats.LateNotes = 8;
            r.TimingStats.EarlyNotes = 1;

            Assert.Equal(PracticeTipGenerator.DraggingTip, PracticeTipGenerator.GenerateTip(r));
        }

        [Fact]
        public void Tip_InconsistentTiming_OnHighStdDev()
        {
            var r = Middling();
            r.TimingStats.StandardDeviation = 0.12f;

            Assert.Equal(PracticeTipGenerator.InconsistentTip, PracticeTipGenerator.GenerateTip(r));
        }

        [Fact]
        public void Tip_TooManyExtraNotes()
        {
            var r = Middling();
            r.ScoreBreakdown.TotalExpectedNotes = 10;
            r.ScoreBreakdown.ExtraNotes = 8;

            Assert.Equal(PracticeTipGenerator.ExtraNotesTip, PracticeTipGenerator.GenerateTip(r));
        }

        [Fact]
        public void Tip_Excellent_OnHighScore()
        {
            var r = Middling();
            r.OverallScore = 0.93f;

            Assert.Equal(PracticeTipGenerator.ExcellentTip, PracticeTipGenerator.GenerateTip(r));
        }

        [Fact]
        public void Tip_Default_Otherwise()
        {
            Assert.Equal(PracticeTipGenerator.DefaultTip, PracticeTipGenerator.GenerateTip(Middling()));
        }

        [Fact]
        public void Tip_PriorityOrder()
        {
            // Matches rule 1 (low coverage) AND rule 2 (rushing) — rule 1 must win.
            var r = Middling();
            r.ScoreBreakdown.NoteCoverage = 0.3f;
            r.TimingStats.AverageOffset = -0.06f;
            r.TimingStats.EarlyNotes = 8;
            r.TimingStats.LateNotes = 1;

            Assert.Equal(PracticeTipGenerator.LowCoverageTip, PracticeTipGenerator.GenerateTip(r));
        }
    }
}
