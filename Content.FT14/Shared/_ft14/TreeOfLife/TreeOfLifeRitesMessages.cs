using Robust.Shared.Serialization;

namespace Content.Shared._ft14.TreeOfLife;

[Serializable, NetSerializable]
public sealed class TreeOfLifeRitesState : BoundUserInterfaceState
{
    public readonly TreeOfLifeRite ActiveRite;
    public readonly int SecondsUntilChange;
    public readonly bool CanSelect;

    // #Cythisiax Added - offering request info, the tribe laws and who's allowed to touch them
    public readonly string OfferingText;
    public readonly int OfferingGiven;
    public readonly int OfferingNeeded;
    public readonly int SecondsUntilOffering;
    public readonly bool CanAskOffering;
    public readonly List<string> Laws;
    public readonly bool CanWriteLaws;

    // #Cythisiax Added - how pleased the tree is with recent hunts, rounded for the window
    public int HuntFavour;
    public int MaxHuntFavour;

    public TreeOfLifeRitesState(
        TreeOfLifeRite activeRite,
        int secondsUntilChange,
        bool canSelect,
        string offeringText,
        int offeringGiven,
        int offeringNeeded,
        int secondsUntilOffering,
        bool canAskOffering,
        List<string> laws,
        bool canWriteLaws)
    {
        ActiveRite = activeRite;
        SecondsUntilChange = secondsUntilChange;
        CanSelect = canSelect;
        OfferingText = offeringText;
        OfferingGiven = offeringGiven;
        OfferingNeeded = offeringNeeded;
        SecondsUntilOffering = secondsUntilOffering;
        CanAskOffering = canAskOffering;
        Laws = laws;
        CanWriteLaws = canWriteLaws;
    }
}

[Serializable, NetSerializable]
public sealed class TreeOfLifeSelectRiteMessage : BoundUserInterfaceMessage
{
    public readonly TreeOfLifeRite Rite;

    public TreeOfLifeSelectRiteMessage(TreeOfLifeRite rite)
    {
        Rite = rite;
    }
}

// #Cythisiax Added - a Shaman asks the tree what it wants as an offering
[Serializable, NetSerializable]
public sealed class TreeOfLifeAskOfferingMessage : BoundUserInterfaceMessage;

// #Cythisiax Added - a Great Shaman carves a new law into the tree
[Serializable, NetSerializable]
public sealed class TreeOfLifeAddLawMessage : BoundUserInterfaceMessage
{
    public readonly string Text;

    public TreeOfLifeAddLawMessage(string text)
    {
        Text = text;
    }
}

// #Cythisiax Added - a Great Shaman scrapes a law off the tree
[Serializable, NetSerializable]
public sealed class TreeOfLifeRemoveLawMessage : BoundUserInterfaceMessage
{
    public readonly int Index;

    public TreeOfLifeRemoveLawMessage(int index)
    {
        Index = index;
    }
}
