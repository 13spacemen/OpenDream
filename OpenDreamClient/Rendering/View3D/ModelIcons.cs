using OpenDreamClient.Resources;
using OpenDreamClient.Resources.ResourceTypes;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Finds the 3D textures of icons (<see cref="Icon3DResource"/>), and asks the server for them the first time an icon is
/// drawn
/// </summary>
internal sealed class ModelIcons(IDreamResourceManager resources) {
    /// <summary>
    /// The 3D textures of each icon, by its resource ID: null if it has none, or until they load
    /// </summary>
    private readonly Dictionary<int, Icon3DResource?> _icons = new();

    private int _reloads;

    /// <summary>
    /// Forgets them all if they're to be loaded again
    /// </summary>
    public void Begin() {
        if (_reloads == resources.Icon3DReloads)
            return;

        _reloads = resources.Icon3DReloads;
        _icons.Clear();
    }

    /// <summary>
    /// The 3D textures of an icon <see cref="FindParts(RendererMetaData)"/> has found some for
    /// </summary>
    public Icon3DResource? Find(DMIResource dmi) {
        return _icons.GetValueOrDefault(dmi.Id);
    }

    /// <summary>
    /// The boxes a sprite's 3D textures make, if it has any for its icon state
    /// </summary>
    public List<Icon3DResource.Part>? FindParts(RendererMetaData sprite) {
        if (sprite.MainIcon is { DMI: { } dmi } icon && FindParts(dmi, icon.IconState) is { } parts)
            return parts;

        // Only its flick() is a door: the glow on one that's opening, which vgstation13 plays on an invisible effect
        return IsDoorFlick(sprite) ? FindParts(sprite.Flick!.Icon, sprite.Flick.IconState) : null;
    }

    /// <summary>
    /// Whether a sprite <see cref="FindParts(RendererMetaData)"/> has found boxes for is a door
    /// </summary>
    public bool IsDoor(RendererMetaData sprite) {
        return (sprite.MainIcon is { DMI: { } dmi } icon && Find(dmi)?.IsDoor(icon.IconState) == true) || IsDoorFlick(sprite);
    }

    private bool IsDoorFlick(RendererMetaData sprite) {
        return sprite.Flick is { } flick && Find(flick.Icon)?.IsDoor(flick.IconState) == true;
    }

    private List<Icon3DResource.Part>? FindParts(DMIResource dmi, string? iconState) {
        if (!_icons.TryGetValue(dmi.Id, out var icon3D)) {
            // Asked for once per icon. It shows up as a box once they've loaded.
            var iconId = dmi.Id;

            _icons.Add(iconId, null);
            resources.LookupIcon3DAsync(iconId, icon3DId => {
                if (icon3DId != 0)
                    resources.LoadResourceAsync<Icon3DResource>(icon3DId, loaded => _icons[iconId] = loaded);
            });
        }

        return icon3D?.GetParts(iconState);
    }

    /// <summary>
    /// The boxes for a model that may have a flick() on it: one plays on the model if its icon state has 3D textures too,
    /// otherwise the model stays as it is, without the flick()
    /// </summary>
    public List<Icon3DResource.Part> TakeFlick(RendererMetaData sprite, List<Icon3DResource.Part> parts) {
        if (sprite.Flick is { } flick && FindParts(flick.Icon, flick.IconState) is { } flicked)
            return flicked;

        sprite.Flick = null;
        return parts;
    }
}
