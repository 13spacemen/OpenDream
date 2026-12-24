using System.Linq;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Timing;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>An entry of a menu. One without text is a line between two others.</summary>
/// <param name="Text">What it says, with its shortcut after a tab character if it has one</param>
/// <param name="IsEnabled">Whether it can be chosen. It's grey if not.</param>
public sealed record MenuItem(string Text, bool IsChecked = false, Action? Pressed = null, IReadOnlyList<MenuItem>? Children = null, bool IsEnabled = true);

/// <summary>
/// A window's menu bar, that looks as Windows draws it for BYOND. The engine's own has buttons for its entries.
/// </summary>
public sealed class WindowsMenuBar : PanelContainer {
    public const float BarHeight = 20;

    internal static readonly Color InactiveTextColor = Color.FromHex("#6D6D6D");

    private readonly BoxContainer _titles = new() { Orientation = BoxContainer.LayoutOrientation.Horizontal };
    private MenuPopup? _open;
    private bool _isInactive;

    public WindowsMenuBar() {
        SetHeight = BarHeight;
        _titles.Margin = new Thickness(0, 0, 0, 1); // The line below the bar
        AddChild(_titles);
    }

    public void SetMenus(IEnumerable<MenuItem> menus) {
        _open?.Close();
        _titles.RemoveAllChildren();

        foreach (var menu in menus) {
            var title = new Title(menu.Text);
            title.OnKeyBindDown += args => {
                if (args.Function != EngineKeyFunctions.UIClick)
                    return;

                Open(title, menu);
                args.Handle();
            };
            title.OnMouseEntered += _ => {
                if (_open != null)
                    Open(title, menu);
            };

            _titles.AddChild(title);
        }
    }

    /// <summary>Windows greys the menus of a window that isn't in front, except for a bar in the colors of the skin</summary>
    protected override void FrameUpdate(FrameEventArgs args) {
        base.FrameUpdate(args);

        var isInactive = Root?.Window is { IsFocused: false } && Parent?.Stylesheet == null;
        if (isInactive == _isInactive)
            return;

        _isInactive = isInactive;
        foreach (var title in _titles.Children.OfType<Title>())
            title.SetInactive(isInactive);
    }

    private void Open(Title title, MenuItem menu) {
        if (_open?.Menu == menu)
            return;

        _open?.Close();

        var popup = new MenuPopup(menu, null);
        popup.OnPopupHide += () => {
            title.SetOpen(false);
            if (_open == popup)
                _open = null;
        };
        title.SetOpen(true);
        popup.OpenAt(title.GlobalPosition + new Vector2(0, title.Height));
        _open = popup;
    }

    /// <summary>The name of a menu in the bar</summary>
    public sealed class Title : PanelContainer {
        private readonly Label _label;
        private bool _isOpen, _isHovered;

        public Title(string text) {
            MouseFilter = MouseFilterMode.Stop;
            AddChild(_label = new Label {
                Text = text,
                Margin = new Thickness(7, 0, 7, -1),
                StyleClasses = { DreamStylesheet.StyleClassMenuText }
            });
        }

        internal void SetInactive(bool isInactive) {
            _label.FontColorOverride = isInactive ? InactiveTextColor : null;
        }

        internal void SetOpen(bool isOpen) {
            _isOpen = isOpen;
            UpdateHighlight();
        }

        protected override void MouseEntered() {
            base.MouseEntered();
            _isHovered = true;
            UpdateHighlight();
        }

        protected override void MouseExited() {
            base.MouseExited();
            _isHovered = false;
            UpdateHighlight();
        }

        private void UpdateHighlight() {
            SetOnlyStylePseudoClass(_isOpen || _isHovered ? "hover" : null);
        }
    }
}

internal sealed class MenuPopup : Popup {
    public readonly MenuItem Menu;

    private readonly MenuPopup? _parent;
    private readonly BoxContainer _rows;
    private MenuPopup? _child;

    /// <param name="parent">The menu that this is a submenu of</param>
    public MenuPopup(MenuItem menu, MenuPopup? parent) {
        Menu = menu;
        _parent = parent;
        _rows = new BoxContainer {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(0, 2)
        };
        AddChild(new PanelContainer {
            StyleClasses = { DreamStylesheet.StyleClassMenu },
            Children = { _rows }
        });

        foreach (var item in menu.Children ?? [])
            _rows.AddChild(string.IsNullOrEmpty(item.Text) ? new Separator() : new Row(this, item));
    }

    public void OpenAt(Vector2 position) {
        OnPopupHide += () => {
            _child?.Close();
            Orphan();
        };
        UserInterfaceManager.ModalRoot.AddChild(this);

        // The shortcuts are in a column, after the longest of the texts
        var shortcuts = _rows.Children.OfType<Row>().Select(row => row.Shortcut).OfType<Label>().ToArray();
        var width = 0f;
        foreach (var shortcut in shortcuts) {
            shortcut.Measure(Vector2Helpers.Infinity);
            width = Math.Max(width, shortcut.DesiredSize.X);
        }

        foreach (var shortcut in shortcuts)
            shortcut.MinWidth = width;

        Open(UIBox2.FromDimensions(position, Vector2.Zero));
    }

