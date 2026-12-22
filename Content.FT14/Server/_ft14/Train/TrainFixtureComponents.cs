// #Cythisiax Added - The things on board the train people can use. The horn cord, schedule board, ticket machine, fare doors and conductor console.
using Content.Shared.Access;
using Content.Shared.Roles;
using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Train;

/// <summary>
/// A cord on the train wall. Pull it and the train's horn goes off, with a short wait before it works again.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TrainHornCordComponent : Component
{
    /// <summary>
    /// How long before the cord can be pulled again.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(8);

    [ViewVariables, AutoPausedField]
    public TimeSpan NextPull;
}

/// <summary>
/// A board that tells anyone looking at it where the train is, where it's going and how long until it leaves.
/// Works on the train or anywhere else, off the train it reads the first train it finds.
/// </summary>
[RegisterComponent]
public sealed partial class TrainScheduleBoardComponent : Component;

/// <summary>
/// A train ticket. Unpunched it's good for any trip. The first fare door it gets you through punches it
/// for that leg of the trip, and it's used up once the train parks at its next stop.
/// </summary>
[RegisterComponent]
public sealed partial class TrainTicketComponent : Component
{
    /// <summary>
    /// The train's trip number it was punched on, or null if it hasn't been used yet.
    /// </summary>
    [DataField]
    public int? PunchedTrip;

    /// <summary>
    /// The train it was punched on.
    /// </summary>
    [DataField]
    public EntityUid? PunchedTrain;
}

/// <summary>
/// Settings shared by everything that takes caps for a ride.
/// </summary>
[RegisterComponent]
public sealed partial class TrainTicketMachineComponent : Component
{
    /// <summary>
    /// How many caps one ticket costs.
    /// </summary>
    [DataField]
    public int Price = 10;

    [DataField]
    public EntProtoId Ticket = "N14TrainTicket";

    [DataField]
    public ProtoId<StackPrototype> Currency = "Caps";

    [DataField]
    public SoundSpecifier? SellSound = new SoundPathSpecifier("/Audio/Machines/machine_vend.ogg");
}

/// <summary>
/// An outer train door that only lets people on if they have a ticket or caps in hand to pay the fare.
/// Getting off is always free, and the conductor rides for nothing.
/// </summary>
[RegisterComponent]
public sealed partial class TrainFareDoorComponent : Component
{
    /// <summary>
    /// Caps taken at the door when someone walks up with no ticket.
    /// </summary>
    [DataField]
    public int Fare = 10;

    [DataField]
    public EntProtoId Ticket = "N14TrainTicket";

    [DataField]
    public ProtoId<StackPrototype> Currency = "Caps";

    /// <summary>
    /// Anyone with this access rides free.
    /// </summary>
    [DataField]
    public ProtoId<AccessLevelPrototype> FreeAccess = "TrainConductor";

    /// <summary>
    /// Anyone with this job rides free, for when their ID isn't on them.
    /// </summary>
    [DataField]
    public ProtoId<JobPrototype> FreeJob = "N14TrainConductor";

    /// <summary>
    /// When each person was last told they need a ticket, so bumping the door doesn't spam them.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> LastWarned = new();
}

/// <summary>
/// The conductor's console on the train. Opens the train panel, and only the conductor can send the train from it.
/// </summary>
[RegisterComponent]
public sealed partial class TrainConsoleComponent : Component
{
    [DataField]
    public ProtoId<AccessLevelPrototype> Access = "TrainConductor";

    [DataField]
    public ProtoId<JobPrototype> Job = "N14TrainConductor";
}
