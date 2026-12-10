using MyPo.Portfolio.Shared.Api;
using MyPo.Shared.Api;

namespace MyPo.Blazor.Portfolio.App.Services;

public partial class PortfolioApiClient
{
    /// <inheritdoc/>
    public async Task<ApiResp<IEnumerable<CorpActionResp>>> GetMyPortfolioCorpActionsAsync(string portfolioId, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default)
    {
        var endpoint = IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_CORP_ACTIONS.Replace("{id}", portfolioId, StringComparison.OrdinalIgnoreCase);
        using var httpResult = await BuildAndSendRequestAsync(
            requestHttpClient,
            HttpMethod.Get, baseUrl, endpoint,
            authToken,
            NoData,
            cancellationToken
        );
        return await ReadAndCloseResponseAsync<IEnumerable<CorpActionResp>>(httpResult, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ApiResp<CorpActionResp>> CreateMyPortfolioCorpActionAsync(CreateOrUpdateCorpActionReq req, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default)
    {
        var endpoint = IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_CORP_ACTIONS.Replace("{id}", req.PortfolioId, StringComparison.OrdinalIgnoreCase);
        using var httpResult = await BuildAndSendRequestAsync(
            requestHttpClient,
            HttpMethod.Post, baseUrl, endpoint,
            authToken,
            req,
            cancellationToken
        );
        return await ReadAndCloseResponseAsync<CorpActionResp>(httpResult, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ApiResp<CorpActionResp>> UpdateMyPortfolioCorpActionAsync(CreateOrUpdateCorpActionReq req, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default)
    {
        var endpoint = IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_CORP_ACTION_ID
            .Replace("{caid}", req.Id, StringComparison.OrdinalIgnoreCase)
            .Replace("{id}", req.PortfolioId, StringComparison.OrdinalIgnoreCase);
        using var httpResult = await BuildAndSendRequestAsync(
            requestHttpClient,
            HttpMethod.Put, baseUrl, endpoint,
            authToken,
            req,
            cancellationToken
        );
        return await ReadAndCloseResponseAsync<CorpActionResp>(httpResult, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ApiResp<CorpActionResp>> DeleteMyPortfolioCorpActionAsync(string portfolioId, string caid, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default)
    {
        var endpoint = IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_CORP_ACTION_ID
            .Replace("{caid}", caid, StringComparison.OrdinalIgnoreCase)
            .Replace("{id}", portfolioId, StringComparison.OrdinalIgnoreCase);
        using var httpResult = await BuildAndSendRequestAsync(
            requestHttpClient,
            HttpMethod.Delete, baseUrl, endpoint,
            authToken,
            NoData,
            cancellationToken
        );
        return await ReadAndCloseResponseAsync<CorpActionResp>(httpResult, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ApiResp<CorpActionResp>> SettleMyPortfolioCorpActionAsync(CreateOrUpdateCorpActionReq req, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default)
    {
        var endpoint = IPortfolioApiClient.API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLE_CORP_ACTION_ID
            .Replace("{caid}", req.Id, StringComparison.OrdinalIgnoreCase)
            .Replace("{id}", req.PortfolioId, StringComparison.OrdinalIgnoreCase);
        using var httpResult = await BuildAndSendRequestAsync(
            requestHttpClient,
            HttpMethod.Post, baseUrl, endpoint,
            authToken,
            req,
            cancellationToken
        );
        return await ReadAndCloseResponseAsync<CorpActionResp>(httpResult, cancellationToken);
    }
}
