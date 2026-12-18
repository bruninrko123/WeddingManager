using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Diagnostics;

/// <summary>
/// Internal immutable representation of a recorded diagnostic event.
/// </summary>
public sealed record DiagnosticEvent(
    int Sequence,
    DateTime TimestampUtc,
    string Operation,
    string Description,
    IReadOnlyDictionary<string, object?>? Metadata)
{
    public DiagnosticEventDto ToDto() => new()
    {
        Sequence = Sequence,
        TimestampUtc = TimestampUtc,
        Operation = Operation,
        Description = Description,
        Metadata = Metadata
    };
}
