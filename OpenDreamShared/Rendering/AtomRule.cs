using System;
using System.Collections.Generic;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager.Attributes;

namespace OpenDreamShared.Rendering;

/// <summary>
/// Picks map atoms by what's known of them on the client. Everything given has to match.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class AtomRule {
    private const float LayerTolerance = 0.0001f;

    [DataField("plane")] public int? Plane;
    [DataField("layer")] public float? Layer;
    [DataField("min_layer")] public float? MinLayer;
    [DataField("max_layer")] public float? MaxLayer;

    /// <summary>Something in its name, in any case</summary>
    [DataField("name")] public string? Name;

    /// <summary>Something in its icon state, in any case</summary>
    [DataField("state")] public string? State;

    /// <summary>Something that's not in its icon state</summary>
    [DataField("not_state")] public string? NotState;

    /// <summary>Leaves out the atoms it picks, whatever the rules beside it say</summary>
    [DataField("except")] public bool Except;

    /// <summary>
    /// Whether the rule says anything about which atoms it picks
    /// </summary>
    public bool HasCondition => (Plane ?? Layer ?? MinLayer ?? MaxLayer) != null || !string.IsNullOrEmpty(Name ?? State ?? NotState);

    /// <summary>
    /// Whether an atom is on the plane and layers of the rule
    /// </summary>
    public bool IsOnLayer(int plane, float layer) {
        return (Plane == null || plane == Plane) &&
               (Layer == null || MathF.Abs(layer - Layer.Value) < LayerTolerance) &&
               (MinLayer == null || layer > MinLayer - LayerTolerance) &&
               (MaxLayer == null || layer < MaxLayer + LayerTolerance);
    }

    /// <summary>
    /// Whether the rule picks an atom, or leaves it out if it's an exception
    /// </summary>
    public bool Matches(int plane, float layer, string? name, string? iconState) {
        return IsOnLayer(plane, layer) && (Name == null || Contains(name, Name)) &&
               (State == null || Contains(iconState, State)) && (NotState == null || !Contains(iconState, NotState));
    }

    private static bool Contains(string? text, string part) {
        return text != null && text.Contains(part, StringComparison.OrdinalIgnoreCase);
    }
}

public static class AtomRuleExtensions {
    /// <summary>
    /// Whether any of the rules picks an atom, and none of the exceptions leaves it out
    /// </summary>
    public static bool Match(this List<AtomRule> rules, int plane, float layer, string? name, string? iconState) {
        var picked = false;
        foreach (var rule in rules) {
            if ((rule.Except || !picked) && rule.Matches(plane, layer, name, iconState)) {
                if (rule.Except)
                    return false;

                picked = true;
            }
        }

        return picked;
    }
}
