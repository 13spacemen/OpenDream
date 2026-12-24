using OpenDreamShared.Dream;
using Robust.Shared.Utility;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OpenDreamClient.Interface.Html.Tags;
using OpenDreamClient.Rendering;
using Robust.Client.UserInterface.RichText;

namespace OpenDreamClient.Interface.Html;

// Super naive HTML parser for displaying formatted messages throughout the interface
public static class HtmlParser {
    private const string TagNotClosedError = "HTML tag was not closed";

    private static ISawmill? _sawmill;
    private static ISawmill Sawmill => _sawmill ??= IoCManager.Resolve<ILogManager>().GetSawmill("opendream.html_parser");
    private static readonly HashSet<string> WarnedAttributes = new();

    // An attribute's value may be quoted or bare, with spaces around the = (<font size = 8>)
    private static Regex? _attributeMatchRegex;
    private static Regex AttributeMatchRegex => _attributeMatchRegex ??= new Regex(@"[^\s=]+(?:\s*=\s*(?:""[^""]*""|'[^']*'|[^\s""'>]+))?");

    private static Regex? _tagRegex, _entityRegex;
    private static Regex TagRegex => _tagRegex ??= new Regex(@"<\s*/?[a-zA-Z!][^>]*>");
    private static Regex EntityRegex => _entityRegex ??= new Regex(@"&(#?\w+);");

    // A web address in the text, without the punctuation after it
    private static Regex? _addressRegex;
    private static Regex AddressRegex => _addressRegex ??= new Regex(@"\bhttps?://[^\s<>""]*[^\s<>""'.,;:!?)\]]", RegexOptions.IgnoreCase);

    // A heading or paragraph that's closed at the end of the text
    private static Regex? _blockEndRegex;
    private static Regex BlockEndRegex => _blockEndRegex ??= new Regex(@"<\s*/\s*(h[1-6]|p)\s*>(\s|<\s*/[^>]*>)*$", RegexOptions.IgnoreCase);

    private static Regex? _titleRegex;
    private static Regex TitleRegex => _titleRegex ??= new Regex("<title[^>]*>(.*?)</title", RegexOptions.IgnoreCase | RegexOptions.Singleline);

    /// <summary>
    /// The tags in what <see cref="ParseForLabel"/> makes. A label only draws a few of the engine's own unless it's given these.
    /// </summary>
    public static readonly Type[] LabelTags = [typeof(ColorTag), typeof(TagFont)];

