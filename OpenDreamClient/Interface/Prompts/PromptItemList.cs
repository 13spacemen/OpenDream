using System.Linq;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using OpenDreamClient.Interface.Controls.UI;
using Robust.Shared.Timing;

namespace OpenDreamClient.Interface.Prompts;

/// <summary>
/// An <see cref="ItemList"/> with a horizontal scroll bar for entries wider than it. The ItemList itself only scrolls up
/// and down and cuts them off, so it's made as wide as its widest entry here, and moved sideways.
/// It's also used with the keyboard as BYOND's, a Windows list box: typing selects an entry by how it starts.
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

    private readonly PromptWindow? _prompt;

    public PromptItemList(string[] entries, PromptWindow? prompt = null) {
        _entries = entries;
        _prompt = prompt;
        Items = new WideItemList(this) { CanKeyboardFocus = true };
        Items.AddItems(entries);
        foreach (var child in Items.Children)
            child.AddStyleClass(DreamStylesheet.StyleClassList);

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
        /// <summary>Windows draws the dotted line in the opposite of the colour it's on</summary>
        private static readonly Color FocusColor = new(1 - DreamStylesheet.SelectionColor.R, 1 - DreamStylesheet.SelectionColor.G,
            1 - DreamStylesheet.SelectionColor.B);

        private static readonly TimeSpan TypingTimeout = TimeSpan.FromSeconds(1);

        private readonly IInputManager _inputManager = IoCManager.Resolve<IInputManager>();
        private readonly IGameTiming _timing = IoCManager.Resolve<IGameTiming>();

        private string _typed = string.Empty;
        private TimeSpan _typedAt;
        private int _typedSelection; // The entry that was selected by typing it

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

        protected override void Draw(DrawingHandleScreen handle) {
            base.Draw(handle);

            // The list has one colour for all of its text, and black is hard to read on what's selected
            var bar = VerticalBar;
            var right = bar.Visible ? bar.PixelPosition.X : PixelWidth; // The entries go on below the scroll bar
            foreach (var item in GetSelected()) {
                if (item.Region is not { } region || item.Text == null || !region.Intersects(PixelSizeBox))
                    continue;

                ActualSelectedItemBackground.Draw(handle, region, UIScale);
                DrawSelectedText(handle, item.Text, ActualSelectedItemBackground.GetContentBox(region, UIScale));
                if (owner._prompt?.ShowsFocus == true)
                    StyleBoxBevel.DrawDots(handle, region with { Right = Math.Min(region.Right, right) }, MathF.Max(1, MathF.Round(UIScale)), FocusColor);
            }
        }

        private void DrawSelectedText(DrawingHandleScreen handle, string text, UIBox2 box) {
            // Where ItemList draws it
            var font = ActualFont;
            var offset = (int)(box.Height - font.GetHeight(UIScale)) / 2;
            var baseLine = new Vector2i(5, offset + font.GetAscent(UIScale)) + box.TopLeft;

            foreach (var rune in text.EnumerateRunes()) {
                if (!font.TryGetCharMetrics(rune, UIScale, out var metrics))
                    continue;

                if (baseLine.X >= box.Left && baseLine.X + metrics.Advance <= box.Right)
                    font.DrawChar(handle, rune, baseLine, UIScale, Color.White);
                baseLine += new Vector2(metrics.Advance, 0);
            }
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

        protected override void FrameUpdate(FrameEventArgs args) {
            base.FrameUpdate(args);

            // A Windows list box only counts the entries that fit in it entirely, and there's always one at its top
            var entryHeight = GetEntryHeight();
            VerticalBar.Page = Math.Max(1, MathF.Floor(PixelHeight / entryHeight)) * entryHeight;
            VerticalBar.Value = MathF.Round(VerticalBar.ValueTarget / entryHeight) * entryHeight;

            // Only once the prompt's window has the focus, or the main window would forget which of its controls had it.
            // Clicking something else in the prompt takes it from the list for as long as the mouse button is held.
            if (UserInterfaceManager is { KeyboardFocused: null, ControlFocused: null } && Root?.Window is { IsFocused: true })
                GrabKeyboardFocus();
        }

        protected override void KeyboardFocusEntered() {
            base.KeyboardFocusEntered();

            Root?.Window?.TextInputStart();
            _inputManager.FirstChanceOnKeyEvent += MoveSelection; // Some of the keys have no function bound to them
        }

        protected override void KeyboardFocusExited() {
            base.KeyboardFocusExited();

            Root?.Window?.TextInputStop();
            _inputManager.FirstChanceOnKeyEvent -= MoveSelection;
        }

        private void MoveSelection(KeyEventArgs args, KeyEventType type) {
            if (type == KeyEventType.Up)
                return;

            var selected = GetSelectedIndex();
            var page = Math.Max(1, (int)(VerticalBar.Page / GetEntryHeight()) - 1);
            int? index = args.Key switch {
                Keyboard.Key.Up or Keyboard.Key.Left => selected - 1,
                Keyboard.Key.Down or Keyboard.Key.Right => selected + 1,
                Keyboard.Key.PageUp => selected - page,
                Keyboard.Key.PageDown => selected + page,
                Keyboard.Key.Home => 0,
                Keyboard.Key.End => Count - 1,
                _ => null
            };

            if (index == null)
                return;

            if (owner._prompt != null)
                owner._prompt.ShowsFocus = true;
            SelectAndShow(Math.Clamp(index.Value, 0, Count - 1));
            args.Handle();
        }

        protected override void TextEntered(GUITextEnteredEventArgs args) {
            base.TextEntered(args);

            var selected = GetSelectedIndex();
            if (_timing.RealTime - _typedAt > TypingTimeout || selected != _typedSelection)
                _typed = string.Empty;

            // A first letter goes to the next entry with it. With more of them, the one that's selected may still be right.
            var typed = _typed + args.Text;
            var found = FindEntry(typed, _typed.Length == 0 ? selected + 1 : selected);

            // The same letter again goes to the next entry too
            if (found == null && _typed.Equals(args.Text, StringComparison.OrdinalIgnoreCase)) {
                typed = _typed;
                found = FindEntry(typed, selected + 1);
            }

            if (found == null) // Nothing starts with that, so leave this letter out
                return;

            _typed = typed;
            _typedAt = _timing.RealTime;
            _typedSelection = found.Value;
            SelectAndShow(found.Value);
        }

        /// <summary>Finds the first entry from the given one on that starts with the text, going on from the top at the end</summary>
        private int? FindEntry(string text, int from) {
            for (var i = 0; i < Count; i++) {
                var index = (from + i) % Count;
                if (this[index].Text?.StartsWith(text, StringComparison.OrdinalIgnoreCase) == true)
                    return index;
            }

            return null;
        }

        private int GetSelectedIndex() {
            for (var i = 0; i < Count; i++) {
                if (this[i].Selected)
                    return i;
            }

            return 0;
        }

        private void SelectAndShow(int index) {
            this[index].Selected = true;

            var height = GetEntryHeight();
            var top = index * height;
            VerticalBar.Value = Math.Min(top, Math.Max(VerticalBar.ValueTarget, top + height - VerticalBar.Page));
        }

        // The base class's own, as it doesn't give access to it
        private VScrollBar VerticalBar => Children.OfType<VScrollBar>().First();

        private float GetEntryHeight() => ActualFont.GetHeight(UIScale) + ActualItemBackground.MinimumSize.Y * UIScale;
    }
}
