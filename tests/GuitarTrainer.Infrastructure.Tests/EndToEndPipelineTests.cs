using GuitarTrainer.Domain.Models;
using GuitarTrainer.Domain.Services;
using GuitarTrainer.Infrastructure.BasicPitch;
using GuitarTrainer.Infrastructure.Exercises;
using Xunit;

namespace GuitarTrainer.Infrastructure.Tests
{
    public class EndToEndPipelineTests
    {
        private const int SampleRate = 22050;

        [Fact]
        [Trait("Category", "Integration")]
        public async Task SynthesizedScale_ScoresAboveFloor()
        {
            var exercise = new BuiltInExerciseProvider().GetById("c-major-scale");
            Assert.NotNull(exercise);
            var score = exercise!.Score;

            var buffer = SynthesizeTake(score);

            // Same construction as App.xaml.cs: default ctor resolves the model
            // relative to the output directory (copied there by the csproj glob).
            using var analyzer = new BasicPitchAudioAnalyzer();
            var detectedNotes = await analyzer.AnalyzeAsync(buffer, SampleRate);

            var result = new ScoringEngine().AnalyzePerformance(score, detectedNotes, new ScoringParameters());

            Assert.True(result.NoteMatches.Count >= 8,
                $"Expected at least 8 of {score.Notes.Count} notes matched, got {result.NoteMatches.Count}");
            Assert.True(result.OverallScore > 0.3f,
                $"Expected OverallScore > 0.3, got {result.OverallScore:F3}");
        }

        // Pluck-like tone: decaying sum of 4 harmonics. Basic Pitch under-detects
        // pure sines, so a richer spectrum is required for a realistic test signal.
        private static float[] SynthesizeTake(MusicScore score)
        {
            var buffer = new float[(int)((score.Duration + 0.5f) * SampleRate)];

            foreach (var note in score.Notes)
            {
                float frequency = note.Frequency;
                int startSample = (int)(note.StartTime * SampleRate);
                int sampleCount = (int)(note.Duration * SampleRate);

                for (int i = 0; i < sampleCount && startSample + i < buffer.Length; i++)
                {
                    float t = i / (float)SampleRate;
                    double w = 2.0 * Math.PI * frequency * t;
                    float tone = (float)(0.6 * Math.Sin(w) +
                                         0.25 * Math.Sin(2 * w) +
                                         0.1 * Math.Sin(3 * w) +
                                         0.05 * Math.Sin(4 * w));
                    buffer[startSample + i] += (float)Math.Exp(-3.0 * t) * tone;
                }
            }

            return buffer;
        }
    }
}
