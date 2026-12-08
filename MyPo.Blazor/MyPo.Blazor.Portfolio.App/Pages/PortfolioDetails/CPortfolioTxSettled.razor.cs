using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MyPo.Blazor.App.Shared;
using MyPo.Blazor.Portfolio.App.Shared;
using MyPo.Portfolio.Shared.Api;
using MyPo.Portfolio.Shared.Models;
using MyPo.Portfolio.Shared.Utils;

namespace MyPo.Blazor.Portfolio.App.Pages.PortfolioDetails;

public partial class CPortfolioTxSettled : CBase
{
    [Parameter]
    public PortfolioResp? Portfolio { get; set; }

    [Parameter]
    public IEnumerable<TxSettlementResp>? TxSettlements { get; set; }
    private Dictionary<string, TxSettlementResp> TxSettlementsMap => TxSettlements?.ToDictionary(r => r.Id, r => r) ?? [];

    [Parameter]
    public IEnumerable<MarketDefResp>? Markets { get; set; }
    private IEnumerable<MarketDefResp> AdaptiveMarkets => Markets?.Where(m =>
    {
        return Tx.TxType switch
        {
            TxSettlementEntity.TX_TYPE_CASHIN
                or TxSettlementEntity.TX_TYPE_CASHOUT => m.Code.StartsWith('*'),
            TxSettlementEntity.TX_TYPE_INTEREST => m.Code.StartsWith('*'),
            TxSettlementEntity.TX_TYPE_DISTRIBUTION
                or TxSettlementEntity.TX_TYPE_DIVIDEND => !m.Code.StartsWith('*'),
            TxSettlementEntity.TX_TYPE_BUY
                or TxSettlementEntity.TX_TYPE_DR
                or TxSettlementEntity.TX_TYPE_SELL => !m.Code.StartsWith('*'),
            _ => true,
        };
    }) ?? [];

    private CreateOrUpdateTxSettlementReq Tx = default!;
    private string TxTime { get; set; } = string.Empty;
    private string TxId { get; set; } = string.Empty;

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        if (firstRender && TxSettlements is not null && Markets is not null && Portfolio is not null)
        {
            var jsDatetimePicker = await PortfolioUtils.LoadJSDatetimePicker(JS);
            _ = Task.Run(async() => {
                await Task.Delay(2000); // wait for a few seconds to ensure the datetime picker is loaded
                await jsDatetimePicker.InvokeVoidAsync("InitDatetimePickers");
            });

            var jsDatatable = await PortfolioUtils.LoadJSDatatable(JS);
            _ = Task.Run(async() => {
                await Task.Delay(2000); // wait for a few seconds to ensure the datatable is loaded
                await jsDatatable.InvokeVoidAsync("MakeDatatable", "#tblTxSettlements");
            });
        }
    }

    private void AutoGenTxNotes()
    {
        if (TxSettlementEntity.TxTypes.Contains(Tx.TxType) && Tx.TxValue > 0)
        {
            var noteCashIn = $"Topup to account";
            var noteCashOut = $"WIthdraw from account";
            var noteDiv = $"Dividend from {Tx.RefItemCode?.ToUpper()}";
            var noteDist = $"Distribution from {Tx.RefItemCode?.ToUpper()}";
            var allNotes = new string[]{noteCashIn, noteCashOut, noteDist, noteDiv};
            var txDesc = Tx.TxDesc?.Trim() ?? string.Empty;

            Tx.TxDesc = Tx.TxType switch
            {
                TxSettlementEntity.TX_TYPE_CASHIN
                    => !(string.IsNullOrEmpty(txDesc) || allNotes.Contains(txDesc)) ? txDesc : noteCashIn,
                TxSettlementEntity.TX_TYPE_CASHOUT
                    => !(string.IsNullOrEmpty(txDesc) || allNotes.Contains(txDesc)) ? txDesc : noteCashOut,
                TxSettlementEntity.TX_TYPE_DISTRIBUTION
                    => !(string.IsNullOrEmpty(txDesc) || allNotes.Contains(txDesc)) ? txDesc : noteDist,
                TxSettlementEntity.TX_TYPE_DIVIDEND
                    => !(string.IsNullOrEmpty(txDesc) || allNotes.Contains(txDesc)) ? txDesc : noteDiv,
                _ => txDesc,
            };
        }
    }

    private bool ValidateTx(CModal? activeForm = null)
    {
        // validate transaction type
        Tx.TxType = Tx.TxType.ToUpper().Trim();
        if (!TxSettlementEntity.TxTypes.Contains(Tx.TxType))
        {
            var (alertType, alertMsg) = ("danger", $"Transaction type must be one of {string.Join(", ", TxSettlementEntity.TxTypes)}, currently '{Tx.TxType}'.");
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
        Tx.TxTime = parsedDatetime.Value;

        // validate value, must be positive
        if (Tx.TxValue <= 0.00m)
        {
            var (alertType, alertMsg) = ("danger", "Transaction value must be a positive value.");
            if (activeForm != null)
                activeForm.ShowAlert(alertType, alertMsg);
            else
                ShowAlert(alertType, alertMsg);
            return false;
        }

        return true;
    }

    private static CreateOrUpdateTxSettlementReq NewTxSettlementReqFrom(TxSettlementResp rec)
    {
        return new CreateOrUpdateTxSettlementReq()
        {
            Id = rec.Id,
            Status = rec.Status,
            PortfolioId = rec.PortfolioId,
            TxType = rec.TxType,
            TxTime = rec.TxTime,
            TxValue = rec.TxValue,
            RefTxId = rec.RefTxId,
            RefItemType = rec.RefItemType,
            RefItemCode = rec.RefItemCode,
            RefMarketId = rec.RefMarketId,
            TxDesc = rec.TxDesc,
        };
    }
}
