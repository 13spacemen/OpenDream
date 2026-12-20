using OpenDreamShared;
using Robust.Shared.Configuration;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// What the 3D view has to be told about the game: which map atoms are walls, doors, tables and so on, as their sprites
/// don't say. See the cvars of the same names for what each is.
/// </summary>
internal sealed class View3DRules {
    public readonly AtomRules Boxes = new(), ClearWalls = new(), Doors = new(), Tables = new(), Gratings = new(),
        Curtains = new(), Fences = new(), Cards = new(), Flat = new(), Pipes = new(), Fittings = new();

    /// <summary>Names of turfs that stay black where the player can't see</summary>
    public readonly List<string> OpenTurfs = new();

    public int UprightPlane { get; private set; }
    public float UprightLayer { get; private set; }
    public float WindowLayer { get; private set; }

    /// <summary>In tiles</summary>
    public float WallHeight { get; private set; }

    /// <summary>In tiles</summary>
    public float TableHeight { get; private set; }

    /// <summary>In pixels</summary>
    public int TableFront { get; private set; }

    /// <summary>Goes up whenever <see cref="OpenTurfs"/> changes</summary>
    public int OpenTurfsVersion { get; private set; }

    public View3DRules(ConfigurationMultiSubscriptionBuilder cvars) {
        cvars.OnValueChanged(OpenDreamCVars.View3DBoxes, Boxes.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DClearWalls, ClearWalls.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DDoors, Doors.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DTables, Tables.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DGratings, Gratings.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DCurtains, Curtains.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DFences, Fences.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DCards, Cards.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DFlat, Flat.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DPipes, Pipes.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DFittings, Fittings.Parse, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DUprightPlane, value => UprightPlane = value, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DUprightLayer, value => UprightLayer = value, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DWindowLayer, value => WindowLayer = value, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DWallHeight, value => WallHeight = value, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DTableHeight, value => TableHeight = value, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DTableFront, value => TableFront = value, true);
        cvars.OnValueChanged(OpenDreamCVars.View3DOpenTurfs, names => {
            OpenTurfs.Clear();
            OpenTurfs.AddRange(names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            OpenTurfsVersion++;
        }, true);
    }
}
