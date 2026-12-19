using OpenDreamShared.Dream;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering;

/// <summary>
/// The maptext of a frame that's drawn over the finished view, found by going through what's drawn from the top down
/// </summary>
/// <remarks>All boxes are in icon pixels, down from the view's top-left.</remarks>
internal sealed class ScreenTextList {
    /// <param name="TopLeft">The top-left of the maptext's box</param>
    public readonly record struct Entry(string Maptext, Vector2i BoxSize, MapTextDefaults Defaults, Vector2 TopLeft, Color Color);

    public int Count => _topDown.Count;

    private readonly List<Entry> _topDown = new();
    private readonly List<Box2> _inFront = new();

    public void Clear() {
        _topDown.Clear();
        _inFront.Clear();
    }

    /// <summary>
    /// Adds maptext that goes under the ones added before it
    /// </summary>
    public void AddBelow(Entry text) {
        _topDown.Add(text);
    }

    /// <summary>
    /// Notes down where something is drawn onto the map, over whatever comes after it
    /// </summary>
    public void AddInFront(Box2 box) {
        _inFront.Add(box);
    }

    /// <summary>
    /// Whether something drawn onto the map is over any of a box. Boxes side by side, such as inventory slots, don't cover each other.
    /// </summary>
    public bool IsCovered(Box2 box) {
        const float tolerance = 0.01f;

        foreach (var other in _inFront) {
            if (other.Left + tolerance < box.Right && box.Left + tolerance < other.Right &&
                other.Bottom + tolerance < box.Top && box.Bottom + tolerance < other.Top)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The maptext in the order to draw it in, the one on top last
    /// </summary>
    public IEnumerable<Entry> BottomUp() {
        for (var i = _topDown.Count - 1; i >= 0; i--)
            yield return _topDown[i];
    }
}
