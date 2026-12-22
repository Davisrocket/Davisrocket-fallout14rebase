using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Ghost;

/// <summary>
/// A ghost asks to go back to the lobby so they can join the round again as another character.
/// </summary>
[Serializable, NetSerializable]
public sealed class GhostReturnToRoundRequest : EntityEventArgs;
