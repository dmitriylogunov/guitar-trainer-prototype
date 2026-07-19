using System.Diagnostics;
using GuitarTrainer.Application.Services;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;
using Moq;
using Xunit;

namespace GuitarTrainer.Application.Tests
{
    public class RealtimePitchMonitorTests
    {
        private const int SampleRate = 44100;
        private const int ChunkSize = 2205; // 50 ms buffers, matching NAudioRecorder

        private readonly Mock<IAudioRecorder> _recorder = new();

        // Stub detector: any window with signal is "A2", silence is no pitch.
        // The monitor's windowing/threading/event mechanics are what's under test.
        private sealed class StubDetector : IRealtimePitchDetector
        {
            public RealtimePitchParameters Parameters { get; set; } = new();

            public PitchFrame? DetectPitch(ReadOnlySpan<float> window, int sampleRate)
            {
                for (int i = 0; i < window.Length; i++)
                {
                    if (Math.Abs(window[i]) > 0.01f)
                    {
                        return new PitchFrame { MidiNote = 45, FrequencyHz = 110f, Clarity = 0.95f };
                    }
                }
                return null;
            }
        }

        private void RaiseSamples(float[] chunk) =>
            _recorder.Raise(r => r.SamplesAvailable += null, _recorder.Object,
                new AudioSamplesEventArgs { Samples = chunk, SampleRate = SampleRate });

        private static float[] SineChunk(float freq, int startSample)
        {
            var chunk = new float[ChunkSize];
            for (int i = 0; i < chunk.Length; i++)
            {
                chunk[i] = 0.5f * (float)Math.Sin(2.0 * Math.PI * freq * (startSample + i) / SampleRate);
            }
            return chunk;
        }

        [Fact]
        public void FeedingTone_RaisesPitchDetected()
        {
            using var monitor = new RealtimePitchMonitor(_recorder.Object, new StubDetector());
            PitchFrame? received = null;
            var detected = new SemaphoreSlim(0);
            monitor.PitchDetected += (_, frame) =>
            {
                received = frame;
                detected.Release();
            };

            int sent = 0;
            while (sent < RealtimePitchMonitor.WindowSize + RealtimePitchMonitor.HopSize)
            {
                RaiseSamples(SineChunk(110f, sent));
                sent += ChunkSize;
            }

            Assert.True(detected.Wait(TimeSpan.FromSeconds(5)), "PitchDetected was not raised");
            Assert.NotNull(received);
            Assert.Equal(45, received!.MidiNote);
            Assert.True(received.TimestampSeconds >= 0);
        }

        [Fact]
        public void SilenceAfterTone_RaisesSingleNull()
        {
            using var monitor = new RealtimePitchMonitor(_recorder.Object, new StubDetector());
            var frames = new List<PitchFrame?>();
            var received = new SemaphoreSlim(0);
            monitor.PitchDetected += (_, frame) =>
            {
                lock (frames)
                {
                    frames.Add(frame);
                }
                received.Release();
            };

            int sent = 0;
            while (sent < RealtimePitchMonitor.WindowSize + RealtimePitchMonitor.HopSize)
            {
                RaiseSamples(SineChunk(110f, sent));
                sent += ChunkSize;
            }
            Assert.True(received.Wait(TimeSpan.FromSeconds(5)), "no pitch frame for the tone");

            // Enough silence to fill the whole window several hops over.
            for (int i = 0; i < (RealtimePitchMonitor.WindowSize * 3) / ChunkSize + 1; i++)
            {
                RaiseSamples(new float[ChunkSize]);
                received.Wait(TimeSpan.FromMilliseconds(500));
            }

            lock (frames)
            {
                Assert.Contains(frames, f => f == null);
                // Trailing nulls are not repeated: exactly one null at the end.
                Assert.Equal(1, frames.Count(f => f == null));
                Assert.Null(frames[^1]);
            }
        }

        [Fact]
        public void NoWindowFilledYet_DoesNotRaise()
        {
            using var monitor = new RealtimePitchMonitor(_recorder.Object, new StubDetector());
            bool raised = false;
            monitor.PitchDetected += (_, _) => raised = true;

            RaiseSamples(SineChunk(110f, 0)); // one 50 ms chunk < WindowSize

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 200)
            {
                Thread.Sleep(20);
            }
            Assert.False(raised);
        }
    }
}
