using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Finds the turfs that stay black where the player can't see, such as space (<see cref="View3DRules.OpenTurfs"/>)
/// </summary>
internal sealed class OpenTurfs(IView3DOverlay overlay, View3DRules rules) {
    /// <summary>
    /// Whether turfs are some of them, by their appearance
    /// </summary>
    private readonly Dictionary<int, bool> _known = new();

    private Entity<MapGridComponent>? _map;
    private int _rulesVersion;

    /// <summary>
    /// Starts another frame
    /// </summary>
    /// <param name="map">The map the turfs are on</param>
    public void Begin(Entity<MapGridComponent> map) {
        _map = map;
        if (_rulesVersion == rules.OpenTurfsVersion)
            return;

        _rulesVersion = rules.OpenTurfsVersion;
        _known.Clear();
    }

    public bool Contains(Vector2i tile) {
        if (rules.OpenTurfs.Count == 0 || _map is not { } map)
            return false;

        var turfId = overlay.FindTurfId(map, tile);
        if (_known.TryGetValue(turfId, out var open))
            return open;
        if (overlay.FindTurfAppearance(turfId) is not { } appearance) // Not loaded yet
            return false;

        foreach (var name in rules.OpenTurfs)
            open |= appearance.Name.Contains(name, StringComparison.OrdinalIgnoreCase);

        _known.Add(turfId, open);
        return open;
    }
}
