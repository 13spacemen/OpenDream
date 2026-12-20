using System.IO;
using System.Net;
using System.Text;
using System.Web;
using Robust.Client.WebView;
using Robust.Shared.Asynchronous;

namespace OpenDreamClient.States;

/// <summary>
/// Works out from whether a server answers when it has restarted. The server that's going down still answers for a while.
/// </summary>
/// <param name="startedAt">When the server was first asked</param>
/// <param name="timeToGoAway">How long the server can go on answering before it's taken not to be restarting</param>
internal sealed class ServerReturn(TimeSpan startedAt, TimeSpan timeToGoAway) {
    /// <summary>How long to wait for a server that doesn't come back</summary>
    internal static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(3);

    /// <summary>
    /// How long to wait if the server has never answered. It may be down, but the browser may also not work, or not be
    /// allowed to ask a server on the player's own network.
    /// </summary>
    internal static readonly TimeSpan BlindWait = TimeSpan.FromMinutes(1);

    private bool _everAnswered;
    private int _missedInARow;
    private bool _wentAway;
    private bool _isBack;

    public void Report(bool answered) {
        _everAnswered |= answered;
        _missedInARow = answered ? 0 : _missedInARow + 1;
        _wentAway |= _missedInARow >= 2; // One can get lost
        _isBack = answered && _wentAway;
    }

    /// <returns>Whether to stop waiting, as the server is back or isn't going to be</returns>
    public bool IsOver(TimeSpan now) {
        var waited = now - startedAt;
        if (_isBack || waited >= TimeLimit)
            return true;
        if (!_everAnswered)
            return waited >= BlindWait;

        return !_wentAway && _missedInARow == 0 && waited >= timeToGoAway;
    }
}

/// <summary>
/// Asks a server's status page whether it's up, every second, and only that: /status is what the launcher reads for its
/// server list. It opens once the world has started, unlike the game's own port, and that one blocks addresses that
/// connect too often. The sandbox has no HTTP client, so a page in a browser that isn't on screen does it.
/// </summary>
internal sealed class ServerProbe {
    private const string Origin = "http://127.0.0.1";

    private readonly WebViewControl _webView = new();
    private readonly ITaskManager _taskManager;
    private readonly Action<bool> _report;
    private readonly byte[] _page;

    /// <param name="statusUrl">From <see cref="GetStatusUrl"/></param>
    /// <param name="taskManager">To report on the main thread</param>
    /// <param name="report">Told each time whether the server answered</param>
    public ServerProbe(string statusUrl, ITaskManager taskManager, Action<bool> report) {
        _taskManager = taskManager;
        _report = report;
        _page = Encoding.UTF8.GetBytes(GetPage(statusUrl));

        _webView.AddResourceRequestHandler(HandleRequest);
        _webView.Url = $"{Origin}/opendream-server-probe";
        _webView.AlwaysActive = true; // Opens the browser without the control being on screen
    }

    public void Stop() {
        _webView.Url = "about:blank";
        _webView.AlwaysActive = false;
    }

    /// <returns>The status page of the server at an ss14:// or ss14s:// address, or null if it isn't one</returns>
    internal static string? GetStatusUrl(string address) {
        var uri = new Uri(address);
        if (uri.Scheme is not ("ss14" or "ss14s"))
            return null;

        var (scheme, defaultPort) = uri.Scheme == "ss14s" ? ("https", 443) : ("http", 1212);
        return $"{scheme}://{uri.Host}:{(uri.Port > 0 ? uri.Port : defaultPort)}{uri.AbsolutePath.TrimEnd('/')}/status";
    }

    internal static string GetPage(string statusUrl) {
        return "<!DOCTYPE html><script>" +
               "function report(result) { fetch('/' + result).catch(function () {}); setTimeout(ask, 1000); }" +
               "function ask() {" +
                   $"fetch('{HttpUtility.JavaScriptStringEncode(statusUrl)}', {{ mode: 'cors', cache: 'no-store'," +
                       "credentials: 'omit', referrerPolicy: 'no-referrer', signal: AbortSignal.timeout(4000) })" +
                   ".then(function () { report('answered'); }, function () { report('missed'); });" +
               "}" +
               "ask();</script>";
    }

    private void HandleRequest(IRequestHandlerContext context) {
        // An exception in here would crash RT, and this isn't on the main thread
        if (!context.Url.StartsWith($"{Origin}/", StringComparison.Ordinal))
            return; // The server's status page

        var path = context.Url[Origin.Length..];
        if (path is "/answered" or "/missed")
            _taskManager.RunOnMainThread(() => _report(path == "/answered"));

        var isPage = path == "/opendream-server-probe";
        context.DoRespondStream(isPage ? new MemoryStream(_page) : Stream.Null, isPage ? "text/html" : "text/plain");
    }
}
