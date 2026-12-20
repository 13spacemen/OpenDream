using System.Net;
using System.Net.Sockets;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.States.MainMenu;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Asynchronous;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace OpenDreamClient.States;

/// <summary>
/// In BYOND the interface stays on screen while a server restarts, and so does a page in it. vgstation13 counts on that: it
/// starts its credits, tells every client to link() to the server again and goes down. Here the launcher closes this client
/// to start the next one, and asks the server only once. So that waits for a page like that to finish, and for the server.
/// </summary>
public sealed partial class DreamUserInterfaceStateManager {
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ITaskManager _taskManager = default!;
    [Dependency] private IUserInterfaceManager _userInterfaceManager = default!;

    /// <summary>How long after a link() a page that was told to show itself just before it can take to do so</summary>
    private static readonly TimeSpan PageStartTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How long a page can keep the client from leaving. One that has been up for longer, such as a lobby screen,
    /// isn't going to finish.
    /// </summary>
    private static readonly TimeSpan PageTimeLimit = TimeSpan.FromMinutes(2);

    /// <summary>How long a server can go on answering after a link() to itself, as it has things to save first</summary>
    private static readonly TimeSpan TimeToGoAwayAfterLink = TimeSpan.FromSeconds(30);

    /// <summary>The same after it ended the connection. A server that isn't going away kicked the player.</summary>
    private static readonly TimeSpan TimeToGoAwayAfterDisconnect = TimeSpan.FromSeconds(10);

    /// <summary>Up to how much longer each client waits, as they all see the server come back at once</summary>
    private static readonly TimeSpan RejoinSpread = TimeSpan.FromSeconds(2);

    private sealed class PendingRejoin {
        public required string Reason;

        /// <summary>Until when to wait for a page that isn't on screen yet</summary>
        public TimeSpan WaitForPageUntil;

        public bool SawPage;

        /// <summary>Null if there's no launcher to rejoin with</summary>
        public ServerReturn? ServerReturn;

        public ServerProbe? Probe;
        public TimeSpan? LeaveAt;
    }

    /// <summary>Null when not about to leave the server, or done waiting to rejoin it</summary>
    private PendingRejoin? _rejoin;

    private RejoinOverlay? _rejoinOverlay;

    private bool CanRedial => _gameController.LaunchState is { FromLauncher: true, Ss14Address: not null };

    /// <summary>
    /// Goes to the server that a link() named. Only a client that the launcher started can.
    /// </summary>
    public void FollowServerLink(Uri link) {
        // A byond://host:port link connects to that server, like an ss14:// link
        var address = link.Scheme == "byond" ? $"ss14://{link.Authority}" : link.OriginalString;

        // A server links to itself when it's about to restart
        if (CanRedial && _netManager.ServerChannel is { } server &&
            IsSameServer(link, server.RemoteEndPoint, _gameController.LaunchState.Ss14Address!)) {
            if (_rejoin == null)
                StartRejoin("The server is restarting", TimeToGoAwayAfterLink, _gameTiming.RealTime + PageStartTime);
            return;
        }

        TryRedial(address, "link() used to connect to another server.");
    }

    /// <summary>
    /// Whether a link is to the server this client is on. Games often link to world.address, the server's address on its own
    /// network, which players can't reach. So a local address counts as this server if this server isn't on one for the player.
    /// </summary>
    /// <param name="link">The link</param>
    /// <param name="server">What the client is connected to</param>
    /// <param name="launchAddress">The address that the launcher used</param>
    internal static bool IsSameServer(Uri link, IPEndPoint server, string launchAddress) {
        var port = link.Port > 0 ? link.Port : 1212;
        if (port != server.Port)
            return false;
        if (new Uri(launchAddress).Host.Equals(link.Host, StringComparison.OrdinalIgnoreCase))
            return true;
        if (!IPAddress.TryParse(link.Host, out var linkAddress))
            return false;

        var serverAddress = server.Address.IsIPv4MappedToIPv6 ? server.Address.MapToIPv4() : server.Address;
        return linkAddress.Equals(serverAddress) || (IsLocalAddress(linkAddress) && !IsLocalAddress(serverAddress));
    }

    private static bool IsLocalAddress(IPAddress address) {
        if (IPAddress.IsLoopback(address))
            return true;
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal;

        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 ||
               (bytes[0] == 172 && bytes[1] is >= 16 and < 32) ||
               (bytes[0] == 192 && bytes[1] == 168) ||
               (bytes[0] == 169 && bytes[1] == 254);
    }

    /// <summary>
    /// Stays on the interface after the connection ended, if there's a server or a page to wait for
    /// </summary>
    private bool TryStayAfterDisconnect() {
        if (_rejoin != null)
            return true;
        if (!CanRedial && GetPageOverMap() == null)
            return false;

        StartRejoin("Connection lost", TimeToGoAwayAfterDisconnect, TimeSpan.Zero);
        return true;
    }

