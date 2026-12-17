namespace AumoBackend.AuDomain.Helpers;

public interface IWorksheetSnapshotInvalidator
{
    Task InvalidateAsync(Guid userId, CancellationToken cancellationToken = default);
}