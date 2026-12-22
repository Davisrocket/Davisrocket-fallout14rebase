namespace Content.Shared._ft14.Interaction;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OpenSlotComponent : Component
{

    [DataField, AutoNetworkedField]
    public List<string> OpenSlots = new();

}
