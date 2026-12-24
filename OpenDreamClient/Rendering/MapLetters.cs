using System.Text;
using OpenDreamClient.Interface.Html;
using OpenDreamShared.Dream;
using Robust.Shared.Utility;

namespace OpenDreamClient.Rendering;

/// <summary>
/// Which letter each tile shows in the map's text mode: that of the text var of whatever is on the highest layer there.
/// Anything without a text is skipped, and planes make no difference. Measured in BYOND 516.1689.
/// </summary>
internal sealed class MapLetters {
    /// <summary>How wide and high the letter of a tile is, in pixels</summary>
    public const int TileSize = 16;

    private static readonly TimeSpan LetterTime = TimeSpan.FromSeconds(0.1);
    private static readonly Color DefaultColor = Color.FromHex("#C0C0C0");

    private readonly Dictionary<Vector2i, (Order Order, string Text)> _tiles = new();
    private readonly Dictionary<string, (Rune Letter, Color Color)[]> _parsed = new();

    /// <summary>What decides which of two things on a tile shows. If it's all the same, the later one does.</summary>
    private readonly record struct Order(float Layer, int Atom, int Part) : IComparable<Order> {
        public int CompareTo(Order other) => (Layer, Atom, Part).CompareTo((other.Layer, other.Atom, other.Part));
    }

    public void Clear() {
        _tiles.Clear();
    }

    /// <summary>
    /// Adds an atom, or one of its overlays or underlays
    /// </summary>
    /// <param name="tile">The tile of the view that the atom is on, wherever its icon is drawn</param>
    /// <param name="layer">The layer it's drawn on</param>
    /// <param name="atom">What orders the atoms on the same layer</param>
    /// <param name="part">What orders an atom and its overlays on the same layer</param>
    public void Add(Vector2i tile, string? text, float layer, int atom, int part) {
        if (string.IsNullOrEmpty(text))
            return;

        var order = new Order(layer, atom, part);
        if (!_tiles.TryGetValue(tile, out var shown) || order.CompareTo(shown.Order) >= 0)
            _tiles[tile] = (order, text);
    }

    /// <summary>The letter that each tile shows at a time. If its text has several, they take turns.</summary>
    public IEnumerable<(Vector2i Tile, Rune Letter, Color Color)> GetLetters(TimeSpan time) {
        foreach (var (tile, (_, text)) in _tiles) {
            var letters = Parse(text);
            if (letters.Length == 0)
                continue;

            var (letter, color) = letters[time.Ticks / LetterTime.Ticks % letters.Length];
            yield return (tile, letter, color);
        }
    }

    private (Rune Letter, Color Color)[] Parse(string text) {
        if (_parsed.TryGetValue(text, out var letters))
            return letters;

        if (_parsed.Count >= 1000) // The game can make new ones forever
            _parsed.Clear();

        return _parsed[text] = ParseText(text);
    }

    /// <summary>The letters in the HTML of a text var. Only their colors matter, not their font, size or background.</summary>
    internal static (Rune Letter, Color Color)[] ParseText(string text) {
        var message = new FormattedMessage();
        HtmlParser.Parse(text, message);

        var letters = new List<(Rune, Color)>();
        var colors = new Stack<Color>();
        colors.Push(DefaultColor);
        foreach (var node in message.Nodes) {
            if (node.Name == null) {
                foreach (var letter in (node.Value.StringValue ?? string.Empty).EnumerateRunes()) {
                    if (!Rune.IsControl(letter))
                        letters.Add((letter, colors.Peek()));
                }
            } else if (!node.Closing) {
                colors.Push(node.Attributes.GetValueOrDefault("color").ColorValue ?? node.Value.ColorValue ?? colors.Peek());
            } else if (colors.Count > 1) {
                colors.Pop();
            }
        }

        return letters.ToArray();
    }
}
