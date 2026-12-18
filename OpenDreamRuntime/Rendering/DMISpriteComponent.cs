using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;

namespace OpenDreamRuntime.Rendering;

[RegisterComponent]
public sealed partial class DMISpriteComponent : SharedDMISpriteComponent {
    [ViewVariables]
    [Access(typeof(DMISpriteSystem))]
    public ScreenLocation ScreenLocation;

    [Access(typeof(DMISpriteSystem))]
    [ViewVariables] public ImmutableAppearance? Appearance;

    /// <summary>The animations clients are playing, or null if it's been a while</summary>
    [Access(typeof(DMISpriteSystem))]
    public SpriteAnimations? Animations;
}

