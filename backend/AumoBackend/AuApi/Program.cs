using AumoBackend.AuApi.Helpers;
namespace AumoBackend.AuApi;

using System.Globalization;
using AumoBackend.AuApi.Extensions;
using AumoBackend.AuDomain.Helpers;
using Serilog;

public partial class Program
{
    public static async Task Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console(
                theme: CustomLogThemes.VividTheme,
                applyThemeToRedirectedOutput: true,
                formatProvider: CultureInfo.InvariantCulture,
                outputTemplate: "[{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateBootstrapLogger();

        try
        {
            Log.Information("Starting AumoBackend web application...");
            var builder = WebApplication.CreateBuilder(args);

            builder.AddSerilogAndProxyServices();
            builder.Services.AddHttpClient();
            builder.Services.AddDatabaseServices(builder.Configuration);
            builder.Services.AddIdentityAndAuthServices(builder.Configuration);
            builder.Services.AddCacheAndInfrastructure(builder.Configuration);
            builder.Services.AddApplicationServices();
            builder.Services.AddApiAndCorsServices(builder.Configuration);

            var app = builder.Build();

            await app.InitializeDatabaseAsync();
            app.UseAumoPipeline();

            await app.RunAsync();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "AumoBackend terminated unexpectedly!");
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
