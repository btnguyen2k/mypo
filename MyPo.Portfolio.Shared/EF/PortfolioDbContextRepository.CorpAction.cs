using MyPo.Portfolio.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MyPo.Portfolio.Shared.EF;

public sealed partial class PortfolioDbContextRepository
{
    private DbSet<CorpActionEntity> CorpActionStore { get; set; }

    /// <inheritdoc />
    public async ValueTask<IEnumerable<CorpActionEntity>> GetCorpActionListByPortfolioIdAsync(string portfolioId, CancellationToken cancellationToken = default)
    {
        return await CorpActionStore.AsNoTracking()
            .Where(tr => tr.PortfolioId == portfolioId)
            .OrderByDescending(tr => tr.ActionTime)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<CorpActionEntity?> GetCorpActionAsync(string id, CancellationToken cancellationToken = default)
    {
        return await CorpActionStore.AsNoTracking().FirstOrDefaultAsync(tr => tr.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<CorpActionEntity?> CreateCorpActionAsync(CorpActionEntity ca, CancellationToken cancellationToken = default)
    {
        var entry = await CorpActionStore.AddAsync(ca, cancellationToken);
        return await SaveChangesAsync(cancellationToken) > 0 ? entry.Entity : null;
    }

    /// <inheritdoc />
    public async ValueTask<CorpActionEntity?> UpdateCorpActionAsync(CorpActionEntity ca, CancellationToken cancellationToken = default)
    {
        var existingEntry = await CorpActionStore.FindAsync([ca.Id], cancellationToken);
        if (existingEntry == null)
        {
            return null;
        }
        Entry(existingEntry).CurrentValues.SetValues(PrepareForUpdate(ca));
        return await SaveChangesAsync(cancellationToken) > 0 ? existingEntry : null;
    }

    /// <inheritdoc />
    public async ValueTask<bool> DeleteCorpActionAsync(CorpActionEntity ca, CancellationToken cancellationToken = default)
    {
        CorpActionStore.Remove(ca);
        return await SaveChangesAsync(cancellationToken) > 0;
    }

    /// <inheritdoc />
    public async ValueTask<CorpActionEntity?> SettleCorpActionAsync(CorpActionEntity ca, MarketDef? market, CancellationToken cancellationToken = default)
    {
        var caType = ca.ActionType.Trim().ToUpper();
        if (caType != CorpActionEntity.ACTION_TYPE_SPLIT && caType != CorpActionEntity.ACTION_TYPE_CONSOLIDATE)
        {
            throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Only SPLIT/CONSOLIDATE corporate actions can be settled.");
        }
        var portfolio = await GetPortfolioByIdAsync(ca.PortfolioId, cancellationToken)
            ?? throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Portfolio {ca.PortfolioId} not found.");
        using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var existingCa = await CorpActionStore.FindAsync([ca.Id], cancellationToken)
                ?? throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Corporate Action record not found.");
            if (existingCa.IsSettled)
            {
                throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Corporate Action has already been settled.");
            }
            if (!existingCa.PortfolioId.Equals(ca.PortfolioId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Corporate Action portfolio ID mismatch (Input: {ca.PortfolioId}) vs Existing: {existingCa.PortfolioId}.");
            }

            await SettleCorpActionUpdateAssetAsync(ca, cancellationToken);

            // if (market != null)
            // {
            //     await SettleTxUpdateSettlementAsync(portfolio, tx, market, cancellationToken);
            // }

            ca.IsSettled = true;
            var updatedCa = await UpdateCorpActionAsync(ca, cancellationToken)
                ?? throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Failed to update corporate action record.");

            await transaction.CommitAsync(cancellationToken);
            return updatedCa;
        }
        catch (Exception e)
        {
            logger?.LogError(e, "SettleCorpAction - (CA: {caid}) Failed to settle corporate action.", ca.Id);
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    /// <summary>
    /// Updates the owning asset after settling the Corporate Action, using Average method.
    /// </summary>
    /// <param name="ca"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    private async Task SettleCorpActionUpdateAssetAsync(CorpActionEntity ca, CancellationToken cancellationToken = default)
    {
        var caType = ca.ActionType.Trim().ToUpper();

        // only accept CorpAction type of SPLIT or CONSOLIDATE
        if (caType != CorpActionEntity.ACTION_TYPE_SPLIT && caType != CorpActionEntity.ACTION_TYPE_CONSOLIDATE)
        {
            throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Only SPLIT or CONSOLIDATE corporate actions can update assets.");
        }

        // get existing owning asset, create if not exist
        var existingAsset = await GetAssetByOwningAsync(ca.PortfolioId, ca.ItemType, ca.ItemCode, ca.MarketId)
            ?? throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) No existing asset found for the corporate action.");

        if (caType == CorpActionEntity.ACTION_TYPE_SPLIT || caType == CorpActionEntity.ACTION_TYPE_CONSOLIDATE)
        {
            // validate item quantities for the corporate action
            var itemQualityBefore = ca.ItemQuantityBefore ?? 0;
            if (itemQualityBefore <= 0 || itemQualityBefore != existingAsset.Quantity)
            {
                throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Current asset quantity does not match the expected quantity for the corporate action.");
            }
            var itemQualitAfter = ca.ItemQuantityAfter ?? 0;
            if (itemQualitAfter <= 0)
            {
                throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Item quantities must be specified for the corporate action.");
            }

            // adjust existing asset quantity and average price based on the corporate action ratio
            var ratio = itemQualitAfter / itemQualityBefore;
            existingAsset.Quantity *= ratio;
            existingAsset.AveragePrice /= ratio;

            _ = await UpdateAssetAsync(existingAsset, cancellationToken)
                ?? throw new InvalidOperationException($"SettleCorpAction - (CA: {ca.Id}) Failed to update owning asset.");
        }
    }
}
