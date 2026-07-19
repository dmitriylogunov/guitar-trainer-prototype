# Guitar Trainer Architecture

Four layers, wired together with Microsoft.Extensions.DependencyInjection in
`src/GuitarTrainer.UI/App.xaml.cs`. Dependencies point inward: UI →
Application → Domain, with Infrastructure implementing Domain interfaces.

## System structure

```mermaid
graph TB
    subgraph "UI (GuitarTrainer.UI)"
        MainWindow
        NoteVisualizationControl
        FretboardControl
    end

    subgraph "Application (GuitarTrainer.Application)"
        PerformanceAnalysisService
        PracticeSessionService
    end

    subgraph "Domain (GuitarTrainer.Domain)"
        Models[Models: Note, MusicScore, Exercise, AnalysisResult]
        ScoringEngine
        FretboardMapper
        PracticeTipGenerator
        Interfaces[Interfaces: IAudioAnalyzer, IScoreParser,<br/>IAudioRecorder, IMetronome, IExerciseProvider,<br/>ISettingsService]
    end

    subgraph "Infrastructure (GuitarTrainer.Infrastructure)"
        BasicPitchAudioAnalyzer
        NAudioRecorder
        NAudioMetronome
        CompositeScoreParser
        BuiltInExerciseProvider
        JsonSettingsService
    end

    MainWindow --> PerformanceAnalysisService
    MainWindow --> PracticeSessionService
    MainWindow --> FretboardMapper
    MainWindow --> Interfaces

    PerformanceAnalysisService --> Interfaces
    PerformanceAnalysisService --> ScoringEngine
    PracticeSessionService --> Interfaces
    PracticeSessionService --> ScoringEngine

    BasicPitchAudioAnalyzer -.implements.-> Interfaces
    NAudioRecorder -.implements.-> Interfaces
    NAudioMetronome -.implements.-> Interfaces
    CompositeScoreParser -.implements.-> Interfaces
    BuiltInExerciseProvider -.implements.-> Interfaces
    JsonSettingsService -.implements.-> Interfaces
```

## Layers

### Domain (`GuitarTrainer.Domain`)

Pure logic, no external dependencies.

- **Models** — `Note`, `MusicScore`, `Exercise`, `DetectedNote`,
  `AnalysisResult` (with `NoteMatch`, `ScoreBreakdown`, `TimingStatistics`),
  `ScoringParameters`, `GuitarTuning`
- **`ScoringEngine`** — matches detected notes to expected notes and produces
  the `AnalysisResult`
- **`FretboardMapper`** / **`FretboardGeometry`** — assigns string/fret
  positions to notes and computes their screen coordinates
- **`PracticeTipGenerator`** — turns an `AnalysisResult` into one actionable tip
- **Interfaces** — the seams Infrastructure implements

### Application (`GuitarTrainer.Application`)

- **`PerformanceAnalysisService`** — the file-based flow: parse score, analyze
  audio, score the result
- **`PracticeSessionService`** — the live flow: count-in, record, analyze,
  score; exposes a `PracticeState` state machine (`Idle` → `CountIn` →
  `Recording` → `Analyzing` → `Completed` / `Cancelled` / `Error`) and raises
  `StateChanged` / `Failed` events the UI subscribes to

### Infrastructure (`GuitarTrainer.Infrastructure`)

- **`BasicPitch/BasicPitchAudioAnalyzer`** — runs the ONNX model and converts
  its output into `DetectedNote`s
- **`Audio/NAudioRecorder`** — microphone capture, device enumeration, level
  metering
- **`Audio/NAudioMetronome`** and **`ClickSequenceProvider`** — synthesized click
  track with accented downbeats
- **`FileIO/CompositeScoreParser`** — dispatches to `MidiScoreParser` or
  `MusicXmlScoreParser` by file extension, and builds the file-dialog filter
