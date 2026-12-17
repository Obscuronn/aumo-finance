namespace AumoBackend.AuApplication.Services.Home;

using AumoBackend.AuApplication.ViewModels.Home;

public interface IHomeService
{
    Task<List<MarketIndicatorDto>> GetMarketIndicatorsAsync();
}
