using OffersDelivery.Core.Models;
using System.Text.Json.Serialization;

namespace OffersDelivery.Core.Dtos;

public class OfferResponseDto(string url, OfferType type, DateTime dueDate, string? offerGroup, List<string>? pages)
{
    [JsonPropertyName("url")]
    public string Url { get; set; } = url;

    [JsonPropertyName("type")]
    public string Type { get; set; } = type switch
    {
        OfferType.PDF => "pdf",
        OfferType.IMAGE => "image",
        _ => "pdf",
    };

    [JsonPropertyName("due_date")]
    public DateTime DueDate { get; set; } = dueDate;

    [JsonPropertyName("offer_group")]
    public string OfferGroup { get; set; } = offerGroup ?? "";

    [JsonPropertyName("pages")]
    public List<string>? Pages { get; set; } = pages;
}
