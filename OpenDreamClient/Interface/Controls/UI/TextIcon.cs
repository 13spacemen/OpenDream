using OpenDreamClient.Rendering;
using OpenDreamClient.Resources;
using OpenDreamClient.Resources.ResourceTypes;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// An <c>\icon[]</c> in a message. As in BYOND it's 16x16, and only the first frame of the icon state facing south, without the
/// atom's dir, color or overlays.
/// </summary>
internal sealed partial class TextIcon : Control {
    public const int IconSize = 16;

    [Dependency] private IEntitySystemManager _entitySystemManager = default!;
    [Dependency] private IDreamResourceManager _resourceManager = default!;

    private readonly Color _background;
    private DMIResource? _icon;
    private string? _iconState;

    /// <summary>Whether it's part of the text the player selected, which inverts its colors</summary>
    public bool IsSelected { get; set; }

    /// <param name="background">The color of what it's drawn on</param>
    public TextIcon(uint appearanceId, Color background) {
        IoCManager.InjectDependencies(this);

        _background = background;
        MouseFilter = MouseFilterMode.Ignore;
        SetSize = new Vector2(IconSize);

        if (_entitySystemManager.TryGetEntitySystem(out ClientAppearanceSystem? appearanceSystem))
            appearanceSystem.LoadAppearance(appearanceId, ShowAppearance);
    }

    private void ShowAppearance(ImmutableAppearance appearance) {
        if (appearance.Icon is not { } iconId)
            return;

        _iconState = appearance.IconState;
        _resourceManager.LoadResourceAsync<DMIResource>(iconId, icon => _icon = icon);
    }

    protected override void Draw(DrawingHandleScreen handle) {
        if (_icon?.GetSmallTexture(_iconState, IconSize, _background, IsSelected) is { } texture)
            handle.DrawTextureRect(texture, PixelSizeBox);
    }
}
