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
                CheckAudioNormalization(audioData);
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
            // Debug: Check audio window stats
            float minVal = audioWindow.Min();
            float maxVal = audioWindow.Max();
            float avgVal = audioWindow.Average();
            float rms = (float)Math.Sqrt(audioWindow.Select(x => x * x).Average());
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Audio window stats: min={minVal:F3}, max={maxVal:F3}, avg={avgVal:F3}, rms={rms:F3}");
            
            // Check if audio is too quiet
            if (rms < 0.001f)
            {
                DebugLog?.Invoke($"[BasicPitchAnalyzer] WARNING: Audio window appears to be silent (RMS < 0.001)");
            }
            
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
            var noteTensor = (Tensor<float>)noteOutput.Value;
            var noteActivations = noteTensor.ToArray();
            
            // Debug: Check tensor shape and activation stats
            var noteShape = noteTensor.Dimensions.ToArray();
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Note tensor shape: [{string.Join(", ", noteShape)}]");
            float minAct = noteActivations.Min();
            float maxAct = noteActivations.Max();
            float avgAct = noteActivations.Average();
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Raw activations: min={minAct:F3}, max={maxAct:F3}, avg={avgAct:F3}");
            
            // Check if sigmoid is needed (like basic-pitch-experiment)
            bool needsSigmoid = false;
            if (Parameters.AutoApplySigmoid && noteActivations.Any(v => v < 0 || v > 1))
            {
                needsSigmoid = true;
                DebugLog?.Invoke($"[BasicPitchAnalyzer] Applying sigmoid - found values outside [0,1] range");
                
                // Apply sigmoid to note activations
                for (int i = 0; i < noteActivations.Length; i++)
                {
                    noteActivations[i] = Sigmoid(noteActivations[i]);
                }
                
                // Recalculate stats after sigmoid
                minAct = noteActivations.Min();
                maxAct = noteActivations.Max();
                avgAct = noteActivations.Average();
                DebugLog?.Invoke($"[BasicPitchAnalyzer] After sigmoid: min={minAct:F3}, max={maxAct:F3}, avg={avgAct:F3}");
            }
            else
            {
                DebugLog?.Invoke($"[BasicPitchAnalyzer] No sigmoid needed - values already in [0,1] range");
            }
            
            // Find the highest activations
            var topActivations = noteActivations
                .Select((value, index) => new { Value = value, Index = index })
                .OrderByDescending(x => x.Value)
                .Take(10)
                .ToList();
            
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Top 10 activations:");
            foreach (var act in topActivations)
            {
                int frame = act.Index / PIANO_KEYS;
                int pitch = act.Index % PIANO_KEYS;
                int midiNote = 21 + pitch;
                DebugLog?.Invoke($"  Frame {frame}, MIDI {midiNote}: prob={act.Value:F3}");
            }
            
            // Extract onset activations
            var onsetOutput = results.First(r => r.Name == OUTPUT_ONSET);
            var onsetTensor = (Tensor<float>)onsetOutput.Value;
            var onsetActivations = onsetTensor.ToArray();
            
            // Debug: Check onset tensor stats
            var onsetShape = onsetTensor.Dimensions.ToArray();
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Onset tensor shape: [{string.Join(", ", onsetShape)}]");
            float minOnset = onsetActivations.Min();
            float maxOnset = onsetActivations.Max();
            float avgOnset = onsetActivations.Average();
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Raw onset activations: min={minOnset:F3}, max={maxOnset:F3}, avg={avgOnset:F3}");
            
            // Apply sigmoid to onset activations if needed
            if (needsSigmoid && Parameters.AutoApplySigmoid)
            {
                for (int i = 0; i < onsetActivations.Length; i++)
                {
                    onsetActivations[i] = Sigmoid(onsetActivations[i]);
                }
                
                // Recalculate stats after sigmoid
                minOnset = onsetActivations.Min();
                maxOnset = onsetActivations.Max();
                avgOnset = onsetActivations.Average();
                DebugLog?.Invoke($"[BasicPitchAnalyzer] After sigmoid onset: min={minOnset:F3}, max={maxOnset:F3}, avg={avgOnset:F3}");
            }
            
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
                var onsetFrames = new List<(int frame, float onset)>();
                
                // Find frames where this pitch is active and collect onset information
                // The tensor format is [batch, frames, pitches] so we need to index as [0, frame, pitch]
                // But since it's flattened, the index is: frame * PIANO_KEYS + pitch
                for (int frame = 0; frame < framesPerActivation; frame++)
                {
                    int index = frame * PIANO_KEYS + pitch;
                    float activation = noteActivations[index]; // Model outputs are already probabilities, not logits
                    
                    // Debug first few frames of middle C (MIDI 60)
                    if (pitch == 39 && frame < 5) // MIDI 60 = 21 + 39
                    {
                        DebugLog?.Invoke($"  MIDI 60, frame {frame}: activation={activation:F3}");
                    }
                    
                    if (activation > Parameters.NoteThreshold)
                    {
                        activeFrames.Add((frame, activation));
                    }
                    
                    // Collect onset information
                    if (onsetActivations != null && onsetActivations.Length > index)
                    {
                        float onset = onsetActivations[index];
                        
                        // Check both absolute threshold and relative change
                        bool isOnset = onset > Parameters.OnsetThreshold;
                        
                        // Also check for significant increase compared to previous frame
                        if (!isOnset && frame > 0)
                        {
                            int prevIndex = (frame - 1) * PIANO_KEYS + pitch;
                            if (prevIndex >= 0 && prevIndex < onsetActivations.Length)
                            {
                                float prevOnset = onsetActivations[prevIndex];
                                float onsetDelta = onset - prevOnset;
                                // Consider it an onset if there's a significant increase
                                if (onsetDelta > 0.2f && onset > 0.2f)
                                {
                                    isOnset = true;
                                    if (pitch == 39 || pitch == 40 || pitch == 41)
                                    {
                                        DebugLog?.Invoke($"[BasicPitchAnalyzer] Onset by delta: MIDI {21 + pitch}, frame {frame}, onset={onset:F3}, delta={onsetDelta:F3}");
                                    }
                                }
                            }
                        }
                        
                        if (isOnset)
                        {
                            onsetFrames.Add((frame, onset));
                            
                            // Debug onset detection for specific notes
                            if (pitch == 39 || pitch == 40 || pitch == 41) // MIDI 60, 61, 62 (C, C#, D)
                            {
                                int midiNote = 21 + pitch;
                                DebugLog?.Invoke($"[BasicPitchAnalyzer] Onset detected: MIDI {midiNote}, frame {frame}, onset={onset:F3}");
                            }
                        }
                    }
                }
                
                // Group consecutive frames into notes, considering onsets for splitting
                if (activeFrames.Any())
                {
                    var noteSegments = Parameters.UseOnsetForNoteSplitting && onsetFrames.Any()
                        ? GroupConsecutiveFramesWithOnsets(activeFrames, onsetFrames)
                        : GroupConsecutiveFrames(activeFrames);
                    
                    // Log onset usage for debugging
                    if (Parameters.UseOnsetForNoteSplitting && onsetFrames.Any() && noteSegments.Count > 1)
                    {
                        int midiNote = 21 + pitch;
                        DebugLog?.Invoke($"[BasicPitchAnalyzer] Note MIDI {midiNote}: {onsetFrames.Count} onsets detected, {noteSegments.Count} segments created");
                    }
                    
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
            
            // Log onset statistics
            int totalOnsetsDetected = 0;
            for (int pitch = 0; pitch < PIANO_KEYS; pitch++)
            {
                for (int frame = 0; frame < framesPerActivation; frame++)
                {
                    int index = frame * PIANO_KEYS + pitch;
                    if (onsetActivations != null && onsetActivations.Length > index && onsetActivations[index] > Parameters.OnsetThreshold)
                    {
                        totalOnsetsDetected++;
                    }
                }
            }
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Total onsets detected in window: {totalOnsetsDetected} (threshold={Parameters.OnsetThreshold})");
            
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

        private List<(int startFrame, int endFrame, float avgConfidence)> GroupConsecutiveFramesWithOnsets(
            List<(int frame, float confidence)> activeFrames,
            List<(int frame, float onset)> onsetFrames)
        {
            var segments = new List<(int startFrame, int endFrame, float avgConfidence)>();
            if (!activeFrames.Any()) return segments;
            
            // Create a HashSet of onset frames for quick lookup
            var onsetFrameSet = new HashSet<int>(onsetFrames.Select(o => o.frame));
            
            // Debug logging
            if (activeFrames.Count > 10) // Only log for longer sequences
            {
                DebugLog?.Invoke($"[BasicPitchAnalyzer] GroupWithOnsets: {activeFrames.Count} active frames, {onsetFrames.Count} onset frames");
                DebugLog?.Invoke($"  Active frames range: {activeFrames.First().frame}-{activeFrames.Last().frame}");
                if (onsetFrames.Any())
                {
                    DebugLog?.Invoke($"  Onset frames: {string.Join(", ", onsetFrames.Take(10).Select(o => o.frame))}...");
                }
            }
            
            int currentStart = activeFrames[0].frame;
            int currentEnd = activeFrames[0].frame;
            float confidenceSum = activeFrames[0].confidence;
            int confidenceCount = 1;
            int minFramesBetweenOnsets = Parameters.MinFramesBetweenOnsets; // Use parameter from settings
            
            for (int i = 1; i < activeFrames.Count; i++)
            {
                bool shouldSplit = false;
                
                // Check if there's a gap in activation
                if (activeFrames[i].frame != currentEnd + 1)
                {
                    shouldSplit = true;
                }
                // Check if there's an onset within the continuous activation
                else if (onsetFrameSet.Count > 0)
                {
                    // Look for onsets in a wider window around the current position
                    // Check from a few frames before to a few frames after for timing variations
                    int searchStart = Math.Max(currentEnd - 2, currentStart + minFramesBetweenOnsets);
                    int searchEnd = Math.Min(activeFrames[i].frame + 2, activeFrames.Last().frame);
                    
                    for (int checkFrame = searchStart; checkFrame <= searchEnd; checkFrame++)
                    {
                        if (onsetFrameSet.Contains(checkFrame))
                        {
                            // Found an onset within continuous activation, split here
                            shouldSplit = true;
                            DebugLog?.Invoke($"[BasicPitchAnalyzer] Splitting note at onset frame {checkFrame} (segment: {currentStart}-{currentEnd}, search window: {searchStart}-{searchEnd})");
                            break;
                        }
                    }
                }
                
                if (shouldSplit)
                {
                    // End current segment
                    segments.Add((currentStart, currentEnd, confidenceSum / confidenceCount));
                    
                    // Start new segment
                    currentStart = activeFrames[i].frame;
                    currentEnd = activeFrames[i].frame;
                    confidenceSum = activeFrames[i].confidence;
                    confidenceCount = 1;
                }
                else
                {
                    // Continue current segment
                    currentEnd = activeFrames[i].frame;
                    confidenceSum += activeFrames[i].confidence;
                    confidenceCount++;
                }
            }
            
            // Add final segment
            segments.Add((currentStart, currentEnd, confidenceSum / confidenceCount));
            return segments;
        }

        private List<DetectedNote> MergeOverlappingNotes(List<DetectedNote> notes)
        {
            if (!notes.Any()) return notes;
            
            var merged = new List<DetectedNote>();
            var sorted = notes.OrderBy(n => n.MidiNote).ThenBy(n => n.StartTime).ToList();
            
            DebugLog?.Invoke($"[BasicPitchAnalyzer] MergeOverlappingNotes: Processing {sorted.Count} notes");
            
            foreach (var note in sorted)
            {
                var lastMerged = merged.LastOrDefault(m => m.MidiNote == note.MidiNote);
                
                // Only merge if notes truly overlap, not just close together
                // This preserves onset-based splits from window processing
                if (lastMerged != null && lastMerged.EndTime > note.StartTime)
                {
                    // Extend the previous note only if there's actual overlap
                    DebugLog?.Invoke($"[BasicPitchAnalyzer] Merging overlapping notes: MIDI {note.MidiNote}, {lastMerged.StartTime:F3}-{lastMerged.EndTime:F3}s with {note.StartTime:F3}-{note.EndTime:F3}s");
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
            DebugLog?.Invoke($"[BasicPitchAnalyzer] Audio normalization check: max amplitude = {max:F3}");
            
            if (max < 0.5f && max > 0)
            {
                // Normalize to use full range
                float scale = 0.95f / max;
                DebugLog?.Invoke($"[BasicPitchAnalyzer] Normalizing audio by factor of {scale:F2}");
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


        private static float MidiNoteToFrequency(int midiNote)
        {
            return 440.0f * (float)Math.Pow(2.0, (midiNote - 69) / 12.0);
        }
        
        private static float Sigmoid(float x)
        {
            return 1.0f / (1.0f + (float)Math.Exp(-x));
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