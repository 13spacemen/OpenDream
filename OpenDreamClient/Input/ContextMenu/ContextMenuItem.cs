using OpenDreamClient.Interface;
using OpenDreamClient.Rendering;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Input.ContextMenu;

/// <summary>
/// An atom in the menu of what's under the mouse. BYOND draws these menus itself, so they don't look like Windows' own.
/// The sizes were measured with BYOND 516.1689.
/// </summary>
internal sealed class ContextMenuItem : Control {
    private const float ItemHeight = 20;
    private const float IconLeft = 4;
    private const float IconTop = 2;
    private const float IconSize = 16;

    /// <summary>Where the part that's highlighted starts, which is after the icon</summary>
    private const float HighlightLeft = 23;
    private const float HighlightRightMargin = 2;

    private const float TextLeft = 27;

    /// <summary>What's in the menu's width besides the name</summary>
    private const float ExtraWidth = 45;

    /// <summary>
    /// The widths of the characters from the space to the tilde in Windows' old System font.
    /// BYOND measures the names in it, but doesn't draw them in it.
    /// </summary>
    private static readonly byte[] SystemFontWidths = [
        4, 4, 6, 8, 8, 11, 9, 4, 4, 4, 6, 8, 4, 4, 4, 4, 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 4, 4, 8, 8, 8, 8,
        14, 8, 10, 9, 10, 9, 8, 10, 10, 4, 7, 9, 8, 12, 10, 10, 9, 10, 10, 9, 8, 10, 8, 14, 9, 10, 9, 4, 4, 4, 5, 8,
        5, 8, 8, 7, 8, 8, 4, 8, 8, 4, 4, 7, 4, 12, 8, 8, 8, 8, 5, 8, 4, 8, 8, 10, 8, 8, 8, 5, 4, 5, 5
    ];

    public readonly ClientObjectReference Target;

    private readonly ContextMenuPopup _menu;
    private readonly DreamIcon _icon;
    private readonly Label _nameLabel;

    /// <summary>Whether this is highlighted, which it is for as long as its verbs are shown</summary>
    public bool IsActive {
        get;
        set {
            field = value;
            _nameLabel.FontColorOverride = value ? Color.White : Color.Black;
        }
    }

    public ContextMenuItem(ContextMenuPopup menu, ClientObjectReference target, string name, DreamIcon icon) {
        Target = target;
        _menu = menu;
        _icon = icon;

        MouseFilter = MouseFilterMode.Stop;
        MinSize = new Vector2(MeasureName(name) + ExtraWidth, ItemHeight);

        _nameLabel = new Label {
            Text = WindowsFont.KernMenuText(name),
            Margin = new Thickness(TextLeft, 0, 0, 2),
            VerticalAlignment = VAlignment.Center,
            StyleClasses = { DreamStylesheet.StyleClassMenuText }
        };
        IsActive = false;
        AddChild(_nameLabel);
    }

    internal static int MeasureName(string name) {
        var width = 0;
        foreach (var character in name)
            width += character is >= ' ' and <= '~' ? SystemFontWidths[character - ' '] : 8;

        return width;
    }

    protected override void MouseEntered() {
        base.MouseEntered();

        _menu.SetActiveItem(this);
    }

    protected override void Draw(DrawingHandleScreen handle) {
        base.Draw(handle);

        if (IsActive)
            handle.DrawRect(new UIBox2(HighlightLeft * UIScale, 0, PixelWidth - HighlightRightMargin * UIScale, PixelHeight), DreamStylesheet.SelectionColor);

        DrawIcon(handle);

        // The arrow to its verbs
        var left = PixelWidth - 9 * UIScale;
        var top = 6 * UIScale;
        for (var column = 0; column < 5; column++) {
            handle.DrawRect(new UIBox2(left + column * UIScale, top + column * UIScale, left + (column + 1) * UIScale, top + (9 - column) * UIScale),
                IsActive ? Color.White : Color.Black);
        }
    }

    private void DrawIcon(DrawingHandleScreen handle) {
        if (_icon.LastRenderedTexture is not { } texture || texture.Width == 0 || texture.Height == 0)
            return;

        var color = _icon.Appearance?.Color ?? Color.White;
        var scale = IconSize / Math.Max(texture.Width, texture.Height);
        var size = new Vector2(texture.Width, texture.Height) * scale;
        var box = UIBox2.FromDimensions((new Vector2(IconLeft, IconTop) + (new Vector2(IconSize) - size) / 2) * UIScale, size * UIScale);

        // At this size, there are four pixels of the icon in every one of the menu. BYOND shows the average of those that
        // aren't transparent. The first four times make sure that there's no background in it, and the others average them.
        for (var i = 0; i < 8; i++) {
            var pixel = i % 4;
            var offset = new Vector2(pixel % 2, pixel / 2) - new Vector2(0.5f);
            var region = UIBox2.FromDimensions(offset, new Vector2(texture.Width, texture.Height));

            handle.DrawTextureRectRegion(texture, box, region, i < 4 ? color : color.WithAlpha(color.A / (pixel + 1)));
        }
    }
}
