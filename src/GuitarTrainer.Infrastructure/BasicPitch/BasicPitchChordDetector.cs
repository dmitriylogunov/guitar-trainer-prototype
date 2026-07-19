using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GuitarTrainer.Domain;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Infrastructure.Audio;

namespace GuitarTrainer.Infrastructure.BasicPitch
{
    /// <summary>
    /// Polyphonic realtime detector: keeps a rolling buffer of the live input
    /// and periodically runs Basic Pitch over it, reporting the distinct MIDI
    /// notes still sounding near the end of the buffer. Inference (~100–300 ms)
    /// runs on a single worker that never overlaps itself, so the analyzer —
    /// which is not thread-safe — only ever sees one call at a time.
    /// </summary>
    public class BasicPitchChordDetector : IRealtimeChordDetector
    {
        private const float BufferSeconds = 2f;
        private const int AnalysisSampleRate = 22050;

        // Set while raising ActiveNotesChanged so a Stop() called from inside a
        // handler (e.g. training completes on a chord beat) does not deadlock
        // waiting for its own worker.
        [ThreadStatic] private static bool _raisingEvent;

        private readonly IAudioRecorder _recorder;
        private readonly IAudioAnalyzer _analyzer;
        private readonly object _bufferLock = new();

        private float[] _ring = Array.Empty<float>();
        private int _writePos;
        private long _totalWritten;
        private int _sampleRate;
        private int[] _lastReported = Array.Empty<int>();

        private CancellationTokenSource? _cts;
        private Task? _worker;
        private bool _started;
        private bool _disposed;

        public event EventHandler<ActiveNotesEventArgs>? ActiveNotesChanged;

        public BasicPitchChordDetector(IAudioRecorder recorder, IAudioAnalyzer analyzer)
        {
            _recorder = recorder;
            _analyzer = analyzer;
        }

        public void Start()
        {
            if (_started)
            {
                return; // the analyzer must never run two inference loops at once
            }
            _started = true;

            lock (_bufferLock)
            {
                _writePos = 0;
                _totalWritten = 0;
                _sampleRate = 0;
                _lastReported = Array.Empty<int>();
            }

            _recorder.SamplesAvailable += OnSamplesAvailable;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _worker = Task.Run(() => WorkerLoopAsync(token));
        }

        public void Stop()
        {
            if (!_started)
            {
                return;
            }
            _started = false;

            _recorder.SamplesAvailable -= OnSamplesAvailable;

            var cts = _cts;
            var worker = _worker;
            _cts = null;
            _worker = null;

            cts?.Cancel();
            if (!_raisingEvent && worker != null)
            {
                try
                {
                    worker.Wait(TimeSpan.FromSeconds(2));
                }
                catch (AggregateException)
                {
                    // worker ended via cancellation
                }
                cts?.Dispose();
            }
            // When called from inside our own event the worker exits right after
            // the handler returns; the CTS is left for the GC rather than risking
            // a dispose while the loop still touches the token.
        }

        private void OnSamplesAvailable(object? sender, AudioSamplesEventArgs e)
        {
            // Audio callback thread: copy into the ring, nothing more.
            lock (_bufferLock)
            {
                if (_sampleRate != e.SampleRate)
                {
                    _sampleRate = e.SampleRate;
                    _ring = new float[Math.Max(1, (int)(e.SampleRate * BufferSeconds))];
                    _writePos = 0;
                    _totalWritten = 0;
                }

                var samples = e.Samples;
                int offset = 0;
                while (offset < samples.Length)
                {
                    int chunk = Math.Min(samples.Length - offset, _ring.Length - _writePos);
                    Array.Copy(samples, offset, _ring, _writePos, chunk);
                    _writePos = (_writePos + chunk) % _ring.Length;
                    offset += chunk;
                }
                _totalWritten += samples.Length;
            }
        }

        private async Task WorkerLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    // The await below also provides the coalescing the analyzer
                    // needs: a slow inference simply delays the next tick.
                    await Task.Delay(TimeSpan.FromSeconds(TrainingConstants.ChordInferenceIntervalSeconds), ct);

                    float[] snapshot;
                    int rate;
                    lock (_bufferLock)
                    {
                        if (_sampleRate <= 0 || _totalWritten == 0)
                        {
                            continue;
                        }
                        rate = _sampleRate;
                        int valid = (int)Math.Min(_totalWritten, _ring.Length);
                        snapshot = new float[valid];
                        int start = ((_writePos - valid) % _ring.Length + _ring.Length) % _ring.Length;
                        int firstPart = Math.Min(valid, _ring.Length - start);
                        Array.Copy(_ring, start, snapshot, 0, firstPart);
                        if (firstPart < valid)
                        {
                            Array.Copy(_ring, 0, snapshot, firstPart, valid - firstPart);
                        }
                    }

                    int[] active;
                    try
                    {
                        var resampled = AudioBufferUtils.Resample(snapshot, rate, AnalysisSampleRate);
                        var notes = await _analyzer.AnalyzeAsync(resampled, AnalysisSampleRate);
                        float bufferDuration = snapshot.Length / (float)rate;
                        active = notes
                            .Where(n => n.EndTime >= bufferDuration - TrainingConstants.ActiveNoteTailSeconds)
                            .Select(n => n.MidiNote)
                            .Distinct()
                            .OrderBy(m => m)
                            .ToArray();
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Chord inference failed: {ex.Message}");
                        continue;
                    }

                    bool changed;
                    lock (_bufferLock)
                    {
                        changed = !active.SequenceEqual(_lastReported);
                        if (changed)
                        {
                            _lastReported = active;
                        }
                    }

                    if (changed && !ct.IsCancellationRequested)
                    {
                        _raisingEvent = true;
                        try
                        {
                            ActiveNotesChanged?.Invoke(this, new ActiveNotesEventArgs { MidiNotes = active });
                        }
                        finally
                        {
                            _raisingEvent = false;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // normal shutdown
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
