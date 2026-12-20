namespace OpenDreamShared.Dream;

public static class StringFormatDecoder {
    /// <summary>
    /// Refer to DMCompiler.Bytecode.StringFormatEncoder for documentation (can't cref cross-project)
    /// </summary>
    private const ushort FormatPrefix = 0xFF00;

    /// <remarks>Safe to call from any thread: the client and server call it on their own threads</remarks>
    /// <returns>The string with all formatting characters removed: the same string if it has none</returns>
    public static string RemoveFormatting(string input) {
        var kept = 0;
        foreach (char c in input) {
            if (!IsFormatting(c))
                kept++;
        }

        if (kept == input.Length)
            return input;

        var unformatted = new char[kept];
        var i = 0;
        foreach (char c in input) {
            if (!IsFormatting(c))
                unformatted[i++] = c;
        }

        return new string(unformatted);
    }

    private static bool IsFormatting(char c) => (c & FormatPrefix) == FormatPrefix;
}
