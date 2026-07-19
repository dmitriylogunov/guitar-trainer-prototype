using System.Diagnostics;
using GuitarTrainer.Domain;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Application.Services
{
    public class TrainingNoteEventArgs : EventArgs
    {
        public int MidiNote { get; init; }
        public bool IsCorrect { get; init; }
    }

    /// <summary>
    /// Steps through a score beat by beat at the user's own pace: the session
    /// sits on a beat until its note — or every note of its chord — has been
    /// played correctly. Single-note beats are confirmed by the fast YIN path,
    /// chord beats by the polyphonic rolling-buffer detector; wrong notes give
    /// feedback but never reset progress. No take is kept or scored.
    /// </summary>
    public class TrainingSessionService : IDisposable
    {
        private readonly IAudioRecorder _recorder;
        private readonly RealtimePitchMonitor _pitchMonitor;
        private readonly IRealtimeChordDetector _chordDetector;
        private readonly object _gate = new();
        private readonly Stopwatch _clock = new();
        private readonly Dictionary<int, double> _confirmedAt = new();

        private List<TrainingBeat> _beats = new();
        private HashSet<int> _lastActiveSet = new();
        private int _currentBeatIndex = -1;
        private bool _isRunning;
        private int _debounceMidi = -1;
        private int _debounceCount;
        private bool _disposed;

        public TrainingSessionService(IAudioRecorder recorder,
            RealtimePitchMonitor pitchMonitor, IRealtimeChordDetector chordDetector)
        {
            _recorder = recorder;
            _pitchMonitor = pitchMonitor;
            _chordDetector = chordDetector;
        }

        public IReadOnlyList<TrainingBeat> Beats
        {
            get { lock (_gate) return _beats; }
        }

        public int CurrentBeatIndex
        {
            get { lock (_gate) return _currentBeatIndex; }
        }

        public bool IsRunning
        {
            get { lock (_gate) return _isRunning; }
        }

        /// <summary>Raised with the new beat index, including 0 at Start. Events are
        /// raised on whatever thread produced the trigger — the UI marshals.</summary>
        public event EventHandler<int>? BeatChanged;

        /// <summary>Correct confirmations AND wrong notes.</summary>
        public event EventHandler<TrainingNoteEventArgs>? NoteResult;

        /// <summary>Raised after the last beat is completed (devices already released).</summary>
        public event EventHandler? Completed;

        public void Start(MusicScore score, int deviceNumber)
        {
            lock (_gate)
            {
                if (_isRunning)
                {
                    return;
                }

                _beats = TrainingBeat.GroupIntoBeats(score.Notes);
                if (_beats.Count == 0)
                {
                    return;
                }

                _currentBeatIndex = 0;
                _isRunning = true;
                _debounceMidi = -1;
                _debounceCount = 0;
                _confirmedAt.Clear();
                _lastActiveSet = new HashSet<int>();
                _clock.Restart();
            }

            _pitchMonitor.PitchDetected += OnPitchDetected;
            _chordDetector.ActiveNotesChanged += OnActiveNotesChanged;
            if (!_recorder.IsRecording)
            {
                _recorder.Start(deviceNumber);
            }
            _chordDetector.Start();

            BeatChanged?.Invoke(this, 0);
        }

        /// <summary>Stops both detectors and discards the take. Idempotent.</summary>
        public void Stop()
        {
            lock (_gate)
            {
                if (!_isRunning)
                {
                    return;
                }
                _isRunning = false;
                _currentBeatIndex = -1;
            }

            StopStreams();
        }

        private void StopStreams()
        {
            _pitchMonitor.PitchDetected -= OnPitchDetected;
            _chordDetector.ActiveNotesChanged -= OnActiveNotesChanged;
            _chordDetector.Stop();
            if (_recorder.IsRecording)
            {
                _recorder.Stop(); // training never analyzes or scores the take
            }
        }

        private void OnPitchDetected(object? sender, PitchFrame? frame)
        {
            TrainingNoteEventArgs? result = null;
            bool advanced = false, completed = false;
            int newIndex = -1;

            lock (_gate)
            {
                if (!_isRunning)
                {
                    return;
                }

                var beat = _beats[_currentBeatIndex];
                if (beat.IsChord)
                {
                    return; // chord beats are confirmed by the polyphonic path
                }

                if (frame == null)
                {
                    // pitch lost — the debounce run is broken
                    _debounceMidi = -1;
                    _debounceCount = 0;
                    return;
                }

                if (frame.MidiNote == _debounceMidi)
                {
                    _debounceCount++;
                }
                else
                {
                    _debounceMidi = frame.MidiNote;
                    _debounceCount = 1;
                }

                // Fire exactly once when the threshold is reached; a held note
                // does not re-trigger.
                if (_debounceCount != TrainingConstants.SingleNoteDebounceFrames)
                {
                    return;
                }

                if (frame.MidiNote == beat.Notes[0].MidiNote)
                {
                    result = new TrainingNoteEventArgs { MidiNote = frame.MidiNote, IsCorrect = true };
                    (advanced, newIndex, completed) = AdvanceLocked();
                }
                else
                {
                    result = new TrainingNoteEventArgs { MidiNote = frame.MidiNote, IsCorrect = false };
                }
            }

            if (result != null)
            {
                NoteResult?.Invoke(this, result);
            }
            FinishAdvance(advanced, newIndex, completed);
        }

        private void OnActiveNotesChanged(object? sender, ActiveNotesEventArgs e)
        {
            var results = new List<TrainingNoteEventArgs>();
            bool advanced = false, completed = false;
            int newIndex = -1;

            lock (_gate)
            {
                if (!_isRunning)
                {
                    return;
                }

                var beat = _beats[_currentBeatIndex];
                var active = new HashSet<int>(e.MidiNotes);
                if (!beat.IsChord)
                {
                    _lastActiveSet = active;
                    return; // single-note beats are confirmed by the YIN path
                }

                double now = _clock.Elapsed.TotalSeconds;
                var expected = new HashSet<int>(beat.Notes.Select(n => n.MidiNote));

                foreach (var midi in active)
                {
                    if (expected.Contains(midi))
                    {
                        if (!_confirmedAt.ContainsKey(midi))
                        {
                            results.Add(new TrainingNoteEventArgs { MidiNote = midi, IsCorrect = true });
                        }
                        _confirmedAt[midi] = now;
                    }
                    else if (!_lastActiveSet.Contains(midi))
                    {
                        results.Add(new TrainingNoteEventArgs { MidiNote = midi, IsCorrect = false });
                    }
                }

                // Notes accumulate, but only within the rolling window.
                foreach (var stale in _confirmedAt
                             .Where(kv => now - kv.Value > TrainingConstants.ChordAccumulationWindowSeconds)
                             .Select(kv => kv.Key)
                             .ToList())
                {
                    _confirmedAt.Remove(stale);
                }

                _lastActiveSet = active;

                if (expected.All(_confirmedAt.ContainsKey))
                {
                    (advanced, newIndex, completed) = AdvanceLocked();
                }
            }

            foreach (var r in results)
            {
                NoteResult?.Invoke(this, r);
            }
            FinishAdvance(advanced, newIndex, completed);
        }

        private (bool Advanced, int NewIndex, bool Completed) AdvanceLocked()
        {
            _debounceMidi = -1;
            _debounceCount = 0;
            _confirmedAt.Clear();
            _currentBeatIndex++;

            if (_currentBeatIndex >= _beats.Count)
            {
                _isRunning = false;
                _currentBeatIndex = -1;
                return (true, -1, true);
            }
            return (true, _currentBeatIndex, false);
        }

        private void FinishAdvance(bool advanced, int newIndex, bool completed)
        {
            if (!advanced)
            {
                return;
            }

            if (completed)
            {
                // Release the mic before telling anyone we are done.
                StopStreams();
                Completed?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                BeatChanged?.Invoke(this, newIndex);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            Stop();
            GC.SuppressFinalize(this);
        }
    }
}
