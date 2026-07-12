using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;
using DomainNote = GuitarTrainer.Domain.Models.Note;
using DomainTimeSignature = GuitarTrainer.Domain.Models.TimeSignature;

namespace GuitarTrainer.Infrastructure.FileIO
{
    /// <summary>
    /// Parses uncompressed (.musicxml/.xml) and compressed (.mxl) MusicXML
    /// score-partwise files. Reads the first part only; handles tempo, time
    /// signature, chords, ties, and guitar tab string/fret hints. Grace notes,
    /// repeats and dynamics are ignored.
    /// </summary>
    public class MusicXmlScoreParser : IScoreParser
    {
        public string[] SupportedExtensions => new[] { ".musicxml", ".xml", ".mxl" };

        public bool CanParse(string fileExtension)
        {
            return SupportedExtensions.Contains(fileExtension.ToLower());
        }

        public async Task<MusicScore> ParseAsync(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            return await ParseAsync(stream, Path.GetExtension(filePath),
                Path.GetFileNameWithoutExtension(filePath));
        }

        public async Task<MusicScore> ParseAsync(Stream stream, string fileExtension)
        {
            return await ParseAsync(stream, fileExtension, "Untitled");
        }

        private async Task<MusicScore> ParseAsync(Stream stream, string fileExtension, string fallbackTitle)
        {
            return await Task.Run(() =>
            {
                var doc = LoadDocument(stream, fileExtension);
                return ParseDocument(doc, fallbackTitle);
            });
        }

        private static XDocument LoadDocument(Stream stream, string fileExtension)
        {
            if (fileExtension.ToLower() == ".mxl")
            {
                using var xmlStream = ExtractMxl(stream);
                return LoadXml(xmlStream);
            }

            return LoadXml(stream);
        }

        private static XDocument LoadXml(Stream stream)
        {
            // MusicXML files carry DOCTYPEs; disable DTD resolution so parsing
            // never reaches out to the network.
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null
            };
            using var reader = XmlReader.Create(stream, settings);
            return XDocument.Load(reader);
        }

        private static Stream ExtractMxl(Stream mxlStream)
        {
            using var archive = new ZipArchive(mxlStream, ZipArchiveMode.Read, leaveOpen: true);

            string? rootPath = null;
            var container = archive.GetEntry("META-INF/container.xml");
            if (container != null)
            {
                using var cs = container.Open();
                var cdoc = XDocument.Load(cs);
                rootPath = cdoc.Descendants()
                    .FirstOrDefault(e => e.Name.LocalName == "rootfile")?
                    .Attribute("full-path")?.Value;
            }

            var entry = rootPath != null ? archive.GetEntry(rootPath) : null;
            entry ??= archive.Entries.FirstOrDefault(e =>
                e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) &&
                !e.FullName.StartsWith("META-INF/", StringComparison.OrdinalIgnoreCase));

            if (entry == null)
                throw new InvalidDataException("No MusicXML score found inside the .mxl archive.");

