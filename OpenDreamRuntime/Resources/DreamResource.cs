using System.IO;
// ReSharper disable once RedundantUsingDirective
using System.Runtime.CompilerServices;
using System.Text;
using OpenDreamShared.Dream;
namespace OpenDreamRuntime.Resources;

[Virtual]
public class DreamResource(int id, string? filePath, string? resourcePath) {
    public readonly string? ResourcePath = resourcePath;
    public readonly int Id = id;

    /// <summary>
    /// Whether a player uploaded it. <see cref="ResourcePath"/> is then only what they called it,
    /// and the server can have another file of that name.
    /// </summary>
    public bool IsUpload { get; internal set; }

    /// <summary>
    /// Whether it's a web page, going by its name as BYOND does
    /// </summary>
    public bool IsHtml => Path.GetExtension(ResourcePath)?.ToLowerInvariant() is ".html" or ".htm";

    /// <summary>
    /// Whether it's a sound that <c>client &lt;&lt; 'sound.ogg'</c> plays, going by its name as BYOND does
    /// </summary>
    public bool IsSound => Path.GetExtension(ResourcePath)?.ToLowerInvariant() is ".ogg" or ".wav";

    public byte[]? ResourceData {
        get {
            if (_resourceDataBacking == null && File.Exists(filePath)) {
                _resourceDataBacking = File.ReadAllBytes(filePath);

                #if TOOLS
                _tracyMemoryId?.ReleaseMemory();
                _tracyMemoryId = Profiler.BeginMemoryZone((ulong)(Unsafe.SizeOf<DreamResource>() + (_resourceDataBacking?.Length ?? 0)), "resource");
                #endif
            }

            return _resourceDataBacking;
        }
        protected set {
            #if TOOLS
            _tracyMemoryId?.ReleaseMemory();
            _tracyMemoryId = Profiler.BeginMemoryZone((ulong)(Unsafe.SizeOf<DreamResource>() + (value?.Length ?? 0)), "resource");
            #endif

            _resourceDataBacking = value;
        }
    }

    private byte[]? _resourceDataBacking;

    /// <summary>
    /// What a client gets when it loads this resource. Usually the file itself.
    /// </summary>
    public virtual byte[]? ClientData => ResourceData;

    #if TOOLS
    private ProfilerMemory? _tracyMemoryId;
    #endif

    public DreamResource(int id, byte[] data) : this(id, null, null) {
        ResourceData = data;
    }

    /// <summary>
    /// A resource holding this data, named after the file it was copied from but never reading it again
    /// </summary>
    public static DreamResource CopyOf(int id, byte[] data, string resourcePath) {
        return new DreamResource(id, null, resourcePath) {
            ResourceData = data
        };
    }

    /// <summary>
    /// Invalidates any caching this resource may have, causing it to be re-read from disk.
    /// Calling this alone will not update what clients are holding.
    /// </summary>
    public void ReloadFromDisk() {
        _resourceDataBacking = null;
    }

    public virtual string? ReadAsString() {
        if (ResourceData == null) return null;

        string resourceString = Encoding.UTF8.GetString(ResourceData);

        resourceString = resourceString.Replace("\r\n", "\n");
        return resourceString;
    }

    /// <summary>
    /// Reads what's in the file now, for file2text(). It may have been changed or deleted since it was loaded,
    /// which clients that still need the old data don't see.
    /// </summary>
    public string? ReadFileAsString() {
        if (filePath == null || IsUpload || GetType() != typeof(DreamResource))
            return ReadAsString();

        try {
            return File.Exists(filePath) ? File.ReadAllText(filePath, Encoding.UTF8).Replace("\r\n", "\n") : null;
        } catch (IOException) { // Something else is writing it
            return ReadAsString();
        }
    }

    public void Clear() {
        if (string.IsNullOrEmpty(filePath))
            return;

        CreateDirectory();
        File.WriteAllText(filePath, string.Empty);
    }

    public virtual void Output(DreamValue value) {
        if (ResourcePath == null || IsUpload)
            throw new Exception("Cannot write to resource without a path");

        string? text;
        if (value.IsNull) {
            text = string.Empty;
        } else if (!value.TryGetValueAsString(out text)) {
            // Like BYOND, numbers and other values are written as their text form
            text = value.Stringify();
        }

        // Text ending with \... leaves its line open
        var lineEnd = text.EndsWith(StringFormatDecoder.NoNewline) ? string.Empty : "\r\n";

        // Prune any remaining formatting
        text = StringFormatDecoder.RemoveFormatting(text);

        CreateDirectory();
        File.AppendAllText(ResourcePath, text + lineEnd);
        _resourceDataBacking = null;
    }

    private void CreateDirectory() {
        if (filePath == null)
            return;

        string? directory = Path.GetDirectoryName(filePath);
        if (string.IsNullOrEmpty(directory))
            return;

        Directory.CreateDirectory(directory);
    }

    public override string ToString() {
        return $"'{ResourcePath}'";
    }
}
