namespace AumoBackend.AuApplication.Services
{
    using AumoBackend.AuApplication.ViewModels.Home;

    public interface IMarketDataService
    {
        Task<IEnumerable<MarketIndicatorDto>> GetMarketIndicatorsAsync();
    }
}
