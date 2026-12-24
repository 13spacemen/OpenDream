namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Which sides of the boxes on tiles need drawing
/// </summary>
internal sealed class BoxSides(View3DCamera camera, View3DTiles tiles, Fog fog) {
    /// <summary>
    /// The steps to the tiles on each side of one: west, east, south and north. The sides the camera sees never cover each
    /// other, so their order doesn't matter.
    /// </summary>
    public static readonly Vector2i[] Steps = [new(-1, 0), new(1, 0), new(0, -1), new(0, 1)];

    /// <summary>
    /// Whether the camera sees the side of a tile's box towards the next tile
    /// </summary>
    /// <param name="tile">The tile</param>
    /// <param name="corner">Its bottom-left corner, in map coordinates</param>
    /// <param name="outward">The step to the next tile</param>
    public bool IsSeen(Vector2i tile, Vector2 corner, Vector2i outward) {
        var isFacing = outward.X != 0
            ? outward.X < 0 ? camera.Position.X < corner.X : camera.Position.X > corner.X + 1
            : outward.Y < 0 ? camera.Position.Y < corner.Y : camera.Position.Y > corner.Y + 1;

        return isFacing && !IsHidden(tile, tile + outward);
    }

    /// <summary>
    /// Whether the side of a door model that faces the camera is hidden
    /// </summary>
    public bool IsFrontHidden(View3DSprite door) {
        var outward = View3DTurn.FacingStep(door.ModelFacing);
        if (Vector2.Dot(camera.GroundPosition - door.Ground, outward) < 0)
            outward = -outward;

        return IsHidden(door.AtomTile, door.AtomTile + outward);
    }

    /// <summary>
    /// Whether the side of a box towards the next tile is hidden by a box there. A wall's isn't by a see-through box, and
    /// none is by the open half of a half wall. Fog as high as a wall hides any.
    /// </summary>
    public bool IsHidden(Vector2i tile, Vector2i next) {
        if (tiles.HighFog.Contains(next) || fog.IsHighAgainst(tile, next))
            return true;
        if (!tiles.Boxes.Contains(next) || (!tiles.IsOpaque(next) && tiles.IsOpaque(tile)))
            return false;

        if (!tiles.HalfWalls.TryGetValue(next, out var half))
            return true;

        var towards = View3DTurn.DirectionOf(tile - next);

        return (half & towards) != 0;
    }
}
