using System.Collections.Generic;

namespace Backend.Options;

public sealed class RemoteApiOptions
{
    public const string SectionName = "RemoteApi";

    /// <summary>
    /// Base address applied to relative endpoints defined in the mapping sheet.
    /// </summary>
    public string? BaseUrl { get; init; }

    /// <summary>
    /// Optional header key/value pairs applied to every outbound request.
    /// </summary>
    public Dictionary<string, string> DefaultHeaders { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}
