using GuitarTrainer.Application.Services;
using GuitarTrainer.Domain;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;
using Moq;
using Xunit;

namespace GuitarTrainer.Application.Tests
{
    public sealed class TrainingSessionServiceTests : IDisposable
    {
        private const int SampleRate = 44100;

        // A pitch fed once before the real test frames so the monitor's window
        // fill can be awaited deterministically; a single frame never passes
        // the debounce threshold, so it cannot affect the state machine.
        private const int PrimeMidi = 1;

        private readonly Mock<IAudioRecorder> _recorder = new();
        private readonly Mock<IRealtimeChordDetector> _chordDetector = new();
        private readonly ScriptedDetector _detector = new();
        private readonly RealtimePitchMonitor _monitor;
        private readonly TrainingSessionService _service;
        private readonly SemaphoreSlim _frameSeen = new(0);

        // Scripted detector: reports whatever pitch the test sets next,
        // independent of the window content. The service's debounce/advance
        // mechanics are what is under test, not YIN.
        private sealed class ScriptedDetector : IRealtimePitchDetector
        {
            public RealtimePitchParameters Parameters { get; set; } = new();

            private volatile int _next = -1;

            public int? Next { set => _next = value ?? -1; }

            public PitchFrame? DetectPitch(ReadOnlySpan<float> window, int sampleRate) =>
                _next < 0 ? null : new PitchFrame { MidiNote = _next, FrequencyHz = 110f, Clarity = 0.9f };
        }

        public TrainingSessionServiceTests()
        {
            _monitor = new RealtimePitchMonitor(_recorder.Object, _detector);
            _service = new TrainingSessionService(_recorder.Object, _monitor, _chordDetector.Object);
        }

        public void Dispose()
        {
            _service.Dispose();
            _monitor.Dispose();
            _frameSeen.Dispose();
        }

        private static MusicScore SingleNoteScore(params int[] midis)
        {
            var score = new MusicScore();
            for (int i = 0; i < midis.Length; i++)
            {
                score.Notes.Add(new Note { MidiNote = midis[i], StartTime = i, Duration = 0.5f });
            }
            return score;
        }

        private static MusicScore ChordThenSingleScore()
        {
            var score = new MusicScore();
            score.Notes.Add(new Note { MidiNote = 60, StartTime = 0f, Duration = 0.5f });
            score.Notes.Add(new Note { MidiNote = 64, StartTime = 0.01f, Duration = 0.5f });
            score.Notes.Add(new Note { MidiNote = 67, StartTime = 1f, Duration = 0.5f });
            return score;
        }

        /// <summary>
        /// Subscribes the frame sync AFTER the service (which subscribes in Start),
        /// so releasing the semaphore guarantees the service already handled the frame.
        /// </summary>
        private void HookFrameSync() => _monitor.PitchDetected += (_, _) => _frameSeen.Release();

        private void FeedRaw(int? midi, int sampleCount)
        {
            _detector.Next = midi;
            _recorder.Raise(r => r.SamplesAvailable += null, _recorder.Object,
                new AudioSamplesEventArgs { Samples = new float[sampleCount], SampleRate = SampleRate });
            Assert.True(_frameSeen.Wait(TimeSpan.FromSeconds(5)), "pitch frame was not processed in time");
        }

        /// <summary>Fills a whole analysis window so subsequent hops each yield one frame.</summary>
        private void PrimeWindow() => FeedRaw(PrimeMidi, RealtimePitchMonitor.WindowSize);

        /// <summary>Feeds one hop: exactly one detector frame (null = pitch lost).</summary>
        private void FeedFrame(int? midi) => FeedRaw(midi, RealtimePitchMonitor.HopSize);

        private void RaiseActive(params int[] midis) =>
            _chordDetector.Raise(d => d.ActiveNotesChanged += null, _chordDetector.Object,
                new ActiveNotesEventArgs { MidiNotes = midis });

        [Fact]
        public void Start_StartsRecorderAndChordDetector_RaisesBeatChanged0()
        {
            var beatChanges = new List<int>();
            _service.BeatChanged += (_, i) => { lock (beatChanges) beatChanges.Add(i); };

            _service.Start(SingleNoteScore(60, 64), deviceNumber: 3);

            _recorder.Verify(r => r.Start(3), Times.Once);
            _chordDetector.Verify(d => d.Start(), Times.Once);
            Assert.Equal(new[] { 0 }, beatChanges);
            Assert.Equal(0, _service.CurrentBeatIndex);
            Assert.True(_service.IsRunning);
            Assert.Equal(2, _service.Beats.Count);
        }

