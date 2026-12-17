namespace AumoBackend.AuApplication.Services.Health;

using AumoBackend.AuApplication.ViewModels;

public interface IHealthService
{
    Task<HealthStatusDto> GetHealthStatusAsync();

    /// <summary>Memeriksa koneksi ke database. Pengecualian koneksi diteruskan ke pemanggil.</summary>
    Task<bool> CanConnectToDatabaseAsync();
}
