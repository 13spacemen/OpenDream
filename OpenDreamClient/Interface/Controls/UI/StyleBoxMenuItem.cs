using Robust.Client.Graphics;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// What's behind an entry of a menu: a box with round corners, a little narrower than the menu
/// </summary>
/// <param name="sideMargin">How far the box is from the sides of the menu</param>
public sealed class StyleBoxMenuItem(Color color, float sideMargin = 5) : StyleBox {

    /// <summary>How far the top and bottom lines of the box are from its sides</summary>
    private static readonly float[] Corner = [2, 1];

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) {
        if (color.A == 0)
            return;

        var left = box.Left + sideMargin * uiScale;
        var right = box.Right - sideMargin * uiScale;
        for (var i = 0; i < Corner.Length; i++) {
            var inset = Corner[i] * uiScale;

            handle.DrawRect(new UIBox2(left + inset, box.Top + i * uiScale, right - inset, box.Top + (i + 1) * uiScale), color);
            handle.DrawRect(new UIBox2(left + inset, box.Bottom - (i + 1) * uiScale, right - inset, box.Bottom - i * uiScale), color);
        }

        handle.DrawRect(new UIBox2(left, box.Top + Corner.Length * uiScale, right, box.Bottom - Corner.Length * uiScale), color);
    }

    protected override float GetDefaultContentMargin(Margin margin) => 0;
}
