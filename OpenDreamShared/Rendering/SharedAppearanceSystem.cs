using OpenDreamShared.Dream;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;
using System;

namespace OpenDreamShared.Rendering;

public abstract class SharedAppearanceSystem : EntitySystem {
    public abstract ImmutableAppearance MustGetAppearanceById(uint appearanceId);
    public abstract void RemoveAppearance(ImmutableAppearance appearance);

    [Serializable, NetSerializable]
    public sealed class NewAppearancesEvent(byte[] data) : EntityEventArgs {
        public byte[] Data { get; } = data;
    }

    [Serializable, NetSerializable]
    public sealed class RemoveAppearancesEvent(uint[] appearances) : EntityEventArgs {
        public uint[] Appearances { get; } = appearances;
    }

    [Serializable, NetSerializable]
    public sealed class TurfAnimationEvent(ClientObjectReference turf, AnimateCall call) : EntityEventArgs {
        public ClientObjectReference Turf = turf;
        public AnimateCall Call = call;
    }

    [Serializable, NetSerializable]
    public sealed class FlickEvent(ClientObjectReference clientRef, int iconId, string? iconState) : EntityEventArgs {
        public ClientObjectReference ClientRef = clientRef;
        public int IconId = iconId;
        public string? IconState = iconState;
    }
}
