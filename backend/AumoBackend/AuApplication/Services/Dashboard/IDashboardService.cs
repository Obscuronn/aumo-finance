namespace AumoBackend.AuApplication.Services.Dashboard;

using AumoBackend.AuApplication.ViewModels;

public interface IDashboardService
{
    Task<DashboardDataDto> GetDashboardDataAsync(Guid userId, string period);
}
