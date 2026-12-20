using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws what stands along the edge of its tile (<see cref="View3DKind.Panel"/>): side windows, border firelocks
/// </summary>
internal sealed class PanelDrawer(IView3DOverlay overlay, QuadBatch batch, View3DCamera camera, View3DRules rules, View3DTiles tiles) {
    /// <summary>
    /// Draws a box as tall as a wall, standing on the panel's footprint. Its top has the part of the sprite above it in 2D. A
    /// glass panel has that part along its foot too, and plain glass between. An opaque one (a barricade) has it again and again
    /// from the ground to the top, like boards. Any other has it stretched that far.
    /// </summary>
    public void Draw(SpriteQuad quad) {
        var sprite = quad.Sprite;
        var box = sprite.View3D.PanelFootprint;
        var glass = sprite.View3D.PanelGlass?.Point;
        var boards = glass == null && sprite.View3D.Atom?.MainIcon?.Appearance?.Opacity == true
            ? Math.Max(1, (int)MathF.Round(rules.WallHeight / MathF.Max(1f / camera.IconSize, MathF.Min(box.Width, box.Height))))
            : 1;

        // The mouse map's colors say what was clicked, so they can't fade
        var sideColor = quad.Color;
        if (sprite.View3D.PanelGlass is { } pane && !overlay.IsMouseMapShader(quad.Shader))
            sideColor = quad.Color.WithAlpha(quad.Color.A * pane.Fade);

        // A glass box on its tile (a full window) already has glass there
        if (glass == null || !tiles.Windows.Contains(sprite.View3D.AtomTile)) {
            if (glass != null)
                QueueLevel(0);

            // Each side's corners from left to right, as someone facing it sees them, then those across the panel
            if (camera.Position.Y < box.Bottom)
                QueueSide(box.BottomLeft, box.BottomRight, box.TopLeft, box.TopRight);
            else if (camera.Position.Y > box.Top)
                QueueSide(box.TopRight, box.TopLeft, box.BottomRight, box.BottomLeft);

            if (camera.Position.X < box.Left)
                QueueSide(box.TopLeft, box.BottomLeft, box.TopRight, box.BottomRight);
            else if (camera.Position.X > box.Right)
                QueueSide(box.BottomRight, box.TopRight, box.BottomLeft, box.TopLeft);
        }

        QueueLevel(rules.WallHeight);
        return;

        void QueueLevel(float z) {
            batch.SetCorner(0, new Vector3(box.BottomLeft, z), quad.UVAt(box.BottomLeft));
            batch.SetCorner(1, new Vector3(box.BottomRight, z), quad.UVAt(box.BottomRight));
            batch.SetCorner(2, new Vector3(box.TopRight, z), quad.UVAt(box.TopRight));
            batch.SetCorner(3, new Vector3(box.TopLeft, z), quad.UVAt(box.TopLeft));
            batch.Queue(quad);
        }

        void QueueSide(Vector2 left, Vector2 right, Vector2 leftAcross, Vector2 rightAcross) {
            var isEnd = (right - left).LengthSquared() < (leftAcross - left).LengthSquared();
            if (isEnd) {
                if (glass != null) // The next window's glass goes on from it
                    return;

                // The end of the strip, the same from the ground to the top
                leftAcross = left = InsetEnd(left, leftAcross);
                rightAcross = right = InsetEnd(right, rightAcross);
            }

            for (var i = 0; i < boards; i++) {
                float bottom = rules.WallHeight * i / boards, top = rules.WallHeight * (i + 1) / boards;

                batch.SetCorner(0, new Vector3(left, bottom), quad.UVAt(glass ?? left));
                batch.SetCorner(1, new Vector3(right, bottom), quad.UVAt(glass ?? right));
                batch.SetCorner(2, new Vector3(right, top), quad.UVAt(glass ?? rightAcross));
                batch.SetCorner(3, new Vector3(left, top), quad.UVAt(glass ?? leftAcross));
                batch.Queue(quad.Source, quad.Shader, sideColor);
            }
        }

        // Half a pixel in, so it doesn't pick up what's beside the strip
        Vector2 InsetEnd(Vector2 corner, Vector2 across) => corner + Vector2.Normalize(across - corner) * (0.5f / camera.IconSize);
    }
}
