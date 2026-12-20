using OpenDreamClient.Resources;
using OpenDreamShared;
using Robust.Shared.Configuration;
using Robust.Shared.Console;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Turns the 3D view on and off and turns its camera, for the "view3d" console command, the ".view3d" client command,
/// the 3D view's client verbs, the \ key (on and off) and the [ and ] keys (turning)
/// </summary>
public static class View3DControls {
    public const string Usage = "view3d [on|off|cw|ccw|follow [on|off]|reload]";

    /// <summary>
    /// Runs the command's arguments
    /// </summary>
    /// <returns>What it did, or why it didn't</returns>
    public static string Run(IConfigurationManager config, IReadOnlyList<string> args) {
        var argument = args.Count > 0 ? args[0].ToLowerInvariant() : null;

        switch (argument) {
            case null:
                return SetEnabled(config, !config.GetCVar(OpenDreamCVars.View3D));
            case "on" or "1" or "true":
                return SetEnabled(config, true);
            case "off" or "0" or "false":
                return SetEnabled(config, false);
            case "cw" or "clockwise" or "right":
                return Turn(config, 1);
            case "ccw" or "counterclockwise" or "anticlockwise" or "left":
                return Turn(config, -1);
            case "follow":
                var follow = args.Count < 2
                    ? !config.GetCVar(OpenDreamCVars.View3DFollow)
                    : args[1].ToLowerInvariant() is "on" or "1" or "true";
                config.SetCVar(OpenDreamCVars.View3DFollow, follow);
                return $"3D camera {(follow ? "follows the way you face" : "stays put")}";
            case "reload":
                IoCManager.Resolve<IDreamResourceManager>().ReloadIcon3Ds();
                IoCManager.Resolve<ClientView3DRulesManager>().Reload();
                return "Asking the server for the 3D textures and the game's rules again";
            default:
                return $"Usage: {Usage}";
        }
    }

    /// <summary>
    /// Turns the camera a quarter turn at a time, clockwise as seen from above, and stops it following the player
    /// </summary>
    public static string Turn(IConfigurationManager config, int quarterTurns) {
        config.SetCVar(OpenDreamCVars.View3DFollow, false);

        var heading = View3DTurn.Wrap(config.GetCVar(OpenDreamCVars.View3DHeading) + quarterTurns);
        config.SetCVar(OpenDreamCVars.View3DHeading, heading);
        return $"3D camera looks {heading switch { 0 => "north", 1 => "east", 2 => "south", _ => "west" }}";
    }

    /// <summary>
    /// The way the camera looks, in quarter turns clockwise from north. 0 in 2D.
    /// </summary>
    public static int GetHeading(IConfigurationManager config) {
        return config.GetCVar(OpenDreamCVars.View3D) ? View3DTurn.Wrap(config.GetCVar(OpenDreamCVars.View3DHeading)) : 0;
    }

    private static string SetEnabled(IConfigurationManager config, bool enabled) {
        config.SetCVar(OpenDreamCVars.View3D, enabled);
        return $"3D view {(enabled ? "on" : "off")}";
    }
}

public sealed class View3DCommand : IConsoleCommand {
    // ReSharper disable once StringLiteralTypo
    public string Command => "view3d";
    public string Description => "Toggle drawing the map through a tilted 3D camera, or turn its camera";
    public string Help => View3DControls.Usage;

    public void Execute(IConsoleShell shell, string argStr, string[] args) {
        shell.WriteLine(View3DControls.Run(IoCManager.Resolve<IConfigurationManager>(), args));
    }
}
