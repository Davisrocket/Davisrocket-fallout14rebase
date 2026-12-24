// #Cythisiax Added - jump and spin emotes, ported from fork Content.Shared/Emoting/AnimatedEmotesComponent.cs
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Emoting;

[Serializable, NetSerializable]
public enum F14EmoteAnimation : byte
{
    Jump,
    Spin,
}

/// <summary>
/// Server to nearby clients: play an emote animation on an entity.
/// </summary>
[Serializable, NetSerializable]
public sealed class F14AnimatedEmoteEvent(NetEntity entity, F14EmoteAnimation animation) : EntityEventArgs
{
    public readonly NetEntity Entity = entity;
    public readonly F14EmoteAnimation Animation = animation;
}
