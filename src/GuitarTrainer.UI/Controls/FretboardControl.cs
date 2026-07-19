using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarTrainer.Domain.Models;
using GuitarTrainer.Domain.Services;

namespace GuitarTrainer.UI.Controls
{
    /// <summary>
    /// Renders a guitar fretboard and overlays note positions. Follows the plain-class-
    /// wrapping-a-Canvas idiom of <see cref="NoteVisualizationControl"/>.
    /// </summary>
    public class FretboardControl
    {
        public Canvas Canvas { get; }

        private const double BoardWidth = 1000;
        private const double BoardHeight = 130;
        private const int FretCount = 12;
        private const double DotRadius = 9;

        private static readonly string[] StringLabels = { "E", "B", "G", "D", "A", "E" }; // string 1..6
        private static readonly int[] InlayFrets = { 3, 5, 7, 9 };

        private readonly FretboardGeometry _geometry;
        private readonly Dictionary<Note, Ellipse> _dotByNote = new();

        public FretboardControl()
        {
            Canvas = new Canvas
            {
                Width = BoardWidth,
                Height = BoardHeight,
                Background = Brushes.White,
                ClipToBounds = true
            };
            _geometry = new FretboardGeometry(BoardWidth, BoardHeight, FretCount);
            DrawBoard();
        }

        public void DrawBoard()
        {
            Canvas.Children.Clear();
            _dotByNote.Clear();

            double topY = _geometry.StringY(1);
            double bottomY = _geometry.StringY(6);
            double nutX = _geometry.FretX(0);
            double endX = _geometry.FretX(FretCount);

            // Inlay dots (behind everything else)
            foreach (var f in InlayFrets)
                AddInlay(f, doubleDot: false);
            AddInlay(12, doubleDot: true);

            // Fret lines
            for (int f = 1; f <= FretCount; f++)
            {
                double x = _geometry.FretX(f);
                Canvas.Children.Add(new Line { X1 = x, Y1 = topY, X2 = x, Y2 = bottomY, Stroke = Brushes.Gray, StrokeThickness = 1 });
            }

            // Nut
            Canvas.Children.Add(new Line { X1 = nutX, Y1 = topY, X2 = nutX, Y2 = bottomY, Stroke = Brushes.Black, StrokeThickness = 4 });

            // Strings + labels
            for (int s = 1; s <= 6; s++)
            {
                double y = _geometry.StringY(s);
                Canvas.Children.Add(new Line { X1 = nutX, Y1 = y, X2 = endX, Y2 = y, Stroke = Brushes.Black, StrokeThickness = 1 });

                var label = new TextBlock { Text = StringLabels[s - 1], FontSize = 10, Foreground = Brushes.Black };
                Canvas.SetLeft(label, 4);
                Canvas.SetTop(label, y - 8);
                Canvas.Children.Add(label);
            }
        }

        public void ShowNotes(IEnumerable<Note> notes)
        {
            DrawBoard();
            foreach (var note in PlayableNotes(notes))
                DrawDot(note, Brushes.SteelBlue, Brushes.Black, 1);
        }

        public void ShowResults(AnalysisResult result)
        {
            DrawBoard();

            var quality = new Dictionary<Note, MatchQuality>();
            foreach (var m in result.NoteMatches)
                quality[m.ExpectedNote] = m.Quality;
            var missed = new HashSet<Note>(result.MissedExpectedNotes);

            var notes = result.NoteMatches.Select(m => m.ExpectedNote)
                .Concat(result.MissedExpectedNotes);

            foreach (var note in PlayableNotes(notes))
            {
                if (quality.TryGetValue(note, out var q))
                    DrawDot(note, QualityPalette.ForQuality(q), Brushes.Black, 1);
                else if (missed.Contains(note))
                    DrawDot(note, Brushes.Transparent, QualityPalette.Missed, 2);
                else
                    DrawDot(note, Brushes.Gray, Brushes.Black, 1);
            }
        }

        /// <summary>
        /// Accents the given notes' dots and dims all others (training mode's
        /// current beat). An empty collection restores the neutral look.
        /// </summary>
        public void HighlightNotes(ICollection<Note> notes)
        {
            foreach (var kv in _dotByNote)
            {
                bool current = notes.Contains(kv.Key);
                kv.Value.Stroke = current ? Brushes.OrangeRed : Brushes.Black;
                kv.Value.StrokeThickness = current ? 3.5 : 1;
                kv.Value.Opacity = current || notes.Count == 0 ? 1.0 : 0.35;
            }
        }

        public void HighlightAtTime(float t)
        {
            foreach (var kv in _dotByNote)
            {
                bool sounding = t >= kv.Key.StartTime && t < kv.Key.EndTime;
                kv.Value.Stroke = sounding ? Brushes.DeepSkyBlue : Brushes.Black;
                kv.Value.StrokeThickness = sounding ? 3 : 1;
            }
        }

        public void Clear() => DrawBoard();

        private static IEnumerable<Note> PlayableNotes(IEnumerable<Note> notes) =>
            notes.Where(n => n.StringNumber >= 1 && n.FretNumber >= 0);

        private void AddInlay(int fret, bool doubleDot)
        {
            double x = (_geometry.FretX(fret - 1) + _geometry.FretX(fret)) / 2.0;
            double midY = (_geometry.StringY(1) + _geometry.StringY(6)) / 2.0;

            if (!doubleDot)
            {
                AddInlayDot(x, midY);
            }
            else
            {
                double q = (_geometry.StringY(6) - _geometry.StringY(1)) / 4.0;
                AddInlayDot(x, midY - q);
                AddInlayDot(x, midY + q);
            }
        }

        private void AddInlayDot(double x, double y)
        {
            var dot = new Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(225, 225, 225)) };
            Canvas.SetLeft(dot, x - 4);
            Canvas.SetTop(dot, y - 4);
            Canvas.SetZIndex(dot, -1);
            Canvas.Children.Add(dot);
        }

        private void DrawDot(Note note, Brush fill, Brush stroke, double strokeThickness)
        {
            var (x, y) = _geometry.NotePosition(note.StringNumber, note.FretNumber);

            var dot = new Ellipse
            {
                Width = DotRadius * 2,
                Height = DotRadius * 2,
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = strokeThickness
            };
            Canvas.SetLeft(dot, x - DotRadius);
            Canvas.SetTop(dot, y - DotRadius);
            Canvas.SetZIndex(dot, 1);
            Canvas.Children.Add(dot);

            var label = new TextBlock
            {
                Text = note.NoteName,
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = ReferenceEquals(fill, Brushes.Transparent) ? Brushes.Black : Brushes.White
            };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(label, x - label.DesiredSize.Width / 2);
            Canvas.SetTop(label, y - label.DesiredSize.Height / 2);
            Canvas.SetZIndex(label, 2);
            Canvas.Children.Add(label);

            _dotByNote[note] = dot;
        }
    }
}
