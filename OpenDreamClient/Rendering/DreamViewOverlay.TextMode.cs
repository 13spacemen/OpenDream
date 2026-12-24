using System.Linq;
using OpenDreamClient.Interface;
using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering;

/// <summary>
/// The map's text mode (text-mode=true), which shows a letter for each tile. Screen objects have theirs over those of the map.
/// </summary>
internal sealed partial class DreamViewOverlay {
    private readonly MapLetters _mapLetters = new();
    private readonly MapLetters _screenLetters = new();
    private PixelLetters? _letterFont;

    private bool IsTextMode => !View3DActive && _interfaceManager.DefaultMap?.IsTextMode is true;

    /// <summary>The tile of the view at a position on the map, from the bottom left</summary>
    private static Vector2i GetViewTile(Vector2 position, Box2 worldAABB) {
        return (Vector2i)(position - worldAABB.BottomLeft + new Vector2(0.5f)).Floored();
    }

    /// <summary>
    /// Adds the letters of the sprites from <paramref name="firstSprite"/> on, which are those of one atom
    /// </summary>
    private void CollectLetters(MapLetters letters, int firstSprite, Vector2i tile) {
        if (!IsTextMode)
            return;

        for (var i = firstSprite; i < _spriteContainer.Count; i++) {
            var sprite = _spriteContainer[i];

            Add(sprite);
            foreach (var member in sprite.KeepTogetherGroup ?? [])
                Add(member);
        }

        void Add(RendererMetaData sprite) {
            // Turfs have no entity, so they're below all else on the same layer
            if (!sprite.IsVisContent && sprite.Maptext == null)
                letters.Add(tile, sprite.MainIcon?.Appearance?.Text, sprite.Layer, sprite.RootUid.Id, sprite.TieBreaker);
        }
    }

    /// <summary>
    /// Draws the letters over whatever is on the render target
    /// </summary>
    private void DrawMapLetters(DrawingHandleWorld handle, IRenderTexture target) {
        _letterFont ??= PixelLetters.Load(PixelLetters.System).Values.Single();

        handle.RenderInRenderTarget(target, () => {
            handle.UseShader(null);
            handle.SetTransform(CreateRenderTargetFlipMatrix(target.Size, Vector2.Zero));

            var time = _gameTiming.RealTime;
            var pixel = (float)IconSize / MapLetters.TileSize;
            foreach (var (tile, letter, color) in _mapLetters.GetLetters(time).Concat(_screenLetters.GetLetters(time))) {
                if (!_letterFont.TryGetTexture(letter, out var texture, out var left, out var advance))
                    continue;

                var position = (Vector2)tile * IconSize + new Vector2((MapLetters.TileSize - advance) / 2 + left, 0) * pixel;
                handle.DrawTextureRect(texture, Box2.FromDimensions(position, (Vector2)texture.Size * pixel), color);
            }
        }, Color.Black);
    }
}
