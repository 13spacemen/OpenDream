using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace OpenDreamShared.Network.Messages;

/// <summary>
/// Sent server -> client to tell the client to load the interface after connecting, before going in-game.
/// </summary>
public sealed class MsgLoadInterface : NetMessage {
    public override MsgGroups MsgGroup => MsgGroups.Core;

    /// <summary>
    /// The DMF source for the interface. Null if none exists.
    /// </summary>
    public string? InterfaceText;

    /// <summary>
    /// Whether the world restarted while the client stayed connected. As in BYOND, its windows are left as they are
    /// if this is the interface they were made from.
    /// </summary>
    public bool WorldRestarted;

    /// <summary>
    /// If the world restarted, the first ID of the resources that weren't compiled into the game. The last world's are gone.
    /// </summary>
    public int FirstRuntimeResource;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer) {
        bool hasInterface = buffer.ReadBoolean();

        if (hasInterface)
            InterfaceText = buffer.ReadString();

        WorldRestarted = buffer.ReadBoolean();
        if (WorldRestarted)
            FirstRuntimeResource = buffer.ReadInt32();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer) {
        buffer.Write(InterfaceText != null);

        if (InterfaceText != null)
            buffer.Write(InterfaceText);

        buffer.Write(WorldRestarted);
        if (WorldRestarted)
            buffer.Write(FirstRuntimeResource);
    }
}
