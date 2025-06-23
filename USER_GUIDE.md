# Guitar Trainer User Guide

## Quick Start

### 1. Generate Test MIDI Files

The application includes a built-in MIDI generator for testing:

1. Go to **File → Generate Test MIDI**
2. Choose from three options:
   - **C Major Scale**: Simple up and down scale exercise
   - **Chord Progression**: I-V-vi-IV progression (C-G-Am-F)
   - **Twinkle Twinkle Little Star**: Classic melody for testing

3. Save the MIDI file wherever you want
4. The file is **automatically loaded** as your score

### 2. Load Your Own Score

1. Click **Browse Score...**
2. Select a MIDI file (.mid or .midi)
3. The application will parse and prepare the score

### 3. Load Audio Recording

1. Click **Browse Audio...**
2. Select your guitar recording (WAV, MP3, or M4A)
3. Make sure it's a recording of the same piece as the score

### 4. Configure Analysis

- **Difficulty Level**: Choose Beginner, Intermediate, or Advanced
  - Beginner: ±200ms timing tolerance
  - Intermediate: ±100ms timing tolerance
  - Advanced: ±60ms timing tolerance
- **Note Detection Threshold**: Adjust if notes aren't being detected properly

### 5. Analyze Performance

1. Click **Analyze Performance**
2. Wait for the analysis to complete
3. Review your results:
   - **Overall Score**: Percentage score with color coding
   - **Pitch Accuracy**: How many correct notes you played
   - **Timing Accuracy**: How close your timing was
   - **Visual Comparison**: See expected vs. detected notes

## Understanding the Results

### Score Breakdown
- **Green (90%+)**: Excellent performance
- **Orange (70-89%)**: Good performance with room for improvement
- **Red (<70%)**: Needs more practice

### Visual Display
- **Top Panel**: Expected notes from the score
- **Bottom Panel**: Your detected notes with quality indicators
  - Green: Perfect timing
  - Yellow-Green: Good timing
  - Orange: Fair timing
  - Red: Poor timing or wrong notes

### Error Log
If something goes wrong:
- The error log appears at the bottom of the window
- Click **Copy Log** to copy error details
- Share with support if needed

## Tips for Best Results

1. **Recording Quality**:
   - Record in a quiet environment
   - Ensure clear, distinct notes
   - Avoid background noise

2. **Start Simple**:
   - Use the built-in test MIDIs first
   - Practice with single notes before chords
   - Gradually increase complexity

3. **Timing Practice**:
   - Start with Beginner difficulty
   - Focus on consistent tempo
   - Use a metronome while recording

## Troubleshooting

### "No notes detected"
- Check your audio file is not silent
- Increase the Note Detection Threshold
- Ensure the audio is clear and loud enough

### "Poor timing scores"
- Check if you're playing at the same tempo as the MIDI
- Try the Beginner difficulty setting
- Practice with a metronome

### Application crashes
- Check the error log for details
- Ensure you have .NET 8.0 installed
- Verify the Basic Pitch model is properly set up (see README)

## Keyboard Shortcuts

- **Alt+F**: Open File menu
- **Alt+F4**: Exit application
- **Ctrl+C**: Copy (when error log is focused)

## Future Features

- Live recording with rhythm guide
- Support for MusicXML and Guitar Pro files
- Practice mode with looping sections
- Tempo adjustment for practice