    private void StartRejoin(string reason, TimeSpan timeToGoAway, TimeSpan waitForPageUntil) {
        _rejoin = new PendingRejoin { Reason = reason, WaitForPageUntil = waitForPageUntil };
        if (CanRedial) {
            _rejoin.ServerReturn = new ServerReturn(_gameTiming.RealTime, timeToGoAway);

            try {
                if (ServerProbe.GetStatusUrl(_gameController.LaunchState.Ss14Address!) is { } statusUrl)
                    _rejoin.Probe = new ServerProbe(statusUrl, _taskManager, OnServerProbed);
            } catch (Exception e) { // It waits for a fixed time then
                Logger.GetSawmill("opendream").Error($"Failed to open a browser to ask the server's status: {e}");
            }
        }

        _rejoinOverlay = new RejoinOverlay(reason, CanRedial, FinishRejoin);
        _userInterfaceManager.StateRoot.AddChild(_rejoinOverlay);
    }

    internal void OnServerProbed(bool answered) {
        _rejoin?.ServerReturn?.Report(answered);
    }

    public void FrameUpdate() {
        if (_rejoin == null)
            return;

        var page = GetPageOverMap();
        _rejoin.SawPage |= page != null;
        _rejoinOverlay?.Update(page, _client.RunLevel == ClientRunLevel.Initialize);

        var now = _gameTiming.RealTime;
        var isPageDone = page == null && (_rejoin.SawPage || now >= _rejoin.WaitForPageUntil);
        if (!isPageDone || _rejoin.ServerReturn?.IsOver(now) == false) {
            _rejoin.LeaveAt = null;
            return;
        }

        _rejoin.LeaveAt ??= _rejoin.ServerReturn != null ? now + RejoinSpread * _random.NextDouble() : now;
        if (now >= _rejoin.LeaveAt)
            FinishRejoin();
    }

    /// <summary>
    /// The page that the game has put over the map in the last <see cref="PageTimeLimit"/>, if there is one
    /// </summary>
    private Control? GetPageOverMap() {
        if (_interfaceManager.DefaultMap is not { Window: { } window } map)
            return null;

        var mapCenter = map.UIElement.GlobalRect.Center;
        foreach (var control in window.ChildControls) {
            if (control is ControlBrowser { ShownAt: { } shownAt, UIElement: { VisibleInTree: true } page } &&
                _gameTiming.RealTime - shownAt < PageTimeLimit && page.GlobalRect.Contains(mapCenter))
                return page;
        }

        return null;
    }

    private void FinishRejoin() {
        if (_rejoin is not { } rejoin)
            return;

        StopRejoin();
        if (TryRedial(reason: rejoin.Reason) || _client.RunLevel != ClientRunLevel.Initialize)
            return; // If the launcher couldn't, a client that's still on the server stays there

        _interfaceManager.ClearInterface(); // Or the page would go on behind the main menu
        _stateManager.RequestStateChange<MainMenuState>();
    }

    private void StopRejoin() {
        var probe = _rejoin?.Probe;
        _rejoin = null;
        _rejoinOverlay?.Orphan();
        _rejoinOverlay = null;

        try {
            probe?.Stop();
        } catch (Exception e) { // Leaving matters more
            Logger.GetSawmill("opendream").Error($"Failed to close the browser that asks the server's status: {e}");
        }
    }

    /// <summary>
    /// Has a button to leave without waiting. Without a server it also keeps clicks from everything but the page,
    /// as the entity systems that the interface calls are gone then.
    /// </summary>
    private sealed class RejoinOverlay : Control {
        private Control? _page;

        public RejoinOverlay(string reason, bool canRejoin, Action leave) {
            LayoutContainer.SetAnchorPreset(this, LayoutContainer.LayoutPreset.Wide);

            var button = new Button { Text = canRejoin ? "Rejoin now" : "Main menu" };
            button.OnPressed += _ => leave();

            // In the bottom right corner, where vgstation13 has its chat rather than its map
            AddChild(new PanelContainer {
                HorizontalAlignment = HAlignment.Right,
                VerticalAlignment = VAlignment.Bottom,
                MouseFilter = MouseFilterMode.Stop,
                PanelOverride = new StyleBoxFlat(Color.Black) {
                    ContentMarginLeftOverride = 8,
                    ContentMarginRightOverride = 8,
                    ContentMarginTopOverride = 4,
                    ContentMarginBottomOverride = 4
                },
                Children = {
                    new BoxContainer {
                        Orientation = BoxContainer.LayoutOrientation.Horizontal,
                        SeparationOverride = 8,
                        Children = {
                            new Label { Text = reason, FontColorOverride = Color.White },
                            button
                        }
                    }
                }
            });
        }

        public void Update(Control? page, bool isDisconnected) {
            _page = page;
            MouseFilter = isDisconnected ? MouseFilterMode.Stop : MouseFilterMode.Ignore;
        }

        protected override bool HasPoint(Vector2 point) {
            return base.HasPoint(point) && _page?.GlobalRect.Contains(GlobalPosition + point) != true;
        }
    }
}
