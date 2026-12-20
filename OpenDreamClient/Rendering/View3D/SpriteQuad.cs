using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// A sprite about to be drawn in 3D, and where it'd be drawn in 2D. There's one at a time, which is used again for the next.
/// </summary>
internal sealed class SpriteQuad {
    /// <summary>
    /// A copy of one, for what's only drawn after other sprites
    /// </summary>
    public readonly record struct Saved(RendererMetaData Sprite, Texture Texture, Vector2 Size, Color Color, ShaderInstance? Shader,
        Vector2 Corner0, Vector2 Corner1, Vector2 Corner2, Vector2 Corner3);

    public RendererMetaData Sprite = default!;

    /// <summary>What's drawn: a frame of its icon, or a render target</summary>
    public Texture Texture = default!;

    /// <summary>The texture <see cref="Texture"/> is in, such as an atlas</summary>
    public Texture Source = default!;

    /// <summary>Where <see cref="Texture"/> is in <see cref="Source"/></summary>
    public Box2 UV;

    /// <summary>The size it's drawn at in 2D, in icon pixels</summary>
    public Vector2 Size;

    /// <summary>Multiplies the texture's colors</summary>
    public Color Color;

    /// <summary>Draws it, or null for the default</summary>
    public ShaderInstance? Shader;

    /// <summary>
    /// Its corners in 2D, in map coordinates. They go round it in the order Clyde gives a texture rect its texture
    /// coordinates: bottom left, bottom right, top right and top left, unless it's turned.
    /// </summary>
    public readonly Vector2[] Corners = new Vector2[4];

    /// <summary>The texture coordinates of each of <see cref="Corners"/></summary>
    public readonly Vector2[] CornerUVs = new Vector2[4];

    public void Set(RendererMetaData sprite, Texture texture, Vector2 size, Color color, ShaderInstance? shader) {
        Sprite = sprite;
        Texture = texture;
        Source = SourceTexture.Find(texture, out UV);
        Size = size;
        Color = color;
        Shader = shader;
        SetCornerUVs(CornerUVs, UV);
    }

    public Saved Save() {
        return new Saved(Sprite, Texture, Size, Color, Shader, Corners[0], Corners[1], Corners[2], Corners[3]);
    }

    public void Restore(Saved saved) {
        Set(saved.Sprite, saved.Texture, saved.Size, saved.Color, saved.Shader);
        Corners[0] = saved.Corner0;
        Corners[1] = saved.Corner1;
        Corners[2] = saved.Corner2;
        Corners[3] = saved.Corner3;
    }

    /// <summary>
    /// The texture coordinates of the point of it that's drawn in 2D at a point of the map
    /// </summary>
    public Vector2 UVAt(Vector2 drawn) {
        Vector2 across = Corners[1] - Corners[0], upward = Corners[3] - Corners[0], offset = drawn - Corners[0];
        var area = across.X * upward.Y - across.Y * upward.X;
        var x = area == 0 ? 0 : (offset.X * upward.Y - offset.Y * upward.X) / area;
        var y = area == 0 ? 0 : (across.X * offset.Y - across.Y * offset.X) / area;

        return CornerUVs[0] + (CornerUVs[1] - CornerUVs[0]) * x + (CornerUVs[3] - CornerUVs[0]) * y;
    }

    /// <summary>
    /// Sets the texture coordinates of a quad's corners, in the order of <see cref="Corners"/>, to show part of a texture
    /// </summary>
    public static void SetCornerUVs(Vector2[] corners, Box2 uv) {
        corners[0] = uv.BottomLeft;
        corners[1] = uv.BottomRight;
        corners[2] = uv.TopRight;
        corners[3] = uv.TopLeft;
    }
}
