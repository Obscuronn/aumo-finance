namespace AumoBackend.AuApi.Extensions;

using Microsoft.AspNetCore.HttpOverrides;
using Serilog;
using Serilog.Sinks.SystemConsole.Themes;

public static class LoggingAndProxyExtensions
{
    public static WebApplicationBuilder AddSerilogAndProxyServices(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, configuration) => configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .WriteTo.Console(
                theme: AnsiConsoleTheme.Code,
                applyThemeToRedirectedOutput: true,
                outputTemplate: "[{Level:u3}] {Message:lj}{NewLine}{Exception}"));

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor |
                ForwardedHeaders.XForwardedProto |
                ForwardedHeaders.XForwardedHost;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
        });

        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api") ||
                    context.Request.Path.StartsWithSegments("/auth"))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                }

                var redirectUriBuilder = new UriBuilder(context.RedirectUri) { Port = -1 };
                context.Response.Redirect(redirectUriBuilder.Uri.ToString());
                return Task.CompletedTask;
            };

            options.Events.OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api") ||
                    context.Request.Path.StartsWithSegments("/auth"))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                }

                var redirectUriBuilder = new UriBuilder(context.RedirectUri) { Port = -1 };
                context.Response.Redirect(redirectUriBuilder.Uri.ToString());
                return Task.CompletedTask;
            };
        });

        return builder;
    }
}
