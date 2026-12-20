using System.Globalization;
using System.Linq;
using OpenDreamShared.Dream;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// With the 3D view's camera turned, a key moves the player the way it points on screen: up moves the way the camera looks.
/// This turns a movement command to the dir that is on the map.
/// </summary>
/// <param name="hasVerb">Whether the player has a verb with a name, as it's typed in a command</param>
internal sealed class View3DMovement(Func<string, bool> hasVerb) {
    private static readonly (string Name, AtomDirection Direction)[] DirectionNames = [
        // Longest first, so "northeast" isn't taken for "north"
        ("northeast", AtomDirection.Northeast), ("northwest", AtomDirection.Northwest),
        ("southeast", AtomDirection.Southeast), ("southwest", AtomDirection.Southwest),
        ("north", AtomDirection.North), ("south", AtomDirection.South),
        ("east", AtomDirection.East), ("west", AtomDirection.West)
    ];

    private readonly HashSet<string> _verbs = new(StringComparer.OrdinalIgnoreCase);

    // Each held key's turned dir, by verb and the dir it was given, and each repeating command's turned command. Released as
    // they were pressed, even if the camera has turned since.
    private readonly Dictionary<(string Verb, int Dir), int> _heldDirs = new();
    private readonly Dictionary<string, string> _repeatingCommands = new();

    /// <summary>
    /// Sets the verbs whose first argument is a dir to turn (opendream.view3d_turn_verbs)
    /// </summary>
    /// <param name="names">Their names, separated by commas</param>
    public void SetVerbs(string names) {
        _verbs.Clear();
        _verbs.UnionWith(names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    /// <summary>
    /// Turns a command, if it moves the player
    /// </summary>
    /// <param name="command">The command, with its arguments</param>
    /// <param name="heading">The way the camera looks, in quarter turns clockwise from north. 0 in 2D.</param>
    /// <param name="repeating">It's a key's command that repeats until <see cref="Release"/></param>
    public string Turn(string command, int heading, bool repeating) {
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return command;

        if (parts.Length >= 2 && _verbs.Contains(parts[0]) &&
            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dir)) {
            var turnedDir = TurnArgument(parts, dir, heading);
            if (turnedDir == dir)
                return command;

            parts[1] = turnedDir.ToString(CultureInfo.InvariantCulture);
            return string.Join(' ', parts);
        }

        if (repeating)
            _repeatingCommands.Remove(command);
        if (heading == 0 || parts.Length != 1 || TurnName(parts[0], heading) is not { } turned || !hasVerb(turned))
            return command;

        if (repeating)
            _repeatingCommands[command] = turned;
        return turned;
    }

    /// <summary>
    /// The command that a repeating command was started as
    /// </summary>
    public string Release(string command) {
        return _repeatingCommands.Remove(command, out var turned) ? turned : command;
    }

    /// <summary>
    /// Turns the dir in a command like "MoveKey 1 1": the dir, and whether its key is pressed if there's another argument
    /// </summary>
    private int TurnArgument(string[] parts, int dir, int heading) {
        var turned = View3DTurn.TurnMask(dir, heading);
        if (parts.Length < 3 || !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var pressed))
            return turned;

        var key = (parts[0].ToLowerInvariant(), dir);
        if (pressed == 0) // The way it went when pressed
            return _heldDirs.Remove(key, out var held) ? held : dir;

        _heldDirs[key] = turned;
        return turned;
    }

    /// <summary>
    /// Turns a verb named for a direction, such as .north or northface
    /// </summary>
    /// <returns>Null if it isn't</returns>
    private static string? TurnName(string verb, int heading) {
        var prefix = verb.StartsWith('.') ? 1 : 0;

        foreach (var (name, direction) in DirectionNames) {
            if (!verb.AsSpan(prefix).StartsWith(name, StringComparison.OrdinalIgnoreCase))
                continue;

            // Not the diagonals: SS13 games use .northwest and the like as hotkeys (drop, throw, swap hands, use)
            if (View3DTurn.HeadingOf(direction) == null)
                return null;

            var turned = View3DTurn.TurnDirection(direction, heading);
            return verb[..prefix] + DirectionNames.First(entry => entry.Direction == turned).Name + verb[(prefix + name.Length)..];
        }

        return null;
    }
}
