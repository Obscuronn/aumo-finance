using AumoBackend.AuApplication.Interfaces;
namespace AumoBackend.AuApplication.Services.Reports.FinancialStatements;

using AumoBackend.AuApplication.Services.Reports.Worksheet;
using AumoBackend.AuDomain.Helpers;
using AumoBackend.AuDomain.Models;
using AumoBackend.AuInfrastructure.Data;

public partial class FinancialStatementsService : IFinancialStatementsService
{
    private readonly AppDbContext _db;
    private readonly ISelectedPeriodService _selectedPeriodService;
    private readonly IWorksheetService _worksheetService;
    private readonly ILogger<FinancialStatementsService> _logger;

    public FinancialStatementsService(
        AppDbContext db,
        ISelectedPeriodService selectedPeriodService,
        IWorksheetService worksheetService,
        ILogger<FinancialStatementsService> logger)
    {
        _db = db;
        _selectedPeriodService = selectedPeriodService;
        _worksheetService = worksheetService;
        _logger = logger;
    }

    public Task<Period?> GetSelectedPeriodAsync(Guid userId)
        => _selectedPeriodService.GetSelectedPeriodAsync(userId);

    // Satu baris akun dari kolom "Neraca Saldo Disesuaikan" kertas kerja. NetBalance berada di sisi
    // normal akun (debit - kredit untuk akun bersaldo normal debit, sebaliknya untuk kredit).
    private sealed record AccountLine(
        int AccountId,
        string ReferenceNumber,
        string AccountName,
        string Type,
        string Role,
        decimal NetBalance);

    private static AccountLine ToLine(
        int accountId,
        string referenceNumber,
        string accountName,
        string type,
        bool normalBalanceIsDebit,
        decimal adjustedDebit,
        decimal adjustedCredit,
        Dictionary<int, string> roles)
    {
        var net = normalBalanceIsDebit ? adjustedDebit - adjustedCredit : adjustedCredit - adjustedDebit;
        roles.TryGetValue(accountId, out var role);
        return new AccountLine(accountId, referenceNumber ?? string.Empty, accountName ?? string.Empty, type ?? string.Empty, role ?? "Default", net);
    }

    private static bool Contains(string text, string value)
        => text.Contains(value, StringComparison.OrdinalIgnoreCase);
}
