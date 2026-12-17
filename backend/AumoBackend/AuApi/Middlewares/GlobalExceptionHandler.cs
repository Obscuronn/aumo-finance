namespace AumoBackend.AuApi.Middlewares;

using Microsoft.AspNetCore.Diagnostics;

/// <summary>
/// Penanganan kesalahan global: pengecualian domain dipetakan ke 400/404/409 di satu tempat,
/// selebihnya menjadi 500 dengan pesan generik. Bentuk badan respons tetap <c>{ success, message }</c>.
/// </summary>
public sealed partial class GlobalExceptionHandler : IExceptionHandler
{
    private const string ServerErrorMessage = "A server error occurred. Please try again in a moment.";

    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "Unhandled exception on {Path}")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, PathString path);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "Request rejected with {StatusCode} on {Path}: {Reason}")]
    private static partial void LogRejected(ILogger logger, int statusCode, PathString path, string reason);

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        if (ApiExceptionMap.TryGetStatusCode(exception, out var statusCode))
        {
            LogRejected(_logger, statusCode, httpContext.Request.Path, exception.Message);
            httpContext.Response.StatusCode = statusCode;
            await httpContext.Response.WriteAsJsonAsync(
                new { success = false, message = ApiExceptionMap.GetMessage(exception) },
                cancellationToken);
            return true;
        }

        LogUnhandledException(_logger, exception, httpContext.Request.Path);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        if (_environment.IsDevelopment())
        {
            await httpContext.Response.WriteAsJsonAsync(
                new { success = false, message = ServerErrorMessage, detail = exception.ToString() },
                cancellationToken);
        }
        else
        {
            await httpContext.Response.WriteAsJsonAsync(
                new { success = false, message = ServerErrorMessage },
                cancellationToken);
        }

        return true;
    }
}
