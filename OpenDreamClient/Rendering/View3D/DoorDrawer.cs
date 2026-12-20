using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Draws doors (<see cref="View3DBox.Door"/>): their whole sprite on the two sides people go through, so they don't look like
/// more doors from the other sides and the top
/// </summary>
internal sealed class DoorDrawer(QuadBatch batch, View3DCamera camera, ClientView3DRulesManager rules, View3DTiles tiles, BoxSides sides) {
    /// <summary>
    /// The column of a door's sprite that's carried across the sides people don't go through, in pixels from its left
    /// </summary>
    private const float SideColumn = 0.5f;

    /// <summary>
    /// The side people go through that faces the camera. A door may be several tiles wide.
    /// </summary>
    /// <param name="Left">Its left end, on the ground</param>
    /// <param name="Right">The way to its right, for someone facing it</param>
    /// <param name="Through">The way to the other side of the door</param>
    /// <param name="Outward">The step to the tile in front of it</param>
    /// <param name="LeftTile">The tile to the left of the door</param>
    /// <param name="RightTile">The tile to the right of the door</param>
    /// <param name="Width">How wide it is, in tiles</param>
    private readonly record struct Front(Vector2 Left, Vector2 Right, Vector2 Through, Vector2i Outward, Vector2i LeftTile,
        Vector2i RightTile, int Width);

    private readonly Vector3[] _jamb = new Vector3[4];

    /// <summary>
    /// Whether a door several tiles wide goes from west to east. It does unless its icon has room for one going north and
    /// that's its dir.
    /// </summary>
    public static bool IsWideEastWest(RendererMetaData? door, float iconHeight, int iconSize) {
        return iconHeight <= iconSize || door?.MainIcon?.Direction is not (AtomDirection.North or AtomDirection.South);
    }

    /// <summary>
    /// The heading that shows a door's sprite upright. If it has one for each dir, it's on its side for some of them: east
    /// and west if it's a tile wide (shutters), north and south if it's wider.
    /// </summary>
    public static int HeadingOf(DreamIcon icon, int iconSize) {
        var facing = View3DTurn.FacingOf(icon.Direction);

        return icon.DMI?.IconSize.X > iconSize ? (facing + 1) % 4 : facing;
    }

    /// <summary>
    /// Draws a sprite of a door: on the side people go through that faces the camera. The door's own sprite also has its
    /// edge carried across its ends, a row near its edge carried across its top, so that looks like the top of the door
    /// instead of a second door lying on it, and the edges of the gap in the middle carried through it as it opens.
    /// </summary>
    public void Draw(SpriteQuad quad) {
        var front = FindFront(quad);
        var isDoor = quad.Sprite == quad.Sprite.View3D.Atom;
        var topRow = 2;

        if (isDoor) {
            QueueGap(quad, front, ref topRow);
            QueueEnd(quad, front);
        }

        QueueFront(quad, front, isDoor);
        if (isDoor)
            QueueTop(quad, front, topRow);
    }

    private Front FindFront(SpriteQuad quad) {
        var tile = quad.Sprite.View3D.AtomTile;
        var corner = quad.Sprite.View3D.AtomBase;
        var width = Math.Max(1, (int)MathF.Round(quad.Size.X / camera.IconSize));
        var passesNorthSouth = width > 1
            ? IsWideEastWest(quad.Sprite.View3D.Atom, quad.Size.Y, camera.IconSize)
            : tiles.PassesNorthSouth(tile);
        var outward = passesNorthSouth
            ? new Vector2i(0, camera.Position.Y > corner.Y + 0.5f ? 1 : -1)
            : new Vector2i(camera.Position.X > corner.X + 0.5f ? 1 : -1, 0);
        var toRight = new Vector2i(-outward.Y, outward.X);
        var left = corner + new Vector2(0.5f) + (outward - (Vector2)toRight) / 2;

        // The door's own tile is the one furthest west or south
        return toRight.X + toRight.Y < 0
            ? new Front(left - (Vector2)toRight * (width - 1), toRight, -(Vector2)outward, outward, tile - toRight * width,
                tile + toRight, width)
            : new Front(left, toRight, -(Vector2)outward, outward, tile - toRight, tile + toRight * width, width);
    }

    /// <summary>
    /// How far along the door's front the camera is, in tiles from its left end
    /// </summary>
    private float CameraAlong(in Front front) {
        return Vector2.Dot(camera.GroundPosition - front.Left, front.Right);
    }

