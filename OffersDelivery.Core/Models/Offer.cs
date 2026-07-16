using System;
using System.Collections.Generic;
using System.Text;

namespace OffersDelivery.Core.Models;

public class Offer
{
    public string Id { get; set; } = string.Empty;
    public Market Market { get; set; }
    public OfferType Type { get; set; }
    public string Url { get; set; } = string.Empty;
    public DateTime DueDate { get; set; } = DateTime.Now.AddDays(7);
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string OfferGroup { get; set; } = string.Empty;
    public string Pages { get; set; } = string.Empty;
}

public enum Market
{
    ROLDAO,
    PAGUE_MENOS,
    SAO_VICENTE,
    TENDA,
    DELTA
}

public enum OfferType
{
    PDF,
    IMAGE
}