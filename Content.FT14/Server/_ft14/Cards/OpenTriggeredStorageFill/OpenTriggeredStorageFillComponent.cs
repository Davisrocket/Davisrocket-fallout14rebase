// #Cythisiax Added - ported from fork Content.Server/_EstacaoPirata/OpenTriggeredStorageFill (fills card boxes on first open)
using Content.Shared.Storage;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Cards.OpenTriggeredStorageFill;

/// <summary>
/// This is used for storing an item prototype to be inserted into a container when the trigger is activated. This is deleted from the entity after the item is inserted.
/// </summary>
[RegisterComponent]
public sealed partial class OpenTriggeredStorageFillComponent : Component
{
    [DataField]
    public List<EntitySpawnEntry> Contents = new();
}
