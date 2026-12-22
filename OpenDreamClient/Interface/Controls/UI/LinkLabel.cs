using OpenDreamClient.Interface.Html;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// Formatted text with links in it that can be clicked. The mouse passes through the rest of it.
/// </summary>
[Virtual]
public class LinkLabel : RichTextLabel {
    /// <summary>What an icon in the text links to</summary>
    public static readonly AttachedProperty<string?> HrefProperty = AttachedProperty<string?>.CreateNull("Href", typeof(LinkLabel));

    public event Action<string>? LinkClicked;

    private readonly List<LinkFont.DrawnLink> _links = new();
    private string? _pressedLink;

    public LinkLabel() {
        MouseFilter = MouseFilterMode.Pass;
        DefaultCursorShape = CursorShape.Hand;
    }

    /// <param name="point">In virtual pixels, from the label's top left</param>
    public string? GetLinkAt(Vector2 point) {
        var pixel = point * UIScale;
        foreach (var link in _links) {
            if (link.Box.Contains(pixel))
                return link.Href;
        }

        foreach (var icon in Children) {
            if (icon.GetValue(HrefProperty) is { } href && icon.Rect.Contains(point))
                return href;
        }

        return null;
    }

    // Large letters can be a bit outside of the label, as the engine gives it the height of the default font
    protected override bool HasPoint(Vector2 point) => GetLinkAt(point) != null;

    protected override void Draw(DrawingHandleScreen handle) {
        _links.Clear();
        LinkFont.DrawnLinks = _links;
        try {
            DrawText(handle);
        } finally {
            LinkFont.DrawnLinks = null;
        }

        var thickness = MathF.Max(1, MathF.Floor(UIScale));
        foreach (var link in _links)
            handle.DrawRect(new UIBox2(link.Box.Left, link.Underline, link.Box.Right, link.Underline + thickness), link.Color);
    }

    protected virtual void DrawText(DrawingHandleScreen handle) => base.Draw(handle);

    protected override void KeyBindDown(GUIBoundKeyEventArgs args) {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        _pressedLink = GetLinkAt(args.RelativePosition);
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args) {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        // Not if the mouse was dragged off it, or a new line moved the text under the mouse
        var link = _pressedLink;
        _pressedLink = null;
        if (link != null && GetLinkAt(args.RelativePosition) == link)
            LinkClicked?.Invoke(link);

        args.Handle();
    }
}
