using System.Linq;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Configuration;

namespace OpenDreamClient.Interface;

/// <summary>
/// One of the fonts BYOND's interface is drawn in, from the player's own system, at a size in pixels.
/// They come with Windows and can't be shipped with OpenDream, so without them the interface stays in Noto Sans.
/// </summary>
public sealed class WindowsFont : Font {
    /// <summary>What BYOND's controls and output are in. The others look the most like it.</summary>
    public static readonly string[] SansSerif = ["MicrosoftSansSerif", "ArialMT", "LiberationSans"];

    /// <summary>What Windows has menus and status bars in</summary>
    public static readonly string[] Menu = ["SegoeUI", "ArialMT", "LiberationSans"];

    public static readonly string[] Monospace = ["CourierNewPSMT", "LiberationMono"];

    /// <summary>
    /// The size every font is loaded at, in points. It's scaled from there, as sizes are whole points and BYOND's aren't.
    /// At this one, a pixel is a whole 6 DPI.
    /// </summary>
    private const int LoadedSize = 12;
    private const float DpiPerPixel = 72f / LoadedSize;

    /// <summary>Much larger letters don't fit in the engine's font textures</summary>
    private const int MaxPixels = 128;

    /// <summary>Up to this size, the lines of letters are at most a pixel thick</summary>
    private const int SharpPixels = 16;

    /// <summary>How far Windows slants a font that has no italic face</summary>
    private const float Slant = 0.33f;

    /// <summary>Windows makes no tab narrower than 42 pixels, 12 of which are around its title</summary>
    /// <returns>The title with space around it if it's too short for that</returns>
    public static string PadTabTitle(string title) {
        const int minWidth = 30;

        if (Get(SansSerif, 11)?.GetPixelLetters(1) is not { } letters)
            return title;

        var width = title.EnumerateRunes().Sum(rune => letters.TryGetAdvance(rune, out var advance) ? advance : 0);
        if (width >= minWidth)
            return title;

        var left = (minWidth - width) / 2;
        return new string(PixelLetters.HairSpace, left) + title + new string(PixelLetters.HairSpace, minWidth - width - left);
    }

    /// <summary>The size of the font, in pixels to the em</summary>
    public readonly int Pixels;

    private readonly Font _font;
    private readonly float _dpi;
    private readonly bool _bold;
    private readonly bool _italic;
    private readonly bool _isSegoe;
    private readonly Dictionary<int, PixelLetters>? _pixelLetters;

    private WindowsFont(Font font, float dpi, int pixels, bool bold, bool italic, bool isSegoe, Dictionary<int, PixelLetters>? pixelLetters) {
        _font = font;
        _pixelLetters = pixelLetters;
        _dpi = dpi;
        Pixels = pixels;
        _bold = bold;
        _italic = italic;
        _isSegoe = isSegoe;
    }

    private static ISystemFontManager? _facesFrom;
    private static readonly Dictionary<string, ISystemFontFace> Faces = new();
    private static readonly Dictionary<(string[], int, bool, bool), WindowsFont> Fonts = new();
    private static Dictionary<int, PixelLetters>? _sansSerifLetters;

    /// <param name="names">The PostScript names of the fonts to use, the first one that's installed</param>
    /// <returns>Null if none of them is installed</returns>
    public static WindowsFont? Get(string[] names, int pixels, bool bold = false, bool italic = false) {
        var manager = IoCManager.Resolve<ISystemFontManager>();
        if (!manager.IsSupported)
            return null;

        if (_facesFrom != manager) {
            _facesFrom = manager;
            Faces.Clear();
            Fonts.Clear();
            foreach (var installed in manager.SystemFontFaces)
                Faces.TryAdd(installed.PostscriptName, installed);
        }

        if (Fonts.TryGetValue((names, pixels, bold, italic), out var font))
            return font;

        if (names.Select(name => Faces.GetValueOrDefault(name)).FirstOrDefault(found => found != null) is not { } face)
            return null;

        // For the letters it doesn't have
        var noto = IoCManager.Resolve<IResourceCache>().GetResource<FontResource>("/Fonts/NotoSans-Regular.ttf");
        var dpi = Math.Max(1, IoCManager.Resolve<IConfigurationManager>().GetCVar(Robust.Shared.CVars.DisplayFontDpi));

        font = new WindowsFont(new StackedFont(face.Load(LoadedSize), new VectorFont(noto, LoadedSize)), dpi, pixels, bold, italic, face.PostscriptName == Menu[0],
            face.PostscriptName == SansSerif[0] ? _sansSerifLetters ??= PixelLetters.Load() : null);
        Fonts.Add((names, pixels, bold, italic), font);
        return font;
    }

    private int GetPixels(float uiScale) => (int)Math.Clamp(MathF.Round(Pixels * uiScale), 1, MaxPixels);

