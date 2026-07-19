using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Services
{
    /// <summary>
    /// Turns an <see cref="AnalysisResult"/> into a single actionable practice tip.
    /// Rules are evaluated in priority order — the first match wins.
    /// </summary>
    public static class PracticeTipGenerator
    {
        public const string LowCoverageTip = "Many notes were missed — slow the tempo down and focus on hitting every note.";
        public const string RushingTip = "You're rushing — most notes land early. Practice with the click and let the beat come to you.";
        public const string DraggingTip = "You're dragging — most notes land late. Anticipate the beat slightly.";
        public const string InconsistentTip = "Your timing is inconsistent — try practicing at a slower tempo until the rhythm is even.";
        public const string ExtraNotesTip = "Lots of extra notes detected — mute unused strings and play cleanly.";
        public const string ExcellentTip = "Excellent! Try a harder exercise or a faster tempo.";
        public const string DefaultTip = "Good work — keep repeating this exercise to push the score up.";

        public static string GenerateTip(AnalysisResult result)
        {
            var breakdown = result.ScoreBreakdown;
            var timing = result.TimingStats;

            if (breakdown.NoteCoverage < 0.5f)
                return LowCoverageTip;

            if (timing.AverageOffset < -0.04f && timing.EarlyNotes > timing.LateNotes)
                return RushingTip;

            if (timing.AverageOffset > 0.04f && timing.LateNotes > timing.EarlyNotes)
                return DraggingTip;

            if (timing.StandardDeviation > 0.08f)
                return InconsistentTip;

            if (breakdown.ExtraNotes > breakdown.TotalExpectedNotes / 2.0f)
                return ExtraNotesTip;

            if (result.OverallScore >= 0.9f)
                return ExcellentTip;

            return DefaultTip;
        }
    }
}
