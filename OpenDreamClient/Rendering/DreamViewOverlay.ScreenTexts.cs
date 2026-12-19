using System.Linq;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering;

/// <summary>
/// Draws maptext that nothing else is over, such as runechat, straight onto the screen once the view is there.
/// </summary>
/// <remarks>
/// The map is drawn at one pixel per icon pixel and then stretched to the size of the window. Letters that are 5 pixels tall
/// don't survive that, so as much of the text as possible is drawn at the resolution of the screen instead. That's only right if
/// it's over everything it overlaps. Text under something else, or that the map changes the look of (a plane master, filters,
/// a transform), is still drawn as a part of the map.
/// </remarks>
internal sealed partial class DreamViewOverlay {
    /// <param name="TopLeft">The top-left of the maptext's box, in icon pixels down from the view's top-left</param>
    private readonly record struct ScreenText(string Maptext, Vector2i BoxSize, MapTextDefaults Defaults, Vector2 TopLeft, Color Color);

    /// <summary>The maptext of this frame that goes over the view, the last one on top</summary>
    private readonly List<ScreenText> _screenTexts = new();

    /// <summary>Where the sprites are that the next one down is behind, in icon pixels down from the view's top-left</summary>
    private readonly List<Box2> _inFront = new();

    /// <summary>
    /// Draws this frame's maptext that goes over the view
    /// </summary>
    /// <param name="handle">Draws onto the screen</param>
    /// <param name="view">Where the view is for the handle</param>
    public void DrawScreenTexts(DrawingHandleScreen handle, UIBox2i view) {
        if (_screenTexts.Count == 0 || _clickableView is not { } drawnView)
            return;

        var scale = view.Width / (float)drawnView.Size.X;
        foreach (var text in _screenTexts) {
            var position = view.TopLeft + text.TopLeft * scale;

            _mapTextTextures.GetScreenLayout(text.Maptext, text.BoxSize, text.Defaults, scale)
                ?.Draw(handle, new Vector2(MathF.Round(position.X), MathF.Round(position.Y)), text.Color);
        }

        _screenTexts.Clear();
    }

    /// <summary>
    /// Finds the maptext that nothing is drawn over, going down from what's drawn last
    /// </summary>
    private void CollectScreenTexts(IClydeViewport viewport, Vector2i viewSize, Box2 worldAABB) {
        // The mouse map is shown in place of the view
        if (MouseMapRenderEnabled || _interfaceManager.DefaultMap is not { } map || map.Viewport.GetScreenScale(viewport) is not { } scale)
            return;

        var textsLeft = _spriteContainer.Count(sprite => !string.IsNullOrWhiteSpace(sprite.Maptext));
        if (textsLeft == 0)
            return;

        using var _ = _prof.Group("collect screen texts");

        var defaults = map.MapTextDefaults;
        var world3DLeft = View3DActive;

        _inFront.Clear();
        foreach (var planeIndex in Planes.Keys.OrderDescending()) {
            if (world3DLeft && planeIndex < _world3DInsertBefore) {
                if (_world3DPlane!.Sprites.Count > 0)
                    break;

                world3DLeft = false;
            }

            var plane = Planes[planeIndex];
            if (!plane.Enabled || plane.Sprites.Count == 0)
                continue;
            if (plane.Master != null && !LeavesPlaneAsIs(plane.Master)) // What the plane's sprites look like, and where, is up to it
                break;

            for (var i = plane.Sprites.Count - 1; i >= 0; i--) {
                var sprite = plane.Sprites[i];
                var isText = !string.IsNullOrWhiteSpace(sprite.Maptext);
                if (sprite.AlphaToApply > 0) {
                    if (GetDrawnBox(sprite, viewSize, worldAABB) is not { } box)
                        return;

                    if (isText && CanDrawOnScreen(sprite, viewSize, worldAABB) && !_inFront.Any(other => Overlap(other, box)) &&
                        _mapTextTextures.GetScreenLayout(sprite.Maptext!, MaptextBoxSize(sprite), defaults, scale) != null) {
                        sprite.DrawnOnScreen = true;
                        _screenTexts.Add(new(sprite.Maptext!, MaptextBoxSize(sprite), defaults, box.BottomLeft,
                            sprite.ColorToApply with { A = sprite.ColorToApply.A * sprite.AlphaToApply }));
                    } else if (box.Width > 0) {
                        _inFront.Add(box);
                    }
                }

                if (isText && --textsLeft == 0)
                    break;
            }

            if (textsLeft == 0)
                break;
        }

        _screenTexts.Reverse();
    }

