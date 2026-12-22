using Robust.Shared.Input;

namespace OpenDreamClient.Input;

/// <summary>
/// Tells double-clicks from single ones by the rules that Windows has by default, which BYOND goes by.
/// The client has to, as the time between two clicks isn't the same when they arrive at the server.
/// </summary>
internal sealed class DoubleClickTracker {
    private static readonly TimeSpan MaxTime = TimeSpan.FromMilliseconds(500);
    private const float MaxDistance = 2;

    private (object Target, Vector2 Position, BoundKeyFunction Button, TimeSpan Time)? _first;

    /// <returns>Whether this is the second press of a double-click. A third one is the first of the next.</returns>
    public bool Press(object target, Vector2 position, BoundKeyFunction button, TimeSpan time) {
        if (_first is { } first && first.Target.Equals(target) && first.Button == button && time - first.Time <= MaxTime &&
            Math.Abs(position.X - first.Position.X) <= MaxDistance && Math.Abs(position.Y - first.Position.Y) <= MaxDistance) {
            _first = null;
            return true;
        }

        _first = (target, position, button, time);
        return false;
    }
}
