using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws fences and railings (<see cref="View3DKind.Fence"/>)
/// </summary>
internal sealed class FenceDrawer(QuadBatch batch, View3DCamera camera, View3DTiles tiles) {
    /// <summary>
    /// How thick a fence is, in tiles
    /// </summary>
    public const float Thickness = 0.125f;

    /// <summary>
    /// How far from the middle of its tile the posts at its ends are, in tiles
    /// </summary>
    private const float PostOffset = 0.4375f;

    /// <summary>
    /// Draws a sprite of a fence as a sheet along the edge of the fence's tile. Posts on it are as wide both ways.
    /// </summary>
    public void Draw(SpriteQuad quad) {
        var sprite = quad.Sprite;
        if (sprite.View3D.Atom is not { } atom)
            return;

        var facing = View3DTurn.FacingOf(atom.MainIcon?.Direction ?? AtomDirection.South);
        var outward = View3DTurn.FacingStep(facing);
        var toRight = new Vector2i(-outward.Y, outward.X); // Of someone facing it from outside its tile
        var middle = atom.View3D.Ground;
        var shift = atom.Position + new Vector2(0.5f, 0);

        // What's moved to the north end of one going north is drawn that far up
        var moved = sprite.Position - atom.Position;
        if (outward.X != 0 && MathF.Abs(moved.Y) > 0.5f)
            shift += moved with { X = -MathF.Sign(moved.Y) * outward.X * PostOffset };

        var shape = quad.Texture is AtlasTexture frame && sprite.MainIcon?.DMI is { } dmi && dmi.Texture == quad.Source
            ? dmi.GetFrameShape(frame)?.Bounds
            : null;

        QueueSheet(toRight, middle);
        if (shape is not { } drawn)
            return;

        if (sprite != atom) {
            if (drawn.Width <= camera.IconSize / 4) {
                var along = (quad.Corners[0].X + quad.Corners[1].X) / 2 - shift.X;
                shift.X += along;
                QueueSheet(outward, middle + (Vector2)toRight * along);
            }

            return;
        }

        DrawThickness(quad, atom, drawn, facing);
        return;

        void QueueSheet(Vector2 along, Vector2 foot) {
            for (var i = 0; i < 4; i++) {
                var offset = quad.Corners[i] - shift;
                batch.World[i] = new Vector3(foot + along * offset.X, offset.Y);
            }

            batch.QueueWhole(quad);
        }
    }

    /// <summary>
    /// Draws the top rows of a fence's sprite on top of it, as wide as the fence is thick, so it shows from its end too, and
    /// its first columns across an end that doesn't go on
    /// </summary>
    /// <param name="quad">The fence's own sprite</param>
    /// <param name="atom">The fence</param>
    /// <param name="drawn">The pixels that are drawn in its sprite</param>
    /// <param name="facing">The edge of its tile it's on, as <see cref="View3DTurn.FacingOf"/></param>
    private void DrawThickness(SpriteQuad quad, RendererMetaData atom, UIBox2i drawn, int facing) {
        var outward = View3DTurn.FacingStep(facing);
        var toRight = new Vector2i(-outward.Y, outward.X);
        var middle = atom.View3D.Ground;
        var top = (quad.Size.Y - drawn.Top) / camera.IconSize;
        var half = (Vector2)outward * (Thickness / 2);
        Vector2 left = AlongAt(drawn.Left), right = AlongAt(drawn.Right);
        var postWidth = Math.Min(Thickness * camera.IconSize, drawn.Width);

        // The far end first, then the top, then the near end
        var leftIsNear = Vector2.Dot(left - right, camera.Forward) < 0;
        QueueEnd(!leftIsNear);

        var rows = atom.MainIcon!.DMI!.CountFullRows((AtlasTexture)quad.Texture, drawn, (int)(Thickness * camera.IconSize));
        batch.SetCorner(0, new Vector3(left + half, top), UVAt(drawn.Left, drawn.Top + rows));
        batch.SetCorner(1, new Vector3(right + half, top), UVAt(drawn.Right, drawn.Top + rows));
        batch.SetCorner(2, new Vector3(right - half, top), UVAt(drawn.Right, drawn.Top));
        batch.SetCorner(3, new Vector3(left - half, top), UVAt(drawn.Left, drawn.Top));
        batch.Queue(quad);
        QueueEnd(leftIsNear);
        return;

        Vector2 AlongAt(float column) => middle + (Vector2)toRight * (column / camera.IconSize - 0.5f);

        // Pixels count down from the icon's top
        Vector2 UVAt(float column, float row) => quad.CornerUVs[3] +
            (quad.CornerUVs[2] - quad.CornerUVs[3]) * (column / quad.Size.X) + (quad.CornerUVs[0] - quad.CornerUVs[3]) * (row / quad.Size.Y);

        void QueueEnd(bool isLeft) {
            if (tiles.FenceEdges.Contains((atom.View3D.AtomTile + (isLeft ? -toRight : toRight), facing)))
                return;

            var end = isLeft ? left : right;
            var from = isLeft ? drawn.Left : drawn.Right - postWidth;
            batch.SetCorner(0, new Vector3(end - half, 0), UVAt(from, drawn.Bottom));
            batch.SetCorner(1, new Vector3(end + half, 0), UVAt(from + postWidth, drawn.Bottom));
            batch.SetCorner(2, new Vector3(end + half, top), UVAt(from + postWidth, drawn.Top));
            batch.SetCorner(3, new Vector3(end - half, top), UVAt(from, drawn.Top));
            batch.Queue(quad);
        }
    }
}
