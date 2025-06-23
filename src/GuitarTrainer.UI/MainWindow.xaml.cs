using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using GuitarTrainer.Application.Services;
using GuitarTrainer.Domain.Models;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.UI.Controls;

namespace GuitarTrainer.UI
{
    public partial class MainWindow : Window
    {
        private readonly PerformanceAnalysisService _analysisService;
        private readonly IAudioAnalyzer _audioAnalyzer;
        private readonly IScoreParser _scoreParser;
        private MusicScore? _currentScore;
        private AnalysisResult? _currentResult;
        private NoteVisualizationControl? _expectedNotesControl;
        private NoteVisualizationControl? _detectedNotesControl;

        public MainWindow(PerformanceAnalysisService analysisService, IAudioAnalyzer audioAnalyzer, IScoreParser scoreParser)
        {
            InitializeComponent();
            _analysisService = analysisService;
            _audioAnalyzer = audioAnalyzer;
            _scoreParser = scoreParser;
            InitializeVisualizations();
        }

        private void InitializeVisualizations()
        {
            _expectedNotesControl = new NoteVisualizationControl();
            ExpectedNotesCanvas.Children.Add(_expectedNotesControl.Canvas);

            _detectedNotesControl = new NoteVisualizationControl();
            DetectedNotesCanvas.Children.Add(_detectedNotesControl.Canvas);
        }

        private void BrowseScoreButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select Music Score",
                Filter = "MIDI Files (*.mid;*.midi)|*.mid;*.midi|All Files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                ScoreFileTextBox.Text = dialog.FileName;
                UpdateAnalyzeButtonState();
            }
        }

        private void BrowseAudioButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select Audio Recording",
                Filter = "Audio Files (*.wav;*.mp3;*.m4a)|*.wav;*.mp3;*.m4a|All Files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                AudioFileTextBox.Text = dialog.FileName;
                UpdateAnalyzeButtonState();
            }
        }

        private void UpdateAnalyzeButtonState()
        {
            AnalyzeButton.IsEnabled = !string.IsNullOrEmpty(ScoreFileTextBox.Text) &&
                                      !string.IsNullOrEmpty(AudioFileTextBox.Text) &&
                                      File.Exists(ScoreFileTextBox.Text) &&
                                      File.Exists(AudioFileTextBox.Text);
        }

        private async void AnalyzeButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Update UI state
                AnalyzeButton.IsEnabled = false;
                ProgressBar.Visibility = Visibility.Visible;
                ProgressBar.IsIndeterminate = true;
                StatusText.Text = "Analyzing performance...";
                ResultsGroup.Visibility = Visibility.Collapsed;

                // Get parameters based on difficulty
                var parameters = GetScoringParameters();

                // Set audio analysis parameters
                _audioAnalyzer.Parameters.NoteThreshold = (float)NoteThresholdSlider.Value;

                // Run analysis
                _currentResult = await Task.Run(() =>
                    _analysisService.AnalyzePerformanceAsync(
                        ScoreFileTextBox.Text,
                        AudioFileTextBox.Text,
                        parameters)
                );

                // Display results
                await DisplayResults(_currentResult.Result);

                StatusText.Text = $"Analysis complete in {_currentResult.Result.ProcessingTime.TotalSeconds:F1} seconds";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error during analysis: {ex.Message}", "Analysis Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
                StatusText.Text = "Analysis failed";
            }
            finally
            {
                AnalyzeButton.IsEnabled = true;
                ProgressBar.Visibility = Visibility.Collapsed;
            }
        }

        private ScoringParameters GetScoringParameters()
        {
            return DifficultyComboBox.SelectedIndex switch
            {
                0 => ScoringParameters.Beginner,
                2 => ScoringParameters.Advanced,
                _ => new ScoringParameters() // Intermediate (default)
            };
        }

        private async Task DisplayResults(AnalysisResult result)
        {
            // Show results summary
            ResultsGroup.Visibility = Visibility.Visible;
            
            // Overall score with color coding
            var scorePercent = (int)(result.OverallScore * 100);
            OverallScoreText.Text = $"{scorePercent}%";
            OverallScoreText.Foreground = GetScoreColor(result.OverallScore);

            // Breakdown
            PitchAccuracyText.Text = $"{result.ScoreBreakdown.PitchAccuracy:P0}";
            TimingAccuracyText.Text = $"{result.ScoreBreakdown.TimingAccuracy:P0}";
            NotesPlayedText.Text = $"{result.ScoreBreakdown.CorrectNotes}/{result.ScoreBreakdown.TotalExpectedNotes}";
            ExtraNotesText.Text = result.ScoreBreakdown.ExtraNotes.ToString();

            // Visualize notes
            if (_currentScore == null)
            {
                _currentScore = await _scoreParser.ParseAsync(ScoreFileTextBox.Text);
            }

            _expectedNotesControl?.DisplayNotes(_currentScore.Notes.Select(n => new DetectedNote
            {
                MidiNote = n.MidiNote,
                StartTime = n.StartTime,
                EndTime = n.EndTime,
                Confidence = 1.0f
            }).ToList());

            _detectedNotesControl?.DisplayNotesWithMatches(result);
        }

        private Brush GetScoreColor(float score)
        {
            if (score >= 0.9) return Brushes.Green;
            if (score >= 0.7) return Brushes.Orange;
            return Brushes.Red;
        }
    }
}