using MyPo.Shared.Models;

namespace MyPo.Portfolio.Shared.Models;

public sealed class CorpActionEntity : Entity<string>
{
    public const string ACTION_TYPE_SPLIT = "SPLIT"; // Stock Split
    public const string ACTION_TYPE_CONSOLIDATE = "CONSOLIDATE"; // aka Reverse Stock Split

    // public static readonly List<string> ActionTypes = [ACTION_TYPE_SPLIT, ACTION_TYPE_CONSOLIDATE];
    public static readonly ISet<string> ActionTypes = new HashSet<string>
    {
        ACTION_TYPE_SPLIT,
        ACTION_TYPE_CONSOLIDATE,
    };

    //// <inheritdoc />
    public override string Id { get; set; } = Guid.NewGuid().ToString();

    public string PortfolioId { get; set; } = default!;
    public string ActionType { get; set; } = default!;
    public DateTimeOffset ActionTime { get; set; } = DateTimeOffset.UtcNow;
    public string MarketId { get; set; } = default!;
    public string ItemType { get; set; } = default!;
    public string ItemCode { get; set; } = default!;
    public decimal? ItemQuantityBefore { get; set; }
    public decimal? ItemQuantityAfter { get; set; }
    public decimal? ItemPrice { get; set; }
    public string? Notes { get; set; }
    public CorpActionMetadata? Metadata { get; set; }
    public bool IsSettled { get; set; } = false;
}

public sealed class CorpActionMetadata
{
}
