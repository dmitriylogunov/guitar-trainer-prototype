using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using GuitarTrainer.Application.Services;
using GuitarTrainer.Domain.Models;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Services;
using GuitarTrainer.UI.Controls;
using GuitarTrainer.Infrastructure.FileIO;

namespace GuitarTrainer.UI
{
    public partial class MainWindow : Window
    {
        private readonly PerformanceAnalysisService _analysisService;
        private readonly IAudioAnalyzer _audioAnalyzer;
        private readonly IScoreParser _scoreParser;
        private readonly PracticeSessionService _practiceService;
        private readonly IExerciseProvider _exerciseProvider;
        private readonly IAudioRecorder _audioRecorder;
        private readonly FretboardMapper _fretboardMapper;
        private readonly ISettingsService _settingsService;
        private readonly RealtimePitchMonitor _pitchMonitor;
        private readonly TrainingSessionService _trainingService;
        private PracticeState _practiceState = PracticeState.Idle;
        private MusicScore? _currentScore;
        private AnalysisResult? _currentResult;
        private NoteVisualizationControl? _expectedNotesControl;
        private NoteVisualizationControl? _detectedNotesControl;
        private FretboardControl? _fretboardControl;
        private CancellationTokenSource? _practiceCts;
        private System.Windows.Shapes.Line? _playheadLine;
        private DispatcherTimer? _playheadTimer;
        private readonly Stopwatch _playheadStopwatch = new();

        private const int WrongNoteFlashMs = 300;
        private MusicScore? _trainingScore;
        private bool _isTraining;
        private DispatcherTimer? _trainingFlashTimer;
        private System.Windows.Shapes.Rectangle? _trainingBeatRect;

        public MainWindow(PerformanceAnalysisService analysisService, IAudioAnalyzer audioAnalyzer, IScoreParser scoreParser,
            PracticeSessionService practiceService, IExerciseProvider exerciseProvider, IAudioRecorder audioRecorder,
            FretboardMapper fretboardMapper, ISettingsService settingsService,
            RealtimePitchMonitor pitchMonitor, TrainingSessionService trainingService)
        {
            try
            {
                InitializeComponent();
                _analysisService = analysisService;
                _audioAnalyzer = audioAnalyzer;
                _scoreParser = scoreParser;
                _practiceService = practiceService;
                _exerciseProvider = exerciseProvider;
                _audioRecorder = audioRecorder;
                _fretboardMapper = fretboardMapper;
                _settingsService = settingsService;
                _pitchMonitor = pitchMonitor;
                _trainingService = trainingService;
                InitializeVisualizations();
                InitializePractice();
                InitializeTraining();
                ApplySettings();

                // Hook up debug logging for BasicPitchAudioAnalyzer
                if (_audioAnalyzer is GuitarTrainer.Infrastructure.BasicPitch.BasicPitchAudioAnalyzer basicPitchAnalyzer)
                {
                    basicPitchAnalyzer.DebugLog = (message) => LogDebug(message);
                    LogDebug("Debug logging initialized for BasicPitchAudioAnalyzer");
                }
                
                // Add event handlers to track window lifecycle
                this.Loaded += (s, e) => System.Diagnostics.Debug.WriteLine("MainWindow Loaded");
                this.Closing += (s, e) => System.Diagnostics.Debug.WriteLine($"MainWindow Closing: Cancel={e.Cancel}");
                this.Closing += (s, e) => _practiceCts?.Cancel(); // don't leave the mic open on close
                this.Closing += (s, e) => _trainingService.Stop(); // ditto for a training run
                this.Closing += (s, e) => CaptureAndSaveSettings();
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

            _fretboardControl = new FretboardControl();
            FretboardCanvas.Children.Add(_fretboardControl.Canvas);
        }

        private void InitializePractice()
        {
            ExerciseComboBox.ItemsSource = _exerciseProvider.GetAll();

            try
            {
                InputDeviceComboBox.ItemsSource = _audioRecorder.GetInputDevices();
                if (InputDeviceComboBox.Items.Count > 0)
                    InputDeviceComboBox.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                LogError($"Failed to enumerate input devices: {ex.Message}");
            }

            _audioRecorder.LevelChanged += (_, level) =>
                Dispatcher.BeginInvoke(new Action(() => LevelMeter.Value = level));

            _pitchMonitor.PitchDetected += (_, frame) =>
                Dispatcher.BeginInvoke(new Action(() => ShowLivePitch(frame)));

            _practiceService.StateChanged += (_, state) =>
                Dispatcher.BeginInvoke(new Action(() => OnPracticeStateChanged(state)));

            _practiceService.Failed += (_, message) =>
                Dispatcher.BeginInvoke(new Action(() => LogError($"Practice take failed: {message}")));

            _playheadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            _playheadTimer.Tick += (_, _) => UpdatePlayhead();
        }

        private void InitializeTraining()
        {
            _trainingService.BeatChanged += (_, index) =>
                Dispatcher.BeginInvoke(new Action(() => OnTrainingBeatChanged(index)));

            _trainingService.NoteResult += (_, result) =>
                Dispatcher.BeginInvoke(new Action(() => OnTrainingNoteResult(result)));

            _trainingService.Completed += (_, _) =>
                Dispatcher.BeginInvoke(new Action(OnTrainingCompleted));

            _trainingFlashTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(WrongNoteFlashMs) };
            _trainingFlashTimer.Tick += (_, _) =>
            {
                _trainingFlashTimer.Stop();
                LivePitchNoteText.Background = null;
            };
        }

