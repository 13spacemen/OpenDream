using System.Linq;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.ContentPack;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface;

/// <summary>
/// The letters of MS Sans Serif in one size as BYOND draws them: every pixel is either on or off, whatever Windows is set to.
/// The engine can only smooth the edges of letters, which makes them paler and blurry at these sizes, so these are images.
/// </summary>
internal sealed class PixelLetters {
    private const int Columns = 16;
    private static readonly ResPath Directory = new("/Fonts/MSSansSerif");

    /// <summary>A space of one pixel in the smallest letters</summary>
    public const char HairSpace = '\u200A';

    public readonly int Ascent;
    public readonly int Descent;

    private readonly Dictionary<int, (Texture Texture, int Advance)> _letters = new();
    private readonly int _padding; // To the left of each letter, for those that begin before their position

    /// <param name="numbers">The size, ascent, descent, padding and width of an image, and then the advance of each letter</param>
    private PixelLetters(string letters, int[] numbers) {
        Ascent = numbers[1];
        Descent = numbers[2];
        _padding = numbers[3];

        var sheet = IoCManager.Resolve<IResourceCache>().GetResource<TextureResource>(Directory / $"{numbers[0]}.png").Texture;
        var size = new Vector2(numbers[4], Ascent + Descent);
        for (int i = 0; i < letters.Length; i++) {
            var position = new Vector2(i % Columns, i / Columns) * size;
            _letters[letters[i]] = (new AtlasTexture(sheet, UIBox2.FromDimensions(position, size)), numbers[5 + i]);
        }

        _letters[HairSpace] = (_letters[' '].Texture, Math.Max(1, numbers[0] / 11));
    }

    /// <returns>The letters by their size in pixels</returns>
    public static Dictionary<int, PixelLetters> Load() {
        var lines = IoCManager.Resolve<IResourceManager>().ContentFileReadAllText(Directory / "metrics.txt")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

        return lines.Skip(1)
            .Select(line => line.Split(' ').Select(int.Parse).ToArray())
            .ToDictionary(numbers => numbers[0], numbers => new PixelLetters(lines[0], numbers));
    }

    public bool TryGetAdvance(Rune rune, out int advance) {
        var found = _letters.TryGetValue(rune.Value, out var letter);

        advance = letter.Advance;
        return found;
    }

    public void Draw(DrawingHandleScreen handle, Rune rune, Vector2 baseline, Color color) {
        var position = new Vector2(MathF.Round(baseline.X) - _padding, MathF.Round(baseline.Y) - Ascent);

        handle.DrawTexture(_letters[rune.Value].Texture, position, color);
    }

    /// <summary>
    /// Draws a letter slanted. There's no italic face, so as in Windows every two rows of pixels are one further to the right.
    /// </summary>
    public void DrawItalic(DrawingHandleScreen handle, Rune rune, Vector2 baseline, Color color) {
        var texture = _letters[rune.Value].Texture;
        var position = new Vector2(MathF.Round(baseline.X) - _padding, MathF.Round(baseline.Y) - Ascent);
        var height = Ascent + Descent;

        for (int top = 0, bottom; top < height; top = bottom) {
            var offset = GetSlant(top);
            for (bottom = top + 1; bottom < height && GetSlant(bottom) == offset;)
                bottom++;

            var rows = new UIBox2(0, top, texture.Width, bottom);
            handle.DrawTextureRectRegion(texture, rows.Translated(position + new Vector2(offset, 0)), rows, color);
        }

        int GetSlant(int row) => (height - row - 1) / 2;
    }
}
