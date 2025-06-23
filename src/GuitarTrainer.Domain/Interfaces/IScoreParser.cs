using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Interfaces
{
    public interface IScoreParser
    {
        Task<MusicScore> ParseAsync(string filePath);
        Task<MusicScore> ParseAsync(Stream stream, string fileExtension);
        bool CanParse(string fileExtension);
        string[] SupportedExtensions { get; }
    }
}