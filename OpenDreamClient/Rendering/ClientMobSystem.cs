using OpenDreamShared.Rendering;
using Robust.Client.Player;

namespace OpenDreamClient.Rendering;

/// <summary>
/// Knows which mob is ours. As in BYOND we see with that mob's sight, see_invisible and see_in_dark wherever client.eye is:
/// it can be on another mob (an AI's eye), or on something without any sight of its own (a pipe our mob crawls through).
/// </summary>
public sealed partial class ClientMobSystem : EntitySystem {
    [Dependency] private IPlayerManager _playerManager = default!;

    private NetEntity _mob;

    /// <summary>
    /// Our mob, or our eye if we have no mob. A replay's camera is both.
    /// </summary>
    public EntityUid? Mob => TryGetEntity(_mob, out var mob) ? mob : _playerManager.LocalEntity;

    public override void Initialize() {
        SubscribeNetworkEvent<WorldRestartedEvent>(_ => _mob = NetEntity.Invalid);
        SubscribeNetworkEvent<ClientMobEvent>(OnClientMob);
    }

    public override void Shutdown() {
        _mob = NetEntity.Invalid;
    }

    private void OnClientMob(ClientMobEvent e) {
        _mob = e.Mob;
    }
}
