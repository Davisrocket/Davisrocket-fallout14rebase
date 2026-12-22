// #Cythisiax Added - ported from fork Content.Shared/JoinQueue/QueueUpdateMessage.cs
using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.JoinQueue;

/// <summary>
///     Sent from server to client with queue state for a player.
///     Also initiates queue state on the client.
/// </summary>
public sealed class QueueUpdateMessage : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    /// <summary>Total players in queue.</summary>
    public int Total { get; set; }

    /// <summary>Player's current position in the queue (starts from 1).</summary>
    public int Position { get; set; }

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        Total = buffer.ReadInt32();
        Position = buffer.ReadInt32();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(Total);
        buffer.Write(Position);
    }
}