        [Fact]
        public void SingleNote_DebouncedCorrectPitch_Advances()
        {
            var results = new List<TrainingNoteEventArgs>();
            _service.NoteResult += (_, e) => { lock (results) results.Add(e); };

            _service.Start(SingleNoteScore(60, 64), 0);
            HookFrameSync();
            PrimeWindow();

            FeedFrame(60);
            FeedFrame(60);

            Assert.Equal(1, _service.CurrentBeatIndex);
            lock (results)
            {
                Assert.Contains(results, r => r.IsCorrect && r.MidiNote == 60);
            }
        }

        [Fact]
        public void SingleNote_OneFrameOnly_DoesNotAdvance()
        {
            var beatChanges = new List<int>();
            _service.BeatChanged += (_, i) => { lock (beatChanges) beatChanges.Add(i); };

            _service.Start(SingleNoteScore(60, 64), 0);
            HookFrameSync();
            PrimeWindow();

            FeedFrame(60);
            FeedFrame(null); // pitch lost before the debounce threshold

            Assert.Equal(0, _service.CurrentBeatIndex);
            lock (beatChanges)
            {
                Assert.Equal(new[] { 0 }, beatChanges);
            }
        }

        [Fact]
        public void SingleNote_WrongPitchStable_RaisesWrongNoResetNoAdvance()
        {
            var results = new List<TrainingNoteEventArgs>();
            _service.NoteResult += (_, e) => { lock (results) results.Add(e); };

            _service.Start(SingleNoteScore(60, 64), 0);
            HookFrameSync();
            PrimeWindow();

            FeedFrame(62);
            FeedFrame(62);

            lock (results)
            {
                Assert.Contains(results, r => !r.IsCorrect && r.MidiNote == 62);
            }
            Assert.Equal(0, _service.CurrentBeatIndex);

            // progress was not reset — the right note still advances
            FeedFrame(60);
            FeedFrame(60);

            Assert.Equal(1, _service.CurrentBeatIndex);
        }

        [Fact]
        public void Chord_AllNotesWithinWindow_Advances()
        {
            var results = new List<TrainingNoteEventArgs>();
            _service.NoteResult += (_, e) => { lock (results) results.Add(e); };

            _service.Start(ChordThenSingleScore(), 0);

            RaiseActive(60);
            Assert.Equal(0, _service.CurrentBeatIndex);

            RaiseActive(60, 64);

            Assert.Equal(1, _service.CurrentBeatIndex);
            lock (results)
            {
                Assert.Contains(results, r => r.IsCorrect && r.MidiNote == 60);
                Assert.Contains(results, r => r.IsCorrect && r.MidiNote == 64);
            }
        }

        [Fact]
        public void Chord_SpreadBeyondWindow_DoesNotAdvance()
        {
            _service.Start(ChordThenSingleScore(), 0);

            RaiseActive(60);
            Thread.Sleep((int)(TrainingConstants.ChordAccumulationWindowSeconds * 1000) + 150);
            RaiseActive(64); // first note no longer active and now outside the window

            Assert.Equal(0, _service.CurrentBeatIndex);

            // both sounding within the window afterwards → advance
            RaiseActive(60, 64);

            Assert.Equal(1, _service.CurrentBeatIndex);
        }

        [Fact]
        public void Chord_WrongActiveNote_RaisesWrongKeepsWaiting()
        {
            var results = new List<TrainingNoteEventArgs>();
            _service.NoteResult += (_, e) => { lock (results) results.Add(e); };

            _service.Start(ChordThenSingleScore(), 0);

            RaiseActive(70);

            lock (results)
            {
                Assert.Contains(results, r => !r.IsCorrect && r.MidiNote == 70);
            }
            Assert.Equal(0, _service.CurrentBeatIndex);
            Assert.True(_service.IsRunning);
        }

        [Fact]
        public void LastBeat_Completed_StopsRecorderDiscardsTake()
        {
            _recorder.Setup(r => r.IsRecording).Returns(true);
            _recorder.Setup(r => r.Stop()).Returns(new RecordedTake());

            bool completed = false;
            _service.Completed += (_, _) => completed = true;

            _service.Start(SingleNoteScore(60), 0);
            HookFrameSync();
            PrimeWindow();

            FeedFrame(60);
            FeedFrame(60);

            Assert.True(completed);
            Assert.False(_service.IsRunning);
            _recorder.Verify(r => r.Stop(), Times.Once);
            _chordDetector.Verify(d => d.Stop(), Times.Once);
        }

        [Fact]
        public void Stop_Idempotent_UnsubscribesAndStopsDevices()
        {
            _recorder.Setup(r => r.IsRecording).Returns(true);
            _recorder.Setup(r => r.Stop()).Returns(new RecordedTake());

            _service.Start(SingleNoteScore(60, 64), 0);

            _service.Stop();
            _service.Stop();

            _recorder.Verify(r => r.Stop(), Times.Once);
            _chordDetector.Verify(d => d.Stop(), Times.Once);
            Assert.False(_service.IsRunning);
            Assert.Equal(-1, _service.CurrentBeatIndex);
        }
    }
}
