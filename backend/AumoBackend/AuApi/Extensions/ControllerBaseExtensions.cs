namespace AumoBackend.AuApi.Extensions;

using System;
using AumoBackend.AuApi.Middlewares;
using Microsoft.AspNetCore.Mvc;

public static class ControllerBaseExtensions
{
    public static IActionResult HandleServiceException(this ControllerBase controller, Exception ex)
    {
        if (ApiExceptionMap.TryGetStatusCode(ex, out var statusCode))
        {
            return controller.StatusCode(statusCode, new { success = false, message = ApiExceptionMap.GetMessage(ex) });
        }

        return ex switch
        {
            // Perilaku lama dipertahankan: InvalidOperationException non-domain tetap 400.
            InvalidOperationException => controller.BadRequest(new { success = false, message = ex.Message }),
            _ => throw ex
        };
    }
}
