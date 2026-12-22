// #Cythisiax Added - disabled encryption channels, moved out of Wizden's EncryptionKeySystem.cs unchanged
using System.Linq;
using Content.Shared.Radio.Components;

namespace Content.Shared.Radio.EntitySystems;

public sealed partial class EncryptionKeySystem
{
    private void AddEnabledKeyChannels(EncryptionKeyHolderComponent component, EntityUid ent, EncryptionKeyComponent key)
    {
        // #Cythisiax Edited - skip channels the tactical map comms panel disabled on this key (fork DisabledEncryptionChannels)
        TryComp<DisabledEncryptionChannelsComponent>(ent, out var disabledKey);
        foreach (var channel in key.Channels)
        {
            if (disabledKey != null && disabledKey.Channels.Contains(channel))
                continue;

            component.Channels.Add(channel);
        }

        if (key.DefaultChannel != null && (disabledKey == null || !disabledKey.Channels.Contains(key.DefaultChannel.Value)))
            component.DefaultChannel ??= key.DefaultChannel;
    }

    private void RemoveHolderDisabledChannels(EntityUid uid, EncryptionKeyHolderComponent component)
    {
        // #Cythisiax Added - channels disabled on the holder (headset) itself
        if (TryComp<DisabledEncryptionChannelsComponent>(uid, out var disabledHolder))
        {
            component.Channels.ExceptWith(disabledHolder.Channels);
            if (component.DefaultChannel != null && disabledHolder.Channels.Contains(component.DefaultChannel))
                component.DefaultChannel = component.Channels.Count > 0 ? component.Channels.First().Id : null;
        }
    }
}
