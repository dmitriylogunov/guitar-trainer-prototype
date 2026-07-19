using System;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Infrastructure.Audio;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class AudioBufferUtilsTests
    {
        [Fact]
        public void Pcm16ToFloat_KnownBytes()
        {
            short[] values = { 0, 16384, -16384, 32767 };
            var bytes = new byte[values.Length * 2];
            for (int i = 0; i < values.Length; i++)
            {
                var b = BitConverter.GetBytes(values[i]); // little-endian on Windows
                bytes[i * 2] = b[0];
                bytes[i * 2 + 1] = b[1];
            }

            var floats = AudioBufferUtils.Pcm16ToFloat(bytes, bytes.Length);

            Assert.Equal(4, floats.Length);
            Assert.Equal(0f, floats[0], 0.001f);
            Assert.Equal(0.5f, floats[1], 0.001f);
            Assert.Equal(-0.5f, floats[2], 0.001f);
            Assert.Equal(1.0f, floats[3], 0.001f);
        }

        [Fact]
        public void Pcm16ToFloat_RespectsBytesRecorded()
        {
            var bytes = new byte[8];
            var floats = AudioBufferUtils.Pcm16ToFloat(bytes, 4);
            Assert.Equal(2, floats.Length);
        }

        [Fact]
        public void Resample_HalvesSampleCount()
        {
            var input = MakeSine(440f, 44100, 44100);
            var output = AudioBufferUtils.Resample(input, 44100, 22050);
            Assert.InRange(output.Length, 22050 - 30, 22050 + 30);
        }

        [Fact]
        public void Resample_PreservesFrequency()
        {
            var input = MakeSine(440f, 44100, 44100); // 1 second
            var output = AudioBufferUtils.Resample(input, 44100, 22050);

            int crossings = CountZeroCrossings(output);
            Assert.InRange(crossings, 880 - 10, 880 + 10);
        }

        [Fact]
        public void Resample_SameRate_ReturnsEquivalent()
        {
            var input = MakeSine(440f, 22050, 22050);
            var output = AudioBufferUtils.Resample(input, 22050, 22050);

            Assert.InRange(output.Length, input.Length - 2, input.Length + 2);
            Assert.True(Correlation(input, output) > 0.99);
        }

        [Fact]
        public void DownmixToMono_AveragesChannels()
        {
            var interleaved = new float[] { 1, 0, 0, 1 };
            var mono = AudioBufferUtils.DownmixToMono(interleaved, 2);
            Assert.Equal(2, mono.Length);
            Assert.Equal(0.5f, mono[0], 0.001f);
            Assert.Equal(0.5f, mono[1], 0.001f);
        }

        [Fact]
        public void Recorder_StopWithoutStart_Throws()
        {
            using var recorder = new NAudioRecorder();
            Assert.Throws<InvalidOperationException>(() => recorder.Stop());
        }

        private static float[] MakeSine(float freq, int sampleRate, int count)
        {
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                samples[i] = (float)Math.Sin(2 * Math.PI * freq * i / sampleRate);
            }
            return samples;
        }

        private static int CountZeroCrossings(float[] samples)
        {
            int crossings = 0;
            for (int i = 1; i < samples.Length; i++)
            {
                if ((samples[i - 1] < 0 && samples[i] >= 0) ||
                    (samples[i - 1] >= 0 && samples[i] < 0))
                {
                    crossings++;
                }
            }
            return crossings;
        }

        private static double Correlation(float[] a, float[] b)
        {
            int n = Math.Min(a.Length, b.Length);
            double sa = 0, sb = 0;
            for (int i = 0; i < n; i++) { sa += a[i]; sb += b[i]; }
            double ma = sa / n, mb = sb / n;
            double cov = 0, va = 0, vb = 0;
            for (int i = 0; i < n; i++)
            {
                double da = a[i] - ma, db = b[i] - mb;
                cov += da * db;
                va += da * da;
                vb += db * db;
            }
            if (va == 0 || vb == 0) return 1.0;
            return cov / Math.Sqrt(va * vb);
        }
    }
}
