namespace AumoBackend.AuApplication.Services
{
    using AumoBackend.ViewModels.Home;

    public interface IMarketDataService
    {
        Task<IEnumerable<MarketIndicatorDto>> GetMarketIndicatorsAsync();
    }
}