    /// <summary>
    /// Parses HTML for a RichTextLabel: every tag and class becomes a <see cref="TagFont"/> with the font and color inside it.
    /// Sizes only come from &lt;font size&gt;, &lt;big&gt;, &lt;small&gt; and headings.
    /// </summary>
    /// <param name="styleSheet">The control's style parameter, for the classes in the text</param>
    /// <param name="linkColor">The color of links, if the style sheet has none. Without it, links are plain text.</param>
    /// <returns>Whether there are links, which only a <see cref="Controls.UI.OutputLabel"/> can show. Their tags have an "href", and those of underlined text an "underline".</returns>
    public static bool ParseForLabel(string text, FormattedMessage appendTo, StyleSheet? styleSheet = null, Color? linkColor = null) {
        var parsed = new FormattedMessage();
        Parse(text, parsed, styleSheet);

        if (linkColor != null && styleSheet?.LinkColor is { } cssColor && TryParseColor(cssColor, out var styleLinkColor))
            linkColor = styleLinkColor;

        var hasLinks = false;
        MarkupParameter? href = null;
        var style = new MapTextStyle { Family = "sans-serif", SizePx = 16 };
        var isUnderlined = false;
        long fontSize = 2;
        var outerTags = new Stack<(MapTextStyle Style, MarkupParameter? Href, bool IsUnderlined, long FontSize, bool IsBlock)>();
        var isLineStart = true;
        var isAfterBlock = false; // A heading or paragraph was just closed
        foreach (var node in parsed) {
            if (node.Name == null || (node.Name == "icon" && !node.Closing)) {
                // There's an empty line between a heading or paragraph and other text
                if (isAfterBlock)
                    appendTo.AddText("\n\n");

                isAfterBlock = false;
                isLineStart = node.Value.StringValue?.EndsWith('\n') ?? false;
            } else if (IsBlock(node.Name) && !node.Closing) {
                if (isAfterBlock || (!isLineStart && outerTags.Any(tag => tag.IsBlock)))
                    appendTo.AddText("\n");
                else if (!isLineStart)
                    appendTo.AddText("\n\n");

                isAfterBlock = false;
                isLineStart = true;
            }

            if (node.Name == null) {
                if (linkColor != null && href == null && node.Value.StringValue is { } plainText) {
                    var fontPath = outerTags.Count > 0 ? MapTextFonts.Select(style with { SizePx = 16 }).Path : null;
                    hasLinks |= PushTextWithLinks(appendTo, plainText, fontPath, linkColor.Value);
                } else {
                    appendTo.PushTag(node);
                }
            } else if (node.Closing) {
                appendTo.Pop();
                (style, href, isUnderlined, fontSize, _) = outerTags.Pop();
                isAfterBlock |= IsBlock(node.Name) && !isLineStart;
            } else {
                outerTags.Push((style, href, isUnderlined, fontSize, IsBlock(node.Name)));
                if (node.Name == "icon") {
                    appendTo.PushTag(href is { } iconHref ? new MarkupNode("icon", node.Value, new() { ["href"] = iconHref }) : node);
                    continue;
                }

                style = MapTextStyle.Apply(style, node.Name, node.Attributes);

                // Headings are bold, and the two largest ones are larger than the text they're in
                var larger = node.Name switch { "h1" => 2, "h2" => 1, "big" => 1, "small" => -1, _ => 0 };
                if (IsHeading(node.Name))
                    style = style with { Bold = true };

                var attributes = new Dictionary<string, MarkupParameter>();
                if (node.Attributes.TryGetValue("size", out var size))
                    fontSize = Math.Clamp(size.LongValue ?? fontSize, 1, 7);
                else
                    fontSize = Math.Clamp(fontSize + larger, 1, 7);
                if (size.LongValue != null || larger != 0)
                    attributes["size"] = new(fontSize);
                if (node.Attributes.TryGetValue("color", out var color))
                    attributes["color"] = color;

                if (linkColor != null && node.Name == "a" && node.Attributes.TryGetValue("href", out var newHref)) {
                    hasLinks = true;
                    href = newHref;
                    attributes.TryAdd("color", new(linkColor));
                }

                if (href != null)
                    attributes["href"] = href.Value;

                isUnderlined |= node.Name is "u" or "ins";
                if (isUnderlined)
                    attributes["underline"] = new(1);

                // At 16 pixels, as maptext has no real bold face for small text
                var font = MapTextFonts.Select(style with { SizePx = 16 }).Path;
                if (font == MapTextFonts.MonoRegular) { // It's the only one without a bold and an italic face
                    if (style.Bold)
                        attributes["bold"] = new(1);
                    if (style.Italic)
                        attributes["italic"] = new(1);
                }

                appendTo.PushTag(new MarkupNode("font", new(font), attributes));
            }
        }

        if (isAfterBlock && EndsWithBlock(text))
            appendTo.AddText("\n");
        return hasLinks;
    }

    private static bool IsHeading(string tag) => tag is ['h', >= '1' and <= '6'];
    private static bool IsBlock(string tag) => tag == "p" || IsHeading(tag);

    /// <summary>Whether the text ends with a heading or paragraph, which has an empty line below it. Not if it was never closed.</summary>
    public static bool EndsWithBlock(string text) => BlockEndRegex.IsMatch(text);

    /// <summary>
    /// Adds text, with the web addresses in it as links. BYOND does so without an &lt;a&gt; around them.
    /// </summary>
    /// <returns>Whether there are any</returns>
    private static bool PushTextWithLinks(FormattedMessage appendTo, string text, string? fontPath, Color linkColor) {
        var end = 0;
        foreach (Match address in AddressRegex.Matches(text)) {
            if (address.Index > end)
                appendTo.AddText(text[end..address.Index]);

            appendTo.PushTag(new MarkupNode("font", fontPath != null ? new(fontPath) : null, new() {
                ["color"] = new(linkColor),
                ["href"] = new(address.Value)
            }));
            appendTo.AddText(address.Value);
            appendTo.Pop();
            end = address.Index + address.Length;
        }

        if (end < text.Length)
            appendTo.AddText(text[end..]);
        return end > 0;
    }

