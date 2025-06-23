# Guitar Trainer Application Architecture

## System Architecture

```mermaid
graph TB
    subgraph "Presentation Layer"
        UI[WPF UI]
        UI --> FileSelector[File Selection]
        UI --> ScoreDisplay[Score Display]
        UI --> ResultsView[Results Visualization]
        UI --> RecordingUI[Recording Controls]
    end

    subgraph "Application Layer"
        AppService[Application Service]
        ScoreParser[Score Parser]
        AudioAnalyzer[Audio Analyzer]
        ScoringEngine[Scoring Engine]
        RecordingManager[Recording Manager]
    end

    subgraph "Domain Layer"
        MusicScore[Music Score Model]
        DetectedNotes[Detected Notes]
        AnalysisResult[Analysis Result]
        ScoreMetrics[Score Metrics]
    end

    subgraph "Infrastructure Layer"
        BasicPitch[Basic Pitch Integration]
        AudioCapture[Audio Capture]
        FileIO[File I/O]
    end

    UI --> AppService
    AppService --> ScoreParser
    AppService --> AudioAnalyzer
    AppService --> ScoringEngine
    AppService --> RecordingManager

    ScoreParser --> MusicScore
    AudioAnalyzer --> BasicPitch
    AudioAnalyzer --> DetectedNotes
    ScoringEngine --> AnalysisResult
    ScoringEngine --> ScoreMetrics

    RecordingManager --> AudioCapture
    ScoreParser --> FileIO
```

## Component Breakdown

### 1. Presentation Layer (GuitarTrainer.UI)
- **MainWindow**: Main application window
- **ScoreSelectionView**: File picker for music scores
- **AudioSelectionView**: File picker for audio files
- **AnalysisView**: Display analysis results
- **ScoreVisualizationControl**: Visual representation of notes
- **RecordingView**: Recording controls and rhythm guide

### 2. Application Layer (GuitarTrainer.Application)
- **ApplicationService**: Orchestrates the analysis workflow
- **ScoreParsingService**: Converts various score formats to internal model
- **AudioAnalysisService**: Wraps Basic Pitch for note detection
- **ScoringService**: Compares detected notes with expected notes
- **RecordingService**: Manages audio recording and playback

### 3. Domain Layer (GuitarTrainer.Domain)
- **MusicScore**: Represents the expected music
- **Note**: Individual note with timing and pitch
- **DetectedNote**: Note detected from audio (reuse from experiment)
- **AnalysisResult**: Complete analysis with score and details
- **TimingTolerance**: Configurable timing windows

### 4. Infrastructure Layer (GuitarTrainer.Infrastructure)
- **BasicPitchAdapter**: Reuses existing Basic Pitch integration
- **AudioCaptureService**: NAudio-based recording
- **ScoreFileReader**: Reads various score formats (MusicXML, MIDI, etc.)

## Data Flow

```mermaid
sequenceDiagram
    participant User
    participant UI
    participant AppService
    participant ScoreParser
    participant AudioAnalyzer
    participant ScoringEngine
    
    User->>UI: Select score file
    User->>UI: Select audio file
    User->>UI: Click Analyze
    
    UI->>AppService: AnalyzePerformance(scoreFile, audioFile)
    
    AppService->>ScoreParser: ParseScore(scoreFile)
    ScoreParser-->>AppService: MusicScore
    
    AppService->>AudioAnalyzer: AnalyzeAudio(audioFile)
    AudioAnalyzer-->>AppService: DetectedNotes[]
    
    AppService->>ScoringEngine: CalculateScore(MusicScore, DetectedNotes[])
    ScoringEngine-->>AppService: AnalysisResult
    
    AppService-->>UI: AnalysisResult
    UI-->>User: Display results
```

## Score Format Support

The application uses a **Composite Pattern** for score parsing, making it easy to add new formats without changing the core application logic.

### Current Implementation
- **MIDI (.mid, .midi)**: Full support with built-in test generator
- **Composite Score Parser**: Manages multiple format parsers
- **Dynamic file filters**: Automatically generated based on registered parsers

### Adding New Formats
To add support for a new score format:
1. Create a new class implementing `IScoreParser`
2. Register it in `App.xaml.cs`:
   ```csharp
   compositeParser.RegisterParser(new YourFormatParser());
   ```
3. The UI automatically supports the new format

### Phase 1 (MVP) ✅
- **MIDI**: Complete with parser and test generator

### Phase 2 (Planned)
- **MusicXML**: Industry standard, good library support
- **Guitar Pro files**: Popular among guitarists
- **ABC notation**: Text-based, easy to parse
- **Custom JSON format**: For user-created exercises

## Scoring Algorithm

```mermaid
graph LR
    A[Expected Note] --> B{Match Found?}
    B -->|Yes| C[Calculate Timing Offset]
    B -->|No| D[Mark as Missed]
    
    C --> E{Within Tolerance?}
    E -->|Yes| F[Full Points]
    E -->|No| G[Partial Points]
    
    H[Detected Note] --> I{Expected?}
    I -->|No| J[Mark as Extra]
    I -->|Yes| B
```

## Key Design Decisions

1. **Reuse Basic Pitch Code**: The existing experiment code works well, so we'll wrap it in a service interface without modifications.

2. **Modular Architecture**: Clear separation of concerns allows for easy testing and future enhancements.

3. **Score Format Abstraction**: Internal MusicScore model decouples us from specific file formats.

4. **Configurable Timing**: Tolerance windows can be adjusted for different skill levels.

5. **Visual Feedback**: Real-time display of expected vs. played notes helps learning.

## Technology Stack

- **Framework**: .NET 6+ with WPF
- **Audio Processing**: NAudio + Basic Pitch ONNX
- **Score Parsing**: MusicXML via System.Xml, MIDI via DryWetMidi
- **Testing**: xUnit + Moq
- **UI Controls**: Standard WPF + Custom controls for notation

## Project Structure

```
GuitarTrainer/
├── src/
│   ├── GuitarTrainer.Domain/
│   │   ├── Models/
│   │   ├── Services/
│   │   └── Interfaces/
│   ├── GuitarTrainer.Application/
│   │   ├── Services/
│   │   └── DTOs/
│   ├── GuitarTrainer.Infrastructure/
│   │   ├── BasicPitch/
│   │   ├── Audio/
│   │   └── FileIO/
│   └── GuitarTrainer.UI/
│       ├── Views/
│       ├── ViewModels/
│       └── Controls/
├── tests/
│   ├── GuitarTrainer.Domain.Tests/
│   ├── GuitarTrainer.Application.Tests/
│   └── GuitarTrainer.Infrastructure.Tests/
└── lib/
    └── basic-pitch-experiment/ (existing code)
```