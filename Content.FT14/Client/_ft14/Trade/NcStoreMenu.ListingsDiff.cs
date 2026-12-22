using Content.Shared._ft14.Trade;


namespace Content.Client._ft14.Trade;


public sealed partial class NcStoreMenu
{
    private void RefreshListingsDynamicOnly()
    {
        if (_disposed)
            return;

        BuyView.UpdateDynamicOnly(GetBalanceForCurrency);
        SellView.UpdateDynamicOnly(static _ => int.MaxValue);
    }
}
