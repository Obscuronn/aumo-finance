namespace AumoBackend.AuApi.Middlewares;

using AumoBackend.AuDomain.Domain;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Satu-satunya tabel pemetaan pengecualian ke kode status HTTP.
/// Dipakai oleh <see cref="GlobalExceptionHandler"/> dan <c>ControllerBaseExtensions.HandleServiceException</c>.
/// </summary>
public static class ApiExceptionMap
{
    public const string ConcurrencyMessage = "The data was changed by another process. Reload and try again.";

    /// <summary>
    /// 400 untuk pelanggaran aturan domain, 404 untuk data tidak ditemukan, 409 untuk benturan konkurensi.
    /// Mengembalikan false untuk pengecualian lain (diperlakukan sebagai 500).
    /// </summary>
    public static bool TryGetStatusCode(Exception exception, out int statusCode)
    {
        ArgumentNullException.ThrowIfNull(exception);

        statusCode = exception switch
        {
            DomainRuleViolation => StatusCodes.Status400BadRequest,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
            _ => 0,
        };

        return statusCode != 0;
    }

    /// <summary>Pesan yang aman ditampilkan kepada pengguna untuk pengecualian yang terpetakan.</summary>
    public static string GetMessage(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception is DbUpdateConcurrencyException ? ConcurrencyMessage : exception.Message;
    }
}
