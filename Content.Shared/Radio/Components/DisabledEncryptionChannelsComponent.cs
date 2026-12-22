// #Cythisiax Added - ported from the fork: lets the tactical map comms panel switch a faction channel off on a headset or key without deleting the item.
using Robust.Shared.Prototypes;

namespace Content.Shared.Radio.Components;

/// <summary>
/// Removes selected channels from an encryption key or key holder without deleting the item.
/// </summary>
[RegisterComponent]
public sealed partial class DisabledEncryptionChannelsComponent : Component
{
    [DataField("channels")]
    public HashSet<ProtoId<RadioChannelPrototype>> Channels = new();
}
