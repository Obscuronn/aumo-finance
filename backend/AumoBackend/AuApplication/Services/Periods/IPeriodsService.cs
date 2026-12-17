namespace AumoBackend.AuApplication.Services.Periods;

using AumoBackend.AuDomain.Models;

public interface IPeriodsService
{
    Task<GetPeriodsResponse> GetPeriodsAsync(Guid userId);

    Task<OpenPeriodInfoResponse> GetOpenPeriodInfoAsync(Guid userId);

    Task<CreatePeriodResult> CreatePeriodAsync(Guid userId, CreatePeriodRequest request);

    Task<SelectPeriodResult?> SelectPeriodAsync(Guid userId, int periodId);

    Task<BaseServiceResult> ClearSelectionAsync(Guid userId);

    Task<BaseServiceResult> ClosePeriodAsync(Guid userId, int periodId);
}
