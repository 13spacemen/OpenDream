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

    /// <summary>
    /// How far Windows has the letters of Microsoft Sans Serif apart in the sizes BYOND uses, from the space to the tilde, each a
    /// hexadecimal digit, and its line's ascent and descent. The engine finds others, as Windows fits the letters to the pixels.
    /// </summary>
    private static readonly Dictionary<int, (string Advances, int Ascent, int Descent)> WindowsMetrics = new() {
        [11] = ("33576862334633356666666666336666B7778768835769887887787B777353663666663662262866663536685554247", 11, 2),
        [13] = ("33577C93445734347777777777337777E999A98AA3787BAA9AA99A9D898444774887883873373B78884737796765359", 13, 3)
    };

    /// <summary>The size of the font, in pixels to the em</summary>
    public readonly int Pixels;

    private readonly Font _font;
    private readonly float _dpi;
    private readonly bool _bold;
    private readonly bool _italic;
    private readonly bool _hasWindowsMetrics;

    private WindowsFont(Font font, float dpi, int pixels, bool bold, bool italic, bool hasWindowsMetrics) {
        _font = font;
        _hasWindowsMetrics = hasWindowsMetrics;
        _dpi = dpi;
        Pixels = pixels;
        _bold = bold;
        _italic = italic;
    }

    private static ISystemFontManager? _facesFrom;
    private static readonly Dictionary<string, ISystemFontFace> Faces = new();
    private static readonly Dictionary<(string[], int, bool, bool), WindowsFont> Fonts = new();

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

        font = new WindowsFont(new StackedFont(face.Load(LoadedSize), new VectorFont(noto, LoadedSize)), dpi, pixels, bold, italic, face.PostscriptName == SansSerif[0]);
        Fonts.Add((names, pixels, bold, italic), font);
        return font;
    }

    private int GetPixels(float uiScale) => (int)Math.Clamp(MathF.Round(Pixels * uiScale), 1, MaxPixels);

    /// <summary>The scale to give the loaded font for it to be the right size</summary>
    private float GetScale(float uiScale) {
        return (GetPixels(uiScale) * DpiPerPixel + 0.5f) / _dpi; // The engine rounds the DPI down
    }

    private bool TryGetWindowsMetrics(float uiScale, out (string Advances, int Ascent, int Descent) metrics) {
        metrics = default;
        return _hasWindowsMetrics && WindowsMetrics.TryGetValue(GetPixels(uiScale), out metrics);
    }

    public override int GetAscent(float scale) => TryGetWindowsMetrics(scale, out var metrics) ? metrics.Ascent : _font.GetAscent(GetScale(scale));
    public override int GetDescent(float scale) => TryGetWindowsMetrics(scale, out var metrics) ? metrics.Descent : _font.GetDescent(GetScale(scale));
    public override int GetHeight(float scale) => GetAscent(scale) + GetDescent(scale);
    public override int GetLineHeight(float scale) => TryGetWindowsMetrics(scale, out _) ? GetHeight(scale) : _font.GetLineHeight(GetScale(scale));

    /// <summary>
    /// How much further apart letters are in bold. Microsoft Sans Serif has no bold face, so as in Windows
    /// they're drawn twice, a pixel apart.
    /// </summary>
    private int GetBoldOffset(float scale) => _bold ? (int)MathF.Max(1, MathF.Round(Pixels * scale / 24)) : 0;

    public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true) {
        if (_font.GetCharMetrics(rune, GetScale(scale), fallback) is not { } metrics)
            return null;

        return new CharMetrics(metrics.BearingX, metrics.BearingY, GetAdvance(rune, scale, metrics.Advance), metrics.Width + GetBoldOffset(scale), metrics.Height);
    }

    private int GetAdvance(Rune rune, float scale, int ownAdvance) {
        var advance = ownAdvance;
        if (rune.Value is >= ' ' and <= '~' && TryGetWindowsMetrics(scale, out var metrics)) {
            var digit = metrics.Advances[rune.Value - ' '];
            advance = digit <= '9' ? digit - '0' : digit - 'A' + 10;
        }

        return advance + GetBoldOffset(scale);
    }

    public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, Color color, bool fallback = true) {
        var transform = BeginDraw(handle, baseline);
        var fontScale = GetScale(scale);
        var offset = GetBoldOffset(scale);
        var advance = _font.DrawChar(handle, rune, baseline, fontScale, color, fallback);

        // Thin lines come out grey, and black in BYOND, so letters that aren't bold are drawn over themselves
        if (advance > 0 && (offset > 0 || GetPixels(scale) <= SharpPixels))
            _font.DrawChar(handle, rune, baseline + new Vector2(offset, 0), fontScale, color, fallback);

        EndDraw(handle, transform);
        return advance > 0 ? GetAdvance(rune, scale, (int)advance) : 0;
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
        return advance > 0 ? GetAdvance(rune, scale, (int)advance) : 0;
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