    /// <summary>The scale to give the loaded font for it to be the right size</summary>
    private float GetScale(float uiScale) {
        return (GetPixels(uiScale) * DpiPerPixel + 0.5f) / _dpi; // The engine rounds the DPI down
    }

    private PixelLetters? GetPixelLetters(float uiScale) => _pixelLetters?.GetValueOrDefault(GetPixels(uiScale));

    public override int GetAscent(float scale) => GetPixelLetters(scale)?.Ascent ?? _font.GetAscent(GetScale(scale));
    public override int GetDescent(float scale) => GetPixelLetters(scale)?.Descent ?? _font.GetDescent(GetScale(scale));
    public override int GetHeight(float scale) => GetAscent(scale) + GetDescent(scale);
    public override int GetLineHeight(float scale) => GetPixelLetters(scale) != null ? GetHeight(scale) : _font.GetLineHeight(GetScale(scale));

    /// <summary>
    /// How much further apart letters are in bold. Microsoft Sans Serif has no bold face, so as in Windows
    /// they're drawn twice, a pixel apart.
    /// </summary>
    private int GetBoldOffset(float scale) {
        if (!_bold)
            return 0;

        return GetPixelLetters(scale) != null ? 1 : (int)MathF.Max(1, MathF.Round(Pixels * scale / 24));
    }

    public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true) {
        if (GetPixelLetters(scale) is { } letters && letters.TryGetAdvance(rune, out var advance)) {
            advance += GetBoldOffset(scale);
            return new CharMetrics(0, letters.Ascent, advance, advance, letters.Ascent + letters.Descent);
        }

        if (_font.GetCharMetrics(rune, GetScale(scale), fallback) is not { } metrics)
            return null;

        return new CharMetrics(metrics.BearingX, metrics.BearingY, metrics.Advance + GetExtraAdvance(rune, scale) + GetBoldOffset(scale),
            metrics.Width + GetBoldOffset(scale), metrics.Height);
    }

    public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, Color color, bool fallback = true) {
        var fontScale = GetScale(scale);
        var offset = GetBoldOffset(scale);

        if (handle is DrawingHandleScreen screen && GetPixelLetters(scale) is { } letters && letters.TryGetAdvance(rune, out var width)) {
            for (var x = 0; x <= offset; x++) {
                if (_italic)
                    letters.DrawItalic(screen, rune, baseline + new Vector2(x, 0), color);
                else
                    letters.Draw(screen, rune, baseline + new Vector2(x, 0), color);
            }

            return width + offset;
        }

        var transform = BeginDraw(handle, baseline);
        var advance = _font.DrawChar(handle, rune, baseline, fontScale, color, fallback);

        // Thin lines come out grey, and black in BYOND, so letters that aren't bold are drawn over themselves.
        // Light letters are thinner in Windows, and come out right.
        var isLight = color.R + color.G + color.B > 2;
        if (advance > 0 && (offset > 0 || (GetPixels(scale) <= SharpPixels && !isLight)))
            _font.DrawChar(handle, rune, baseline + new Vector2(offset, 0), fontScale, color, fallback);

        EndDraw(handle, transform);
        return advance > 0 ? advance + GetExtraAdvance(rune, scale) + offset : 0;
    }

    /// <summary>
    /// How much wider Windows has a letter than the engine. The ones that differ are those of Segoe UI at the size of menus.
    /// </summary>
    private int GetExtraAdvance(Rune rune, float scale) {
        if (!_isSegoe || GetPixels(scale) != 12)
            return 0;

        return rune.Value switch {
            'C' or 'T' or 'm' => 1,
            'x' => -1,
            _ => 0
        };
    }

    public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, TextOutline outline, bool fallback = true) {
        var transform = BeginDraw(handle, baseline);
        var fontScale = GetScale(scale);
        var offset = GetBoldOffset(scale);
        var scaled = outline with { Thickness = outline.Thickness * scale / fontScale }; // The loaded font multiplies it by its own scale
        var advance = _font.DrawCharOutline(handle, rune, baseline, fontScale, scaled, fallback);

        if (advance > 0 && offset > 0)
            _font.DrawCharOutline(handle, rune, baseline + new Vector2(offset, 0), fontScale, scaled, fallback);

        EndDraw(handle, transform);
        return advance > 0 ? advance + GetExtraAdvance(rune, scale) + offset : 0;
    }

    private Matrix3x2 BeginDraw(DrawingHandleBase handle, Vector2 baseline) {
        if (!_italic)
            return default;

        var transform = handle.GetTransform();
        handle.SetTransform(new Matrix3x2(1, 0, -Slant, 1, Slant * baseline.Y, 0) * transform);
        return transform;
    }

    private void EndDraw(DrawingHandleBase handle, in Matrix3x2 transform) {
        if (_italic)
            handle.SetTransform(transform);
    }
}
