namespace AumoBackend.AuApplication.Services.ChartOfAccounts;

using AumoBackend.AuApplication.ViewModels;

public interface IChartOfAccountsService
{
    Task<ChartOfAccountsListResponseDto> GetAccountsAsync(Guid userId, string? search, string? category);

    Task<ServiceResultDto> CreateAccountAsync(Guid userId, CreateAccountRequestDto request);

    Task<ServiceResultDto> UpdateAccountAsync(Guid userId, int accountId, UpdateAccountRequestDto request);

    Task<ServiceResultDto> DeleteAccountAsync(Guid userId, int accountId);
}
