using System.Text;
using System.Text.RegularExpressions;

namespace OpenDreamClient.Interface.Html;

/// <summary>
/// Splits a message for an output control at its outermost &lt;div&gt;s that have a background, so each can be drawn as a
/// shaded row, as it is in BYOND. Labels can't draw a background behind part of their text.
/// </summary>
public static class HtmlBlocks {
    // Made when first used, as HtmlParser's are. The client's sandbox doesn't allow [GeneratedRegex].
    private static Regex? _tagRegex, _styleAttributeRegex;
    private static Regex TagRegex() => _tagRegex ??= new Regex(@"<\s*(/?)\s*([a-zA-Z][a-zA-Z0-9]*)([^>]*)>");
    private static Regex StyleAttributeRegex() => _styleAttributeRegex ??= new Regex(@"style\s*=\s*(?:'([^']*)'|""([^""]*)""|([^\s>]+))", RegexOptions.IgnoreCase);

    private static readonly HashSet<string> VoidTags = ["area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"];

    /// <summary>
    /// The parts of a message, each with the background of the &lt;div&gt; it's in, or null for text outside of one.
    /// A part starts with the tags that were open where it begins, such as a &lt;font&gt; around all of the divs.
    /// A message with no such div is one part. Parts with no text in them are left out.
    /// </summary>
    public static List<(string Html, Color? Background)> Split(string html) {
        var parts = new List<(string, Color?)>();
        if (html.IndexOf("<div", StringComparison.OrdinalIgnoreCase) == -1) {
            parts.Add((html, null));
            return parts;
        }

        var openTags = new List<(string Name, string Text)>(); // Inline tags open outside of the divs
        var current = new StringBuilder();
        Color? currentBackground = null;
        var divDepth = 0; // How deep inside a div with a background

        void EndPart() {
            var text = current.ToString();
            if (HtmlParser.GetPlainText(text).Trim().Length > 0)
                parts.Add((text, currentBackground));

            current.Clear();
            foreach (var (_, tagText) in openTags)
                current.Append(tagText);
        }

        var position = 0;
        foreach (Match tag in TagRegex().Matches(html)) {
            current.Append(html, position, tag.Index - position);
            position = tag.Index + tag.Length;

            var closing = tag.Groups[1].Value == "/";
            var name = tag.Groups[2].Value.ToLowerInvariant();

            if (name == "div") {
                if (!closing) {
                    if (divDepth > 0) {
                        divDepth++;
                        current.Append(tag.Value);
                    } else if (TryGetBackground(tag.Groups[3].Value, out var background)) {
                        EndPart();
                        currentBackground = background;
                        divDepth = 1;
                    } else {
                        current.Append(tag.Value);
                    }
                } else if (divDepth > 0) {
                    divDepth--;
                    if (divDepth == 0) {
                        EndPart();
                        currentBackground = null;
                    } else {
                        current.Append(tag.Value);
                    }
                } else {
                    current.Append(tag.Value);
                }

                continue;
            }

            current.Append(tag.Value);
            if (divDepth > 0 || VoidTags.Contains(name) || tag.Groups[3].Value.TrimEnd().EndsWith('/'))
                continue;

            if (!closing) {
                openTags.Add((name, tag.Value));
            } else {
                var index = openTags.FindLastIndex(open => open.Name == name);
                if (index != -1)
                    openTags.RemoveAt(index);
            }
        }

        current.Append(html, position, html.Length - position);
        EndPart();
        return parts;
    }

    private static bool TryGetBackground(string attributes, out Color background) {
        background = default;

        var match = StyleAttributeRegex().Match(attributes);
        if (!match.Success)
            return false;

        var css = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Value;
        foreach (var (property, value) in StyleSheet.ParseDeclarations(css)) {
            if (!property.Equals("background", StringComparison.OrdinalIgnoreCase) &&
                !property.Equals("background-color", StringComparison.OrdinalIgnoreCase))
                continue;

            // "background" can have more than a color in it
            foreach (var part in value.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
                if (Color.TryFromName(part, out background) || Color.TryFromHex(part, out background))
                    return true;
            }
        }

        return false;
    }
}
