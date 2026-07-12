using System.Windows.Media;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.UI.Controls
{
    /// <summary>Shared match-quality colors used by both the piano roll and the fretboard.</summary>
    public static class QualityPalette
    {
        public static Brush ForQuality(MatchQuality quality) => quality switch
        {
            MatchQuality.Perfect => Brushes.Green,
            MatchQuality.Good => Brushes.YellowGreen,
            MatchQuality.Fair => Brushes.Orange,
            MatchQuality.Poor => Brushes.OrangeRed,
            _ => Brushes.Gray
        };

        public static Brush Missed => Brushes.Red;
    }
}
