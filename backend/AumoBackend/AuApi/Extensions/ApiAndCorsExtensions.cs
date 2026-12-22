namespace AumoBackend.AuApi.Extensions;

using AumoBackend.AuApi.Middlewares;
using FluentValidation;

public static class ApiAndCorsExtensions
{
    private static readonly string[] DefaultDesktopOrigins = ["app://aumo-finance"];

    public static IServiceCollection AddApiAndCorsServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddControllers(options =>
        {
            options.Conventions.Add(new ApiVersionPrefixConvention());
        });

        services.AddOpenApi();

        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        services.AddHealthChecks();

        var configuredOrigins = configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
        var allowedOrigins = configuredOrigins
            .Concat(DefaultDesktopOrigins)
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        services.AddCors(options =>
        {
            options.AddPolicy("AllowFrontend", policy =>
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });

        // Validator tersebar di tiga proyek sejak pemecahan csproj; semuanya harus dipindai.
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.AddValidatorsFromAssemblyContaining<AumoBackend.AuApplication.ViewModels.CreateJournalEntryRequest>();
        services.AddValidatorsFromAssemblyContaining<AumoBackend.AuInfrastructure.Validators.Settings.AvatarFileValidator>();

        return services;
    }
}
