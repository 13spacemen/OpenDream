using System.Globalization;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// The map atoms a rule picks, separated by commas: "plane:layer" matches an atom's plane and layer, or
/// "plane:lowest-highest" a range of layers, "!name" leaves out atoms with that in their name, and anything else is
/// looked for in their name. With ":state" after it, only those with that in their icon state, and with ":!state" those
/// without it.
/// </summary>
internal sealed class AtomRules {
    private readonly record struct LayerRule(int Plane, float Lowest, float Highest, string? IconState) {
        public bool Contains(int plane, float layer) {
            return plane == Plane && layer > Lowest - 0.0001f && layer < Highest + 0.0001f;
        }
    }

    private readonly List<LayerRule> _layers = new();
    private readonly List<(string Name, string? IconState)> _names = new(), _leftOut = new();

    public void Parse(string rules) {
        _layers.Clear();
        _names.Clear();
        _leftOut.Clear();

        foreach (var rule in rules.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            var parts = rule.Split(':');
            if (parts.Length is 2 or 3 && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var plane) &&
                TryParseRange(parts[1], out var lowest, out var highest))
                _layers.Add(new LayerRule(plane, lowest, highest, parts.Length == 3 ? parts[2] : null));
            else if (rule.Length > 1 && rule[0] == '!')
                _leftOut.Add((parts[0][1..], parts.Length > 1 ? parts[1] : null));
            else
                _names.Add((parts[0], parts.Length > 1 ? parts[1] : null));
        }
    }

    public bool Matches(RendererMetaData atom) {
        // Looking up its name works out its animations, so that's left for when it matters
        if (_names.Count == 0 && !IsOnLayer(atom.Plane, atom.Layer))
            return false;

        return Matches(atom.Plane, atom.Layer, atom.MainIcon?.Appearance?.Name, atom.MainIcon?.IconState);
    }

    public bool Matches(int plane, float layer, string? name, string? iconState) {
        var picked = false;
        foreach (var rule in _layers) {
            picked |= rule.Contains(plane, layer) && HasIconState(iconState, rule.IconState);
        }

        return (picked || IsNamed(_names, name, iconState)) && !IsNamed(_leftOut, name, iconState);
    }

    private bool IsOnLayer(int plane, float layer) {
        foreach (var rule in _layers) {
            if (rule.Contains(plane, layer))
                return true;
        }

        return false;
    }

    private static bool TryParseRange(string layers, out float lowest, out float highest) {
        var dash = layers.Length > 1 ? layers.IndexOf('-', 1) : -1; // Not a minus sign

        highest = 0;
        return float.TryParse(dash == -1 ? layers : layers[..dash], NumberStyles.Float, CultureInfo.InvariantCulture, out lowest) &&
               float.TryParse(layers[(dash + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out highest);
    }

    private static bool IsNamed(List<(string Name, string? IconState)> rules, string? name, string? iconState) {
        if (name == null)
            return false;

        foreach (var rule in rules) {
            if (name.Contains(rule.Name, StringComparison.OrdinalIgnoreCase) && HasIconState(iconState, rule.IconState))
                return true;
        }

        return false;
    }

    private static bool HasIconState(string? iconState, string? rule) {
        if (rule == null)
            return true;

        var without = rule.StartsWith('!');
        var has = iconState?.Contains(without ? rule[1..] : rule, StringComparison.OrdinalIgnoreCase) ?? false;
        return has != without;
    }
}
