using OpenDreamClient.Resources.ResourceTypes;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws the boxes that show their whole sprite on the top and on each side (<see cref="View3DBox.Wall"/>), and spreads
/// lighting over those
/// </summary>
internal sealed class WallDrawer(QuadBatch batch, ClientView3DRulesManager rules, View3DTiles tiles, BoxSides sides,
    TileLighting lighting) {
    /// <summary>
    /// What's in the middle of a box's sprite is glass if it's less opaque than this
    /// </summary>
    private const float WindowAlpha = 0.75f;

    public void Draw(SpriteQuad quad) {
        var sprite = quad.Sprite;
        var corner = sprite.View3D.AtomBase;
        var tile = sprite.View3D.AtomTile;
        var isLight = sprite.View3D.Kind == View3DKind.BlockLight;
        var (joined, turns) = isLight ? default : FindSides(quad);

        // Each side's sprite reads left to right to someone facing it
        foreach (var outward in BoxSides.Steps) {
            if (!sides.IsSeen(tile, corner, outward))
                continue;

            if (isLight)
                QueueLight(quad, outward);
            else
                QueueSide(quad, outward, joined, turns);
        }

        for (var i = 0; i < 4; i++)
            batch.World[i] = new Vector3(quad.Corners[i], rules.Current.WallHeight);

        batch.QueueWhole(quad);
    }

    /// <summary>
    /// Works out what the sides of a wall show
    /// </summary>
    /// <returns>
    /// The sprites for its sides that join up with what's beside them, if its icon has some. Otherwise, whether its own is
    /// turned on each side, with the edge the side is on at the bottom: a framed window that doesn't say what it joins up
    /// with. Its frame then goes on into the next window's from every side.
    /// </returns>
    private static (DMIResource.WallSides? Joined, bool Turns) FindSides(SpriteQuad quad) {
        var sprite = quad.Sprite;
        if (sprite != sprite.View3D.Atom || sprite.MainIcon is not { DMI: { } dmi } icon || dmi.Texture != quad.Source)
            return default;

        var iconState = sprite.Flick?.IconState ?? icon.IconState;
        if (dmi.GetWallSides(iconState) is { } joined)
            return (joined, false);

        return (null, dmi.GetPixel(iconState, icon.Direction, dmi.IconSize / 2) is { A: > 0 and < WindowAlpha });
    }

    private void QueueSide(SpriteQuad quad, Vector2i outward, DMIResource.WallSides? joined, bool turns) {
        var corner = quad.Sprite.View3D.AtomBase;
        var tile = quad.Sprite.View3D.AtomTile;
        var toRight = new Vector2i(-outward.Y, outward.X); // Of someone facing it
        var left = corner + new Vector2(0.5f) + (Vector2)(outward - toRight) / 2;

        for (var i = 0; i < 4; i++) {
            var offset = quad.Corners[i] - corner;
            if (turns) {
                var middle = offset - new Vector2(0.5f);
                offset = new Vector2(0.5f + Vector2.Dot(middle, toRight), 0.5f - Vector2.Dot(middle, outward));
            }

            batch.World[i] = new Vector3(left + (Vector2)toRight * offset.X, offset.Y * rules.Current.WallHeight);
        }

        if (joined?.Frames[(Joins(-toRight) ? 1 : 0) | (Joins(toRight) ? 2 : 0)] is { } frame) {
            SourceTexture.Find(frame, out var frameUV);
            SpriteQuad.SetCornerUVs(batch.UV, frameUV);
            batch.Queue(quad);
        } else {
            batch.QueueWhole(quad);
        }

        return;

        // The side goes on past its edge, unless a wall coming out of the one beside it ends it there
        bool Joins(Vector2i beside) => (joined.Joins & View3DTurn.DirectionOf(beside)) != 0 && !tiles.IsWall(tile + beside + outward);
    }

    /// <summary>
    /// Lights one side of a box with the edge of its tile's lighting sprite nearest that side, the same from the ground to
    /// the top
    /// </summary>
    private void QueueLight(SpriteQuad quad, Vector2i outward) {
        var (first, second) = FindEdge(quad.Corners, outward);
        var firstUV = quad.CornerUVs[first];
        var secondUV = quad.CornerUVs[second];
        if (lighting.FacesSpace(quad.Sprite.View3D.AtomTile + outward)) {
            // With the middle of the box's tile instead, halfway to the opposite edge. Its corners are next to these ones,
            // going round the quad.
            firstUV = Vector2.Lerp(firstUV, quad.CornerUVs[(second + 2) % 4], 0.5f);
            secondUV = Vector2.Lerp(secondUV, quad.CornerUVs[(first + 2) % 4], 0.5f);
        }

        // Half a texel in from the edge, so it doesn't pick up the next icon in the atlas
        var inset = 1f / Math.Max(1f, MathF.Max(quad.UV.Width * quad.Source.Width, quad.UV.Height * quad.Source.Height));
        firstUV = Vector2.Lerp(firstUV, quad.UV.Center, inset);
        secondUV = Vector2.Lerp(secondUV, quad.UV.Center, inset);

        var firstGround = OnSide(quad.Corners[first]);
        var secondGround = OnSide(quad.Corners[second]);
        var up = new Vector3(0, 0, rules.Current.WallHeight);
        batch.SetCorner(0, firstGround, firstUV);
        batch.SetCorner(1, secondGround, secondUV);
        batch.SetCorner(2, secondGround + up, secondUV);
        batch.SetCorner(3, firstGround + up, firstUV);
        batch.Queue(quad);
        return;

        // Where a corner of the sprite meets the side, on the ground
        Vector3 OnSide(Vector2 point) {
            var corner = quad.Sprite.View3D.AtomBase;

            return outward.X != 0
                ? new Vector3(outward.X > 0 ? corner.X + 1 : corner.X, point.Y, 0)
                : new Vector3(point.X, outward.Y > 0 ? corner.Y + 1 : corner.Y, 0);
        }
    }

    /// <summary>
    /// The two corners of a quad that are furthest in a direction
    /// </summary>
    private static (int First, int Second) FindEdge(Vector2[] corners, Vector2i towards) {
        int first = -1, second = -1;
        for (var i = 0; i < 4; i++) {
            if (first == -1 || IsFurther(i, first)) {
                second = first;
                first = i;
            } else if (second == -1 || IsFurther(i, second)) {
                second = i;
            }
        }

        return (first, second);

        bool IsFurther(int a, int b) => Along(corners[a]) > Along(corners[b]);

        float Along(Vector2 corner) => towards.X != 0 ? corner.X * towards.X : corner.Y * towards.Y;
    }
}
