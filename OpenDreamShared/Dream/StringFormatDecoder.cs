using System.Text;

namespace OpenDreamShared.Dream;

public static class StringFormatDecoder {
    /// <summary>
    /// Refer to DMCompiler.Bytecode.StringFormatEncoder for documentation (can't cref cross-project)
    /// </summary>
    private const ushort FormatPrefix = 0xFF00;

    /// <summary>
    /// What <c>\...</c> is in a string. Output that ends with it doesn't end its line. The only marker that clients get, besides icons.
    /// </summary>
    public const char NoNewline = '\uFF21';

    /// <param name="keepIcons">Whether to keep each <c>\icon[]</c>, for text that's shown where they're drawn</param>
    /// <remarks>Safe to call from any thread: the client and server call it on their own threads</remarks>
    /// <returns>The string with all formatting characters removed: the same string if it has none</returns>
    public static string RemoveFormatting(string input, bool keepIcons = false) {
        var start = 0;
        while (start < input.Length && !IsFormatting(input[start]))
            start++;

        if (start == input.Length)
            return input;

        var unformatted = new StringBuilder(input, 0, start, input.Length);
        for (var i = start; i < input.Length; i++) {
            var c = input[i];
            if (StringFormatting.TryReadIcon(input, i, out _)) {
                if (keepIcons)
                    unformatted.Append(input, i, 1 + StringFormatting.IconIdLength);

                i += StringFormatting.IconIdLength;
                continue;
            }

            if (!IsFormatting(c))
                unformatted.Append(c);
        }

        return unformatted.ToString();
    }

    private static bool IsFormatting(char c) => (c & FormatPrefix) == FormatPrefix;
}
