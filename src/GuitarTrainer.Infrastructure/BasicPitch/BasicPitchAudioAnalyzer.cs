using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace GuitarTrainer.Infrastructure.BasicPitch
{
    public class BasicPitchAudioAnalyzer : IAudioAnalyzer, IDisposable
    {
        // Model constants (from BasicPitchModel)
        private const int FFT_HOP = 256;
        private const int MODEL_SAMPLE_RATE = 22050;
        private const int AUDIO_WINDOW_LENGTH = 43844; // ~2 seconds at 22050 Hz
        private const int ANNOTATIONS_FPS = 86; // MODEL_SAMPLE_RATE / FFT_HOP
        private const int PIANO_KEYS = 88;
        
        // Model I/O names
        private const string INPUT_NAME = "serving_default_input_2:0";
        private const string OUTPUT_NOTE = "StatefulPartitionedCall:1";
        private const string OUTPUT_ONSET = "StatefulPartitionedCall:2";
        private const string OUTPUT_CONTOUR = "StatefulPartitionedCall:0";

        private readonly string _modelPath;
        private InferenceSession? _session;
        private bool _disposed;
        
        public Action<string>? DebugLog { get; set; }

        public AudioAnalysisParameters Parameters { get; set; } = new();

        public BasicPitchAudioAnalyzer(string? modelPath = null)
        {
            _modelPath = modelPath ?? Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "BasicPitch",
                "saved_models",
                "icassp_2022",
                "nmp.onnx"
            );
        }

        public async Task<List<DetectedNote>> AnalyzeAsync(string audioFilePath)
        {
            return await Task.Run(() =>
            {
                var audioData = LoadAudioFile(audioFilePath, MODEL_SAMPLE_RATE);
                CheckAudioNormalization(audioData);
                return AnalyzeAudioData(audioData, MODEL_SAMPLE_RATE);
            });
        }

        public async Task<List<DetectedNote>> AnalyzeAsync(float[] audioData, int sampleRate)
        {
            return await Task.Run(() =>
            {
                if (sampleRate != MODEL_SAMPLE_RATE)
                {
                    throw new NotImplementedException($"Audio must be at {MODEL_SAMPLE_RATE} Hz. Current: {sampleRate} Hz");
                }
                return AnalyzeAudioData(audioData, sampleRate);
            });
        }

        private List<DetectedNote> AnalyzeAudioData(float[] audioData, int sampleRate)
        {
            EnsureModelLoaded();

            var notes = new List<DetectedNote>();
            
            // Process audio in sliding windows
            var overlapLength = 30 * FFT_HOP; // 30 overlapping frames
            var hopSize = AUDIO_WINDOW_LENGTH - overlapLength;
            var halfOverlap = overlapLength / 2;
            
            // Add padding
            var paddedAudio = new float[audioData.Length + halfOverlap];
            Array.Copy(audioData, 0, paddedAudio, halfOverlap, audioData.Length);
            
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Processing audio: {audioData.Length} samples, {audioData.Length / (float)MODEL_SAMPLE_RATE:F2}s duration");
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Window size: {AUDIO_WINDOW_LENGTH}, Hop size: {hopSize}, Overlap: {overlapLength}");
            
            // Process windows
            int windowIndex = 0;
            for (int i = 0; i < paddedAudio.Length - AUDIO_WINDOW_LENGTH; i += hopSize)
            {
                var window = new float[AUDIO_WINDOW_LENGTH];
                Array.Copy(paddedAudio, i, window, 0, AUDIO_WINDOW_LENGTH);
                
                var windowTimeOffset = (float)i / MODEL_SAMPLE_RATE;
                DebugLog?.Invoke($"[BasicPitchAnalyzer] Processing window {windowIndex} at sample {i} (time: {windowTimeOffset:F3}s)");
                
                var windowNotes = ProcessWindow(window);
                
                DebugLog?.Invoke($"[BasicPitchAnalyzer] Window {windowIndex} detected {windowNotes.Count} notes before time adjustment");
                if (windowNotes.Any())
                {
                    DebugLog?.Invoke($"  First note: MidiNote={windowNotes[0].MidiNote}, Time={windowNotes[0].StartTime:F3}s-{windowNotes[0].EndTime:F3}s");
                }
                
                // Adjust note times based on window position
                foreach (var note in windowNotes)
                {
                    note.StartTime += windowTimeOffset;
                    note.EndTime += windowTimeOffset;
                }
                
                if (windowNotes.Any())
                {
                    DebugLog?.Invoke($"  After adjustment: Time={windowNotes[0].StartTime:F3}s-{windowNotes[0].EndTime:F3}s");
                }
                
                notes.AddRange(windowNotes);
                windowIndex++;
            }
            
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Total notes detected before merging: {notes.Count}");
            
            // Merge overlapping notes
            var mergedNotes = MergeOverlappingNotes(notes);
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Total notes after merging: {mergedNotes.Count}");
            
            return mergedNotes;
        }

        private List<DetectedNote> ProcessWindow(float[] audioWindow)
        {
            // Create input tensor [1, 43844, 1]
            var inputTensor = new DenseTensor<float>(new[] { 1, AUDIO_WINDOW_LENGTH, 1 });
            for (int i = 0; i < AUDIO_WINDOW_LENGTH; i++)
            {
                inputTensor[0, i, 0] = audioWindow[i];
            }
            
            // Prepare inputs
            var inputName = _session!.InputMetadata.ContainsKey(INPUT_NAME) 
                ? INPUT_NAME 
                : _session.InputMetadata.Keys.First();
                
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(inputName, inputTensor)
            };
            
            // Run inference
            var outputNames = new[] { OUTPUT_NOTE, OUTPUT_ONSET, OUTPUT_CONTOUR };
            using var results = _session.Run(inputs, outputNames);
            
            // Extract note activations
            var noteOutput = results.First(r => r.Name == OUTPUT_NOTE);
            var noteActivations = ((Tensor<float>)noteOutput.Value).ToArray();
            
            // Extract onset activations
            var onsetOutput = results.First(r => r.Name == OUTPUT_ONSET);
            var onsetActivations = ((Tensor<float>)onsetOutput.Value).ToArray();
            
            // Detect notes from activations
            return DetectNotesFromActivations(noteActivations, onsetActivations);
        }

        private List<DetectedNote> DetectNotesFromActivations(float[] noteActivations, float[] onsetActivations)
        {
            var notes = new List<DetectedNote>();
            var framesPerActivation = noteActivations.Length / PIANO_KEYS;
            
            DebugLog?.Invoke($"[BasicPitchAnalyzer] DetectNotes: {framesPerActivation} frames, threshold={Parameters.NoteThreshold}");
            
            for (int pitch = 0; pitch < PIANO_KEYS; pitch++)
            {
                var activeFrames = new List<(int frame, float confidence)>();
                
                // Find frames where this pitch is active
                for (int frame = 0; frame < framesPerActivation; frame++)
                {
                    int index = frame * PIANO_KEYS + pitch;
                    float activation = Sigmoid(noteActivations[index]);
                    
                    if (activation > Parameters.NoteThreshold)
                    {
                        activeFrames.Add((frame, activation));
                    }
                }
                
                // Group consecutive frames into notes
                if (activeFrames.Any())
                {
                    var noteSegments = GroupConsecutiveFrames(activeFrames);
                    
                    foreach (var segment in noteSegments)
                    {
                        float startTime = segment.startFrame / (float)ANNOTATIONS_FPS;
                        float endTime = segment.endFrame / (float)ANNOTATIONS_FPS;
                        float duration = endTime - startTime;
                        
                        if (duration >= Parameters.MinNoteLength)
                        {
                            int midiNote = 21 + pitch; // A0 = MIDI 21
                            notes.Add(new DetectedNote
                            {
                                MidiNote = midiNote,
                                StartTime = startTime,
                                EndTime = endTime,
                                Confidence = segment.avgConfidence,
                                Frequency = MidiNoteToFrequency(midiNote)
                            });
                            
                            DebugLog?.Invoke($"  Detected note: MIDI={midiNote}, frames={segment.startFrame}-{segment.endFrame}, time={startTime:F3}s-{endTime:F3}s, conf={segment.avgConfidence:F3}");
                        }
                    }
                }
            }
            
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Window detected {notes.Count} notes total");
            return notes.OrderBy(n => n.StartTime).ToList();
        }

        private List<(int startFrame, int endFrame, float avgConfidence)> GroupConsecutiveFrames(
            List<(int frame, float confidence)> activeFrames)
        {
            var segments = new List<(int startFrame, int endFrame, float avgConfidence)>();
            if (!activeFrames.Any()) return segments;
            
            int currentStart = activeFrames[0].frame;
            int currentEnd = activeFrames[0].frame;
            float confidenceSum = activeFrames[0].confidence;
            int confidenceCount = 1;
            
            for (int i = 1; i < activeFrames.Count; i++)
            {
                if (activeFrames[i].frame == currentEnd + 1)
                {
                    currentEnd = activeFrames[i].frame;
                    confidenceSum += activeFrames[i].confidence;
                    confidenceCount++;
                }
                else
                {
                    segments.Add((currentStart, currentEnd, confidenceSum / confidenceCount));
                    currentStart = activeFrames[i].frame;
                    currentEnd = activeFrames[i].frame;
                    confidenceSum = activeFrames[i].confidence;
                    confidenceCount = 1;
                }
            }
            
            segments.Add((currentStart, currentEnd, confidenceSum / confidenceCount));
            return segments;
        }

        private List<DetectedNote> MergeOverlappingNotes(List<DetectedNote> notes)
        {
            if (!notes.Any()) return notes;
            
            var merged = new List<DetectedNote>();
            var sorted = notes.OrderBy(n => n.MidiNote).ThenBy(n => n.StartTime).ToList();
            
            foreach (var note in sorted)
            {
                var lastMerged = merged.LastOrDefault(m => m.MidiNote == note.MidiNote);
                
                if (lastMerged != null && lastMerged.EndTime >= note.StartTime - 0.05f)
                {
                    // Extend the previous note
                    lastMerged.EndTime = Math.Max(lastMerged.EndTime, note.EndTime);
                    lastMerged.Confidence = Math.Max(lastMerged.Confidence, note.Confidence);
                }
                else
                {
                    merged.Add(new DetectedNote
                    {
                        MidiNote = note.MidiNote,
                        StartTime = note.StartTime,
                        EndTime = note.EndTime,
                        Confidence = note.Confidence,
                        Frequency = note.Frequency
                    });
                }
            }
            
            return merged.OrderBy(n => n.StartTime).ToList();
        }

        private float[] LoadAudioFile(string filePath, int targetSampleRate)
        {
            using var audioFile = new AudioFileReader(filePath);
            
            ISampleProvider sampleProvider = audioFile;
            
            // Resample if necessary
            if (audioFile.WaveFormat.SampleRate != targetSampleRate)
            {
                var resampler = new WdlResamplingSampleProvider(audioFile, targetSampleRate);
                sampleProvider = resampler;
            }
            
            // Convert to mono if necessary
            if (sampleProvider.WaveFormat.Channels > 1)
            {
                sampleProvider = sampleProvider.ToMono();
            }
            
            // Read all samples
            var samples = new List<float>();
            var buffer = new float[4096];
            int samplesRead;
            
            while ((samplesRead = sampleProvider.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (int i = 0; i < samplesRead; i++)
                {
                    samples.Add(buffer[i]);
                }
            }
            
            return samples.ToArray();
        }

        private void CheckAudioNormalization(float[] audioData)
        {
            float max = audioData.Max(Math.Abs);
            
            if (max < 0.5f && max > 0)
            {
                // Normalize to use full range
                float scale = 0.95f / max;
                for (int i = 0; i < audioData.Length; i++)
                {
                    audioData[i] *= scale;
                }
            }
        }

        private void EnsureModelLoaded()
        {
            if (_session == null)
            {
                if (!File.Exists(_modelPath))
                {
                    var modelDir = Path.GetDirectoryName(_modelPath);
                    throw new FileNotFoundException(
                        $"Basic Pitch ONNX model not found at: {_modelPath}\n\n" +
                        "The model should be included with the application.\n" +
                        "If the model is missing, please:\n" +
                        "1. Reinstall the application\n" +
                        "2. Or report this issue\n\n" +
                        $"Expected directory: {modelDir}");
                }
                
                _session = new InferenceSession(_modelPath);
                ValidateModel();
            }
        }

        private void ValidateModel()
        {
            // Validate input
            var inputName = _session!.InputMetadata.ContainsKey(INPUT_NAME) 
                ? INPUT_NAME 
                : _session.InputMetadata.Keys.First();
                
            var inputMeta = _session.InputMetadata[inputName];
            if (inputMeta.Dimensions[1] != AUDIO_WINDOW_LENGTH)
            {
                throw new InvalidOperationException(
                    $"Model expects input length {AUDIO_WINDOW_LENGTH}, but found {inputMeta.Dimensions[1]}");
            }

            // Validate outputs
            var outputNames = _session.OutputMetadata.Keys.ToHashSet();
            if (!outputNames.Contains(OUTPUT_NOTE) || 
                !outputNames.Contains(OUTPUT_ONSET) || 
                !outputNames.Contains(OUTPUT_CONTOUR))
            {
                throw new InvalidOperationException("Model outputs do not match expected Basic Pitch format");
            }
        }

        private static float Sigmoid(float x)
        {
            return 1.0f / (1.0f + (float)Math.Exp(-x));
        }

        private static float MidiNoteToFrequency(int midiNote)
        {
            return 440.0f * (float)Math.Pow(2.0, (midiNote - 69) / 12.0);
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _session?.Dispose();
                }
                _disposed = true;
            }
        }
    }
}