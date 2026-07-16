using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using OffersDelivery.Core.Interfaces;
using OffersDelivery.Core.Models;
using System.Collections.Specialized;
using System.Web;

namespace OffersDelivery.Function;

public class OfferFunction(ILogger<OfferFunction> logger, IOfferClient offerClient)
{
    private readonly ILogger<OfferFunction> _logger = logger;
    private readonly IOfferClient _offerClient = offerClient;

    //[Function("ScrapWebsites")]
    //public async Task ScrapWebsites([TimerTrigger("0 0 10,22 * * *")] TimerInfo myTimer)
    //{
    //    try
    //    {
    //        _logger.LogInformation("ScrapWebsites started");
    //        await _offerClient.ScrapWebsites();
    //    }
    //    catch (Exception ex)
    //    {
    //        _logger.LogError("ScrapWebsites error: {}", ex.Message);
    //    }
    //    finally
    //    {
    //        _logger.LogInformation("ScrapWebsites finished");
    //    }
    //}

    [Function("ScrapWebsitesManual")]
    public async Task<IActionResult> ScrapWebsitesManual([HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequestData req)
    {
        try
        {
            _logger.LogInformation("ScrapWebsitesManual started");
            (await _offerClient.ScrapWebsites()).Match(
                Exception: (ex) => throw ex,
                Success: _ => _
                );
            return new OkResult();
        }
        catch (Exception ex)
        {
            _logger.LogError("ScrapWebsitesManual error: {}", ex.Message);
            return new BadRequestResult();
        }
        finally
        {
            _logger.LogInformation("ScrapWebsitesManual finished");
        }
    }

    [Function("GetOffers")]
    public async Task<IActionResult> GetOffers([HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequestData req)
    {
        try
        {
            _logger.LogInformation("GetOffers started");
            NameValueCollection query = HttpUtility.ParseQueryString(req.Url.Query);
            string marketString = query["market"] ?? throw new Exception("Error while getting 'market' query param");
            Market market = Enum.Parse<Market>(marketString);
            string? lastUpdate = query["lastUpdate"];
            var offers = (await _offerClient.GetOffers(market, lastUpdate)).Match(
                Success: resp => resp,
                Exception: ex => throw ex
                );
            return new OkObjectResult(offers);
        }
        catch (Exception ex)
        {
            _logger.LogInformation("GetOffers error: {}", ex.Message);
            return new BadRequestResult();
        }
        finally
        {
            _logger.LogInformation("GetOffers finished");
        }
    }

    [Function("GetMarkets")]
    public async Task<IActionResult> GetMarkets([HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequestData req)
    {
        try
        {
            _logger.LogInformation("GetMarkets started");
            var response = (await _offerClient.GetMarkets()).Match(
                    Success: resp => resp,
                    Exception: ex => throw ex
                );
            return new OkObjectResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogInformation("GetMarkets error: {}", ex.Message);
            return new BadRequestResult();
        }
        finally
        {
            _logger.LogInformation("GetMarkets finished");
        }
    }

    [Function("DeleteExpired")]
    public async Task DeleteExpired([TimerTrigger("0 0 0 * * *")] TimerInfo myTimer, FunctionContext context)
    {
        try
        {
            _logger.LogInformation("DeleteExpired started");
            (await _offerClient.DeleteExpired()).Match(
                    Success: _ => _,
                    Exception: ex => throw ex
                    );
        }
        catch (Exception ex)
        {
            _logger.LogInformation("DeleteExpired error: {}", ex.Message);
        }
        finally
        {
            _logger.LogInformation("DeleteExpired finished");
        }
    }

    [Function("DeleteExpiredManual")]
    public async Task DeleteExpiredManual([HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequestData req)
    {
        try
        {
            _logger.LogInformation("DeleteExpired started");
            (await _offerClient.DeleteExpired()).Match(
                    Success: _ => _,
                    Exception: ex => throw ex
                    );
        }
        catch (Exception ex)
        {
            _logger.LogInformation("DeleteExpired error: {}", ex.Message);
        }
        finally
        {
            _logger.LogInformation("DeleteExpired finished");
        }
    }
}