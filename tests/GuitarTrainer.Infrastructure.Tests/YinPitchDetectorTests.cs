using System;
using GuitarTrainer.Infrastructure.Dsp;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class YinPitchDetectorTests
    {
        private const int SampleRate = 44100;
        private const int WindowSize = 4096;

        private static float[] Sine(float freq, int sampleRate, int n, float amp = 0.5f)
        {
            var samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                samples[i] = amp * (float)Math.Sin(2.0 * Math.PI * freq * i / sampleRate);
            }
            return samples;
        }

        // Harmonic-rich signal approximating a plucked string: sum of sin(k*wt)/k.
        private static float[] Sawtooth(float freq, int sampleRate, int n, int harmonics = 12, float amp = 0.5f)
        {
            var samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / sampleRate;
                double value = 0;
                for (int k = 1; k <= harmonics; k++)
                {
                    value += Math.Sin(2.0 * Math.PI * freq * k * t) / k;
                }
                samples[i] = amp * (float)(value * 2.0 / Math.PI);
            }
            return samples;
        }

        [Theory]
        [InlineData(82.41f, 40)]   // low E2
        [InlineData(110f, 45)]     // A2
        [InlineData(196f, 55)]     // G3
        [InlineData(329.63f, 64)]  // high E4
        [InlineData(659.26f, 76)]  // E5 (12th fret high e)
        public void DetectPitch_Sine_FindsExactNote(float freq, int expectedMidi)
        {
            var detector = new YinPitchDetector();

            var frame = detector.DetectPitch(Sine(freq, SampleRate, WindowSize), SampleRate);

            Assert.NotNull(frame);
            Assert.Equal(expectedMidi, frame!.MidiNote);
            Assert.True(Math.Abs(frame.FrequencyHz - freq) / freq < 0.01f,
                $"Expected ~{freq} Hz, got {frame.FrequencyHz} Hz");
            Assert.True(Math.Abs(frame.CentsOffset) < 10f, $"Cents offset {frame.CentsOffset} too large");
            Assert.True(frame.Clarity > 0.9f, $"Clarity {frame.Clarity} too low");
        }

        [Theory]
        [InlineData(82.41f, 40)]
        [InlineData(110f, 45)]
        [InlineData(196f, 55)]
        [InlineData(329.63f, 64)]
        [InlineData(659.26f, 76)]
        public void DetectPitch_HarmonicRichSignal_NoOctaveError(float freq, int expectedMidi)
        {
            var detector = new YinPitchDetector();

            var frame = detector.DetectPitch(Sawtooth(freq, SampleRate, WindowSize), SampleRate);

            Assert.NotNull(frame);
            // The interesting failures are exactly an octave off (±12 MIDI).
            Assert.Equal(expectedMidi, frame!.MidiNote);
            Assert.True(Math.Abs(frame.CentsOffset) < 10f, $"Cents offset {frame.CentsOffset} too large");
        }

        [Fact]
        public void DetectPitch_Silence_ReturnsNull()
        {
            var detector = new YinPitchDetector();

            Assert.Null(detector.DetectPitch(new float[WindowSize], SampleRate));
        }

        [Fact]
        public void DetectPitch_WhiteNoise_ReturnsNull()
        {
            var detector = new YinPitchDetector();
            var random = new Random(42);
            var noise = new float[WindowSize];
            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] = (float)(random.NextDouble() * 0.6 - 0.3);
            }

            Assert.Null(detector.DetectPitch(noise, SampleRate));
        }

        [Fact]
        public void DetectPitch_BelowRmsGate_ReturnsNull()
        {
            var detector = new YinPitchDetector();
            var quiet = Sine(110f, SampleRate, WindowSize, amp: 0.001f);

            Assert.Null(detector.DetectPitch(quiet, SampleRate));
        }

        [Fact]
        public void DetectPitch_DetunedNote_ReportsCentsOffset()
        {
            var detector = new YinPitchDetector();

            // 84 Hz is ~33 cents sharp of E2 (82.41 Hz).
            var frame = detector.DetectPitch(Sine(84f, SampleRate, WindowSize), SampleRate);

            Assert.NotNull(frame);
            Assert.Equal(40, frame!.MidiNote);
            Assert.InRange(frame.CentsOffset, 28f, 38f);
        }

        [Fact]
        public void DetectPitch_LowE_At22050With2048Window_StillResolves()
        {
            var detector = new YinPitchDetector();

            var frame = detector.DetectPitch(Sine(82.41f, 22050, 2048), 22050);

            Assert.NotNull(frame);
            Assert.Equal(40, frame!.MidiNote);
        }

        [Fact]
        public void DetectPitch_EmptyWindow_ReturnsNull()
        {
            var detector = new YinPitchDetector();

            Assert.Null(detector.DetectPitch(ReadOnlySpan<float>.Empty, SampleRate));
        }
    }
}
