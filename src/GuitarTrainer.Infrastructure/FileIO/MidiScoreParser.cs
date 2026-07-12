using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;
using DryWetMidiNote = Melanchall.DryWetMidi.Interaction.Note;
using DryWetMidiTimeSignature = Melanchall.DryWetMidi.Interaction.TimeSignature;
using DomainNote = GuitarTrainer.Domain.Models.Note;
using DomainTimeSignature = GuitarTrainer.Domain.Models.TimeSignature;

namespace GuitarTrainer.Infrastructure.FileIO
{
    public class MidiScoreParser : IScoreParser
    {
        public string[] SupportedExtensions => new[] { ".mid", ".midi" };

        public bool CanParse(string fileExtension)
        {
            return SupportedExtensions.Contains(fileExtension.ToLower());
        }

        public async Task<MusicScore> ParseAsync(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            return await ParseAsync(stream, Path.GetExtension(filePath), Path.GetFileNameWithoutExtension(filePath));
        }

        public async Task<MusicScore> ParseAsync(Stream stream, string fileExtension)
        {
            return await ParseAsync(stream, fileExtension, "Untitled");
        }

        private async Task<MusicScore> ParseAsync(Stream stream, string fileExtension, string title)
        {
            return await Task.Run(() => ParseMidi(stream, title));
        }

        private MusicScore ParseMidi(Stream stream, string title)
        {
            var midiFile = MidiFile.Read(stream);
            var tempoMap = midiFile.GetTempoMap();

            var score = new MusicScore
            {
                Title = title,
                Notes = new List<DomainNote>()
            };

            // Get tempo from first tempo change
            var tempoChanges = tempoMap.GetTempoChanges();
            if (tempoChanges.Any())
            {
                var firstTempo = tempoChanges.First();
                score.Tempo = (float)(60_000_000.0 / firstTempo.Value.MicrosecondsPerQuarterNote);
            }

            // Get time signature
            var timeSignatureChanges = tempoMap.GetTimeSignatureChanges();
            if (timeSignatureChanges.Any())
            {
                var firstTimeSig = timeSignatureChanges.First().Value;
                score.TimeSignature = new DomainTimeSignature(firstTimeSig.Numerator, firstTimeSig.Denominator);
            }

            // Extract notes from all tracks
            foreach (var trackChunk in midiFile.GetTrackChunks())
            {
                var notes = trackChunk.GetNotes();
                
                foreach (var note in notes)
                {
                    var startTime = (float)note.TimeAs<MetricTimeSpan>(tempoMap).TotalSeconds;
                    var endTimeMetric = TimeConverter.ConvertTo<MetricTimeSpan>(note.Time + note.Length, tempoMap);
                    var endTime = (float)endTimeMetric.TotalSeconds;
                    
                    score.Notes.Add(new DomainNote
                    {
                        MidiNote = note.NoteNumber,
                        StartTime = startTime,
                        Duration = endTime - startTime,
                        Velocity = note.Velocity / 127f
                    });
                }
            }

            // Sort notes by start time
            score.Notes = score.Notes.OrderBy(n => n.StartTime).ToList();

            // Generate measures based on time signature
            GenerateMeasures(score);

            return score;
        }

        private void GenerateMeasures(MusicScore score)
        {
            if (!score.Notes.Any()) return;

            var measureDuration = score.TimeSignature.Numerator * score.TimeSignature.BeatDuration(score.Tempo);
            var currentTime = 0f;
            var measureNumber = 1;

            while (currentTime < score.Duration)
            {
                var measure = new Measure
                {
                    Number = measureNumber++,
                    StartTime = currentTime,
                    Duration = measureDuration,
                    Notes = score.GetNotesInTimeRange(currentTime, currentTime + measureDuration)
                };
                
                score.Measures.Add(measure);
                currentTime += measureDuration;
            }
        }
    }
}