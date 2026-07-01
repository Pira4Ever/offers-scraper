using OffersDelivery.Core.Models;
using System.Text.Json.Serialization;

namespace OffersDelivery.Core.Dtos;

public class OfferResponseDto(string url, OfferType type, DateTime dueDate)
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
}
