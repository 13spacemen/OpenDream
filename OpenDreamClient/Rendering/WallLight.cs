using JetBrains.Annotations;

namespace OpenDreamClient.Rendering;

/// <summary>
/// Which sides and corners of a wall it shows the light beside, for lightmap.swsl
/// </summary>
internal static class WallLight {
    /// <summary>
    /// Added to the number of a side for a corner it stands for, see <see cref="SidesOf"/>. As in lightmap.swsl.
    /// </summary>
    public const float Corner = 2;

    /// <summary>
    /// The light a wall shows, as a color that isn't one. Red, green, blue and alpha stand for its south, north, west and
    /// east sides, and how much each counts from 0 to 1. They also stand for its south-west, south-east, north-west and
    /// north-east corners, with <see cref="Corner"/> added for each that counts.
    /// </summary>
    /// <param name="wall">The wall</param>
    /// <param name="eye">Where it's seen from</param>
    /// <param name="seeTurfs">The eye sees every turf, whatever is in the way</param>
    /// <param name="isSeen">Whether a tile next to the wall is seen, and isn't a wall itself</param>
    public static Color SidesOf(Vector2i wall, Vector2 eye, bool seeTurfs, [InstantHandle] Func<Vector2i, bool> isSeen) {
        var south = isSeen(wall + new Vector2i(0, -1));
        var north = isSeen(wall + new Vector2i(0, 1));
        var west = isSeen(wall + new Vector2i(-1, 0));
        var east = isSeen(wall + new Vector2i(1, 0));

        if (seeTurfs) {
            // Both sides of the wall are seen, so it's lit from both. Nothing here may depend on where the eye is: the light
            // would move along with it. A corner counts where no side next to it does, so the light goes on from the wall on
            // either side of it without an edge.
            return new Color(
                (south ? 1 : 0) + (!south && !west && IsCornerSeen(0) ? Corner : 0),
                (north ? 1 : 0) + (!south && !east && IsCornerSeen(1) ? Corner : 0),
                (west ? 1 : 0) + (!north && !west && IsCornerSeen(2) ? Corner : 0),
                (east ? 1 : 0) + (!north && !east && IsCornerSeen(3) ? Corner : 0));
        }

        // A side the player is level with doesn't count for much, so nothing jumps as they walk past it
        var sides = new Color(
            south ? Math.Clamp((wall.Y - eye.Y) * 2, 0.02f, 1) : 0,
            north ? Math.Clamp((eye.Y - wall.Y - 1) * 2, 0.02f, 1) : 0,
            west ? Math.Clamp((wall.X - eye.X) * 2, 0.02f, 1) : 0,
            east ? Math.Clamp((eye.X - wall.X - 1) * 2, 0.02f, 1) : 0);
        if (south || north || west || east)
            return sides;

        // The corner of a room. The one nearest the player, if there are several.
        var nearest = float.MaxValue;
        for (var i = 0; i < 4; i++) {
            var distance = (wall + new Vector2(i & 1, i >> 1) - eye).LengthSquared();
            if (distance >= nearest || !IsCornerSeen(i))
                continue;

            nearest = distance;
            sides = new Color(i == 0 ? Corner : 0, i == 1 ? Corner : 0, i == 2 ? Corner : 0, i == 3 ? Corner : 0);
        }

        return sides;

        bool IsCornerSeen(int corner) => isSeen(wall + new Vector2i((corner & 1) * 2 - 1, (corner >> 1) * 2 - 1));
    }
}
