using Robust.Shared.GameStates;

namespace Content.Shared._ft14.Interaction;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RangeBypassOverrideComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Override = true;

    [DataField, AutoNetworkedField]
    public bool DelCompOnRemove = true;
}
