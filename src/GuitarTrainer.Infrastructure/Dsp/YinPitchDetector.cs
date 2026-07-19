using System;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Infrastructure.Dsp
{
    /// <summary>
    /// Classic YIN monophonic pitch detector (de Cheveigné/Kawahara 2002,
    /// steps 1-5: difference function, cumulative mean normalization, absolute
    /// threshold, parabolic interpolation). Pure math, no audio dependencies.
    /// Not thread-safe: scratch buffers are reused across calls.
    /// </summary>
    public class YinPitchDetector : IRealtimePitchDetector
    {
        private float[] _diff = Array.Empty<float>();
        private float[] _cmndf = Array.Empty<float>();

        public RealtimePitchParameters Parameters { get; set; } = new();

        public PitchFrame? DetectPitch(ReadOnlySpan<float> window, int sampleRate)
        {
            var p = Parameters;

            if (window.Length == 0 || sampleRate <= 0)
            {
                return null;
            }

            // Silence gate.
            double sumSquares = 0;
            for (int i = 0; i < window.Length; i++)
            {
                sumSquares += window[i] * window[i];
            }
            float rms = (float)Math.Sqrt(sumSquares / window.Length);
            if (rms < p.MinRmsLevel)
            {
                return null;
            }

            int tauMin = Math.Max(1, (int)(sampleRate / p.MaxFrequency));
            int tauMax = Math.Min((int)(sampleRate / p.MinFrequency) + 1, window.Length / 2);
            if (tauMax <= tauMin + 2)
            {
                return null; // window too short for the configured frequency range
            }

            if (_diff.Length < tauMax + 2)
            {
                _diff = new float[tauMax + 2];
                _cmndf = new float[tauMax + 2];
            }

            // Difference function over a fixed integration window so every lag
            // sums the same number of terms.
            int integration = window.Length - tauMax;
            for (int tau = 1; tau <= tauMax; tau++)
            {
                double sum = 0;
                for (int j = 0; j < integration; j++)
                {
                    float delta = window[j] - window[j + tau];
                    sum += delta * delta;
                }
                _diff[tau] = (float)sum;
            }

            // Cumulative mean normalized difference.
            _cmndf[0] = 1f;
            double runningSum = 0;
            for (int tau = 1; tau <= tauMax; tau++)
            {
                runningSum += _diff[tau];
                _cmndf[tau] = runningSum > 0 ? (float)(_diff[tau] * tau / runningSum) : 1f;
            }

            // Absolute threshold: smallest tau below threshold, then descend to
            // its local minimum. Preferring the smallest qualifying tau is the
            // built-in protection against octave-low errors.
            int tauEstimate = -1;
            for (int tau = tauMin; tau <= tauMax; tau++)
            {
                if (_cmndf[tau] < p.YinThreshold)
                {
                    while (tau + 1 <= tauMax && _cmndf[tau + 1] < _cmndf[tau])
                    {
                        tau++;
                    }
                    tauEstimate = tau;
                    break;
                }
            }

            if (tauEstimate < 0)
            {
                int best = tauMin;
                for (int tau = tauMin + 1; tau <= tauMax; tau++)
                {
                    if (_cmndf[tau] < _cmndf[best])
                    {
                        best = tau;
                    }
                }
                if (1f - _cmndf[best] < p.MinClarity)
                {
                    return null;
                }
                tauEstimate = best;
            }

            float clarity = Math.Clamp(1f - _cmndf[tauEstimate], 0f, 1f);
            if (clarity < p.MinClarity)
            {
                return null;
            }

            float tauInterp = ParabolicInterpolation(tauEstimate, tauMax);
            float frequency = sampleRate / tauInterp;
            if (frequency < p.MinFrequency || frequency > p.MaxFrequency)
            {
                return null;
            }

            double midiExact = 69.0 + 12.0 * Math.Log2(frequency / 440.0);
            int midiNote = (int)Math.Round(midiExact);
            float cents = (float)((midiExact - midiNote) * 100.0);

            return new PitchFrame
            {
                FrequencyHz = frequency,
                MidiNote = midiNote,
                CentsOffset = cents,
                Clarity = clarity
            };
        }

        private float ParabolicInterpolation(int tau, int tauMax)
        {
            if (tau <= 1 || tau >= tauMax)
            {
                return tau;
            }

            float left = _cmndf[tau - 1];
            float center = _cmndf[tau];
            float right = _cmndf[tau + 1];
            float denominator = 2f * (left - 2f * center + right);
            if (Math.Abs(denominator) < 1e-12f)
            {
                return tau;
            }

            float delta = (left - right) / denominator;
            return tau + Math.Clamp(delta, -1f, 1f);
        }
    }
}
