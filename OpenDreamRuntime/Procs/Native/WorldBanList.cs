using System.Collections.Specialized;
using System.Linq;
using System.Net;
using System.Web;

namespace OpenDreamRuntime.Procs.Native;

/// <summary>
/// The "ban" config set that SetConfig() writes and the default /world/IsBanned() checks.
/// BYOND keeps it in a file, for each world.hub; here it lasts until the server shuts down.
/// </summary>
/// <remarks>
/// Each ban is named after the key or IP address it's for, and its value is a list of parameters as made by list2params().
/// The "keys", "IP" and "computer_id" parameters are comma-separated lists of others the ban catches, and those in
/// "whitelist" aren't caught.
/// </remarks>
internal static class WorldBanList {
    private sealed class Ban(string value) {
        public string Value = value;

        /// <summary>When a ban with "time" in its type ends. Null for any other ban.</summary>
        public DateTime? Ends;
    }

    private static readonly Dictionary<string, Ban> Bans = new();

    /// <summary>
    /// The names of every ban
    /// </summary>
    public static string[] GetNames() {
        return Bans.Keys.Where(name => Get(name) != null).ToArray();
    }

    /// <summary>
    /// Gets a ban's parameters, or null if there's no such ban or its time is up
    /// </summary>
    public static string? Get(string name) {
        if (!Bans.TryGetValue(name, out var ban))
            return null;
        if (ban.Ends == null)
            return ban.Value;

        var secondsLeft = (int)Math.Ceiling((ban.Ends.Value - DateTime.UtcNow).TotalSeconds);
        if (secondsLeft <= 0) {
            Bans.Remove(name);
            return null;
        }

        var parameters = Parse(ban.Value);
        parameters["time"] = secondsLeft.ToString();
        return parameters.ToString();
    }

    /// <summary>
    /// Adds or replaces a ban, or removes it if the value is null
    /// </summary>
    public static void Set(string name, string? value) {
        if (value == null) {
            Bans.Remove(name);
            return;
        }

        var ban = new Ban(value);
        var parameters = Parse(value);
        if (HasItem(parameters["type"], "time")) {
            double.TryParse(parameters["time"], out var seconds); // 0 without a time, so it's over already
            ban.Ends = DateTime.UtcNow.AddSeconds(seconds);
        }

        Bans[name] = ban;
    }

    /// <summary>
    /// Finds the ban that keeps a player out. Every sticky ban that catches them adds them to its lists,
    /// to catch them by their other details from now on.
    /// </summary>
    /// <param name="isConnecting">
    /// Whether the player is connecting, rather than DM code asking. Only then does a sticky ban
    /// on the player themselves add their address and computer_id, as in BYOND.
    /// </param>
    /// <returns>The ban's parameters, or null if the player isn't banned</returns>
    public static string? Find(string key, string address, string computerId, bool isConnecting = false) {
        string? ownBan = null, caughtBy = null;

        foreach (var name in GetNames()) {
            var parameters = Parse(Get(name)!);
            var isOwn = IsAddress(name) ? name == address : HasKey(name, key);
            var isWhitelisted = HasKey(parameters["whitelist"], key);
            var isCaught = !isWhitelisted &&
                           (HasKey(parameters["keys"], key) ||
                            HasItem(parameters["IP"], address) ||
                            HasItem(parameters["computer_id"], computerId));

            if (!isOwn && !isCaught)
                continue;

            if ((isCaught || isConnecting) && !isWhitelisted && HasItem(parameters["type"], "sticky")) {
                if (!HasKey(name, key) && !HasKey(parameters["keys"], key))
                    AddItem(parameters, "keys", key);
                if (!HasItem(parameters["IP"], address))
                    AddItem(parameters, "IP", address);
                if (!HasItem(parameters["computer_id"], computerId))
                    AddItem(parameters, "computer_id", computerId);

                Bans[name].Value = parameters.ToString()!;
            }

            if (isOwn)
                ownBan ??= Get(name);
            else
                caughtBy ??= Get(name);
        }

        return ownBan ?? caughtBy;
    }

    private static NameValueCollection Parse(string value) {
        return HttpUtility.ParseQueryString(value.Replace(';', '&'));
    }

    private static bool IsAddress(string name) {
        // A key that's a number, like 1337, also parses as an address
        return IPAddress.TryParse(name, out _) && name.AsSpan().ContainsAny('.', ':');
    }

    private static bool HasItem(string? list, string item) {
        return item != string.Empty && list != null && list.Split(',').Contains(item);
    }

    private static bool HasKey(string? list, string key) {
        var ckey = DreamProcNativeHelpers.Ckey(key);

        return ckey != string.Empty && list != null && list.Split(',').Any(item => DreamProcNativeHelpers.Ckey(item) == ckey);
    }

    private static void AddItem(NameValueCollection ban, string parameter, string item) {
        if (item == string.Empty)
            return;

        var list = ban[parameter];

        ban[parameter] = string.IsNullOrEmpty(list) ? item : $"{list},{item}";
    }
}
