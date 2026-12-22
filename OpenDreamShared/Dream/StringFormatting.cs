using System.Text;

namespace OpenDreamShared.Dream;

/// <summary>
/// How an <c>\icon[]</c> is written in a string: a marker, then the ID of its appearance
/// </summary>
public static class StringFormatting {
    public const char Icon = '\uFF00';

    /// <summary>
    /// How many characters come after the marker, with one byte of the ID each
    /// </summary>
    public const int IconIdLength = 4;

    // The bytes are private use characters. As plain numbers they could be anything: a formatting marker, a tab, a <, or
    // half of a surrogate pair, which isn't sent to clients intact.
    private const char IconIdBase = '\uE000';

    public static void AppendIcon(StringBuilder appendTo, uint appearanceId) {
        appendTo.Append(Icon);
        for (var shift = 24; shift >= 0; shift -= 8)
            appendTo.Append((char)(IconIdBase + ((appearanceId >> shift) & 0xFF)));
    }

    /// <param name="index">Where the marker would be</param>
    /// <returns>Whether there's a whole icon there, which takes up 1 + <see cref="IconIdLength"/> characters</returns>
    public static bool TryReadIcon(string text, int index, out uint appearanceId) {
        appearanceId = 0;
        if (text[index] != Icon || index + IconIdLength >= text.Length)
            return false;

        for (var i = 1; i <= IconIdLength; i++) {
            var value = text[index + i] - IconIdBase;
            if (value is < 0 or > 0xFF)
                return false;

            appearanceId = (appearanceId << 8) | (uint)value;
        }

        return true;
    }
}
