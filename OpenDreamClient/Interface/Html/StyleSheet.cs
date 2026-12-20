using System.Linq;
using System.Text.RegularExpressions;
using OpenDreamClient.Rendering;

namespace OpenDreamClient.Interface.Html;

/// <summary>
/// The CSS in a control's style parameter, which classes in its HTML refer to.
/// For example, a map with <c>style=".center { text-align: center; }"</c> centers maptext in <c>&lt;span class='center'&gt;</c>.
/// Only rules with plain class selectors (<c>.name</c>, or a comma-separated list of them) are read, and the color of links (<c>a</c>, <c>a:link</c>).
/// </summary>
public sealed class StyleSheet {
    private static readonly Regex CommentRegex = new(@"/\*.*?\*/", RegexOptions.Singleline);

    private readonly List<(string ClassName, List<(string Property, string Value)> Declarations)> _rules = new();

    /// <summary>The color of links, or null if it doesn't set one</summary>
    public readonly string? LinkColor;

    public StyleSheet(string css) {
        css = CommentRegex.Replace(css, "");

        foreach (var rule in css.Split('}')) {
            var brace = rule.IndexOf('{');
            if (brace == -1)
                continue;

            var declarations = ParseDeclarations(rule[(brace + 1)..]);
            foreach (var selector in rule[..brace].Split(',')) {
                var trimmed = selector.Trim();
                if (trimmed.ToLowerInvariant() is "a" or "a:link") {
                    foreach (var (property, value) in declarations) {
                        if (property == "color")
                            LinkColor = value;
                    }

                    continue;
                }

                if (trimmed.Length < 2 || trimmed[0] != '.' || trimmed.AsSpan(1).IndexOfAny(" .#:>+~[*") != -1)
                    continue;

                _rules.Add((trimmed[1..], declarations));
            }
        }
    }

    /// <summary>
    /// Sets the properties of every rule matching one of the space-separated class names.
    /// Rules apply in stylesheet order, so a later rule wins, as in CSS.
    /// </summary>
    public void Apply(string classNames, Dictionary<string, string> style) {
        var classes = classNames.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (var (className, declarations) in _rules) {
            if (!classes.Contains(className))
                continue;

            foreach (var (property, value) in declarations)
                SetDeclaration(style, property, value);
        }
    }

    /// <summary>
    /// Sets one declaration, expanding the font shorthand into the properties it sets, so a later declaration overrides it as in CSS
    /// </summary>
    public static void SetDeclaration(Dictionary<string, string> style, string property, string value) {
        if (property == "font")
            ExpandFontShorthand(value, style);
        else
            style[property] = value;
    }

    /// <summary>
    /// The font shorthand: <c>[style] [variant] [weight] [stretch] size[/line-height] family</c>, e.g. <c>italic bold 9px/1.2 Verdana, sans-serif</c>.
    /// The style, weight and line-height it leaves out go back to normal, as in CSS.
    /// As in CSS, a shorthand without a valid size and a family is dropped and changes nothing,
    /// e.g. vgstation13's status displays' <c>font-size:5pt;font:'Arial Black'</c> stays 5pt.
    /// </summary>
    public static void ExpandFontShorthand(string value, Dictionary<string, string> style) {
        var fontStyle = "normal";
        var fontWeight = "normal";
        var rest = value.Trim();

        while (rest.Length > 0) {
            var word = NextWord(rest, out var restAfter);
            var lower = word.ToLowerInvariant();

            if (lower is "italic" or "oblique") {
                fontStyle = lower;
            } else if (lower is "bold" or "bolder" or "lighter" || (lower.Length == 3 && lower.EndsWith("00") && char.IsDigit(lower[0]))) {
                fontWeight = lower;
            } else if (!(lower is "normal" or "small-caps" || lower.EndsWith("condensed") || lower.EndsWith("expanded"))) {
                // normal resets what's already the default; we don't draw small caps or stretched fonts
                break;
            }

            rest = restAfter;
        }

        // The size, which may run into a /line-height with or without spaces around the slash
        var size = NextWord(rest, out rest);
        string? lineHeight = null;
        var slash = size.IndexOf('/');
        if (slash != -1) {
            lineHeight = size[(slash + 1)..];
            size = size[..slash];
            if (lineHeight.Length == 0)
                lineHeight = NextWord(rest, out rest);
        } else if (rest.StartsWith('/')) {
            rest = rest[1..].TrimStart();
            lineHeight = NextWord(rest, out rest);
        }

        // Without a valid size, line-height and family it isn't a font shorthand, so CSS drops it: font:'Arial Black', font: Arial Black.
        // The sizes are read against a made-up parent size, as only whether they read matters here.
        if (!MapTextStyle.TryParseFontSize(size, 1, out _) || rest.Length == 0)
            return;
        if (lineHeight != null && !MapTextStyle.TryParseLineHeight(lineHeight, 1, out _))
            return;

        style["font-style"] = fontStyle;
        style["font-weight"] = fontWeight;
        style["font-size"] = size;
        style["line-height"] = lineHeight ?? "normal";
        style["font-family"] = rest;
    }

    /// <summary>
    /// The first word of the text, and the text after it. A quoted string is one word, spaces and all: <c>'Arial Black'</c>.
    /// </summary>
    private static string NextWord(string text, out string rest) {
        char? quote = null;
        var end = 0;

        for (; end < text.Length; end++) {
            var c = text[end];
            if (quote != null) {
                if (c == quote)
                    quote = null;
            } else if (c is '\'' or '"') {
                quote = c;
            } else if (char.IsWhiteSpace(c)) {
                break;
            }
        }

        rest = text[end..].TrimStart();
        return text[..end];
    }

    /// <summary>
    /// Reads CSS declarations such as an inline style attribute: <c>color: #ff0000; text-align: center</c>
    /// </summary>
    public static List<(string Property, string Value)> ParseDeclarations(string css) {
        var declarations = new List<(string, string)>();

        foreach (var declaration in css.Split(';')) {
            var colon = declaration.IndexOf(':');
            if (colon == -1)
                continue;

            var property = declaration[..colon].Trim().ToLowerInvariant();
            var value = declaration[(colon + 1)..].Replace("!important", "").Trim();
            if (property.Length == 0 || value.Length == 0)
                continue;

            declarations.Add((property, value));
        }

        return declarations;
    }
}
