using System.Linq;
using OpenDreamClient.Rendering;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// An atom's icon in a stat panel. As in BYOND it has the atom's dir, overlays, underlays and vis_contents, but none of their
/// color, alpha, transform or pixel offsets. An icon bigger than 32x32 shrinks the whole to fit.
/// </summary>
internal sealed partial class StatIcon : Control {
    private const int IconSize = 32;

    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IEntitySystemManager _entitySystemManager = default!;
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IDreamInterfaceManager _interfaceManager = default!;

    private readonly List<(Texture Frame, float Layer)> _frames = new(); // What to draw, in order

    private uint _appearanceId;
    private DreamIcon? _icon;

    public StatIcon() {
        IoCManager.InjectDependencies(this);
        Visible = false;
    }

    /// <param name="appearanceId">The ID of the atom's appearance, or 0 to show nothing</param>
    public void SetAppearance(uint appearanceId) {
        if (appearanceId == _appearanceId)
            return;

        if (_icon != null)
            Dispose(_icon);

        _icon = null;
        _appearanceId = 0;
        Visible = false;

        if (appearanceId == 0 ||
            !_entitySystemManager.TryGetEntitySystem(out DMISpriteSystem? spriteSystem) ||
            !_entitySystemManager.TryGetEntitySystem(out ClientAppearanceSystem? appearanceSystem))
            return;

        _icon = new DreamIcon(spriteSystem.RenderTargetPool, _interfaceManager, _gameTiming, _clyde, appearanceSystem, appearanceId);
        _appearanceId = appearanceId;
        Visible = true;
    }

    protected override void ExitedTree() {
        base.ExitedTree();
        SetAppearance(0); // The panel's next update sets it again if it's still in use
    }

    protected override void FrameUpdate(FrameEventArgs args) {
        base.FrameUpdate(args);

        var wasEmpty = _frames.Count == 0;
        _frames.Clear();
        if (_icon != null)
            AddFrames(_icon, Math.Max(_icon.Appearance?.Layer ?? 0, 0));

        if (wasEmpty != (_frames.Count == 0))
            InvalidateMeasure();
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        return _frames.Count == 0 ? Vector2.Zero : new Vector2(IconSize); // No gap before the name without an icon
    }

    protected override void Draw(DrawingHandleScreen handle) {
        var largest = (float)IconSize;
        foreach (var (frame, _) in _frames)
            largest = Math.Max(largest, Math.Max(frame.Width, frame.Height));

        foreach (var (frame, _) in _frames) {
            // From the bottom left corner, like icons of different sizes on a turf
            var size = frame.Size * (PixelHeight / largest);
            handle.DrawTextureRect(frame, UIBox2.FromDimensions(new Vector2(0, PixelHeight - size.Y), size));
        }
    }

    /// <summary>
    /// Adds the current frames of an icon and of everything on it to <see cref="_frames"/>.
    /// This has the same rules for layers as <see cref="DreamViewOverlay"/>.
    /// </summary>
    private void AddFrames(DreamIcon icon, float layer) {
        if (icon.Appearance is not { } appearance)
            return;

        foreach (var underlay in ByFloatLayer(Enumerable.Reverse(icon.Underlays)))
            AddFrames(underlay, GetLayer(underlay, layer));

        var frame = icon.DMI?.GetState(icon.IconState)?.GetFrames(icon.Direction).ElementAtOrDefault(icon.GetAnimationFrame());
        if (frame != null) {
            var index = _frames.Count;
            while (index > 0 && _frames[index - 1].Layer > layer)
                index--;

            _frames.Insert(index, (frame, layer));
        }

        foreach (var overlay in ByFloatLayer(icon.Overlays))
            AddFrames(overlay, GetLayer(overlay, layer));

        foreach (var visContent in appearance.VisContents) { // BYOND ignores VIS_UNDERLAY here
            if (!_entityManager.TryGetComponent(_entityManager.GetEntity(visContent), out DMISpriteComponent? sprite) ||
                sprite.Icon.Appearance is not { } visAppearance || (visAppearance.VisFlags & VisFlags.Hide) != 0)
                continue;

            var inheritLayer = visAppearance.Layer < 0 || (visAppearance.VisFlags & VisFlags.InheritLayer) != 0;
            AddFrames(sprite.Icon, inheritLayer ? layer : visAppearance.Layer);
        }
    }

    /// <summary>
    /// Overlays with a FLOAT_LAYER are on the layer of what they're on, in the order of their own layers
    /// </summary>
    private static IEnumerable<DreamIcon> ByFloatLayer(IEnumerable<DreamIcon> icons) {
        return icons.OrderBy(icon => Math.Min(icon.Appearance?.Layer ?? -1, -1));
    }

    private static float GetLayer(DreamIcon icon, float parentLayer) {
        return icon.Appearance?.Layer is > 0 and var layer ? layer : parentLayer;
    }

    private static void Dispose(DreamIcon icon) {
        foreach (var part in icon.Underlays.Concat(icon.Overlays))
            Dispose(part);

        icon.Dispose();
    }
}