            var ms = new MemoryStream();
            using (var es = entry.Open())
                es.CopyTo(ms);
            ms.Position = 0;
            return ms;
        }

        private static MusicScore ParseDocument(XDocument doc, string fallbackTitle)
        {
            var root = doc.Root ?? throw new InvalidDataException("Empty MusicXML document.");

            if (root.Name.LocalName == "score-timewise")
                throw new NotSupportedException("score-timewise MusicXML is not supported; export as score-partwise.");
            if (root.Name.LocalName != "score-partwise")
                throw new NotSupportedException($"Unsupported MusicXML root element '{root.Name.LocalName}'.");

            var score = new MusicScore
            {
                Title = ReadTitle(root, fallbackTitle),
                Notes = new List<DomainNote>()
            };

            var part = Elements(root, "part").FirstOrDefault()
                ?? throw new InvalidDataException("MusicXML contains no <part>.");

            int divisions = 1;
            float tempo = 120f;
            bool tempoSet = false;
            bool timeSigSet = false;
            double cursor = 0.0;
            double lastStartTime = 0.0;
            var openTies = new Dictionary<int, DomainNote>();

            foreach (var measure in Elements(part, "measure"))
            {
                foreach (var el in measure.Elements())
                {
                    switch (el.Name.LocalName)
                    {
                        case "attributes":
                            var div = Elements(el, "divisions").FirstOrDefault();
                            if (div != null && int.TryParse(div.Value, out var d) && d > 0)
                                divisions = d;
                            if (!timeSigSet)
                            {
                                var time = Elements(el, "time").FirstOrDefault();
                                var beats = time == null ? null : Elements(time, "beats").FirstOrDefault();
                                var beatType = time == null ? null : Elements(time, "beat-type").FirstOrDefault();
                                if (beats != null && beatType != null &&
                                    int.TryParse(beats.Value, out var num) && int.TryParse(beatType.Value, out var den))
                                {
                                    score.TimeSignature = new DomainTimeSignature(num, den);
                                    timeSigSet = true;
                                }
                            }
                            break;

                        case "direction":
                        case "sound":
                            var t = ReadTempo(el);
                            if (t.HasValue)
                            {
                                tempo = t.Value;
                                if (!tempoSet) { score.Tempo = tempo; tempoSet = true; }
                            }
                            break;

                        case "backup":
                            cursor -= DurationSeconds(el, divisions, tempo);
                            if (cursor < 0) cursor = 0;
                            break;

                        case "forward":
                            cursor += DurationSeconds(el, divisions, tempo);
                            break;

                        case "note":
                            ProcessNote(el, score, divisions, tempo, ref cursor, ref lastStartTime, openTies);
                            break;
                    }
                }
            }

            return score;
        }

        private static void ProcessNote(XElement note, MusicScore score, int divisions, float tempo,
            ref double cursor, ref double lastStartTime, Dictionary<int, DomainNote> openTies)
        {
            bool isChord = Elements(note, "chord").Any();
            bool isRest = Elements(note, "rest").Any();
            bool isGrace = Elements(note, "grace").Any();
            double durationSeconds = DurationSeconds(note, divisions, tempo);

            if (isGrace)
                return; // grace notes ignored, no cursor advance

            if (isRest)
            {
                cursor += durationSeconds;
                return;
            }

            var pitch = Elements(note, "pitch").FirstOrDefault();
            if (pitch == null)
            {
                if (!isChord) cursor += durationSeconds;
                return;
            }

            int midi = PitchToMidi(pitch);
            double startTime = isChord ? lastStartTime : cursor;

            var tieTypes = Elements(note, "tie").Select(x => x.Attribute("type")?.Value).ToList();
            bool tieStop = tieTypes.Contains("stop");
            bool tieStart = tieTypes.Contains("start");

            if (tieStop && openTies.TryGetValue(midi, out var open))
            {
                // Continuation of a tied note: extend its duration, don't emit a new note.
                open.Duration += (float)durationSeconds;
                if (!tieStart)
                    openTies.Remove(midi);
            }
            else
            {
                var domainNote = new DomainNote
                {
                    MidiNote = midi,
                    StartTime = (float)startTime,
                    Duration = (float)durationSeconds,
                    Velocity = 1.0f
                };

                ReadTabHint(note, domainNote);
                score.Notes.Add(domainNote);

                if (tieStart)
                    openTies[midi] = domainNote;
            }

            if (!isChord)
            {
                lastStartTime = cursor;
                cursor += durationSeconds;
            }
        }

        private static double DurationSeconds(XElement el, int divisions, float tempo)
        {
            var dur = Elements(el, "duration").FirstOrDefault();
            if (dur == null || !int.TryParse(dur.Value, out var divs))
                return 0.0;
            // seconds per division = 60 / tempo / divisions
            return divs * (60.0 / tempo / divisions);
        }

        private static int PitchToMidi(XElement pitch)
        {
            var step = Elements(pitch, "step").FirstOrDefault()?.Value ?? "C";
            var octave = Elements(pitch, "octave").FirstOrDefault();
            int oct = octave != null && int.TryParse(octave.Value, out var o) ? o : 4;
            var alterEl = Elements(pitch, "alter").FirstOrDefault();
            int alter = alterEl != null && int.TryParse(alterEl.Value, out var a) ? a : 0;

            int stepVal = step.ToUpper() switch
            {
                "C" => 0,
                "D" => 2,
                "E" => 4,
                "F" => 5,
                "G" => 7,
                "A" => 9,
                "B" => 11,
                _ => 0
            };

            return (oct + 1) * 12 + stepVal + alter;
        }

        private static void ReadTabHint(XElement note, DomainNote domainNote)
        {
            var technical = note.Descendants().FirstOrDefault(e => e.Name.LocalName == "technical");
            if (technical == null) return;

            var stringEl = Elements(technical, "string").FirstOrDefault();
            var fretEl = Elements(technical, "fret").FirstOrDefault();
            if (stringEl != null && fretEl != null &&
                int.TryParse(stringEl.Value, out var s) && int.TryParse(fretEl.Value, out var f))
            {
                domainNote.StringNumber = s;
                domainNote.FretNumber = f;
            }
        }

        private static float? ReadTempo(XElement el)
        {
            // <sound tempo="..."> either directly or nested inside a <direction>.
            var sound = el.Name.LocalName == "sound"
                ? el
                : el.Descendants().FirstOrDefault(e => e.Name.LocalName == "sound" && e.Attribute("tempo") != null);
            var tempoAttr = sound?.Attribute("tempo")?.Value;
            if (tempoAttr != null && float.TryParse(tempoAttr,
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t))
                return t;

            var perMinute = el.Descendants().FirstOrDefault(e => e.Name.LocalName == "per-minute");
            if (perMinute != null && float.TryParse(perMinute.Value,
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pm))
                return pm;

            return null;
        }

        private static string ReadTitle(XElement root, string fallbackTitle)
        {
            var workTitle = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "work-title")?.Value;
            if (!string.IsNullOrWhiteSpace(workTitle)) return workTitle.Trim();

            var movementTitle = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "movement-title")?.Value;
            if (!string.IsNullOrWhiteSpace(movementTitle)) return movementTitle.Trim();

            return fallbackTitle;
        }

        private static IEnumerable<XElement> Elements(XElement parent, string localName)
            => parent.Elements().Where(e => e.Name.LocalName == localName);
    }
}
