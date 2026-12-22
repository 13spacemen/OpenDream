using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>The rows and margins of the grids in INFO controls, which BYOND doesn't fit to their font</summary>
internal static class InfoGridRow {
    /// <summary>The grid starts out with this row. BYOND inserts the others later, which are less high.</summary>
    public const float FirstHeight = 22;
    public const float Height = 19;

    public const float MarginLeft = 3;
    public const float MarginRight = 9;
}

/// <summary>
/// Lays out the lines of a stat panel like BYOND does. Its children are the name and the value of each line.
/// </summary>
internal sealed class StatPanelGrid : Container {
    private const float Margins = InfoGridRow.MarginLeft + InfoGridRow.MarginRight;
    private const float RowGap = 4; // Below a line that's higher than one of text

    private float _nameWidth;

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        // As wide as the longest name. The margins stay if there are no names.
        _nameWidth = Margins;
        for (int i = 0; i < ChildCount; i += 2) {
            GetChild(i).Measure(availableSize);
            _nameWidth = Math.Max(_nameWidth, GetChild(i).DesiredSize.X + Margins);
        }

        var valueWidth = 0f;
        var height = 0f;
        for (int i = 0; i < ChildCount; i += 2) {
            var value = GetChild(i + 1);

            value.Measure(availableSize with { X = Math.Max(0, availableSize.X - _nameWidth - InfoGridRow.MarginLeft) });
            valueWidth = Math.Max(valueWidth, value.DesiredSize.X);
            height += GetRowHeight(i);
        }

        return new Vector2(_nameWidth + InfoGridRow.MarginLeft + valueWidth, height);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize) {
        var y = 0f;
        for (int i = 0; i < ChildCount; i += 2) {
            var height = GetRowHeight(i);
            var valueLeft = _nameWidth + InfoGridRow.MarginLeft;

            GetChild(i).Arrange(new UIBox2(InfoGridRow.MarginLeft, y, _nameWidth, y + height));
            GetChild(i + 1).Arrange(new UIBox2(valueLeft, y, Math.Max(valueLeft, finalSize.X), y + height));
            y += height;
        }

        return finalSize;
    }

    private float GetRowHeight(int index) {
        var content = Math.Max(GetChild(index).DesiredSize.Y, GetChild(index + 1).DesiredSize.Y);

        return Math.Max(index == 0 ? InfoGridRow.FirstHeight : InfoGridRow.Height, content + RowGap);
    }
}
