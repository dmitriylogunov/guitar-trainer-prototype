using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Infrastructure.FileIO
{
    public class CompositeScoreParser : IScoreParser
    {
        private readonly List<IScoreParser> _parsers = new();
        private readonly Dictionary<string, IScoreParser> _parserMap = new();

        public string[] SupportedExtensions => _parsers.SelectMany(p => p.SupportedExtensions).Distinct().ToArray();

        public void RegisterParser(IScoreParser parser)
        {
            _parsers.Add(parser);
            
            foreach (var extension in parser.SupportedExtensions)
            {
                _parserMap[extension.ToLower()] = parser;
            }
        }

        public bool CanParse(string fileExtension)
        {
            return _parserMap.ContainsKey(fileExtension.ToLower());
        }

        public async Task<MusicScore> ParseAsync(string filePath)
        {
            var extension = Path.GetExtension(filePath).ToLower();
            
            if (!_parserMap.TryGetValue(extension, out var parser))
            {
                throw new NotSupportedException($"No parser registered for file extension: {extension}");
            }

            return await parser.ParseAsync(filePath);
        }

        public async Task<MusicScore> ParseAsync(Stream stream, string fileExtension)
        {
            var extension = fileExtension.ToLower();
            
            if (!_parserMap.TryGetValue(extension, out var parser))
            {
                throw new NotSupportedException($"No parser registered for file extension: {extension}");
            }

            return await parser.ParseAsync(stream, fileExtension);
        }

        public string GetSupportedFormatsFilter()
        {
            var filters = new List<string>();
            
            // Add "All Supported" filter
            var allExtensions = SupportedExtensions.Select(ext => $"*{ext}").ToArray();
            filters.Add($"All Supported Files ({string.Join(";", allExtensions)})|{string.Join(";", allExtensions)}");
            
            // Add individual format filters
            foreach (var parser in _parsers)
            {
                var extensions = parser.SupportedExtensions.Select(ext => $"*{ext}").ToArray();
                var name = parser.GetType().Name.Replace("ScoreParser", "").Replace("Parser", "");
                filters.Add($"{name} Files ({string.Join(";", extensions)})|{string.Join(";", extensions)}");
            }
            
            // Add "All Files" filter
            filters.Add("All Files (*.*)|*.*");
            
            return string.Join("|", filters);
        }
    }
}