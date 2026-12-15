using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MyPo.Portfolio.Shared.Api;
using MyPo.Portfolio.Shared.Identity;
using MyPo.Portfolio.Shared.Models;
using MyPo.Shared.Api;

namespace MyPo.Portfolio.Api.Controllers;

public partial class PortfolioController
{
    /// <summary>
    /// Gets current user's portfolio settlement records.
    /// </summary>
    /// <param name="id">ID of the portfolio to fetch settlement records from.</param>
    /// <returns></returns>
    [HttpGet(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLEMENTS)]
    public async ValueTask<ActionResult<ApiResp<IEnumerable<TxSettlementResp>>>> GetMyPortfolioTxSettlements([FromRoute] string id)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        // validate portfolio, must be current user's portfolio (owner or viewer)
        var existingPortfolio = await GetPortfolioIfAccessible(currentUser, id);
        if (existingPortfolio is null)
        {
            return ResponseNoData(404, "Portfolio not found or not accessible.");
        }

        var txList = await PortfolioRepository.GetTxSettlementsByPortfolioIdAsync(id);
        var result = new List<TxSettlementResp>();
        foreach (var rr in txList)
        {
            var market = Globals.MarketsMap.TryGetValue(rr.RefMarketId?.ToUpper() ?? string.Empty, out var mkt) ? mkt : null;
            result.Add(TxSettlementResp.BuildFrom(rr, market));
        }
        return ResponseOk(result);
    }

    private static (CreateOrUpdateTxSettlementReq?, ObjectResult?) SanitizeTxSettlement(CreateOrUpdateTxSettlementReq reqTx, TxSettlementEntity? existingTx)
    {
        var isImmutable = existingTx is not null && TxSettlementEntity.ImmutableStatuses.Contains(existingTx.Status.ToUpper());
        var sanitizedTx = reqTx.Clone;

        // validate transaction type
        sanitizedTx.TxType = reqTx.TxType.ToUpper().Trim();
        if (!isImmutable && !TxSettlementEntity.TxTypes.Contains(sanitizedTx.TxType))
        {
            return (null, ResponseNoData(400, $"Transaction type must be one of: {string.Join(", ", TxSettlementEntity.TxTypes)}, currently '{sanitizedTx.TxType}'."));
        }

        // validate value, must be positive
        if (!isImmutable && sanitizedTx.TxValue <= 0.00m)
        {
            return (null, ResponseNoData(400, "Transaction value must be a positive value."));
        }

        // validate market, must be a valid one or empty
        sanitizedTx.RefMarketId = sanitizedTx.RefMarketId?.Trim() ?? null;
        if (!isImmutable && !string.IsNullOrEmpty(sanitizedTx.RefMarketId))
        {
            var market = Globals.MarketsMap.TryGetValue(sanitizedTx.RefMarketId.ToUpper(), out var mkt) ? mkt : null;
            if (market is null)
            {
                return (null, ResponseNoData(400, $"Market '{sanitizedTx.RefMarketId}' is not recognized."));
            }
            // shift the transaction's timezone to market's timezone
            sanitizedTx.TxTime = new DateTimeOffset(sanitizedTx.TxTime.DateTime, market.TZ.GetUtcOffset(sanitizedTx.TxTime));
        }

        // final sanitization
        sanitizedTx.RefItemType = sanitizedTx.RefItemType?.Trim().ToUpper() ?? null;
        sanitizedTx.RefItemCode = sanitizedTx.RefItemCode?.Trim().ToUpper() ?? null;
        sanitizedTx.TxDesc = sanitizedTx.TxDesc?.Trim() ?? null;
        sanitizedTx.TxTime = sanitizedTx.TxTime.ToUniversalTime(); // convert to UTC for storing into database

        return (sanitizedTx, null);
    }

    /// <summary>
    /// Creates a new settlement record and Adds it to current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio to add settlement record to.</param>
    /// <param name="req">Details of the settlement record to add.</param>
    /// <returns></returns>
    [HttpPost(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLEMENTS)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<TxSettlementResp>>> AddTxSettlementToMyPortfolio([FromRoute] string id, [FromBody] CreateOrUpdateTxSettlementReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var (_tx, validationResult) = SanitizeTxSettlement(req, null);
        if (validationResult is not null)
        {
            return validationResult;
        }
        var reqTx = _tx!.Value;

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(req.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        var rec = new TxSettlementEntity
        {
            Status = TxSettlementEntity.STATUS_NEW,
            PortfolioId = reqTx.PortfolioId,
            TxType = reqTx.TxType,
            TxTime = reqTx.TxTime,
            TxValue = reqTx.TxValue,
            RefTxId = reqTx.RefTxId ?? null,
            RefItemType = reqTx.RefItemType?.Trim().ToUpper() ?? null,
            RefItemCode = reqTx.RefItemCode?.Trim().ToUpper() ?? null,
            RefMarketId = reqTx.RefMarketId?.Trim() ?? null,
            TxDesc = reqTx.TxDesc?.Trim() ?? null,
        };
        var result = await PortfolioRepository.CreateTxSettlementAsync(rec);
        if (result is null)
        {
            return ResponseNoData(500, "Failed to create settlement record.");
        }
        return ResponseOk(TxSettlementResp.BuildFrom(rec));
    }

    /// <summary>
    /// Updates an existing settlement record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="txid">ID of the settlement record.</param>
    /// <param name="req">Details of the settlement record to update.</param>
    /// <returns></returns>
    [HttpPut(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLEMENT_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<TxBuySellResp>>> UpdateMyPortfolioTxSettlement([FromRoute] string id, [FromRoute] string txid, [FromBody] CreateOrUpdateTxSettlementReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingTx = await PortfolioRepository.GetTxSettlementByIdAsync(txid);
        if (existingTx is null)
        {
            return ResponseNoData(404, "Settlement record not found.");
        }
        var (_tx, validationResult) = SanitizeTxSettlement(req, existingTx);
        if (validationResult is not null)
        {
            return validationResult;
        }
        var reqTx = _tx!.Value;

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(reqTx.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        if (TxSettlementEntity.ImmutableStatuses.Contains(existingTx.Status?.ToUpper() ?? string.Empty))
        {
            // for immutable settlement records, only notes/description can be updated
            existingTx.TxDesc = reqTx.TxDesc?.Trim() ?? null;
        }
        else
        {
            existingTx.TxType = reqTx.TxType;
            existingTx.TxTime = reqTx.TxTime == default ? DateTimeOffset.UtcNow : reqTx.TxTime;
            existingTx.TxValue = reqTx.TxValue;
            existingTx.RefTxId = reqTx.RefTxId ?? null;
            existingTx.RefItemType = reqTx.RefItemType?.Trim().ToUpper() ?? null;
            existingTx.RefItemCode = reqTx.RefItemCode?.Trim().ToUpper() ?? null;
            existingTx.RefMarketId = reqTx.RefMarketId?.Trim() ?? null;
            existingTx.TxDesc = reqTx.TxDesc?.Trim() ?? null;
        }
        existingTx = await PortfolioRepository.UpdateTxSettlementAsync(existingTx);
        if (existingTx is null)
        {
            return ResponseNoData(500, "Failed to update settlement record.");
        }
        return ResponseOk(TxSettlementResp.BuildFrom(existingTx));
    }

    /// <summary>
    /// Deletes an existing settlement record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="txid">ID of the settlement record.</param>
    /// <returns></returns>
    [HttpDelete(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLEMENT_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<TxSettlementResp>>> DeleteMyPortfolioTxSettlement([FromRoute] string id, [FromRoute] string txid)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingTx = await PortfolioRepository.GetTxSettlementByIdAsync(txid);
        if (existingTx is null)
        {
            return ResponseNoData(404, "Settlement record not found.");
        }

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(existingTx.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        if (TxSettlementEntity.ImmutableStatuses.Contains(existingTx.Status.ToUpper()))
        {
            return ResponseNoData(400, $"Settlement record is in status '{existingTx.Status}' and cannot be deleted.");
        }
        else
        {
            var result = await PortfolioRepository.DeleteTxSettlementAsync(existingTx);
            if (!result)
            {
                return ResponseNoData(500, "Failed to delete settlement record.");
            }
            return ResponseOk(TxSettlementResp.BuildFrom(existingTx));
        }
    }

    /// <summary>
    /// Gets current user's portfolio PnL summary.
    /// </summary>
    /// <param name="id">ID of the portfolio to fetch PnL summary from.</param>
    /// <returns></returns>
    [HttpGet(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_PNL)]
    public async Task<ActionResult<ApiResp<PnlSummaryResp>>> GetMyPortfolioPnl([FromRoute] string id)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        // validate portfolio, must be current user's portfolio
        var existingPortfolio = await GetPortfolioIfAccessible(currentUser, id);
        if (existingPortfolio is null)
        {
            return ResponseNoData(404, "Portfolio not found or not accessible.");
        }

        var pnlSummary = await PortfolioRepository.GetPnlSummaryForPortfolioAsync(id);
        return ResponseOk(PnlSummaryResp.BuildFrom(pnlSummary));
    }
}
