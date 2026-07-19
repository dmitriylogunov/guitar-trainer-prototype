using System.Windows.Media;

namespace GuitarTrainer.UI.Controls
{
    /// <summary>One expected note in the per-note results list.</summary>
    public class NoteResultRow
    {
        public string NoteName { get; set; } = "";
        public string ExpectedTime { get; set; } = "";
        public string Result { get; set; } = "";
        public string OffsetMs { get; set; } = "";
        public Brush RowBrush { get; set; } = Brushes.Black;
    }

    /// <summary>One detected note that matched nothing in the score.</summary>
    public class ExtraNoteRow
    {
        public string NoteName { get; set; } = "";
        public string Time { get; set; } = "";
    }
}
