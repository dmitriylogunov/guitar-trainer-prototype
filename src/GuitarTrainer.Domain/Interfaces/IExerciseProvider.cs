using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Interfaces
{
    public interface IExerciseProvider
    {
        IReadOnlyList<Exercise> GetAll();
        Exercise? GetById(string id);
    }
}
