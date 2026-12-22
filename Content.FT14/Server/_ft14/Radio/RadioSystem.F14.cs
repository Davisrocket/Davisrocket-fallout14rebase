// #Cythisiax Added - per-listener radio copies, moved out of Wizden's RadioSystem.cs
using Content.Shared.Chat;

namespace Content.Server.Radio.EntitySystems;

public sealed partial class RadioSystem
{
    // #Cythisiax Added - the cache of per-listener radio copies, taken out of SendRadioMessage
    private Func<EntityUid, MsgChatMessage> CacheRadioCopies(Func<EntityUid?, (string Heard, string Wrapped)> perListener)
    {
        var cache = new Dictionary<string, MsgChatMessage>();
        return listener =>
        {
            var (heard, wrapped) = perListener(listener);
            if (!cache.TryGetValue(wrapped, out var msg))
            {
                msg = new MsgChatMessage { Message = new ChatMessage(ChatChannel.Radio, heard, wrapped, NetEntity.Invalid, null) };
                cache[wrapped] = msg;
            }
            return msg;
        };
    }
}
