using System.Globalization;
using Backend.Models;
using Backend.Services.Interfaces;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Http;

namespace Backend.Services;

public sealed class CsvImportService : ICsvImportService
{
    private static readonly CsvConfiguration CsvConfig = new(CultureInfo.InvariantCulture)
    {
        PrepareHeaderForMatch = args => args.Header.Trim(),
        MissingFieldFound = null
    };

    private readonly ILogger<CsvImportService> _logger;
    private readonly IImportRunStore _runStore;

    public CsvImportService(ILogger<CsvImportService> logger, IImportRunStore runStore)
    {
        _logger = logger;
        _runStore = runStore;
    }

    public async Task<ImportSummary> ProcessAsync(IFormFile dataFile, IFormFile mappingFile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dataFile);
        ArgumentNullException.ThrowIfNull(mappingFile);

        if (dataFile.Length == 0)
        {
            throw new InvalidOperationException("CSV data file is empty.");
        }

        if (mappingFile.Length == 0)
        {
            throw new InvalidOperationException("Mapping file is empty.");
        }

        var start = DateTimeOffset.UtcNow;
        var mappings = await ParseMappingsAsync(mappingFile, cancellationToken);

        if (mappings.Count == 0)
        {
            throw new InvalidOperationException("Mapping file did not contain any usable rows.");
        }

        var groupedMappings = mappings
            .GroupBy(mapping => mapping.Sequence)
            .OrderBy(group => group.Key)
            .Select(group => group.ToArray())
            .ToArray();

        var dataRows = await ParseDataRowsAsync(dataFile, cancellationToken);

        var rowResults = new List<RowProcessResult>(dataRows.Count);

        foreach (var row in dataRows)
        {
            var rowResult = new RowProcessResult(row.RowNumber, row.Values);
            ProcessRow(rowResult, groupedMappings);
            rowResults.Add(rowResult);
        }

        var summary = new ImportSummary(Guid.NewGuid(), start, DateTimeOffset.UtcNow, rowResults);
        _runStore.Add(summary);

        return summary;
    }

    private static async Task<List<RowData>> ParseDataRowsAsync(IFormFile dataFile, CancellationToken cancellationToken)
    {
        await using var stream = dataFile.OpenReadStream();
        using var reader = new StreamReader(stream);
        using var csv = new CsvReader(reader, CsvConfig);

        var rows = new List<RowData>();
        if (!await csv.ReadAsync())
        {
            return rows;
        }

        csv.ReadHeader();
        var headers = csv.HeaderRecord ?? Array.Empty<string>();
        var rowNumber = 1;

        while (await csv.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var header in headers)
            {
                values[header] = csv.GetField(header) ?? string.Empty;
            }

            rows.Add(new RowData(rowNumber++, values));
        }

        return rows;
    }

    private static async Task<List<EntityMapping>> ParseMappingsAsync(IFormFile mappingFile, CancellationToken cancellationToken)
    {
        await using var stream = mappingFile.OpenReadStream();
        using var reader = new StreamReader(stream);
        using var csv = new CsvReader(reader, CsvConfig);

        var mappings = new List<EntityMapping>();

        await foreach (var record in csv.GetRecordsAsync<MappingCsvRow>().WithCancellation(cancellationToken))
        {
            var sequence = record.Sequence > 0 ? record.Sequence : 1;

            if (string.IsNullOrWhiteSpace(record.Entity) ||
                string.IsNullOrWhiteSpace(record.Header) ||
                string.IsNullOrWhiteSpace(record.FieldUuid))
            {
                continue;
            }

            mappings.Add(new EntityMapping(sequence, record.Entity.Trim(), record.Header.Trim(), record.FieldUuid.Trim()));
        }

        return mappings;
    }

    private void ProcessRow(RowProcessResult rowResult, IReadOnlyList<EntityMapping[]> groupedMappings)
    {
        string? previousEntityId = null;

        foreach (var group in groupedMappings)
        {
            var entityName = group[0].EntityName;
            var payload = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var missingHeaders = new List<string>();

            foreach (var mapping in group)
            {
                if (!rowResult.InputValues.TryGetValue(mapping.NormalizedHeader, out var value) ||
                    string.IsNullOrWhiteSpace(value))
                {
                    missingHeaders.Add(mapping.Header);
                    continue;
                }

                payload[mapping.FieldUuid] = value;
            }

            if (!string.IsNullOrWhiteSpace(previousEntityId))
            {
                payload["__parentId"] = previousEntityId;
            }

            var entityResult = new EntityOperationResult
            {
                Sequence = group[0].Sequence,
                EntityName = entityName,
                ParentEntityId = previousEntityId,
                Payload = new Dictionary<string, string>(payload, StringComparer.OrdinalIgnoreCase)
            };

            if (payload.Count == 0)
            {
                entityResult.Success = false;
                entityResult.Message = $"Entity '{entityName}' skipped because no mapped values were provided.";
                rowResult.FailureReasons.Add(entityResult.Message);
                rowResult.EntityResults.Add(entityResult);
                continue;
            }

            if (missingHeaders.Count > 0)
            {
                var warning = $"Missing headers for entity '{entityName}': {string.Join(", ", missingHeaders)}";
                _logger.LogWarning("{Warning} (row {Row})", warning, rowResult.RowNumber);
            }

            try
            {
                entityResult.GeneratedEntityId = Guid.NewGuid().ToString();
                entityResult.Success = true;
                entityResult.Message = "Simulated POST completed";
                previousEntityId = entityResult.GeneratedEntityId;
            }
            catch (Exception ex)
            {
                entityResult.Success = false;
                entityResult.Message = ex.Message;
                rowResult.FailureReasons.Add($"Entity '{entityName}' failed: {ex.Message}");
                _logger.LogError(ex, "Entity {Entity} failed for row {Row}", entityName, rowResult.RowNumber);
            }

            rowResult.EntityResults.Add(entityResult);

            if (!entityResult.Success)
            {
                break;
            }
        }
    }

    private sealed record RowData(int RowNumber, IReadOnlyDictionary<string, string> Values);

    private sealed class MappingCsvRow
    {
        public int Sequence { get; init; } = 1;
        public string Entity { get; init; } = string.Empty;
        public string Header { get; init; } = string.Empty;
        public string FieldUuid { get; init; } = string.Empty;
    }
}
