namespace AumoBackend.AuApi.Extensions;

using AumoBackend.AuApi.Middlewares;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi.Models;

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

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                var config = context.ApplicationServices.GetRequiredService<IConfiguration>();
                var serverUrl = config["Scalar:ServerUrl"] ?? "https://aumo.onrender.com";
                document.Servers = [new OpenApiServer { Url = serverUrl, Description = "Production Server" }];

                var enableAuth = config.GetValue<bool>("Jwt:EnableScalarAuth", true);
                if (enableAuth)
                {
                    var schemeName = config["Jwt:SchemeName"] ?? JwtBearerDefaults.AuthenticationScheme;
                    var description = config["Jwt:Description"] ?? "Masukkan JWT Token dengan format: Bearer {token}";
                    var securityScheme = new OpenApiSecurityScheme
                    {
                        Name = "Authorization",
                        Description = description,
                        In = ParameterLocation.Header,
                        Type = SecuritySchemeType.Http,
                        Scheme = schemeName.ToLowerInvariant(),
                        BearerFormat = "JWT",
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = schemeName }
                    };
                    document.Components ??= new OpenApiComponents();
                    document.Components.SecuritySchemes[schemeName] = securityScheme;
                    document.SecurityRequirements.Add(new OpenApiSecurityRequirement { [securityScheme] = [] });
                }

                return Task.CompletedTask;
            });
        });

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

        services.AddValidatorsFromAssemblyContaining<Program>();

        return services;
    }
}
