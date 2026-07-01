using LaYumba.Functional;
using OffersDelivery.Core.Dtos;

namespace OffersDelivery.Core.Interfaces;

public interface IOfferClient
{
    Task<Exceptional<bool>> ScrapWebsites();
    Task<Exceptional<List<OfferResponseDto>>> GetOffers(Models.Market market, string? lastUpdated);
    Task<Exceptional<List<GetMarketsResponseDto>>> GetMarkets();
    Task<Exceptional<bool>> DeleteExpired();
}
