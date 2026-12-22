namespace Content.Shared._ft14.Trade;

public sealed class NcStoreListingDef
{
    public string Id = string.Empty;

    public PrototypeMatchMode MatchMode = PrototypeMatchMode.Exact;
    public StoreMode Mode = StoreMode.Buy;

    public string ProductEntity = string.Empty;

    public Dictionary<string, int> Cost { get; set; } = new();

    public List<string> Categories { get; set; } = new();

    public List<ListingConditionPrototype> Conditions { get; set; } = new();

    public int UnitsPerPurchase { get; set; } = 1;

    public int RemainingCount { get; set; } = -1;

    // #Cythisiax Added - the stock this entry started with, so a restock vendor knows when it's full
    public int MaxCount { get; set; } = -1;
}
