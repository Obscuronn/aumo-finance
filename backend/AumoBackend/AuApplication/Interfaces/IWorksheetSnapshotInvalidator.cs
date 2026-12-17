namespace AumoBackend.AuApplication.Interfaces;

public interface IWorksheetSnapshotInvalidator
{
    Task InvalidateAsync(Guid userId, CancellationToken cancellationToken = default);
}
