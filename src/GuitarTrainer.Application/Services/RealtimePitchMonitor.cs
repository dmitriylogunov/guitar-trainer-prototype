using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Application.Services
{
    /// <summary>
    /// Bridges the recorder's live sample stream to IRealtimePitchDetector:
    /// accumulates samples in a ring buffer and runs one detection per hop on a
    /// single background worker. Subscribes for the lifetime of the instance;
    /// samples only flow while the recorder is recording, so no explicit
    /// start/stop is needed.
    /// </summary>
    public class RealtimePitchMonitor : IDisposable
    {
        public const int WindowSize = 4096;
        public const int HopSize = 2048;

        private const int RingSize = 16384;

        private readonly IAudioRecorder _recorder;
        private readonly IRealtimePitchDetector _detector;
        private readonly object _bufferLock = new();
        private readonly float[] _ring = new float[RingSize];
        private readonly float[] _window = new float[WindowSize];
        private readonly SemaphoreSlim _workAvailable = new(0);
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _worker;
        private readonly Stopwatch _clock = new();

        private int _writePos;
        private long _totalWritten;
        private int _samplesSinceHop;
        private int _sampleRate;
        private bool _lastFrameWasPitch;
        private bool _disposed;

        /// <summary>
        /// Raised on a background thread. A null payload means the pitch was
        /// lost (silence/noise) and is raised at most once after a detection.
        /// </summary>
        public event EventHandler<PitchFrame?>? PitchDetected;

        public RealtimePitchMonitor(IAudioRecorder recorder, IRealtimePitchDetector detector)
        {
            _recorder = recorder;
            _detector = detector;
            _recorder.SamplesAvailable += OnSamplesAvailable;
            _worker = Task.Run(WorkerLoopAsync);
        }

        private void OnSamplesAvailable(object? sender, AudioSamplesEventArgs e)
        {
            // Audio callback thread: copy into the ring and signal, nothing more.
            bool signal = false;
            lock (_bufferLock)
            {
                if (_sampleRate != e.SampleRate)
                {
                    _sampleRate = e.SampleRate;
                    _writePos = 0;
                    _totalWritten = 0;
                    _samplesSinceHop = 0;
                }

                if (!_clock.IsRunning)
                {
                    _clock.Start();
                }

                var samples = e.Samples;
                int offset = 0;
                while (offset < samples.Length)
                {
                    int chunk = Math.Min(samples.Length - offset, RingSize - _writePos);
                    Array.Copy(samples, offset, _ring, _writePos, chunk);
                    _writePos = (_writePos + chunk) % RingSize;
                    offset += chunk;
                }
                _totalWritten += samples.Length;
                _samplesSinceHop += samples.Length;

                if (_samplesSinceHop >= HopSize && _totalWritten >= WindowSize)
                {
                    _samplesSinceHop = 0;
                    signal = true;
                }
            }

            if (signal)
            {
                _workAvailable.Release();
            }
        }

        private async Task WorkerLoopAsync()
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    await _workAvailable.WaitAsync(_cts.Token);
                    // Coalesce any hops that queued up while we were busy.
                    while (_workAvailable.Wait(0))
                    {
                    }

                    int sampleRate;
                    lock (_bufferLock)
                    {
                        sampleRate = _sampleRate;
                        int start = (int)(((_writePos - WindowSize) % RingSize + RingSize) % RingSize);
                        for (int i = 0; i < WindowSize; i++)
                        {
                            _window[i] = _ring[(start + i) % RingSize];
                        }
                    }

                    var frame = _detector.DetectPitch(_window, sampleRate);
                    if (frame != null)
                    {
                        frame = frame with { TimestampSeconds = _clock.Elapsed.TotalSeconds };
                        _lastFrameWasPitch = true;
                        PitchDetected?.Invoke(this, frame);
                    }
                    else if (_lastFrameWasPitch)
                    {
                        _lastFrameWasPitch = false;
                        PitchDetected?.Invoke(this, null);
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

            _recorder.SamplesAvailable -= OnSamplesAvailable;
            _cts.Cancel();
            try
            {
                _worker.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
                // worker ended via cancellation
            }
            _cts.Dispose();
            _workAvailable.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
