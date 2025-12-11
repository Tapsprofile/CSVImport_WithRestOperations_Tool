using System.Collections.ObjectModel;

namespace Backend.Models;

public sealed class EntityOperationResult
{
    public int Sequence { get; init; }
    public string EntityName { get; init; } = string.Empty;
    public string Endpoint { get; init; } = string.Empty;
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? GeneratedEntityId { get; set; }
    public string? ParentEntityId { get; set; }
    public int StatusCode { get; set; }
    public string ResponseSnippet { get; set; } = string.Empty;
    public IReadOnlyDictionary<string, string> Payload { get; init; } = ReadOnlyDictionary<string, string>.Empty;
}

public sealed class RowProcessResult
{
    public RowProcessResult(int rowNumber, IReadOnlyDictionary<string, string> inputValues)
    {
        RowNumber = rowNumber;
        InputValues = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(inputValues, StringComparer.OrdinalIgnoreCase));
    }

    public int RowNumber { get; }

    public IReadOnlyDictionary<string, string> InputValues { get; }

    public List<string> FailureReasons { get; } = new();

    public List<EntityOperationResult> EntityResults { get; } = new();

    public bool IsSuccess => FailureReasons.Count == 0 && EntityResults.All(entity => entity.Success);
}

public sealed class ImportSummary
{
    public ImportSummary(Guid runId, DateTimeOffset startedAt, DateTimeOffset completedAt, IReadOnlyList<RowProcessResult> rows)
    {
        RunId = runId;
        StartedAt = startedAt;
        CompletedAt = completedAt;
        Rows = rows;
    }

    public Guid RunId { get; }
    public DateTimeOffset StartedAt { get; }
    public DateTimeOffset CompletedAt { get; }

    public IReadOnlyList<RowProcessResult> Rows { get; }

    public int TotalRecords => Rows.Count;

    public int SuccessCount => Rows.Count(result => result.IsSuccess);

    public int FailureCount => TotalRecords - SuccessCount;
}
