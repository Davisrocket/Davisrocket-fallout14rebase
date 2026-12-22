using Content.Server._ft14.Trade.RestockVendor;
using Content.Shared._ft14.Trade;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;

namespace Content.Server._ft14.Trade;

// #Cythisiax Added - restock vendor rules for the caravan store, used by the Followers med vendor
public sealed partial class NcStoreLogicSystem
{
    [Dependency] private SharedMindSystem _restockMinds = default!;
    [Dependency] private SharedJobSystem _restockJobs = default!;

    /// <summary>
    /// Finds the buy entry that a sold item refills, if this store restocks
    /// </summary>
    private NcStoreListingDef? GetRestockTarget(NcStoreComponent store, NcStoreListingDef sellListing)
    {
        foreach (var listing in store.Listings)
        {
            if (listing.Mode == StoreMode.Buy &&
                listing.MaxCount > 0 &&
                listing.ProductEntity == sellListing.ProductEntity)
                return listing;
        }

        return null;
    }

    /// <summary>
    /// How many single items the vendor will still take back for this entry before it's full
    /// </summary>
    private int GetRestockRoomUnits(NcStoreComponent store, NcStoreListingDef sellListing)
    {
        if (GetRestockTarget(store, sellListing) is not { } target)
            return 0;

        var missing = target.MaxCount - Math.Max(0, target.RemainingCount);
        if (missing <= 0)
            return 0;

        return missing * Math.Max(1, target.UnitsPerPurchase);
    }

    // #Cythisiax Added - lets the store window tell the player when a restock vendor is already full of what they tried to sell
    public bool IsRestockVendorFull(EntityUid machine, NcStoreComponent store, string listingId)
    {
        if (!HasComp<MisfitsRestockVendorComponent>(machine))
            return false;

        if (!store.ListingIndex.TryGetValue(NcStoreComponent.MakeListingKey(StoreMode.Sell, listingId), out var listing))
            return false;

        return GetRestockRoomUnits(store, listing) <= 0;
    }

    /// <summary>
    /// Puts sold items back into the buy stock, never past where it started
    /// </summary>
    private void ApplyRestock(NcStoreComponent store, NcStoreListingDef sellListing, int unitsSold)
    {
        if (GetRestockTarget(store, sellListing) is not { } target)
            return;

        var purchases = unitsSold / Math.Max(1, target.UnitsPerPurchase);
        if (purchases <= 0)
            return;

        target.RemainingCount = Math.Min(target.MaxCount, Math.Max(0, target.RemainingCount) + purchases);
    }

    /// <summary>
    /// False for people in the vendor's no pay department, so restocking it doesn't earn them caps
    /// </summary>
    private bool ShouldPayRestockSeller(MisfitsRestockVendorComponent vendor, EntityUid user)
    {
        return !IsInNoPayDepartment(vendor, user);
    }

    /// <summary>
    /// True when this machine is a restock vendor and the person works for the faction that runs it.
    /// Goes by their job, not their ID, so taking the ID off doesn't get around it
    /// </summary>
    private bool IsRestockVendorStaff(EntityUid machine, EntityUid user)
    {
        return TryComp<MisfitsRestockVendorComponent>(machine, out var vendor) && IsInNoPayDepartment(vendor, user);
    }

    private bool IsInNoPayDepartment(MisfitsRestockVendorComponent vendor, EntityUid user)
    {
        if (vendor.NoPayDepartment is not { } departmentId)
            return false;

        if (!_restockMinds.TryGetMind(user, out var mindId, out _) ||
            !_restockJobs.MindTryGetJob(mindId, out var job))
            return false;

        if (!_protos.TryIndex<DepartmentPrototype>(departmentId, out var department))
            return false;

        return department.Roles.Contains(job.ID);
    }
}
