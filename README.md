# Guitar Trainer Prototype

A guitar training and scoring application that analyzes your guitar performance against sheet music using Spotify's Basic Pitch model for note detection.

## Documentation

- [User Guide](USER_GUIDE.md) - How to use the application
- [Architecture](architecture.md) - Technical architecture and design
- [Setup Instructions](#setup-instructions) - How to build and run

## Features

### MVP (Completed)
- **Music Score Import**: Load MIDI files as reference scores
- **Audio Analysis**: Analyze recorded guitar performances using Basic Pitch
- **Performance Scoring**: Compare played notes against expected notes with configurable tolerance
- **Visual Feedback**: See both expected and detected notes on a piano roll display
- **Difficulty Levels**: Beginner, Intermediate, and Advanced scoring parameters
- **Detailed Results**: View pitch accuracy, timing accuracy, and note coverage

### Planned Features
- **Live Recording**: Record directly in the app with a moving rhythm guide
- **Multiple Score Formats**: Support for MusicXML, Guitar Pro, and ABC notation
- **Enhanced Visualizations**: Traditional music notation display
- **Practice Mode**: Loop sections and slow down tempo

## Architecture

The application follows a clean architecture with clear separation of concerns:

- **Domain Layer**: Core business logic and models
- **Application Layer**: Use cases and orchestration
- **Infrastructure Layer**: External integrations (Basic Pitch, file I/O)
- **UI Layer**: WPF presentation layer

See `architecture.md` for detailed architecture documentation.

## Prerequisites

- .NET 8.0 SDK
- Windows OS (for WPF)
- Basic Pitch ONNX model and experiment code (see setup instructions)

## Setup Instructions

### 1. Basic Pitch Model Setup

The application requires the Basic Pitch ONNX model for audio analysis.

**Quick Setup:**
1. Run the application and go to **Help → Setup Basic Pitch Model**
2. Follow the instructions to download and place the model file

**Manual Setup:**
1. Download `nmp.onnx` from: https://github.com/spotify/basic-pitch/tree/main/basic_pitch/saved_models/icassp_2022
2. Create this directory structure in your build output folder:
   ```
   basic-pitch/
   └── basic_pitch/
       └── saved_models/
           └── icassp_2022/
               └── nmp.onnx
   ```
3. Place the downloaded `nmp.onnx` file in the `icassp_2022` folder

**Alternative:** If you have the basic-pitch repository cloned elsewhere, you can copy the entire folder structure to the application directory.

### 2. Building the Application

```bash
dotnet build GuitarTrainer.sln
```


## Running the Application

```bash
dotnet run --project src/GuitarTrainer.UI/GuitarTrainer.UI.csproj
```

## Usage

See the [User Guide](USER_GUIDE.md) for detailed instructions.

### Quick Start
1. **Generate a test MIDI**: File → Generate Test MIDI → Choose an option
2. **Or load your own**: Click "Browse Score..." and select a MIDI file
3. **Load audio**: Click "Browse Audio..." and select your guitar recording
4. **Analyze**: Click "Analyze Performance"
5. **Review results**: Check your score and see the visual comparison

## Scoring System

The scoring algorithm considers:
- **Pitch Accuracy** (40%): Correct notes played
- **Timing Accuracy** (40%): How close notes are to expected timing
- **Note Coverage** (20%): Percentage of expected notes played

Timing tolerances by difficulty:
- **Beginner**: ±200ms for "Good" rating
- **Intermediate**: ±100ms for "Good" rating  
- **Advanced**: ±60ms for "Good" rating

## Project Structure

```
GuitarTrainer/
├── src/
│   ├── GuitarTrainer.Domain/        # Core models and interfaces
│   ├── GuitarTrainer.Application/   # Application services
│   ├── GuitarTrainer.Infrastructure/# External integrations
│   └── GuitarTrainer.UI/           # WPF user interface
├── tests/                          # Unit tests (planned)
├── basic-pitch-experiment/         # Reused Basic Pitch code
└── basic-pitch/                    # Basic Pitch model files
```

## Technical Stack

- **Framework**: .NET 8.0 with WPF
- **Audio Processing**: NAudio + Basic Pitch ONNX
- **MIDI Parsing**: Melanchall.DryWetMidi
- **ML Runtime**: Microsoft.ML.OnnxRuntime
- **DI Container**: Microsoft.Extensions.DependencyInjection

## Extending the Application

### Adding New Score Formats

1. Implement `IScoreParser` interface in Infrastructure layer
2. Register the parser in `App.xaml.cs`
3. Update file filter in `MainWindow`

### Modifying Scoring Parameters

Edit `ScoringParameters` presets in `Domain/Models/ScoringParameters.cs`

### Custom Visualizations

Create new controls in `UI/Controls` namespace following the pattern of `NoteVisualizationControl`

## Known Limitations

- Currently only supports MIDI files for scores
- Audio must be pre-recorded (live recording coming in next phase)
- No tempo adjustment or practice features yet
- Windows-only due to WPF

## Credits

- Basic Pitch by Spotify Research for note detection
- Icons and UI design inspired by modern music production software