using MyPo.Shared.Api;

namespace MyPo.Portfolio.Shared.Api;

public partial interface IPortfolioApiClient
{
    public const string API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_CORP_ACTIONS = $"{API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID}/corp-actions";
    public const string API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_CORP_ACTION_ID = $"{API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID}/corp_action/{{caid}}";
    public const string API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLE_CORP_ACTION_ID = $"{API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID}/settle-corp-action/{{caid}}";

    /// <summary>
    /// Calls the API <see cref="API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_CORP_ACTIONS"/> to get corporate actions for a given portfolio.
    /// </summary>
    /// <param name="portfolioId"></param>
    /// <param name="authToken"></param>
    /// <param name="baseUrl"></param>
    /// <param name="requestHttpClient"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<ApiResp<IEnumerable<CorpActionResp>>> GetMyPortfolioCorpActionsAsync(string portfolioId, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls the API <see cref="API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_CORP_ACTIONS"/> to create a new corporate action for a given portfolio.
    /// </summary>
    /// <param name="req"></param>
    /// <param name="authToken"></param>
    /// <param name="baseUrl"></param>
    /// <param name="requestHttpClient"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<ApiResp<CorpActionResp>> CreateMyPortfolioCorpActionAsync(CreateOrUpdateCorpActionReq req, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls the API <see cref="API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_CORP_ACTION_ID"/> to update an existing corporate action.
    /// </summary>
    /// <param name="req"></param>
    /// <param name="authToken"></param>
    /// <param name="baseUrl"></param>
    /// <param name="requestHttpClient"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<ApiResp<CorpActionResp>> UpdateMyPortfolioCorpActionAsync(CreateOrUpdateCorpActionReq req, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls the API <see cref="API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_CORP_ACTION_ID"/> to delete an existing corporate action.
    /// </summary>
    /// <param name="portfolioId"></param>
    /// <param name="caid"></param>
    /// <param name="authToken"></param>
    /// <param name="baseUrl"></param>
    /// <param name="requestHttpClient"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<ApiResp<CorpActionResp>> DeleteMyPortfolioCorpActionAsync(string portfolioId, string caid, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls the API <see cref="API_PORTFOLIO_ENDPOINT_MY_PORTFOLIO_ID_SETTLE_CORP_ACTION_ID"/> to settle an existing corporate action.
    /// </summary>
    /// <param name="req"></param>
    /// <param name="authToken"></param>
    /// <param name="baseUrl"></param>
    /// <param name="requestHttpClient"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<ApiResp<CorpActionResp>> SettleMyPortfolioCorpActionAsync(CreateOrUpdateCorpActionReq req, string authToken, string? baseUrl = default, HttpClient? requestHttpClient = default, CancellationToken cancellationToken = default);
}
