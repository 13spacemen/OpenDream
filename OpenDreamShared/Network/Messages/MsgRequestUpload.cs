using Lidgren.Network;
using OpenDreamShared.Dream;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace OpenDreamShared.Network.Messages;

/// <summary>
/// Asks the client for a file that the player picked, see <see cref="FileUpload"/>. The answer is a <see cref="MsgUpload"/>.
/// </summary>
public sealed class MsgRequestUpload : NetMessage {
    public override MsgGroups MsgGroup => MsgGroups.EntityEvent;

    public int UploadId;

    /// <summary>When false the server doesn't want it, and there's no answer</summary>
    public bool Allowed;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer) {
        UploadId = buffer.ReadVariableInt32();
        Allowed = buffer.ReadBoolean();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer) {
        buffer.WriteVariableInt32(UploadId);
        buffer.Write(Allowed);
    }
}