    /// <param name="styleSheet">The control's style parameter, for the classes in the text</param>
    public static void Parse(string text, FormattedMessage appendTo, StyleSheet? styleSheet = null) {
        StringBuilder currentText = new();
        Stack<string> tags = new();
        Dictionary<string, int> openTags = new(); // How many of each are in tags, as searching it takes too long in a long text
        int lastSemicolon = text.LastIndexOf(';');
        int i;

        void SkipWhitespace() {
            while (i < text.Length && char.IsWhiteSpace(text[i]))
                i++;
        }

        void PushCurrentText() {
            if (currentText.Length == 0)
                return;

            appendTo.AddText(currentText.ToString());
            currentText.Clear();
        }

        for (i = 0; i < text.Length; i++) {
            char c = text[i];

            switch (c) {
                case '<':
                    int tagStart = i;

                    i++;
                    SkipWhitespace();

                    bool closingTag = i < text.Length && text[i] == '/';
                    if (closingTag) {
                        i++;
                        SkipWhitespace();

                        if (i < text.Length && text[i] == '>') // Browsers skip "</>"
                            break;
                    }

                    // As in a browser, a < that doesn't start a tag is text: "<>" and "<3"
                    if (i >= text.Length || !(char.IsAsciiLetter(text[i]) || text[i] == '!')) {
                        i = tagStart;
                        currentText.Append(c);
                        break;
                    }

                    PushCurrentText();

                    if (text[i] == '!') {
                        // A comment can have tags in it. Anything else, like <!DOCTYPE html>, ends at the first >.
                        bool isComment = string.CompareOrdinal(text, i, "!--", 0, 3) == 0;
                        int end = isComment ? text.IndexOf("-->", i + 1, StringComparison.Ordinal) : text.IndexOf('>', i);

                        i = end == -1 ? text.Length : end + (isComment ? 2 : 0);
                        break;
                    }

                    // Gather everything between the '<' and '>'
                    do {
                        c = text[i];
                        if (c == '>')
                            break;

                        currentText.Append(c);
                        i++;
                    } while (i < text.Length);

                    if (c != '>') {
                        Sawmill.Error(TagNotClosedError);
                        currentText.Clear();
                        break;
                    }

                    string insideTag = currentText.ToString();
                    string[] attributes = AttributeMatchRegex.Matches(insideTag)
                        .Where(x => x.Length > 0)
                        .Select(x => x.Value)
                        .ToArray();
                    string tagType = attributes[0].ToLowerInvariant();

                    currentText.Clear();

                    bool isSelfClosing = IsSelfClosing(tagType, attributes);

                    // remove self-closing slash if attached to tagType
                    tagType = tagType.TrimEnd('/');

                    // remove self-closing slash at end of attributes, if present
                    if (attributes.Length > 0 && tagType != "a") {
                        attributes[^1] = attributes[^1].TrimEnd('/');
                    }

                    if (closingTag && tagType != "br") { // Browsers read </br> as <br>
                        // As in a browser, this also closes the tags that were opened inside it and never closed,
                        // and is ignored if it closes nothing
                        if (openTags.GetValueOrDefault(tagType) > 0) {
                            string closedTag;
                            do {
                                closedTag = tags.Pop();
                                openTags[closedTag]--;
                                appendTo.Pop();
                            } while (closedTag != tagType);
                        }
                    } else {
                        if (!isSelfClosing) {
                            tags.Push(tagType);
                            openTags[tagType] = openTags.GetValueOrDefault(tagType) + 1;
                        }

                        if (tagType == "br") {
                            appendTo.PushNewline();
                        } else {
                            appendTo.PushTag(new MarkupNode(tagType, null, ParseAttributes(attributes, styleSheet)), selfClosing: isSelfClosing);
                        }
                    }

                    break;
                case '&':
                    // HTML named/numbered entity
                    if (i > lastSemicolon) {
                        // browsers usually allow for some fallibility here
                        break;
                    }

                    int entityEnd = text.IndexOf(';', i);
                    string insideEntity = text.Substring(i + 1, entityEnd - (i + 1));
                    i = entityEnd;

                    AppendEntity(insideEntity, currentText);

                    break;
                case '\n':
                    PushCurrentText();
                    appendTo.PushNewline();
                    break;
                default:
                    // Not really HTML, but this is a very convenient place to put this
                    if (StringFormatting.TryReadIcon(text, i, out var appearanceId)) {
                        i += StringFormatting.IconIdLength;
                        PushCurrentText();
                        appendTo.PushTag(new MarkupNode("icon", new(appearanceId), null), true);
                        break;
                    }

                    currentText.Append(c);
                    break;
            }
        }

        PushCurrentText();
        while (tags.TryPop(out _))
            appendTo.Pop();
    }

