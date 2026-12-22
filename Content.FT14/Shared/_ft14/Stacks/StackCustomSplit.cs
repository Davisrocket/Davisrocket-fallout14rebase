// #Cythisiax Added - ported from fork Content.Shared/Stacks/StackCustomSplit.cs
// Cherry-pick space-station-14#32938 courtesy of Ilya246
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Stacks;

/// <summary>
/// Sent by the client when the player confirms a typed amount in the custom split window.
/// </summary>
[Serializable, NetSerializable]
public sealed class StackCustomSplitAmountMessage : BoundUserInterfaceMessage
{
    public int Amount;

    public StackCustomSplitAmountMessage(int amount)
    {
        Amount = amount;
    }
}

/// <summary>
/// UI key for the custom split window. Referenced from prototypes as <c>enum.StackCustomSplitUiKey.Key</c>.
/// </summary>
[Serializable, NetSerializable]
public enum StackCustomSplitUiKey
{
    Key,
}
