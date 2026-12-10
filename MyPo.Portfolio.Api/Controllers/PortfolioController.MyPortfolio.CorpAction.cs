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
    /// Gets current user's portfolio corporate actions.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <returns></returns>
    [HttpGet(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_CORP_ACTIONS)]
    public async ValueTask<ActionResult<ApiResp<IEnumerable<CorpActionResp>>>> GetMyPortfolioCorpActions([FromRoute] string id)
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

        var caList = await PortfolioRepository.GetCorpActionListByPortfolioIdAsync(id);
        var result = new List<CorpActionResp>();
        foreach (var ca in caList)
        {
            var market = Globals.MarketsMap.TryGetValue(ca.MarketId?.ToUpper() ?? string.Empty, out var mkt) ? mkt : null;
            result.Add(CorpActionResp.BuildFrom(ca, market));
        }
        return ResponseOk(result);
    }

    private static (CreateOrUpdateCorpActionReq?, ObjectResult?) SanitizeCorpAction(CreateOrUpdateCorpActionReq reqCa, CorpActionEntity? existingCa)
    {
        var sanitizedCa = reqCa.Clone();

        if (existingCa is not null && reqCa.PortfolioId != existingCa.PortfolioId)
        {
            return (null, ResponseNoData(400, "Portfolio ID cannot be changed for an existing corporate action."));
        }

        // validate action type, must be either SPLIT or CONSOLIDATE
        sanitizedCa.ActionType = sanitizedCa.ActionType.ToUpper().Trim();
        if (!(existingCa?.IsSettled ?? false) && !CorpActionEntity.ActionTypes.Contains(sanitizedCa.ActionType))
        {
            return (null, ResponseNoData(400, $"Action type must be one of {string.Join(", ", CorpActionEntity.ActionTypes)}, currently '{reqCa.ActionType}'."));
        }

        // validate item code, must not be empty
        sanitizedCa.ItemCode = sanitizedCa.ItemCode.ToUpper().Trim();
        if (!(existingCa?.IsSettled ?? false) && string.IsNullOrEmpty(sanitizedCa.ItemCode))
        {
            return (null, ResponseNoData(400, "Item code must not be empty."));
        }

        // validate market, must be a valid one or empty
        sanitizedCa.MarketId = sanitizedCa.MarketId.Trim().ToUpper();
        if (!(existingCa?.IsSettled ?? false) && !string.IsNullOrEmpty(sanitizedCa.MarketId))
        {
            var market = Globals.MarketsMap.TryGetValue(sanitizedCa.MarketId, out var mkt) ? mkt : null;
            if (market is null)
            {
                return (null, ResponseNoData(400, $"Market '{sanitizedCa.MarketId}' is not recognized."));
            }
            // shift the transaction's timezone to market's timezone
            sanitizedCa.ActionTime = new DateTimeOffset(sanitizedCa.ActionTime.DateTime, market.TZ.GetUtcOffset(sanitizedCa.ActionTime));
        }

        // final sanitization
        sanitizedCa.ItemType = sanitizedCa.ItemType.Trim().ToUpper();
        sanitizedCa.Notes = sanitizedCa.Notes?.Trim() ?? null;
        sanitizedCa.ActionTime = sanitizedCa.ActionTime.ToUniversalTime(); // convert to UTC for storing into database

        return (sanitizedCa, null);
    }

    /// <summary>
    /// Creates a new Corporate Action record and Adds it to current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio to add corporate action record to.</param>
    /// <param name="req">Details of the corporate action record to add.</param>
    /// <returns></returns>
    [HttpPost(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_CORP_ACTIONS)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<CorpActionResp>>> AddCorpActionToMyPortfolio([FromRoute] string id, [FromBody] CreateOrUpdateCorpActionReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var (_ca, validationResult) = SanitizeCorpAction(req, null);
        if (validationResult is not null)
        {
            return validationResult;
        }
        var reqCa = _ca!.Value;

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(reqCa.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        var ca = new CorpActionEntity
        {
            PortfolioId = reqCa.PortfolioId,
            ActionType = reqCa.ActionType,
            ActionTime = reqCa.ActionTime == default ? DateTimeOffset.UtcNow : reqCa.ActionTime,
            MarketId = reqCa.MarketId,
            ItemType = reqCa.ItemType,
            ItemCode = reqCa.ItemCode,
            IsSettled = false,
            Notes = reqCa.Notes,
            ItemQuantityBefore = reqCa.ItemQuantityBefore,
            ItemQuantityAfter = reqCa.ItemQuantityAfter,
            ItemPrice = reqCa.ItemPrice
        };
        var result = await PortfolioRepository.CreateCorpActionAsync(ca);
        if (result is null)
        {
            return ResponseNoData(500, "Failed to create corporate action record.");
        }
        return ResponseOk(CorpActionResp.BuildFrom(ca));
    }

    /// <summary>
    /// Updates an existing Corporate Action record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="caid">ID of the corporate action record.</param>
    /// <param name="req">Details of the corporate action record to update.</param>
    /// <returns></returns>
    [HttpPut(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_CORP_ACTION_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<CorpActionResp>>> UpdateMyPortfolioCorpAction([FromRoute] string id, [FromRoute] string caid, [FromBody] CreateOrUpdateCorpActionReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult != null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingCa = await PortfolioRepository.GetCorpActionAsync(caid);
        if (existingCa is null)
        {
            return ResponseNoData(404, "Corporate action record not found.");
        }
        var (_ca, validationResult) = SanitizeCorpAction(req, existingCa);
        if (validationResult is not null)
        {
            return validationResult;
        }
        var reqCa = _ca!.Value;

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(reqCa.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        if (existingCa.IsSettled)
        {
            // for settled corporate actions, only notes can be updated
            existingCa.Notes = reqCa.Notes?.Trim() ?? null;
        }
        else
        {
            existingCa.ActionType = reqCa.ActionType;
            existingCa.ActionTime = reqCa.ActionTime == default ? DateTimeOffset.UtcNow : reqCa.ActionTime;
            existingCa.MarketId = reqCa.MarketId;
            existingCa.ItemType = reqCa.ItemType;
            existingCa.ItemCode = reqCa.ItemCode;
            existingCa.ItemQuantityBefore = reqCa.ItemQuantityBefore;
            existingCa.ItemQuantityAfter = reqCa.ItemQuantityAfter;
            existingCa.ItemPrice = reqCa.ItemPrice;
            existingCa.Notes = reqCa.Notes?.Trim() ?? null;
        }
        existingCa = await PortfolioRepository.UpdateCorpActionAsync(existingCa);
        if (existingCa is null)
        {
            return ResponseNoData(500, "Failed to update corporate action record.");
        }
        return ResponseOk(CorpActionResp.BuildFrom(existingCa));
    }

    /// <summary>
    /// Deletes an existing corporate action record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="caid">ID of the corporate action record.</param>
    /// <returns></returns>
    [HttpDelete(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_CORP_ACTION_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<CorpActionResp>>> DeleteMyPortfolioCorpAction([FromRoute] string id, [FromRoute] string caid)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingCa = await PortfolioRepository.GetCorpActionAsync(caid);
        if (existingCa is null)
        {
            return ResponseNoData(404, "Corporate action record not found.");
        }

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(existingCa.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        if (existingCa.IsSettled)
        {
            return ResponseNoData(400, "Cannot delete a settled corporate action.");
        }
        else
        {
            var result = await PortfolioRepository.DeleteCorpActionAsync(existingCa);
            if (!result)
            {
                return ResponseNoData(500, "Failed to delete corporate action record.");
            }
            return ResponseOk(CorpActionResp.BuildFrom(existingCa));
        }
    }

    /// <summary>
    /// Settles an existing Corporate Action record from current user's portfolio.
    /// </summary>
    /// <param name="id">ID of the portfolio.</param>
    /// <param name="caid">ID of the corporate action record.</param>
    /// <param name="req">Details of the corporate action record to settle.</param>
    /// <returns></returns>
    [HttpPost(IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLE_CORP_ACTION_ID)]
    [Authorize(Policy = PortfolioPolicies.POLICY_NAME_ADMIN_ROLE_OR_PORTFOLIO_MANAGER)]
    public async ValueTask<ActionResult<ApiResp<CorpActionResp>>> SettleMyPortfolioCorpAction([FromRoute] string id, [FromRoute] string caid, [FromBody] CreateOrUpdateCorpActionReq req)
    {
        var (authErrorResult, currentUser) = await VerifyAuthTokenAndCurrentUser();
        if (authErrorResult is not null)
        {
            // current auth token and signed-in user should all be valid
            return authErrorResult;
        }

        var existingCa = await PortfolioRepository.GetCorpActionAsync(caid);
        if (existingCa is null)
        {
            return ResponseNoData(404, "Corporate action record not found.");
        }
        if (existingCa.IsSettled)
        {
            return ResponseNoData(400, "Corporate action is already settled.");
        }
        var (_ca, validationResult) = SanitizeCorpAction(req, existingCa);
        if (validationResult is not null)
        {
            return validationResult;
        }
        var reqCa = _ca!.Value;

        // validate portfolio, must be current user's portfolio (owner)
        var existingPortfolio = await GetPortfolioIfOwnedByUser(currentUser, id);
        if (!(existingPortfolio?.Id.Equals(reqCa.PortfolioId, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return ResponseNoData(400, "Portfolio not found or not accessible.");
        }

        existingCa.ActionType = reqCa.ActionType;
        existingCa.ActionTime = reqCa.ActionTime == default ? DateTimeOffset.UtcNow : reqCa.ActionTime;
        existingCa.MarketId = reqCa.MarketId;
        existingCa.ItemType = reqCa.ItemType;
        existingCa.ItemCode = reqCa.ItemCode;
        existingCa.Notes = reqCa.Notes?.Trim() ?? null;
        existingCa.ItemQuantityBefore = reqCa.ItemQuantityBefore;
        existingCa.ItemQuantityAfter = reqCa.ItemQuantityAfter;
        existingCa.ItemPrice = reqCa.ItemPrice;

        var market = Globals.MarketsMap.TryGetValue(existingCa.MarketId?.ToUpper() ?? string.Empty, out var mkt) ? mkt : null;
        existingCa = await PortfolioRepository.SettleCorpActionAsync(existingCa, market);
        if (existingCa is null)
        {
            return ResponseNoData(500, "Failed to settle corporate action record.");
        }

        // clear portfolio's metadata refresh timestamp
        existingPortfolio.Metadata ??= new PortfolioMetadata();
        existingPortfolio.Metadata.MetadataRefreshTimestamp = 0;
        await PortfolioRepository.UpdatePortfolioAsync(existingPortfolio);

        return ResponseOk(CorpActionResp.BuildFrom(existingCa));
    }
}
