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
using GuitarTrainer.Infrastructure.FileIO;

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
            try
            {
                InitializeComponent();
                _analysisService = analysisService;
                _audioAnalyzer = audioAnalyzer;
                _scoreParser = scoreParser;
                InitializeVisualizations();
                
                // Hook up debug logging for BasicPitchAudioAnalyzer
                if (_audioAnalyzer is GuitarTrainer.Infrastructure.BasicPitch.BasicPitchAudioAnalyzer basicPitchAnalyzer)
                {
                    basicPitchAnalyzer.DebugLog = (message) => LogDebug(message);
                    LogDebug("Debug logging initialized for BasicPitchAudioAnalyzer");
                }
                
                // Add event handlers to track window lifecycle
                this.Loaded += (s, e) => System.Diagnostics.Debug.WriteLine("MainWindow Loaded");
                this.Closing += (s, e) => System.Diagnostics.Debug.WriteLine($"MainWindow Closing: Cancel={e.Cancel}");
                this.Closed += (s, e) => System.Diagnostics.Debug.WriteLine("MainWindow Closed");
            }
            catch (Exception ex)
            {
                var errorMessage = $"Error initializing MainWindow:\n{ex.GetType().Name}: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
                LogError(errorMessage);
                throw;
            }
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
            var compositeParser = _scoreParser as CompositeScoreParser;
            var filter = compositeParser?.GetSupportedFormatsFilter() ?? "MIDI Files (*.mid;*.midi)|*.mid;*.midi|All Files (*.*)|*.*";
            
            var dialog = new OpenFileDialog
            {
                Title = "Select Music Score",
                Filter = filter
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
                _currentResult = await _analysisService.AnalyzePerformanceAsync(
                    ScoreFileTextBox.Text,
                    AudioFileTextBox.Text,
                    parameters);

                // Display results
                await DisplayResults(_currentResult);

                StatusText.Text = $"Analysis complete in {_currentResult.ProcessingTime.TotalSeconds:F1} seconds";
            }
            catch (Exception ex)
            {
                var errorMessage = $"Analysis Error:\n{ex.GetType().Name}: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
                LogError(errorMessage);
                StatusText.Text = "Analysis failed - see error log";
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

        public void LogError(string message)
        {
            Dispatcher.Invoke(() =>
            {
                ErrorLogExpander.Visibility = Visibility.Visible;
                ErrorLogExpander.IsExpanded = true;
                
                var timestamp = DateTime.Now.ToString("HH:mm:ss");
                var logEntry = $"[{timestamp}] ERROR: {message}\n\n";
                
                ErrorLogTextBox.AppendText(logEntry);
                ErrorLogTextBox.ScrollToEnd();
            });
        }
        
        public void LogDebug(string message)
        {
            Dispatcher.Invoke(() =>
            {
                // Check if the checkbox exists and is checked, or show debug by default
                bool showDebug = true;
                if (DebugCheckBox != null)
                {
                    showDebug = DebugCheckBox.IsChecked == true;
                }
                
                if (showDebug)
                {
                    ErrorLogExpander.Visibility = Visibility.Visible;
                    
                    var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                    var logEntry = $"[{timestamp}] DEBUG: {message}\n";
                    
                    ErrorLogTextBox.AppendText(logEntry);
                    ErrorLogTextBox.ScrollToEnd();
                }
            });
        }

        private void CopyErrorLogButton_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(ErrorLogTextBox.Text))
            {
                Clipboard.SetText(ErrorLogTextBox.Text);
                StatusText.Text = "Error log copied to clipboard";
            }
        }

        private void ClearErrorLogButton_Click(object sender, RoutedEventArgs e)
        {
            ErrorLogTextBox.Clear();
            ErrorLogExpander.Visibility = Visibility.Collapsed;
            StatusText.Text = "Error log cleared";
        }

        private void GenerateScale_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    Title = "Save C Major Scale MIDI",
                    Filter = "MIDI Files (*.mid)|*.mid",
                    FileName = "C_Major_Scale.mid"
                };

                if (dialog.ShowDialog() == true)
                {
                    TestMidiGenerator.GenerateScaleExercise(dialog.FileName);
                    ScoreFileTextBox.Text = dialog.FileName;
                    UpdateAnalyzeButtonState();
                    StatusText.Text = "Generated C Major Scale exercise";
                }
            }
            catch (Exception ex)
            {
                LogError($"Failed to generate scale: {ex.Message}");
            }
        }

        private void GenerateChords_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    Title = "Save Chord Progression MIDI",
                    Filter = "MIDI Files (*.mid)|*.mid",
                    FileName = "Chord_Progression.mid"
                };

                if (dialog.ShowDialog() == true)
                {
                    TestMidiGenerator.GenerateChordProgression(dialog.FileName);
                    ScoreFileTextBox.Text = dialog.FileName;
                    UpdateAnalyzeButtonState();
                    StatusText.Text = "Generated chord progression exercise";
                }
            }
            catch (Exception ex)
            {
                LogError($"Failed to generate chords: {ex.Message}");
            }
        }

        private void GenerateMelody_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    Title = "Save Twinkle Twinkle MIDI",
                    Filter = "MIDI Files (*.mid)|*.mid",
                    FileName = "Twinkle_Twinkle.mid"
                };

                if (dialog.ShowDialog() == true)
                {
                    TestMidiGenerator.GenerateSimpleMelody(dialog.FileName, "Twinkle Twinkle Little Star");
                    ScoreFileTextBox.Text = dialog.FileName;
                    UpdateAnalyzeButtonState();
                    StatusText.Text = "Generated Twinkle Twinkle Little Star";
                }
            }
            catch (Exception ex)
            {
                LogError($"Failed to generate melody: {ex.Message}");
            }
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Application.Current.Shutdown();
        }

        private void SetupModel_Click(object sender, RoutedEventArgs e)
        {
            var modelPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "BasicPitch",
                "saved_models",
                "icassp_2022",
                "nmp.onnx"
            );
            
            var modelDir = Path.GetDirectoryName(modelPath);
            var message = $"Basic Pitch Model Status\n\n" +
                          $"The Basic Pitch ONNX model is included with this application.\n\n" +
                          $"Model location:\n{modelPath}\n\n" +
                          $"Model status: {(File.Exists(modelPath) ? "✓ Ready" : "✗ Missing - Please reinstall the application")}\n\n" +
                          $"If the model is missing, please reinstall the application\n" +
                          $"or report an issue.";
            
            MessageBox.Show(message, "Basic Pitch Model Status", MessageBoxButton.OK, MessageBoxImage.Information);
            
            // Open the directory if it exists
            if (Directory.Exists(modelDir))
            {
                System.Diagnostics.Process.Start("explorer.exe", modelDir);
            }
        }

        private void About_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(
                "Guitar Trainer Prototype\n\n" +
                "A guitar training application that analyzes your performance\n" +
                "against sheet music using Spotify's Basic Pitch model.\n\n" +
                "Created as a prototype for guitar learning and scoring.\n\n" +
                "Note detection powered by Basic Pitch:\n" +
                "https://github.com/spotify/basic-pitch",
                "About Guitar Trainer",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}