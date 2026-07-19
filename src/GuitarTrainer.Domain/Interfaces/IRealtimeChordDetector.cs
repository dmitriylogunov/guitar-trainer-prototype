using System;
using System.Collections.Generic;

namespace GuitarTrainer.Domain.Interfaces
{
    public class ActiveNotesEventArgs : EventArgs
    {
        public required IReadOnlyList<int> MidiNotes { get; init; }
    }

    /// <summary>
    /// Polyphonic "what is sounding right now" detector over the live input
    /// stream (chord beats in training mode use this; single notes use the
    /// faster monophonic path).
    /// </summary>
    public interface IRealtimeChordDetector : IDisposable
    {
        /// <summary>Begin listening to the live stream and running the inference loop.</summary>
        void Start();

        void Stop();

        /// <summary>Raised on a background thread whenever the set of active notes
        /// changes, including with an empty list when it becomes empty — subscribers
        /// diff against the previous set.</summary>
        event EventHandler<ActiveNotesEventArgs>? ActiveNotesChanged;
    }
}
