using Robust.Client.Graphics;
using SixLabors.ImageSharp.PixelFormats;

namespace OpenDreamClient.Rendering;

/// <summary>
/// Which pixels of an image show at all, a bit each, row by row from the top
/// </summary>
public sealed class PixelMask(Vector2i size, ulong[] bits) {
    public readonly Vector2i Size = size;

    public PixelMask(Vector2i size) : this(size, new ulong[(size.X * size.Y + 63) / 64]) { }

    /// <param name="size">The size of the image</param>
    /// <param name="pixels">Its pixels, row by row from the top</param>
    public static PixelMask OfVisible(Vector2i size, ReadOnlySpan<Rgba32> pixels) {
        var mask = new PixelMask(size);

        mask.SetVisible(Vector2i.Zero, size, pixels);
        return mask;
    }

    /// <summary>
    /// Sets part of the mask to which of some pixels aren't fully transparent
    /// </summary>
    /// <param name="corner">The part's top-left</param>
    /// <param name="partSize">The part's size</param>
    /// <param name="pixels">The pixels, row by row from the top</param>
    public void SetVisible(Vector2i corner, Vector2i partSize, ReadOnlySpan<Rgba32> pixels) {
        for (var y = 0; y < partSize.Y; y++) {
            for (var x = 0; x < partSize.X; x++) {
                var index = (corner.Y + y) * Size.X + corner.X + x;
                var bit = 1UL << (index & 63);

                if (pixels[y * partSize.X + x].A > 0)
                    bits[index >> 6] |= bit;
                else
                    bits[index >> 6] &= ~bit;
            }
        }
    }

    public bool this[Vector2i pixel] {
        get {
            if (pixel.X < 0 || pixel.Y < 0 || pixel.X >= Size.X || pixel.Y >= Size.Y)
                return false;

            var index = pixel.Y * Size.X + pixel.X;
            return (bits[index >> 6] & (1UL << (index & 63))) != 0;
        }
    }

    /// <summary>
    /// The pixel of an image, from its top-left, at texture coordinates, which go up from its bottom-left
    /// </summary>
    public static Vector2i PixelAt(Vector2 uv, Vector2i size) {
        return new Vector2i(
            Math.Clamp((int)MathF.Floor(uv.X * size.X), 0, size.X - 1),
            Math.Clamp((int)MathF.Floor((1 - uv.Y) * size.Y), 0, size.Y - 1));
    }
}

/// <summary>
/// Knows which pixels of a texture show, so what's under the mouse can be found without reading textures back from the
/// graphics card. That has to wait for everything drawn so far to finish.
/// </summary>
public sealed class TextureMasks {
    private readonly Dictionary<Texture, PixelMask> _masks = new();

    /// <summary>
    /// Whether a texture can be read back, for the few whose pixels nothing else knows. If not, all of one shows.
    /// </summary>
    public bool CanReadBack = true;

    public void Set(Texture texture, PixelMask mask) {
        _masks[texture] = mask;
    }

    public void Remove(Texture? texture) {
        if (texture != null)
            _masks.Remove(texture);
    }

    /// <param name="texture">The texture, which isn't part of another</param>
    /// <param name="layers">What was drawn onto it, if it's a render target's</param>
    /// <param name="uv">The texture coordinates of the point to look at</param>
    public bool IsVisible(Texture texture, TextureLayers? layers, Vector2 uv) {
        if (layers is { IsKnown: true })
            return layers.IsVisible(this, uv, texture.Size);
        if (layers == null && _masks.TryGetValue(texture, out var mask))
            return mask[PixelMask.PixelAt(uv, mask.Size)];
        if (!CanReadBack)
            return true;

        var pixel = PixelMask.PixelAt(uv, texture.Size);
        if (layers == null)
            return texture.GetPixel(pixel.X, pixel.Y).A > 0;

        return layers.ReadBack(texture, pixel);
    }
}

/// <summary>
/// What was drawn onto a render target, as far as it takes to know which of its pixels show
/// </summary>
public sealed class TextureLayers {
    private readonly record struct Layer(Texture Source, Box2 UV, TextureLayers? Layers, Matrix3x2 FromTarget, Vector2 Size);

    /// <summary>
    /// Whether the layers say which pixels show. They don't after a filter, for one.
    /// </summary>
    public bool IsKnown { get; private set; } = true;

    private readonly List<Layer> _layers = new();

    /// <summary>The pixels read back so far, if <see cref="IsKnown"/> is false</summary>
    private Dictionary<Vector2i, bool>? _readBack;

    public static TextureLayers Unknown() {
        return new TextureLayers { IsKnown = false };
    }

    /// <summary>
    /// Nothing's drawn onto it
    /// </summary>
    public void Clear() {
        IsKnown = true;
        _layers.Clear();
        _readBack?.Clear();
    }

    /// <summary>
    /// Something was drawn onto it that the layers can't tell
    /// </summary>
    public void SetUnknown() {
        IsKnown = false;
    }

    /// <param name="texture">What was drawn onto it</param>
    /// <param name="layers">What was drawn onto that, if it's a render target's</param>
    /// <param name="drawMatrix">From the texture's pixels, up from its bottom-left, to the target's, down from its top-left</param>
    public void Add(Texture texture, TextureLayers? layers, Matrix3x2 drawMatrix) {
        if (!Matrix3x2.Invert(drawMatrix, out var fromTarget)) // Squashed to nothing
            return;

        _layers.Add(new Layer(DreamViewOverlay.GetSourceTexture(texture, out var uv), uv, layers, fromTarget, texture.Size));
    }

    internal bool IsVisible(TextureMasks masks, Vector2 uv, Vector2i targetSize) {
        var middle = PixelMask.PixelAt(uv, targetSize) + new Vector2(0.5f);

        foreach (var layer in _layers) {
            var within = Vector2.Transform(middle, layer.FromTarget) / layer.Size;
            if (within.X < 0 || within.Y < 0 || within.X >= 1 || within.Y >= 1)
                continue;
            if (masks.IsVisible(layer.Source, layer.Layers, layer.UV.BottomLeft + within * layer.UV.Size))
                return true;
        }

        return false;
    }

    internal bool ReadBack(Texture texture, Vector2i pixel) {
        _readBack ??= new Dictionary<Vector2i, bool>();
        if (!_readBack.TryGetValue(pixel, out var visible))
            _readBack.Add(pixel, visible = texture.GetPixel(pixel.X, pixel.Y).A > 0);

        return visible;
    }
}
