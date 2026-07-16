using AngleSharp;
using Dapper;
using LaYumba.Functional;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.VisualBasic;
using OffersDelivery.Core.Dtos;
using OffersDelivery.Core.Interfaces;
using OffersDelivery.Core.Models;
using System.Globalization;
using System.Net.Http.Json;
using System.Reflection.Metadata;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OffersDelivery.Core;

public partial class OfferClient(HttpClient client, ILogger<OfferClient> logger) : IOfferClient
{
    private readonly ILogger<OfferClient> _logger = logger;
    private readonly HttpClient _client = client;

    public async Task<Exceptional<bool>> ScrapWebsites()
    {
        try
        {
            using var connection = new SqliteConnection("Data Source=mydatabase.db;");
            await connection.ExecuteAsync(@"
            CREATE TABLE IF NOT EXISTS Offers (
                Id TEXT PRIMARY KEY,
                Market INTEGER NOT NULL,
                Type INTEGER NOT NULL,
                Url TEXT NOT NULL,
                DueDate TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                PageOrder INTEGER,
                OfferGroup TEXT
            );");
            (await ScrapRoldao(connection)).Match(
                Exception: ex => throw new Exception("Error while scraping Roldao", ex),
                Success: _ => _
                );
            (await ScrapSaoVicente(connection)).Match(
                Exception: ex => throw new Exception("Error while scraping Sao Vicente", ex),
                Success: _ => _
                );
            (await ScrapPagueMenos(connection)).Match(
                Exception: ex => throw new Exception("Error while scraping Pague Menos", ex),
                Success: _ => _
                );
            (await ScrapTenda(connection)).Match(
                Exception: ex => throw new Exception("Error while scraping Tenda", ex),
                Success: _ => _
                );
            return true;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private async Task<Exceptional<bool>> ScrapRoldao(SqliteConnection connection)
    {
        try
        {
            var html = await _client.GetStringAsync(@"https://roldao.com.br/ofertas-do-roldao/") ?? throw new Exception("Error in request");
            var context = BrowsingContext.New(Configuration.Default);
            var doc = await context.OpenAsync(req => req.Content(html));
            var divs = doc.QuerySelectorAll(".post-item.isotope-item");
            var sqlBuilder = new StringBuilder("INSERT INTO Offers (Id, Market, Type, Url, DueDate, CreatedAt) VALUES ");
            var parameters = new DynamicParameters();
            int i = 0;

            foreach (var item in divs)
            {
                var text = item.QuerySelector(".post-excerpt")?.TextContent.ToLower()!;
                if (!(text.Contains("salto") && text.Contains("exceto")))
                {
                    var link = item.QuerySelector(".post-title")!.QuerySelector("a")!.GetAttribute("href");
                    var response = await _client.GetStringAsync(link) ?? throw new Exception("Error in request");
                    var pdfDoc = await context.OpenAsync(req => req.Content(response));
                    var encodedJson = pdfDoc.QuerySelector("#real3d_flipbook_embed-js-extra")!.InnerHtml!.Split("= \"")[1].Split("\";")[0];
                    var json = encodedJson.Replace("\\", "");

                    var dueDate = DateRegex().Matches(text)[0].Value;
                    var date = DateTime.ParseExact(dueDate, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None);

                    JsonNode dom = JsonNode.Parse(json)!;
                    var pdfLink = dom["pdfUrl"]?.GetValue<string>();
                    sqlBuilder.Append($"(@Id{i}, @Market{i}, @Type{i}, @Url{i}, @DueDate{i}, @CreatedAt{i}),");
                    parameters.Add($"Id{i}", await GetHash(pdfLink!));
                    parameters.Add($"Market{i}", Market.ROLDAO);
                    parameters.Add($"Type{i}", OfferType.PDF);
                    parameters.Add($"Url{i}", pdfLink);
                    parameters.Add($"DueDate{i}", date);
                    parameters.Add($"CreatedAt{i}", DateTime.Now);
                    i++;
                }
            }

            if (i > 0)
            {
                string sqlFinal = sqlBuilder.ToString().TrimEnd(',') + " ON CONFLICT(Id) DO NOTHING";
                await connection.ExecuteAsync(sqlFinal, parameters);
            }

            return true;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private async Task<Exceptional<bool>> ScrapSaoVicente(SqliteConnection connection)
    {
        try
        {
            var html = await _client.GetStringAsync(@"https://www.svicente.com.br/ofertas") ?? throw new Exception("Error in request");
            var context = BrowsingContext.New(Configuration.Default);
            var doc = await context.OpenAsync(req => req.Content(html));
            var anchors = doc.QuerySelectorAll("#Salto .viewFlyer__imageContainer.img_desktop a.is__desktop");
            var sqlBuilder = new StringBuilder("INSERT INTO Offers (Id, Market, Type, Url, DueDate, CreatedAt) VALUES ");
            var parameters = new DynamicParameters();
            int i = 0;
            foreach (var item in anchors)
            {
                var pdfLink = $"https://www.svicente.com.br{item.GetAttribute("href")!}";
                sqlBuilder.Append($"(@Id{i}, @Market{i}, @Type{i}, @Url{i}, @DueDate{i}, @CreatedAt{i}),");
                parameters.Add($"Id{i}", await GetHash(pdfLink!));
                parameters.Add($"Market{i}", Market.SAO_VICENTE);
                parameters.Add($"Type{i}", OfferType.PDF);
                parameters.Add($"Url{i}", pdfLink);
                parameters.Add($"DueDate{i}", DateTime.Now.AddDays(5).Date);
                parameters.Add($"CreatedAt{i}", DateTime.Now);
                i++;
            }

            if (i > 0)
            {
                string sqlFinal = sqlBuilder.ToString().TrimEnd(',') + " ON CONFLICT(Id) DO NOTHING";
                await connection.ExecuteAsync(sqlFinal, parameters);
            }
            return true;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private async Task<Exceptional<bool>> ScrapPagueMenos(SqliteConnection connection)
    {
        try
        {
            var html = await _client.GetStringAsync(@"https://www.superpaguemenos.com.br/jornal-de-ofertas/") ?? throw new Exception("Error in request");
            var context = BrowsingContext.New(Configuration.Default);
            var doc = await context.OpenAsync(req => req.Content(html));
            var banners = doc.QuerySelectorAll(".showcase-shelf-banner");

            var sqlBuilder = new StringBuilder("INSERT INTO Offers (Id, Market, Type, Url, DueDate, CreatedAt) VALUES ");
            var parameters = new DynamicParameters();
            int i = 0;
            foreach (var banner in banners)
            {
                if (banner is null) continue;
                if (banner.ParentElement!.GetAttribute("data-cidade")!.Contains("Salto - Loja 29"))
                {
                    var anchors = banner.GetElementsByTagName("a");
                    if (anchors.Count < 1) continue;
                    var link = anchors[0].GetAttribute("href");
                    if (link!.StartsWith('/')) link = "https://www.superpaguemenos.com.br" + link;
                    sqlBuilder.Append($"(@Id{i}, @Market{i}, @Type{i}, @Url{i}, @DueDate{i}, @CreatedAt{i}),");
                    parameters.Add($"Id{i}", await GetHash(link!));
                    parameters.Add($"Market{i}", Market.PAGUE_MENOS);
                    parameters.Add($"Type{i}", OfferType.PDF);
                    parameters.Add($"Url{i}", link!);
                    parameters.Add($"DueDate{i}", DateTime.Now.AddDays(5).Date);
                    parameters.Add($"CreatedAt{i}", DateTime.Now);
                    i++;
                }
            }

            if (i > 0)
            {
                string sqlFinal = sqlBuilder.ToString().TrimEnd(',') + " ON CONFLICT(Id) DO NOTHING";
                await connection.ExecuteAsync(sqlFinal, parameters);
            }
            return true;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private async Task<Exceptional<bool>> ScrapTenda(SqliteConnection connection)
    {
        try
        {
            var resp = await _client.GetFromJsonAsync<TendaApiResponse>(@"https://api.tendaatacado.com.br/api/public/branch/flyers");
            var sqlBuilder = new StringBuilder("INSERT INTO Offers (Id, Market, Type, Url, DueDate, CreatedAt, PageOrder, OfferGroup) VALUES ");
            var parameters = new DynamicParameters();
            int i = 0;
            foreach (var item in resp!.Data)
            {
                if (item.Branch.Name == "Salto")
                {
                    string id = Guid.NewGuid().ToString();

                    foreach (var page in item.Pages)
                    {
                        sqlBuilder.Append($"(@Id{i}, @Market{i}, @Type{i}, @Url{i}, @DueDate{i}, @CreatedAt{i}, @PageOrder{i}, @OfferGroup{i}),");
                        parameters.Add($"Id{i}", await GetHash(page.Image!));
                        parameters.Add($"Market{i}", Market.TENDA);
                        parameters.Add($"Type{i}", OfferType.IMAGE);
                        parameters.Add($"Url{i}", page.Image!);
                        parameters.Add($"DueDate{i}", DateTime.ParseExact(item.EndDate.Replace('-', '/'), "yyyy/MM/dd", CultureInfo.InvariantCulture, DateTimeStyles.None));
                        parameters.Add($"CreatedAt{i}", DateTime.Now);
                        parameters.Add($"PageOrder{i}", page.Order);
                        parameters.Add($"OfferGroup{i}", id);
                        i++;
                    }
                    break;
                }
            }

            if (i > 0)
            {
                string sqlFinal = sqlBuilder.ToString().TrimEnd(',') + " ON CONFLICT(Id) DO NOTHING";
                await connection.ExecuteAsync(sqlFinal, parameters);
            }

            return true;
        }
        catch(Exception ex)
        {
            return ex;
        }
    }

    private static async Task<string> GetHash(string url)
    {
        HttpClient httpClient = new();
        using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync();

        byte[] hashBytes = await SHA256.HashDataAsync(stream);

        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public async Task<Exceptional<List<OfferResponseDto>>> GetOffers(Market market, string? lastUpdated)
    {
        try
        {
            using var connection = new SqliteConnection("Data Source=mydatabase.db;");
            string query;
            IEnumerable <Offer> offers;
            if (lastUpdated is null)
            {
                if (market == Market.TENDA)
                {
                    query = "SELECT Market, OfferGroup, DueDate, Type, GROUP_CONCAT(Url, ',') AS Pages FROM (SELECT OfferGroup, DueDate, Url, Market, Type FROM Offers WHERE Market = @Market AND Type = 1 ORDER BY PageOrder ASC) GROUP BY OfferGroup, DueDate ORDER BY DueDate DESC;";
                    
                }
                else
                {
                    query = "SELECT Type, Url, DueDate FROM Offers WHERE Market = @Market";
                }

                offers = await connection.QueryAsync<Offer>(query, new { Market = market });
            }
            else
            {
                if (market == Market.TENDA)
                {
                    query = "SELECT Market, OfferGroup, DueDate, Type, GROUP_CONCAT(Url, ',') AS Pages FROM (SELECT OfferGroup, DueDate, Url, Market, Type FROM Offers WHERE Market = @Market AND Type = 1 AND CreatedAt > @LastUpdate ORDER BY PageOrder ASC) GROUP BY OfferGroup, DueDate ORDER BY DueDate DESC;";
                }
                else
                {
                    query = "SELECT Type, Url, DueDate FROM Offers WHERE CreatedAt > @LastUpdate AND Market = @Market";
                }
                offers = await connection.QueryAsync<Offer>(query, new { LastUpdate = DateTime.Parse(lastUpdated), Market = market });
            }
            List<OfferResponseDto> offersDto = [];
            offers.ForEach((offer) =>
            {
                offersDto.Add(new OfferResponseDto(offer.Url, offer.Type, offer.DueDate, offer.OfferGroup, offer.Pages.Split(',').ToList()));
            });
            return offersDto;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    public async Task<Exceptional<List<GetMarketsResponseDto>>> GetMarkets()
    {
        try
        {
            List<GetMarketsResponseDto> responseDtos = [];
            var elements = System.Enum.GetValues<Market>();
            TextInfo textInfo = CultureInfo.CurrentCulture.TextInfo;
            foreach (var item in elements)
            {
                string name, url;
                switch (item)
                {
                    case Market.ROLDAO:
                        name = "Roldão Atacadista";
                        url = "https://raichu-uploads.s3.amazonaws.com/logo_atacadista-roldao_j81f9Z.png";
                        break;
                    case Market.SAO_VICENTE:
                        name = "São Vicente";
                        url = "https://www.svicente.com.br/on/demandware.static/Sites-SaoVicente-Site/-/default/dw9fc3abe2/images/favicons/favicon-512x512.png";
                        break;
                    case Market.PAGUE_MENOS:
                        name = "Pague Menos";
                        url = "https://yt3.googleusercontent.com/Fa5IGAX3kPLFSc-0cuIm4UXwr4cl5C0wBSSiGw5DrSTVsz5Sy0sjIXENNA1717QMSBsf4FzC-vo=s900-c-k-c0x00ffffff-no-rj";
                        break;
                    case Market.TENDA:
                        name = "Tenda Atacado";
                        url = "https://tendaatacado.my.salesforce-sites.com/resource/1603461343000/brandInverse";
                        break;
                    default:
                        name = "";
                        url = "";
                        break;
                }
                responseDtos.Add(new GetMarketsResponseDto() { Name = name, Url = url, EncodedName = item.ToString() });
            }

            return responseDtos;
        }
        catch(Exception ex)
        {
            return ex;
        }
    }

    public async Task<Exceptional<bool>> DeleteExpired()
    {
        try
        {
            using var connection = new SqliteConnection("Data Source=mydatabase.db;");
            string query = "DELETE FROM Offers WHERE DueDate < @Today";
            await connection.ExecuteAsync(query, new { Today = DateTime.Now.AddDays(-1) });
            return true;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    [GeneratedRegex(@"\b\d{2}/\d{2}/\d{4}\b")]
    private static partial Regex DateRegex();
}
