using AumoBackend.AuInfrastructure.Services.Storage;
using AumoBackend.AuInfrastructure.Services.JournalEntry;
using AumoBackend.AuInfrastructure.Services.Auth;
using AumoBackend.AuInfrastructure.Services.ChartOfAccounts;
using AumoBackend.AuInfrastructure.Services.Dashboard;
using AumoBackend.AuInfrastructure.Services.Health;
using AumoBackend.AuInfrastructure.Services.Home;
using AumoBackend.AuInfrastructure.Services.Notifications;
using AumoBackend.AuInfrastructure.Services.Periods;
using AumoBackend.AuInfrastructure.Services.Reports.GeneralLedgers;
using AumoBackend.AuInfrastructure.Services.Reports.FinancialStatements;
using AumoBackend.AuInfrastructure.Services.Reports.Journals;
using AumoBackend.AuInfrastructure.Services.Reports.TrialBalances;
using AumoBackend.AuInfrastructure.Services.Reports.Worksheet;
using AumoBackend.AuInfrastructure.Services.Settings;
using AumoBackend.AuInfrastructure.Services.Reports.Summary;
using AumoBackend.AuInfrastructure.Services;
namespace AumoBackend.AuApi.Extensions;

using System.Threading.RateLimiting;
using AumoBackend.AuApplication.Interfaces;
using AumoBackend.AuApplication.Services;
using AumoBackend.AuApplication.Services.Auth;
using AumoBackend.AuApplication.Services.ChartOfAccounts;
using AumoBackend.AuApplication.Services.Dashboard;
using AumoBackend.AuApplication.Services.Health;
using AumoBackend.AuApplication.Services.Home;
using AumoBackend.AuApplication.Services.JournalEntry;
using AumoBackend.AuApplication.Services.Notifications;
using AumoBackend.AuApplication.Services.Periods;
using AumoBackend.AuApplication.Services.Reports.FinancialStatements;
using AumoBackend.AuApplication.Services.Reports.GeneralLedgers;
using AumoBackend.AuApplication.Services.Reports.Journals;
using AumoBackend.AuApplication.Services.Reports.Summary;
using AumoBackend.AuApplication.Services.Reports.TrialBalances;
using AumoBackend.AuApplication.Services.Reports.Worksheet;
using AumoBackend.AuApplication.Services.Settings;
using AumoBackend.AuApplication.Services.Storage;
using AumoBackend.AuInfrastructure.Persistence;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using StackExchange.Redis;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCacheAndInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHealthChecks();
        services.AddMemoryCache();

        var redisUrl = configuration["Redis:Url"];
        if (!string.IsNullOrWhiteSpace(redisUrl))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                if (redisUrl.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) ||
                    redisUrl.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
                {
                    var uri = new Uri(redisUrl);
                    var isSsl = uri.Scheme.Equals("rediss", StringComparison.OrdinalIgnoreCase);
                    var userInfo = uri.UserInfo.Split(':');
                    var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : Uri.UnescapeDataString(userInfo[0]);
                    var port = uri.Port > 0 ? uri.Port : (isSsl ? 6380 : 6379);

                    options.ConfigurationOptions = new ConfigurationOptions
                    {
                        EndPoints = { { uri.Host, port } },
                        Password = password,
                        Ssl = isSsl,
                        AbortOnConnectFail = false,
                    };
                }
                else
                {
                    options.Configuration = redisUrl;
                }

                options.InstanceName = "AumoFinance_";
            });

            Log.Information("Distributed Caching (Redis) terkonfigurasi.");
        }
        else
        {
            services.AddDistributedMemoryCache();
            Log.Information("Redis:Url tidak dikonfigurasi. Menggunakan Fallback Distributed Memory Cache.");
        }

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy("global", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));

            options.AddPolicy("auth-strict", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        var connectionString = configuration.GetConnectionString("DefaultConnection")!;

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
        });

        return services;
    }

    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();

        services.AddSingleton<IAvatarStorage, NeonBucketStorage>();

        services.AddScoped<ITransactionNumberService, TransactionNumberService>();
        services.AddScoped<IJournalPostingService, JournalPostingService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IChartOfAccountsService, ChartOfAccountsService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IHealthService, HealthService>();
        services.AddScoped<IHomeService, HomeService>();
        services.AddScoped<IJournalEntryService, JournalEntryService>();
        services.AddScoped<INotificationsService, NotificationsService>();
        services.AddScoped<IPeriodsService, PeriodsService>();
        services.AddScoped<ISelectedPeriodService, SelectedPeriodService>();
        services.AddScoped<IGeneralLedgersService, GeneralLedgersService>();
        services.AddScoped<IFinancialStatementsService, FinancialStatementsService>();
        services.AddScoped<IJournalsService, JournalsService>();
        services.AddScoped<ITrialBalancesService, TrialBalancesService>();
        services.AddScoped<IWorksheetService, WorksheetService>();
        services.AddScoped<IWorksheetSnapshotInvalidator, WorksheetSnapshotInvalidator>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<ISummaryService, SummaryService>();

        services.AddHttpClient<IMarketDataService, MarketDataService>();

        return services;
    }
}
