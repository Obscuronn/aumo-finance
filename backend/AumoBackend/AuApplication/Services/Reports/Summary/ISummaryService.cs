namespace AumoBackend.AuApplication.Services.Reports.Summary;

using System.Security.Claims;
using AumoBackend.ViewModels.Reports;

public interface ISummaryService
{
    Task<SummaryDto?> GetSummaryAsync(ClaimsPrincipal userPrincipal);
}