        /// <summary>Restores the persisted user choices onto the controls at startup.</summary>
        private void ApplySettings()
        {
            var s = _settingsService.Current;

            // Devices are stored by name — the saved one may be gone, in which case
            // whatever InitializePractice already selected stays.
            if (!string.IsNullOrEmpty(s.InputDeviceName))
            {
                var device = InputDeviceComboBox.Items.OfType<AudioInputDevice>()
                    .FirstOrDefault(d => d.Name == s.InputDeviceName);
                if (device != null)
                    InputDeviceComboBox.SelectedItem = device;
            }

            if (!string.IsNullOrEmpty(s.LastExerciseId))
            {
                var exercise = ExerciseComboBox.Items.OfType<Exercise>()
                    .FirstOrDefault(x => x.Id == s.LastExerciseId);
                if (exercise != null)
                    ExerciseComboBox.SelectedItem = exercise;
            }

            NoteThresholdSlider.Value = s.NoteThreshold;
            ClickDuringTakeCheckBox.IsChecked = s.ClickDuringTake;

            var difficultyIndex = DifficultyComboBox.Items.OfType<ComboBoxItem>()
                .ToList()
                .FindIndex(i => (i.Content as string) == s.Difficulty);
            if (difficultyIndex >= 0)
                DifficultyComboBox.SelectedIndex = difficultyIndex;

            SetDebugLogVisible(s.ShowDebugLog);
        }

        /// <summary>Reads the current control state back into settings and persists it.</summary>
        private void CaptureAndSaveSettings()
        {
            var s = _settingsService.Current;

            s.InputDeviceName = (InputDeviceComboBox.SelectedItem as AudioInputDevice)?.Name;
            s.LastExerciseId = (ExerciseComboBox.SelectedItem as Exercise)?.Id;
            s.NoteThreshold = NoteThresholdSlider.Value;
            s.ClickDuringTake = ClickDuringTakeCheckBox.IsChecked == true;
            s.Difficulty = (DifficultyComboBox.SelectedItem as ComboBoxItem)?.Content as string ?? s.Difficulty;
            s.ShowDebugLog = ShowDebugLogMenuItem.IsChecked;

            try
            {
                _settingsService.Save();
            }
            catch (Exception ex)
            {
                // A failure to persist preferences must never block shutdown.
                System.Diagnostics.Debug.WriteLine($"Failed to save settings: {ex.Message}");
            }
        }

        private void SetDebugLogVisible(bool visible)
        {
            ShowDebugLogMenuItem.IsChecked = visible;
            ErrorLogExpander.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowDebugLogMenuItem_Click(object sender, RoutedEventArgs e)
        {
            SetDebugLogVisible(ShowDebugLogMenuItem.IsChecked);
        }

        private void ExerciseComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ExerciseComboBox.SelectedItem is not Exercise exercise)
                return;

            _fretboardMapper.AssignPositions(exercise.Score.Notes);
            _trainingScore = exercise.Score;

            // Same call path the file-based flow uses to render expected notes.
            _expectedNotesControl?.DisplayNotes(exercise.Score.Notes.Select(n => new DetectedNote
            {
                MidiNote = n.MidiNote,
                StartTime = n.StartTime,
                EndTime = n.EndTime,
                Confidence = 1.0f
            }).ToList());
            _detectedNotesControl?.DisplayNotes(new List<DetectedNote>());
            _fretboardControl?.ShowNotes(exercise.Score.Notes);
            ResultsGroup.Visibility = Visibility.Collapsed;

            UpdatePracticeControls(_practiceService.State);
            StatusText.Text = $"Selected exercise: {exercise.Name}";
        }

