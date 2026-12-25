using OpenDreamShared.Network.Messages;
using OpenDreamShared.Rendering;
using Robust.Shared.Network;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Has what the server or the replay says about the game in the 3D view
/// </summary>
internal sealed partial class ClientView3DRulesManager {
    [Dependency] private IClientNetManager _netManager = default!;

    public View3DRules Current { get; private set; } = new();

    public event Action? Changed;

    public void Initialize() {
        _netManager.RegisterNetMessage<MsgView3DRules>(message => Set(message.Rules));
        _netManager.RegisterNetMessage<MsgReloadView3DRules>();
    }

    public void Set(View3DRules rules) {
        Current = rules;
        Changed?.Invoke();
    }

    /// <summary>
    /// Has the server read the game's rules again, in case they were edited
    /// </summary>
    public void Reload() {
        if (_netManager.IsConnected)
            _netManager.ClientSendMessage(new MsgReloadView3DRules());
    }
}
