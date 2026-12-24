using System.Text;
using Robust.Client.Graphics;

namespace OpenDreamClient.Interface.Controls.UI;

public sealed partial class OutputLabel {
    /// <summary>What Windows blends with what's behind the selected text, and how much</summary>
    private static readonly Color SelectionColor = Color.FromHex("#0078D7");
    private const float SelectionAlpha = 100 / 255f;

    private (int Start, int End) _selection;
    private bool _isEndSelected;

    /// <summary>How many letters and icons there are. Positions in the text go from 0 to this.</summary>
    public int TextLength => _pieces.Count;

    /// <summary>
    /// Shows which part of the text is selected
    /// </summary>
    /// <param name="start">The position of the first letter that is</param>
    /// <param name="end">The position after the last one</param>
    /// <param name="isEndSelected">Whether the end of the message is selected as well, which shows as a space after it</param>
    public void Select(int start, int end, bool isEndSelected) {
        _selection = (start, end);
        _isEndSelected = isEndSelected;

        foreach (var icon in _icons.Values)
            icon.IsSelected = false;
        for (var i = start; i < Math.Min(end, _pieces.Count); i++) {
            if (_pieces[i].Icon is { } icon)
                icon.IsSelected = true;
        }
    }

    /// <summary>The position in the text that's closest to a point</summary>
    /// <param name="pixel">From the label's top left</param>
    public int GetPositionAt(Vector2 pixel) {
        for (var i = 0; i < _lines.Count; i++) {
            var line = _lines[i];
            if (pixel.Y >= line.Box.Bottom && (i + 1 < _lines.Count || _pieces[line.End - 1].IsNewline))
                continue;

            var x = 0f;
            for (var position = line.Start; position < line.End; position++) {
                var piece = _pieces[position];
                if (piece.IsNewline || pixel.X < x + piece.Width / 2)
                    return position;

                x += piece.Width;
            }

            return line.End;
        }

        return _pieces.Count;
    }

    /// <summary>The word at a point, with the spaces after it, or what's between two words</summary>
    /// <param name="pixel">From the label's top left</param>
    public (int Start, int End) GetWordAt(Vector2 pixel) {
        if (_pieces.Count == 0)
            return default;

        // The letter under the mouse, instead of the closest space between two
        var start = Math.Min(GetPositionAt(pixel), _pieces.Count - 1);
        if (start > 0 && !_pieces[start - 1].IsNewline && GetLeft(start) > pixel.X)
            start--;

        var end = start;
        var kind = GetKind(start);
        while (start > 0 && GetKind(start - 1) == kind)
            start--;
        while (end < _pieces.Count && GetKind(end) == kind)
            end++;

        // On a space, it's the word before it
        if (kind == LetterKind.Space && start > 0 && GetKind(start - 1) is not LetterKind.Newline and var kindBefore) {
            while (start > 0 && GetKind(start - 1) == kindBefore)
                start--;
        }

        while (end < _pieces.Count && GetKind(end) == LetterKind.Space)
            end++;

        return (start, end);
    }

    /// <summary>The text between two positions, without its icons</summary>
    public string GetText(int start, int end) {
        var text = new StringBuilder();
        for (var i = start; i < Math.Min(end, _pieces.Count); i++) {
            if (_pieces[i].IsNewline)
                text.Append("\r\n");
            else if (_pieces[i].Icon == null)
                text.Append(_pieces[i].Letter.ToString());
        }

        return text.ToString();
    }

    private enum LetterKind { Word, Space, Other, Newline }

    private LetterKind GetKind(int position) {
        var piece = _pieces[position];
        if (piece.IsNewline)
            return LetterKind.Newline;
        if (piece.Icon != null)
            return LetterKind.Other;
        if (Rune.IsWhiteSpace(piece.Letter))
            return LetterKind.Space;

        return Rune.IsLetterOrDigit(piece.Letter) || piece.Letter.Value is '_' or '\'' ? LetterKind.Word : LetterKind.Other;
    }

    /// <summary>How far a letter is from the left of its line, in pixels</summary>
    private float GetLeft(int position) {
        foreach (var line in _lines) {
            if (position >= line.End)
                continue;

            var x = 0f;
            for (var i = line.Start; i < position; i++)
                x += _pieces[i].Width;
            return x;
        }

        return 0;
    }

    private void DrawSelection(DrawingHandleScreen handle) {
        var (start, end) = _selection;
        if (start == end && !_isEndSelected)
            return;

        // The engine would blend it differently
        var color = Color.InterpolateBetween(_shade ?? _background, SelectionColor, SelectionAlpha);
        var bottom = 0f;
        foreach (var line in _lines) {
            bottom = line.Box.Bottom;

            var x = 0f;
            float? left = null;
            var right = 0f;
            for (var i = line.Start; i < line.End; i++) {
                var piece = _pieces[i];
                var width = piece.IsNewline ? GetSpaceWidth(piece.Font) : piece.Width;
                if (i >= start && i < end) {
                    left ??= x;
                    right = x + width;
                }

                x += width;
            }

            if (_isEndSelected && line.End == _pieces.Count && !_pieces[^1].IsNewline) {
                left ??= x;
                right = x + GetSpaceWidth(_pieces[^1].Font);
            }

            if (left != null)
                handle.DrawRect(new UIBox2(left.Value, line.Box.Top, right, line.Box.Bottom), color);
        }

        // The empty line at the end
        if (_isEndSelected && (_pieces.Count == 0 || _pieces[^1].IsNewline)) {
            var font = _pieces.Count == 0 ? _defaultFont : _pieces[^1].Font;
            handle.DrawRect(new UIBox2(0, bottom, GetSpaceWidth(font), PixelHeight), color);
        }
    }

    private float GetSpaceWidth(Font font) => font.GetCharMetrics(new Rune(' '), UIScale)?.Advance ?? 0;
}
