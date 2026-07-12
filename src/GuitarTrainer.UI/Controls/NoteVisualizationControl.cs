using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.UI.Controls
{
    public class NoteVisualizationControl
    {
        public Canvas Canvas { get; }
        private readonly int _pixelsPerSecond = 100;
        private readonly double _noteHeight = 150;
        private readonly double _margin = 20;
        private readonly Dictionary<int, Color> _noteColors;

        public NoteVisualizationControl()
        {
            Canvas = new Canvas
            {
                Height = 200,
                ClipToBounds = true
            };

            // Initialize note colors (cycling through 12 colors for 12 notes)
            _noteColors = new Dictionary<int, Color>();
            var hueStep = 360.0 / 12;
            for (int i = 0; i < 12; i++)
            {
                var hue = i * hueStep;
                _noteColors[i] = HsvToRgb(hue, 0.7, 0.8);
            }
        }

        /// <summary>Maps a time in seconds to a canvas x coordinate (shared by notes, grid, and playhead).</summary>
        public double TimeToX(float time) => _margin + time * _pixelsPerSecond;

        public void DisplayNotes(List<DetectedNote> notes)
        {
            Canvas.Children.Clear();

            if (!notes.Any()) return;

            // Calculate canvas width based on duration
            var maxTime = notes.Max(n => n.EndTime);
            Canvas.Width = Math.Max(800, maxTime * _pixelsPerSecond + 2 * _margin);

            // Draw time grid
            DrawTimeGrid(maxTime);

            // Draw piano roll background
            DrawPianoRollBackground();

            // Find note range
            var minNote = notes.Min(n => n.MidiNote);
            var maxNote = notes.Max(n => n.MidiNote);
            var noteRange = Math.Max(12, maxNote - minNote + 1);

            // Draw notes
            foreach (var note in notes)
            {
                DrawNote(note, minNote, noteRange);
            }

            // Draw note labels
            DrawNoteLabels(minNote, maxNote);
        }

        public void DisplayNotesWithMatches(AnalysisResult result)
        {
            Canvas.Children.Clear();

            var allNotes = result.NoteMatches.Select(m => m.DetectedNote)
                .Concat(result.UnmatchedDetectedNotes)
                .OrderBy(n => n.StartTime)
                .ToList();

            if (!allNotes.Any()) return;

            // Calculate canvas width based on duration
            var maxTime = allNotes.Max(n => n.EndTime);
            Canvas.Width = Math.Max(800, maxTime * _pixelsPerSecond + 2 * _margin);

            // Draw time grid
            DrawTimeGrid(maxTime);

            // Draw piano roll background
            DrawPianoRollBackground();

            // Find note range
            var minNote = allNotes.Min(n => n.MidiNote);
            var maxNote = allNotes.Max(n => n.MidiNote);
            var noteRange = Math.Max(12, maxNote - minNote + 1);

            // Draw matched notes with quality indicators
            foreach (var match in result.NoteMatches)
            {
                DrawNoteWithQuality(match.DetectedNote, match.Quality, minNote, noteRange);
            }

            // Draw unmatched notes in red
            foreach (var note in result.UnmatchedDetectedNotes)
            {
                DrawNote(note, minNote, noteRange, Brushes.Red);
            }

            // Draw note labels
            DrawNoteLabels(minNote, maxNote);
        }

        private void DrawTimeGrid(double maxTime)
        {
            // Draw vertical lines every second
            for (double time = 0; time <= maxTime; time += 1.0)
            {
                var x = TimeToX((float)time);
                
                var line = new Line
                {
                    X1 = x,
                    Y1 = 0,
                    X2 = x,
                    Y2 = Canvas.Height,
                    Stroke = Brushes.LightGray,
                    StrokeThickness = time % 5 == 0 ? 2 : 1,
                    StrokeDashArray = time % 5 == 0 ? null : new DoubleCollection { 2, 2 }
                };
                Canvas.Children.Add(line);

                // Add time label
                var label = new TextBlock
                {
                    Text = $"{time:0}s",
                    FontSize = 10,
                    Foreground = Brushes.Gray
                };
                Canvas.SetLeft(label, x - 10);
                Canvas.SetTop(label, Canvas.Height - 15);
                Canvas.Children.Add(label);
            }
        }

        private void DrawPianoRollBackground()
        {
            // Draw horizontal lines for each semitone
            var lineHeight = _noteHeight / 88; // Assuming full piano range for consistency
            
            for (int i = 0; i < 88; i++)
            {
                var y = _margin + i * lineHeight;
                
                // Check if this is a black key (sharp/flat)
                int noteInOctave = (87 - i) % 12;
                bool isBlackKey = noteInOctave == 1 || noteInOctave == 3 || 
                                  noteInOctave == 6 || noteInOctave == 8 || noteInOctave == 10;
                
                if (isBlackKey)
                {
                    var rect = new Rectangle
                    {
                        Width = Canvas.Width,
                        Height = lineHeight,
                        Fill = new SolidColorBrush(Color.FromRgb(245, 245, 245))
                    };
                    Canvas.SetLeft(rect, 0);
                    Canvas.SetTop(rect, y);
                    Canvas.Children.Add(rect);
                }
            }
        }

        private void DrawNote(DetectedNote note, int minNote, int noteRange, Brush? overrideBrush = null)
        {
            var x = TimeToX(note.StartTime);
            var width = Math.Max(3, (note.EndTime - note.StartTime) * _pixelsPerSecond);
            var notePosition = (double)(note.MidiNote - minNote) / noteRange;
            var y = _margin + (1 - notePosition) * _noteHeight;
            var height = _noteHeight / noteRange * 0.8;

            // Get color based on note
            var noteColor = _noteColors[note.MidiNote % 12];
            var brush = overrideBrush ?? new SolidColorBrush(noteColor);

            var rect = new Rectangle
            {
                Width = width,
                Height = height,
                Fill = brush,
                Stroke = Brushes.Black,
                StrokeThickness = 1,
                RadiusX = 2,
                RadiusY = 2
            };

            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, y - height / 2);
            Canvas.Children.Add(rect);

            // Add note name on the rectangle if it's wide enough
            if (width > 30)
            {
                var noteText = new TextBlock
                {
                    Text = note.NoteName,
                    FontSize = 10,
                    Foreground = Brushes.White,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                
                // Measure the text to center it properly
                noteText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var textWidth = noteText.DesiredSize.Width;
                var textHeight = noteText.DesiredSize.Height;
                
                // Add a semi-transparent background for better readability
                var textBackground = new Rectangle
                {
                    Width = textWidth + 4,
                    Height = textHeight + 2,
                    Fill = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    RadiusX = 2,
                    RadiusY = 2
                };
                
                // Center the text and background in the note rectangle
                var textX = x + (width - textWidth) / 2;
                var textY = y - textHeight / 2;
                
                Canvas.SetLeft(textBackground, textX - 2);
                Canvas.SetTop(textBackground, textY - 1);
                Canvas.Children.Add(textBackground);
                
                Canvas.SetLeft(noteText, textX);
                Canvas.SetTop(noteText, textY);
                Canvas.SetZIndex(noteText, 1); // Ensure text is above background
                Canvas.Children.Add(noteText);
            }
        }

        private void DrawNoteWithQuality(DetectedNote note, MatchQuality quality, int minNote, int noteRange)
        {
            var brush = quality switch
            {
                MatchQuality.Perfect => Brushes.Green,
                MatchQuality.Good => Brushes.YellowGreen,
                MatchQuality.Fair => Brushes.Orange,
                MatchQuality.Poor => Brushes.OrangeRed,
                _ => Brushes.Gray
            };

            DrawNote(note, minNote, noteRange, brush);
        }

        private void DrawNoteLabels(int minNote, int maxNote)
        {
            var noteRange = maxNote - minNote + 1;
            
            for (int note = minNote; note <= maxNote; note++)
            {
                var notePosition = (double)(note - minNote) / noteRange;
                var y = _margin + (1 - notePosition) * _noteHeight;
                
                var label = new TextBlock
                {
                    Text = GetNoteName(note),
                    FontSize = 10,
                    Foreground = Brushes.Black
                };
                
                Canvas.SetLeft(label, 2);
                Canvas.SetTop(label, y - 6);
                Canvas.Children.Add(label);
            }
        }

        private string GetNoteName(int midiNote)
        {
            string[] noteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            int octave = (midiNote / 12) - 1;
            int noteIndex = midiNote % 12;
            return $"{noteNames[noteIndex]}{octave}";
        }

        private Color HsvToRgb(double hue, double saturation, double value)
        {
            int hi = Convert.ToInt32(Math.Floor(hue / 60)) % 6;
            double f = hue / 60 - Math.Floor(hue / 60);

            value = value * 255;
            byte v = Convert.ToByte(value);
            byte p = Convert.ToByte(value * (1 - saturation));
            byte q = Convert.ToByte(value * (1 - f * saturation));
            byte t = Convert.ToByte(value * (1 - (1 - f) * saturation));

            return hi switch
            {
                0 => Color.FromRgb(v, t, p),
                1 => Color.FromRgb(q, v, p),
                2 => Color.FromRgb(p, v, t),
                3 => Color.FromRgb(p, q, v),
                4 => Color.FromRgb(t, p, v),
                _ => Color.FromRgb(v, p, q),
            };
        }
    }
}