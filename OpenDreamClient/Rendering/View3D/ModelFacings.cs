namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Finds the way models face if their dir doesn't say (vgstation13's machines are all left facing south, whichever wall
/// they stand against), so that they face away from the wall behind them
/// </summary>
internal sealed class ModelFacings(View3DTiles tiles) {
    private static readonly int[] FacingPreference = [0, 2, 1, 3]; // South, north, west, east

    /// <summary>
    /// The way each model faces, this frame and the last one, as <see cref="View3DTurn.FacingOf"/>
    /// </summary>
    private Dictionary<EntityUid, (Vector2i Tile, int Facing, bool Moved)> _facings = new(), _facingsLast = new();

    /// <summary>
    /// Starts another frame
    /// </summary>
    public void Begin() {
        (_facings, _facingsLast) = (_facingsLast, _facings);
        _facings.Clear();
    }

    /// <summary>
    /// Forgets the last frame too
    /// </summary>
    public void Clear() {
        _facings.Clear();
        _facingsLast.Clear();
    }

    /// <summary>
    /// The way a model faces, as <see cref="View3DTurn.FacingOf"/>. Once it moves it keeps facing that way (a crate being
    /// pulled along a wall), unless that's into a wall.
    /// </summary>
    public int Find(EntityUid uid, Vector2i tile) {
        var keep = _facingsLast.TryGetValue(uid, out var last) && (last.Moved || last.Tile != tile) &&
                   !tiles.IsWall(tile + View3DTurn.FacingStep(last.Facing));
        var facing = keep ? last.Facing : FaceAwayFromWalls(tile);

        if (!keep)
            tiles.Machines.Add(tile);

        _facings[uid] = (tile, facing, keep);
        return facing;
    }

    /// <summary>
    /// The way a model on this tile faces if nothing else says, as <see cref="View3DTurn.FacingOf"/>: away from a wall behind it,
    /// else away from a window, else towards open floor, south first. One in a corner faces the room rather than the next
    /// one along the wall.
    /// </summary>
    private int FaceAwayFromWalls(Vector2i tile) {
        for (var pass = 0; pass < 4; pass++) {
            var nextToMachine = pass >= 2; // Only if there's no other way
            var fromWindow = pass % 2 == 1;

            foreach (var facing in FacingPreference) {
                var ahead = View3DTurn.FacingStep(facing);
                if (IsWallOrWindow(tile + ahead) || (!nextToMachine && tiles.MachinesLast.Contains(tile + ahead)))
                    continue;

                if (fromWindow ? IsWallOrWindow(tile - ahead) : tiles.IsWall(tile - ahead))
                    return facing;
            }
        }

        foreach (var facing in FacingPreference) {
            if (!tiles.IsWall(tile + View3DTurn.FacingStep(facing)))
                return facing;
        }

        return 0;

        bool IsWallOrWindow(Vector2i other) => tiles.IsWall(other) || tiles.FilledLast.Contains(other);
    }
}
