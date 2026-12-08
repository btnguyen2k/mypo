using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MyPo.Blazor.App.Shared;
using MyPo.Blazor.Portfolio.App.Shared;
using MyPo.Portfolio.Shared.Api;
using MyPo.Portfolio.Shared.Models;
using MyPo.Portfolio.Shared.Utils;

namespace MyPo.Blazor.Portfolio.App.Pages.PortfolioDetails;

public partial class CPortfolioTxBuysSells : CBase
{
    [Parameter]
    public IEnumerable<TxBuySellResp>? Transactions { get; set; }
    private Dictionary<string, TxBuySellResp> TransactionsMap => Transactions?.ToDictionary(t => t.Id, t => t) ?? [];
    private Dictionary<string, TxBuySellResp> SelectedTransactionsMap { get; set; } = [];

    [Parameter]
    public IEnumerable<MarketDefResp>? Markets { get; set; }
    private IEnumerable<MarketDefResp> BuySellMarkets => Markets?.Where(m => !m.Code.StartsWith("*")) ?? [];
    private MarketDefResp? Market => BuySellMarkets.FirstOrDefault(m => m.Id == Tx.MarketId);

    [Parameter]
    public PortfolioResp? Portfolio { get; set; }

    private CreateOrUpdateTxBuySellReq Tx = default!;
    private string TxTime { get; set; } = string.Empty;
    private string TxId { get; set; } = string.Empty;

    [Inject]
    private ILogger<CPortfolioTxBuysSells> Logger { get; set; } = default!;

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        if (firstRender && Transactions is not null && Markets is not null && Portfolio is not null)
        {
            var jsDatetimePicker = await PortfolioUtils.LoadJSDatetimePicker(JS);
            _ = Task.Run(async() => {
                await Task.Delay(2000); // wait for a few seconds to ensure the datetime picker is loaded
                await jsDatetimePicker.InvokeVoidAsync("InitDatetimePickers");
            });

            var jsDatatable = await PortfolioUtils.LoadJSDatatable(JS);
            _ = Task.Run(async() => {
                await Task.Delay(2000); // wait for a few seconds to ensure the datatable is loaded
                await jsDatatable.InvokeVoidAsync("MakeDatatable", "#tblTxBuysSells");
            });
        }
    }

    private bool ValidateTx(CModal? activeForm = null)
    {
        // validate transaction type
        Tx.Type = Tx.Type.ToUpper().Trim();
        if (!Tx.IsSettled && !TxBuySellEntity.TxTypes.Contains(Tx.Type))
        {
            var (alertType, alertMsg) = ("danger", $"Transaction type must be one of {string.Join(", ", TxBuySellEntity.TxTypes)}, currently '{Tx.Type}'.");
            if (activeForm != null)
                activeForm.ShowAlert(alertType, alertMsg);
            else
                ShowAlert(alertType, alertMsg);
            return false;
        }

        // validate time
        var parsedDatetime = FormatUtils.ParseDateTimeOffsetFromDateTimePicker(TxTime.Trim());
        if (parsedDatetime == null)
        {
            var (alertType, alertMsg) = ("danger", $"Invalid transaction time format: {TxTime}");
            if (activeForm != null)
                activeForm.ShowAlert(alertType, alertMsg);
            else
                ShowAlert(alertType, alertMsg);
            return false;
        }
        Tx.Time = parsedDatetime.Value;

        // validate item, must not be empty
        Tx.ItemType = Tx.ItemType.ToUpper().Trim();
        if (!Tx.IsSettled && string.IsNullOrEmpty(Tx.ItemType))
        {
            var (alertType, alertMsg) = ("danger", "Item type must not be empty.");
            if (activeForm != null)
                activeForm.ShowAlert(alertType, alertMsg);
            else
                ShowAlert(alertType, alertMsg);
            return false;
        }

        // validate item code, must not be empty
        Tx.ItemCode = Tx.ItemCode.ToUpper().Trim();
        if (!Tx.IsSettled && string.IsNullOrEmpty(Tx.ItemCode))
        {
            var (alertType, alertMsg) = ("danger", "Item code must not be empty.");
            if (activeForm != null)
                activeForm.ShowAlert(alertType, alertMsg);
            else
                ShowAlert(alertType, alertMsg);
            return false;
        }

        // validate price, must be non-negative
        if (!Tx.IsSettled && Tx.Price < 0.00m)
        {
            var (alertType, alertMsg) = ("danger", "Price must be a non-negative value.");
            if (activeForm != null)
                activeForm.ShowAlert(alertType, alertMsg);
            else
                ShowAlert(alertType, alertMsg);
            return false;
        }

        // validate quantity, must be positive
        if (!Tx.IsSettled && Tx.Quantity <= 0)
        {
            var (alertType, alertMsg) = ("danger", "Quantity must be a positive value.");
            if (activeForm != null)
                activeForm.ShowAlert(alertType, alertMsg);
            else
                ShowAlert(alertType, alertMsg);
            return false;
        }

        return true;
    }

    private readonly Regex regexpBuy = MyRegexBuy();
    private readonly Regex regexpDR = MyRegexDR();
    private readonly Regex regexpSell = MyRegexSell();

    private void AutoGenTxNotes()
    {
        var itemCode = Tx.ItemCode.Trim().ToUpper();
        var noteBuy = $"Bought {Tx.Quantity} {itemCode} share(s) @ {Tx.Price}.";
        var noteDR = $"DR {Tx.Quantity} {itemCode} share(s) @ {Tx.Price} each.";
        var noteSell = $"Sold {Tx.Quantity} {itemCode} share(s) @ {Tx.Price}.";

        var txNotes = Tx.Notes?.Trim() ?? string.Empty;
        Tx.Notes = txNotes;

        if (TxBuySellEntity.TxTypes.Contains(Tx.Type) && Tx.ItemType == TxBuySellEntity.ITEM_TYPE_STOCK && !string.IsNullOrWhiteSpace(Tx.ItemCode))
        {
            if (string.IsNullOrWhiteSpace(txNotes) || regexpBuy.IsMatch(txNotes) || regexpDR.IsMatch(txNotes) || regexpSell.IsMatch(txNotes))
            {
                Tx.Notes = Tx.Type == TxBuySellEntity.TX_TYPE_BUY ? noteBuy : (Tx.Type == TxBuySellEntity.TX_TYPE_DR ? noteDR : noteSell);
            }
        }
    }

    private void TxCheckboxClicked(string txid)
    {
        if (!SelectedTransactionsMap.Remove(txid))
        {
            TxBuySellResp? tx = TransactionsMap.TryGetValue(txid, out var t) ? t : null;
            if (tx != null)
            {
                SelectedTransactionsMap[txid] = tx.Value;
            }
        }
    }

    [GeneratedRegex("Bought \\d+(.\\d+)? \\w+ share\\(s\\) @ \\d+(.\\d+)?\\.")]
    private static partial Regex MyRegexBuy();

    [GeneratedRegex("DR \\d+(.\\d+)? \\w+ share\\(s\\) @ \\d+(.\\d+)?\\.")]
    private static partial Regex MyRegexDR();

    [GeneratedRegex("Sold \\d+(.\\d+)? \\w+ share\\(s\\) @ \\d+(.\\d+)?\\.")]
    private static partial Regex MyRegexSell();
}
