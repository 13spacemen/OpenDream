using System.IO;
using OpenDreamRuntime.Resources;
using OpenDreamShared.Network.Messages;
using OpenDreamShared.Rendering;
using Robust.Shared.Network;
using Robust.Shared.Replays;
using Robust.Shared.Serialization.Manager;

namespace OpenDreamRuntime.Rendering;

/// <summary>
/// Reads the rules that the client's 3D view has for this game from the file beside its .dme, and sends them to clients
/// </summary>
public sealed partial class ServerView3DRulesManager {
    [Dependency] private IServerNetManager _netManager = default!;
    [Dependency] private DreamResourceManager _dreamResourceManager = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private IReplayRecordingManager _replay = default!;

    /// <summary>
    /// The rules in use: the default ones if the game has none
    /// </summary>
    public View3DRules Rules { get; private set; } = new();

    private ISawmill _sawmill = default!;
    private string? _yaml;

    public void PreInitialize() {
        _sawmill = Logger.GetSawmill("opendream.view3d");
        _netManager.RegisterNetMessage<MsgView3DRules>();
        _netManager.RegisterNetMessage<MsgReloadView3DRules>(RxReloadRules);
    }

    /// <summary>
    /// Reads the game's file again
    /// </summary>
    /// <returns>Whether there are other rules now</returns>
    public bool Load() {
        var path = Path.Combine(_dreamResourceManager.RootPath, View3DRules.FileName);
        string? yaml;
        try {
            yaml = File.Exists(path) ? File.ReadAllText(path) : null;
        } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            _sawmill.Error($"Can't read {path}: {e.Message}");
            return false;
        }

        if (yaml == _yaml)
            return false;

        _yaml = yaml;
        if (yaml == null) {
            Rules = new();
            return true;
        }

        var rules = new View3DRulesParser(_serialization).Parse(yaml, out var mistakes);
        foreach (var mistake in mistakes)
            _sawmill.Error($"{View3DRules.FileName}, {mistake}");
        if (rules == null)
            return false;

        _sawmill.Info($"Read the 3D view's rules from {path}");
        Rules = rules;
        return true;
    }

    public void SendTo(INetChannel channel) {
        channel.SendMessage(new MsgView3DRules { Rules = Rules });
    }

    /// <summary>
    /// Any client may ask, as with 3D textures: nothing happens unless the file was edited
    /// </summary>
    private void RxReloadRules(MsgReloadView3DRules message) {
        if (!Load())
            return;

        _netManager.ServerSendToAll(new MsgView3DRules { Rules = Rules });
        _replay.RecordServerMessage(Rules);
    }
}