- **`Exercises/BuiltInExerciseProvider`** — the shipped exercise library
- **`Configuration/JsonSettingsService`** — reads and writes
  `%APPDATA%\GuitarTrainer\settings.json`; never throws on load

### UI (`GuitarTrainer.UI`)

WPF with code-behind (no MVVM framework). `MainWindow` receives its
dependencies through constructor injection. Custom rendering lives in
`Controls/`: `NoteVisualizationControl` (piano roll), `FretboardControl`
(fretboard diagram), `QualityPalette` (shared match-quality colors).

## Practice take flow

```mermaid
sequenceDiagram
    participant User
    participant MainWindow
    participant PracticeSessionService as PracticeSession
    participant Metronome
    participant Recorder
    participant Analyzer
    participant ScoringEngine

    User->>MainWindow: Click Record
    MainWindow->>PracticeSession: RunAsync(score, device, click, params, ct)
    PracticeSession->>Metronome: count-in clicks
    PracticeSession-->>MainWindow: StateChanged(CountIn)
    PracticeSession->>Recorder: start capture
    PracticeSession-->>MainWindow: StateChanged(Recording)
    Note over MainWindow: playhead sweeps, fretboard highlights
    PracticeSession->>Recorder: stop, collect samples
    PracticeSession-->>MainWindow: StateChanged(Analyzing)
    PracticeSession->>Analyzer: AnalyzeAsync(samples)
    Analyzer-->>PracticeSession: DetectedNote[]
    PracticeSession->>ScoringEngine: CalculateScore(score, detected, params)
    ScoringEngine-->>PracticeSession: AnalysisResult
    PracticeSession-->>MainWindow: AnalysisResult
    MainWindow-->>User: score, per-note list, tip, visualizations
```

## Score format support

`CompositeScoreParser` holds a list of `IScoreParser` implementations and picks
one by extension, so adding a format touches no core logic:

1. Implement `IScoreParser` in the Infrastructure layer
2. Register it in `App.xaml.cs`:
   ```csharp
   compositeParser.RegisterParser(new YourFormatParser());
   ```

Currently supported: MIDI (`.mid`, `.midi`) and MusicXML (`.musicxml`, `.xml`,
`.mxl`).

## Scoring algorithm

```mermaid
graph LR
    A[Expected note] --> B{Detected note<br/>same pitch,<br/>within tolerance?}
    B -->|Yes| C[Best candidate by<br/>timing offset]
    B -->|No| D[Mark as missed]
    C --> E[Assign quality:<br/>Perfect / Good / Fair / Poor]
    F[Leftover detected notes] --> G[Mark as extra<br/>→ penalty]
```

Each expected note claims its best unmatched detected note of the same pitch
within `MaxTimingTolerance`; the offset determines the `MatchQuality`. Detected
notes left over become extras and reduce the score. Tolerances come from
`ScoringParameters`, preset per difficulty.

## Key design decisions

- **Basic Pitch behind an interface** — `IAudioAnalyzer` keeps the ONNX model out
  of the domain and makes tests possible with fakes.
- **Self-contained implementation** — the `basic-pitch` and
  `basic-pitch-experiment` folders are reference material only; no project
  references or imports point at them.
- **Format-agnostic internal model** — everything downstream works on
  `MusicScore`, so parsers are interchangeable.
- **Shared display path** — practice and file flows both converge on
  `ShowResults`, so the two never drift apart.
- **Settings never block startup** — a missing or corrupt settings file falls
  back to defaults rather than throwing.

## Testing

xUnit, one test project per layer:

- `tests/GuitarTrainer.Domain.Tests` — scoring, fretboard mapping, tips, models
- `tests/GuitarTrainer.Application.Tests` — practice session state machine with
  fake recorder/metronome/analyzer
- `tests/GuitarTrainer.Infrastructure.Tests` — parsers, audio buffers, click
  sequences, settings, plus the end-to-end pipeline test (marked
  `Category=Integration` because it runs the real model)
