namespace MyPo.Portfolio.Shared.Models;

public partial interface IPortfolioRepository
{
    /// <summary>
    /// Gets <see cref="CorpActionEntity" /> records by portfolio ID.
    /// </summary>
    public ValueTask<IEnumerable<CorpActionEntity>> GetCorpActionListByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a <see cref="CorpActionEntity" /> record by its ID.
    /// </summary>
    public ValueTask<CorpActionEntity?> GetCorpActionAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new <see cref="CorpActionEntity" /> record.
    /// </summary>
    public ValueTask<CorpActionEntity?> CreateCorpActionAsync(CorpActionEntity ca, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing <see cref="CorpActionEntity" /> record.
    /// </summary>
    public ValueTask<CorpActionEntity?> UpdateCorpActionAsync(CorpActionEntity ca, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an existing <see cref="CorpActionEntity" /> record.
    /// </summary>
    public ValueTask<bool> DeleteCorpActionAsync(CorpActionEntity ca, CancellationToken cancellationToken = default);

    /// <summary>
    /// Settles a <see cref="CorpActionEntity" /> record.
    /// </summary>
    public ValueTask<CorpActionEntity?> SettleCorpActionAsync(CorpActionEntity ca, MarketDef? market, CancellationToken cancellationToken = default);
}
