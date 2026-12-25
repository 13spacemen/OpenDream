using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using System;

namespace OpenDreamShared.Rendering;

public sealed class DreamMobSightSystem : EntitySystem {
    public override void Initialize() {
        SubscribeLocalEvent<DreamMobSightComponent, ComponentGetState>(GetComponentState);
        SubscribeLocalEvent<DreamMobSightComponent, ComponentHandleState>(HandleComponentState);
    }

    private static void GetComponentState(EntityUid uid, DreamMobSightComponent component, ref ComponentGetState args) {
        args.State = new DreamMobSightComponentState(
            component.SeeInvisibility, component.Sight, component.SeeInDark);
    }

    private static void HandleComponentState(EntityUid uid, DreamMobSightComponent component, ref ComponentHandleState args) {
        DreamMobSightComponentState? state = (DreamMobSightComponentState?)args.Current;
        if (state == null)
            return;

        component.SeeInvisibility = state.SeeInvisibility;
        component.Sight = state.Sight;
        component.SeeInDark = state.SeeInDark;
    }
}

/// <summary>
/// Tells clients that the world restarted, so the verbs, screen objects and images they know of are gone
/// </summary>
[Serializable, NetSerializable]
public sealed class WorldRestartedEvent : EntityEventArgs;

/// <summary>
/// Tells a client which mob is theirs (client.mob), or that they have none
/// </summary>
[Serializable, NetSerializable]
public sealed class ClientMobEvent(NetEntity mob) : EntityEventArgs {
    public readonly NetEntity Mob = mob;
}
