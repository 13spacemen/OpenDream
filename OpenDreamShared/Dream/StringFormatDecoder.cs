using System.Text;

namespace OpenDreamShared.Dream;

public static class StringFormatDecoder {
    /// <summary>
    /// Refer to DMCompiler.Bytecode.StringFormatEncoder for documentation (can't cref cross-project)
    /// </summary>
    private static readonly ushort FormatPrefix = 0xFF00;

    /// <summary>
    /// What <c>\...</c> is in a string. Output that ends with it doesn't end its line. The only marker that clients get, besides icons.
    /// </summary>
    public const char NoNewline = '\uFF21';

    /// <param name="keepIcons">Whether to keep each <c>\icon[]</c>, for text that's shown where they're drawn</param>
    /// <returns>A new version of the string, with all formatting characters removed.</returns>
    public static string RemoveFormatting(string input, bool keepIcons = false) {
        // Not shared, as this is called from more than one thread
        var unformatted = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++) {
            var c = input[i];
            if (StringFormatting.TryReadIcon(input, i, out _)) {
                if (keepIcons)
                    unformatted.Append(input, i, 1 + StringFormatting.IconIdLength);

                i += StringFormatting.IconIdLength;
                continue;
            }

            ushort bytes = c;
            if((bytes & FormatPrefix) != FormatPrefix)
                unformatted.Append(c);
        }

        return unformatted.ToString();
    }
}
