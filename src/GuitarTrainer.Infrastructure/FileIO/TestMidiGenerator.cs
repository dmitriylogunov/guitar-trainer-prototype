using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;
using Melanchall.DryWetMidi.Common;

namespace GuitarTrainer.Infrastructure.FileIO
{
    public static class TestMidiGenerator
    {
        public static void GenerateScaleExercise(string outputPath, int rootNote = 60, int tempo = 120)
        {
            var midiFile = new MidiFile();
            var trackChunk = new TrackChunk();
            midiFile.Chunks.Add(trackChunk);
            
            // Set time division (480 ticks per quarter note is standard)
            midiFile.TimeDivision = new TicksPerQuarterNoteTimeDivision(480);

            // Set tempo
            trackChunk.Events.Add(new SetTempoEvent(tempo.ToMicrosecondsPerQuarterNote()));
            trackChunk.Events.Add(new SequenceTrackNameEvent("C Major Scale Exercise"));
            
            var tempoMap = TempoMap.Create(midiFile.TimeDivision, Tempo.FromBeatsPerMinute(tempo));
            
            using (var notesManager = trackChunk.ManageNotes())
            {
                var notes = new List<Note>();
                
                // C Major scale up and down
                int[] scale = { 0, 2, 4, 5, 7, 9, 11, 12, 11, 9, 7, 5, 4, 2, 0 };
                
                for (int i = 0; i < scale.Length; i++)
                {
                    // Create note with proper timing
                    var startTime = TimeConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, i * 500), // Start time in milliseconds
                        tempoMap);
                    var length = TimeConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, 450), // Note duration (slightly shorter for separation)
                        tempoMap);
                    
                    var note = new Note(
                        (SevenBitNumber)(rootNote + scale[i]),
                        length,
                        startTime);
                    
                    notes.Add(note);
                }
                
                notesManager.Objects.Add(notes);
            }

            midiFile.Write(outputPath, overwriteFile: true);
        }

        public static void GenerateChordProgression(string outputPath, int tempo = 90)
        {
            var midiFile = new MidiFile();
            var trackChunk = new TrackChunk();
            midiFile.Chunks.Add(trackChunk);
            
            // Set time division
            midiFile.TimeDivision = new TicksPerQuarterNoteTimeDivision(480);

            // Set tempo
            trackChunk.Events.Add(new SetTempoEvent(tempo.ToMicrosecondsPerQuarterNote()));
            trackChunk.Events.Add(new SequenceTrackNameEvent("Chord Progression Exercise"));
            
            var tempoMap = TempoMap.Create(midiFile.TimeDivision, Tempo.FromBeatsPerMinute(tempo));
            
            using (var notesManager = trackChunk.ManageNotes())
            {
                var notes = new List<Note>();
                
                // Simple I-V-vi-IV progression in C major
                // C - G - Am - F
                var chords = new[]
                {
                    new[] { 48, 52, 55, 60 }, // C (C3, E3, G3, C4)
                    new[] { 43, 47, 50, 55 }, // G (G2, B2, D3, G3)
                    new[] { 45, 48, 52, 57 }, // Am (A2, C3, E3, A3)
                    new[] { 41, 45, 48, 53 }  // F (F2, A2, C3, F3)
                };
                
                for (int chordIndex = 0; chordIndex < chords.Length; chordIndex++)
                {
                    // Convert time to MIDI ticks
                    var startTime = TimeConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, chordIndex * 1000), // 1 second per chord
                        tempoMap);
                    var length = TimeConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, 900), // 900ms duration
                        tempoMap);
                    
                    foreach (var noteNumber in chords[chordIndex])
                    {
                        var note = new Note(
                            (SevenBitNumber)noteNumber,
                            length,
                            startTime);
                        
                        notes.Add(note);
                    }
                }
                
                notesManager.Objects.Add(notes);
            }

            midiFile.Write(outputPath, overwriteFile: true);
        }

        public static void GenerateSimpleMelody(string outputPath, string title = "Simple Melody", int tempo = 100)
        {
            var midiFile = new MidiFile();
            var trackChunk = new TrackChunk();
            midiFile.Chunks.Add(trackChunk);
            
            // Set time division
            midiFile.TimeDivision = new TicksPerQuarterNoteTimeDivision(480);

            // Set tempo
            trackChunk.Events.Add(new SetTempoEvent(tempo.ToMicrosecondsPerQuarterNote()));
            trackChunk.Events.Add(new SequenceTrackNameEvent(title));
            
            var tempoMap = TempoMap.Create(midiFile.TimeDivision, Tempo.FromBeatsPerMinute(tempo));
            
            using (var notesManager = trackChunk.ManageNotes())
            {
                var notes = new List<Note>();
                
                // "Twinkle Twinkle Little Star" in C
                var melody = new[]
                {
                    (note: 60, duration: 500), // C
                    (note: 60, duration: 500), // C
                    (note: 67, duration: 500), // G
                    (note: 67, duration: 500), // G
                    (note: 69, duration: 500), // A
                    (note: 69, duration: 500), // A
                    (note: 67, duration: 1000), // G (longer)
                    
                    (note: 65, duration: 500), // F
                    (note: 65, duration: 500), // F
                    (note: 64, duration: 500), // E
                    (note: 64, duration: 500), // E
                    (note: 62, duration: 500), // D
                    (note: 62, duration: 500), // D
                    (note: 60, duration: 1000), // C (longer)
                };
                
                int currentTimeMs = 0;
                foreach (var (noteNumber, durationMs) in melody)
                {
                    // Convert milliseconds to MIDI ticks
                    var startTime = TimeConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, currentTimeMs),
                        tempoMap);
                    var length = TimeConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, durationMs * 9 / 10), // 90% of duration for note separation
                        tempoMap);
                    
                    var note = new Note(
                        (SevenBitNumber)noteNumber,
                        length,
                        startTime);
                    
                    notes.Add(note);
                    currentTimeMs += durationMs;
                }
                
                notesManager.Objects.Add(notes);
            }

            midiFile.Write(outputPath, overwriteFile: true);
        }

        private static long ToMicrosecondsPerQuarterNote(this int bpm)
        {
            return 60_000_000 / bpm;
        }
    }
}