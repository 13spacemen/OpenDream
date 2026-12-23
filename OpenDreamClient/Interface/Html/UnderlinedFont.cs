using System.Text;
using Robust.Client.Graphics;

namespace OpenDreamClient.Interface.Html;

/// <summary>
/// The font of text that's underlined, which <see cref="Controls.UI.OutputLabel"/> does. A label only knows the font of its text.
/// </summary>
/// <param name="font">What the text is drawn in</param>
/// <param name="href">Where it links to, if it's the text of a link</param>
public sealed class UnderlinedFont(Font font, string? href) : Font {
    public readonly Font Font = font;
    public readonly string? Href = href;

    public override int GetAscent(float scale) => Font.GetAscent(scale);
    public override int GetHeight(float scale) => Font.GetHeight(scale);
    public override int GetDescent(float scale) => Font.GetDescent(scale);
    public override int GetLineHeight(float scale) => Font.GetLineHeight(scale);
    public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true) => Font.GetCharMetrics(rune, scale, fallback);

    public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, Color color, bool fallback = true) =>
        Font.DrawChar(handle, rune, baseline, scale, color, fallback);

    public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, TextOutline outline, bool fallback = true) =>
        Font.DrawCharOutline(handle, rune, baseline, scale, outline, fallback);
}
