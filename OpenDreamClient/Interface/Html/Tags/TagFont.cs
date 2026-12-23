using JetBrains.Annotations;
using OpenDreamClient.Rendering;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface.Html.Tags;

/// <summary>
/// Modified version of RobustToolbox's font tag
/// Supports text color and uses font sizes that better match BYOND's.
/// Its value is the path of a font, or nothing for the default one. Its text is underlined with an "underline" or an "href", which is a link.
/// </summary>
[UsedImplicitly]
public sealed partial class TagFont : IMarkupTagHandler {
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    public string Name => "font"; // Overrides RobustToolbox's font tag

    /// <summary>The largest size in HTML. Much larger letters don't fit in the engine's font textures, and players can write this tag.</summary>
    private const int MaxSize = 7;

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context) {
        Font font = CreateFont(context.Font, node, _resourceCache, _prototypeManager);
        node.Attributes.TryGetValue("href", out var href);
        if (href.StringValue != null || node.Attributes.ContainsKey("underline"))
            font = new UnderlinedFont(font, href.StringValue);

        node.Attributes.TryGetValue("color", out var colorParameter);
        var textColor = colorParameter.ColorValue ?? context.Color.Peek();

        context.Font.Push(font);
        context.Color.Push(textColor);
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context) {
        context.Font.Pop();
        context.Color.Pop();
    }

    /// <summary>The pixels of each size in HTML. Text is in size 2 where BYOND's output has nothing else.</summary>
    private static readonly int[] SizePixels = [10, 13, 16, 24, 32, 48, 64];

    /// <summary>The font BYOND would use, or null if the player's system doesn't have it or anything like it</summary>
    private static Font? CreateWindowsFont(Stack<Font> contextFontStack, MarkupNode node) {
        contextFontStack.TryPeek(out var previous);
        var pixels = ((previous is UnderlinedFont underlined ? underlined.Font : previous) as WindowsFont)?.Pixels ?? SizePixels[1];
        if (node.Attributes.TryGetValue("size", out var size) && size.LongValue is { } htmlSize)
            pixels = SizePixels[Math.Clamp(htmlSize, 1, MaxSize) - 1];

        var path = node.Value.StringValue;
        return WindowsFont.Get(
            path == MapTextFonts.MonoRegular ? WindowsFont.Monospace : WindowsFont.SansSerif, pixels,
            bold: node.Attributes.ContainsKey("bold") || path is MapTextFonts.SansBold or MapTextFonts.SansBoldItalic,
            italic: node.Attributes.ContainsKey("italic") || path is MapTextFonts.SansItalic or MapTextFonts.SansBoldItalic);
    }

    private static Font CreateFont(
        Stack<Font> contextFontStack,
        MarkupNode node,
        IResourceCache cache,
        IPrototypeManager prototypeManager) {
        if (CreateWindowsFont(contextFontStack, node) is { } windowsFont)
            return windowsFont;

        var size = 1;

        if (contextFontStack.TryPeek(out var previousFont)) {
            switch (previousFont is UnderlinedFont underlinedFont ? underlinedFont.Font : previousFont) {
                case VectorFont vectorFont:
                    size = (vectorFont.Size - 8) / 2;
                    break;
                case StackedFont stackedFont:
                    if (stackedFont.Stack.Length == 0 || stackedFont.Stack[0] is not VectorFont stackVectorFont)
                        break;

                    size = (stackVectorFont.Size - 8) / 2;
                    break;
            }
        }

        if (node.Attributes.TryGetValue("size", out var sizeParameter))
            size = (int)Math.Clamp(sizeParameter.LongValue ?? size, 1, MaxSize);

        size = Math.Clamp(size, 1, MaxSize);

        var fontResource = node.Value.StringValue is { } path
            ? cache.GetResource<FontResource>(path)
            : cache.GetResource<FontResource>(prototypeManager.Index<FontPrototype>("Default").Path);
        return new VectorFont(fontResource, size * 2 + 8); // This gives a font size close enough to BYOND's
    }
}
