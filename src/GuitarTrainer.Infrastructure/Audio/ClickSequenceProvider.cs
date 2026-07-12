using System;
using NAudio.Wave;

namespace GuitarTrainer.Infrastructure.Audio
{
    /// <summary>
    /// A fully deterministic NAudio <see cref="ISampleProvider"/> (44100 Hz mono
    /// float) that synthesizes metronome clicks at exact beat boundaries, so it
    /// is unit-testable without an audio device.
    /// </summary>
    public class ClickSequenceProvider : ISampleProvider
    {
        private const int Rate = 44100;
        private const double ClickSeconds = 0.030;      // 30 ms burst
        private const double DecayTau = 0.008;          // exponential decay constant
        private const float AccentFrequency = 1500f;
        private const float NormalFrequency = 1000f;

        private readonly float _tempo;
        private readonly int _beats;
        private readonly bool _accentFirst;
        private readonly bool _loop;
        private readonly float _volume;

        private readonly double _secondsPerBeat;
        private readonly long _clickSamples;
        private readonly long _totalSamples;   // non-loop only
        private long _position;

        public ClickSequenceProvider(float tempo, int beats, bool accentFirst, bool loop, float volume)
        {
            if (tempo <= 0) throw new ArgumentOutOfRangeException(nameof(tempo));
            if (beats <= 0) throw new ArgumentOutOfRangeException(nameof(beats));

            _tempo = tempo;
            _beats = beats;
            _accentFirst = accentFirst;
            _loop = loop;
            _volume = volume;

            _secondsPerBeat = 60.0 / tempo;
            _clickSamples = (long)(ClickSeconds * Rate);
            _totalSamples = BeatBoundary(beats);

            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 1);
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            int written = 0;
            for (int i = 0; i < count; i++)
            {
                if (!_loop && _position >= _totalSamples)
                {
                    break;
                }
                buffer[offset + i] = SampleAt(_position);
                _position++;
                written++;
            }
            return written;
        }

        // Sample offset of beat k's onset (sample-accurate, drift-free).
        private long BeatBoundary(long k) => (long)(k * _secondsPerBeat * Rate);

        private float SampleAt(long n)
        {
            // Locate the beat whose onset precedes n.
            long k = (long)(n / (_secondsPerBeat * Rate));
            while (BeatBoundary(k + 1) <= n) k++;
            while (BeatBoundary(k) > n) k--;

            long local = n - BeatBoundary(k);
            if (local >= _clickSamples)
            {
                return 0f;
            }

            bool accent = _accentFirst && (k % _beats == 0);
            float freq = accent ? AccentFrequency : NormalFrequency;
            double t = local / (double)Rate;
            double env = Math.Exp(-t / DecayTau);
            double value = Math.Sin(2 * Math.PI * freq * t) * env * _volume;
            return (float)value;
        }
    }
}
