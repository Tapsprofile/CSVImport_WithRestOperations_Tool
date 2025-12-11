using Backend.Models;

namespace Backend.Services.Interfaces;

public interface IImportRunStore
{
    void Add(ImportSummary summary);

    IReadOnlyCollection<ImportSummary> GetRecent(int take = 5);
}
