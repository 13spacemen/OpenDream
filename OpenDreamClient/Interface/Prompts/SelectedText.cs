using System.Linq;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

/// <summary>
/// Draws the text of an edit control in white on blue, as Windows does with what's selected. The engine's own controls
/// draw their selection over the text. This goes over one of those while all of its text is selected, as it is when
/// a prompt opens. Text that doesn't fit is left to the control, which may have scrolled.
/// </summary>
/// <param name="getText">Gets what's selected if that's all of the text, or else an empty string</param>
internal sealed class SelectedText(Func<string> getText) : Control {
    protected override void Draw(DrawingHandleScreen handle) {
        base.Draw(handle);

        var text = getText();
        if (text.Length == 0)
            return;

        if (!TryGetStyleProperty<Font>(Label.StylePropertyFont, out var font))
            font = UserInterfaceManager.ThemeDefaults.DefaultFont;

        var lines = text.Split('\n');
        var widths = lines.Select(line => line.EnumerateRunes().Sum(rune => font.GetCharMetrics(rune, UIScale)?.Advance ?? 0)).ToArray();
        var lineHeight = font.GetLineHeight(UIScale);
        if (widths.Max() > PixelWidth || lineHeight * lines.Length > PixelHeight)
            return;

        for (var i = 0; i < lines.Length; i++) {
            var baseLine = new Vector2(0, i * lineHeight + font.GetAscent(UIScale));

            // In Windows it goes on for a pixel after the text
            var end = widths[i] + MathF.Max(1, MathF.Round(UIScale));
            handle.DrawRect(new UIBox2(0, i * lineHeight, end, (i + 1) * lineHeight), DreamStylesheet.SelectionColor);
            foreach (var rune in lines[i].EnumerateRunes())
                baseLine.X += font.DrawChar(handle, rune, baseLine, UIScale, Color.White);
        }
    }
}
