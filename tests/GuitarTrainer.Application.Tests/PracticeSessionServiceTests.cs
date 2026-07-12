using System.Diagnostics;
using GuitarTrainer.Application.Services;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;
using Moq;
using Xunit;

namespace GuitarTrainer.Application.Tests
{
    public class PracticeSessionServiceTests
    {
        private const int SampleRate = 22050;

        private readonly Mock<IAudioRecorder> _recorder = new();
        private readonly Mock<IMetronome> _metronome = new();
        private readonly Mock<IAudioAnalyzer> _analyzer = new();
        private readonly Mock<IScoringEngine> _scoringEngine = new();
        private readonly Mock<IScoreParser> _scoreParser = new();
        private readonly AnalysisResult _analysisResult = new() { OverallScore = 0.8f };
        private bool _isRecording;

        public PracticeSessionServiceTests()
        {
            SetupRecorder(new RecordedTake { Samples = new float[SampleRate * 3], SampleRate = SampleRate });
            _metronome
                .Setup(m => m.PlayCountInAsync(It.IsAny<float>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            _analyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<float[]>(), It.IsAny<int>()))
                .ReturnsAsync(new List<DetectedNote>());
            _scoringEngine
                .Setup(s => s.AnalyzePerformance(It.IsAny<MusicScore>(), It.IsAny<List<DetectedNote>>(), It.IsAny<ScoringParameters>()))
                .Returns(_analysisResult);
        }

        private void SetupRecorder(RecordedTake take)
        {
            _recorder.Setup(r => r.Start(It.IsAny<int>())).Callback(() => _isRecording = true);
            _recorder.Setup(r => r.Stop()).Callback(() => _isRecording = false).Returns(take);
            _recorder.SetupGet(r => r.IsRecording).Returns(() => _isRecording);
        }

        private PracticeSessionService CreateService() =>
            new(_recorder.Object, _metronome.Object,
                new PerformanceAnalysisService(_analyzer.Object, _scoringEngine.Object, _scoreParser.Object));

        // Short duration keeps the take-window wait (Duration + 1.5 s) fast.
        private static MusicScore ShortScore(float tempo = 120f, float noteDuration = 0.2f) => new()
        {
            Tempo = tempo,
            Notes = { new Note { MidiNote = 60, StartTime = 0f, Duration = noteDuration } }
        };

        [Fact]
        public async Task RunAsync_HappyPath_TransitionsThroughStates()
        {
            var service = CreateService();
            var states = new List<PracticeState>();
            service.StateChanged += (_, s) => states.Add(s);
            AnalysisResult? completedResult = null;
            service.Completed += (_, r) => completedResult = r;

            var result = await service.RunAsync(ShortScore(), 0, false, new ScoringParameters(), CancellationToken.None);

            Assert.Equal(
                new[] { PracticeState.CountIn, PracticeState.Recording, PracticeState.Analyzing, PracticeState.Completed },
                states);
            Assert.Same(_analysisResult, result);
            Assert.Same(_analysisResult, completedResult);
        }

