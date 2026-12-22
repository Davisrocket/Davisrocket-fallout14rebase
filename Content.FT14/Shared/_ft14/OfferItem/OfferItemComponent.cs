// #Cythisiax Added - offering held items to another player, ported from the fork (Content.*/OfferItem)
using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.OfferItem;

/// <summary>
/// Lets a mob offer its held item to another mob with this component.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(OfferItemSystem))]
public sealed partial class OfferItemComponent : Component
{
    /// <summary>
    /// Item this mob is offering. Set while picking who to give it to and while the offer is open.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Item;

    /// <summary>
    /// Who <see cref="Item"/> is offered to. Null while still picking.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Target;

    /// <summary>
    /// Who is offering something to this mob.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? OfferedBy;

    [DataField]
    public float MaxOfferDistance = 2f;

    [DataField]
    public ProtoId<AlertPrototype> OfferAlert = "Offer";
}