    /// <summary>
    /// The text without its tags and with its entities decoded, for where there's no formatting (a window's status bar).
    /// As in BYOND, a &lt; that doesn't start a tag is kept.
    /// </summary>
    public static string GetPlainText(string text) {
        return DecodeEntities(TagRegex.Replace(text, string.Empty));
    }

    /// <summary>The title of a page, from its &lt;title&gt;, or nothing if it has none</summary>
    public static string GetTitle(string page) {
        var title = TitleRegex.Match(page);

        return DecodeEntities(string.Join(" ", title.Groups[1].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
    }

    private static string DecodeEntities(string text) {
        return EntityRegex.Replace(text, entity => {
            StringBuilder decoded = new();

            AppendEntity(entity.Groups[1].Value, decoded);
            return decoded.ToString();
        });
    }

    /// <param name="insideEntity">What's between the &amp; and the ;</param>
    private static void AppendEntity(string insideEntity, StringBuilder appendTo) {
        if (insideEntity.StartsWith('#')) {
            if (int.TryParse(insideEntity.Substring(1), out int result)) {
                appendTo.Append((char)result);
            }
        } else {
            switch (insideEntity) {
                case "nbsp": appendTo.Append("\u00A0"); break;
                case "lt": appendTo.Append("<"); break;
                case "gt": appendTo.Append(">"); break;
                case "amp": appendTo.Append("&"); break;
                case "quot": appendTo.Append("\""); break;
                case "apos": appendTo.Append("'"); break;
                case "cent": appendTo.Append("¢"); break;
                case "pound": appendTo.Append("£"); break;
                case "yen": appendTo.Append("¥"); break;
                case "euro": appendTo.Append("€"); break;
                case "copyright": appendTo.Append("©"); break;
                case "trademark": appendTo.Append("®"); break;
                default:
                    appendTo.Append("&" + insideEntity + ";");
                    break;
            }
        }
    }

    /**
     * <summary>
     * Returns if a tag is written in old self-closing form, or if the tag
     * represents a void element, which must have no children
     * </summary>
     */
    private static bool IsSelfClosing(string tagType, string[] attributes) {
        if (tagType == "a") // Browsers never close it themselves, and <a href=http://example.com/> has the slash in its address
            return false;

        if (tagType.EndsWith("/") || attributes[^1].EndsWith("/")) {
            return true;
        }

        switch (tagType) {
            case "area":
            case "base":
            case "br":
            case "col":
            case "embed":
            case "hr":
            case "img":
            case "input":
            case "link":
            case "meta":
            case "param":
            case "source":
            case "track":
            case "wbr":
                return true;

            default:
                return false;
        }
    }

    private static Dictionary<string, MarkupParameter> ParseAttributes(string[] attributes, StyleSheet? styleSheet) {
        Dictionary<string, MarkupParameter> parsedAttributes = new();
        string? classNames = null, inlineStyle = null;

        for (int i = 1; i < attributes.Length; i++) { // First one should be the tag type, skip it
            string attribute = attributes[i];

            if (attribute == "") // tag ended with a detached self-closing slash
                continue;

            int equalsIndex = attribute.IndexOf('=');
            if (equalsIndex == -1)
                continue;

            string attributeName = attribute.Substring(0, equalsIndex).TrimEnd().ToLowerInvariant();
            string attributeValue = attribute.Substring(equalsIndex + 1).TrimStart();
            if (attributeValue.Length == 0)
                continue;

            // Quotes are optional, as in BYOND: <font size=1> and <font size='1'> are the same
            string attributeTextValue = attributeValue;
            if (attributeValue.Length >= 2 && attributeValue[0] is '"' or '\'' && attributeValue[^1] == attributeValue[0])
                attributeTextValue = attributeValue.Substring(1, attributeValue.Length - 2);

            MarkupParameter parameter;
            switch (attributeName) {
                case "size":
                    // <font size=+1> and size=-1 are relative to the default size, 3
                    var sizeText = attributeTextValue.Trim();
                    long.TryParse(sizeText, out var longValue);
                    if (sizeText.StartsWith('+') || sizeText.StartsWith('-'))
                        longValue += 3;

                    parameter = new(longValue);
                    break;
                case "face":
                    parameter = new(attributeTextValue);
                    break;
                case "href":
                    parameter = new(DecodeEntities(attributeTextValue).Trim());
                    break;
                case "valign":
                    parameter = new(attributeTextValue.Trim().ToLowerInvariant());
                    break;
                case "color":
                    parameter = new(TryParseColor(attributeTextValue, out var color) ? color : Color.Black);
                    break;
                case "align":
                    parameter = new(attributeTextValue.ToLowerInvariant());
                    break;
                case "class":
                    classNames = attributeTextValue;
                    continue;
                case "style":
                    inlineStyle = attributeTextValue;
                    continue;
                default:
                    if (WarnedAttributes.Add(attributeName))
                        Sawmill.Debug($"Unimplemented HTML attribute \"{attributeName}\"");
                    continue;
            }

            parsedAttributes.TryAdd(attributeName, parameter);
        }

        if (classNames != null || inlineStyle != null)
            ApplyStyle(parsedAttributes, classNames, inlineStyle, styleSheet);

        return parsedAttributes;
    }

    /// <summary>
    /// Turns the CSS of a tag's classes and style attribute into the attributes our tags read.
    /// Supported: color (text color), text-align ("align"), vertical-align ("valign"), -dm-text-outline ("outline-width" and "outline-color"),
    /// and the font properties font-family, font-size, font-weight, font-style and line-height (and the font shorthand), kept as text for
    /// <see cref="Rendering.MapTextStyle"/> to read, as sizes like em and % depend on the parent's font.
    /// </summary>
    private static void ApplyStyle(Dictionary<string, MarkupParameter> attributes, string? classNames, string? inlineStyle, StyleSheet? styleSheet) {
        var style = new Dictionary<string, string>();
        if (classNames != null)
            styleSheet?.Apply(classNames, style);

        // The style attribute beats any class
        if (inlineStyle != null) {
            foreach (var (property, value) in StyleSheet.ParseDeclarations(inlineStyle))
                StyleSheet.SetDeclaration(style, property, value);
        }

        foreach (var property in FontProperties) {
            if (style.TryGetValue(property, out var value))
                attributes[property] = new(value);
        }

        if (style.TryGetValue("vertical-align", out var verticalAlign))
            attributes["valign"] = new(verticalAlign.ToLowerInvariant());

        // CSS also beats the color attribute of <font>
        if (style.TryGetValue("color", out var colorText) && TryParseColor(colorText, out var color))
            attributes["color"] = new(color);

        if (style.TryGetValue("text-align", out var align))
            attributes["align"] = new(align.ToLowerInvariant());

        if (style.TryGetValue("-dm-text-outline", out var outline) && TryParseOutline(outline, out var outlineWidth, out var outlineColor)) {
            attributes["outline-width"] = new(outlineWidth);
            attributes["outline-color"] = new(outlineColor);
        }
    }

    private static readonly string[] FontProperties = ["font-family", "font-size", "font-weight", "font-style", "line-height"];

    /// <summary>
    /// Reads a color of HTML or CSS. BYOND has its own for some names, such as a brighter green.
    /// </summary>
    internal static bool TryParseColor(string text, out Color color) {
        if (text != ColorHelpers.Transparent && ColorHelpers.Colors.TryGetValue(text.ToLowerInvariant(), out color))
            return true;

        return Color.TryFromName(text, out color) || Color.TryFromHex(text, out color);
    }

    /// <summary>
    /// Reads BYOND's -dm-text-outline: a width, a color and an optional "sharp", e.g. "1px black" or "2px #000 sharp".
    /// The width defaults to 1px and the color to black. A width of 0 or "none" means no outline.
    /// </summary>
    private static bool TryParseOutline(string text, out long width, out Color color) {
        width = 1;
        color = Color.Black;

        foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
            if (part.Equals("none", StringComparison.OrdinalIgnoreCase))
                return false;

            if (part.EndsWith("px", StringComparison.OrdinalIgnoreCase)) {
                if (float.TryParse(part[..^2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pixels))
                    width = (long)MathF.Round(pixels);
            } else if (TryParseColor(part, out var partColor)) {
                color = partColor;
            }
        }

        return width > 0;
    }
}
