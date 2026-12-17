using AumoBackend.AuDomain.Models;

namespace AumoBackend.AuApplication.Interfaces;

public interface ISelectedPeriodService
{
    Task<Period?> GetSelectedPeriodAsync(Guid userId, CancellationToken cancellationToken = default);
    Task SelectPeriodAsync(Guid userId, int periodId, CancellationToken cancellationToken = default);
    Task ClearSelectionAsync(Guid userId, CancellationToken cancellationToken = default);
}
