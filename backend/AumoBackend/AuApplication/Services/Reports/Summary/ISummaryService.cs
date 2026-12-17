namespace AumoBackend.AuApplication.Services.Reports.Summary;

using System.Security.Claims;
using AumoBackend.AuApplication.ViewModels.Reports;

public interface ISummaryService
{
    Task<SummaryDto?> GetSummaryAsync(ClaimsPrincipal userPrincipal);
}
