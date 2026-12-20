using OpenDreamShared.Dream;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws walls cut in half along a diagonal (<see cref="View3DBox.Half"/>), and the light on them
/// </summary>
internal sealed class HalfWallDrawer(QuadBatch batch, View3DCamera camera, ClientView3DRulesManager rules, View3DTiles tiles, BoxSides sides,
    TileLighting lighting) {
    /// <summary>
    /// How far into a half wall's sprite its cut side shows, from the diagonal, in pixels along its other sides
    /// </summary>
    private const float CutDepth = 20f;

    /// <summary>
    /// Draws a wall cut in half along a diagonal, or the light on one. Each side at the right angle shows the sprite's
    /// row or column along it, carried down, and the cut shows the sprite from the diagonal in, which matches how walls'
    /// sprites look. Light on the open half is on the ground.
    /// </summary>
    public void Draw(SpriteQuad quad) {
        var sprite = quad.Sprite;
        var light = sprite.View3D.Kind == View3DKind.BlockLight || sprite.Plane >= tiles.LightingPlane;
        var tile = sprite.View3D.AtomTile;
        var origin = sprite.View3D.AtomBase;
        var height = rules.Current.WallHeight;
        var pixel = 1f / camera.IconSize;
        var toCorner = new Vector2((sprite.View3D.HalfCorner & AtomDirection.East) != 0 ? 1 : -1,
            (sprite.View3D.HalfCorner & AtomDirection.North) != 0 ? 1 : -1);
        var center = origin + new Vector2(0.5f);
        var corner = center + toCorner / 2;
        var opposite = center - toCorner / 2;
        var alongX = new Vector2(opposite.X, corner.Y); // The corners between them, next to the cut
        var alongY = new Vector2(corner.X, opposite.Y);
        var halfPixel = toCorner * (pixel / 2);

        // The sides at the right angle
        var beside = tile + new Vector2i((int)toCorner.X, 0);
        if ((corner.X - camera.Position.X) * toCorner.X < 0 && !sides.IsHidden(tile, beside)) {
            var x = light && lighting.FacesSpace(beside) ? center.X : corner.X - halfPixel.X;

            QueueSide(alongY, corner, UVAt(alongY with { X = x }), UVAt(corner with { X = x }), null, null);
        }

        beside = tile + new Vector2i(0, (int)toCorner.Y);
        if ((corner.Y - camera.Position.Y) * toCorner.Y < 0 && !sides.IsHidden(tile, beside)) {
            var y = light && lighting.FacesSpace(beside) ? center.Y : corner.Y - halfPixel.Y;

            QueueSide(alongX, corner, UVAt(alongX with { Y = y }), UVAt(corner with { Y = y }), null, null);
        }

        var seesCut = Vector2.Dot(camera.GroundPosition - center, toCorner) < 0;
        if (seesCut) {
            if (light) {
                // The pixels one in from the diagonal, through their middles
                QueueSide(alongX, alongY, UVAt(alongX + new Vector2(3 * halfPixel.X, -halfPixel.Y)),
                    UVAt(alongY + new Vector2(-halfPixel.X, 3 * halfPixel.Y)), null, null);
            } else {
                // From the pixels along the diagonal at the top, into the wall
                var topX = alongX + halfPixel with { Y = -halfPixel.Y };
                var topY = alongY + halfPixel with { X = -halfPixel.X };
                var into = CutDepth * pixel;

                QueueSide(alongX, alongY, UVAt(topX with { X = topX.X + toCorner.X * into }),
                    UVAt(topY with { Y = topY.Y + toCorner.Y * into }), UVAt(topX), UVAt(topY));
            }
        }

        if (!light) {
            for (var i = 0; i < 4; i++)
                batch.World[i] = new Vector3(quad.Corners[i], height);

            batch.QueueWhole(quad);
            return;
        }

        QueueTriangle(alongX, corner, alongY, height);
        if (seesCut) // Otherwise the wall hides it
            QueueTriangle(alongX, alongY, opposite, 0);

        return;

        void QueueSide(Vector2 from, Vector2 to, Vector2 fromBottom, Vector2 toBottom, Vector2? fromTop, Vector2? toTop) {
            batch.SetCorner(0, new Vector3(from, 0), fromBottom);
            batch.SetCorner(1, new Vector3(to, 0), toBottom);
            batch.SetCorner(2, new Vector3(to, height), toTop ?? toBottom);
            batch.SetCorner(3, new Vector3(from, height), fromTop ?? fromBottom);
            batch.Queue(quad);
        }

        void QueueTriangle(Vector2 a, Vector2 b, Vector2 c, float z) {
            batch.SetCorner(0, new Vector3(a, z), UVAt(a));
            batch.SetCorner(1, new Vector3(b, z), UVAt(b));
            batch.SetCorner(2, new Vector3(c, z), UVAt(c));
            batch.SetCorner(3, batch.World[2], batch.UV[2]);
            batch.Queue(quad);
        }

        // Where a point of the map is in the sprite, drawn flat in 2D
        Vector2 UVAt(Vector2 map) {
            var across = (map - quad.Corners[0]) / (quad.Corners[2] - quad.Corners[0]);

            return quad.CornerUVs[0] + (quad.CornerUVs[2] - quad.CornerUVs[0]) * across;
        }
    }
}
