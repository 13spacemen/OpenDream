using Robust.Client.Graphics;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// The part of a scroll bar that moves, as a line down the middle of it like in Windows 11
/// </summary>
/// <param name="margin">The space on the left of the scroll bar that isn't drawn as part of it</param>
public sealed class StyleBoxScrollThumb(bool vertical, float thickness, float margin = 0) : StyleBox {
    /// <summary>The width of a scroll bar in Windows, and the size of the arrows at its ends, which only show under the mouse</summary>
    public const float BarWidth = 17;

    private static readonly Color Color = Color.FromHex("#858585");

    /// <summary>Its ends are rounded, which leaves only their last pixels a bit lighter</summary>
    private static readonly Color EndColor = Color.WithAlpha(0.92f);

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) {
        var line = MathF.Max(1, MathF.Round(thickness * uiScale));
        var arrow = BarWidth * uiScale;

        if (vertical) {
            box = new UIBox2(box.Left + 2 * margin * uiScale, box.Top + arrow, box.Right, box.Bottom - arrow);
            if (box.Bottom - box.Top < 2)
                return;

            var left = MathF.Floor((box.Left + box.Right - line) / 2);
            var bottom = MathF.Round(box.Bottom); // Windows leaves out the part of a pixel from its length
            var top = bottom - MathF.Floor(box.Height + 0.01f);
            handle.DrawRect(new UIBox2(left, top, left + line, top + 1), EndColor);
            handle.DrawRect(new UIBox2(left, top + 1, left + line, bottom - 1), Color);
            handle.DrawRect(new UIBox2(left, bottom - 1, left + line, bottom), EndColor);
        } else {
            box = new UIBox2(box.Left + arrow, box.Top, box.Right - arrow, box.Bottom);
            if (box.Right - box.Left < 2)
                return;

            var top = MathF.Floor((box.Top + box.Bottom - line) / 2);
            var right = MathF.Round(box.Right);
            var left = right - MathF.Floor(box.Width + 0.01f);
            handle.DrawRect(new UIBox2(left, top, left + 1, top + line), EndColor);
            handle.DrawRect(new UIBox2(left + 1, top, right - 1, top + line), Color);
            handle.DrawRect(new UIBox2(right - 1, top, right, top + line), EndColor);
        }
    }

    protected override float GetDefaultContentMargin(Margin side) {
        // The engine keeps the thumb at least this long, and moves it over what's left of the bar. That's where the arrows are.
        if (side == (vertical ? Margin.Top : Margin.Left))
            return BarWidth * 2;

        return side is Margin.Left or Margin.Top ? BarWidth : 0;
    }
}
