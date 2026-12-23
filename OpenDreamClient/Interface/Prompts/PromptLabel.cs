using System.Linq;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

/// <summary>
/// A <see cref="Label"/> whose text goes on to the next line at a maximum width.
/// Where it does is decided without the UI's scale. A prompt is measured before it's in a window, so it doesn't have one
/// yet, and with other line breaks in the window than it was measured with, it wouldn't fit.
/// </summary>
internal sealed class PromptLabel : Label {
    private readonly string _unwrapped;
    private readonly float _maxTextWidth;

    public string UnwrappedText => _unwrapped;

    public PromptLabel(string? text, float maxTextWidth) {
        _unwrapped = text ?? string.Empty;
        _maxTextWidth = maxTextWidth;
        Text = _unwrapped;
    }

    protected override void StylePropertiesChanged() {
        base.StylePropertiesChanged();

        // The style has the font. This is also called before the label is first measured.
        if (!TryGetStyleProperty<Font>(StylePropertyFont, out var font))
            font = UserInterfaceManager.ThemeDefaults.LabelFont;

        Text = string.Join('\n', _unwrapped.Split('\n').Select(line => WrapLine(line, font)));
    }

    private string WrapLine(string line, Font font) {
        var wrapped = new StringBuilder(line.Length);
        var lineStart = 0;
        var wordStart = 0;
        var width = 0;
        var widthBeforeWord = 0;

        foreach (var rune in line.EnumerateRunes()) {
            var advance = font.GetCharMetrics(rune, 1f)?.Advance ?? 0;

            // Spaces at the end of a line may stick out, as they're removed if anything comes after them
            if (rune.Value != ' ') {
                if (width + advance > _maxTextWidth) {
                    var lineEnd = TrimSpaces(wordStart);

                    if (lineEnd > lineStart) { // Not the first word, so it starts the next line
                        // Windows counts the space before it in the width of this one, if there's room for that
                        var lineBreak = widthBeforeWord <= _maxTextWidth ? " \n" : "\n";
                        wrapped.Remove(lineEnd, wordStart - lineEnd).Insert(lineEnd, lineBreak);
                        lineStart = wordStart = lineEnd + lineBreak.Length;
                        width -= widthBeforeWord;
                    }
                }

                if (width + advance > _maxTextWidth && wrapped.Length > lineStart) { // The word is too long for a line
                    wrapped.Append('\n');
                    lineStart = wordStart = wrapped.Length;
                    width = 0;
                }
            }

            wrapped.Append(rune.ToString());
            width += advance;

            if (rune.Value == ' ') {
                wordStart = wrapped.Length;
                widthBeforeWord = width;
            }
        }

        return wrapped.ToString(0, width > _maxTextWidth ? TrimSpaces(wrapped.Length) : wrapped.Length);

        // Returns where the text before the position ends
        int TrimSpaces(int position) {
            while (position > lineStart && wrapped[position - 1] == ' ')
                position--;

            return position;
        }
    }
}
