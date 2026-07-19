using System.Diagnostics;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Application.Services
{
    public enum PracticeState { Idle, CountIn, Recording, Analyzing, Completed, Cancelled, Error }

    /// <summary>
    /// Orchestrates a practice take: start recording, play the count-in,
    /// wait out the take window (or an early manual stop), then trim the
    /// count-in from the recording and run analysis.
    /// </summary>
    public class PracticeSessionService
    {
        private const int CountInBeats = 4;
        private const float TakeTailSeconds = 1.5f;
        private const int StopPollMilliseconds = 100;

        private readonly IAudioRecorder _recorder;
        private readonly IMetronome _metronome;
        private readonly PerformanceAnalysisService _analysis;
        private readonly object _gate = new();
        private bool _running;
        private volatile bool _stopRequested;

        public PracticeSessionService(
            IAudioRecorder recorder,
            IMetronome metronome,
            PerformanceAnalysisService analysis)
        {
            _recorder = recorder;
            _metronome = metronome;
            _analysis = analysis;
        }

        public PracticeState State { get; private set; } = PracticeState.Idle;

        public event EventHandler<PracticeState>? StateChanged;
        public event EventHandler<AnalysisResult>? Completed;
        public event EventHandler<string>? Failed;

        /// <summary>
        /// Runs the whole take; returns the result (also raised via <see cref="Completed"/>).
        /// Returns null when the take is cancelled or fails.
        /// </summary>
        public async Task<AnalysisResult?> RunAsync(
            MusicScore score,
            int deviceNumber,
            bool clickDuringTake,
            ScoringParameters scoringParams,
            CancellationToken ct)
        {
            lock (_gate)
            {
                if (_running)
                    throw new InvalidOperationException($"A practice take is already in progress (state: {State}).");
                _running = true;
            }

            _stopRequested = false;
            try
            {
                _recorder.Start(deviceNumber);
                SetState(PracticeState.CountIn);

                float countInSeconds = CountInBeats * 60f / score.Tempo;
                await _metronome.PlayCountInAsync(score.Tempo, CountInBeats, ct);
                var takeTimer = Stopwatch.StartNew();

                SetState(PracticeState.Recording);
                if (clickDuringTake)
                    _metronome.StartClick(score.Tempo);

                float takeSeconds = score.Duration + TakeTailSeconds;
                while (takeTimer.Elapsed.TotalSeconds < takeSeconds && !_stopRequested)
                {
                    await Task.Delay(StopPollMilliseconds, ct);
                }

                _metronome.Stop();
                var take = _recorder.Stop();
                SetState(PracticeState.Analyzing);

                int skip = Math.Min((int)(countInSeconds * take.SampleRate), take.Samples.Length);
                var trimmed = take.Samples[skip..];
                var result = await _analysis.AnalyzePerformanceAsync(score, trimmed, take.SampleRate, scoringParams);

                SetState(PracticeState.Completed);
                Completed?.Invoke(this, result);
                return result;
            }
            catch (OperationCanceledException)
            {
                Cleanup();
                SetState(PracticeState.Cancelled);
                return null;
            }
            catch (Exception ex)
            {
                Cleanup();
                SetState(PracticeState.Error);
                Failed?.Invoke(this, ex.Message);
                return null;
            }
            finally
            {
                lock (_gate)
                {
                    _running = false;
                }
            }
        }

        /// <summary>Early manual stop: the take window ends and analysis proceeds.</summary>
        public void RequestStop() => _stopRequested = true;

        private void SetState(PracticeState state)
        {
            State = state;
            StateChanged?.Invoke(this, state);
        }

        private void Cleanup()
        {
            try { _metronome.Stop(); } catch { /* best effort during teardown */ }
            try
            {
                if (_recorder.IsRecording)
                    _recorder.Stop();
            }
            catch { /* best effort during teardown */ }
        }
    }
}
