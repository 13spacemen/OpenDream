using System;
using Robust.Shared.Serialization;

namespace OpenDreamShared.Dream;

/// <summary>
/// A file the player picked for a verb or an input(). It's only the name and size: the server asks for what's in it
/// with a <see cref="Network.Messages.MsgRequestUpload"/>, if it's allowed.
/// </summary>
[Serializable, NetSerializable]
public sealed class FileUpload(int id, string name, int length) {
    /// <summary>The types that the player picks a file for</summary>
    public const DreamValueType Types = DreamValueType.File | DreamValueType.Sound | DreamValueType.Icon;

    /// <summary>
    /// The largest file a server takes, in bytes. Games can allow less with client.AllowUpload().
    /// It's sent in one message, and the network library drops those over 16 MiB.
    /// </summary>
    public const int MaxLength = 15 * 1024 * 1024;

    /// <summary>The sounds that OpenDream can play</summary>
    public static readonly string[] SoundExtensions = ["ogg", "wav"];

    /// <summary>The images that OpenDream can use as icons</summary>
    public static readonly string[] IconExtensions = ["dmi", "png", "bmp", "gif", "jpg", "jpeg"];

    public int Id = id;
    public string Name = name;
    public int Length = length;

    /// <returns>The extensions of the files that can be picked, or null if it's any file</returns>
    public static string[]? GetExtensions(DreamValueType types) {
        if ((types & DreamValueType.File) != 0)
            return null;

        return (types & Types) switch {
            DreamValueType.Sound => SoundExtensions,
            DreamValueType.Icon => IconExtensions,
            _ => [..SoundExtensions, ..IconExtensions]
        };
    }

    /// <summary>
    /// Whether a file can be picked for one of these types, going by its name
    /// </summary>
    public static bool IsOfType(string name, DreamValueType types) {
        return GetExtensions(types) is not { } extensions ||
               Array.Exists(extensions, extension => name.EndsWith($".{extension}", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// A file's name without its path, and with a _ for every character that Windows doesn't allow in one. Other systems do,
    /// and games show the name in their chat, where &lt; and &gt; would be HTML.
    /// </summary>
    public static string GetSafeName(string path) {
        var name = path[(path.LastIndexOfAny(['/', '\\', ':']) + 1)..].ToCharArray();

        for (int i = 0; i < name.Length; i++) {
            if (char.IsControl(name[i]) || name[i] is '<' or '>' or '"' or '|' or '?' or '*')
                name[i] = '_';
        }

        return new(name);
    }

    public override string ToString() => Name;
}
