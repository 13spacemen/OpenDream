using System.Linq;
using OpenDreamShared.Dream;
using OpenDreamShared.Network.Messages;
using Robust.Shared.Network;

namespace OpenDreamClient;

/// <summary>
/// Holds the files that the player picked until the server asks for them, see <see cref="FileUpload"/>
/// </summary>
public sealed partial class FileUploadManager {
    [Dependency] private IClientNetManager _netManager = default!;

    /// <summary>
    /// How many files to hold. The server doesn't ask for those of a verb that it won't run, so the oldest make room.
    /// </summary>
    private const int MaxFiles = 4;

    private readonly Dictionary<int, byte[]> _files = new();
    private int _nextId;

    public void Initialize() {
        _netManager.RegisterNetMessage<MsgRequestUpload>(RxRequestUpload);
        _netManager.RegisterNetMessage<MsgUpload>();
        _netManager.Disconnect += (_, _) => Clear();
    }

    /// <summary>
    /// Forgets every file, as when the world restarts
    /// </summary>
    public void Clear() {
        _files.Clear();
    }

    /// <returns>What to send to the server in place of the file</returns>
    public FileUpload Add(string name, byte[] data) {
        if (_files.Count >= MaxFiles)
            _files.Remove(_files.Keys.Min());

        var id = _nextId++;
        _files.Add(id, data);
        return new(id, name, data.Length);
    }

    private void RxRequestUpload(MsgRequestUpload message) {
        _files.Remove(message.UploadId, out var data);

        if (message.Allowed)
            _netManager.ClientSendMessage(new MsgUpload { UploadId = message.UploadId, Data = data ?? [] });
    }
}
