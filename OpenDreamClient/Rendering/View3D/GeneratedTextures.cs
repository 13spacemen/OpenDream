using Robust.Client.Graphics;
using Robust.Shared.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace OpenDreamClient.Rendering.View3D;

/// <summary>
/// Makes the textures of the fog and of shadows
/// </summary>
internal static class GeneratedTextures {
    /// <summary>
    /// A black disc, fading out towards its edge
    /// </summary>
    public static Texture CreateShadow(IClyde clyde) {
        const int size = 64;
        using var image = new Image<Rgba32>(size, size);

        for (var y = 0; y < size; y++) {
            for (var x = 0; x < size; x++) {
                var offset = new Vector2(x + 0.5f, y + 0.5f) / (size / 2f) - Vector2.One;
                var alpha = Math.Clamp((1f - offset.Length()) * 1.6f, 0f, 1f);

                image[x, y] = new Rgba32(0, 0, 0, (byte)(alpha * alpha * (3 - 2 * alpha) * 255));
            }
        }

        return clyde.LoadTextureFromImage(image, "3D View Shadow", Smooth(TextureWrapMode.None));
    }

    /// <summary>
    /// Soft grey clouds that tile, for the fog
    /// </summary>
    public static Texture CreateMist(IClyde clyde) {
        const int size = 128;
        using var image = new Image<Rgba32>(size, size);
        var random = new Random(3);
        var octaves = new[] { MakeGrid(4), MakeGrid(8), MakeGrid(16) };

        for (var y = 0; y < size; y++) {
            for (var x = 0; x < size; x++) {
                var value = 0f;
                var weight = 0.5f;
                foreach (var grid in octaves) {
                    value += Sample(grid, (float)x / size, (float)y / size) * weight;
                    weight /= 2;
                }

                var grey = (byte)((0.6f + 0.4f * Math.Clamp(value / 0.875f, 0f, 1f)) * 255);
                image[x, y] = new Rgba32(grey, grey, grey, 255);
            }
        }

        return clyde.LoadTextureFromImage(image, "3D View Fog", Smooth(TextureWrapMode.Repeat));

        float[,] MakeGrid(int cells) {
            var grid = new float[cells, cells];
            for (var i = 0; i < cells; i++) {
                for (var j = 0; j < cells; j++)
                    grid[i, j] = random.NextSingle();
            }

            return grid;
        }

        static float Sample(float[,] grid, float u, float v) {
            var cells = grid.GetLength(0);
            int x = (int)(u * cells), y = (int)(v * cells);
            float fx = u * cells - x, fy = v * cells - y;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);

            var near = MathHelper.Lerp(grid[x, y], grid[(x + 1) % cells, y], fx);
            var far = MathHelper.Lerp(grid[x, (y + 1) % cells], grid[(x + 1) % cells, (y + 1) % cells], fx);
            return MathHelper.Lerp(near, far, fy);
        }
    }

    private static TextureLoadParameters Smooth(TextureWrapMode wrap) {
        var parameters = TextureLoadParameters.Default;

        parameters.SampleParameters = new TextureSampleParameters { Filter = true, WrapMode = wrap };
        return parameters;
    }
}