    private void Select(Row row, MenuItem item) {
        if (_child?.Menu == item)
            return;

        _child?.Close();
        _child = null;
        if (item.Children is not { Count: > 0 })
            return;

        _child = new MenuPopup(item, this);
        _child.OpenAt(row.GlobalPosition + new Vector2(row.Width - 3, -3));
    }

    private void Press(MenuItem item) {
        if (item.Children is { Count: > 0 } || !item.IsEnabled)
            return;

        var root = this;
        while (root._parent != null)
            root = root._parent;

        root.Close();
        item.Pressed?.Invoke();
    }

    private sealed class Separator : Control {
        public Separator() {
            MinSize = new Vector2(0, 9);
        }

        protected override void Draw(DrawingHandleScreen handle) {
            var top = MathF.Round(4 * UIScale);

            handle.DrawRect(new UIBox2(8 * UIScale, top, PixelWidth - 8 * UIScale, top + MathF.Max(1, MathF.Floor(UIScale))), DreamStylesheet.MenuSeparatorColor);
        }
    }

    private sealed class Row : PanelContainer {
        private readonly MenuPopup _menu;
        private readonly MenuItem _item;

        public readonly Label? Shortcut;

        public Row(MenuPopup menu, MenuItem item) {
            _menu = menu;
            _item = item;
            MouseFilter = MouseFilterMode.Stop;
            MinSize = new Vector2(0, 22);
            AddStyleClass(DreamStylesheet.StyleClassMenuItem);

            var parts = item.Text.Split('\t', 2);
            var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, Margin = new Thickness(3, 0, 25, 0) };
            row.AddChild(new Label {
                Text = WindowsFont.KernMenuText(parts[0]),
                HorizontalExpand = true,
                Margin = new Thickness(34, 0, 34, 0),
                FontColorOverride = item.IsEnabled ? null : WindowsMenuBar.InactiveTextColor,
                StyleClasses = { DreamStylesheet.StyleClassMenuText }
            });
            if (parts.Length > 1) {
                row.AddChild(Shortcut = new Label {
                    Text = WindowsFont.KernMenuText(parts[1]),
                    Align = Label.AlignMode.Right,
                    StyleClasses = { DreamStylesheet.StyleClassMenuText }
                });
            }

            AddChild(row);
        }

        protected override void MouseEntered() {
            base.MouseEntered();
            SetOnlyStylePseudoClass("hover");
            _menu.Select(this, _item);
        }

        protected override void MouseExited() {
            base.MouseExited();
            SetOnlyStylePseudoClass(null);
        }

        protected override void KeyBindUp(GUIBoundKeyEventArgs args) {
            base.KeyBindUp(args);
            if (args.Function != EngineKeyFunctions.UIClick)
                return;

            args.Handle();
            _menu.Press(_item);
        }

        /// <summary>How dark each pixel is of the tick that Windows draws</summary>
        private static readonly float[,] Tick = {
            { 0, 0, 0, 0, 0, 0, 0, 0, .603f, .123f },
            { 0, 0, 0, 0, 0, 0, 0, .732f, .939f, 0 },
            { 0, 0, 0, 0, 0, 0, .732f, .939f, .123f, 0 },
            { .237f, .960f, .229f, 0, 0, .732f, .939f, .123f, 0, 0 },
            { 0, .603f, .960f, .229f, .732f, .939f, .123f, 0, 0, 0 },
            { 0, 0, .603f, .978f, .939f, .123f, 0, 0, 0, 0 },
            { 0, 0, 0, .341f, .123f, 0, 0, 0, 0, 0 }
        };

        private const int TickLeft = 11;

        protected override void Draw(DrawingHandleScreen handle) {
            base.Draw(handle);

            var middle = PixelHeight / 2f;
            if (_item.IsChecked) {
                var pixel = MathF.Max(1, MathF.Floor(UIScale));
                var position = new Vector2(MathF.Round(TickLeft * UIScale), MathF.Floor(middle) - 3 * pixel);
                for (var row = 0; row < Tick.GetLength(0); row++) {
                    for (var column = 0; column < Tick.GetLength(1); column++) {
                        if (Tick[row, column] > 0)
                            handle.DrawRect(UIBox2.FromDimensions(position + new Vector2(column, row) * pixel, new Vector2(pixel, pixel)), Color.Black.WithAlpha(Tick[row, column]));
                    }
                }
            }

            if (_item.Children is { Count: > 0 }) {
                var left = Width - 14;
                DrawLine(handle, new Vector2(left, -4), new Vector2(left + 4, 0), middle);
                DrawLine(handle, new Vector2(left + 4, 0), new Vector2(left, 4), middle);
            }
        }

        private void DrawLine(DrawingHandleScreen handle, Vector2 from, Vector2 to, float middle) {
            var offset = new Vector2(0, middle);
            var start = from * UIScale + offset;
            var end = to * UIScale + offset;

            handle.DrawLine(start, end, Color.Black);
            handle.DrawLine(start + Vector2.UnitY, end + Vector2.UnitY, Color.Black.WithAlpha(0.35f)); // A single line is too thin
        }
    }
}
