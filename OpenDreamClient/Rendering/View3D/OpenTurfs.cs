using OpenDreamShared.Rendering;
using Robust.Shared.Map.Components;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Finds the turfs that stay black where the player can't see, such as space (<see cref="View3DRules.OpenTurfs"/>)
/// </summary>
internal sealed class OpenTurfs(IView3DOverlay overlay, ClientView3DRulesManager rules) {
    /// <summary>
    /// Whether turfs are some of them, by their appearance
    /// </summary>
    private readonly Dictionary<int, bool> _known = new();

    private Entity<MapGridComponent>? _map;
    private View3DRules? _knownRules;

    /// <summary>
    /// Starts another frame
    /// </summary>
    /// <param name="map">The map the turfs are on</param>
    public void Begin(Entity<MapGridComponent> map) {
        _map = map;
        if (_knownRules == rules.Current)
            return;

        _knownRules = rules.Current;
        _known.Clear();
    }

    public bool Contains(Vector2i tile) {
        if (rules.Current.OpenTurfs.Count == 0 || _map is not { } map)
            return false;

        var turfId = overlay.FindTurfId(map, tile);
        if (_known.TryGetValue(turfId, out var open))
            return open;
        if (overlay.FindTurfAppearance(turfId) is not { } appearance) // Not loaded yet
            return false;

        open = rules.Current.OpenTurfs.Match(appearance.Plane, appearance.Layer, appearance.Name, appearance.IconState);
        _known.Add(turfId, open);
        return open;
    }
}
