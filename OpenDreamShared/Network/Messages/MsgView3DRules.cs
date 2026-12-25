using System.IO;
using Lidgren.Network;
using OpenDreamShared.Rendering;
using Robust.Shared.Network;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace OpenDreamShared.Network.Messages;

/// <summary>
/// Tells a client how the game looks in the 3D view (opendream.view3d)
/// </summary>
public sealed class MsgView3DRules : NetMessage {
    public override NetDeliveryMethod DeliveryMethod => NetDeliveryMethod.ReliableOrdered;

    public View3DRules Rules = default!;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer) {
        var length = buffer.ReadVariableInt32();
        Rules = serializer.Deserialize<View3DRules>(new MemoryStream(buffer.ReadBytes(length)));
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer) {
        var stream = new MemoryStream();
        serializer.Serialize(stream, Rules);
        buffer.WriteVariableInt32((int)stream.Length);
        buffer.Write(stream.AsSpan());
    }
}
