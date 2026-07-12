using System;
using System.Collections.Generic;
using GuitarTrainer.Infrastructure.Audio;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class ClickSequenceProviderTests
    {
        private const int Rate = 44100;

        [Fact]
        public void CountIn_TotalLength_MatchesBeats()
        {
            var provider = new ClickSequenceProvider(120f, 4, accentFirst: true, loop: false, volume: 0.5f);
            var samples = ReadFully(provider);
            int expected = (int)(4 * 0.5 * Rate); // 88200
            Assert.InRange(samples.Count, expected - 1, expected + 1);
        }

        [Fact]
        public void Clicks_AtBeatBoundaries()
        {
            var provider = new ClickSequenceProvider(120f, 4, accentFirst: true, loop: false, volume: 0.5f);
            var samples = ReadFully(provider).ToArray();

            foreach (double onset in new[] { 0.0, 0.5, 1.0, 1.5 })
            {
                Assert.True(Rms(samples, onset, 0.030) > 0.01,
                    $"expected a click at {onset}s");
            }

            // Midpoints between beats are silent.
            Assert.True(Rms(samples, 0.25, 0.030) < 0.001, "expected silence at 0.25s");
        }

        [Fact]
        public void FirstBeat_IsAccented()
        {
            var provider = new ClickSequenceProvider(120f, 4, accentFirst: true, loop: false, volume: 0.5f);
            var samples = ReadFully(provider).ToArray();

            int firstCrossings = ZeroCrossingsInWindow(samples, 0.0, 0.030);
            int secondCrossings = ZeroCrossingsInWindow(samples, 0.5, 0.030);

            // 1500 Hz accent has more zero crossings than the 1000 Hz normal click.
            Assert.True(firstCrossings > secondCrossings);
            Assert.InRange(firstCrossings / (double)secondCrossings, 1.2, 1.8);
        }

        [Fact]
        public void LoopMode_ContinuesPastBeats()
        {
            var provider = new ClickSequenceProvider(60f, 4, accentFirst: true, loop: true, volume: 0.5f);
            var samples = ReadCount(provider, 10 * Rate); // 10 seconds

            Assert.True(Rms(samples, 8.0, 0.030) > 0.01, "expected a click near 8.0s");
            Assert.True(Rms(samples, 9.0, 0.030) > 0.01, "expected a click near 9.0s");
        }

        [Fact]
        public void Volume_ScalesAmplitude()
        {
            var loud = ReadFully(new ClickSequenceProvider(120f, 4, true, false, 1.0f)).ToArray();
            var quiet = ReadFully(new ClickSequenceProvider(120f, 4, true, false, 0.25f)).ToArray();

            double ratio = Peak(loud) / Peak(quiet);
            Assert.InRange(ratio, 4.0 * 0.8, 4.0 * 1.2);
        }

        [Fact]
        public void ReadAfterEnd_ReturnsZero()
        {
            var provider = new ClickSequenceProvider(120f, 4, accentFirst: true, loop: false, volume: 0.5f);
            ReadFully(provider); // exhaust

            var buffer = new float[1024];
            Assert.Equal(0, provider.Read(buffer, 0, buffer.Length));
        }

        private static List<float> ReadFully(ClickSequenceProvider provider)
        {
            var all = new List<float>();
            var buffer = new float[4096];
            int read;
            while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (int i = 0; i < read; i++) all.Add(buffer[i]);
            }
            return all;
        }

        private static float[] ReadCount(ClickSequenceProvider provider, int count)
        {
            var result = new float[count];
            int total = 0;
            var buffer = new float[4096];
            while (total < count)
            {
                int want = Math.Min(buffer.Length, count - total);
                int read = provider.Read(buffer, 0, want);
                if (read == 0) break;
                Array.Copy(buffer, 0, result, total, read);
                total += read;
            }
            return result;
        }

        private static double Rms(float[] samples, double centerSeconds, double windowSeconds)
        {
            int start = (int)(centerSeconds * Rate);
            int len = (int)(windowSeconds * Rate);
            double sumSq = 0;
            int n = 0;
            for (int i = start; i < start + len && i < samples.Length; i++)
            {
                sumSq += samples[i] * (double)samples[i];
                n++;
            }
            return n == 0 ? 0 : Math.Sqrt(sumSq / n);
        }

        private static int ZeroCrossingsInWindow(float[] samples, double startSeconds, double windowSeconds)
        {
            int start = (int)(startSeconds * Rate);
            int end = Math.Min(samples.Length, start + (int)(windowSeconds * Rate));
            int crossings = 0;
            for (int i = start + 1; i < end; i++)
            {
                if ((samples[i - 1] < 0 && samples[i] >= 0) ||
                    (samples[i - 1] >= 0 && samples[i] < 0))
                {
                    crossings++;
                }
            }
            return crossings;
        }

        private static double Peak(float[] samples)
        {
            double peak = 0;
            foreach (var s in samples)
            {
                double abs = Math.Abs(s);
                if (abs > peak) peak = abs;
            }
            return peak;
        }
    }
}
