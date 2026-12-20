using Robust.Client.Graphics;

namespace OpenDreamClient.Rendering;

/// <summary>
/// DrawPrimitives() can't draw part of an atlas, so it's given the whole texture and where the part is
/// </summary>
internal static class SourceTexture {
    /// <summary>
    /// The texture DrawPrimitives() can draw, and the texture coordinates of this texture within it
    /// </summary>
    public static Texture Find(Texture texture, out Box2 uv) {
        if (texture is AtlasTexture atlas) {
            var sourceSize = atlas.SourceTexture.Size;
            float width = sourceSize.X, height = sourceSize.Y;
            var region = atlas.SubRegion;

            // Just inside its edges, or rounding would show a pixel of the icon next to it here and there
            region = new UIBox2(region.Left + 0.02f, region.Top + 0.02f, region.Right - 0.02f, region.Bottom - 0.02f);
            uv = new Box2(region.Left / width, (height - region.Bottom) / height, region.Right / width,
                (height - region.Top) / height);
            return atlas.SourceTexture;
        }

        uv = new Box2(0, 0, 1, 1);
        return texture;
    }
}
