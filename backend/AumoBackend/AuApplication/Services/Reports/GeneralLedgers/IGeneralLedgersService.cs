namespace AumoBackend.AuInfrastructure.Services.Reports.GeneralLedgers;

using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Models;

public interface IGeneralLedgersService
{
    Task<BaseServiceResult> RefreshGeneralLedgersAsync(Guid userId);

    Task<BaseServiceResult> ClearSelectedPeriodLedgersAsync(Guid userId);

    // Baru - semua bisnis GET pindah kesini
    Task<BaseServiceResult<PermanentLedgerGroupedResponse>> GetPermanentLedgersAsync(Guid userId);

    Task<BaseServiceResult<TemporaryLedgerGroupedResponse>> GetTemporaryLedgersAsync(Guid userId);
}

// Kalau BaseServiceResult kamu belum generic, tambahkan ini:
public class BaseServiceResult<T> : BaseServiceResult
{
    public T? Data { get; set; }
}