    /// <summary>
    /// Draws the edges of the gap that opens in the middle of a door, through it
    /// </summary>
    /// <param name="quad">The door's own sprite</param>
    /// <param name="front">The side it's on</param>
    /// <param name="topRow">Set to the row of the sprite its top shows</param>
    private void QueueGap(SpriteQuad quad, in Front front, ref int topRow) {
        if (quad.Texture is not AtlasTexture frame || quad.Sprite.MainIcon?.DMI is not { } dmi || dmi.Texture != quad.Source)
            return;

        topRow = dmi.GetDoorTopRow(frame);
        if (dmi.GetGap(frame) is not { } gap)
            return;

        var across = CameraAlong(front) * camera.IconSize;
        if (gap.Left > 0 && across > gap.Left)
            QueueAcross(quad, front, (float)gap.Left / camera.IconSize, gap.Left - 0.5f);
        if (gap.Right < quad.Size.X && across < gap.Right)
            QueueAcross(quad, front, (float)gap.Right / camera.IconSize, gap.Right + 0.5f);
    }

    /// <summary>
    /// Draws the end of a door the camera sees, if any
    /// </summary>
    private void QueueEnd(SpriteQuad quad, in Front front) {
        var across = CameraAlong(front);
        var tile = quad.Sprite.View3D.AtomTile;

        if (across < 0 && !sides.IsHidden(tile, front.LeftTile))
            QueueAcross(quad, front, 0, SideColumn);
        else if (across > front.Width && !sides.IsHidden(tile, front.RightTile))
            QueueAcross(quad, front, front.Width, quad.Size.X - SideColumn);
    }

    private void QueueFront(SpriteQuad quad, in Front front, bool isDoor) {
        var sprite = quad.Sprite;
        var tile = sprite.View3D.AtomTile;
        if (Vector2.Dot(camera.GroundPosition - front.Left, front.Outward) <= 0 || sides.IsHidden(tile, tile + front.Outward))
            return;

        for (var i = 0; i < 4; i++) {
            var offset = quad.Corners[i] - sprite.View3D.AtomBase;
            batch.World[i] = new Vector3(front.Left + front.Right * offset.X, offset.Y * rules.Current.WallHeight);
        }

        if (isDoor && front.Width > 1 && AtomShapes.IsOpen(sprite) && !AtomShapes.IsMovingDoor(sprite)) {
            // The edge of a middle panel that's slid up would hang in the air
            QueueJamb(quad, 0, 0.25f);
            QueueJamb(quad, 0.75f, 1);
        } else {
            batch.QueueWhole(quad);
        }
    }

    /// <summary>
    /// Queues the part of the front in <see cref="QuadBatch.World"/> from one fraction of the way along it to another
    /// </summary>
    private void QueueJamb(SpriteQuad quad, float from, float to) {
        var world = batch.World;
        var uvs = quad.CornerUVs;

        _jamb[0] = Vector3.Lerp(world[0], world[1], from);
        _jamb[1] = Vector3.Lerp(world[0], world[1], to);
        _jamb[2] = Vector3.Lerp(world[3], world[2], to);
        _jamb[3] = Vector3.Lerp(world[3], world[2], from);
        batch.UV[0] = Vector2.Lerp(uvs[0], uvs[1], from);
        batch.UV[1] = Vector2.Lerp(uvs[0], uvs[1], to);
        batch.UV[2] = Vector2.Lerp(uvs[3], uvs[2], to);
        batch.UV[3] = Vector2.Lerp(uvs[3], uvs[2], from);
        batch.Queue(quad.Source, quad.Shader, quad.Color, _jamb, batch.UV);
    }

    /// <summary>
    /// Queues a side from the front to the back this far along the door, which shows one column of the sprite all the way
    /// </summary>
    private void QueueAcross(SpriteQuad quad, in Front front, float along, float column) {
        var start = front.Left + front.Right * along;
        var end = start + front.Through;
        var bottomUV = Vector2.Lerp(quad.CornerUVs[0], quad.CornerUVs[1], column / quad.Size.X);
        var topUV = Vector2.Lerp(quad.CornerUVs[3], quad.CornerUVs[2], column / quad.Size.X);

        batch.SetCorner(0, new Vector3(start, 0), bottomUV);
        batch.SetCorner(1, new Vector3(end, 0), bottomUV);
        batch.SetCorner(2, new Vector3(end, rules.Current.WallHeight), topUV);
        batch.SetCorner(3, new Vector3(start, rules.Current.WallHeight), topUV);
        batch.Queue(quad);
    }

    private void QueueTop(SpriteQuad quad, in Front front, int topRow) {
        var height = rules.Current.WallHeight;
        var row = MathF.Min(topRow + 0.5f, quad.Size.Y - 0.5f) / quad.Size.Y;
        var leftUV = Vector2.Lerp(quad.CornerUVs[3], quad.CornerUVs[0], row);
        var rightUV = Vector2.Lerp(quad.CornerUVs[2], quad.CornerUVs[1], row);
        var right = front.Left + front.Right * front.Width;

        batch.SetCorner(0, new Vector3(front.Left, height), leftUV);
        batch.SetCorner(1, new Vector3(right, height), rightUV);
        batch.SetCorner(2, new Vector3(right + front.Through, height), rightUV);
        batch.SetCorner(3, new Vector3(front.Left + front.Through, height), leftUV);
        batch.Queue(quad);
    }
}
