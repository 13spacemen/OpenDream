using Robust.Client.Graphics;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// What's behind an entry of a Windows list box. The entries are 15 pixels high, which is less than their font is,
/// and their text starts at 2 pixels while ItemList adds 5.
/// </summary>
public sealed class StyleBoxListItem(Color color) : StyleBox {
    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale) {
        if (color.A != 0)
            handle.DrawRect(box, color);
    }

    protected override float GetDefaultContentMargin(Margin margin) {
        return margin switch {
            Margin.Left => -3,
            Margin.Top or Margin.Bottom => -1,
            _ => 0
        };
    }
}
