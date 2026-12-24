using System.Text;
using OpenDreamClient.Interface.Html;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Input;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// A message in an output control: formatted text with icons, and links that can be clicked. The control it's in handles
/// selecting its text, and the mouse passes through all but the links. It has a layout of its own, as the engine's labels give every line the same height, ignore tabs, and can't
/// underline or shade their text. The sizes were measured with BYOND 516.1689.
/// </summary>
public sealed partial class OutputLabel : RichTextLabel {
    /// <summary>What an icon in the text links to</summary>
    public static readonly AttachedProperty<string?> HrefProperty = AttachedProperty<string?>.CreateNull("Href", typeof(OutputLabel));

    /// <summary>How far apart the columns are that a tab character goes to</summary>
    private const float TabWidth = 48;

    [Dependency] private MarkupTagManager _tagManager = default!;

    public event Action<string>? LinkClicked;

    /// <summary>A letter or an icon. Neither for a newline.</summary>
    private readonly record struct Piece(Rune Letter, Font Font, Color Color, float Width, TextIcon? Icon = null) {
        public bool IsNewline => Icon == null && Letter.Value == '\n';
        public bool IsTab => Icon == null && Letter.Value == '\t';

        /// <summary>Whether a line can end after it</summary>
        public bool EndsWord => Icon != null || Letter.Value is ' ' or '-' or '\t';
    }

    /// <param name="End">The piece after its last one</param>
    /// <param name="Box">In pixels, from the top left of the label</param>
    private readonly record struct Line(int Start, int End, UIBox2 Box, float Baseline);

    /// <summary>A link, or the part of it that's on one line</summary>
    private readonly record struct LinkBox(UIBox2 Box, string Href);

    private readonly Dictionary<int, TextIcon> _icons = new(); // By the index of their node
    private readonly List<Piece> _pieces = new();
    private readonly List<Line> _lines = new();
    private readonly List<LinkBox> _links = new();
    private readonly Color? _shade;
    private readonly Color _background;
    private Font _defaultFont = default!;
    private string? _pressedLink;
    private OutputLabel? _next;

    /// <summary>
    /// The message below this one, if this one ends with a heading or paragraph. The empty line between them is in its font.
    /// </summary>
    public OutputLabel? Next {
        get => _next;
        set {
            if (_next == value)
                return;

            _next = value;
            InvalidateMeasure();
        }
    }

    /// <param name="shade">The color behind the text, or null for none</param>
    /// <param name="background">The color of the control it's in</param>
    public OutputLabel(FormattedMessage message, Color? shade, Color background) {
        IoCManager.InjectDependencies(this);

        _shade = shade;
        _background = background;
        MouseFilter = MouseFilterMode.Pass;
        DefaultCursorShape = CursorShape.Hand;
        SetMessage(message, HtmlParser.LabelTags);

        for (var i = 0; i < Nodes.Count; i++) {
            if (Nodes[i] is not { Name: "icon", Closing: false, Value.LongValue: { } appearanceId })
                continue;

            var icon = new TextIcon((uint)appearanceId, shade ?? background);
            if (Nodes[i].Attributes.TryGetValue("href", out var href))
                icon.SetValue(HrefProperty, href.StringValue);

            _icons.Add(i, icon);
            AddChild(icon);
        }
    }

    /// <param name="point">In virtual pixels, from the label's top left</param>
    public string? GetLinkAt(Vector2 point) {
        var pixel = point * UIScale;
        foreach (var link in _links) {
            if (link.Box.Contains(pixel))
                return link.Href;
        }

        foreach (var icon in Children) {
            if (icon.GetValue(HrefProperty) is { } href && icon.Rect.Contains(point))
                return href;
        }

        return null;
    }

    protected override bool HasPoint(Vector2 point) => GetLinkAt(point) != null;

