using System;
using System.Collections.Generic;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace GuitarTrainer.Infrastructure.Audio
{
    /// <summary>
    /// Pure audio buffer helpers, device-free so they are directly unit-testable
    /// and reusable by higher layers (e.g. step 05).
    /// </summary>
    public static class AudioBufferUtils
    {
        /// <summary>Convert little-endian 16-bit PCM bytes to normalized floats (-1..1).</summary>
        public static float[] Pcm16ToFloat(byte[] buffer, int bytesRecorded)
        {
            int sampleCount = bytesRecorded / 2;
            var result = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                short sample = (short)(buffer[i * 2] | (buffer[i * 2 + 1] << 8));
                result[i] = sample / 32768f;
            }
            return result;
        }

        /// <summary>
        /// Resample a mono float buffer from <paramref name="fromRate"/> to
        /// <paramref name="toRate"/> using the same WDL resampler the analyzer uses.
        /// </summary>
        public static float[] Resample(float[] input, int fromRate, int toRate)
        {
            if (fromRate == toRate)
            {
                return (float[])input.Clone();
            }

            ISampleProvider source = new FloatArraySampleProvider(input, fromRate);
            var resampler = new WdlResamplingSampleProvider(source, toRate);

            var samples = new List<float>((int)((long)input.Length * toRate / fromRate) + 16);
            var buffer = new float[4096];
            int read;
            while ((read = resampler.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (int i = 0; i < read; i++)
                {
                    samples.Add(buffer[i]);
                }
            }
            return samples.ToArray();
        }

        /// <summary>Average interleaved channels down to a single mono channel.</summary>
        public static float[] DownmixToMono(float[] interleaved, int channels)
        {
            if (channels <= 1)
            {
                return (float[])interleaved.Clone();
            }

            int frames = interleaved.Length / channels;
            var result = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                {
                    sum += interleaved[f * channels + c];
                }
                result[f] = sum / channels;
            }
            return result;
        }

        /// <summary>Wraps an in-memory float buffer as a mono <see cref="ISampleProvider"/>.</summary>
        private sealed class FloatArraySampleProvider : ISampleProvider
        {
            private readonly float[] _data;
            private int _position;

            public FloatArraySampleProvider(float[] data, int sampleRate)
            {
                _data = data;
                WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1);
            }

            public WaveFormat WaveFormat { get; }

            public int Read(float[] buffer, int offset, int count)
            {
                int available = Math.Min(count, _data.Length - _position);
                Array.Copy(_data, _position, buffer, offset, available);
                _position += available;
                return available;
            }
        }
    }
}
