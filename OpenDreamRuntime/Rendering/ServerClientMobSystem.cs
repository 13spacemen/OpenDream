using OpenDreamRuntime.Objects.Types;
using OpenDreamRuntime.Replays;
using OpenDreamShared.Rendering;
using Robust.Server.GameStates;

namespace OpenDreamRuntime.Rendering;

/// <summary>
/// Tells clients which mob is theirs. They see with its sight, and have its verbs and those of what it carries, so these are
/// sent to them even while their eye is far away.
/// </summary>
public sealed partial class ServerClientMobSystem : EntitySystem {
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private DreamReplayRecorder _replayRecorder = default!;

    public void SetMob(DreamConnection connection, DreamObjectMob? oldMob, DreamObjectMob? newMob) {
        if (connection.Session is not { } session)
            return;

        if (oldMob != null) {
            _pvsOverride.RemoveForceSend(oldMob.Entity, session);
            _pvsOverride.RemoveSessionOverride(oldMob.Entity, session);
        }

        if (newMob != null) {
            _pvsOverride.AddForceSend(newMob.Entity, session);
            _pvsOverride.AddSessionOverride(newMob.Entity, session); // The only one that also sends its contents
        }

        var ev = MakeMobEvent(newMob);
        _replayRecorder.RecordClientEvent(session, ev);
        RaiseNetworkEvent(ev, session.Channel);
    }

    public ClientMobEvent MakeMobEvent(DreamObjectMob? mob) {
        return new(GetNetEntity(mob?.Entity) ?? NetEntity.Invalid);
    }
}
