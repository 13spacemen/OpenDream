using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// The control responsible for sizing & layout of verb panels in INFO controls
/// Necessary because RT's grid control can't dynamically adjust the amount of columns
/// </summary>
public sealed class VerbPanelGrid : Container {
    /// <summary>The space between two columns. BYOND has it as wide as the text "IX".</summary>
    private const float ColumnGap = 10;

    private int _columns;
    private Vector2 _cellSize;

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        var largest = Vector2.Zero;
        int childCount = 0;

        // Measure every child to find the largest one
        foreach (var child in Children) {
            child.Measure(availableSize);
            largest = Vector2.Max(largest, child.DesiredSize);

            childCount++;
        }

        if (childCount == 0)
            return Vector2.Zero;

        // Find the maximum amount of columns we can fit in the available space
        if (float.IsPositiveInfinity(availableSize.X)) {
            // Just go with 3 if we have infinite horizontal space
            _columns = 3;
        } else {
            _columns = Math.Min(
                (int)((availableSize.X + ColumnGap) / (largest.X + ColumnGap)), // There's no gap after the last one
                childCount
            );
            _columns = Math.Max(_columns, 1);
        }

        // Like in BYOND, the columns are only as wide as the widest verb. What's left of the width stays empty.
        _cellSize = largest;

        // Amount of rows is the number of children divided by the columns, rounded up
        int rows = (int)Math.Ceiling((double)childCount / _columns);

        return new Vector2((_cellSize.X + ColumnGap) * _columns - ColumnGap, GetRowPosition(rows));
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize) {
        Vector2 cellPosition = Vector2.Zero;
        int currentColumn = 0;
        int currentRow = 0;

        foreach (var child in Children) {
            child.Arrange(UIBox2.FromDimensions(cellPosition, _cellSize with { Y = GetRowPosition(currentRow + 1) - cellPosition.Y }));

            currentColumn++;
            if (currentColumn == _columns) {
                currentColumn = 0;
                currentRow++;

                cellPosition.X = 0;
                cellPosition.Y = GetRowPosition(currentRow);
            } else {
                cellPosition.X += _cellSize.X + ColumnGap;
            }
        }

        return finalSize;
    }

    private float GetRowPosition(int row) {
        return row == 0 ? 0 : Math.Max(InfoGridRow.FirstHeight, _cellSize.Y) + (row - 1) * Math.Max(InfoGridRow.Height, _cellSize.Y);
    }
}
