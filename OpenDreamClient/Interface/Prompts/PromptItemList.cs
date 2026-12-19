using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

/// <summary>
/// An <see cref="ItemList"/> with a horizontal scroll bar for entries wider than it. The ItemList itself only scrolls up
/// and down and cuts them off, so it's made as wide as its widest entry here, and moved sideways.
/// </summary>
internal sealed class PromptItemList : Control {
    private const float ScrollSpeed = 50;

    public readonly ItemList Items;

    private readonly HScrollBar _scrollBar = new() {
        VerticalAlignment = VAlignment.Bottom,
        Visible = false
    };

    private readonly string[] _entries;
    private (Font Font, float Scale)? _measuredWith;
    private float _entriesWidth;

    public PromptItemList(string[] entries) {
        _entries = entries;
        Items = new WideItemList(this);
        Items.AddItems(entries);

        MouseFilter = MouseFilterMode.Pass;
        RectClipContent = true;
        AddChild(Items);
        AddChild(_scrollBar);

        _scrollBar.OnValueChanged += _ => InvalidateArrange();
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        Items.Measure(availableSize);
        _scrollBar.Measure(availableSize);

        // Not as wide as the entries, or the window would grow with them
        var height = Items.DesiredSize.Y;
        if (GetEntriesWidth() > availableSize.X)
            height += _scrollBar.DesiredSize.Y;

        return new Vector2(0, height);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize) {
        var listSize = finalSize;

        _scrollBar.Visible = GetEntriesWidth() > finalSize.X;
        if (_scrollBar.Visible) {
            // The vertical scroll bar is drawn over the list, so leave room to scroll the entries out from under it
            var verticalBarWidth = 0f;
            foreach (var child in Items.Children)
                verticalBarWidth = Math.Max(verticalBarWidth, child.DesiredSize.X);

            listSize.X = GetEntriesWidth() + verticalBarWidth;
            listSize.Y = Math.Max(0, finalSize.Y - _scrollBar.DesiredSize.Y);
            _scrollBar.MaxValue = listSize.X;
            _scrollBar.Page = finalSize.X;
            _scrollBar.Arrange(UIBox2.FromDimensions(Vector2.Zero, finalSize));
        }

        var scrolled = _scrollBar.Visible ? _scrollBar.Value : 0;
        Items.InvalidateArrange(); // Its scroll bar moves even if the list itself doesn't
        Items.Arrange(UIBox2.FromDimensions(new Vector2(-scrolled, 0), listSize));
        return finalSize;
    }

    protected override void Draw(DrawingHandleScreen handle) {
        base.Draw(handle);

        // Behind the horizontal scroll bar
        Items.ActualBackground.Draw(handle, PixelSizeBox, UIScale);
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args) {
        base.MouseWheel(args);

        // Only what the list didn't take arrives here: the mouse is over the horizontal scroll bar
        ScrollSideways(args.Delta.X != 0 ? args.Delta.X : -args.Delta.Y);
        args.Handle();
    }

    private void ScrollSideways(float steps) {
        _scrollBar.ValueTarget += steps * ScrollSpeed;
    }

    /// <summary>
    /// The width the ItemList needs to draw every entry in full. It leaves out the characters that don't fit.
    /// </summary>
    private float GetEntriesWidth() {
        var font = Items.ActualFont;
        if (_measuredWith == (font, UIScale))
            return _entriesWidth;

        var widest = 0;
        foreach (var entry in _entries) {
            var width = 0;
            foreach (var rune in entry.EnumerateRunes()) {
                if (font.TryGetCharMetrics(rune, UIScale, out var metrics))
                    width += metrics.Advance;
            }

            widest = Math.Max(widest, width);
        }

        // ItemList starts the text 5 pixels into the item. The other pixel is for rounding.
        _entriesWidth = (widest + 5 + 1) / UIScale + Items.ActualItemBackground.MinimumSize.X;
        _measuredWith = (font, UIScale);
        return _entriesWidth;
    }

    private sealed class WideItemList(PromptItemList owner) : ItemList {
        private readonly IInputManager _inputManager = IoCManager.Resolve<IInputManager>();

        protected override Vector2 MeasureOverride(Vector2 availableSize) {
            // ItemList doesn't do this, and the width of its scroll bar is needed before it's first arranged
            foreach (var child in Children)
                child.Measure(availableSize);

            return base.MeasureOverride(availableSize);
        }

        protected override Vector2 ArrangeOverride(Vector2 finalSize) {
            // Keeps the vertical scroll bar at the right edge of what's visible, instead of at the end of the widest entry
            var visibleEnd = owner._scrollBar.Visible ? owner._scrollBar.Value + owner._scrollBar.Page : finalSize.X;

            foreach (var child in Children)
                child.Arrange(UIBox2.FromDimensions(Vector2.Zero, finalSize with { X = visibleEnd }));

            return finalSize;
        }

        protected override void MouseWheel(GUIMouseWheelEventArgs args) {
            if (owner._scrollBar.Visible) {
                if (args.Delta.X != 0) { // A touchpad can scroll both ways at once
                    owner.ScrollSideways(args.Delta.X);
                    args.Handle();
                } else if (_inputManager.IsKeyDown(Keyboard.Key.Shift)) {
                    owner.ScrollSideways(-args.Delta.Y);
                    args.Handle();
                    return;
                }
            }

            base.MouseWheel(args);
        }
    }
}
