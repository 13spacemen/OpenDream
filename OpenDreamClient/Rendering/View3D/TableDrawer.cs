using OpenDreamClient.Resources.ResourceTypes;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws tables (<see cref="View3DBox.Table"/>): the rows of a table's sprite above its front edge on its top, and the front
/// edge on each side the camera sees that isn't up against a wall or another table
/// </summary>
internal sealed class TableDrawer(QuadBatch batch, View3DCamera camera, ClientView3DRulesManager rules, View3DTiles tiles) {
    /// <summary>
    /// The part of a texture that shows the front of a table
    /// </summary>
    /// <param name="Source">The texture, see <see cref="SourceTexture"/></param>
    /// <param name="Left">The texture coordinate of its left end</param>
    /// <param name="Right">Of its right end</param>
    /// <param name="Bottom">Of its bottom</param>
    /// <param name="Top">Of its top</param>
    private readonly record struct Front(Texture Source, float Left, float Right, float Bottom, float Top) {
        public Front Mirrored => this with { Left = Right, Right = Left };
    }

    public void Draw(SpriteQuad quad) {
        var sprite = quad.Sprite;
        var table = sprite.View3D;
        var footprint = table.Footprint;
        float x0 = table.AtomBase.X + footprint.Left, x1 = table.AtomBase.X + footprint.Right;
        float y0 = table.AtomBase.Y + footprint.Bottom, y1 = table.AtomBase.Y + footprint.Top;

        var iconState = sprite.MainIcon?.IconState;
        var dmi = sprite == table.Atom ? sprite.MainIcon?.DMI : null;
        if (dmi?.GetTableSide(iconState, true, true) == null)
            dmi = null; // It has no fronts for tables that are joined to others
        var front = dmi == null ? FindFront(quad) : OwnFront(quad);

        // Each side's corners are from left to right to someone facing it. The end of the front at a front corner goes on both
        // sides that meet there, so its legs do.
        if (camera.Position.X < x0 && !IsCovered(footprint.Left <= 0, new Vector2i(-1, 0))) // West
            QueueSide(quad, new Vector2(x0, y1), new Vector2(x0, y0), JoinedFront(new Vector2i(0, -1)) ?? front.Mirrored);
        if (camera.Position.X > x1 && !IsCovered(footprint.Right >= 1, new Vector2i(1, 0))) // East
            QueueSide(quad, new Vector2(x1, y0), new Vector2(x1, y1), JoinedFront(new Vector2i(0, 1)) ?? front.Mirrored);
        if (camera.Position.Y < y0 && !IsCovered(footprint.Bottom <= 0, new Vector2i(0, -1))) // South
            QueueSide(quad, new Vector2(x0, y0), new Vector2(x1, y0), JoinedFront(new Vector2i(1, 0)) ?? front);
        if (camera.Position.Y > y1 && !IsCovered(footprint.Top >= 1, new Vector2i(0, 1))) // North
            QueueSide(quad, new Vector2(x1, y1), new Vector2(x0, y1), JoinedFront(new Vector2i(-1, 0)) ?? front.Mirrored);

        if (camera.Position.Z > rules.Current.TableHeight)
            QueueTop(quad);

        return;

        bool IsCovered(bool reachesEdge, Vector2i step) =>
            reachesEdge && (tiles.IsSolid(table.AtomTile + step) || tiles.IsTable(table.AtomTile + step));

        // The front of a table joined to the ones beside this side
        Front? JoinedFront(Vector2i toRight) => dmi == null ? null : FindJoinedFront(dmi, iconState,
            tiles.IsTable(table.AtomTile - toRight), tiles.IsTable(table.AtomTile + toRight));
    }

    /// <summary>
    /// The front in a table's own sprite: the rows below its top
    /// </summary>
    private Front OwnFront(SpriteQuad quad) {
        return FrontIn(quad.Source, quad.UV, quad.Size.Y, quad.Sprite.View3D.Footprint);
    }

    /// <summary>
    /// The front of a table whose icon has none for its sides: that of the table it's part of, which may be another one's
    /// sprite
    /// </summary>
    private Front FindFront(SpriteQuad quad) {
        var sprite = quad.Sprite;
        if (sprite != sprite.View3D.Atom || TableWithFront(sprite) is not { MainIcon: { DMI: { } dmi } icon } front || front == sprite ||
            dmi.GetState(icon.IconState)?.GetFrames(icon.Direction) is not { Length: > 0 } frames)
            return OwnFront(quad);

        return FrontIn(SourceTexture.Find(frames[0], out var uv), uv, dmi.IconSize.Y, front.View3D.Footprint);
    }

