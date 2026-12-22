using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.TreeOfLife;

[Serializable, NetSerializable]
public enum TreeOfLifeRite : byte
{
    None,
    Returning,
    Hearth,
    GreenHand,
}

[Serializable, NetSerializable]
public enum TreeOfLifeRitesUiKey : byte
{
    Key,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TreeOfLifeRitesComponent : Component
{
    [DataField, AutoNetworkedField]
    public TreeOfLifeRite ActiveRite;

    [DataField]
    public TimeSpan ChangeCooldown = TimeSpan.FromMinutes(20);

    [DataField, AutoNetworkedField]
    public TimeSpan? NextChangeAt;

    [DataField]
    public HashSet<string> ShamanJobs = new() { "TribalShaman", "TribalGreatShaman" }; // #Cythisiax Changed - the Great Shaman can lead the tree rites too

    // #Cythisiax Added - Green Hand rite. Crops this close to the tree grow faster and stay cleaner
    [DataField]
    public float GreenHandRange = 40f;

    // #Cythisiax Added - how much of a crop's growth cycle the tree skips every pulse while Green Hand is up
    [DataField]
    public float GreenHandCycleSkip = 0.5f;

    [DataField]
    public TimeSpan GreenHandPulse = TimeSpan.FromSeconds(5);

    [ViewVariables]
    public TimeSpan NextGreenHandPulse;

    // #Cythisiax Added - tribe laws carved into the tree. Only these jobs (and the tree spirit) can write them
    [DataField]
    public HashSet<string> LawWriterJobs = new() { "TribalGreatShaman" };

    [DataField]
    public List<string> Laws = new();

    [DataField]
    public int MaxLaws = 12;

    [DataField]
    public int MaxLawLength = 240;

    // #Cythisiax Added - hunt favour. Good hunts please the tree and it slowly fades back to nothing
    [ViewVariables(VVAccess.ReadWrite)]
    public float HuntFavour;

    // #Cythisiax Added - favour a normal hunt gives
    [DataField]
    public float HuntFavourGain = 1f;

    // #Cythisiax Added - favour a legendary hunt gives
    [DataField]
    public float LegendaryFavourGain = 3f;

    // #Cythisiax Added - favour can never go above this so it can't snowball
    [DataField]
    public float MaxHuntFavour = 6f;

    // #Cythisiax Added - favour lost every minute, 0.2 means a full bar is gone in about 30 minutes
    [DataField]
    public float HuntFavourFadePerMinute = 0.2f;

    // #Cythisiax Added - extra Green Hand cycle skip for every point of favour
    [DataField]
    public float GreenHandSkipPerFavour = 0.05f;

    // #Cythisiax Added - Green Hand can never skip more than this much of a cycle
    [DataField]
    public float GreenHandMaxSkip = 0.85f;

    // #Cythisiax Added - extra law slots earned from legendary kills
    [DataField]
    public int BonusLawSlots;

    // #Cythisiax Added - the most extra law slots the hunts can ever open
    [DataField]
    public int MaxBonusLawSlots = 3;
}
