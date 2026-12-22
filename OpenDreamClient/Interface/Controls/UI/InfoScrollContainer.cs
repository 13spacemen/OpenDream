using System.Linq;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// Scrolls the contents of a tab in an INFO control.
/// Unlike RT's, it gives them the width of the scroll bar too while they fit without scrolling.
/// </summary>
internal sealed class InfoScrollContainer : ScrollContainer {
    public InfoScrollContainer() {
        HScrollEnabled = false;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        var size = base.MeasureOverride(availableSize);
        var bar = Children.OfType<VScrollBar>().Single();
        var withoutBar = availableSize with { X = availableSize.X + bar.DesiredSize.X };

        base.MeasureOverride(withoutBar);
        if (Children.All(child => child is ScrollBar || child.DesiredSize.Y <= availableSize.Y))
            return size;

        return base.MeasureOverride(availableSize);
    }
}
