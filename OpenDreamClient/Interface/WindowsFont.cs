using System.Linq;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;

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

    /// <summary>
    /// Windows moves some letters in menus closer to the one before, such as the "e" in "Text". The engine can't.
    /// </summary>
    /// <returns>The text with something between those letters that takes up less than no space</returns>
    public static string KernMenuText(string text) {
        if (Get(Menu, 12) is not { _isSegoe: true })
            return text;

        _kerning ??= LoadKerning(IoCManager.Resolve<IResourceManager>().ContentFileReadAllText(PixelLetters.SegoeUI / "kerning.txt"));
        return Kern(text, _kerning);
    }

    /// <param name="lines">On each line a letter, a space, and every character that's a pixel closer after it</param>
    internal static HashSet<(char, char)> LoadKerning(string lines) {
        return lines.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(line => line.Skip(2).Select(next => (line[0], next)))
            .ToHashSet();
    }

    internal static string Kern(string text, HashSet<(char, char)> kerning) {
        var result = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++) {
            if (i > 0 && kerning.Contains((text[i - 1], text[i])))
                result.Append(PixelLetters.Kern);

            result.Append(text[i]);
        }

        return result.ToString();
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
    private static Dictionary<int, PixelLetters>? _sansSerifLetters, _courierLetters, _smoothLetters;
    private static ShaderInstance? _multiply;
    private static HashSet<(char, char)>? _kerning;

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
            GetLetters());
        Fonts.Add((names, pixels, bold, italic), font);
        return font;

        Dictionary<int, PixelLetters>? GetLetters() {
            if (face.PostscriptName == SansSerif[0])
                return _sansSerifLetters ??= PixelLetters.Load(PixelLetters.SansSerif);

            // BYOND's fixed-width text is in Courier, which the engine can't load
            return face.PostscriptName == Monospace[0] ? _courierLetters ??= PixelLetters.Load(PixelLetters.Courier) : null;
        }
    }

    private int GetPixels(float uiScale) => (int)Math.Clamp(MathF.Round(Pixels * uiScale), 1, MaxPixels);

    /// <summary>The scale to give the loaded font for it to be the right size</summary>
    private float GetScale(float uiScale) {
        return (GetPixels(uiScale) * DpiPerPixel + 0.5f) / _dpi; // The engine rounds the DPI down
    }

    private PixelLetters? GetPixelLetters(float uiScale) => _pixelLetters?.GetValueOrDefault(GetPixels(uiScale));

    /// <summary>
    /// The letters of Segoe UI as Windows smooths them, for dark text. They only come in the size of menus.
    /// </summary>
    private PixelLetters? GetSmoothLetters(float uiScale) {
        if (!_isSegoe || _bold || _italic)
            return null;

        _smoothLetters ??= PixelLetters.Load(PixelLetters.SegoeUI);
        return _smoothLetters.GetValueOrDefault(GetPixels(uiScale));
    }

    private static bool IsDark(Color color) => color is { A: 1, R: < 0.5f, G: < 0.5f, B: < 0.5f };

    /// <returns>Null while the prototypes aren't loaded yet</returns>
    private static ShaderInstance? GetMultiplyShader() {
        if (_multiply is { Disposed: false })
            return _multiply;

        return _multiply = IoCManager.Resolve<IPrototypeManager>().TryIndex<ShaderPrototype>("smooth_letters", out var shader) ? shader.Instance() : null;
    }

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
        if (rune.Value == PixelLetters.Kern)
            return new CharMetrics(0, 0, GetKern(scale), 0, 0);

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
        if (rune.Value == PixelLetters.Kern)
            return GetKern(scale);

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

        if (handle is DrawingHandleScreen smoothScreen && IsDark(color) && GetSmoothLetters(scale) is { } smoothLetters
            && smoothLetters.TryGetAdvance(rune, out _) && GetMultiplyShader() is { } multiply) {
            smoothLetters.DrawSmooth(smoothScreen, rune, baseline, color, multiply);
            return GetCharMetrics(rune, scale, fallback)?.Advance ?? 0;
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

    private int GetKern(float scale) => -(int)MathF.Round(GetPixels(scale) / 12f);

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
