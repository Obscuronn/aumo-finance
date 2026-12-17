namespace AumoBackend.AuApi.Extensions;

using AumoBackend.AuApi.Middlewares;
using Scalar.AspNetCore;

public static class WebApplicationPipelineExtensions
{
    private static readonly string[] RootMethods = ["GET", "HEAD"];

    public static WebApplication UseAumoPipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            app.Use(async (context, next) =>
            {
                context.Request.Scheme = "https";
                await next();
            });
            app.UseHsts();
        }

        app.UseExceptionHandler();
        app.UseStaticFiles();
        app.UseCustomRequestLogging();

        app.UseRouting();
        app.UseCors("AllowFrontend");
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapOpenApi();

        var scalarTitle = app.Configuration["Scalar:Title"] ?? "Aumo Web API Reference";
        var scalarRoutePrefix = app.Configuration["Scalar:RoutePrefix"] ?? "/reference";
        app.MapScalarApiReference(scalarRoutePrefix, options =>
        {
            options
                .WithTitle(scalarTitle)
                .WithTheme(ScalarTheme.Moon)
                .WithDefaultHttpClient(ScalarTarget.JavaScript, ScalarClient.Fetch);
        });

        app.MapMethods("/", RootMethods, () => Results.Ok(new
        {
            service = "AumoFinance API",
            status = "Online",
            timestamp = DateTime.UtcNow
        })).RequireRateLimiting("global");

        app.MapHealthChecks("/health");
        app.MapControllers();

        return app;
    }
}
