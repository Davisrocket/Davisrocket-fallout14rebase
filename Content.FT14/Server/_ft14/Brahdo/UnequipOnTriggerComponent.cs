namespace Content.Server._ft14.Brahdo;

/// <summary>
/// Simple trigger component: when the mob's state changes, the handler in
/// <see cref="UnequipOnTriggerSystem"/> calls TryUnequip for every slot in <see cref="SlotsToUnequip"/>.
/// Silently does nothing if the entity has no inventory.
/// </summary>
[RegisterComponent]
public sealed partial class UnequipOnTriggerComponent : Component
{
    [DataField, ViewVariables]
    public string[] SlotsToUnequip = [];

    /// <summary>
    /// If false, unequipped items go to nullspace. If true, they are reparented to the
    /// old parent's coordinates (dropped on the ground or placed in a container).
    /// </summary>
    [DataField, ViewVariables]
    public bool DropToNearestParent = true;

    [DataField, ViewVariables]
    public bool Forced = true;

    /// <summary>
    /// If the unequipped slot has a doafter, use it to unequip.
    /// </summary>
    [DataField, ViewVariables]
    public bool CheckForDoAfter = false;

    [DataField, ViewVariables]
    public bool IsSilent = false;
}
