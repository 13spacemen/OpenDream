using System.Linq;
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
/// Lays out the lines of a stat panel like BYOND does. Its children are the name, the value and the suffix of each line.
/// </summary>
internal sealed class StatPanelGrid : Container {
    private const int Columns = 3;
    private const float Margins = InfoGridRow.MarginLeft + InfoGridRow.MarginRight;
    private const float RowGap = 4; // Below a line that's higher than one of text
    private const float IconOverlap = 2; // A column is this much less wide than the icon and text in it need

    private readonly float[] _widths = new float[Columns];

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        // Each column is as wide as its longest text. The margins stay if there is none.
        // The suffixes are measured before the values, which wrap in what's left.
        foreach (var column in new[] { 0, 2, 1 }) {
            var available = availableSize;
            if (column == 1)
                available.X = Math.Max(0, availableSize.X - _widths[0] - _widths[2] - InfoGridRow.MarginLeft);

            var width = 0f;
            for (int i = column; i < ChildCount; i += Columns) {
                GetChild(i).Measure(available);
                width = Math.Max(width, GetChild(i).DesiredSize.X - (GetChild(i).Children.Any(child => child is StatIcon { Visible: true }) ? IconOverlap : 0));
            }

            _widths[column] = column == 2 && width == 0 ? 0 : width + Margins;
        }

        var height = 0f;
        for (int i = 0; i < ChildCount; i += Columns)
            height += GetRowHeight(i);

        return new Vector2(_widths[0] + _widths[1] + _widths[2] - InfoGridRow.MarginRight, height);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize) {
        var y = 0f;
        for (int i = 0; i < ChildCount; i += Columns) {
            var height = GetRowHeight(i);
            var x = 0f;

            for (int column = 0; column < Columns; column++) {
                var left = x + InfoGridRow.MarginLeft;
                x += _widths[column];

                // Without suffixes, all that's left of a line belongs to its value
                var right = column == 1 && _widths[2] == 0 ? finalSize.X : x;
                GetChild(i + column).Arrange(new UIBox2(left, y, Math.Max(left, right), y + height));
            }

            y += height;
        }

        return finalSize;
    }

    private float GetRowHeight(int index) {
        var content = 0f;
        for (int column = 0; column < Columns; column++)
            content = Math.Max(content, GetChild(index + column).DesiredSize.Y);

        return Math.Max(index == 0 ? InfoGridRow.FirstHeight : InfoGridRow.Height, content + RowGap);
    }
}
