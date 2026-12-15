using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MyPo.Blazor.App.Shared;
using MyPo.Blazor.Portfolio.App.Shared;
using MyPo.Portfolio.Shared.Api;
using MyPo.Portfolio.Shared.Models;
using MyPo.Portfolio.Shared.Utils;

namespace MyPo.Blazor.Portfolio.App.Pages.PortfolioDetails;

public partial class CPortfolioCorpActions : CBase
{
    [Parameter]
    public IEnumerable<CorpActionResp>? CorpActions { get; set; }

    [Parameter]
    public IEnumerable<MarketDefResp>? Markets { get; set; }

    [Parameter]
    public PortfolioResp? Portfolio { get; set; }

    private IEnumerable<MarketDefResp> ActionMarkets => Markets?.Where(m => !m.Code.StartsWith("*")) ?? [];
    private MarketDefResp? Market => ActionMarkets.FirstOrDefault(m => m.Id == Action.MarketId);
    private bool IsPortfolioOwner => Portfolio is not null && CurrentUser is not null
        && string.Equals(Portfolio.OwnerUserId, CurrentUser?.Id, StringComparison.OrdinalIgnoreCase);
    private HashSet<string> SelectedActionIds { get; } = [];
    private bool IsBusy { get; set; }

    private CreateOrUpdateCorpActionReq Action = new()
    {
        PortfolioId = string.Empty,
        ActionType = CorpActionEntity.ACTION_TYPE_SPLIT,
        MarketId = string.Empty,
        ItemType = TxBuySellEntity.ITEM_TYPE_STOCK,
        ItemCode = string.Empty,
    };
    private string ActionTime { get; set; } = string.Empty;
    private string GeneratedNotes { get; set; } = string.Empty;
    private CModal ModalDialogEditAction { get; set; } = default!;
    private CModal ModalDialogDeleteAction { get; set; } = default!;
    private CModal ModalDialogSettleActions { get; set; } = default!;

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        if (firstRender && CorpActions is not null && Markets is not null && Portfolio is not null)
        {
            // Existing transaction tabs initialize datetime pickers page-wide.
            var jsDatatable = await PortfolioUtils.LoadJSDatatable(JS);
            await Task.Delay(2000);
            await jsDatatable.InvokeVoidAsync("MakeDatatable", "#tblCorpActions");
        }
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        var unsettledIds = (CorpActions ?? []).Where(a => !a.IsSettled).Select(a => a.Id).ToHashSet();
        SelectedActionIds.IntersectWith(unsettledIds);
    }

    private bool CheckPortfolioOwner(CModal? dialog = null)
    {
        if (IsPortfolioOwner)
        {
            return true;
        }
        const string message = "You do not have permission to manage corporate actions in this portfolio.";
        if (dialog is null)
        {
            ShowAlert("danger", message);
        }
        else
        {
            dialog.ShowAlert("danger", message);
        }
        return false;
    }

    private static CreateOrUpdateCorpActionReq NewActionReqFrom(CorpActionResp action)
    {
        return new CreateOrUpdateCorpActionReq
        {
            Id = action.Id,
            PortfolioId = action.PortfolioId,
            ActionType = action.ActionType,
            ActionTime = action.ActionTime,
            MarketId = action.MarketId,
            ItemType = action.ItemType,
            ItemCode = action.ItemCode,
            ItemQuantityBefore = action.ItemQuantityBefore,
            ItemQuantityAfter = action.ItemQuantityAfter,
            ItemPrice = action.ItemPrice,
            Notes = action.Notes,
            IsSettled = action.IsSettled,
        };
    }

    private void PrepareAction(CorpActionResp action)
    {
        Action = NewActionReqFrom(action);
        ActionTime = Action.ActionTime.ToString(FormatUtils.DEFAULT_DATETIME_PICKER_FORMAT, CultureInfo.InvariantCulture);
        GeneratedNotes = GenerateActionNotes();
        CloseAlert();
    }

    private void BtnClickAddAction()
    {
        if (IsBusy || !CheckPortfolioOwner())
        {
            return;
        }
        var defaultMarketId = Portfolio?.Metadata?.DefaultMarketId ?? string.Empty;
        Action = new CreateOrUpdateCorpActionReq
        {
            PortfolioId = Portfolio!.Id,
            ActionType = CorpActionEntity.ACTION_TYPE_SPLIT,
            ActionTime = DateTimeOffset.Now,
            MarketId = ActionMarkets.Any(m => m.Id == defaultMarketId) ? defaultMarketId : string.Empty,
            ItemType = TxBuySellEntity.ITEM_TYPE_STOCK,
            ItemCode = string.Empty,
        };
        ActionTime = Action.ActionTime.ToString(FormatUtils.DEFAULT_DATETIME_PICKER_FORMAT, CultureInfo.InvariantCulture);
        GeneratedNotes = string.Empty;
        CloseAlert();
        ModalDialogEditAction.CloseAlert();
        ModalDialogEditAction.Open();
    }

    private void BtnClickUpdateAction(CorpActionResp action)
    {
        if (IsBusy || !CheckPortfolioOwner())
        {
            return;
        }
        PrepareAction(action);
        ModalDialogEditAction.CloseAlert();
        ModalDialogEditAction.Open();
    }

    private void BtnClickEditActionClose()
    {
        ModalDialogEditAction.Close();
        ModalDialogEditAction.CloseAlert();
    }

    private string? ValidateAction()
    {
        if (Action.IsSettled)
        {
            return null;
        }
        Action.ActionType = (Action.ActionType ?? string.Empty).Trim().ToUpperInvariant();
        Action.ItemType = (Action.ItemType ?? string.Empty).Trim().ToUpperInvariant();
        Action.ItemCode = (Action.ItemCode ?? string.Empty).Trim().ToUpperInvariant();
        Action.MarketId = (Action.MarketId ?? string.Empty).Trim().ToUpperInvariant();

        if (!CorpActionEntity.ActionTypes.Contains(Action.ActionType))
        {
            return $"Action type must be one of {string.Join(", ", CorpActionEntity.ActionTypes)}.";
        }
        var parsedTime = FormatUtils.ParseDateTimeOffsetFromDateTimePicker(ActionTime.Trim());
        if (parsedTime is null)
        {
            return $"Invalid corporate action time format: {ActionTime}";
        }
        Action.ActionTime = parsedTime.Value;
        if (string.IsNullOrEmpty(Action.ItemType))
        {
            return "Item type must not be empty.";
        }
        if (string.IsNullOrEmpty(Action.ItemCode))
        {
            return "Item code must not be empty.";
        }
        if (!string.IsNullOrEmpty(Action.MarketId) && !ActionMarkets.Any(m => m.Id.Equals(Action.MarketId, StringComparison.OrdinalIgnoreCase)))
        {
            return $"Market '{Action.MarketId}' is not recognized.";
        }
        if (Action.ItemQuantityBefore is not > 0 || Action.ItemQuantityAfter is not > 0)
        {
            return "Quantities before and after the action must be positive values.";
        }
        if (Action.ItemPrice < 0)
        {
            return "Price must be a non-negative value.";
        }
        return null;
    }

    private string GenerateActionNotes()
    {
        var verb = Action.ActionType == CorpActionEntity.ACTION_TYPE_CONSOLIDATE ? "Consolidated" : "Split";
        return $"{verb} {Action.ItemCode.Trim().ToUpperInvariant()} holdings from {Action.ItemQuantityBefore} to {Action.ItemQuantityAfter} share(s).";
    }

    private void AutoGenActionNotes()
    {
        if (Action.IsSettled || string.IsNullOrWhiteSpace(Action.ItemCode)
            || Action.ItemQuantityBefore is not > 0 || Action.ItemQuantityAfter is not > 0)
        {
            return;
        }
        var notes = GenerateActionNotes();
        if (string.IsNullOrWhiteSpace(Action.Notes) || Action.Notes.Trim() == GeneratedNotes)
        {
            Action.Notes = notes;
        }
        GeneratedNotes = notes;
    }

    private async Task SaveActionAsync(bool settle)
    {
        if (IsBusy || !CheckPortfolioOwner(ModalDialogEditAction))
        {
            return;
        }
        var isUpdate = !string.IsNullOrEmpty(Action.Id);
        if (settle && (!isUpdate || Action.IsSettled))
        {
            ModalDialogEditAction.ShowAlert("warning", "Only existing, unsettled corporate actions can be settled.");
            return;
        }
        var error = ValidateAction();
        if (error is not null)
        {
            ModalDialogEditAction.ShowAlert("danger", error);
            return;
        }

        IsBusy = true;
        try
        {
            Action.PortfolioId = Portfolio!.Id;
            ModalDialogEditAction.ShowAlert("info", settle ? "Settling corporate action..." : "Saving corporate action...");
            var apiClient = ServiceProvider.GetRequiredService<IPortfolioApiClient>();
            var authToken = await GetAuthTokenAsync();
            var response = settle
                ? await apiClient.SettleMyPortfolioCorpActionAsync(Action, authToken, ApiBaseUrl)
                : isUpdate
                    ? await apiClient.UpdateMyPortfolioCorpActionAsync(Action, authToken, ApiBaseUrl)
                    : await apiClient.CreateMyPortfolioCorpActionAsync(Action, authToken, ApiBaseUrl);
            if (!response.IsSuccess)
            {
                ModalDialogEditAction.ShowAlert("danger", response.Message ?? "Failed to save corporate action.");
                return;
            }
            var operation = settle ? "settled" : isUpdate ? "updated" : "added";
            await RefreshPortfolioAsync(ModalDialogEditAction, $"Corporate action '{response.Data.Id}' {operation} successfully.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void BtnClickDeleteAction(CorpActionResp action)
    {
        if (IsBusy || !CheckPortfolioOwner())
        {
            return;
        }
        if (action.IsSettled)
        {
            ShowAlert("warning", "A settled corporate action cannot be deleted.");
            return;
        }
        PrepareAction(action);
        ModalDialogDeleteAction.CloseAlert();
        ModalDialogDeleteAction.Open();
    }

    private void BtnClickDeleteActionClose()
    {
        ModalDialogDeleteAction.Close();
        ModalDialogDeleteAction.CloseAlert();
    }

    private async Task BtnClickDeleteActionConfirm()
    {
        if (IsBusy || !CheckPortfolioOwner(ModalDialogDeleteAction))
        {
            return;
        }
        if (Action.IsSettled || string.IsNullOrEmpty(Action.Id))
        {
            ModalDialogDeleteAction.ShowAlert("warning", "Only existing, unsettled corporate actions can be deleted.");
            return;
        }
        IsBusy = true;
        try
        {
            ModalDialogDeleteAction.ShowAlert("info", "Deleting corporate action...");
            var apiClient = ServiceProvider.GetRequiredService<IPortfolioApiClient>();
            var response = await apiClient.DeleteMyPortfolioCorpActionAsync(Portfolio!.Id, Action.Id, await GetAuthTokenAsync(), ApiBaseUrl);
            if (!response.IsSuccess)
            {
                ModalDialogDeleteAction.ShowAlert("danger", response.Message ?? "Failed to delete corporate action.");
                return;
            }
            await RefreshPortfolioAsync(ModalDialogDeleteAction, $"Corporate action '{Action.Id}' deleted successfully.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ToggleActionSelection(string actionId)
    {
        if (!IsPortfolioOwner || IsBusy)
        {
            return;
        }
        if (!SelectedActionIds.Remove(actionId))
        {
            SelectedActionIds.Add(actionId);
        }
    }

    private void BtnClickSettleActions()
    {
        if (IsBusy || !CheckPortfolioOwner())
        {
            return;
        }
        ModalDialogSettleActions.CloseAlert();
        ModalDialogSettleActions.Open();
        ModalDialogSettleActions.ShowAlert("info", $"{SelectedActionIds.Count} corporate action(s) selected for settlement.");
    }

    private void BtnClickSettleActionsClose()
    {
        ModalDialogSettleActions.Close();
        ModalDialogSettleActions.CloseAlert();
    }

    private async Task BtnClickSettleActionsConfirm()
    {
        if (IsBusy || !CheckPortfolioOwner(ModalDialogSettleActions))
        {
            return;
        }
        var actions = (CorpActions ?? [])
            .Where(a => !a.IsSettled && SelectedActionIds.Contains(a.Id))
            .OrderBy(a => a.ActionTime)
            .ToList();
        if (actions.Count == 0)
        {
            ModalDialogSettleActions.ShowAlert("warning", "No corporate actions selected for settlement.");
            return;
        }

        IsBusy = true;
        try
        {
            var apiClient = ServiceProvider.GetRequiredService<IPortfolioApiClient>();
            var numDone = 0;
            foreach (var action in actions)
            {
                ModalDialogSettleActions.ShowAlert("info", $"Settling corporate action '{action.Id}'...");
                var response = await apiClient.SettleMyPortfolioCorpActionAsync(NewActionReqFrom(action), await GetAuthTokenAsync(), ApiBaseUrl);
                if (!response.IsSuccess)
                {
                    var message = $"Failed to settle corporate action '{action.Id}': {response.Message ?? "Unknown error"}";
                    if (numDone == 0)
                    {
                        ModalDialogSettleActions.ShowAlert("danger", message);
                        return;
                    }
                    await RefreshPortfolioAsync(ModalDialogSettleActions,
                        $"{numDone} out of {actions.Count} corporate action(s) settled. {message}", "warning");
                    return;
                }
                SelectedActionIds.Remove(action.Id);
                numDone++;
            }
            await RefreshPortfolioAsync(ModalDialogSettleActions, $"All {numDone} selected corporate action(s) settled successfully.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RefreshPortfolioAsync(CModal dialog, string message, string alertType = "success")
    {
        dialog.ShowAlert(alertType, $"{message} Navigating to portfolio page...");
        await Task.Delay(PortfolioUIGlobals.AFTER_ACTION_DELAY_MS);
        dialog.Close();
        var nextUrl = QueryHelpers.AddQueryString(
            PortfolioUIGlobals.ROUTE_PORTFOLIO_MY_PORTFOLIO_DETAILS.Replace("{PortfolioId}", Portfolio!.Id, StringComparison.OrdinalIgnoreCase),
            new Dictionary<string, string?>
            {
                [BasePage.QUERY_PARM_REFRESH] = "true",
                [BasePage.QUERY_PARM_ALERT_MESSAGE] = message,
                [BasePage.QUERY_PARM_ALERT_TYPE] = alertType,
            });
        NavigationManager.NavigateTo(nextUrl);
    }
}
