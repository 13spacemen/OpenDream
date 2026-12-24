using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.ContentPack;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface;

/// <summary>
/// The letters of MS Sans Serif, Courier or System in one size as BYOND draws them: every pixel is either on or off, whatever Windows is set to.
/// The engine can only smooth the edges of letters, which makes them paler and blurry at these sizes, so these are images.
/// Those of Segoe UI are black on white, with the colored edges Windows gives them for LCD screens (ClearType).
/// </summary>
internal sealed class PixelLetters {
    private const int Columns = 16;
    public static readonly ResPath SansSerif = new("/Fonts/MSSansSerif");
    public static readonly ResPath Courier = new("/Fonts/Courier");
    public static readonly ResPath SegoeUI = new("/Fonts/SegoeUI");

    /// <summary>The font of the map's text mode</summary>
    public static readonly ResPath System = new("/Fonts/System");

    /// <summary>A space of one pixel in the smallest letters</summary>
    public const char HairSpace = '\u200A';

    /// <summary>Moves what follows a pixel to the left, which is how text in menus gets its kerning</summary>
    public const char Kern = '\uE000';

    public readonly int Ascent;
    public readonly int Descent;

    private readonly Dictionary<int, (Texture Texture, int Advance)> _letters = new();
    private readonly int _padding; // To the left of each letter, for those that begin before their position

    /// <param name="numbers">The size, ascent, descent, padding and width of an image, and then the advance of each letter</param>
    private PixelLetters(ResPath directory, string letters, int[] numbers) {
        Ascent = numbers[1];
        Descent = numbers[2];
        _padding = numbers[3];

        var sheet = IoCManager.Resolve<IResourceCache>().GetResource<TextureResource>(directory / $"{numbers[0]}.png").Texture;
        var size = new Vector2(numbers[4], Ascent + Descent);
        for (int i = 0; i < letters.Length; i++) {
            var position = new Vector2(i % Columns, i / Columns) * size;
            _letters[letters[i]] = (new AtlasTexture(sheet, UIBox2.FromDimensions(position, size)), numbers[5 + i]);
        }

        _letters[HairSpace] = (_letters[' '].Texture, Math.Max(1, numbers[0] / 11));
    }

    /// <returns>The letters by their size in pixels</returns>
    public static Dictionary<int, PixelLetters> Load(ResPath directory) {
        var lines = IoCManager.Resolve<IResourceManager>().ContentFileReadAllText(directory / "metrics.txt")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

        return lines.Skip(1)
            .Select(line => line.Split(' ').Select(int.Parse).ToArray())
            .ToDictionary(numbers => numbers[0], numbers => new PixelLetters(directory, lines[0], numbers));
    }

    public bool TryGetAdvance(Rune rune, out int advance) {
        var found = _letters.TryGetValue(rune.Value, out var letter);

        advance = letter.Advance;
        return found;
    }

    /// <param name="left">Where the texture begins, from the letter's position</param>
    public bool TryGetTexture(Rune rune, [NotNullWhen(true)] out Texture? texture, out int left, out int advance) {
        var found = _letters.TryGetValue(rune.Value, out var letter);

        (texture, advance) = letter;
        left = -_padding;
        return found;
    }

    public void Draw(DrawingHandleScreen handle, Rune rune, Vector2 baseline, Color color) {
        var position = new Vector2(MathF.Round(baseline.X) - _padding, MathF.Round(baseline.Y) - Ascent);

        handle.DrawTexture(_letters[rune.Value].Texture, position, color);
    }

    /// <summary>
    /// Draws a letter that's black on white in the image by darkening what's behind it, which has to be light.
    /// </summary>
    /// <param name="multiply">The smooth_letters shader</param>
    public void DrawSmooth(DrawingHandleScreen handle, Rune rune, Vector2 baseline, Color color, ShaderInstance multiply) {
        var shader = handle.GetShader();

        handle.UseShader(multiply);
        Draw(handle, rune, baseline, color);
        handle.UseShader(shader);
    }

    /// <summary>
    /// Draws a letter slanted. There's no italic face, so as in Windows every two rows of pixels are one further to the right,
    /// starting at the top.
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

        int GetSlant(int row) => (height - row - 1 + height % 2) / 2;
    }
}
