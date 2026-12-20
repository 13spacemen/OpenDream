using System;
using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace OpenDreamShared.Network.Messages;

/// <summary>
/// What's in a file that the player picked, once the server asked for it with a <see cref="MsgRequestUpload"/>
/// </summary>
public sealed class MsgUpload : NetMessage {
    public override MsgGroups MsgGroup => MsgGroups.EntityEvent;
    public override NetDeliveryMethod DeliveryMethod => NetDeliveryMethod.ReliableUnordered; // So nothing waits for it, as with MsgResource

    public int UploadId;

    /// <summary>Empty if the client doesn't have the file anymore</summary>
    public byte[] Data = Array.Empty<byte>();

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer) {
        UploadId = buffer.ReadVariableInt32();
        Data = buffer.ReadBytes(buffer.ReadVariableInt32());
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer) {
        buffer.WriteVariableInt32(UploadId);
        buffer.WriteVariableInt32(Data.Length);
        buffer.Write(Data);
    }
}
