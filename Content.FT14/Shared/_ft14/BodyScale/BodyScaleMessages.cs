// #Cythisiax Added - Fallout14 height and weight sliders. The lobby editor asks the server for the values saved for a
// character slot and sends new ones when the player saves. The server checks the character is the sender's own and
// keeps the values inside the species' range.
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.BodyScale;

[Serializable, NetSerializable]
public sealed class RequestBodyScaleEvent(int slot) : EntityEventArgs
{
    public readonly int Slot = slot;
}

[Serializable, NetSerializable]
public sealed class SaveBodyScaleEvent(int slot, string characterName, float height, float width) : EntityEventArgs
{
    public readonly int Slot = slot;
    public readonly string CharacterName = characterName;
    public readonly float Height = height;
    public readonly float Width = width;
}

/// <summary>What is saved for a slot. Saved is false when nothing is, then the species default applies.</summary>
[Serializable, NetSerializable]
public sealed class BodyScaleStateEvent(int slot, bool saved, float height, float width) : EntityEventArgs
{
    public readonly int Slot = slot;
    public readonly bool Saved = saved;
    public readonly float Height = height;
    public readonly float Width = width;
}
