using System;
using System.Threading;
using System.Threading.Tasks;
using GuitarTrainer.Domain.Interfaces;
using NAudio.Wave;

namespace GuitarTrainer.Infrastructure.Audio
{
    /// <summary>
    /// <see cref="IMetronome"/> backed by <see cref="WaveOutEvent"/>, driving a
    /// deterministic <see cref="ClickSequenceProvider"/>. Count-in completion is
    /// signalled via a <see cref="TaskCompletionSource{TResult}"/> on
    /// <c>PlaybackStopped</c>. Concurrent playback is rejected.
    /// </summary>
    public class NAudioMetronome : IMetronome
    {
        private readonly object _lock = new();
        private WaveOutEvent? _output;
        private bool _disposed;

        public float Volume { get; set; } = 0.5f;

        public async Task PlayCountInAsync(float tempo, int beats, CancellationToken ct)
        {
            var provider = new ClickSequenceProvider(tempo, beats, accentFirst: true, loop: false, volume: Volume);
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            WaveOutEvent output;
            lock (_lock)
            {
                if (_output != null)
                {
                    throw new InvalidOperationException("Metronome is already playing.");
                }
                output = new WaveOutEvent();
                _output = output;
            }

            void OnStopped(object? s, StoppedEventArgs e) => tcs.TrySetResult(true);
            output.PlaybackStopped += OnStopped;

            using var registration = ct.Register(() =>
            {
                try { output.Stop(); } catch { /* best effort */ }
                tcs.TrySetCanceled(ct);
            });

            try
            {
                output.Init(provider);
                output.Play();
                await tcs.Task.ConfigureAwait(false);
            }
            finally
            {
                output.PlaybackStopped -= OnStopped;
                lock (_lock)
                {
                    if (ReferenceEquals(_output, output))
                    {
                        _output = null;
                    }
                }
                output.Dispose();
            }

            ct.ThrowIfCancellationRequested();
        }

        public void StartClick(float tempo)
        {
            lock (_lock)
            {
                if (_output != null)
                {
                    throw new InvalidOperationException("Metronome is already playing.");
                }
                var provider = new ClickSequenceProvider(tempo, 4, accentFirst: true, loop: true, volume: Volume);
                var output = new WaveOutEvent();
                output.Init(provider);
                output.Play();
                _output = output;
            }
        }

        public void Stop()
        {
            WaveOutEvent? output;
            lock (_lock)
            {
                output = _output;
                _output = null;
            }
            if (output != null)
            {
                try { output.Stop(); } catch { /* best effort */ }
                output.Dispose();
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
