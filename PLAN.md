# Guitar Trainer — v1 Completion Plan

## Overview

Guitar Trainer is a WPF (.NET 8) desktop app that scores a guitar performance
against a reference score using Spotify's Basic Pitch ONNX model. Today it is a
one-shot analyzer: the user browses for a MIDI file and an audio recording,
clicks Analyze, and sees an overall score plus two piano-roll canvases
("Expected Notes" vs "Detected Notes").

This plan turns it into a v1 **practice trainer**: the user picks a built-in
exercise (or loads a MIDI/MusicXML file), presses Record, hears a 4-beat
count-in and a metronome click, plays along on a real guitar via microphone
while a playhead cursor tracks position, and gets an immediate score with
per-note feedback shown on the piano roll and on a new fretboard view.

Architecture is clean-layered with constructor DI (Microsoft.Extensions.DependencyInjection,
composition root in `src/GuitarTrainer.UI/App.xaml.cs::ConfigureServices`):
- `GuitarTrainer.Domain` — models (`Note`, `MusicScore`, `DetectedNote`,
  `AnalysisResult`, `ScoringParameters`), interfaces (`IAudioAnalyzer`,
  `IScoreParser`, `IScoringEngine`), and `ScoringEngine`.
- `GuitarTrainer.Application` — orchestration (`PerformanceAnalysisService`).
- `GuitarTrainer.Infrastructure` — NAudio, DryWetMidi, ONNX Runtime
  (`BasicPitch/BasicPitchAudioAnalyzer.cs`, `FileIO/MidiScoreParser.cs`,
  `FileIO/CompositeScoreParser.cs`, `FileIO/TestMidiGenerator.cs`).
- `GuitarTrainer.UI` — single `MainWindow` in **code-behind style (no MVVM —
  keep it that way)**, piano-roll renderer in
  `Controls/NoteVisualizationControl.cs` (a plain class wrapping a `Canvas`,
  not a UserControl — new controls should follow the same idiom).

Philosophy: keep the working detection pipeline untouched unless a step says
otherwise; new capability lands behind Domain interfaces registered in the
composition root; UI stays thin, with orchestration logic in Application so it
is unit-testable. The `basic-pitch/` and `basic-pitch-experiment/` folders are
reference-only third-party code — NEVER import from or reference them.

## Tech stack & conventions

- Stack: .NET 8, WPF (net8.0-windows, UI project only), NAudio 2.2.1,
  Melanchall.DryWetMidi 7.0.2, Microsoft.ML.OnnxRuntime 1.16.3,
  Microsoft.Extensions.DependencyInjection 7.0.0.
- Testing: xUnit 2.4.2 + Moq 4.20.69 + Microsoft.NET.Test.Sdk 17.5.0 (already
  referenced by `tests/GuitarTrainer.{Domain,Application,Infrastructure}.Tests`,
  all included in `GuitarTrainer.sln`). Slow tests that run the real ONNX model
  get `[Trait("Category", "Integration")]`.
- Structure: new Domain interfaces in `src/GuitarTrainer.Domain/Interfaces/`,
  new Domain services in `src/GuitarTrainer.Domain/Services/`, audio
  infrastructure in `src/GuitarTrainer.Infrastructure/Audio/` (new folder),
  exercises in `src/GuitarTrainer.Infrastructure/Exercises/` (new folder),
  UI controls in `src/GuitarTrainer.UI/Controls/`.
- Conventions: C# standard naming, nullable-aware, no new NuGet packages unless
  a step says so. Keep comment density minimal, matching existing code.
- Environment: Windows + PowerShell. `dotnet build` / `dotnet test` work and
  agents run them. WPF UI project only builds on Windows.
- Base branch: main

## Workflow rules (every step, every agent)
1. Before starting any step: check out main and `git pull` to ensure the
   latest merged state. Then branch off it: `step-NN-short-slug` (e.g. `step-03-user-auth`).
2. Commit messages: one line, imperative summary of the change. No bodies, no footers.
3. Soft TDD: write the tests from the step's Test cases section FIRST, then implement
   until they pass. Writing the tests may be its own commit, but only when the step
   has more than 15 test cases; otherwise commit tests and implementation together.
4. Test execution is tiered. For T1 and T2 steps, the implementing agent runs the
   tests itself and iterates to green. For T3 steps, work splits into two phases:
   - **Implement phase** (the T3 session): write the tests and the implementation.
     Running tests is FORBIDDEN in any form — full suite, filtered subset, or a
     single test, directly or via build/watch tasks that trigger them. Compiling or
     linting is allowed only where it does not execute tests. Commit, push the
     branch, report what was built and stop. No PR.
   - **Stabilise phase** (a separate, cheaper session, started by the orchestrator
     with "Stabilise step NN"): check out the step branch, run the tests, iterate
     to green under the circuit breaker (rule 5). Fix mechanically — wiring, typos,
     off-by-ones, missing setup. Do NOT redesign the implementation; if failures
     trace back to an architectural decision, note it in the PR instead. Once done,
     continue with rules 6–9 (verification, PR, checkbox).
   In a batched run, a T3 step therefore ends the batch after its implement phase —
   the orchestrator must launch the stabilise pass separately.
5. Circuit breaker: while iterating to green, stop iterating after 10 full
   run-diagnose-fix cycles, or after 5 consecutive attempts on the same failing
   test without progress. On tripping: commit what you have and STILL open the PR
   per rule 7, but the PR description must begin with a prominent warning line —
   `⚠️ TESTS FAILING` — followed by the list of failing tests and your best
   hypothesis for each. Never delete, skip, or weaken a test to get to green.
   To keep iteration cheap: re-run only the currently failing tests with
   minimal-verbosity flags while iterating; run the full suite exactly once at
   the end.
6. Before opening the PR, run every command in the step's Verification section and
   ensure all pass. Opening a PR with failing checks is allowed only via the
   circuit breaker path in rule 5, with the warning header.
7. Open a PR against main using GitHub (`gh pr create`). The PR description
   must contain:
   - **Summary** — full prose summary of what changed and why
   - **Manual verification** — a numbered checklist of concrete actions the reviewer
     performs to confirm the change: exact URLs/pages to browse to, specific UI
     elements to interact with and what to expect, or exact commands to run and
     their expected output
8. Stop after the PR is open. Do not merge. Do not start the next step unless
   explicitly instructed to continue.
9. As part of each step's changes, tick the step's checkbox in the PLAN.md Step index
   (`[ ]` → `[x]`). This ships in the step's own PR.
10. Source of truth for which step to implement next: existing `step-NN-*` branches
   (local and remote) are the PRIMARY record of progress — the highest-numbered
   step branch is the last step started. Then verify inside that branch: check out
   or inspect it, and confirm its own step's checkbox is ticked in PLAN.md there.
   (Checkboxes on main lag behind until PRs merge — that is expected,
   not a mismatch.) If consistent, the next step is highest branch number + 1.
   On any real inconsistency — the latest branch's checkbox unticked inside that
   branch, gaps in step branch numbering, a checkbox ticked on main
   with no corresponding branch or merged PR, or a T3 step branch that exists but
   has no PR (it may be awaiting its stabilise phase) — STOP and ask the
   orchestrator before doing anything.