    private Front FrontIn(Texture source, Box2 uv, float iconHeight, Box2 footprint) {
        return new Front(source, uv.Left + uv.Width * footprint.Left, uv.Left + uv.Width * footprint.Right, uv.Bottom,
            uv.Bottom + uv.Height * Math.Clamp(rules.Current.TableFront / iconHeight, 0f, 1f));
    }

    /// <summary>
    /// The front of a table joined to others on its left or right, from its icon (<see cref="DMIResource.GetTableSide"/>)
    /// </summary>
    private Front? FindJoinedFront(DMIResource dmi, string? iconState, bool joinsLeft, bool joinsRight) {
        if (dmi.GetTableSide(iconState, joinsLeft, joinsRight) is not { } side ||
            dmi.GetState(side.IconState)?.GetFrames(side.Direction) is not { Length: > 0 } frames)
            return null;

        var size = dmi.IconSize;
        var rows = Math.Clamp(size.Y - rules.Current.TableFront, 1, size.Y);
        if (dmi.GetFilledPixels(side.IconState, side.Direction, new UIBox2i(0, 0, size.X, rows)) is not { } top)
            return null;

        var source = SourceTexture.Find(frames[0], out var uv);
        return new Front(source, uv.Left + uv.Width * top.Left / size.X, uv.Left + uv.Width * top.Right / size.X, uv.Bottom,
            uv.Top - uv.Height * rows / size.Y);
    }

    /// <summary>
    /// The table whose front edge goes on the sides of this one, if its icon has no front for them
    /// (<see cref="DMIResource.GetTableSide"/>). Where a table joins one to the south, its sprite shows
    /// more of its top in place of its front, so it's the last one it joins to the south.
    /// </summary>
    private RendererMetaData TableWithFront(RendererMetaData table) {
        for (var i = 0; i < View3DCamera.MaxRange * 2; i++) {
            if (table.MainIcon is not { DMI: { } dmi } icon)
                break;

            // Legs leave a gap in the middle of the bottom row
            var size = dmi.IconSize;
            var middle = new UIBox2i(size.X / 4, size.Y - 1, size.X - size.X / 4, size.Y);
            if (dmi.GetFilledPixels(icon.IconState, icon.Direction, middle) != middle ||
                !tiles.Tables.TryGetValue(table.View3D.AtomTile - new Vector2i(0, 1), out var next) || next.View3D.Box != View3DBox.Table)
                break;

            table = next;
        }

        return table;
    }

    private void QueueSide(SpriteQuad quad, Vector2 left, Vector2 right, Front front) {
        batch.SetCorner(0, new Vector3(left, 0), new Vector2(front.Left, front.Bottom));
        batch.SetCorner(1, new Vector3(right, 0), new Vector2(front.Right, front.Bottom));
        batch.SetCorner(2, new Vector3(right, rules.Current.TableHeight), new Vector2(front.Right, front.Top));
        batch.SetCorner(3, new Vector3(left, rules.Current.TableHeight), new Vector2(front.Left, front.Top));
        batch.Queue(front.Source, quad.Shader, quad.Color);
    }

    private void QueueTop(SpriteQuad quad) {
        var corner = quad.Sprite.View3D.AtomBase;
        var height = rules.Current.TableHeight;
        var edge = quad.UV.Bottom + quad.UV.Height * Math.Clamp(rules.Current.TableFront / quad.Size.Y, 0f, 1f);

        batch.SetCorner(0, new Vector3(corner.X, corner.Y, height), new Vector2(quad.UV.Left, edge));
        batch.SetCorner(1, new Vector3(corner.X + 1, corner.Y, height), new Vector2(quad.UV.Right, edge));
        batch.SetCorner(2, new Vector3(corner.X + 1, corner.Y + 1, height), quad.UV.TopRight);
        batch.SetCorner(3, new Vector3(corner.X, corner.Y + 1, height), quad.UV.TopLeft);
        batch.Queue(quad);
    }
}