    protected override void KeyBindDown(GUIBoundKeyEventArgs args) {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        // Not marked as handled, as a selection can start here too
        _pressedLink = GetLinkAt(args.RelativePosition);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args) {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        // Not if the mouse was dragged off it, or a new line moved the text under the mouse
        var link = _pressedLink;
        _pressedLink = null;
        if (link != null && GetLinkAt(args.RelativePosition) == link)
            LinkClicked?.Invoke(link);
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

    protected override void Draw(DrawingHandleScreen handle) {
        if (_shade is { } shade) {
            foreach (var line in _lines) {
                if (line.Box.Width > 0)
                    handle.DrawRect(line.Box, shade);
            }
        }

        DrawSelection(handle);

        var thickness = MathF.Max(1, MathF.Floor(UIScale));
        _links.Clear();
        foreach (var line in _lines) {
            var x = 0f;
            var underlineStart = 0f;
            for (var i = line.Start; i < line.End; i++) {
                var piece = _pieces[i];
                if (piece is { Icon: null, IsNewline: false, IsTab: false })
                    piece.Font.DrawChar(handle, piece.Letter, new Vector2(x, line.Baseline), UIScale, piece.Color);

                if (!IsUnderlined(i - 1, line.Start) || !IsSameUnderline(piece, _pieces[i - 1]))
                    underlineStart = x;

                x += piece.Width;
                if (!IsUnderlined(i, line.Start) || (i + 1 < line.End && IsUnderlined(i + 1, line.Start) && IsSameUnderline(piece, _pieces[i + 1])))
                    continue;

                var underline = MathF.Round(line.Baseline) + 1;
                handle.DrawRect(new UIBox2(underlineStart, underline, x, underline + thickness), piece.Color);
                if (((UnderlinedFont)piece.Font).Href is { } href)
                    _links.Add(new LinkBox(new UIBox2(underlineStart, line.Box.Top, x, line.Box.Bottom), href));
            }
        }
    }

    private bool IsUnderlined(int index, int lineStart) {
        return index >= lineStart && _pieces[index] is { Icon: null, IsNewline: false, Font: UnderlinedFont };
    }

    /// <summary>Whether two pieces next to each other are underlined with one line, and are in the same link if they're in one</summary>
    private static bool IsSameUnderline(Piece a, Piece b) {
        return a.Color == b.Color && (a.Font as UnderlinedFont)?.Href == (b.Font as UnderlinedFont)?.Href;
    }

    private void FindPieces() {
        _pieces.Clear();

        var context = new MarkupDrawingContext();
        _defaultFont = TryGetStyleProperty<Font>("font", out var styleFont) ? styleFont : UserInterfaceManager.ThemeDefaults.DefaultFont;
        context.Font.Push(_defaultFont);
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
                var isSpaceDue = false;
                foreach (var letter in (node.Value.StringValue ?? string.Empty).EnumerateRunes()) {
                    if (isSpaceDue && letter.Value is not (' ' or '\t' or '\n'))
                        Add(new Rune(' '));

                    // BYOND has a space after a tab that comes after text
                    isSpaceDue = letter.Value == '\t' && _pieces.Count > 0 && _pieces[^1] is { IsNewline: false, IsTab: false, Letter.Value: not ' ' };
                    Add(letter);
                }

                void Add(Rune letter) {
                    if (letter.Value is '\n' or '\t') // How wide a tab is depends on where it is
                        _pieces.Add(new Piece(letter, font, context.Color.Peek(), 0));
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

                if (piece.IsTab) {
                    var column = TabWidth * UIScale;
                    piece = _pieces[end] = piece with { Width = (MathF.Floor(width / column) + 1) * column - width };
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

            _lines.Add(new Line(start, end, UIBox2.FromDimensions(new Vector2(0, size.Y), new Vector2(width, ascent + descent)), size.Y + ascent));
            size = new Vector2(Math.Max(size.X, width), size.Y + ascent + descent);
            start = end;
        }

        // There's an empty line after a newline at the end, and in a message without text
        if (_pieces.Count == 0 || _pieces[^1].IsNewline)
            size.Y += (Next?.GetFirstFont() ?? (_pieces.Count == 0 ? _defaultFont : _pieces[^1].Font)).GetLineHeight(UIScale);

        return size;
    }

    private Font? GetFirstFont() {
        FindPieces();
        return _pieces.Count > 0 ? _pieces[0].Font : null;
    }
}
