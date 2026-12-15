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
    /// Gets current user's portfolio Buy/Sell transactions.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <returns></returns>
    [HttpGet(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_BUYS_SELLS)]
    public async ValueTask<ActionResult<ApiResp<IEnumerable<TxBuySellResp>>>> GetMyPortfolioTxBuySells([FromRoute] string id)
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

        var txList = await PortfolioRepository.GetTxBuySellListByPortfolioIdAsync(id);
        var result = new List<TxBuySellResp>();
        foreach (var tx in txList)
        {
            var market = Globals.MarketsMap.TryGetValue(tx.MarketId?.ToUpper() ?? string.Empty, out var mkt) ? mkt : null;
            result.Add(TxBuySellResp.BuildFrom(tx, market));
        }
        return ResponseOk(result);
    }

    private static (CreateOrUpdateTxBuySellReq?, ObjectResult?) SanitizeTxBuySell(CreateOrUpdateTxBuySellReq reqTx, TxBuySellEntity? existingTx)
    {
        var sanitizedTx = reqTx.Clone;

        // validate transaction type, must be one of supported types (currently either BUY/DR or SELL)
        sanitizedTx.Type = reqTx.Type.ToUpper().Trim();
        if (!(existingTx?.IsSettled ?? false) && !TxBuySellEntity.TxTypes.Contains(sanitizedTx.Type))
        {
            return (null, ResponseNoData(400, $"Transaction type must be one of {string.Join(", ", TxBuySellEntity.TxTypes)}, currently '{reqTx.Type}'."));
        }

        // validate item code, must not be empty
        sanitizedTx.ItemCode = sanitizedTx.ItemCode.ToUpper().Trim();
        if (!(existingTx?.IsSettled ?? false) && string.IsNullOrEmpty(sanitizedTx.ItemCode))
        {
            return (null, ResponseNoData(400, "Item code must not be empty."));
        }

        // validate price, must be non-negative
        if (!(existingTx?.IsSettled ?? false) && sanitizedTx.Price < 0.00m)
        {
            return (null, ResponseNoData(400, "Price must be a non-negative value."));
        }

        // validate quantity, must be positive
        if (!(existingTx?.IsSettled ?? false) && sanitizedTx.Quantity <= 0)
        {
            return (null, ResponseNoData(400, "Quantity must be a positive value."));
        }

        // validate market, must be a valid one or empty
        sanitizedTx.MarketId = sanitizedTx.MarketId?.Trim() ?? null;
        if (!(existingTx?.IsSettled ?? false) && !string.IsNullOrEmpty(sanitizedTx.MarketId))
        {
            var market = Globals.MarketsMap.TryGetValue(sanitizedTx.MarketId.ToUpper(), out var mkt) ? mkt : null;
            if (market == null)
            {
                return (null, ResponseNoData(400, $"Market '{sanitizedTx.MarketId}' is not recognized."));
            }
            // shift the transaction's timezone to market's timezone
            sanitizedTx.Time = new DateTimeOffset(sanitizedTx.Time.DateTime, market.TZ.GetUtcOffset(sanitizedTx.Time));
        }

        // final sanitization
        sanitizedTx.ItemType = sanitizedTx.ItemType.Trim().ToUpper();
        sanitizedTx.Notes = sanitizedTx.Notes?.Trim() ?? null;
        sanitizedTx.Time = sanitizedTx.Time.ToUniversalTime(); // convert to UTC for storing into database

        return (sanitizedTx, null);
    }

    /// <summary>
    /// Creates a new Buy/Sell transaction record and Adds it to current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio to add transaction record to.</param>
    /// <param name="req">Details of the transaction record to add.</param>
    /// <returns></returns>
    [HttpPost(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_BUYS_SELLS)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<TxBuySellResp>>> AddTxBuySellToMyPortfolio([FromRoute] string id, [FromBody] CreateOrUpdateTxBuySellReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var (_tx, validationResult) = SanitizeTxBuySell(req, null);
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

        var tx = new TxBuySellEntity
        {
            PortfolioId = reqTx.PortfolioId,
            Type = reqTx.Type,
            Time = reqTx.Time == default ? DateTimeOffset.UtcNow : reqTx.Time,
            Quantity = reqTx.Quantity,
            Price = reqTx.Price,
            Notes = reqTx.Notes?.Trim() ?? null,
            FeeTx = reqTx.FeeTx ?? 0.0m,
            FeeTax = reqTx.FeeTax ?? 0.0m,
            FeeOther = reqTx.FeeOther ?? 0.0m,
            ItemType = reqTx.ItemType,
            ItemCode = reqTx.ItemCode,
            MarketId = reqTx.MarketId,
            IsSettled = false,
        };
        var result = await PortfolioRepository.CreateTxBuySellAsync(tx);
        if (result is null)
        {
            return ResponseNoData(500, "Failed to create transaction record.");
        }
        return ResponseOk(TxBuySellResp.BuildFrom(tx));
    }

    /// <summary>
    /// Updates an existing Buy/Sell transaction record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="txid">ID of the transaction record.</param>
    /// <param name="req">Details of the transaction record to update.</param>
    /// <returns></returns>
    [HttpPut(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_BUY_SELL_TX_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<TxBuySellResp>>> UpdateMyPortfolioTxBuySell([FromRoute] string id, [FromRoute] string txid, [FromBody] CreateOrUpdateTxBuySellReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingTx = await PortfolioRepository.GetTxBuySellAsync(txid);
        if (existingTx is null)
        {
            return ResponseNoData(404, "Transaction record not found.");
        }
        var (_tx, validationResult) = SanitizeTxBuySell(req, existingTx);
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

        if (existingTx.IsSettled)
        {
            // for settled transactions, only notes can be updated
            existingTx.Notes = reqTx.Notes?.Trim() ?? null;
        }
        else
        {
            existingTx.Type = reqTx.Type;
            existingTx.Time = reqTx.Time == default ? DateTimeOffset.UtcNow : reqTx.Time;
            existingTx.Quantity = reqTx.Quantity;
            existingTx.Price = reqTx.Price;
            existingTx.Notes = reqTx.Notes?.Trim() ?? null;
            existingTx.FeeTx = reqTx.FeeTx ?? 0.0m;
            existingTx.FeeTax = reqTx.FeeTax ?? 0.0m;
            existingTx.FeeOther = reqTx.FeeOther ?? 0.0m;
            existingTx.ItemType = reqTx.ItemType;
            existingTx.ItemCode = reqTx.ItemCode;
            existingTx.MarketId = reqTx.MarketId;
        }
        existingTx = await PortfolioRepository.UpdateTxBuySellAsync(existingTx);
        if (existingTx is null)
        {
            return ResponseNoData(500, "Failed to update transaction record.");
        }
        return ResponseOk(TxBuySellResp.BuildFrom(existingTx));
    }

    /// <summary>
    /// Deletes an existing Buy/Sell transaction record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="txid">ID of the transaction record.</param>
    /// <returns></returns>
    [HttpDelete(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_BUY_SELL_TX_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<TxBuySellResp>>> DeleteMyPortfolioTxBuySell([FromRoute] string id, [FromRoute] string txid)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingTx = await PortfolioRepository.GetTxBuySellAsync(txid);
        if (existingTx is null)
        {
            return ResponseNoData(404, "Transaction record not found.");
        }

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(existingTx.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        if (existingTx.IsSettled)
        {
            return ResponseNoData(400, "Cannot delete a settled transaction.");
        }
        else
        {
            var result = await PortfolioRepository.DeleteTxBuySellAsync(existingTx);
            if (!result)
            {
                return ResponseNoData(500, "Failed to delete transaction record.");
            }
            return ResponseOk(TxBuySellResp.BuildFrom(existingTx));
        }
    }

    /// <summary>
    /// Settles an existing Buy/Sell transaction record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="txid">ID of the transaction record.</param>
    /// <param name="req">Details of the transaction record to settle.</param>
    /// <returns></returns>
    [HttpPost(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLE_BUY_SELL_TX_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<TxBuySellResp>>> SettleMyPortfolioTxBuySell([FromRoute] string id, [FromRoute] string txid, [FromBody] CreateOrUpdateTxBuySellReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingTx = await PortfolioRepository.GetTxBuySellAsync(txid);
        if (existingTx is null)
        {
            return ResponseNoData(404, "Transaction record not found.");
        }
        if (existingTx.IsSettled)
        {
            return ResponseNoData(400, "Transaction is already settled.");
        }
        var (_tx, validationResult) = SanitizeTxBuySell(req, existingTx);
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

        existingTx.Type = reqTx.Type;
        existingTx.Time = reqTx.Time == default ? DateTimeOffset.UtcNow : reqTx.Time;
        existingTx.Quantity = reqTx.Quantity;
        existingTx.Price = reqTx.Price;
        existingTx.Notes = reqTx.Notes?.Trim() ?? null;
        existingTx.FeeTx = reqTx.FeeTx ?? 0.0m;
        existingTx.FeeTax = reqTx.FeeTax ?? 0.0m;
        existingTx.FeeOther = reqTx.FeeOther ?? 0.0m;
        existingTx.ItemType = reqTx.ItemType;
        existingTx.ItemCode = reqTx.ItemCode;
        existingTx.MarketId = reqTx.MarketId;

        var market = Globals.MarketsMap.TryGetValue(existingTx.MarketId?.ToUpper() ?? string.Empty, out var mkt) ? mkt : null;
        existingTx = await PortfolioRepository.SettleTxBuySellAsync(existingTx, market);
        if (existingTx is null)
        {
            return ResponseNoData(500, "Failed to settle transaction record.");
        }

        // clear portfolio's metadata refresh timestamp
        existingPortfolio.Metadata ??= new PortfolioMetadata();
        existingPortfolio.Metadata.MetadataRefreshTimestamp = 0;
        await PortfolioRepository.UpdatePortfolioAsync(existingPortfolio);

        return ResponseOk(TxBuySellResp.BuildFrom(existingTx));
    }
}
