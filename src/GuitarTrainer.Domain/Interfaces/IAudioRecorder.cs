using System;
using System.Collections.Generic;

namespace GuitarTrainer.Domain.Interfaces
{
    public record AudioInputDevice(int DeviceNumber, string Name);

    public class RecordedTake
    {
        public float[] Samples { get; init; } = Array.Empty<float>(); // mono
        public int SampleRate { get; init; }                          // always 22050
        public string? SavedFilePath { get; init; }
        public float Duration => Samples.Length / (float)SampleRate;
    }

    public interface IAudioRecorder : IDisposable
    {
        IReadOnlyList<AudioInputDevice> GetInputDevices();
        void Start(int deviceNumber);   // throws InvalidOperationException if already recording
        RecordedTake Stop();            // throws if not recording
        bool IsRecording { get; }
        event EventHandler<float>? LevelChanged;  // peak abs sample per buffer, 0..1 (for a UI meter)
    }
}
