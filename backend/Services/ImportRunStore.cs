using System.Collections.Concurrent;
using Backend.Models;
using Backend.Services.Interfaces;

namespace Backend.Services;

public sealed class ImportRunStore : IImportRunStore
{
    private readonly ConcurrentQueue<ImportSummary> _runs = new();
    private readonly int _maxRuns;

    public ImportRunStore(int maxRuns = 20)
    {
        _maxRuns = Math.Max(1, maxRuns);
    }

    public void Add(ImportSummary summary)
    {
        _runs.Enqueue(summary);

        while (_runs.Count > _maxRuns && _runs.TryDequeue(out _))
        {
            // drop oldest items to keep memory bounded
        }
    }

    public IReadOnlyCollection<ImportSummary> GetRecent(int take = 5)
    {
        var items = _runs.ToArray();
        return items
            .OrderByDescending(summary => summary.CompletedAt)
            .Take(Math.Max(1, take))
            .ToArray();
    }
}
