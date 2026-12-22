using Content.Shared.Inventory;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes; // #Cythisiax Added

namespace Content.Shared.Radio.Components;

/// <summary>
/// This component relays radio messages to the parent entity's chat when equipped.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HeadsetComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Enabled = true;

    [DataField, AutoNetworkedField]
    public bool IsEquipped = false;

    [DataField, AutoNetworkedField]
    public SlotFlags RequiredSlot = SlotFlags.EARS;

    // #Cythisiax Added - fork passiveChannels: always received (listen-only, e.g. broadcast radio) whatever keys are
    // inserted. Speaking on them still needs the matching key.
    [DataField, AutoNetworkedField]
    public HashSet<ProtoId<RadioChannelPrototype>> PassiveChannels = new();
}
