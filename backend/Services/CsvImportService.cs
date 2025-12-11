using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Models;
using Backend.Options;
using Backend.Services.Interfaces;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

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
    private readonly IHttpClientFactory _httpClientFactory;

    public CsvImportService(
        ILogger<CsvImportService> logger,
        IImportRunStore runStore,
        IHttpClientFactory httpClientFactory,
        IOptions<RemoteApiOptions> remoteApiOptions)
    {
        _logger = logger;
        _runStore = runStore;
        _httpClientFactory = httpClientFactory;
        _ = remoteApiOptions.Value; // force validation/registration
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
            await ProcessRowAsync(rowResult, groupedMappings, cancellationToken);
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

            if (string.IsNullOrWhiteSpace(record.Endpoint))
            {
                throw new InvalidOperationException($"Mapping row for entity '{record.Entity}' is missing the Endpoint column.");
            }

            mappings.Add(new EntityMapping(
                sequence,
                record.Entity.Trim(),
                record.Header.Trim(),
                record.FieldUuid.Trim(),
                record.Endpoint.Trim()));
        }

        return mappings;
    }

    private async Task ProcessRowAsync(RowProcessResult rowResult, IReadOnlyList<EntityMapping[]> groupedMappings, CancellationToken cancellationToken)
    {
        string? previousEntityId = null;

        foreach (var group in groupedMappings)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var entityName = group[0].EntityName;
            var endpoint = group[0].NormalizedEndpoint;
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
                Endpoint = endpoint,
                ParentEntityId = previousEntityId,
                Payload = new Dictionary<string, string>(payload, StringComparer.OrdinalIgnoreCase)
            };

            if (string.IsNullOrWhiteSpace(endpoint))
            {
                var reason = $"Entity '{entityName}' is missing an endpoint URL in the mapping sheet.";
                entityResult.Success = false;
                entityResult.Message = reason;
                rowResult.FailureReasons.Add(reason);
                rowResult.EntityResults.Add(entityResult);
                break;
            }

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

            var dispatchResult = await SendPayloadAsync(endpoint, payload, cancellationToken);
            entityResult.StatusCode = dispatchResult.StatusCode;
            entityResult.ResponseSnippet = dispatchResult.ResponseSnippet;

            if (!dispatchResult.Success)
            {
                entityResult.Success = false;
                entityResult.Message = dispatchResult.Message;
                rowResult.FailureReasons.Add($"Entity '{entityName}' failed: {dispatchResult.Message}");
                rowResult.EntityResults.Add(entityResult);
                _logger.LogWarning("Entity {Entity} failed for row {Row}: {Message}", entityName, rowResult.RowNumber, dispatchResult.Message);
                break;
            }

            if (string.IsNullOrWhiteSpace(dispatchResult.EntityId))
            {
                var reason = $"Entity '{entityName}' succeeded but did not return an identifier.";
                entityResult.Success = false;
                entityResult.Message = reason;
                rowResult.FailureReasons.Add(reason);
                rowResult.EntityResults.Add(entityResult);
                _logger.LogWarning("Entity {Entity} missing identifier for row {Row}", entityName, rowResult.RowNumber);
                break;
            }

            entityResult.GeneratedEntityId = dispatchResult.EntityId;
            entityResult.Success = true;
            entityResult.Message = dispatchResult.Message;
            previousEntityId = entityResult.GeneratedEntityId;

            rowResult.EntityResults.Add(entityResult);

            if (!entityResult.Success)
            {
                break;
            }
        }
    }

    private async Task<RemoteCallResult> SendPayloadAsync(string endpoint, IReadOnlyDictionary<string, string> payload, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("RemoteApi");

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(payload)
        };

        var response = await client.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        var snippet = responseBody.Length > 512 ? responseBody[..512] + "…" : responseBody;

        if (!response.IsSuccessStatusCode)
        {
            return new RemoteCallResult(false, $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}", null, (int)response.StatusCode, snippet);
        }

        var entityId = ExtractIdentifier(responseBody);

        return new RemoteCallResult(true, $"HTTP {(int)response.StatusCode}", entityId, (int)response.StatusCode, snippet);
    }

    private static string? ExtractIdentifier(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                var preferredKeys = new[] { "id", "entityId", "Id", "ID" };

                foreach (var key in preferredKeys)
                {
                    if (document.RootElement.TryGetProperty(key, out var property))
                    {
                        return property.ValueKind switch
                        {
                            JsonValueKind.String => property.GetString(),
                            JsonValueKind.Number => property.GetRawText(),
                            _ => null
                        };
                    }
                }
            }
        }
        catch (JsonException)
        {
            // ignore malformed JSON and fall through
        }

        return null;
    }

    private sealed record RowData(int RowNumber, IReadOnlyDictionary<string, string> Values);

    private sealed class MappingCsvRow
    {
        public int Sequence { get; init; } = 1;
        public string Entity { get; init; } = string.Empty;
        public string Header { get; init; } = string.Empty;
        public string FieldUuid { get; init; } = string.Empty;
        public string Endpoint { get; init; } = string.Empty;
    }

    private sealed record RemoteCallResult(bool Success, string Message, string? EntityId, int StatusCode, string ResponseSnippet);
}
