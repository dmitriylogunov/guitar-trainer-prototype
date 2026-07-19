# Guitar Trainer Prototype

A Windows desktop application that listens to you play guitar and scores your
performance against a reference score, using Spotify's Basic Pitch model for
note detection.

## Documentation

- [User Guide](USER_GUIDE.md) — how to use the application
- [Architecture](architecture.md) — technical structure and design

## Features

- **Practice takes** — pick a built-in exercise, choose your microphone, hit
  Record. The app plays a count-in, optionally clicks through the take, records
  from the mic, and scores the result automatically.
- **Metronome & count-in** — an audible click track generated in-app, with an
  accented downbeat.
- **Built-in exercise library** — scales, chord progressions and melodies across
  Beginner / Intermediate / Advanced difficulty.
- **File-based analysis** — load a score file plus a pre-recorded audio file and
  analyze them together.
- **Score formats** — MIDI (`.mid`, `.midi`) and MusicXML (`.musicxml`, `.xml`,
  `.mxl`, including tempo, ties, chords and tab hints).
- **Piano-roll visualization** — expected notes on top, your detected notes
  below, colored by match quality, with a moving playhead during a take.
- **Fretboard view** — expected notes mapped to string/fret positions and
  highlighted in time, colored by how well each was played.
- **Per-note feedback** — a breakdown of every expected note (hit quality,
  expected time, timing offset in ms), a list of extra notes detected, timing
  statistics, and a one-line practice tip based on your dominant error.
- **Difficulty levels** — Beginner, Intermediate and Advanced timing tolerances.
- **Persistent settings** — input device, threshold, difficulty, click toggle,
  last exercise and debug-log visibility are restored on next launch.

## Prerequisites

- .NET 8.0 SDK
- Windows (the UI is WPF)
- A microphone or audio interface for practice takes

## Building

```powershell
dotnet build GuitarTrainer.sln
```

## Running

```powershell
dotnet run --project src/GuitarTrainer.UI/GuitarTrainer.UI.csproj
```

## Testing

```powershell
dotnet test GuitarTrainer.sln
```

The end-to-end pipeline test is slow (it runs the ONNX model). To skip it:

```powershell
dotnet test GuitarTrainer.sln --filter "Category!=Integration"
```

## Quick start

1. Launch the app.
2. Under **Practice**, pick an exercise and your **Input Device**.
3. Click **Record**, wait for the count-in, and play along.
4. When the take ends the app analyzes it and fills in the Results Summary:
   overall score, per-note list, timing stats and a practice tip.

For the file-based flow instead: **Browse Score...**, **Browse Audio...**, then
**Analyze Performance**.

## Scoring

The overall score combines:

- **Pitch Accuracy** (40%) — correct notes played
- **Timing Accuracy** (40%) — how close notes land to their expected time
- **Note Coverage** (20%) — share of expected notes actually played

Extra (unexpected) notes apply a penalty. Timing tolerance for a "Good" rating:

| Difficulty   | Tolerance |
|--------------|-----------|
| Beginner     | ±200 ms   |
| Intermediate | ±100 ms   |
| Advanced     | ±60 ms    |

## Settings

User choices are stored at `%APPDATA%\GuitarTrainer\settings.json` and applied
at startup. Deleting the file resets everything to defaults; a corrupt file is
ignored rather than crashing the app.

## Project structure

```
GuitarTrainer/
├── src/
│   ├── GuitarTrainer.Domain/         # Models, interfaces, scoring, fretboard mapping
│   ├── GuitarTrainer.Application/    # Analysis and practice-session orchestration
│   ├── GuitarTrainer.Infrastructure/ # Basic Pitch, NAudio, parsers, settings
│   └── GuitarTrainer.UI/             # WPF window and custom controls
├── tests/                            # xUnit tests per layer
├── basic-pitch/                      # Reference only — not referenced by the app
└── basic-pitch-experiment/           # Reference only — not referenced by the app
```

## Technical stack

- **Framework**: .NET 8.0 with WPF
- **Audio I/O**: NAudio
- **Note detection**: Basic Pitch ONNX via Microsoft.ML.OnnxRuntime
- **MIDI parsing**: Melanchall.DryWetMidi
- **MusicXML parsing**: System.Xml.Linq
- **DI container**: Microsoft.Extensions.DependencyInjection
- **Testing**: xUnit

## Extending

**New score format** — implement `IScoreParser` in the Infrastructure layer and
register it with the `CompositeScoreParser` in `App.xaml.cs`. The file dialog
filter updates itself from the registered parsers.

**Scoring tolerances** — edit the presets in
`src/GuitarTrainer.Domain/Models/ScoringParameters.cs`.

**New exercises** — add them to
`src/GuitarTrainer.Infrastructure/Exercises/BuiltInExerciseProvider.cs`.

## Known limitations

- Windows only (WPF).
- Note detection quality depends on recording conditions; dense chords are
  harder to transcribe accurately than single notes.
- Scores are read-only — the app does not edit or export notation.
- No score history or progress tracking across sessions.

## Credits

Note detection powered by [Basic Pitch](https://github.com/spotify/basic-pitch)
by Spotify Research.
