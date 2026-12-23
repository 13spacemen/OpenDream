using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// Tabs that are laid out as Windows does when they don't fit next to each other: in rows that are as wide as the control,
/// with the row of the selected tab at the bottom. Compared with BYOND 516.1689.
/// </summary>
[Virtual]
internal class WindowsTabContainer : TabContainer {
    /// <summary>How many pixels the tabs in a row are away from the sides</summary>
    private const int Edge = 2;

    /// <summary>How far the selected tab is above the others, into the row above it</summary>
    private const int Raised = 2;

    public readonly record struct TabPlace(int Row, int Left, int Width);

    private readonly record struct Tab(int Index, UIBox2 Box, Vector2 TitlePosition, StyleBox? Style, string Title);

    private readonly List<Tab> _rowTabs = new(); // Only when there's more than one row. The rows from the top.
    private float _rowsHeight;

    /// <summary>
    /// Where the tabs go if there's more than one row of them. This does what Windows' tab control does (comctl32 5.82).
    /// </summary>
    /// <param name="widths">How wide the tabs are when they're in one row</param>
    /// <param name="selected">The index of the selected one, or -1</param>
    /// <returns>Null if they fit in one row</returns>
    public static TabPlace[]? PlaceInRows(IReadOnlyList<int> widths, int availableWidth, int selected, int pixel = 1) {
        var edge = Edge * pixel;
        var controlWidth = availableWidth + edge; // Theirs starts to the left of the first tab
        var lefts = new int[widths.Count];
        var rows = new int[widths.Count];
        var next = edge;
        for (var i = 0; i < widths.Count; i++) {
            var width = widths[i];
            var limit = controlWidth - edge;
            if (i > 0 && (limit < next || (limit <= next + width && width < limit))) {
                rows[i] = rows[i - 1] + 1;
                next = edge;
            } else if (i > 0) {
                rows[i] = rows[i - 1];
            }

            lefts[i] = next;
            next += width;
        }

        if (widths.Count == 0 || rows[^1] == 0)
            return null;

        FillLastRow();

        var places = new TabPlace[widths.Count];
        for (int first = 0, end; first < widths.Count; first = end) {
            end = first + 1;
            while (end < widths.Count && rows[end] == rows[first])
                end++;

            // They're made wider to fill the row, the first ones by a pixel more if it can't be the same for all of them
            var (added, rest) = Math.DivRem(controlWidth - Right(end - 1) - edge, end - first);
            var left = 0;
            for (var i = first; i < end; i++) {
                var width = widths[i] + added + (rest != 0 ? 1 : 0);
                if (rest != 0)
                    rest--;

                places[i] = new TabPlace(rows[i], left, width);
                left += width;
            }
        }

        // The row of the selected tab goes to the bottom
        if (selected != -1) {
            var selectedRow = rows[selected];
            for (var i = 0; i < places.Length; i++)
                places[i] = places[i] with { Row = rows[i] == selectedRow ? rows[^1] : rows[i] > selectedRow ? rows[i] - 1 : rows[i] };
        }

        return places;

        int Right(int tab) => lefts[tab] + widths[tab];

        // Moves tabs to the last row until it's about as full as the one above it
        void FillLastRow() {
            var last = widths.Count - 1;
            var tab = last - 1;
            while (rows[tab] == rows[last]) {
                if (tab < 1)
                    return;

                tab--;
            }

            for (var moved = 0; tab > 0; moved++, tab--) {
                if (controlWidth - Right(last) <= controlWidth / 8 - Right(tab) + controlWidth || !TryMoveDown(last, tab, moved))
                    return;
            }
        }

        // Moves a tab to the row below, and one from each of the rows above it to replace it
        bool TryMoveDown(int rowEnd, int tab, int rowsAbove) {
            while (true) {
                if (controlWidth - Right(rowEnd) < widths[tab] + 2 * edge)
                    return false;

                lefts[tab] = lefts[tab + 1];
                rows[tab] = rows[rowEnd];
                for (var i = tab + 1; i <= rowEnd; i++)
                    lefts[i] += widths[tab];

                if (rowsAbove == 0)
                    return true;
                if (rows[tab] < 2)
                    return false;

                var row = rows[tab];
                rowEnd = tab - 1;
                do {
                    if (tab < 1)
                        return false;

                    tab--;
                } while (rows[tab] == row - 1);

                rowsAbove--;
            }
        }
    }

