using System.Globalization;
using OpenDreamClient.Resources.ResourceTypes;
using OpenDreamShared.Dream;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Directions in the 3D view, and turning them a quarter turn at a time
/// </summary>
public static class View3DTurn {
    /// <summary>
    /// A number of quarter turns as 0 to 3
    /// </summary>
    public static int Wrap(int quarterTurns) => (quarterTurns % 4 + 4) % 4;

    /// <summary>
    /// Turns a direction clockwise as seen from above (north to east), or counterclockwise for negative turns.
    /// Up and down stay.
    /// </summary>
    public static AtomDirection TurnDirection(AtomDirection direction, int quarterTurns) {
        return (AtomDirection)TurnMask((int)direction, quarterTurns);
    }

    /// <summary>
    /// The direction of a step from one tile to another next to it
    /// </summary>
    public static AtomDirection DirectionOf(Vector2i step) {
        return (step.X > 0 ? AtomDirection.East : step.X < 0 ? AtomDirection.West : AtomDirection.None) |
               (step.Y > 0 ? AtomDirection.North : step.Y < 0 ? AtomDirection.South : AtomDirection.None);
    }

    /// <summary>
    /// Turns a bitmask of directions (north 1, south 2, east 4, west 8), as <see cref="TurnDirection"/>
    /// </summary>
    public static int TurnMask(int mask, int quarterTurns) {
        var cardinals = mask & 0xF;
        for (var i = Wrap(quarterTurns); i > 0; i--) {
            cardinals = ((cardinals & 1) != 0 ? 4 : 0) // North to east
                        | ((cardinals & 4) != 0 ? 2 : 0) // East to south
                        | ((cardinals & 2) != 0 ? 8 : 0) // South to west
                        | ((cardinals & 8) != 0 ? 1 : 0); // West to north
        }

        return (mask & ~0xF) | cardinals;
    }

    /// <summary>
    /// The heading (0 north, 1 east, 2 south, 3 west) that looks the way a direction points, if it's a cardinal one
    /// </summary>
    public static int? HeadingOf(AtomDirection direction) {
        return direction switch {
            AtomDirection.North => 0,
            AtomDirection.East => 1,
            AtomDirection.South => 2,
            AtomDirection.West => 3,
            _ => null
        };
    }

    /// <summary>
    /// The heading nearest a direction on the ground
    /// </summary>
    public static int HeadingOf(Vector2 direction) {
        if (MathF.Abs(direction.X) > MathF.Abs(direction.Y))
            return direction.X > 0 ? 1 : 3;

        return direction.Y >= 0 ? 0 : 2;
    }

    /// <summary>
    /// The step to the next tile along a heading
    /// </summary>
    public static Vector2i HeadingStep(int heading) => FacingStep(Wrap(heading + 2));

    /// <summary>
    /// The way something's front faces for a dir, in quarter turns clockwise from south (0 south, 1 west, 2 north, 3 east).
    /// Also the heading of a camera looking straight at it. Diagonals face east or west, as BYOND draws them.
    /// </summary>
    public static int FacingOf(AtomDirection direction) {
        if ((direction & AtomDirection.East) != 0)
            return 3;
        if ((direction & AtomDirection.West) != 0)
            return 1;

        return direction == AtomDirection.North ? 2 : 0;
    }

    /// <summary>
    /// The step to the tile in front of something with a facing from <see cref="FacingOf"/>
    /// </summary>
    public static Vector2i FacingStep(int facing) => facing switch {
        0 => new Vector2i(0, -1),
        1 => new Vector2i(-1, 0),
        2 => new Vector2i(0, 1),
        _ => new Vector2i(1, 0)
    };

    /// <summary>
    /// The step to the next tile in a direction, or none if it isn't a cardinal one
    /// </summary>
    public static Vector2i StepOf(AtomDirection direction) => direction switch {
        AtomDirection.North => new Vector2i(0, 1),
        AtomDirection.South => new Vector2i(0, -1),
        AtomDirection.East => new Vector2i(1, 0),
        AtomDirection.West => new Vector2i(-1, 0),
        _ => Vector2i.Zero
    };

    /// <summary>
    /// Turns a direction on the ground clockwise as seen from above, a quarter turn at a time
    /// </summary>
    public static Vector2 TurnClockwise(Vector2 direction, int quarterTurns) {
        for (var i = 0; i < quarterTurns; i++)
            direction = new Vector2(direction.Y, -direction.X);

        return direction;
    }

    /// <summary>
    /// Turns a smoothing junction icon state, see <see cref="SpriteJoins.TrySplitJunction"/>
    /// </summary>
    /// <returns>The turned junction's icon state if the icon has it, else the same icon state</returns>
    public static string? TurnJunction(DMIResource dmi, string? iconState, int quarterTurns) {
        if (quarterTurns % 4 == 0 || !SpriteJoins.TrySplitJunction(iconState, dmi.HasState, out var prefix, out var junction))
            return iconState;

        var turned = prefix + TurnMask(junction, quarterTurns).ToString(CultureInfo.InvariantCulture);
        return dmi.HasState(turned) ? turned : iconState;
    }
}
