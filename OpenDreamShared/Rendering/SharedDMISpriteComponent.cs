using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;
using System;
using Robust.Shared.GameStates;
using OpenDreamShared.Dream;

namespace OpenDreamShared.Rendering;

[NetworkedComponent]
public abstract partial class SharedDMISpriteComponent : Component {
    [Serializable, NetSerializable]
    public sealed class DMISpriteComponentState : ComponentState {
        public readonly uint? AppearanceId;
        public readonly ScreenLocation ScreenLocation;

        /// <summary>Every animate() call that has something left to play</summary>
        public readonly AnimateCall[]? Animations;

        public DMISpriteComponentState(uint? appearanceId, ScreenLocation screenLocation, AnimateCall[]? animations) {
            AppearanceId = appearanceId;
            ScreenLocation = screenLocation;
            Animations = animations;
        }
    }
}