    private void FindRows(float availableWidth) {
        _rowTabs.Clear();
        _rowsHeight = 0;
        if (!TabsVisible || !float.IsFinite(availableWidth))
            return;

        var font = GetFont();
        var tabs = new List<(int Index, string Title, int TitleWidth, StyleBox? Style, Vector2 Size)>();
        for (var i = 0; i < ChildCount; i++) {
            if (!GetTabVisible(i))
                continue;

            var title = GetActualTabTitle(i);
            var titleWidth = GetWidth(title);

            TryGetStyleProperty<StyleBox>(i == CurrentTab ? StylePropertyTabStyleBox : StylePropertyTabStyleBoxInactive, out var style);
            var size = new Vector2(titleWidth, font.GetHeight(UIScale));
            title = title.Trim(PixelLetters.HairSpace);
            tabs.Add((i, title, GetWidth(title), style, style?.GetEnvelopBox(Vector2.Zero, size, UIScale).Size ?? size));
        }

        var pixel = (int)MathF.Max(1, MathF.Floor(UIScale));
        var widths = tabs.Select(tab => (int)MathF.Round(tab.Size.X)).ToList();
        if (PlaceInRows(widths, (int)(availableWidth * UIScale), tabs.FindIndex(tab => tab.Index == CurrentTab), pixel) is not { } places)
            return;

        var rowHeight = tabs.Max(tab => tab.Size.Y);
        var rowDistance = rowHeight - Raised * pixel;
        for (var i = 0; i < tabs.Count; i++) {
            var (index, title, titleWidth, style, _) = tabs[i];
            var place = places[i];
            var box = UIBox2.FromDimensions(new Vector2(place.Left, place.Row * rowDistance), new Vector2(place.Width, rowHeight));
            var top = (style?.GetContentBox(box, UIScale) ?? box).Top;

            _rowTabs.Add(new Tab(index, box, new Vector2(place.Left + MathF.Floor((place.Width - titleWidth) / 2f), top), style, title));
        }

        _rowTabs.Sort((a, b) => a.Box.Top != b.Box.Top ? a.Box.Top.CompareTo(b.Box.Top) : a.Index.CompareTo(b.Index));
        _rowsHeight = places.Max(place => place.Row) * rowDistance + rowHeight;

        int GetWidth(string text) => text.EnumerateRunes().Sum(rune => font.GetCharMetrics(rune, UIScale)?.Advance ?? 0);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        FindRows(availableSize.X);
        if (_rowTabs.Count == 0)
            return base.MeasureOverride(availableSize);

        var around = new Vector2(0, _rowsHeight / UIScale) + (GetPanel()?.MinimumSize ?? Vector2.Zero);
        var size = Vector2.Zero;
        foreach (var child in Children) {
            if (!child.Visible)
                continue;

            child.Measure(availableSize - around);
            size = Vector2.Max(size, child.DesiredSize);
        }

        return size + around;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize) {
        FindRows(finalSize.X);
        if (_rowTabs.Count == 0)
            return base.ArrangeOverride(finalSize);

        var box = new UIBox2i(0, (int)_rowsHeight, (int)(finalSize.X * UIScale), (int)(finalSize.Y * UIScale));
        var child = GetChild(CurrentTab);
        child.Visible = true;
        child.ArrangePixel(GetPanel() is { } panel ? (UIBox2i)panel.GetContentBox(box, UIScale) : box);
        return finalSize;
    }

    protected override void Draw(DrawingHandleScreen handle) {
        if (_rowTabs.Count == 0) {
            base.Draw(handle);
            return;
        }

        GetPanel()?.Draw(handle, new UIBox2(0, _rowsHeight, PixelWidth, PixelHeight), UIScale);

        var font = GetFont();
        TryGetStyleProperty(stylePropertyTabFontColor, out Color activeColor);
        TryGetStyleProperty(StylePropertyTabFontColorInactive, out Color inactiveColor);
        foreach (var (index, box, titlePosition, style, title) in _rowTabs) {
            // The selected one covers the bottom of the tabs above it, also where its corners are cut off
            if (index == CurrentTab)
                handle.DrawRect(box, (style as StyleBoxBevel)?.Background ?? DreamStylesheet.DefaultBackgroundColor);

            style?.Draw(handle, box, UIScale);

            var color = index == CurrentTab ? TabFontColorOverride ?? activeColor : TabFontColorInactiveOverride ?? inactiveColor;
            var baseline = titlePosition + new Vector2(0, font.GetAscent(UIScale));
            foreach (var rune in title.EnumerateRunes())
                baseline.X += font.DrawChar(handle, rune, baseline, UIScale, color);
        }
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args) {
        if (_rowTabs.Count == 0) {
            base.KeyBindDown(args);
            return;
        }

        if (args.Function != EngineKeyFunctions.UIClick || args.RelativePixelPosition.Y < 0 || args.RelativePixelPosition.Y > _rowsHeight)
            return;

        args.Handle();
        if (TryGetTabAt(args.RelativePixelPosition, out var tab))
            CurrentTab = tab.Value;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args) {
        base.MouseMove(args);

        if (_rowTabs.Count > 0)
            DefaultCursorShape = TryGetTabAt(args.RelativePixelPosition, out _) ? CursorShape.Pointer : CursorShape.Arrow;
    }

    private bool TryGetTabAt(Vector2 pixel, [NotNullWhen(true)] out int? index) {
        index = null;
        foreach (var tab in _rowTabs) { // The lower ones are on top
            if (tab.Box.Contains(pixel))
                index = tab.Index;
        }

        return index != null;
    }

    private StyleBox? GetPanel() {
        if (PanelStyleBoxOverride != null)
            return PanelStyleBoxOverride;

        return TryGetStyleProperty<StyleBox>(StylePropertyPanelStyleBox, out var box) ? box : null;
    }

    private Font GetFont() => TryGetStyleProperty<Font>("font", out var font) ? font : UserInterfaceManager.ThemeDefaults.DefaultFont;
}
