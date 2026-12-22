using Robust.Shared.Prototypes;

namespace Content.Server._ft14.TreeOfLife;

/// <summary>
///     #Cythisiax Added - lets a Shaman ask the Tree of Life for an offering. The tribe brings the items to
///     the roots and the tree pays them back with healing roots, toxin, seeds and the like.
/// </summary>
[RegisterComponent]
public sealed partial class TreeOfLifeOfferingsComponent : Component
{
    // Everything the tree might ask for. One gets picked at random each time
    [DataField]
    public List<TreeOfLifeOfferingRequest> Requests = new();

    // How long the tree rests after an offering is finished or runs out
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromMinutes(10);

    // How long the tribe has to bring everything in
    [DataField]
    public TimeSpan TimeLimit = TimeSpan.FromMinutes(40);

    [ViewVariables]
    public int ActiveRequest = -1;

    [ViewVariables]
    public int Given;

    [ViewVariables]
    public TimeSpan NextRequestAt;

    [ViewVariables]
    public TimeSpan ExpiresAt;
}

[DataDefinition]
public sealed partial class TreeOfLifeOfferingRequest
{
    // Locale key for what the tree says it wants, like "three gecko hides"
    [DataField(required: true)]
    public string Name = string.Empty;

    // Entity ids, parent ids or stack type ids that count toward this request
    [DataField(required: true)]
    public List<string> Accepts = new();

    [DataField]
    public int Count = 1;

    // Spawned at the roots once the request is met. List an id twice to get two
    [DataField(required: true)]
    public List<EntProtoId> Rewards = new();
}
