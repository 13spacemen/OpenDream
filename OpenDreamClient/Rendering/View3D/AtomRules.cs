using OpenDreamShared.Rendering;

namespace OpenDreamClient.Rendering.View3D;

internal static class AtomRules {
    /// <summary>
    /// Whether any of the rules picks an atom, and none of the exceptions leaves it out
    /// </summary>
    public static bool Match(this List<AtomRule> rules, RendererMetaData atom) {
        // Looking up its name works out its animations, so that's left for when it matters
        return MatchLayer(rules, atom.Plane, atom.Layer) &&
               rules.Match(atom.Plane, atom.Layer, atom.MainIcon?.Appearance?.Name, atom.MainIcon?.IconState);
    }

    private static bool MatchLayer(List<AtomRule> rules, int plane, float layer) {
        foreach (var rule in rules) {
            if (!rule.Except && rule.IsOnLayer(plane, layer))
                return true;
        }

        return false;
    }
}