        [Fact]
        public async Task RunAsync_StartsRecorderBeforeCountIn()
        {
            // Strict mocks so an out-of-sequence call fails instead of silently matching.
            var recorder = new Mock<IAudioRecorder>(MockBehavior.Strict);
            var metronome = new Mock<IMetronome>(MockBehavior.Strict);
            var sequence = new MockSequence();
            recorder.InSequence(sequence).Setup(r => r.Start(3));
            metronome.InSequence(sequence)
                .Setup(m => m.PlayCountInAsync(120f, 4, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            metronome.Setup(m => m.Stop());
            recorder.Setup(r => r.Stop())
                .Returns(new RecordedTake { Samples = new float[SampleRate], SampleRate = SampleRate });

            var service = new PracticeSessionService(recorder.Object, metronome.Object,
                new PerformanceAnalysisService(_analyzer.Object, _scoringEngine.Object, _scoreParser.Object));

            var result = await service.RunAsync(ShortScore(tempo: 120f), 3, false, new ScoringParameters(), CancellationToken.None);

            Assert.Equal(PracticeState.Completed, service.State);
            Assert.NotNull(result);
            recorder.Verify(r => r.Start(3), Times.Once);
            metronome.Verify(m => m.PlayCountInAsync(120f, 4, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RunAsync_TrimsCountInSamples()
        {
            // Tempo 120 -> count-in = 4 * 60/120 = 2.0 s -> 44100 samples at 22050 Hz.
            const int countInSamples = 44100;
            int takeLength = (int)(2.5f * SampleRate);
            SetupRecorder(new RecordedTake { Samples = new float[takeLength], SampleRate = SampleRate });
            float[]? captured = null;
            _analyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<float[]>(), It.IsAny<int>()))
                .Callback<float[], int>((buffer, _) => captured = buffer)
                .ReturnsAsync(new List<DetectedNote>());
            var service = CreateService();

            await service.RunAsync(ShortScore(tempo: 120f), 0, false, new ScoringParameters(), CancellationToken.None);

            Assert.NotNull(captured);
            Assert.Equal(takeLength - countInSamples, captured!.Length);
        }

        [Fact]
        public async Task RunAsync_ClickDuringTake_StartsAndStopsClick()
        {
            var calls = new List<string>();
            _metronome
                .Setup(m => m.PlayCountInAsync(It.IsAny<float>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("CountIn"))
                .Returns(Task.CompletedTask);
            _metronome.Setup(m => m.StartClick(It.IsAny<float>())).Callback(() => calls.Add("StartClick"));
            _metronome.Setup(m => m.Stop()).Callback(() => calls.Add("MetronomeStop"));
            _analyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<float[]>(), It.IsAny<int>()))
                .Callback(() => calls.Add("Analyze"))
                .ReturnsAsync(new List<DetectedNote>());
            var service = CreateService();

            await service.RunAsync(ShortScore(), 0, clickDuringTake: true, new ScoringParameters(), CancellationToken.None);

            Assert.Equal(1, calls.Count(c => c == "StartClick"));
            Assert.True(calls.IndexOf("CountIn") < calls.IndexOf("StartClick"),
                "StartClick should happen after the count-in");
            Assert.True(calls.IndexOf("MetronomeStop") < calls.IndexOf("Analyze"),
                "Metronome should be stopped before the analyzer runs");
        }

        [Fact]
        public async Task RunAsync_NoClick_DoesNotStartClick()
        {
            var service = CreateService();

            await service.RunAsync(ShortScore(), 0, clickDuringTake: false, new ScoringParameters(), CancellationToken.None);

            _metronome.Verify(m => m.StartClick(It.IsAny<float>()), Times.Never);
            Assert.Equal(PracticeState.Completed, service.State);
        }

        [Fact]
        public async Task RequestStop_EndsTakeEarly_StillAnalyzes()
        {
            // 30 s of notes: without the early stop this test would take > 30 s.
            var longScore = new MusicScore
            {
                Tempo = 120f,
                Notes = { new Note { MidiNote = 60, StartTime = 0f, Duration = 30f } }
            };
            var service = CreateService();
            service.StateChanged += (_, s) =>
            {
                if (s == PracticeState.Recording)
                    service.RequestStop();
            };
            var stopwatch = Stopwatch.StartNew();

            var result = await service.RunAsync(longScore, 0, false, new ScoringParameters(), CancellationToken.None);

            stopwatch.Stop();
            Assert.True(stopwatch.Elapsed.TotalSeconds < 10, $"Take should stop early, took {stopwatch.Elapsed.TotalSeconds:F1}s");
            _recorder.Verify(r => r.Stop(), Times.Once);
            _analyzer.Verify(a => a.AnalyzeAsync(It.IsAny<float[]>(), It.IsAny<int>()), Times.Once);
            Assert.Equal(PracticeState.Completed, service.State);
            Assert.Same(_analysisResult, result);
        }

        [Fact]
        public async Task Cancellation_DuringCountIn_CleansUp()
        {
            _metronome
                .Setup(m => m.PlayCountInAsync(It.IsAny<float>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .Returns((float _, int _, CancellationToken token) => Task.Delay(Timeout.Infinite, token));
            using var cts = new CancellationTokenSource(50);
            var service = CreateService();
            AnalysisResult? completedResult = null;
            service.Completed += (_, r) => completedResult = r;

            var result = await service.RunAsync(ShortScore(), 0, false, new ScoringParameters(), cts.Token);

            Assert.Null(result);
            Assert.Equal(PracticeState.Cancelled, service.State);
            Assert.Null(completedResult);
            _recorder.Verify(r => r.Stop(), Times.Once);
            _metronome.Verify(m => m.Stop(), Times.AtLeastOnce);
            Assert.False(_recorder.Object.IsRecording);
        }

        [Fact]
        public async Task AnalyzerThrows_RaisesFailed()
        {
            _analyzer
                .Setup(a => a.AnalyzeAsync(It.IsAny<float[]>(), It.IsAny<int>()))
                .ThrowsAsync(new InvalidOperationException("analyzer exploded"));
            var service = CreateService();
            string? failureMessage = null;
            service.Failed += (_, message) => failureMessage = message;

            var result = await service.RunAsync(ShortScore(), 0, false, new ScoringParameters(), CancellationToken.None);

            Assert.Null(result);
            Assert.Equal(PracticeState.Error, service.State);
            Assert.NotNull(failureMessage);
            Assert.Contains("analyzer exploded", failureMessage);
            _metronome.Verify(m => m.Stop(), Times.AtLeastOnce);
            Assert.False(_recorder.Object.IsRecording);
        }

        [Fact]
        public async Task RunAsync_WhileRunning_Throws()
        {
            var releaseCountIn = new TaskCompletionSource();
            _metronome
                .Setup(m => m.PlayCountInAsync(It.IsAny<float>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .Returns(releaseCountIn.Task);
            var service = CreateService();

            var first = service.RunAsync(ShortScore(), 0, false, new ScoringParameters(), CancellationToken.None);
            Assert.Equal(PracticeState.CountIn, service.State);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RunAsync(ShortScore(), 0, false, new ScoringParameters(), CancellationToken.None));

            releaseCountIn.SetResult();
            var result = await first;
            Assert.Same(_analysisResult, result);
        }
    }
}
