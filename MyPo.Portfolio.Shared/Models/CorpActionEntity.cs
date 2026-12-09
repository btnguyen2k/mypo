using MyPo.Shared.Models;

namespace MyPo.Portfolio.Shared.Models;

public sealed class CorpActionEntity : Entity<string>
{
    public const string ACTION_TYPE_SPLIT = "SPLIT"; // Stock Split
    public const string ACTION_TYPE_CONSOLIDATE = "CONSOLIDATE"; // aka Reverse Stock Split

    //// <inheritdoc />
    public override string Id { get; set; } = Guid.NewGuid().ToString();

    public string PortfolioId { get; set; } = default!;
    public string ActionType { get; set; } = default!;
    public DateTimeOffset ActionTime { get; set; } = DateTimeOffset.UtcNow;
    public string Symbol { get; set; } = default!;
    public string MarketId { get; set; } = default!;
    public decimal StockRatioBefore { get; set; } = 0m;
    public decimal StockRatioAfter { get; set; } = 0m;
    public decimal StockPrice { get; set; } = 0m;
    public string? Description { get; set; }
    public CorpActionMetadata? Metadata { get; set; }
    public bool IsSettled { get; set; } = false;
}

public sealed class CorpActionMetadata
{
}