11. Batched runs: when instructed to implement several steps in one go, still create
   each branch off main, then merge the previous step's branch into it
   before starting work (this carries all prior steps' code and enforces sequence).
   All PRs open against main. The orchestrator merges PRs in step order
   using merge commits (not squash), so each later PR's diff collapses to only its
   own changes once its predecessors are merged.

## Step index
| Done | # | Step | Tier | Depends on | Risk |
|------|----|------------------------------------------|------|------------|-----------------------|
| [x]  | 01 | Test foundation & build hygiene          | T1   | —          | CLAUDE.md change       |
| [x]  | 02 | Exercise model & built-in library        | T1   | 01         | —                      |
| [x]  | 03 | Microphone recording service             | T2   | 01         | external device (mic)  |
| [x]  | 04 | Metronome & count-in click track         | T2   | 03         | audio output device    |
| [x]  | 05 | Practice loop vertical slice             | T3   | 02,03,04   | slow integration test  |
| [x]  | 06 | Fretboard mapper (string/fret assignment)| T2   | 05         | —                      |
| [x]  | 07 | Fretboard view control                   | T2   | 06         | —                      |
| [x]  | 08 | MusicXML parser                          | T2   | 05         | —                      |
| [x]  | 09 | Per-note results & feedback panel        | T1   | 07         | —                      |
| [ ]  | 10 | Settings persistence & UX cleanup        | T1   | 09         | config/env (settings)  |
| [ ]  | 11 | Realtime YIN pitch detection & live display | T2 | 03 (parallel-safe with 09–10) | external device (mic) |
| [ ]  | 12 | Training mode (step-through by beat)     | T3   | 11         | external device (mic), realtime concurrency |

## Steps

---
### Step 01 — Test foundation & build hygiene
**Tier:** T1  **Depends on:** —
**Risk flags:** config change (CLAUDE.md rewrite)

**Goal:** The three empty test projects contain real passing tests for the
existing Domain layer; `dotnet test` on the solution is green; CLAUDE.md
reflects the actual (Windows/PowerShell) build environment; two small latent
defects are fixed.

**Scope:** IN: unit tests for existing `ScoringEngine`, `Note`, `MusicScore`,
`TimeSignature`; CLAUDE.md update; csproj glob fix; `MidiScoreParser.Title`
fix. OUT: any new features, any changes to `BasicPitchAudioAnalyzer`, any UI
changes.

**Implementation guide:**
- CLAUDE.md: remove the WSL/"user runs dotnet manually" sections; state that
  development is on Windows, agents run `dotnet build` and
  `dotnet test GuitarTrainer.sln` themselves from PowerShell; keep the
  basic-pitch reference-only rule and build/run commands. Add: "Implementation
  steps are defined in PLAN.md. Read ONLY its Workflow rules section and your
  own `### Step NN` block — do not read the whole plan. Follow the Workflow
  rules exactly."
- `src/GuitarTrainer.UI/GuitarTrainer.UI.csproj`: delete the dead
  `<None Update="basic-pitch\**\*">` item group (path doesn't exist; the real
  model copy lives in the Infrastructure csproj).
- `src/GuitarTrainer.Infrastructure/FileIO/MidiScoreParser.cs`: `Title` is set
  from `midiFile.OriginalFormat.ToString()` (yields e.g. "SingleTrack"); set it
  to `Path.GetFileNameWithoutExtension(filePath)` instead (stream overload:
  keep a sensible default like "Untitled").
- Tests go in `tests/GuitarTrainer.Domain.Tests/` (e.g. `ScoringEngineTests.cs`,
  `NoteTests.cs`, `MusicScoreTests.cs`) and
  `tests/GuitarTrainer.Infrastructure.Tests/MidiScoreParserTests.cs` (use
  `Infrastructure/FileIO/TestMidiGenerator.cs` to generate a temp MIDI file,
  parse it back, assert Title == file name and note count > 0).
- `ScoringEngine.AnalyzePerformance(MusicScore, List<DetectedNote>, ScoringParameters)`
  matches expected notes to detected notes of identical MIDI pitch within
  `ScoringParameters.MaxTimingTolerance`. Build helpers to construct a
  `MusicScore` from `(midi, start, dur)` tuples and `DetectedNote` lists.
  Use `ScoringParameters` defaults; assert with tolerance (`Assert.InRange` /
  `Assert.Equal(x, y, precision)`) rather than exact floats.

**Test cases:**
- Unit: `PerfectPerformance_ScoresNearOne` — 4 expected notes, detected notes at identical pitch/time → OverallScore ≥ 0.95, 4 matches, 0 missed, 0 extra.
- Unit: `MissedNote_ReducesCoverage` — 4 expected, 3 detected (one absent) → exactly 1 in missed list, OverallScore < perfect-case score.
- Unit: `ExtraNote_ListedAsUnmatched` — 2 expected, 3 detected (one at a pitch not in score) → 1 unmatched detected note.
- Unit: `WrongOctave_DoesNotMatch` — expected MIDI 60, detected MIDI 72 at same time → 0 matches (pitch match is exact).
- Unit: `TimingOffset_WithinTolerance_Matches` — detected note offset by half of MaxTimingTolerance → matches, timing quality below Perfect.
- Unit: `TimingOffset_BeyondTolerance_DoesNotMatch` — offset = 2× MaxTimingTolerance → no match.
- Unit: `EmptyDetected_ScoresZeroMatches` — 4 expected, 0 detected → 0 matches, all missed, no exception.
- Unit: `EmptyScore_NoCrash` — 0 expected, 2 detected → no exception, 2 extra notes.
- Unit: `NoteName_MiddleC` — `new Note { MidiNote = 60 }.NoteName == "C4"`; also MIDI 69 → "A4", MIDI 40 → "E2".
- Unit: `NoteFrequency_A440` — MIDI 69 → 440 Hz ± 0.01.
- Unit: `MusicScore_Duration_IsMaxEndTime` — notes ending at 2.0 and 3.5 → Duration 3.5; empty score → 0.
- Unit: `GetChords_GroupsSimultaneousNotes` — 3 notes at t=1.0 (within 50 ms) + 1 note at t=2.0 → 2 chords of sizes 3 and 1.
- Unit: `BeatDuration_4_4_At120Bpm` — `new TimeSignature(4,4).BeatDuration(120) == 0.5`.
- Unit: `MidiRoundTrip_TitleIsFileName` — TestMidiGenerator writes `scale_test.mid` to temp dir; MidiScoreParser parses it → Title == "scale_test", Notes.Count > 0.

**Acceptance criteria:**
- [ ] `dotnet test GuitarTrainer.sln` passes with ≥ 14 tests across Domain.Tests and Infrastructure.Tests
- [ ] CLAUDE.md no longer says dotnet can't run; contains the PLAN.md pointer paragraph
- [ ] UI csproj has no `basic-pitch\**` glob; solution still builds

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --verbosity quiet
# iterate on a subset:
dotnet test tests/GuitarTrainer.Domain.Tests --filter "FullyQualifiedName~ScoringEngineTests" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Run `dotnet test GuitarTrainer.sln` — expect all tests green.
2. Run `dotnet run --project src/GuitarTrainer.UI/GuitarTrainer.UI.csproj` — app starts as before; File → Generate Test MIDI, load it, confirm the window/log shows the file name as the score title.

---
### Step 02 — Exercise model & built-in library
**Tier:** T1  **Depends on:** 01
**Risk flags:** none

**Goal:** A built-in library of 6 exercises (scales, chords, melodies) exists
as in-memory `MusicScore` objects behind an `IExerciseProvider` interface,
registered in DI. No UI yet (step 05 wires it).

**Scope:** IN: Domain model + interface, Infrastructure provider, DI
registration, tests. OUT: UI changes, MIDI file export of exercises.

**Implementation guide:**
- New file `src/GuitarTrainer.Domain/Models/Exercise.cs`:
  ```csharp
  public enum ExerciseCategory { Scale, Chords, Melody }
  public enum ExerciseDifficulty { Beginner, Intermediate, Advanced }
  public class Exercise {
      public string Id { get; init; } = "";        // stable slug, e.g. "c-major-scale"
      public string Name { get; init; } = "";
      public ExerciseCategory Category { get; init; }
      public ExerciseDifficulty Difficulty { get; init; }
      public string Description { get; init; } = "";
      public MusicScore Score { get; init; } = new();
  }
  ```
- New file `src/GuitarTrainer.Domain/Interfaces/IExerciseProvider.cs`:
  `IReadOnlyList<Exercise> GetAll(); Exercise? GetById(string id);`
- New file `src/GuitarTrainer.Infrastructure/Exercises/BuiltInExerciseProvider.cs`.
  Build scores in code (do NOT round-trip through MIDI; `TestMidiGenerator` is
  only a reference for note-sequence patterns). Helper:
  `AddQuarterNotes(MusicScore s, int[] midi)` computing
  `StartTime = i * 60f/Tempo`, `Duration = 60f/Tempo * 0.9f`.
  Exercises (guitar-range pitches; E2 = MIDI 40):
  1. `c-major-scale` — Scale, Beginner, 80 BPM: MIDI 48,50,52,53,55,57,59,60 ascending then 59,57,55,53,52,50,48 descending (15 notes).
  2. `a-minor-pentatonic` — Scale, Beginner, 80 BPM: 45,48,50,52,55,57 up then back down (11 notes).
  3. `e-minor-pentatonic` — Scale, Intermediate, 100 BPM: 40,43,45,47,50,52 up/down (11 notes).
  4. `open-chords-g-c-d` — Chords, Beginner, 70 BPM: whole-bar strums, one chord per measure, chord tones as simultaneous notes (same StartTime, Duration = full bar): G (43,47,50,55,59), C (48,52,55,60,64), D (50,57,62,66), repeat G. 4 measures at 4/4.
  5. `twinkle-twinkle` — Melody, Beginner, 90 BPM: 48,48,55,55,57,57,55(half),53,53,52,52,50,50,48(half) — half notes get Duration = 2 beats.
  6. `ode-to-joy` — Melody, Intermediate, 90 BPM: 52,52,53,55,55,53,52,50,48,48,50,52,52(dotted),50,50(half).
  Set `Title`, `Tempo`, `TimeSignature` on each score.
- Register in `src/GuitarTrainer.UI/App.xaml.cs::ConfigureServices`:
  `services.AddSingleton<IExerciseProvider, BuiltInExerciseProvider>();`
- Tests in `tests/GuitarTrainer.Infrastructure.Tests/BuiltInExerciseProviderTests.cs`.

**Test cases:**
- Unit: `GetAll_ReturnsSixExercises` — count == 6, all Ids unique and non-empty.
- Unit: `GetById_KnownId_ReturnsExercise` — "c-major-scale" → non-null, Category Scale.
- Unit: `GetById_UnknownId_ReturnsNull` — "nope" → null.
- Unit: `AllScores_HaveNotesAndPositiveTempo` — every exercise: Notes.Count > 0, Tempo > 0, Duration > 0.
- Unit: `CMajorScale_PitchSequenceCorrect` — first 8 MIDI values are 48,50,52,53,55,57,59,60; note starts strictly increasing by 60/80 s.
- Unit: `ChordExercise_HasSimultaneousNotes` — "open-chords-g-c-d": at least one group of ≥4 notes sharing a StartTime.
- Unit: `AllNotes_InGuitarRange` — every note MIDI between 40 and 84.

**Acceptance criteria:**
- [ ] `IExerciseProvider` resolvable from DI; 6 exercises with correct categories
- [ ] All new tests pass; existing tests still green

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --verbosity quiet
dotnet test tests/GuitarTrainer.Infrastructure.Tests --filter "FullyQualifiedName~BuiltInExerciseProvider" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Run `dotnet test GuitarTrainer.sln` — all green.
2. Run the app — starts normally (DI registration didn't break startup).

---
### Step 03 — Microphone recording service
**Tier:** T2  **Depends on:** 01 (parallel-safe with 02 — different files, except one DI line in App.xaml.cs)
**Risk flags:** external device (microphone)

**Goal:** The app can enumerate input devices and record microphone audio,
returning a 22050 Hz mono float buffer ready for `BasicPitchAudioAnalyzer`,
and saving a WAV copy of each take for debugging.

**Scope:** IN: `IAudioRecorder` interface, NAudio implementation, PCM/resample
helpers + tests, DI registration. OUT: any UI, metronome, analysis wiring.

**Implementation guide:**
- New file `src/GuitarTrainer.Domain/Interfaces/IAudioRecorder.cs`:
  ```csharp
  public record AudioInputDevice(int DeviceNumber, string Name);
  public class RecordedTake {
      public float[] Samples { get; init; } = Array.Empty<float>(); // mono
      public int SampleRate { get; init; }                          // always 22050
      public string? SavedFilePath { get; init; }
      public float Duration => Samples.Length / (float)SampleRate;
  }
  public interface IAudioRecorder : IDisposable {
      IReadOnlyList<AudioInputDevice> GetInputDevices();
      void Start(int deviceNumber);   // throws InvalidOperationException if already recording
      RecordedTake Stop();            // throws if not recording
      bool IsRecording { get; }
      event EventHandler<float>? LevelChanged;  // peak abs sample per buffer, 0..1 (for a UI meter)
  }
  ```
- New file `src/GuitarTrainer.Infrastructure/Audio/NAudioRecorder.cs`:
  - Enumerate with `WaveInEvent.DeviceCount` / `WaveInEvent.GetCapabilities(i)`.
  - Record with `WaveInEvent { DeviceNumber, WaveFormat = new WaveFormat(44100, 16, 1), BufferMilliseconds = 50 }`.
  - `DataAvailable` fires on a background thread: convert bytes → floats and
    append to a `List<float>` under a lock; raise `LevelChanged` with the
    buffer's peak.
  - `Stop()`: `StopRecording()`, wait for `RecordingStopped`, resample 44100 →
    22050 (see helper below), write the 22050 mono result to
    `%LOCALAPPDATA%\GuitarTrainer\takes\take-yyyyMMdd-HHmmss.wav` via
    `WaveFileWriter` (`WaveFormat.CreateIeeeFloatWaveFormat(22050, 1)`), return
    the `RecordedTake`.
  - Some devices reject 44100/16/1 — catch the failure on `StartRecording`,
    retry once with the device's default format
    (`GetCapabilities(i)` channels), downmix to mono by averaging channels.
- New file `src/GuitarTrainer.Infrastructure/Audio/AudioBufferUtils.cs`
  (public static — step 05's tests reuse it):
  - `float[] Pcm16ToFloat(byte[] buffer, int bytesRecorded)`
  - `float[] Resample(float[] input, int fromRate, int toRate)` — wrap input in
    a memory `ISampleProvider` and use `WdlResamplingSampleProvider` (same
    approach as `BasicPitchAudioAnalyzer.LoadAudioFile`, which lives in
    `src/GuitarTrainer.Infrastructure/BasicPitch/BasicPitchAudioAnalyzer.cs` —
    reuse the pattern, don't call into the analyzer).
  - `float[] DownmixToMono(float[] interleaved, int channels)`
- DI in `App.xaml.cs`: `services.AddSingleton<IAudioRecorder, NAudioRecorder>();`
- Pitfall: never touch WPF/UI types here; events fire on non-UI threads and the
  UI (step 05) marshals with Dispatcher.
- Tests target the pure helpers (no real device in CI): `AudioBufferUtilsTests`
  in `tests/GuitarTrainer.Infrastructure.Tests/`.

**Test cases:**
- Unit: `Pcm16ToFloat_KnownBytes` — bytes for Int16 {0, 16384, -16384, 32767} → floats ≈ {0, 0.5, -0.5, ~1.0} (±0.001).
- Unit: `Pcm16ToFloat_RespectsBytesRecorded` — 8-byte array, bytesRecorded=4 → 2 samples.
- Unit: `Resample_HalvesSampleCount` — 44100→22050 on a 44100-sample sine → output length 22050 ± 30.
- Unit: `Resample_PreservesFrequency` — 440 Hz sine, 1 s at 44100 → resampled to 22050: zero-crossing count ≈ 880 ± 10.
- Unit: `Resample_SameRate_ReturnsEquivalent` — 22050→22050 → same length ± 2, correlation with input > 0.99.
- Unit: `DownmixToMono_AveragesChannels` — stereo interleaved {1,0, 0,1} → {0.5, 0.5}.
- Unit: `Recorder_StopWithoutStart_Throws` — `new NAudioRecorder().Stop()` → InvalidOperationException (no device needed).

**Acceptance criteria:**
- [ ] `IAudioRecorder` registered in DI; helper tests green
- [ ] Manual: a real recording produces a WAV in `%LOCALAPPDATA%\GuitarTrainer\takes\` that plays back correctly

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --verbosity quiet
dotnet test tests/GuitarTrainer.Infrastructure.Tests --filter "FullyQualifiedName~AudioBufferUtils" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. `dotnet test GuitarTrainer.sln` — green.
2. (Reviewer with a mic) Confirm the app still starts; full recording check lands with step 05's Record button.

---
### Step 04 — Metronome & count-in click track
**Tier:** T2  **Depends on:** 03
**Risk flags:** audio output device

**Goal:** A metronome service that plays a sample-accurate 4-beat count-in and
an optional continuous click at a given tempo, with a deterministic timing
contract step 05 can anchor the recording timeline to.

**Scope:** IN: `IMetronome` interface, click synthesis, sample-accurate
`ClickSequenceProvider`, NAudio playback wrapper, DI, tests. OUT: UI, recording
integration.

**Implementation guide:**
- New file `src/GuitarTrainer.Domain/Interfaces/IMetronome.cs`:
  ```csharp
  public interface IMetronome : IDisposable {
      /// Plays exactly `beats` clicks at `tempo` BPM; the returned Task
      /// completes when the last beat interval has fully elapsed
      /// (total wall time = beats * 60/tempo seconds from call).
      Task PlayCountInAsync(float tempo, int beats, CancellationToken ct);
      void StartClick(float tempo);   // loops until Stop()
      void Stop();
      float Volume { get; set; }      // 0..1, default 0.5
  }
  ```
- New file `src/GuitarTrainer.Infrastructure/Audio/ClickSequenceProvider.cs` —
  a NAudio `ISampleProvider` (44100 Hz mono float) that is fully deterministic
  and unit-testable without a device:
  - Constructor `(float tempo, int beats, bool accentFirst, bool loop, float volume)`.
  - Click sound: synthesized in code — 30 ms burst, sine at 1500 Hz for the
    accented beat 1, 1000 Hz for other beats, with exponential decay
    `exp(-t/0.008)`; silence until the next beat boundary at
    `beatIndex * 60/tempo` seconds (sample-accurate: compute sample offsets as
    `(long)(beatIndex * 60.0 / tempo * 44100)`).
  - Non-loop mode: `Read` returns 0 after `beats * beatSamples` total samples.
- New file `src/GuitarTrainer.Infrastructure/Audio/NAudioMetronome.cs`
  implementing `IMetronome` with `WaveOutEvent` (+ `Init(provider)`); count-in
  completion via `TaskCompletionSource` on `PlaybackStopped`; guard concurrent
  use; `Stop()` disposes the output.
- **Timing contract for step 05 (state this in code docs):** the caller starts
  the recorder FIRST, then awaits `PlayCountInAsync(tempo, 4, ct)`. Exercise
  time zero = `4 * 60/tempo` seconds into the recording. Output/input device
  latency (~20–50 ms) is absorbed by `ScoringParameters.MaxTimingTolerance`; a
  global latency-calibration offset is a possible future setting, not v1.
- DI: `services.AddSingleton<IMetronome, NAudioMetronome>();`
- Tests: `ClickSequenceProviderTests` in Infrastructure.Tests (pure `Read()`
  calls into a float array — no audio device).

**Test cases:**
- Unit: `CountIn_TotalLength_MatchesBeats` — tempo 120, 4 beats, no loop → total readable samples == 4 * 0.5 * 44100 (±1 sample).
- Unit: `Clicks_AtBeatBoundaries` — tempo 120: RMS over 30 ms windows at offsets 0, 0.5, 1.0, 1.5 s > 0.01; RMS in windows centered between beats (e.g. 0.25 s) < 0.001.
- Unit: `FirstBeat_IsAccented` — dominant frequency in first click ≈ 1500 Hz vs ≈ 1000 Hz in second (compare zero-crossing rates of the two click windows).
- Unit: `LoopMode_ContinuesPastBeats` — loop=true, read 10 s of samples at tempo 60 → clicks present near 8.0 s and 9.0 s.
- Unit: `Volume_ScalesAmplitude` — same provider at volume 1.0 vs 0.25 → peak amplitude ratio ≈ 4 (±20%).
- Unit: `ReadAfterEnd_ReturnsZero` — non-loop, after exhausting samples, `Read` returns 0.

**Acceptance criteria:**
- [ ] Provider tests green; `IMetronome` registered in DI; app still starts
- [ ] Manual: count-in audibly plays 4 clicks at the right tempo with an accented first beat

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --verbosity quiet
dotnet test tests/GuitarTrainer.Infrastructure.Tests --filter "FullyQualifiedName~ClickSequenceProvider" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. `dotnet test GuitarTrainer.sln` — green.
2. App starts normally (full audible check lands with step 05's Record button).

---
### Step 05 — Practice loop vertical slice
**Tier:** T3  **Depends on:** 02, 03, 04
**Risk flags:** slow integration test (real ONNX inference); microphone + speaker at runtime

**Goal:** The core v1 experience works end to end: pick a built-in exercise,
press Record, hear the count-in (+ optional click during the take), play while
a playhead cursor moves over the Expected Notes canvas, recording auto-stops,
the take is analyzed, and results display exactly like today's file-based flow.

**Scope:** IN: `PracticeSessionService` (Application), MainWindow practice UI
(exercise picker, device picker, Record/Stop button, level meter, click
toggle, cursor), integration test with synthesized audio. OUT: fretboard
(steps 06–07), MusicXML (08), per-note feedback panel (09), settings
persistence (10).

**Implementation guide:**
- **Orchestration lives in Application so it is unit-testable with Moq; the
  UI stays a thin shell.** New file
  `src/GuitarTrainer.Application/Services/PracticeSessionService.cs`:
  ```csharp
  public enum PracticeState { Idle, CountIn, Recording, Analyzing, Completed, Cancelled, Error }
  public class PracticeSessionService {
      public PracticeSessionService(IAudioRecorder recorder, IMetronome metronome,
          PerformanceAnalysisService analysis);
      public PracticeState State { get; }
      public event EventHandler<PracticeState>? StateChanged;
      public event EventHandler<AnalysisResult>? Completed;
      public event EventHandler<string>? Failed;
      // Runs the whole take; returns the result (also raised via Completed).
      public Task<AnalysisResult?> RunAsync(MusicScore score, int deviceNumber,
          bool clickDuringTake, ScoringParameters scoringParams, CancellationToken ct);
      public void RequestStop();   // early manual stop -> proceeds to analysis
  }
  ```
  `RunAsync` sequence:
  1. `recorder.Start(deviceNumber)`; State→CountIn.
  2. `await metronome.PlayCountInAsync(score.Tempo, 4, ct)` (count-in duration
     `tCountIn = 4 * 60f/score.Tempo`).
  3. State→Recording; if `clickDuringTake` → `metronome.StartClick(score.Tempo)`.
  4. Wait until `score.Duration + 1.5f` seconds have elapsed since the end of
     the count-in (use `Task.Delay` against a `Stopwatch` started at step 2's
     completion; poll for `RequestStop`/ct every ~100 ms).
  5. `metronome.Stop(); var take = recorder.Stop();` State→Analyzing.
  6. Trim: `int skip = (int)(tCountIn * take.SampleRate);` — samples before
     `skip` are the count-in; pass `take.Samples[skip..]` to
     `analysis.AnalyzePerformanceAsync(score, trimmed, 22050, scoringParams)`
     (this overload exists in
     `src/GuitarTrainer.Application/Services/PerformanceAnalysisService.cs`).
  7. State→Completed; raise `Completed`. On `OperationCanceledException`:
     stop metronome+recorder, State→Cancelled, return null. On any other
     exception: cleanup, State→Error, raise `Failed(message)`.
  - Guard reentrancy (throw if State != Idle/Completed/Cancelled/Error).
- **Check the buffer path:** `BasicPitchAudioAnalyzer.AnalyzeAsync(float[], int)`
  (in `src/GuitarTrainer.Infrastructure/BasicPitch/BasicPitchAudioAnalyzer.cs`)
  currently throws unless sampleRate == 22050 — confirm the 22050 path actually
  runs the same normalization (`CheckAudioNormalization`) + windowed inference
  as the file path; fix it if it short-circuits or skips normalization.
- **MainWindow** (`src/GuitarTrainer.UI/MainWindow.xaml{,.cs}`): add to the
  left panel, above the existing Browse controls, a "Practice" GroupBox:
  exercise ComboBox (from `IExerciseProvider.GetAll()`, display Name), input
  device ComboBox (from `IAudioRecorder.GetInputDevices()`), "Click during
  take" CheckBox (default on), Record/Stop toggle Button, a thin ProgressBar
  as mic level meter (fed by `LevelChanged`, marshal via
  `Dispatcher.BeginInvoke`). Selecting an exercise renders its notes into the
  existing Expected Notes canvas (same call path the file-based flow uses) and
  clears Detected. Record click → build `ScoringParameters` from the existing
  Difficulty combo (same mapping the Analyze button uses) → `RunAsync` on a
  background task. Status bar text follows StateChanged ("Count-in…",
  "Recording… play now!", "Analyzing…").
  - **Playhead cursor:** a `Line` overlay added to the Expected Notes canvas,
    driven by a `DispatcherTimer` (30 ms) reading a `Stopwatch` anchored when
    State becomes Recording; x = time * pixelsPerSecond — reuse the exact
    time→x scaling `NoteVisualizationControl` uses (extract a public
    `TimeToX(float t)` helper on it if needed). Timer stops and line hides on
    any terminal state.
  - Keep ALL existing file-based flow working unchanged (Browse Score/Audio +
    Analyze must behave exactly as before).
  - Disable Practice controls while State not Idle-like; Record button becomes
    "Stop" during CountIn/Recording and calls `RequestStop`.
- DI: `services.AddSingleton<PracticeSessionService>();` — note
  `PerformanceAnalysisService` is already registered.
- **Synthesized-take integration test** (proves the pipeline without a mic):
  new `tests/GuitarTrainer.Infrastructure.Tests/EndToEndPipelineTests.cs`,
  `[Trait("Category","Integration")]`. Synthesize a pluck-like tone per note
  (NOT a pure sine — Basic Pitch under-detects pure sines; use a decaying sum
  of 4 harmonics: `0.6*sin(2πf t) + 0.25*sin(4πf t) + 0.1*sin(6πf t) + 0.05*sin(8πf t)`,
  envelope `exp(-3t)`, note frequency from `Note.Frequency`) at each note of
  the `c-major-scale` exercise into a 22050 Hz buffer, run the real
  `BasicPitchAudioAnalyzer` (model file is copied to test output via the
  Infrastructure csproj glob; construct the analyzer the same way
  `App.xaml.cs` does), then `ScoringEngine`. Assert loosely to avoid
  flakiness: ≥ 8 of 15 expected notes matched, OverallScore > 0.3.
- Unit tests for `PracticeSessionService` in
  `tests/GuitarTrainer.Application.Tests/PracticeSessionServiceTests.cs` with
  Moq for `IAudioRecorder`/`IMetronome` and a real
  `PerformanceAnalysisService` built on a mocked `IAudioAnalyzer` +
  `IScoringEngine` + `IScoreParser`. Use a short fake score (Duration ~0.2 s)
  so the take-window wait is fast.

**Test cases:**
- Unit: `RunAsync_HappyPath_TransitionsThroughStates` — mocked deps → StateChanged sequence CountIn, Recording, Analyzing, Completed; Completed event carries the analysis result.
- Unit: `RunAsync_StartsRecorderBeforeCountIn` — Moq `MockSequence`: `recorder.Start` invoked before `metronome.PlayCountInAsync`.
- Unit: `RunAsync_TrimsCountInSamples` — recorder returns a take of known length at 22050 with tempo 120 (count-in 2.0 s → 44100 samples); capture the buffer passed to `IAudioAnalyzer.AnalyzeAsync(float[],int)` → length == takeLength − 44100.
- Unit: `RunAsync_ClickDuringTake_StartsAndStopsClick` — clickDuringTake=true → `StartClick` called once after count-in, `Stop` called before analyzer runs.
- Unit: `RunAsync_NoClick_DoesNotStartClick` — clickDuringTake=false → `StartClick` never called.
- Unit: `RequestStop_EndsTakeEarly_StillAnalyzes` — call RequestStop shortly after Recording state → recorder.Stop called, analysis still runs, final state Completed.
- Unit: `Cancellation_DuringCountIn_CleansUp` — cancel token during count-in → recorder stopped/cleaned up, metronome stopped, state Cancelled, no Completed event.
- Unit: `AnalyzerThrows_RaisesFailed` — analyzer mock throws → state Error, Failed raised with message, recorder/metronome stopped.
- Unit: `RunAsync_WhileRunning_Throws` — second RunAsync while first in flight → InvalidOperationException.
- Integration: `SynthesizedScale_ScoresAboveFloor` — synthesized c-major-scale take through real ONNX analyzer + ScoringEngine → ≥ 8/15 matched, OverallScore > 0.3.

**Acceptance criteria:**
- [ ] User can select an exercise, press Record, hear 4-beat count-in + click, see a moving cursor, and get a score without touching the file system
- [ ] Manual Stop works mid-take; Cancel/close doesn't crash or leave the mic open
- [ ] Existing Browse+Analyze file flow unchanged
- [ ] All unit tests green; integration test passes locally

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --filter "Category!=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Infrastructure.Tests --filter "Category=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Application.Tests --filter "FullyQualifiedName~PracticeSession" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Run the app; select "C Major Scale" in the Practice panel — expected notes appear in the top canvas.
2. Select your microphone, press Record — hear 4 accented-first clicks, then play the scale; watch the cursor sweep; after the exercise length + ~1.5 s it auto-stops and shows a score.
3. Press Record again and press Stop mid-take — analysis runs on the partial take.
4. Load a MIDI via Browse Score + an audio file via Browse Audio, click Analyze — old flow still works.

---
### Step 06 — Fretboard mapper (string/fret assignment)
**Tier:** T2  **Depends on:** 05
**Risk flags:** none

**Goal:** Every expected note (exercise or parsed score) gets a playable
string/fret position (`Note.StringNumber` 1–6, `Note.FretNumber` 0–maxFret)
for standard tuning, chosen to minimize hand movement; positions feed the
step-07 fretboard view.

**Scope:** IN: Domain `GuitarTuning` + `FretboardMapper` + tests; call it after
exercise selection / score parse in MainWindow (one call site each). OUT:
rendering (step 07), alternate tunings UI.

**Implementation guide:**
- New file `src/GuitarTrainer.Domain/Models/GuitarTuning.cs`:
  `public class GuitarTuning { public int[] OpenStringMidi { get; } }` —
  index 0 = string 1 (high E). Standard = {64, 59, 55, 50, 45, 40}.
- New file `src/GuitarTrainer.Domain/Services/FretboardMapper.cs`:
  ```csharp
  public class FretboardMapper {
      public FretboardMapper(GuitarTuning? tuning = null, int maxFret = 12);
      public void AssignPositions(IList<Note> notes);  // mutates StringNumber/FretNumber
      public IReadOnlyList<(int StringNumber, int FretNumber)> CandidatesFor(int midiNote);
  }
  ```
- Algorithm (greedy over chord-groups — keep it simple, don't build full DP):
  1. Group notes into chord-groups by StartTime (tolerance 0.05 s, same idea
     as `MusicScore.GetChords` in `src/GuitarTrainer.Domain/Models/MusicScore.cs`).
  2. For each group in time order, enumerate candidate positions per note
     (`fret = midi − OpenStringMidi[s]`, keep 0 ≤ fret ≤ maxFret). For chords,
     enumerate combinations with all-distinct strings and fretted-note span
     (max−min over frets > 0) ≤ 4.
  3. Cost of a combo: `sum(fret * 0.3)` (prefer low frets) `− 0.5 per open string`
     `+ |avgFret − prevAvgFret| * 1.0` (movement from previous group's fretted
     average; prevAvgFret starts at 0). Pick min cost; ties → lower string
     number (thinner string).
  4. Notes already having StringNumber ≥ 1 AND FretNumber ≥ 0 are respected
     (their positions fixed; they still constrain chord-mates and prevAvgFret).
  5. Unplayable notes (no candidates: midi < 40 or above string-1 maxFret):
     leave -1/-1 and continue.
- Call sites in `MainWindow.xaml.cs`: after an exercise is selected and after
  a score file is parsed, run `AssignPositions(score.Notes)` (make the mapper
  a DI singleton: `services.AddSingleton<FretboardMapper>()`).
- Tests in `tests/GuitarTrainer.Domain.Tests/FretboardMapperTests.cs`.

**Test cases:**
- Unit: `OpenLowE_MapsToString6Fret0` — MIDI 40 → (6, 0).
- Unit: `CandidatesFor_MiddleC` — MIDI 60 with maxFret 12 → exactly {(2,1),(3,5),(4,10)}.
- Unit: `CMajorScale_StaysInOpenPosition` — MIDI 48,50,52,53,55,57,59,60 sequence → all assigned frets ≤ 3, no -1.
- Unit: `ChordNotes_GetDistinctStrings` — C major chord {48,52,55,60,64} same StartTime → 5 distinct strings, fretted span ≤ 4.
- Unit: `PreassignedPosition_Respected` — note MIDI 60 preset to (4,10) → unchanged after AssignPositions.
- Unit: `NoteBelowRange_LeftUnassigned` — MIDI 35 → stays (-1,-1), no exception, later notes still assigned.
- Unit: `MovementCost_KeepsPositionLocal` — sequence 55,57,59 (G3,A3,B3) after starting at open position → chosen frets all within frets 0–4 (doesn't jump to fret 12 alternatives).
- Unit: `SameNoteRepeated_SamePosition` — 48,48,48 → identical positions.

**Acceptance criteria:**
- [ ] All exercise and parsed-score notes carry valid positions (or -1 when unplayable)
- [ ] Tests green

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --filter "Category!=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Domain.Tests --filter "FullyQualifiedName~FretboardMapper" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. `dotnet test GuitarTrainer.sln` — green.
2. Run app, select an exercise, check the debug log: no errors; (visual confirmation lands in step 07).

---
### Step 07 — Fretboard view control
**Tier:** T2  **Depends on:** 06
**Risk flags:** none

**Goal:** A fretboard rendering below the two piano rolls shows exercise note
positions in preview, highlights the current position(s) while recording, and
colors positions by match quality after analysis.

**Scope:** IN: geometry helper + control + MainWindow integration + tests for
geometry. OUT: interactivity (click/zoom), left-handed mode, alternate tunings.

**Implementation guide:**
- New file `src/GuitarTrainer.Domain/Services/FretboardGeometry.cs` — pure
  math, no WPF dependency (placed in Domain because no test project references
  the UI project — a net8.0-windows WinExe is messy to reference from tests):
  ```csharp
  public class FretboardGeometry {
      public FretboardGeometry(double width, double height, int fretCount = 12);
      public double FretX(int fret);      // realistic spacing: x_f = width * (1 - 0.97^f)/(1 - 0.97^fretCount); FretX(0) = nut position
      public double StringY(int stringNumber);  // string 1 (high E) at top, 6 at bottom, even spacing with margins
      public (double X, double Y) NotePosition(int stringNumber, int fret); // dot centered between FretX(fret-1) and FretX(fret); open string => just left of nut
  }
  ```
- New file `src/GuitarTrainer.UI/Controls/FretboardControl.cs` — follow the
  existing idiom of `Controls/NoteVisualizationControl.cs` (plain class
  wrapping a `Canvas`, redraw-on-demand methods, no UserControl); consumes
  `FretboardGeometry`:
  - `DrawBoard()` — 6 string lines, nut (thick line), 12 fret lines, inlay
    dots at frets 3/5/7/9 and double at 12, string labels EBGDAE down the left.
  - `ShowNotes(IEnumerable<Note> notes)` — a dot per assigned position
    (skip -1), labeled with `Note.NoteName`; neutral fill.
  - `HighlightAtTime(float t)` — during recording: dots whose note is sounding
    at `t` get an accent stroke; called from the step-05 cursor DispatcherTimer.
  - `ShowResults(AnalysisResult result)` — color each expected note's dot by
    its match quality using THE SAME colors NoteVisualizationControl uses for
    matched/missed notes (extract those brushes into a shared static class
    `Controls/QualityPalette.cs` and use it from both controls); missed notes
    red-outlined.
  - `Clear()`.
- MainWindow: add a third row (~140 px) under the two piano rolls hosting the
  fretboard canvas. Wire: exercise selected / score parsed → `ShowNotes`;
  recording timer → `HighlightAtTime`; analysis complete (both practice and
  file flow) → `ShowResults`; reset → `Clear`.
- Tests: `tests/GuitarTrainer.Domain.Tests/FretboardGeometryTests.cs`.

**Test cases:**
- Unit: `FretX_IsMonotonicallyIncreasing` — width 1200: FretX(0) < FretX(1) < … < FretX(12), FretX(12) ≈ usable width.
- Unit: `FretSpacing_Decreases` — FretX(1)−FretX(0) > FretX(12)−FretX(11).
- Unit: `StringY_OrderedTopToBottom` — StringY(1) < StringY(6); spacing between adjacent strings equal ±0.01.
- Unit: `NotePosition_OpenString_LeftOfNut` — NotePosition(6,0).X < FretX(0).
- Unit: `NotePosition_FrettedNote_BetweenFretLines` — NotePosition(3,5).X strictly between FretX(4) and FretX(5).

**Acceptance criteria:**
- [ ] Fretboard renders with correct proportions; exercise preview shows dots at expected positions (C major scale = open position, frets 0–3)
- [ ] After a practice take, dots are colored by match quality consistently with the piano-roll colors
- [ ] Geometry tests green

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --filter "Category!=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Domain.Tests --filter "FullyQualifiedName~FretboardGeometry" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Run app, select "C Major Scale" — fretboard appears below the piano rolls with dots on frets 0–3, labels matching note names.
2. Record a take — current note's dot highlights as the cursor passes it; after analysis, dots turn green/orange/red matching the piano-roll colors.
3. Select the chord exercise — chord dots appear on distinct strings.

---
### Step 08 — MusicXML parser
**Tier:** T2  **Depends on:** 05 (parallel-safe with 06–07 except one registration line in App.xaml.cs and the file-dialog filter line in MainWindow.xaml.cs)
**Risk flags:** none

**Goal:** The app opens `.musicxml` / `.xml` (uncompressed) and `.mxl`
(compressed) files as scores, including tempo, ties, chords, and — when
present — string/fret hints from guitar tablature markup.

**Scope:** IN: parser + registration + browse-filter update + fixture-based
tests. OUT: multi-part selection UI (take the first part), grace notes,
repeats/voltas (ignore), dynamics.

**Implementation guide:**
- New file `src/GuitarTrainer.Infrastructure/FileIO/MusicXmlScoreParser.cs`
  implementing `IScoreParser`
  (`src/GuitarTrainer.Domain/Interfaces/IScoreParser.cs`: `ParseAsync(string)`,
  `ParseAsync(Stream, string ext)`, `CanParse`, `SupportedExtensions`).
  `SupportedExtensions = [".musicxml", ".xml", ".mxl"]`. Use `System.Xml.Linq`
  (XDocument) — no new packages. `.mxl`: open with
  `System.IO.Compression.ZipArchive`, read `META-INF/container.xml` →
  `<rootfile full-path="...">`; fall back to the first `.xml` entry not under
  `META-INF/`.
  - score-partwise only (reject score-timewise with a clear exception
    message). Take the FIRST `<part>`.
  - Disable DTD resolution (XmlReaderSettings with `DtdProcessing.Ignore`,
    `XmlResolver = null`) — MusicXML files carry DOCTYPEs that would otherwise
    hit the network.
  - Track `divisions` (per `<attributes>`, may change), tempo from
    `<sound tempo="">` or `<metronome><per-minute>` (default 120), time
    signature from `<time>`. Seconds per division = `60 / tempo / divisions`.
  - Cursor arithmetic: `<note>` without `<chord/>` advances the cursor by its
    duration AFTER emitting; `<note>` WITH `<chord/>` shares the previous
    note's StartTime and does not advance; `<rest/>` advances without
    emitting; `<backup>`/`<forward>` move the cursor by ∓duration.
  - Pitch: MIDI = `(octave+1)*12 + step {C=0,D=2,E=4,F=5,G=7,A=9,B=11} + alter`.
  - Ties: `<tie type="start">` … `<tie type="stop">` on the same pitch →
    single Note with summed duration.
  - Tab hints: `<notations><technical><string>S</string><fret>F</fret>` →
    `Note.StringNumber = S`, `FretNumber = F` (step 06's mapper respects
    preassigned positions).
  - Title from `<work-title>` or `<movement-title>`, else file name.
- Register in `App.xaml.cs` after the MIDI parser:
  `compositeParser.RegisterParser(new MusicXmlScoreParser());` (replace the
  "Future" comment). Update the Browse Score `OpenFileDialog` filter in
  `MainWindow.xaml.cs` to include `*.musicxml;*.xml;*.mxl`.
- Fixtures: author 4 small files under
  `tests/GuitarTrainer.Infrastructure.Tests/Fixtures/` (content items with
  `CopyToOutputDirectory=PreserveNewest`): `scale.musicxml` (8 quarter notes
  C4–C5, tempo 100, divisions 1), `chord.musicxml` (one C-major triad via
  `<chord/>`, then a rest, then a single note), `tied.musicxml` (two tied half
  notes C4 across a barline + one untied note), `tab.musicxml` (2 notes with
  string/fret technical markup). Produce `scale.mxl` by zipping
  scale.musicxml + a minimal container.xml in test setup code (not a
  committed binary).

**Test cases:**
- Unit: `CanParse_Extensions` — ".musicxml"/".xml"/".mxl" true (case-insensitive), ".mid" false.
- Unit: `Scale_ParsesEightNotes` — scale.musicxml → 8 notes, first MIDI 60, last 72, StartTimes 0, 0.6, 1.2 … (tempo 100 → 0.6 s/beat), Title read.
- Unit: `Chord_NotesShareStartTime` — chord.musicxml → 3 notes at t=0 with distinct pitches; following single note starts after the rest (cursor advanced correctly).
- Unit: `TiedNotes_MergeIntoOne` — tied.musicxml → the tied pair becomes 1 note with Duration == sum; total note count = 2.
- Unit: `TabHints_PopulateStringFret` — tab.musicxml → notes carry the string/fret values from the markup.
- Unit: `Mxl_ParsesViaContainer` — zipped scale → same 8 notes as uncompressed.
- Unit: `Tempo_DefaultsTo120_WhenAbsent` — fixture without sound/metronome → score.Tempo == 120.

**Acceptance criteria:**
- [ ] Browse Score opens a .musicxml exported from MuseScore and Analyze works end to end
- [ ] All fixture tests green; MIDI parsing unaffected

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --filter "Category!=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Infrastructure.Tests --filter "FullyQualifiedName~MusicXml" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Export any simple melody from MuseScore as .musicxml, Browse Score → it loads, expected notes render, fretboard shows positions.
2. Same file compressed (.mxl export) also loads.
3. A .mid file still loads as before.

---
### Step 09 — Per-note results & feedback panel
**Tier:** T1  **Depends on:** 07
**Risk flags:** none

**Goal:** After any analysis, the user sees a per-note breakdown (hit/missed,
timing offset, quality), the timing statistics already computed by the engine,
and a one-line practice tip.

**Scope:** IN: results ListView, stats text, tip generator + tests. OUT: score
history/persistence, charts.

**Implementation guide:**
- The data already exists in `AnalysisResult`
  (`src/GuitarTrainer.Domain/Models/AnalysisResult.cs`): `NoteMatch` list
  (expected↔detected with timing offset + `MatchQuality`), missed list,
  unmatched-detected list, `TimingStatistics` (avg offset, std dev,
  early/late/on-time counts).
- New file `src/GuitarTrainer.Domain/Services/PracticeTipGenerator.cs` — pure
  static function `string GenerateTip(AnalysisResult r)`; rules in priority
  order (first match wins):
  1. coverage < 0.5 → "Many notes were missed — slow the tempo down and focus on hitting every note."
  2. TimingStatistics avg offset < −0.04 s and early count > late count → "You're rushing — most notes land early. Practice with the click and let the beat come to you."
  3. avg offset > +0.04 s and late count > early count → "You're dragging — most notes land late. Anticipate the beat slightly."
  4. std dev > 0.08 s → "Your timing is inconsistent — try practicing at a slower tempo until the rhythm is even."
  5. extra notes > expected notes / 2 → "Lots of extra notes detected — mute unused strings and play cleanly."
  6. overall ≥ 0.9 → "Excellent! Try a harder exercise or a faster tempo."
  7. default → "Good work — keep repeating this exercise to push the score up."
- MainWindow: extend the Results Summary area with (a) the tip line (bold),
  (b) timing stats line ("avg offset +23 ms · 4 early · 6 on time · 2 late"),
  (c) a ListView (inside the existing left panel, scrollable, ~200 px) with
  columns Note, Expected time, Result (Perfect/Good/Fair/Poor/Missed), Offset
  ms — one row per expected note in time order, rows colored with
  `QualityPalette` (from step 07). Below it a collapsed-by-default expander
  "Extra notes (N)". Populate from both practice and file flows (single shared
  `DisplayResults(AnalysisResult)` method — refactor the existing display code
  into it if not already shaped that way).
- Tests: `tests/GuitarTrainer.Domain.Tests/PracticeTipGeneratorTests.cs` —
  build minimal `AnalysisResult` objects per rule.

**Test cases:**
- Unit: `Tip_LowCoverage_SuggestsSlowingDown` — coverage 0.4 → rule-1 text.
- Unit: `Tip_Rushing_WhenEarlyAndNegativeOffset` — avg −0.06, early 8 late 1 → rule-2 text.
- Unit: `Tip_Dragging_WhenLateAndPositiveOffset` — avg +0.06, late 8 early 1 → rule-3 text.
- Unit: `Tip_InconsistentTiming_OnHighStdDev` — std dev 0.12, offsets balanced, coverage fine → rule-4 text.
- Unit: `Tip_TooManyExtraNotes` — 10 expected, 8 extra → rule-5 text.
- Unit: `Tip_Excellent_OnHighScore` — overall 0.93, clean stats → rule-6 text.
- Unit: `Tip_Default_Otherwise` — middling result → rule-7 text.
- Unit: `Tip_PriorityOrder` — result matching rules 1 AND 2 → rule-1 text wins.

**Acceptance criteria:**
- [ ] After a take, per-note list + stats + tip render for both practice and file flows
- [ ] Tip tests green

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --filter "Category!=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Domain.Tests --filter "FullyQualifiedName~PracticeTip" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Record a deliberately sloppy take — per-note list shows a mix of qualities and misses; tip matches the dominant error (e.g. play everything early → rushing tip).
2. File-based Analyze also fills the panel.

---
### Step 10 — Settings persistence & UX cleanup
**Tier:** T1  **Depends on:** 09
**Risk flags:** config/env change (writes `%APPDATA%\GuitarTrainer\settings.json`)

**Goal:** User choices survive restarts; the debug log becomes an opt-in dev
tool; docs match reality. v1 is done.

**Scope:** IN: settings service + wiring, View-menu log toggle, README +
USER_GUIDE rewrite. OUT: new features.

**Implementation guide:**
- New file `src/GuitarTrainer.Domain/Interfaces/ISettingsService.cs`:
  ```csharp
  public class AppSettings {
      public string? InputDeviceName { get; set; }   // name, not index (indices shift)
      public double NoteThreshold { get; set; } = 0.5;
      public string Difficulty { get; set; } = "Beginner";
      public bool ClickDuringTake { get; set; } = true;
      public float MetronomeVolume { get; set; } = 0.5f;
      public string? LastExerciseId { get; set; }
      public bool ShowDebugLog { get; set; } = false;
  }
  public interface ISettingsService { AppSettings Current { get; } void Save(); }
  ```
- New file `src/GuitarTrainer.Infrastructure/Configuration/JsonSettingsService.cs`:
  System.Text.Json; path `%APPDATA%\GuitarTrainer\settings.json`
  (`Environment.SpecialFolder.ApplicationData`); constructor takes an optional
  directory override (tests use a temp dir); load on construction — missing
  file OR unreadable/corrupt JSON → defaults (never throw); `Save()` creates
  the directory and writes indented JSON.
- DI: `services.AddSingleton<ISettingsService, JsonSettingsService>();`
- MainWindow wiring: on startup apply settings (select saved device by name if
  still present, threshold slider, difficulty combo, click checkbox, last
  exercise, log visibility); update `Current` in each control's changed
  handler and call `Save()` in `OnClosing`. Add a "View" menu with "Show Debug
  Log" checkable item bound to the expander's visibility; DEFAULT HIDDEN.
- Docs: rewrite `README.md` and `USER_GUIDE.md` (and prune
  `docs/architecture.md` if present) to describe ONLY what exists after step
  10 — practice loop, exercises, fretboard, MIDI/MusicXML, settings — and
  remove aspirational features (RecordingManager, GuitarPro/ABC/JSON parsers,
  MVVM claims, practice looping/tempo adjust).
- Tests: `tests/GuitarTrainer.Infrastructure.Tests/JsonSettingsServiceTests.cs`
  using temp directories.

**Test cases:**
- Unit: `RoundTrip_PersistsAllFields` — set every field, Save, new service instance on same dir → identical values.
- Unit: `MissingFile_YieldsDefaults` — empty temp dir → defaults (threshold 0.5, ShowDebugLog false).
- Unit: `CorruptJson_YieldsDefaults_NoThrow` — write "{not json" → constructing service does not throw, defaults returned.
- Unit: `Save_CreatesDirectory` — point at non-existent nested dir → Save succeeds, file exists.
- Unit: `UnknownFieldsInFile_Ignored` — JSON with an extra property → loads fine (forward compatibility).

**Acceptance criteria:**
- [ ] Restarting the app restores device, threshold, difficulty, click toggle, last exercise; debug log hidden by default and toggleable via View menu
- [ ] README/USER_GUIDE describe the real feature set only
- [ ] Full suite green including integration test

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --verbosity quiet
dotnet test tests/GuitarTrainer.Infrastructure.Tests --filter "FullyQualifiedName~JsonSettingsService" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Change threshold, difficulty, exercise, click toggle; close and reopen the app — all restored.
2. Debug log is hidden on launch; View → Show Debug Log reveals it.
3. Delete `%APPDATA%\GuitarTrainer\settings.json`, relaunch — defaults, no crash.
4. Read README top-to-bottom — no described feature is missing from the app.

---
### Step 11 — Realtime YIN pitch detection & live pitch display
**Tier:** T2  **Depends on:** step 03 only — parallel-safe with steps 09–10
**Risk flags:** external device (mic)

**Goal:** While recording, the app shows in realtime which single note is
sounding (note name + cents offset), via a classical YIN detector running on a
live tap of the mic stream. The offline Basic Pitch path is untouched. This is
also the plumbing (live sample tap, streaming monitor, detector seam) that
step 12's training mode builds on.

**Scope:** IN: `SamplesAvailable` live tap on the recorder, YIN detector behind
a new `IRealtimePitchDetector` seam, `RealtimePitchMonitor` streaming service,
compact live-pitch UI row, unit tests. OUT: polyphonic/chord live detection
(step 12), any change to `IAudioAnalyzer`/Basic Pitch, target-note comparison
against the score.

**PRE-EXISTING WORK — read first:** The branch `step-11-realtime-pitch` already
exists and contains most of this step, committed and (for the YIN detector)
test-green. Check it out and COMPLETE it — do not recreate the branch or
rewrite what is there. Already committed:
- `src/GuitarTrainer.Domain/Models/PitchFrame.cs` — record: `FrequencyHz`,
  `MidiNote`, `CentsOffset` (−50..+50), `Clarity` (0..1), `TimestampSeconds`,
  computed `NoteName`.
- `src/GuitarTrainer.Domain/Interfaces/IRealtimePitchDetector.cs` —
  `PitchFrame? DetectPitch(ReadOnlySpan<float> window, int sampleRate)` +
  `RealtimePitchParameters` (MinFrequency 70, MaxFrequency 1200, YinThreshold
  0.12, MinClarity 0.7, MinRmsLevel 0.005). Returns null on silence/noise/no
  confident pitch.
- `src/GuitarTrainer.Domain/Interfaces/IAudioRecorder.cs` — added
  `AudioSamplesEventArgs { float[] Samples; int SampleRate; }` and
  `event EventHandler<AudioSamplesEventArgs>? SamplesAvailable;` (raised from
  the audio callback thread with mono floats at capture rate, 44100).
- `src/GuitarTrainer.Infrastructure/Audio/NAudioRecorder.cs` — raises
  `SamplesAvailable` in `OnDataAvailable` after downmix, wrapped in try/catch
  so a throwing subscriber cannot kill the take.
- `src/GuitarTrainer.Infrastructure/Dsp/YinPitchDetector.cs` — classic YIN
  (difference function over fixed integration window, CMNDF, absolute
  threshold with walk-to-local-min, parabolic interpolation, RMS silence gate,
  clarity gate). Reuses per-instance scratch arrays; not thread-safe by design
  (single worker calls it).
- `src/GuitarTrainer.Application/Services/RealtimePitchMonitor.cs` — subscribes
  to `SamplesAvailable` for the instance lifetime (samples only flow while
  recording, so no start/stop); ring buffer 16384, `WindowSize` 4096, `HopSize`
  2048; single background worker woken by `SemaphoreSlim`, drains extra
  releases to coalesce backlog; raises `event EventHandler<PitchFrame?>
  PitchDetected` on the worker thread — null payload means "pitch lost",
  raised at most once after a detection.
- Tests: `tests/GuitarTrainer.Infrastructure.Tests/YinPitchDetectorTests.cs`
  (16 tests, verified green) and
  `tests/GuitarTrainer.Application.Tests/RealtimePitchMonitorTests.cs`
  (written, NOT yet executed — running them is part of this step).

**Implementation guide (remaining work):**
- Run the monitor tests and iterate to green (they use a stub
  `IRealtimePitchDetector` + Moq `IAudioRecorder.Raise`; failures will be
  mechanical — threading/timing, not design).
- DI in `src/GuitarTrainer.UI/App.xaml.cs` `ConfigureServices` (after the
  `IAudioRecorder` line):
  `services.AddSingleton<IRealtimePitchDetector, YinPitchDetector>();`
  `services.AddSingleton<RealtimePitchMonitor>();`
  (add `using GuitarTrainer.Infrastructure.Dsp;`). Inject
  `RealtimePitchMonitor` into `MainWindow`'s constructor — constructing it
  wires the subscription.
- `src/GuitarTrainer.UI/MainWindow.xaml`: compact "Live Pitch" row directly
  under the `LevelMeter` ProgressBar: bold note-name `TextBlock` (default
  `--`), cents `ProgressBar` (Minimum −50, Maximum 50, ~120 px), small cents
  `TextBlock` (e.g. `+12 c`).
- `src/GuitarTrainer.UI/MainWindow.xaml.cs`: in `InitializePractice`, next to
  the existing `LevelChanged` wiring, handle `PitchDetected` via
  `Dispatcher.BeginInvoke` (same pattern): null → reset to `--`/0; otherwise
  set note name, cents bar, cents text. Clear the display when the practice
  state leaves recording (in `OnPracticeStateChanged`).
- Contract exposed for step 12: `RealtimePitchMonitor.PitchDetected`
  (debounced single-pitch stream) and `IAudioRecorder.SamplesAvailable`
  (raw live samples) — do not rename these.

**Test cases (already written on the branch — make them pass):**
- Unit (YinPitchDetectorTests, green): sine theory 82.41→MIDI 40, 110→45,
  196→55, 329.63→64, 659.26→76 (exact MIDI, <1% freq error, |cents|<10,
  clarity>0.9); same theory for 12-harmonic sawtooth (octave-error pin);
  silence → null; seeded white noise → null; sub-RMS quiet sine → null; 84 Hz
  → MIDI 40 with cents in [28,38]; 22050 Hz/2048-window low-E still resolves;
  empty window → null.
- Unit (RealtimePitchMonitorTests, to execute): `FeedingTone_RaisesPitchDetected`
  — 50 ms chunks of 110 Hz sine past WindowSize+HopSize → frame with MIDI 45;
  `SilenceAfterTone_RaisesSingleNull` — tone then silence → exactly one
  trailing null; `NoWindowFilledYet_DoesNotRaise` — one 50 ms chunk → no event.

**Acceptance criteria:**
- [ ] Full suite green including the two new test files
- [ ] During a practice take, playing single notes shows the note name and a
      moving cents indicator with ~0.1 s responsiveness; silence shows `--`
- [ ] Offline scoring after the take behaves exactly as before

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --filter "Category!=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Infrastructure.Tests --filter "FullyQualifiedName~YinPitchDetector" --verbosity quiet
dotnet test tests/GuitarTrainer.Application.Tests --filter "FullyQualifiedName~RealtimePitchMonitor" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Start a practice take; hum or play single notes — the Live Pitch row under
   the level meter shows the note name and cents bar updating ~20×/s.
2. Stop playing — display clears to `--` within ~0.2 s.
3. Complete the take — the normal results/scoring flow is unchanged.

---
### Step 12 — Training mode (step-through by beat)
**Tier:** T3  **Depends on:** 11
**Risk flags:** external device (mic), realtime concurrency

**Goal:** A "Training" mode where the app sits on the first beat of the loaded
exercise and only advances to the next beat once the user has played that
beat's note — or all notes of its chord — correctly. No tempo pressure, no
take recording/scoring: the score is stepped through at the user's pace.

**Scope:** IN: beat grouping, training state machine, polyphonic live chord
check via Basic Pitch on a rolling buffer, UI (Training start/stop button,
current-beat highlight on the existing note/fretboard views, wrong-note
flash, completion message), unit tests with mocked detectors. OUT: scoring or
persistence of training runs, metronome during training, tempo ramping,
MIDI-out playback of the expected beat.

**Product decisions (fixed — do not re-litigate):**
- Chord rule: chord notes accumulate — the beat completes when every expected
  note has been detected within a rolling accumulation window. Window length
  is a configurable app constant, default 0.5 s.
- Wrong notes: brief visual feedback (red flash), progress is NEVER reset;
  the app just keeps waiting.
- Single-note beats are confirmed by the fast YIN path (step 11); chord beats
  by the polyphonic rolling-buffer path. Both may run concurrently.

**Implementation guide:**

*Domain (new files):*
- `src/GuitarTrainer.Domain/Models/TrainingBeat.cs`:
  `class TrainingBeat { int Index; List<Note> Notes; bool IsChord => Notes.Count > 1; float StartTime; }`
  plus static `List<TrainingBeat> GroupIntoBeats(IEnumerable<Note> notes)` —
  sort by StartTime, cluster notes whose StartTime differs < 0.05 s from the
  cluster's first note (same tolerance as `Note.IsChordWith`).
- `src/GuitarTrainer.Domain/TrainingConstants.cs`:
  `public static class TrainingConstants { public const float ChordAccumulationWindowSeconds = 0.5f; public const int SingleNoteDebounceFrames = 2; public const float ChordInferenceIntervalSeconds = 0.25f; public const float ActiveNoteTailSeconds = 0.6f; }`
  — THE app-constants home for training tuning; UI/services must read from
  here, never inline these numbers.
- `src/GuitarTrainer.Domain/Interfaces/IRealtimeChordDetector.cs`:
  ```csharp
  public class ActiveNotesEventArgs : EventArgs { public required IReadOnlyList<int> MidiNotes { get; init; } }
  public interface IRealtimeChordDetector : IDisposable
  {
      void Start();  // begin listening to the live stream + inference loop
      void Stop();
      event EventHandler<ActiveNotesEventArgs>? ActiveNotesChanged; // background thread
  }
  ```

*Infrastructure (new file):*
- `src/GuitarTrainer.Infrastructure/BasicPitch/BasicPitchChordDetector.cs`
  (`: IRealtimeChordDetector`), constructor `(IAudioRecorder recorder,
  IAudioAnalyzer analyzer)`. Mechanics: subscribe `recorder.SamplesAvailable`
  only between Start/Stop; keep a rolling mono buffer of the last 2 s at
  capture rate (ring, same pattern as `RealtimePitchMonitor`); a single
  background worker loop wakes every `TrainingConstants.ChordInferenceIntervalSeconds`,
  copies the ring, resamples to 22050 with the existing
  `GuitarTrainer.Infrastructure.Audio.AudioBufferUtils.Resample`, calls
  `analyzer.AnalyzeAsync(resampled, 22050)`, and reports as "active" the
  distinct `MidiNote`s of detected notes whose `EndTime` falls within the last
  `ActiveNoteTailSeconds` of the buffer. Coalesce (skip a tick if the previous
  inference is still running — never queue). Raise `ActiveNotesChanged` with
  the set (raise with empty list when it becomes empty — subscribers diff it).
  Pitfalls: `BasicPitchAudioAnalyzer` is not thread-safe — training mode never
  runs concurrently with take analysis, but guard anyway by making Start()
  while started a no-op; inference takes ~100–300 ms, hence the coalescing;
  do NOT touch `IAudioAnalyzer.Parameters` here.

*Application (new file):*
- `src/GuitarTrainer.Application/Services/TrainingSessionService.cs`:
  ```csharp
  public class TrainingNoteEventArgs : EventArgs { public int MidiNote; public bool IsCorrect; }
  public class TrainingSessionService : IDisposable
  {
      public TrainingSessionService(IAudioRecorder recorder,
          RealtimePitchMonitor pitchMonitor, IRealtimeChordDetector chordDetector);
      public IReadOnlyList<TrainingBeat> Beats { get; }      // empty until Start
      public int CurrentBeatIndex { get; }                    // -1 when idle
      public bool IsRunning { get; }
      public void Start(MusicScore score, int deviceNumber);  // groups beats, starts recorder + chord detector
      public void Stop();                                     // stops both, discards the take
      public event EventHandler<int>? BeatChanged;            // raised with new index, including 0 at start
      public event EventHandler<TrainingNoteEventArgs>? NoteResult; // correct confirmations AND wrong notes
      public event EventHandler? Completed;                   // after last beat
  }
  ```
  State machine (all state mutated under one lock; events raised outside it):
  - Single-note beat: consume `pitchMonitor.PitchDetected`; a candidate pitch
    must repeat for `SingleNoteDebounceFrames` consecutive non-null frames.
    Debounced expected pitch → `NoteResult(correct)` + advance. Debounced
    unexpected pitch → `NoteResult(wrong)`, keep waiting (never reset).
  - Chord beat: consume `chordDetector.ActiveNotesChanged`; keep
    `Dictionary<int, double> confirmedAt` (midi → monitor timestamp/clock);
    on each event, add expected notes present in the active set, evict entries
    older than `ChordAccumulationWindowSeconds`, raise `NoteResult(correct)`
    for each newly confirmed note and `NoteResult(wrong)` for active notes not
    in the beat; when all expected notes are simultaneously present in
    `confirmedAt` → advance (clear the dictionary for the next beat).
  - Advance past the last beat → `Completed`, then internal Stop.
  - Stop(): unsubscribe handlers, `chordDetector.Stop()`, and if
    `recorder.IsRecording` call `recorder.Stop()` and DISCARD the returned
    take (no analysis, no scoring). Idempotent.
  - Events arrive on background threads — the service raises its own events on
    the calling thread; UI marshals with `Dispatcher.BeginInvoke` as usual.

*UI:*
- DI in `App.xaml.cs`: `services.AddSingleton<IRealtimeChordDetector, BasicPitchChordDetector>();`
  `services.AddSingleton<TrainingSessionService>();`
- `MainWindow.xaml`: a "Training" toggle button next to the existing practice
  controls (enabled when an exercise/score is loaded and no practice take is
  running; practice buttons disabled while training runs, and vice versa).
- `MainWindow.xaml.cs`: Start → `_trainingService.Start(_currentScore, selectedDevice)`.
  `BeatChanged` → highlight the current beat's notes in the expected-notes
  view and on the fretboard (reuse the step 06/07 mapping: beat notes carry
  StringNumber/FretNumber after `FretboardMapper.AssignPositions`; render the
  current beat's positions in an accent color, dim other notes).
  `NoteResult` wrong → ~300 ms red flash (e.g. on the Live Pitch note text or
  a small status border — `DispatcherTimer` to restore). `Completed` → status
  text "Exercise complete!" and button returns to idle state. Window close /
  mode switch must call `Stop()` (never leave the mic open — mirror the
  existing `_practiceCts` pattern in `Closing`).

*Contracts consumed from step 11 (must not be renamed):*
`IAudioRecorder.SamplesAvailable`, `RealtimePitchMonitor.PitchDetected`,
`PitchFrame.MidiNote`.

**Test cases:**
- Unit (Domain, `tests/GuitarTrainer.Domain.Tests/TrainingBeatTests.cs`):
  - `GroupIntoBeats_ChordNotesCluster` — notes at 0.00/0.02/1.00 → 2 beats, first IsChord with 2 notes.
  - `GroupIntoBeats_SortsByStartTime` — unsorted input → beats ordered by StartTime.
  - `GroupIntoBeats_EmptyScore_NoBeats` — empty input → empty list.
- Unit (Application, `tests/GuitarTrainer.Application.Tests/TrainingSessionServiceTests.cs`,
  Moq `IAudioRecorder` + Moq `IRealtimeChordDetector`, real `RealtimePitchMonitor`
  fed via `SamplesAvailable` OR a raised-event stub — mirror RealtimePitchMonitorTests):
  - `Start_StartsRecorderAndChordDetector_RaisesBeatChanged0` — Start → recorder.Start called, chordDetector.Start called, BeatChanged(0).
  - `SingleNote_DebouncedCorrectPitch_Advances` — two consecutive matching PitchFrames → BeatChanged(1) + NoteResult correct.
  - `SingleNote_OneFrameOnly_DoesNotAdvance` — one matching frame then null → still beat 0.
  - `SingleNote_WrongPitchStable_RaisesWrongNoResetNoAdvance` — two frames of wrong pitch → NoteResult wrong, still beat 0; then correct pitch twice → advances.
  - `Chord_AllNotesWithinWindow_Advances` — active-set events covering all chord notes within 0.5 s → advance.
  - `Chord_SpreadBeyondWindow_DoesNotAdvance` — first note confirmed, second arrives after > 0.5 s with first no longer active → no advance; both within window afterwards → advance.
  - `Chord_WrongActiveNote_RaisesWrongKeepsWaiting` — active set with a non-beat note → NoteResult wrong, no advance.
  - `LastBeat_Completed_StopsRecorderDiscardsTake` — advance through all beats → Completed raised, recorder.Stop called, no analysis invoked.
  - `Stop_Idempotent_UnsubscribesAndStopsDevices` — Stop twice → single recorder.Stop, chordDetector.Stop called.
- No new E2E/integration test: live-mic behavior is covered by the PR manual
  verification steps.

**Acceptance criteria:**
- [ ] Training button steps through a single-note exercise: each correct note
      advances the highlight; wrong notes flash red and never reset progress
- [ ] A chord beat requires all its notes within the 0.5 s window (constant in
      `TrainingConstants`) before advancing
- [ ] Completing the last beat shows the completion state and releases the mic
- [ ] Practice mode (record/score) is unaffected and mutually exclusive with training
- [ ] Full suite green

**Verification commands:**
```powershell
dotnet build GuitarTrainer.sln --verbosity quiet
dotnet test GuitarTrainer.sln --filter "Category!=Integration" --verbosity quiet
dotnet test tests/GuitarTrainer.Application.Tests --filter "FullyQualifiedName~TrainingSession" --verbosity quiet
dotnet test tests/GuitarTrainer.Domain.Tests --filter "FullyQualifiedName~TrainingBeat" --verbosity quiet
```

**PR manual verification steps (put these in the PR description):**
1. Load a built-in single-note exercise, press Training — first note
   highlighted; play wrong note → red flash, no advance; play the right note →
   highlight moves to the next beat.
2. Load/import a score containing a chord; on the chord beat, strum the chord
   — beat advances only after all chord notes sound (within ~0.5 s).
3. Play through to the end — "Exercise complete!" appears and the Training
   button returns to idle; start a normal practice take afterwards — recording
   and scoring still work.
4. Close the window mid-training — app exits cleanly (mic released, no hang).

---

## Orchestrator notes

- Kick off each step with: `Implement step NN of PLAN.md. Base branch: main.`
- Batched runs: `Implement steps NN–MM of PLAN.md sequentially; treat each step's branch as merged before starting the next.`
- Steps 05 and 12 are T3 steps: after each one's implement phase, run a second
  session on a T2-class model with `Stabilise step NN of PLAN.md.` — its PR
  only exists after that pass.
- Step 11 is special: branch `step-11-realtime-pitch` already exists with most
  of the work committed (see the step's PRE-EXISTING WORK note). Kick off with
  `Implement step 11 of PLAN.md.` as usual — the step instructs the agent to
  check out and complete the existing branch rather than recreate it.
- Complexity-tier → model routing (July 2026): T1 → Sonnet-class,
  T2 → Opus-class, T3 → Fable-class. Tiers reflect residual judgement, not
  volume — T1 guides are near-mechanical.
- Merge PRs in step order with merge commits (not squash).
