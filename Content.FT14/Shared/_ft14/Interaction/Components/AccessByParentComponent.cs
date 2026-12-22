using Robust.Shared.GameStates;
namespace Content.Shared._ft14.Interaction;


[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class AccessByParentComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool DelCompOnRemove = true;

}
