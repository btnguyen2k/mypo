using System.Text.Json.Serialization;
using MyPo.Portfolio.Shared.Models;

namespace MyPo.Portfolio.Shared.Api;

public struct CreateOrUpdateCorpActionReq
{
    public readonly CreateOrUpdateCorpActionReq Clone => (CreateOrUpdateCorpActionReq)this.MemberwiseClone();

    // public CreateOrUpdateCorpActionReq Clone()
    // {
    //     return new CreateOrUpdateCorpActionReq
    //     {
    //         Id = this.Id,
    //         PortfolioId = this.PortfolioId,
    //         ActionType = this.ActionType,
    //         ActionTime = this.ActionTime,
    //         MarketId = this.MarketId,
    //         ItemType = this.ItemType,
    //         ItemCode = this.ItemCode,
    //         ItemQuantityBefore = this.ItemQuantityBefore,
    //         ItemQuantityAfter = this.ItemQuantityAfter,
    //         ItemPrice = this.ItemPrice,
    //         Notes = this.Notes,
    //         IsSettled = this.IsSettled
    //     };
    // }

    [JsonPropertyName("id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; set; }

    [JsonPropertyName("portfolio_id")]
    public string PortfolioId { get; set; }

    [JsonPropertyName("type")]
    public string ActionType { get; set; }

    [JsonPropertyName("time")]
    public DateTimeOffset ActionTime { get; set; }

    [JsonPropertyName("market_id")]
    public string MarketId { get; set; }

    [JsonPropertyName("item_type")]
    public string ItemType { get; set; }

    [JsonPropertyName("item_code")]
    public string ItemCode { get; set; }

    [JsonPropertyName("quantity_before")]
    public decimal? ItemQuantityBefore { get; set; }

    [JsonPropertyName("quantity_after")]
    public decimal? ItemQuantityAfter { get; set; }

    [JsonPropertyName("price")]
    public decimal? ItemPrice { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("is_settled")]
    public bool IsSettled { get; set; }
}

public struct CorpActionResp
{
    public static CorpActionResp BuildFrom(CorpActionEntity ca, MarketDef? market = null)
    {
        var caRecResp = new CorpActionResp()
        {
            Id = ca.Id,
            PortfolioId = ca.PortfolioId,
            ActionType = ca.ActionType,
            ActionTime = ca.ActionTime,
            MarketId = ca.MarketId,
            Market = market != null ? MarketDefResp.BuildFrom(market) : null,
            ItemType = ca.ItemType,
            ItemCode = ca.ItemCode,
            ItemQuantityBefore = ca.ItemQuantityBefore,
            ItemQuantityAfter = ca.ItemQuantityAfter,
            ItemPrice = ca.ItemPrice,
            Notes = ca.Notes,
            Metadata = ca.Metadata,
            IsSettled = ca.IsSettled
        };
        if (market != null)
        {
            caRecResp.ActionTime = TimeZoneInfo.ConvertTime(caRecResp.ActionTime, market.TZ);
        }
        return caRecResp;
    }

    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("portfolio_id")]
    public string PortfolioId { get; set; }

    [JsonPropertyName("type")]
    public string ActionType { get; set; }

    [JsonPropertyName("time")]
    public DateTimeOffset ActionTime { get; set; }

    [JsonPropertyName("market_id")]
    public string MarketId { get; set; }
    [JsonPropertyName("market"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MarketDefResp? Market { get; set; }

    [JsonPropertyName("item_type")]
    public string ItemType { get; set; }

    [JsonPropertyName("item_code")]
    public string ItemCode { get; set; }

    [JsonPropertyName("quantity_before")]
    public decimal? ItemQuantityBefore { get; set; }

    [JsonPropertyName("quantity_after")]
    public decimal? ItemQuantityAfter { get; set; }

    [JsonPropertyName("price")]
    public decimal? ItemPrice { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("metadata")]
    public CorpActionMetadata? Metadata { get; set; }

    [JsonPropertyName("is_settled")]
    public bool IsSettled { get; set; }
}
