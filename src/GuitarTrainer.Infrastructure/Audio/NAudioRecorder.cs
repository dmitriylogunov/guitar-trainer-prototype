using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using GuitarTrainer.Domain.Interfaces;
using NAudio.Wave;

namespace GuitarTrainer.Infrastructure.Audio
{
    /// <summary>
    /// Microphone recorder built on NAudio's <see cref="WaveInEvent"/>. Records
    /// at 44100/16/1 (with a fallback to the device default), resamples to a
    /// 22050 Hz mono float buffer ready for BasicPitchAudioAnalyzer, and saves a
    /// WAV copy of each take for debugging.
    /// </summary>
    public class NAudioRecorder : IAudioRecorder
    {
        private const int TargetSampleRate = 22050;

        private readonly object _lock = new();
        private WaveInEvent? _waveIn;
        private List<float>? _samples;
        private int _captureSampleRate;
        private int _captureChannels;
        private ManualResetEventSlim? _stopped;
        private bool _disposed;

        public bool IsRecording { get; private set; }

        public event EventHandler<float>? LevelChanged;

        public event EventHandler<AudioSamplesEventArgs>? SamplesAvailable;

        public IReadOnlyList<AudioInputDevice> GetInputDevices()
        {
            var devices = new List<AudioInputDevice>();
            for (int i = 0; i < WaveInEvent.DeviceCount; i++)
            {
                var caps = WaveInEvent.GetCapabilities(i);
                devices.Add(new AudioInputDevice(i, caps.ProductName));
            }
            return devices;
        }

        public void Start(int deviceNumber)
        {
            lock (_lock)
            {
                if (IsRecording)
                {
                    throw new InvalidOperationException("Recording is already in progress.");
                }

                _samples = new List<float>();
                _stopped = new ManualResetEventSlim(false);

                _waveIn = CreateWaveIn(deviceNumber, new WaveFormat(44100, 16, 1));
                try
                {
                    _waveIn.StartRecording();
                }
                catch (Exception)
                {
                    // Some devices reject 44100/16/1 — retry once with the device default.
                    _waveIn.Dispose();
                    var caps = WaveInEvent.GetCapabilities(deviceNumber);
                    int channels = Math.Max(1, caps.Channels);
                    _waveIn = CreateWaveIn(deviceNumber, new WaveFormat(44100, 16, channels));
                    _waveIn.StartRecording();
                }

                IsRecording = true;
            }
        }

        private WaveInEvent CreateWaveIn(int deviceNumber, WaveFormat format)
        {
            _captureSampleRate = format.SampleRate;
            _captureChannels = format.Channels;

            var waveIn = new WaveInEvent
            {
                DeviceNumber = deviceNumber,
                WaveFormat = format,
                BufferMilliseconds = 50
            };
            waveIn.DataAvailable += OnDataAvailable;
            waveIn.RecordingStopped += OnRecordingStopped;
            return waveIn;
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            var floats = AudioBufferUtils.Pcm16ToFloat(e.Buffer, e.BytesRecorded);
            if (_captureChannels > 1)
            {
                floats = AudioBufferUtils.DownmixToMono(floats, _captureChannels);
            }

            float peak = 0f;
            for (int i = 0; i < floats.Length; i++)
            {
                float abs = Math.Abs(floats[i]);
                if (abs > peak)
                {
                    peak = abs;
                }
            }

            lock (_lock)
            {
                _samples?.AddRange(floats);
            }

            LevelChanged?.Invoke(this, peak);

            try
            {
                SamplesAvailable?.Invoke(this, new AudioSamplesEventArgs
                {
                    Samples = floats,
                    SampleRate = _captureSampleRate
                });
            }
            catch
            {
                // We're on the audio callback thread — a throwing subscriber
                // must not kill the take.
            }
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            _stopped?.Set();
        }

        public RecordedTake Stop()
        {
            WaveInEvent? waveIn;
            ManualResetEventSlim? stopped;
            lock (_lock)
            {
                if (!IsRecording)
                {
                    throw new InvalidOperationException("Cannot stop: no recording is in progress.");
                }
                waveIn = _waveIn;
                stopped = _stopped;
                IsRecording = false;
            }

            waveIn!.StopRecording();
            stopped!.Wait(TimeSpan.FromSeconds(5));

            float[] captured;
            lock (_lock)
            {
                captured = _samples?.ToArray() ?? Array.Empty<float>();
            }

            waveIn.DataAvailable -= OnDataAvailable;
            waveIn.RecordingStopped -= OnRecordingStopped;
            waveIn.Dispose();

            var resampled = AudioBufferUtils.Resample(captured, _captureSampleRate, TargetSampleRate);

            string? savedPath = SaveTake(resampled);

            lock (_lock)
            {
                _waveIn = null;
                _samples = null;
                _stopped?.Dispose();
                _stopped = null;
            }

            return new RecordedTake
            {
                Samples = resampled,
                SampleRate = TargetSampleRate,
                SavedFilePath = savedPath
            };
        }

        private static string? SaveTake(float[] samples)
        {
            try
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GuitarTrainer", "takes");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, $"take-{DateTime.Now:yyyyMMdd-HHmmss}.wav");

                using var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(TargetSampleRate, 1));
                writer.WriteSamples(samples, 0, samples.Length);
                return path;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            lock (_lock)
            {
                if (_waveIn != null)
                {
                    try { _waveIn.StopRecording(); } catch { /* best effort */ }
                    _waveIn.DataAvailable -= OnDataAvailable;
                    _waveIn.RecordingStopped -= OnRecordingStopped;
                    _waveIn.Dispose();
                    _waveIn = null;
                }
                _stopped?.Dispose();
                _stopped = null;
                IsRecording = false;
            }

            GC.SuppressFinalize(this);
        }
    }
}