        private void InputDeviceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdatePracticeControls(_practiceService.State);
        }

        private async void RecordButton_Click(object sender, RoutedEventArgs e)
        {
            if (_practiceService.State is PracticeState.CountIn or PracticeState.Recording)
            {
                _practiceService.RequestStop();
                return;
            }

            if (ExerciseComboBox.SelectedItem is not Exercise exercise ||
                InputDeviceComboBox.SelectedItem is not AudioInputDevice device)
                return;

            var parameters = GetScoringParameters();
            _audioAnalyzer.Parameters.NoteThreshold = (float)NoteThresholdSlider.Value;
            bool clickDuringTake = ClickDuringTakeCheckBox.IsChecked == true;

            _practiceCts?.Dispose();
            _practiceCts = new CancellationTokenSource();
            var ct = _practiceCts.Token;

            try
            {
                LogDebug($"=== Starting practice take: {exercise.Name} (device {device.DeviceNumber}) ===");
                var result = await Task.Run(
                    () => _practiceService.RunAsync(exercise.Score, device.DeviceNumber, clickDuringTake, parameters, ct));

                if (result != null)
                {
                    ShowResults(result, exercise.Score);
                    StatusText.Text = $"Practice complete in {result.ProcessingTime.TotalSeconds:F1} seconds";
                }
            }
            catch (Exception ex)
            {
                LogError($"Practice error:\n{ex.GetType().Name}: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}");
                StatusText.Text = "Practice failed - see error log";
            }
        }

        /// <summary>Updates the live pitch row; a null frame means the pitch was lost.</summary>
        private void ShowLivePitch(PitchFrame? frame)
        {
            // A window in flight when the take ends can arrive after the state
            // change — don't let it repopulate a cleared display.
            if (frame == null || (_practiceState != PracticeState.Recording && !_isTraining))
            {
                LivePitchNoteText.Text = "--";
                LivePitchCentsBar.Value = 0;
                LivePitchCentsText.Text = string.Empty;
                return;
            }

            LivePitchNoteText.Text = frame.NoteName;
            LivePitchCentsBar.Value = Math.Clamp(frame.CentsOffset, -50, 50);
            LivePitchCentsText.Text = $"{frame.CentsOffset:+0;-0;0} c";
        }

        private void OnPracticeStateChanged(PracticeState state)
        {
            _practiceState = state;
            if (state != PracticeState.Recording)
            {
                ShowLivePitch(null);
            }

            switch (state)
            {
                case PracticeState.CountIn:
                    StatusText.Text = "Count-in…";
                    break;
                case PracticeState.Recording:
                    StatusText.Text = "Recording… play now!";
                    _playheadStopwatch.Restart();
                    ShowPlayhead();
                    UpdatePlayhead();
                    _playheadTimer?.Start();
                    break;
                case PracticeState.Analyzing:
                    StatusText.Text = "Analyzing…";
                    _playheadTimer?.Stop();
                    break;
                case PracticeState.Completed:
                case PracticeState.Cancelled:
                case PracticeState.Error:
                    _playheadTimer?.Stop();
                    if (_playheadLine != null)
                        _playheadLine.Visibility = Visibility.Collapsed;
                    if (state == PracticeState.Cancelled)
                        StatusText.Text = "Practice take cancelled";
                    else if (state == PracticeState.Error)
                        StatusText.Text = "Practice failed - see error log";
                    break;
            }

            UpdatePracticeControls(state);
        }

        private void UpdatePracticeControls(PracticeState state)
        {
            bool running = state is PracticeState.CountIn or PracticeState.Recording or PracticeState.Analyzing;
            ExerciseComboBox.IsEnabled = !running && !_isTraining;
            InputDeviceComboBox.IsEnabled = !running && !_isTraining;
            ClickDuringTakeCheckBox.IsEnabled = !running && !_isTraining;

            if (state is PracticeState.CountIn or PracticeState.Recording)
            {
                RecordButton.Content = "Stop";
                RecordButton.IsEnabled = true;
            }
            else
            {
                RecordButton.Content = "Record";
                RecordButton.IsEnabled = !running && !_isTraining && CanStartPractice();
            }

            UpdateTrainingControls(running);
        }

        /// <summary>Training and practice are mutually exclusive; the button also
        /// needs a loaded score and an input device.</summary>
        private void UpdateTrainingControls(bool practiceRunning)
        {
            TrainingButton.Content = _isTraining ? "Stop Training" : "Training";
            TrainingButton.IsEnabled = _isTraining ||
                (!practiceRunning && _trainingScore != null &&
                 InputDeviceComboBox.SelectedItem is AudioInputDevice);
        }

        private bool CanStartPractice() =>
            ExerciseComboBox.SelectedItem is Exercise && InputDeviceComboBox.SelectedItem is AudioInputDevice;

        private void TrainingButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isTraining)
            {
                StopTraining("Training stopped");
                return;
            }

            if (_trainingScore == null || InputDeviceComboBox.SelectedItem is not AudioInputDevice device)
                return;

            try
            {
                _fretboardMapper.AssignPositions(_trainingScore.Notes);
                _trainingService.Start(_trainingScore, device.DeviceNumber);
            }
            catch (Exception ex)
            {
                LogError($"Failed to start training: {ex.Message}");
                return;
            }

            if (!_trainingService.IsRunning)
                return; // empty score — nothing to step through

            _isTraining = true;
            StatusText.Text = "Training — play the highlighted note";
            UpdatePracticeControls(_practiceService.State);
        }

        private void StopTraining(string status)
        {
            _trainingService.Stop();
            _isTraining = false;
            ClearTrainingHighlights();
            ShowLivePitch(null);
            StatusText.Text = status;
            UpdatePracticeControls(_practiceService.State);
        }

        private void OnTrainingBeatChanged(int index)
        {
            var beats = _trainingService.Beats;
            if (index < 0 || index >= beats.Count)
                return;

            var beat = beats[index];
            _fretboardControl?.HighlightNotes(beat.Notes);
            HighlightBeatInScore(beat);

            var names = string.Join(" + ", beat.Notes.Select(n => n.NoteName));
            StatusText.Text = $"Training — beat {index + 1}/{beats.Count}: play {names}";
        }

        /// <summary>Marks the current beat's time span in the expected-notes view.</summary>
        private void HighlightBeatInScore(TrainingBeat beat)
        {
            if (_expectedNotesControl == null)
                return;

            if (_trainingBeatRect == null)
            {
                _trainingBeatRect = new System.Windows.Shapes.Rectangle
                {
                    Fill = new SolidColorBrush(Color.FromArgb(70, 255, 165, 0)),
                    IsHitTestVisible = false
                };
                // Overlay on the outer canvas, like the playhead, so DisplayNotes
                // never clears it away.
                Panel.SetZIndex(_trainingBeatRect, 9);
                ExpectedNotesCanvas.Children.Add(_trainingBeatRect);
            }

            double x1 = _expectedNotesControl.TimeToX(beat.StartTime);
            double x2 = _expectedNotesControl.TimeToX(beat.Notes.Max(n => n.EndTime));
            _trainingBeatRect.Width = Math.Max(8, x2 - x1);
            _trainingBeatRect.Height = ExpectedNotesCanvas.Height;
            Canvas.SetLeft(_trainingBeatRect, x1);
            Canvas.SetTop(_trainingBeatRect, 0);
            _trainingBeatRect.Visibility = Visibility.Visible;
        }

        private void OnTrainingNoteResult(TrainingNoteEventArgs result)
        {
            if (result.IsCorrect)
                return;

            // Brief red flash; progress is never reset, the session just keeps waiting.
            LivePitchNoteText.Background = Brushes.Red;
            _trainingFlashTimer?.Stop();
            _trainingFlashTimer?.Start();
        }

        private void OnTrainingCompleted()
        {
            _isTraining = false;
            ClearTrainingHighlights();
            ShowLivePitch(null);
            StatusText.Text = "Exercise complete!";
            UpdatePracticeControls(_practiceService.State);
        }

        private void ClearTrainingHighlights()
        {
            if (_trainingBeatRect != null)
                _trainingBeatRect.Visibility = Visibility.Collapsed;
            _fretboardControl?.HighlightNotes(Array.Empty<Note>());
            LivePitchNoteText.Background = null;
        }

        private void ShowPlayhead()
        {
            if (_playheadLine == null)
            {
                _playheadLine = new System.Windows.Shapes.Line
                {
                    Y1 = 0,
                    Y2 = ExpectedNotesCanvas.Height,
                    Stroke = Brushes.Red,
                    StrokeThickness = 2,
                    IsHitTestVisible = false
                };
                // The overlay lives on the outer canvas so DisplayNotes (which clears
                // the inner control's canvas) never removes it.
                Panel.SetZIndex(_playheadLine, 10);
                ExpectedNotesCanvas.Children.Add(_playheadLine);
            }

            _playheadLine.Visibility = Visibility.Visible;
        }

        private void UpdatePlayhead()
        {
            if (_playheadLine == null || _expectedNotesControl == null)
                return;

            var t = (float)_playheadStopwatch.Elapsed.TotalSeconds;
            var x = _expectedNotesControl.TimeToX(t);
            _playheadLine.X1 = x;
            _playheadLine.X2 = x;

            _fretboardControl?.HighlightAtTime(t);
        }

        private async void BrowseScoreButton_Click(object sender, RoutedEventArgs e)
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

                // Parse right away so the imported score is immediately visible
                // and trainable, without requiring an analysis run first.
                try
                {
                    var score = await _scoreParser.ParseAsync(dialog.FileName);
                    _fretboardMapper.AssignPositions(score.Notes);
                    _currentScore = score;
                    _trainingScore = score;

                    _expectedNotesControl?.DisplayNotes(score.Notes.Select(n => new DetectedNote
                    {
                        MidiNote = n.MidiNote,
                        StartTime = n.StartTime,
                        EndTime = n.EndTime,
                        Confidence = 1.0f
                    }).ToList());
                    _detectedNotesControl?.DisplayNotes(new List<DetectedNote>());
                    _fretboardControl?.ShowNotes(score.Notes);
                    ResultsGroup.Visibility = Visibility.Collapsed;

                    StatusText.Text = $"Loaded score: {Path.GetFileName(dialog.FileName)}";
                    UpdatePracticeControls(_practiceService.State);
                }
                catch (Exception ex)
                {
                    LogError($"Failed to parse score: {ex.Message}");
                }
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
                LogDebug("=== Starting Performance Analysis ===");
                LogDebug($"Score file: {ScoreFileTextBox.Text}");
                LogDebug($"Audio file: {AudioFileTextBox.Text}");
                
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
            if (_currentScore == null)
            {
                _currentScore = await _scoreParser.ParseAsync(ScoreFileTextBox.Text);
                _fretboardMapper.AssignPositions(_currentScore.Notes);
            }

            ShowResults(result, _currentScore);
        }

        private void ShowResults(AnalysisResult result, MusicScore score)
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
            _expectedNotesControl?.DisplayNotes(score.Notes.Select(n => new DetectedNote
            {
                MidiNote = n.MidiNote,
                StartTime = n.StartTime,
                EndTime = n.EndTime,
                Confidence = 1.0f
            }).ToList());

            _detectedNotesControl?.DisplayNotesWithMatches(result);
            _fretboardControl?.ShowResults(result);

            ShowFeedbackPanel(result);
        }

        /// <summary>Fills the tip line, timing statistics and per-note breakdown.</summary>
        private void ShowFeedbackPanel(AnalysisResult result)
        {
            PracticeTipText.Text = PracticeTipGenerator.GenerateTip(result);

            var stats = result.TimingStats;
            TimingStatsText.Text =
                $"avg offset {stats.AverageOffset * 1000:+0;-0;0} ms · " +
                $"{stats.EarlyNotes} early · {stats.OnTimeNotes} on time · {stats.LateNotes} late";

            // Matched + missed together cover every expected note; sort on the raw
            // start time before formatting so the list reads in time order.
            var matched = result.NoteMatches.Select(m => (Time: m.ExpectedNote.StartTime, Row: new NoteResultRow
            {
                NoteName = m.ExpectedNote.NoteName,
                ExpectedTime = $"{m.ExpectedNote.StartTime:F2}s",
                Result = m.Quality.ToString(),
                OffsetMs = $"{m.TimingOffset * 1000:+0;-0;0}",
                RowBrush = QualityPalette.ForQuality(m.Quality)
            }));

            var missed = result.MissedExpectedNotes.Select(n => (Time: n.StartTime, Row: new NoteResultRow
            {
                NoteName = n.NoteName,
                ExpectedTime = $"{n.StartTime:F2}s",
                Result = "Missed",
                OffsetMs = "—",
                RowBrush = QualityPalette.Missed
            }));

            NoteResultsList.ItemsSource = matched.Concat(missed)
                .OrderBy(x => x.Time)
                .Select(x => x.Row)
                .ToList();

            ExtraNotesExpander.Header = $"Extra notes ({result.UnmatchedDetectedNotes.Count})";
            ExtraNotesList.ItemsSource = result.UnmatchedDetectedNotes
                .OrderBy(n => n.StartTime)
                .Select(n => new ExtraNoteRow
                {
                    NoteName = n.NoteName,
                    Time = $"{n.StartTime:F2}s"
                })
                .ToList();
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
                // Errors reveal the log even when it is toggled off — silent failures are worse.
                SetDebugLogVisible(true);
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
                // Debug output accumulates silently; the View menu decides whether it shows.
                var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
                var logEntry = $"[{timestamp}] DEBUG: {message}\n";
                
                ErrorLogTextBox.AppendText(logEntry);
                ErrorLogTextBox.ScrollToEnd();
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
            SetDebugLogVisible(false);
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