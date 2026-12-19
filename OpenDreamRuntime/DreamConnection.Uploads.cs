using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpenDreamRuntime.Procs;
using OpenDreamRuntime.Resources;
using OpenDreamShared.Dream;
using OpenDreamShared.Network.Messages;

namespace OpenDreamRuntime;

// The files that players pick for a verb's argument or an input()
public sealed partial class DreamConnection {
    /// <summary>The files we asked the client for. They get null if the player leaves.</summary>
    private readonly Dictionary<int, TaskCompletionSource<byte[]?>> _uploads = new();

    /// <summary>What the open input()s that take a file ask for, by prompt ID</summary>
    private readonly Dictionary<int, DreamValueType> _filePrompts = new();

    /// <summary>
    /// Gets a file from the client, if client.AllowUpload() and its type allow it
    /// </summary>
    /// <param name="state">The state of the running thread</param>
    /// <param name="types">What the file can be used as</param>
    /// <param name="file">The file that the player picked</param>
    /// <returns>The file, or null if it isn't allowed</returns>
    public async Task<DreamResource?> ReceiveUpload(AsyncNativeProc.AsyncNativeProcState state, DreamValueType types, FileUpload file) {
        var name = file.Name[(file.Name.LastIndexOfAny(['/', '\\', ':']) + 1)..]; // Only ever a name, not a path on the server
        var allowed = (types & FileUpload.Types) != 0 && file.Length is > 0 and <= FileUpload.MaxLength &&
                      name.Length is > 0 and <= 255 && name.IndexOfAny(Path.GetInvalidFileNameChars()) == -1 &&
                      FileUpload.IsOfType(name, types) && !_uploads.ContainsKey(file.Id);

        if (allowed) {
            var result = await state.Call(Client!.GetProc("AllowUpload"), Client, Mob, new DreamValue(name), new DreamValue(file.Length));
            allowed = result.IsTruthy();
        }

        if (Session == null)
            return null; // They left while AllowUpload() ran

        var received = new TaskCompletionSource<byte[]?>();
        if (allowed)
            allowed = _uploads.TryAdd(file.Id, received);

        Session.Channel.SendMessage(new MsgRequestUpload { UploadId = file.Id, Allowed = allowed });
        if (!allowed)
            return null;

        var data = await received.Task;
        if (data == null || data.Length != file.Length)
            return null;

        _sawmill.Info($"User \"{Key}\" uploaded \"{name}\", {data.Length} bytes");
        return _resourceManager.CreateUploadedResource(name, data, (types & DreamValueType.File) == 0);
    }

    public void HandleMsgUpload(MsgUpload message) {
        if (_uploads.Remove(message.UploadId, out var received))
            received.SetResult(message.Data);
        else
            _sawmill.Warning($"{message.MsgChannel}: Sent file {message.UploadId} that we didn't ask for");
    }

    private void CancelUploads() {
        var uploads = _uploads.Values.ToArray();

        _uploads.Clear();
        foreach (var upload in uploads)
            upload.SetResult(null);
    }

    /// <summary>
    /// Gets the file that the player picked for an input(), and gives it to the waiting proc
    /// </summary>
    private void ReceivePromptUpload(DreamValueType types, FileUpload file, Action<DreamValue> promptEvent) {
        DreamThread.Run($"Upload of {Key}", async state => {
            var resource = await ReceiveUpload(state, types, file);

            promptEvent(resource == null ? DreamValue.Null : new DreamValue(resource));
            return DreamValue.Null;
        }).Dispose();
    }
}
