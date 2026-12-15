using MyPo.Shared.Models;

namespace MyPo.Portfolio.Shared.Models;

public sealed class TxBuySellEntity : Entity<string>
{
    public const string TX_TYPE_BUY = "BUY";
    public const string TX_TYPE_DR = "DR";
    public const string TX_TYPE_SELL = "SELL";

    // public static readonly List<string> TxTypes = [TX_TYPE_BUY, TX_TYPE_DR, TX_TYPE_SELL];
    public static readonly ISet<string> TxTypes = new HashSet<string>
    {
        TX_TYPE_BUY,
        TX_TYPE_DR,
        TX_TYPE_SELL,
    };

    public const string ITEM_TYPE_STOCK = "STOCK";

    // public static readonly List<string> ItemTypes = [ITEM_TYPE_STOCK];
    public static readonly ISet<string> ItemTypes = new HashSet<string>
    {
        ITEM_TYPE_STOCK,
    };

    //// <inheritdoc />
    public override string Id { get; set; } = Guid.NewGuid().ToString();
    public string PortfolioId { get; set; } = default!;
    public string Type { get; set; } = default!;
    public DateTimeOffset Time { get; set; } = DateTimeOffset.UtcNow;
    public decimal Quantity { get; set; } = 0.0m;
    public decimal Price { get; set; } = 0.0m;
    public decimal FeeTx { get; set; } = 0.0m;
    public decimal FeeTax { get; set; } = 0.0m;
    public decimal FeeOther { get; set; } = 0.0m;
    public string ItemType { get; set; } = default!;
    public string ItemCode { get; set; } = default!;
    public string? MarketId { get; set; }
    public string? Notes { get; set; }
    public bool IsSettled { get; set; } = false;
    public decimal TotalFee => FeeTx + FeeTax + FeeOther;
}
