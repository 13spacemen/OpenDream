using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws what stands across the middle of its tile (<see cref="View3DKind.Grating"/>): grilles, and curtains without 3D
/// textures. Also the lighting on curtains.
/// </summary>
internal sealed class GratingDrawer(QuadBatch batch, View3DCamera camera, View3DRules rules, View3DTiles tiles) {
    /// <summary>
    /// How high curtains are, as their sprite is, and how thick their lighting takes them to be, in tiles
    /// </summary>
    private const float CurtainHeight = 1f, CurtainThickness = 4f / 32;

    /// <summary>
    /// Draws a sprite of a grating, standing on the line across the middle of its tile towards the boxes and gratings
    /// beside it. At a corner, it stands on both lines, only as far as what it joins. On its own, it stands across the
    /// way the camera looks. A curtain stands on the one line it runs along.
    /// </summary>
    public void Draw(SpriteQuad quad) {
        var sprite = quad.Sprite;
        var source = quad.Source;
        var height = rules.WallHeight;
        if (sprite.View3D.Atom is { } atom && rules.Curtains.Matches(atom)) {
            height = CurtainHeight;
            QueueStanding(!tiles.CurtainRunsNorthSouth(sprite.View3D.AtomTile), 0f, 1f);
            return;
        }

        // Grilles are drawn with black between their bars
        if (sprite.MainIcon?.DMI is { } dmi && dmi.Texture == source)
            source = dmi.GetTextureWithoutBlack();

        var tile = sprite.View3D.AtomTile;
        bool east = Joins(1, 0), west = Joins(-1, 0), north = Joins(0, 1), south = Joins(0, -1);
        bool eastWest = east || west, northSouth = north || south;

        if (eastWest && northSouth) {
            QueueStanding(true, west ? 0f : 0.5f, east ? 1f : 0.5f);
            QueueStanding(false, south ? 0f : 0.5f, north ? 1f : 0.5f);
        } else {
            QueueStanding(eastWest || (!northSouth && MathF.Abs(camera.Forward.Y) >= MathF.Abs(camera.Forward.X)), 0f, 1f);
        }

        return;

        bool Joins(int x, int y) => tiles.HasBoxOrGrating(tile + new Vector2i(x, y));

        // The sprite's columns from one point along the line to another, and its rows from the ground to the top
        void QueueStanding(bool alongX, float from, float to) {
            for (var i = 0; i < 4; i++) {
                var along = i is 0 or 3 ? from : to;
                var up = i < 2 ? 0f : 1f;
                var ground = sprite.View3D.AtomBase + (alongX ? new Vector2(along, 0.5f) : new Vector2(0.5f, along));

                batch.SetCorner(i, new Vector3(ground, up * height), quad.UVAt(sprite.View3D.AtomBase + new Vector2(along, up)));
            }

            batch.Queue(source, quad.Shader, quad.Color);
        }
    }

    /// <summary>
    /// Draws a lighting sprite of a tile with a closed curtain: on the ground, and on the sides and top of the curtain
    /// </summary>
    public void DrawCurtainLight(SpriteQuad quad) {
        const float halfThickness = CurtainThickness / 2;

        var corner = quad.Sprite.View3D.AtomBase;
        var middle = corner + new Vector2(0.5f);
        var reach = tiles.CurtainRunsNorthSouth(quad.Sprite.View3D.AtomTile)
            ? new Vector2(halfThickness, 0.5f)
            : new Vector2(0.5f, halfThickness);
        Vector2 near = middle - reach, far = middle + reach;

        QueueFlat(corner, corner + Vector2.One, 0);
        if (camera.Position.Y > far.Y)
            QueueSide(far, new Vector2(near.X, far.Y));
        if (camera.Position.Y < near.Y)
            QueueSide(near, new Vector2(far.X, near.Y));
        if (camera.Position.X < near.X)
            QueueSide(new Vector2(near.X, far.Y), near);
        if (camera.Position.X > far.X)
            QueueSide(new Vector2(far.X, near.Y), far);
        QueueFlat(near, far, CurtainHeight);
        return;

        void QueueSide(Vector2 left, Vector2 right) {
            batch.SetCorner(0, new Vector3(left, 0), quad.UVAt(left));
            batch.SetCorner(1, new Vector3(right, 0), quad.UVAt(right));
            batch.SetCorner(2, new Vector3(right, CurtainHeight), quad.UVAt(right));
            batch.SetCorner(3, new Vector3(left, CurtainHeight), quad.UVAt(left));
            batch.Queue(quad);
        }

        void QueueFlat(Vector2 bottomLeft, Vector2 topRight, float height) {
            batch.SetCorner(0, new Vector3(bottomLeft, height), quad.UVAt(bottomLeft));
            batch.SetCorner(1, new Vector3(topRight.X, bottomLeft.Y, height), quad.UVAt(new Vector2(topRight.X, bottomLeft.Y)));
            batch.SetCorner(2, new Vector3(topRight, height), quad.UVAt(topRight));
            batch.SetCorner(3, new Vector3(bottomLeft.X, topRight.Y, height), quad.UVAt(new Vector2(bottomLeft.X, topRight.Y)));
            batch.Queue(quad);
        }
    }
}
