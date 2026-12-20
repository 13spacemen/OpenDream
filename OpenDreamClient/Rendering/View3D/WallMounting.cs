using OpenDreamShared.Dream;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Hangs cards flat against the side of the wall, window or door they're on: APCs, signs, cameras
/// </summary>
internal sealed class WallMounting(View3DCamera camera, View3DTiles tiles) {
    /// <summary>
    /// How far into a box's tile a card's foot has to be to hang on that box, in tiles. Wall-mounted things are offset a
    /// whole tile or 24 pixels of 32; things merely nudged towards a wall shouldn't stick to it.
    /// </summary>
    private const float Depth = 0.2f;

    /// <summary>
    /// How far off a box's side what hangs on it is, in tiles
    /// </summary>
    private const float Gap = 0.02f;

    /// <summary>
    /// The way to the tile next to its own that a card's pixel offset moves it onto, if it does
    /// </summary>
    /// <param name="into">Where it stands, from its own tile's bottom-left corner</param>
    public static Vector2i StepOffTile(Vector2 into) {
        return new Vector2i(
            into.X > 1 + Depth ? 1 : into.X < -Depth ? -1 : 0,
            into.Y > 1 + Depth ? 1 : into.Y < -Depth ? -1 : 0);
    }

    /// <summary>
    /// Hangs a card on the side of a box if it stands in that box: pixel offset onto the wall next to it (an APC, a
    /// fire alarm), or on a wall's or window's own tile (a sign), where it goes on the side facing the camera. So does
    /// what's drawn on the edge of its tile next to the box (<see cref="FindWallDrawnOn"/>). What's on an airlock's tile
    /// but offset onto the wall beside it hangs as it would on the wall's own tile, rather than in the doorway.
    /// </summary>
    public void Mount(RendererMetaData sprite) {
        var tile = sprite.View3D.AtomTile;
        var into = sprite.View3D.Ground - sprite.View3D.AtomBase;
        if (IsInDoorway(sprite, into))
            return;

        var step = StepOffTile(into);
        if (step == Vector2i.Zero && !tiles.IsSolid(tile)) {
            step = FindWallDrawnOn(sprite);
            if (!tiles.HasBoxOrGrating(tile + step))
                step = Vector2i.Zero;
        }

        if (step == Vector2i.Zero) {
            if (tiles.IsSolid(tile) || (sprite.View3D.HangsOnWindow && (tiles.Windows.Contains(tile) || tiles.Gratings.Contains(tile))))
                MountOnOwnTile(sprite, tile, sprite.View3D.AtomBase);
        } else if (tiles.Doors.ContainsKey(tile) && tiles.IsWall(tile + step)) {
            MountOnOwnTile(sprite, tile + step, sprite.View3D.AtomBase + step);
        } else if (tiles.HasBoxOrGrating(tile + step)) {
            MountOnNextTile(sprite, step, into);
        }
    }

    /// <summary>
    /// Whether a card is in a door, as it's drawn under the door in 2D, rather than on it
    /// </summary>
    private bool IsInDoorway(RendererMetaData sprite, Vector2 into) {
        return into is { X: >= 0 and <= 1, Y: >= 0 and <= 1 } && sprite.View3D.Atom is { } atom &&
               tiles.Doors.TryGetValue(sprite.View3D.AtomTile, out var door) &&
               (atom.Plane < door.Plane || (atom.Plane == door.Plane && atom.Layer < door.Layer));
    }

    /// <summary>
    /// Hangs a card on the box on a tile next to its own, on the side it went in through the most
    /// </summary>
    private static void MountOnNextTile(RendererMetaData sprite, Vector2i step, Vector2 into) {
        var overX = step.X > 0 ? into.X - 1 : -into.X;
        var overY = step.Y > 0 ? into.Y - 1 : -into.Y;
        var normal = step.X != 0 && (step.Y == 0 || overX >= overY) ? new Vector2i(-step.X, 0) : new Vector2i(0, -step.Y);

        Hang(sprite, sprite.View3D.AtomBase, normal, inside: true);
    }

    /// <summary>
    /// Hangs a card on the box on a tile: on the side its dir points out of (a camera, a sign), so it stays put as the
    /// camera turns, else on the side facing the camera
    /// </summary>
    private void MountOnOwnTile(RendererMetaData sprite, Vector2i tile, Vector2 corner) {
        var normal = View3DTurn.StepOf(sprite.MainIcon?.Direction ?? AtomDirection.None);

        if (normal == Vector2i.Zero || tiles.IsSolid(tile + normal) || tiles.Boxes.Contains(tile + normal)) {
            normal = MathF.Abs(camera.Forward.X) > MathF.Abs(camera.Forward.Y)
                ? new Vector2i(-MathF.Sign(camera.Forward.X), 0)
                : new Vector2i(0, -MathF.Sign(camera.Forward.Y));
        }

        Hang(sprite, corner, normal, inside: false);
    }

    /// <param name="sprite">The card</param>
    /// <param name="corner">The bottom-left corner of a tile</param>
    /// <param name="normal">Out of the box's side</param>
    /// <param name="inside">It's on the edge of that tile opposite the normal, for a box on the next tile, rather than on
    /// the outside of a box on that tile</param>
    private static void Hang(RendererMetaData sprite, Vector2 corner, Vector2i normal, bool inside) {
        var ground = sprite.View3D.Ground;
        if (normal.X != 0)
            ground.X = EdgeOf(corner.X, normal.X);
        else
            ground.Y = EdgeOf(corner.Y, normal.Y);

        sprite.View3D.Kind = View3DKind.Mounted;
        sprite.View3D.Ground = ground;
        sprite.View3D.MountNormal = normal;
        return;

        float EdgeOf(float start, int outward) {
            if (inside)
                return outward < 0 ? start + 1 - Gap : start + Gap;

            return outward > 0 ? start + 1 + Gap : start - Gap;
        }
    }

    /// <summary>
    /// The way to the wall that what's on a card is fixed to, if its sprite shows it on that edge of its tile or beyond:
    /// it's moved most of the way there by its pixel offset (an air alarm), or it's drawn on the edge its dir points to or
    /// away from (a light, a shower)
    /// </summary>
    private Vector2i FindWallDrawnOn(RendererMetaData sprite) {
        if (sprite.View3D.Atom is not { MainIcon: { DMI: { } dmi } icon } atom)
            return Vector2i.Zero;

        var offset = atom.Position - atom.View3D.AtomBase;
        if (MathF.Abs(offset.X) > 0.5f || MathF.Abs(offset.Y) > 0.5f) {
            if (dmi.GetFilledPixels(icon.IconState, icon.Direction, new UIBox2i(Vector2i.Zero, dmi.IconSize)) is not { } drawn)
                return Vector2i.Zero;

            var middle = offset +
                         new Vector2(drawn.Left + drawn.Right, 2 * dmi.IconSize.Y - drawn.Top - drawn.Bottom) / (2f * camera.IconSize);
            return new Vector2i(
                offset.X > 0.5f && middle.X > 1 ? 1 : offset.X < -0.5f && middle.X < 0 ? -1 : 0,
                offset.Y > 0.5f && middle.Y > 1 ? 1 : offset.Y < -0.5f && middle.Y < 0 ? -1 : 0);
        }

        return View3DTurn.StepOf(icon.Direction) * dmi.GetEdgeFaced(icon.IconState);
    }
}
