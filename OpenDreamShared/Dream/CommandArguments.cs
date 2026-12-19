using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OpenDreamShared.Dream;

/// <summary>
/// Reads the arguments of a verb out of a command, as in <c>say "hello</c>
/// </summary>
public static class CommandArguments {
    /// <param name="text">Everything after the verb's name and the space that follows it</param>
    /// <param name="verbArgs">The arguments that the verb takes</param>
    /// <param name="requireQuotes">Whether a text argument must start with a quote. BYOND lets the last one go without.</param>
    /// <param name="values">The arguments that were given. Can be fewer than the verb takes: the player is asked for the rest.
    /// Those at the end that can be null aren't asked for, and are null here.</param>
    /// <param name="invalid">What wasn't understood, when this returns false</param>
    public static bool TryParse(string text, VerbSystem.VerbArg[] verbArgs, bool requireQuotes, out List<object?> values, out string invalid) {
        values = new(verbArgs.Length);
        invalid = string.Empty;

        int pos = 0;
        for (int i = 0; i < verbArgs.Length; i++) {
            var types = verbArgs[i].Types;
            if ((types & DreamValueType.CommandText) != 0 && pos < text.Length) { // Takes all that is left as it is
                values.Add(text[pos..]);
                return true;
            }

            SkipSpaces(text, ref pos);
            if (pos == text.Length) {
                if (verbArgs.Skip(i).All(arg => (arg.Types & DreamValueType.Null) != 0))
                    values.AddRange(new object?[verbArgs.Length - i]);
                return true;
            }

            if ((types & (DreamValueType.Text | DreamValueType.Message)) != 0) {
                if (text[pos] == '"') {
                    values.Add(ReadQuoted(text, ref pos));
                } else if (i == verbArgs.Length - 1 && !requireQuotes) {
                    values.Add(Unescape(text[pos..]));
                    return true;
                } else {
                    break;
                }
            } else if ((types & DreamValueType.Num) != 0) {
                var word = text[pos..FindWordEnd(text, pos)];
                if (!float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    break;

                values.Add(number);
                pos += word.Length;
            } else if (verbArgs[i].List != VerbSystem.VerbArgList.None && text[pos] != '"') {
                values.Add(new VerbSystem.VerbArgChoice(ReadName(text, ref pos)));
            } else { // TODO: The other types
                break;
            }

            if (pos < text.Length) // The space before the next argument
                pos++;
        }

        SkipSpaces(text, ref pos);
        if (pos >= text.Length)
            return true;

        invalid = text[pos..FindWordEnd(text, pos)];
        return false;
    }

    /// <summary>
    /// Completes a command as a space is typed at its end, as BYOND does: the first part of a verb's name becomes all of it,
    /// and a text argument gets its opening quote. <c>sa</c> becomes <c>Say "</c>.
    /// </summary>
    /// <param name="command">What is typed so far, without the space</param>
    /// <param name="verbs">The verbs that can be run by command</param>
    /// <returns>The completed command, or null if only the space is to be added</returns>
    public static string? Complete(string command, IEnumerable<VerbSystem.VerbInfo> verbs) {
        int nameEnd = FindWordEnd(command, 0);
        bool isName = nameEnd == command.Length;
        if (nameEnd == 0)
            return null;

        var name = command[..nameEnd].ToLowerInvariant();
        var matches = verbs.Where(verb => verb.GetCommandName() == name).Take(1).ToArray();
        if (matches.Length == 0 && isName) // A hidden verb has to be written out
            matches = verbs.Where(verb => !verb.HiddenAttribute && verb.GetCommandName().StartsWith(name, StringComparison.Ordinal))
                .DistinctBy(verb => verb.GetCommandName()).ToArray();
        if (matches.Length != 1)
            return null;

        var completed = isName ? matches[0].Name.Replace(' ', '-') : command.TrimEnd(' ');

        // See which argument a quote would open. Inside of text it would close that instead.
        if (TryParse($"{command[nameEnd..]} \"", matches[0].Arguments, true, out var values, out _)) {
            var index = values.FindLastIndex(value => value != null);
            if (index != -1 && values[index] is "" && matches[0].Arguments[index].Types is DreamValueType.Text or DreamValueType.Message)
                return $"{completed} \"";
        }

        return isName ? $"{completed} " : null;
    }

    /// <summary>
    /// How to write a verb's command, as in <c>say "text"</c>
    /// </summary>
    public static string GetUsage(VerbSystem.VerbInfo verb) {
        return string.Join(' ', verb.Arguments.Select(arg => {
            var usage = "parameter";
            if ((arg.Types & DreamValueType.CommandText) != 0)
                usage = "command";
            else if ((arg.Types & (DreamValueType.Text | DreamValueType.Message)) != 0)
                usage = "\"text\"";
            else if ((arg.Types & DreamValueType.Num) != 0)
                usage = "number";
            else if ((arg.Types & DreamValueType.AllAtomTypes) != 0)
                usage = (arg.Types & DreamValueType.AllAtomTypes).ToString().ToLowerInvariant().Replace(", ", "|");

            return (arg.Types & DreamValueType.Null) != 0 ? $"[{usage}]" : usage;
        }).Prepend(verb.GetCommandName()));
    }

    /// <summary>
    /// Reads text from its opening quote to its closing one, or to the end if it's never closed.
    /// A quote only closes when a space or the end comes after it. Any other opens another pair inside the text.
    /// </summary>
    private static string ReadQuoted(string text, ref int pos) {
        int start = pos + 1;
        int depth = 1;
        for (pos = start; pos < text.Length; pos++) {
            if (text[pos] == '\\') {
                pos++;
            } else if (text[pos] == '"') {
                if (pos + 1 < text.Length && !IsSpace(text[pos + 1])) {
                    depth++;
                } else if (--depth == 0) {
                    return Unescape(text[start..pos++]);
                }
            }
        }

        pos = text.Length;
        return Unescape(text[start..]);
    }

    /// <summary>
    /// Reads a name from a verb's list, in which every space is written as <c>\ </c> or as a dash
    /// </summary>
    private static string ReadName(string text, ref int pos) {
        var name = new StringBuilder();
        for (; pos < text.Length && !IsSpace(text[pos]); pos++) {
            if (text[pos] == '\\' && pos + 1 < text.Length)
                pos++;
            name.Append(text[pos]);
        }

        return name.ToString();
    }

    private static string Unescape(string text) {
        if (!text.Contains('\\'))
            return text;

        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++) {
            char? escaped = (text[i] != '\\' || i + 1 == text.Length) ? null : text[i + 1] switch {
                'n' => '\n',
                't' => '\t',
                '"' or '\'' or '\\' or '[' => text[i + 1],
                _ => null
            };

            result.Append(escaped ?? text[i]);
            if (escaped != null)
                i++;
        }

        return result.ToString();
    }

    private static void SkipSpaces(string text, ref int pos) {
        while (pos < text.Length && IsSpace(text[pos]))
            pos++;
    }

    private static int FindWordEnd(string text, int pos) {
        while (pos < text.Length && !IsSpace(text[pos]))
            pos++;

        return pos;
    }

    private static bool IsSpace(char c) => c is ' ' or '\t';
}
