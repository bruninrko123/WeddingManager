using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Request-scoped collector that captures bounded, sanitized diagnostic events for error investigation.
/// </summary>
public interface IRequestDiagnostics
{
    void Record(string operation, string description, object? metadata = null);
    IReadOnlyList<DiagnosticEventDto> GetEvents();
}
