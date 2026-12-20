using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.RichText;

namespace OpenDreamClient.Interface.Html;

/// <summary>
/// The font of a link's text. Only the font is told where each letter goes, so this is what notes where the link is.
/// </summary>
public sealed class LinkFont(Font font, string href) : Font {
    /// <param name="Box">In pixels, on one line. A link that wraps has several.</param>
    /// <param name="Underline">The top of the underline</param>
    public readonly record struct DrawnLink(UIBox2 Box, float Underline, Color Color, string Href);

    /// <summary>Gets the links that are drawn. Only set while a <see cref="Controls.UI.LinkLabel"/> draws its text.</summary>
    public static List<DrawnLink>? DrawnLinks;

    public readonly Font Font = font;

    public override int GetAscent(float scale) => Font.GetAscent(scale);
    public override int GetHeight(float scale) => Font.GetHeight(scale);
    public override int GetDescent(float scale) => Font.GetDescent(scale);
    public override int GetLineHeight(float scale) => Font.GetLineHeight(scale);
    public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true) => Font.GetCharMetrics(rune, scale, fallback);

    public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, Color color, bool fallback = true) {
        var advance = Font.DrawChar(handle, rune, baseline, scale, color, fallback);

        // The engine draws the space that a line wraps at on the next line, under its first letter
        if (DrawnLinks is not { } links || advance <= 0 || (baseline.X <= 0 && Rune.IsWhiteSpace(rune)))
            return advance;

        var link = new DrawnLink(
            new UIBox2(baseline.X, baseline.Y - Font.GetAscent(scale), baseline.X + advance, baseline.Y + Font.GetDescent(scale)),
            MathF.Round(baseline.Y) + 1, color, href);

        // One box for a whole line of it, rather than one for each letter
        if (links.Count > 0 && links[^1] is var last && last.Href == href && last.Color == color && last.Underline == link.Underline &&
            last.Box.Right == link.Box.Left && last.Box.Top == link.Box.Top && last.Box.Bottom == link.Box.Bottom) {
            links[^1] = last with { Box = new UIBox2(last.Box.TopLeft, link.Box.BottomRight) };
        } else {
            links.Add(link);
        }

        return advance;
    }

    public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, TextOutline outline, bool fallback = true) =>
        Font.DrawCharOutline(handle, rune, baseline, scale, outline, fallback);
}
