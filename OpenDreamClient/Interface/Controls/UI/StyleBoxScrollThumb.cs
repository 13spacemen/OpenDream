using Robust.Client.Graphics;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// The part of a scroll bar that moves, as a line down the middle of it like in Windows 11
/// </summary>
public sealed class StyleBoxScrollThumb(bool vertical, float thickness) : StyleBox {
    /// <summary>The width of a scroll bar in Windows</summary>
    public const float BarWidth = 17;

    private static readonly Color Color = Color.FromHex("#868686");

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) {
        var line = MathF.Max(1, MathF.Round(thickness * uiScale));

        if (vertical) {
            var left = MathF.Floor((box.Left + box.Right - line) / 2);
            handle.DrawRect(new UIBox2(left, box.Top, left + line, box.Bottom), Color);
        } else {
            var top = MathF.Floor((box.Top + box.Bottom - line) / 2);
            handle.DrawRect(new UIBox2(box.Left, top, box.Right, top + line), Color);
        }
    }

    protected override float GetDefaultContentMargin(Margin margin) {
        return margin is Margin.Left or Margin.Top ? BarWidth : 0;
    }
}
