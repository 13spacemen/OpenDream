using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Lights what stands up with the light where it stands. Otherwise it'd have the light of what's behind it on the screen:
/// someone at the edge of a lit room, with darkness behind them, would only have their feet lit.
/// </summary>
/// <param name="overlay">Draws the sprites' shapes</param>
/// <param name="camera">The camera</param>
/// <param name="tiles">The tiles</param>
/// <param name="lighting">The light on them</param>
/// <param name="silhouette">A shader that fills a sprite's shape with a color</param>
internal sealed class StandingLight(IView3DOverlay overlay, View3DCamera camera, View3DTiles tiles, TileLighting lighting,
    ShaderInstance silhouette) {
    /// <summary>
    /// What stands up, with the light on it. In the order it's drawn.
    /// </summary>
    private readonly List<(RendererMetaData Sprite, Color Light, bool Covers)> _standing = new();

    private int _next;

    /// <summary>
    /// The next sprite to light
    /// </summary>
    public RendererMetaData? Next => _next < _standing.Count ? _standing[_next].Sprite : null;

    /// <summary>
    /// Forgets the sprites
    /// </summary>
    public void Clear() {
        _standing.Clear();
        _next = 0;
    }

    /// <summary>
    /// Starts again from the first sprite
    /// </summary>
    public void Restart() {
        _next = 0;
    }

    /// <summary>
    /// Finds the light on what stands up
    /// </summary>
    /// <param name="sprites">The sprites of the 3D world plane, sorted</param>
    public void Collect(List<RendererMetaData> sprites) {
        RendererMetaData? lastAtom = null;
        Color? light = null;
        var covers = false;

        _standing.Clear();
        var unlit = FindUnlit();
        foreach (var sprite in sprites) {
            if (sprite.View3D.Atom is not { } atom || sprite.BlendMode is not (BlendMode.Default or BlendMode.Overlay))
                continue;

            // Boxes have their tile's lighting sprite on them, so they only need this if there's none. What hangs on a box or
            // is in one has the box's light.
            if (sprite.View3D.Kind == View3DKind.Block) {
                if (unlit == null || tiles.Lighting.ContainsKey(sprite.View3D.AtomTile))
                    continue;
            } else if (sprite.View3D.Kind is not (View3DKind.Upright or View3DKind.Model or View3DKind.Fence) ||
                       tiles.Boxes.Contains(sprite.View3D.AtomTile)) {
                continue;
            }

            if (atom != lastAtom) {
                lastAtom = atom;
                covers = tiles.Lighting.ContainsKey(atom.View3D.AtomTile);
                light = covers ? lighting.FindLightOn(atom) : unlit;
            }

            if (light != null)
                _standing.Add((sprite, light.Value, covers));
        }
    }

    /// <summary>
    /// The light on a tile without a lighting sprite, if the game lights those through its plane master: a color matrix that
    /// makes the plane opaque where nothing's drawn on it. What's drawn over the whole view adds to this.
    /// </summary>
    private Color? FindUnlit() {
        if (!overlay.Planes.TryGetValue(tiles.LightingPlane, out var plane) || plane.Master is not { } master ||
            master.ColorMatrixToApply.c54 < 1)
            return null;

        return Color.Black; // The matrix adds the color to everything on the plane
    }

    /// <summary>
    /// Draws the shape of <see cref="Next"/> onto the lighting plane, filled with the light on it
    /// </summary>
    /// <param name="handle">Draws onto the lighting plane's render target, or what it covers</param>
    /// <param name="renderTargetSize">The render target's size, in icon pixels</param>
    public void DrawNext(DrawingHandleWorld handle, Vector2i renderTargetSize) {
        var (sprite, light, covers) = _standing[_next++];
        if (overlay.IsDrawingCoverage)
            light = covers ? Color.White : Color.Black;

        // As it was just drawn onto the 3D world plane
        if (sprite.MainIcon is not { LastRenderedTexture: { } texture } icon)
            return;

        var position = (sprite.Position - camera.View.BottomLeft + sprite.RenderPosOffset) * camera.IconSize + icon.TextureRenderOffset;

        overlay.DrawSpriteQuad(handle, texture, texture.Size,
            DreamViewOverlay.CalculateDrawingMatrix(sprite.TransformToApply, position, texture.Size, renderTargetSize),
            light.WithAlpha(sprite.AlphaToApply * sprite.ColorToApply.A), sprite, renderTargetSize, silhouette, project3D: true);
    }
}
