// #Misfits Add - PipBoy Hub cartridge component (server-side state per cartridge instance).
// #Cythisiax Edited - promoted from F14Pending; the card is a plain ID card now (NanoChat is not ported).
namespace Content.Server._ft14.PipBoy;

[RegisterComponent, Access(typeof(PipBoyHubCartridgeSystem))]
public sealed partial class PipBoyHubCartridgeComponent : Component
{
    /// <summary>Cached reference to the ID card in the containing PDA.</summary>
    [DataField]
    public EntityUid? Card;

    /// <summary>Currently selected group ID for viewing messages/tracking.</summary>
    [DataField]
    public uint? SelectedGroupId;

    // #Misfits Add - Track dead drop IDs already notified so we don't spam on every UI update
    public HashSet<uint> NotifiedDeadDropIds = new();
}
