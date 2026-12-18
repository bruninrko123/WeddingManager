using WeddingManager.Application.DTOs;

namespace WeddingManager.Application.Interfaces;

/// <summary>
/// Persists unhandled and infrastructure error records alongside request diagnostics independently of the request DbContext.
/// </summary>
public interface IApplicationErrorStore
{
    Task SaveAsync(ApplicationErrorRecordDto record, CancellationToken cancellationToken = default);
}
