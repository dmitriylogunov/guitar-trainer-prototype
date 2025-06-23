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

            // Set tempo
            var tempoMap = TempoMap.Create(Tempo.FromBeatsPerMinute(tempo));
            
            using (var notesManager = trackChunk.ManageNotes())
            {
                var notes = new List<Note>();
                
                // C Major scale up and down
                int[] scale = { 0, 2, 4, 5, 7, 9, 11, 12, 11, 9, 7, 5, 4, 2, 0 };
                
                for (int i = 0; i < scale.Length; i++)
                {
                    var note = new Note(
                        (SevenBitNumber)(rootNote + scale[i]),
                        LengthConverter.ConvertFrom(
                            new MetricTimeSpan(0, 0, 0, 500), // 500ms per note
                            i * 500,
                            tempoMap),
                        i * 500);
                    
                    notes.Add(note);
                }
                
                notesManager.Objects.Add(notes);
            }

            // Add tempo change
            trackChunk.Events.Insert(0, new SetTempoEvent(tempo.ToMicrosecondsPerQuarterNote()));
            
            // Add track name
            trackChunk.Events.Insert(0, new SequenceTrackNameEvent("C Major Scale Exercise"));

            midiFile.Write(outputPath, overwriteFile: true);
        }

        public static void GenerateChordProgression(string outputPath, int tempo = 90)
        {
            var midiFile = new MidiFile();
            var trackChunk = new TrackChunk();
            midiFile.Chunks.Add(trackChunk);

            var tempoMap = TempoMap.Create(Tempo.FromBeatsPerMinute(tempo));
            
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
                    var startTime = chordIndex * 1000; // 1 second per chord
                    var length = LengthConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, 900), // 900ms duration
                        startTime,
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

            trackChunk.Events.Insert(0, new SetTempoEvent(tempo.ToMicrosecondsPerQuarterNote()));
            trackChunk.Events.Insert(0, new SequenceTrackNameEvent("Chord Progression Exercise"));

            midiFile.Write(outputPath, overwriteFile: true);
        }

        public static void GenerateSimpleMelody(string outputPath, string title = "Simple Melody", int tempo = 100)
        {
            var midiFile = new MidiFile();
            var trackChunk = new TrackChunk();
            midiFile.Chunks.Add(trackChunk);

            var tempoMap = TempoMap.Create(Tempo.FromBeatsPerMinute(tempo));
            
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
                
                int currentTime = 0;
                foreach (var (noteNumber, duration) in melody)
                {
                    var length = LengthConverter.ConvertFrom(
                        new MetricTimeSpan(0, 0, 0, duration),
                        currentTime,
                        tempoMap);
                    
                    var note = new Note(
                        (SevenBitNumber)noteNumber,
                        length,
                        currentTime);
                    
                    notes.Add(note);
                    currentTime += duration;
                }
                
                notesManager.Objects.Add(notes);
            }

            trackChunk.Events.Insert(0, new SetTempoEvent(tempo.ToMicrosecondsPerQuarterNote()));
            trackChunk.Events.Insert(0, new SequenceTrackNameEvent(title));

            midiFile.Write(outputPath, overwriteFile: true);
        }

        private static long ToMicrosecondsPerQuarterNote(this int bpm)
        {
            return 60_000_000 / bpm;
        }
    }
}