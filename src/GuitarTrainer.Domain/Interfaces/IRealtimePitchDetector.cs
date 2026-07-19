using System;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Interfaces
{
    public class RealtimePitchParameters
    {
        /// <summary>Lowest detectable frequency; below guitar low E2 (82.41 Hz) to leave drop-D margin.</summary>
        public float MinFrequency { get; set; } = 70f;

        /// <summary>Highest detectable frequency; above high-E 22nd fret (~1175 Hz).</summary>
        public float MaxFrequency { get; set; } = 1200f;

        /// <summary>YIN CMNDF absolute threshold (de Cheveigné/Kawahara step 4).</summary>
        public float YinThreshold { get; set; } = 0.12f;

        /// <summary>Reject frames whose periodicity (1 - CMNDF minimum) is below this.</summary>
        public float MinClarity { get; set; } = 0.7f;

        /// <summary>RMS silence gate (~-46 dBFS).</summary>
        public float MinRmsLevel { get; set; } = 0.005f;
    }

    /// <summary>
    /// Realtime monophonic pitch detector. Complements IAudioAnalyzer, which is
    /// the offline polyphonic path: this one answers "what single note is
    /// sounding right now" from a short window with low latency.
    /// </summary>
    public interface IRealtimePitchDetector
    {
        /// <summary>
        /// Returns null when no confident single pitch is present (silence,
        /// noise, chords). TimestampSeconds is left 0; the streaming layer
        /// stamps it.
        /// </summary>
        PitchFrame? DetectPitch(ReadOnlySpan<float> window, int sampleRate);

        RealtimePitchParameters Parameters { get; set; }
    }
}
