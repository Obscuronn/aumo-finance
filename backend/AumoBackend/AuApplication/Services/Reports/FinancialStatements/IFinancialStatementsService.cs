namespace AumoBackend.AuApplication.Services.Reports.FinancialStatements;

using AumoBackend.AuApplication.ViewModels.Reports;
using AumoBackend.AuDomain.Models;

/// <summary>
/// Laporan keuangan (laba rugi, laba ditahan, arus kas, posisi keuangan) yang dibaca dari tabel Worksheet,
/// bukan dihitung ulang dari jurnal. Jika snapshot belum ada atau sudah basi, snapshot dibangun dulu.
/// </summary>
public interface IFinancialStatementsService
{
    /// <summary>Periode yang sedang dipilih pengguna, atau null bila belum ada.</summary>
    Task<Period?> GetSelectedPeriodAsync(Guid userId);

    Task<IncomeStatementApiResponse> BuildIncomeStatementAsync(Guid userId, Period period);

    Task<RetainedEarningsApiResponse> BuildRetainedEarningsAsync(Guid userId, Period period);

    Task<StatementOfCashFlowApiResponse> BuildCashFlowAsync(Guid userId, Period period);

    Task<StatementOfFinancialPositionApiResponse> BuildSofpAsync(Guid userId, Period period, bool isPostClosing);
}