    /// <summary>
    /// Whether two boxes share any pixels. Ones side by side, such as inventory slots, don't.
    /// </summary>
    private static bool Overlap(Box2 a, Box2 b) {
        const float tolerance = 0.01f;

        return a.Left + tolerance < b.Right && b.Left + tolerance < a.Right && a.Bottom + tolerance < b.Top && b.Bottom + tolerance < a.Top;
    }

    /// <summary>
    /// Whether a plane master draws its plane as it would be without one
    /// </summary>
    private static bool LeavesPlaneAsIs(RendererMetaData master) {
        return string.IsNullOrEmpty(master.RenderTarget) && HasPlainLook(master) && master.ColorToApply == Color.White &&
               master.AlphaToApply.Equals(1f) && master.TransformToApply.IsIdentity;
    }

    private static bool HasPlainLook(RendererMetaData sprite) {
        return sprite.BlendMode is BlendMode.Default or BlendMode.Overlay && sprite.ColorMatrixToApply.Equals(ColorMatrix.Identity) &&
               sprite.MainIcon?.Appearance?.Filters.Length is 0 or null;
    }

    /// <summary>
    /// Whether maptext can be drawn over the view, if nothing on the map is over it
    /// </summary>
    private bool CanDrawOnScreen(RendererMetaData text, Vector2i viewSize, Box2 worldAABB) {
        if (!HasPlainLook(text) || text.Kind3D is not (View3DKind.None or View3DKind.Text))
            return false;

        // It can be moved, but not turned or resized: the fonts would need every size it goes through
        if (!(text.TransformToApply with { Translation = Vector2.Zero }).IsIdentity)
            return false;

        if (!_shadowMaskActive || !text.ShadowMasked)
            return true;

        // Line-of-sight shadows don't cut text off, but it's only shown whole over something that can be seen
        if (!_xformQuery.TryGetComponent(text.RootUid, out var transform))
            return false;

        var position = (_transformSystem.GetWorldPosition(transform) - worldAABB.BottomLeft) * IconSize;
        return !IsInShadow((position with { Y = viewSize.Y - position.Y }).Floored(), viewSize);
    }

    /// <summary>
    /// The part of the view a sprite is drawn on, or more than that
    /// </summary>
    /// <returns>
    /// In icon pixels down from the view's top-left. Empty if there's nothing to draw, or null if it could be anywhere.
    /// </returns>
    private Box2? GetDrawnBox(RendererMetaData sprite, Vector2i viewSize, Box2 worldAABB) {
        if (sprite.HasRenderSource)
            return null;

        Vector2i size;
        if (!string.IsNullOrWhiteSpace(sprite.Maptext))
            size = MaptextBoxSize(sprite);
        else if ((sprite.Flick?.Icon ?? sprite.MainIcon?.DMI) is { } dmi)
            size = dmi.IconSize;
        else
            size = Vector2i.Zero;
        if (sprite.Particles != null)
            size = Vector2i.ComponentMax(size, sprite.Particles.RenderSize);
        if (size == Vector2i.Zero && sprite.KeepTogetherGroup is not { Count: > 0 })
            return new Box2();
        if (sprite.Kind3D is not (View3DKind.None or View3DKind.Text or View3DKind.Upright))
            return null;

        var pixelPosition = (sprite.Position + sprite.RenderPosOffset - worldAABB.BottomLeft) * IconSize;
        var matrix = CalculateDrawingMatrix(sprite.TransformToApply, pixelPosition, size, viewSize);
        if (sprite.Kind3D == View3DKind.Text)
            matrix *= Matrix3x2.CreateTranslation(sprite.TextShift3D.X * IconSize, -sprite.TextShift3D.Y * IconSize);
        else if (sprite.Kind3D == View3DKind.Upright)
            matrix *= UprightTransform(sprite, viewSize);

        // A KEEP_TOGETHER group's other sprites, and filters such as outlines, can go past the edges of its icon
        var margin = sprite.KeepTogetherGroup is { Count: > 0 } ? (Vector2)GetKeepTogetherMargin(sprite) :
            sprite.MainIcon?.Appearance?.Filters.Length > 0 ? new Vector2(IconSize) : Vector2.Zero;
        return matrix.TransformBox(new Box2(-margin, size + margin));
    }
}
