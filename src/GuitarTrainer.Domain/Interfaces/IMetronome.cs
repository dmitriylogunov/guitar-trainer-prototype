using System;
using System.Threading;
using System.Threading.Tasks;

namespace GuitarTrainer.Domain.Interfaces
{
    /// <summary>
    /// Plays a sample-accurate count-in and an optional continuous click.
    /// </summary>
    /// <remarks>
    /// Timing contract for the practice loop (step 05): the caller starts the
    /// recorder FIRST, then awaits <see cref="PlayCountInAsync"/>. Exercise time
    /// zero corresponds to <c>beats * 60/tempo</c> seconds into the recording.
    /// Output/input device latency (~20–50 ms) is absorbed by
    /// <c>ScoringParameters.MaxTimingTolerance</c>; a global latency-calibration
    /// offset is a possible future setting, not v1.
    /// </remarks>
    public interface IMetronome : IDisposable
    {
        /// <summary>
        /// Plays exactly <paramref name="beats"/> clicks at <paramref name="tempo"/>
        /// BPM; the returned Task completes when the last beat interval has fully
        /// elapsed (total wall time = beats * 60/tempo seconds from call).
        /// </summary>
        Task PlayCountInAsync(float tempo, int beats, CancellationToken ct);

        void StartClick(float tempo);   // loops until Stop()
        void Stop();
        float Volume { get; set; }      // 0..1, default 0.5
    }
}
