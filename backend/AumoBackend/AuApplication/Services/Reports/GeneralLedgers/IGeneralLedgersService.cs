namespace AumoBackend.AuApplication.Services.Reports.GeneralLedgers;

using AumoBackend.AuDomain.Models;
using AumoBackend.ViewModels.Reports;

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
