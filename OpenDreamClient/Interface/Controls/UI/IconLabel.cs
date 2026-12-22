using System.Linq;
using System.Text;
using OpenDreamClient.Interface.Html;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// Formatted text with icons in it. As in BYOND, they stand on the line their text is written on and make it taller. The
/// engine's label gives every line the same height, so this has a layout of its own.
/// </summary>
internal sealed partial class IconLabel : LinkLabel {
    [Dependency] private MarkupTagManager _tagManager = default!;

    /// <summary>A letter or an icon. Neither for a newline.</summary>
    private readonly record struct Piece(Rune Letter, Font Font, Color Color, float Width, TextIcon? Icon = null) {
        public bool IsNewline => Icon == null && Letter.Value == '\n';

        /// <summary>Whether a line can end after it</summary>
        public bool EndsWord => Icon != null || Letter.Value is ' ' or '-';
    }

    /// <param name="End">The piece after its last one</param>
    /// <param name="Baseline">In pixels, from the top of the label</param>
    private readonly record struct Line(int Start, int End, float Baseline);

    private readonly Dictionary<int, TextIcon> _icons = new(); // By the index of their node
    private readonly List<Piece> _pieces = new();
    private readonly List<Line> _lines = new();

    public static bool HasIcons(FormattedMessage message) => message.Nodes.Any(IsIcon);

    private static bool IsIcon(MarkupNode node) => node is { Name: "icon", Closing: false, Value.LongValue: not null };

    /// <param name="background">The color behind the text</param>
    public IconLabel(FormattedMessage message, Color background) {
        IoCManager.InjectDependencies(this);
        SetMessage(message, HtmlParser.LabelTags);

        for (var i = 0; i < Nodes.Count; i++) {
            if (!IsIcon(Nodes[i]))
                continue;

            var icon = new TextIcon((uint)Nodes[i].Value.LongValue!.Value, background);
            if (Nodes[i].Attributes.TryGetValue("href", out var href))
                icon.SetValue(HrefProperty, href.StringValue);

            _icons.Add(i, icon);
            AddChild(icon);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        foreach (var icon in _icons.Values)
            icon.Measure(availableSize);

        FindPieces();
        return FindLines(availableSize.X * UIScale) / UIScale;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize) {
        foreach (var line in _lines) {
            var x = 0f;
            for (var i = line.Start; i < line.End; i++) {
                if (_pieces[i].Icon is { } icon)
                    icon.Arrange(UIBox2.FromDimensions(new Vector2(x, line.Baseline) / UIScale - new Vector2(0, TextIcon.IconSize), icon.DesiredSize));

                x += _pieces[i].Width;
            }
        }

        return finalSize;
    }

    protected override void DrawText(DrawingHandleScreen handle) {
        foreach (var line in _lines) {
            var x = 0f;
            for (var i = line.Start; i < line.End; i++) {
                var piece = _pieces[i];
                if (piece is { Icon: null, IsNewline: false })
                    piece.Font.DrawChar(handle, piece.Letter, new Vector2(x, line.Baseline), UIScale, piece.Color);

                x += piece.Width;
            }
        }
    }

    private void FindPieces() {
        _pieces.Clear();

        var context = new MarkupDrawingContext();
        context.Font.Push(TryGetStyleProperty<Font>("font", out var styleFont) ? styleFont : UserInterfaceManager.ThemeDefaults.DefaultFont);
        context.Color.Push(Color.Black);

        for (var i = 0; i < Nodes.Count; i++) {
            var node = Nodes[i];
            if (_icons.TryGetValue(i, out var icon)) {
                _pieces.Add(new Piece(default, context.Font.Peek(), context.Color.Peek(), TextIcon.IconSize * UIScale, icon));
            } else if (node.Name != null) {
                if (!_tagManager.TryGetMarkupTagHandler(node.Name, HtmlParser.LabelTags, out var tag))
                    continue;

                if (node.Closing)
                    tag.PopDrawContext(node, context);
                else
                    tag.PushDrawContext(node, context);
            } else {
                var font = context.Font.Peek();
                foreach (var letter in (node.Value.StringValue ?? string.Empty).EnumerateRunes()) {
                    if (letter.Value == '\n')
                        _pieces.Add(new Piece(letter, font, default, 0));
                    else if (font.GetCharMetrics(letter, UIScale) is { } metrics)
                        _pieces.Add(new Piece(letter, font, context.Color.Peek(), metrics.Advance));
                }
            }
        }
    }

    /// <returns>The size of all of them, in pixels</returns>
    private Vector2 FindLines(float maxWidth) {
        _lines.Clear();

        var size = Vector2.Zero;
        var start = 0;
        while (start < _pieces.Count) {
            var width = 0f;
            var wordStart = start; // Of the last word on the line
            var wordStartWidth = 0f;
            var end = start;
            for (; end < _pieces.Count; end++) {
                var piece = _pieces[end];
                if (piece.IsNewline) {
                    end++;
                    break;
                }

                // A space never goes on the next line. Anything else does if it doesn't fit, with the rest of its word, unless
                // that's all there is on this one.
                if (piece.Letter.Value != ' ' && width + piece.Width > maxWidth && end > start) {
                    if (piece.Icon == null && wordStart > start) {
                        end = wordStart;
                        width = wordStartWidth;
                    }

                    break;
                }

                width += piece.Width;
                if (piece.EndsWord || (end + 1 < _pieces.Count && _pieces[end + 1].Icon != null)) {
                    wordStart = end + 1;
                    wordStartWidth = width;
                }
            }

            float ascent = 0, descent = 0;
            for (var i = start; i < end; i++) {
                var (_, font, _, _, icon) = _pieces[i];
                var fontAscent = font.GetAscent(UIScale);

                ascent = Math.Max(ascent, icon != null ? TextIcon.IconSize * UIScale : fontAscent);
                descent = Math.Max(descent, font.GetLineHeight(UIScale) - fontAscent);
            }

            _lines.Add(new Line(start, end, size.Y + ascent));
            size = new Vector2(Math.Max(size.X, width), size.Y + ascent + descent);
            start = end;
        }

        return size;
    }
}
