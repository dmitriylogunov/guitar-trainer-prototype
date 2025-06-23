using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;
using BasicPitchExperimentApp.ML;
using BasicPitchExperimentApp.Audio;

namespace GuitarTrainer.Infrastructure.BasicPitch
{
    public class BasicPitchAudioAnalyzer : IAudioAnalyzer
    {
        private readonly string _modelPath;
        private BasicPitchModel? _model;
        
        public AudioAnalysisParameters Parameters { get; set; } = new();

        public BasicPitchAudioAnalyzer(string? modelPath = null)
        {
            _modelPath = modelPath ?? Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "basic-pitch",
                "basic_pitch",
                "saved_models",
                "icassp_2022",
                "nmp.onnx"
            );
        }

        public async Task<List<DetectedNote>> AnalyzeAsync(string audioFilePath)
        {
            return await Task.Run(() =>
            {
                // Load audio using the existing AudioProcessor
                var audioData = AudioProcessor.LoadAudioFile(audioFilePath, 22050);
                AudioProcessor.CheckAudioNormalization(audioData);
                
                return AnalyzeAudioData(audioData, 22050);
            });
        }

        public async Task<List<DetectedNote>> AnalyzeAsync(float[] audioData, int sampleRate)
        {
            return await Task.Run(() =>
            {
                // Resample if necessary
                if (sampleRate != 22050)
                {
                    throw new NotImplementedException("Audio resampling not yet implemented. Please provide audio at 22050 Hz.");
                }
                
                return AnalyzeAudioData(audioData, sampleRate);
            });
        }

        private List<DetectedNote> AnalyzeAudioData(float[] audioData, int sampleRate)
        {
            EnsureModelLoaded();

            var input = new ModelInput
            {
                AudioData = audioData,
                SampleRate = sampleRate,
                Parameters = new InferenceParameters
                {
                    NoteThreshold = Parameters.NoteThreshold,
                    OnsetThreshold = Parameters.OnsetThreshold,
                    MinNoteLength = Parameters.MinNoteLength,
                    UseOnsetForNoteSplitting = Parameters.UseOnsetForNoteSplitting
                }
            };

            var output = _model!.ProcessAudio(input);

            // Convert BasicPitch DetectedNote to our domain DetectedNote
            return output.Notes.Select(n => new DetectedNote
            {
                MidiNote = n.MidiNote,
                StartTime = n.StartTime,
                EndTime = n.EndTime,
                Confidence = n.Confidence,
                Frequency = n.Frequency
            }).ToList();
        }

        private void EnsureModelLoaded()
        {
            if (_model == null)
            {
                if (!File.Exists(_modelPath))
                {
                    throw new FileNotFoundException($"Basic Pitch model not found at: {_modelPath}");
                }
                
                _model = new BasicPitchModel(_modelPath);
            }
        }

        public void Dispose()
        {
            _model?.Dispose();
        }
    }
}