using System.Globalization;

namespace Backend.Models;

/// <summary>
/// Describes how a CSV header maps to a downstream entity field.
/// </summary>
public sealed record EntityMapping(
    int Sequence,
    string EntityName,
    string Header,
    string FieldUuid,
    string Endpoint)
{
    public string NormalizedHeader => Header.Trim();

    public string NormalizedEndpoint => Endpoint.Trim();

    public static bool TryParseSequence(string? value, out int sequence)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
        {
            sequence = parsed;
            return true;
        }

        sequence = 1;
        return false;
    }
}
