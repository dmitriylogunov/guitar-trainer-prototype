# Guitar Trainer Prototype

A guitar training and scoring application that analyzes your guitar performance against sheet music using Spotify's Basic Pitch model for note detection.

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

- .NET 6.0 SDK or later
- Windows OS (for WPF)
- Basic Pitch ONNX model and experiment code (see setup instructions)

## Setup Instructions

### 1. Basic Pitch Integration

The application requires the Basic Pitch model and experiment code. You have two options:

**Option A: Use existing Basic Pitch experiment (Recommended)**
```bash
# Copy your existing basic-pitch-experiment folder to this repository
cp -r /path/to/basic-pitch-experiment ./

# Copy the Basic Pitch model files
cp -r /path/to/basic-pitch ./
```

**Option B: Set up from scratch**
```bash
# Clone Basic Pitch
git clone https://github.com/spotify/basic-pitch.git

# Download the ONNX model from the Basic Pitch releases
# Place it at: basic-pitch/basic_pitch/saved_models/icassp_2022/nmp.onnx
```

### 2. Building the Application

```bash
dotnet build GuitarTrainer.sln
```

**Note**: The current implementation includes a placeholder for Basic Pitch integration. 
To enable actual audio analysis, you need to:
1. Copy the basic-pitch-experiment project to this repository
2. Update the project reference in GuitarTrainer.Infrastructure.csproj
3. Or manually integrate the BasicPitchModel class into the Infrastructure project

## Running the Application

```bash
dotnet run --project src/GuitarTrainer.UI/GuitarTrainer.UI.csproj
```

## Usage

1. **Load a Music Score**: Click "Browse Score..." and select a MIDI file
2. **Load Audio Recording**: Click "Browse Audio..." and select your guitar recording (WAV, MP3, M4A)
3. **Configure Parameters**:
   - Select difficulty level (affects timing tolerance)
   - Adjust note detection threshold if needed
4. **Analyze**: Click "Analyze Performance" to process
5. **View Results**: 
   - Overall score percentage
   - Pitch and timing accuracy breakdown
   - Visual comparison of expected vs. detected notes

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

- **Framework**: .NET 6.0 with WPF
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