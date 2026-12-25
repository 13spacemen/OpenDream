using JetBrains.Annotations;
using OpenDreamClient.Interface;
using OpenDreamClient.States.Connecting;
using OpenDreamClient.States.MainMenu;
using Robust.Client;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace OpenDreamClient.States;

/// <summary>
///     Handles changing the UI state depending on connection status.
/// </summary>
[UsedImplicitly]
public sealed partial class DreamUserInterfaceStateManager {
    [Dependency] private IGameController _gameController = default!;
    [Dependency] private IStateManager _stateManager = default!;
    [Dependency] private IBaseClient _client = default!;
    [Dependency] private IClientNetManager _netManager = default!;
    [Dependency] private IDreamInterfaceManager _interfaceManager = default!;
    [Dependency] private IClipboardManager _clipboardManager = default!;

    /// <summary>The server <see cref="Reconnect"/> is getting back on, until it is</summary>
    private (string Ip, ushort Port)? _reconnectingTo;

    public void Initialize() {
        // Not done by the states themselves, as a refused connection switches from one to another
        _netManager.ConnectFailed += OnConnectFailed;

        _client.RunLevelChanged += ((_, args) => {
            switch (args.NewLevel) {
                case ClientRunLevel.InGame:
                case ClientRunLevel.Connected:
                case ClientRunLevel.SinglePlayerGame:
                    if (args.NewLevel == ClientRunLevel.Connected && _reconnectingTo == null)
                        RememberServer();
                    _reconnectingTo = null;
                    StopRejoin();
                    _stateManager.RequestStateChange<InGameState>();
                    break;

                case ClientRunLevel.Initialize when _reconnectingTo != null && args.OldLevel >= ClientRunLevel.Connected:
                    break; // Reconnect() joins the server again now

                case ClientRunLevel.Initialize when args.OldLevel < ClientRunLevel.Connected:
                case ClientRunLevel.Initialize when args.OldLevel == ClientRunLevel.SinglePlayerGame: // A replay stopped
                    _stateManager.RequestStateChange<MainMenuState>();
                    break;

                // When we disconnect from the server:
                case ClientRunLevel.Error:
                case ClientRunLevel.Initialize when args.OldLevel >= ClientRunLevel.Connected:
                    // TODO: Reconnect without returning to the launcher
                    // The client currently believes its still connected at this point and will refuse
                    if (TryStayAfterDisconnect())
                        break; // FrameUpdate() leaves once there's nothing to wait for

                    _stateManager.RequestStateChange<MainMenuState>();
                    break;

                case ClientRunLevel.Connecting:
                    StopRejoin();
                    _stateManager.RequestStateChange<ConnectingState>();
                    break;
            }
        });
    }

    /// <summary>
    /// Has the launcher start a new client on the server in place of this one, if a launcher that can do so started this one
    /// </summary>
    /// <param name="address">The server, or null for the one this client was started on</param>
    /// <param name="reason">Why, for the launcher and the log</param>
    private bool TryRedial(string? address = null, string reason = "Connection lost; attempting reconnect") {
        address ??= _gameController.LaunchState.Ss14Address;
        if (!_gameController.LaunchState.FromLauncher || address == null)
            return false;

        try {
            _gameController.Redial(address, reason);
            return true;
        } catch (Exception e) { // The launcher is too old, or failed to
            Logger.GetSawmill("opendream").Error($"Failed to redial: {e}");
            return false;
        }
    }

    /// <summary>
    /// Leaves the server and joins it again, for BYOND's .reconnect command.
    /// The client stays open, and the login a launcher gave it still holds for another connection.
    /// </summary>
    public void Reconnect() {
        // The command can come from a message the server sent or from the menu that's about to be removed, so let that finish
        Timer.Spawn(0, () => {
            if (_rejoin != null) {
                FinishRejoin();
                return;
            }

            if (_netManager.ServerChannel is not { IsConnected: true } server)
                return; // In a replay, or already reconnecting

            var ip = server.RemoteEndPoint.Address.ToString();
            var port = (ushort) server.RemoteEndPoint.Port;
            _reconnectingTo = (ip, port);
            _client.DisconnectFromServer("Reconnecting");
            _interfaceManager.ClearInterface();
            _client.ConnectToServer(ip, port);
        });
    }

    private void OnConnectFailed(object? sender, NetConnectFailArgs args) {
        _enteredAddress = null;
        if (_reconnectingTo is not var (ip, port)) {
            ShowConnectFailed($"Failed to connect: {args.Reason}");
            return;
        }

        // The main menu is behind this, but it doesn't know the address
        _reconnectingTo = null;
        ShowConnectFailed($"Failed to reconnect: {args.Reason}", () => {
            if (_client.RunLevel != ClientRunLevel.Initialize || TryRedial())
                return; // A server that restarted has a new key, which only the launcher can get for a login

            _reconnectingTo = (ip, port);
            _client.ConnectToServer(ip, port);
        });
    }

    /// <summary>
    /// Opens a pop-up with the reason, which can be as long as the server's admins made it when it's for a ban.
    /// IUserInterfaceManager.Popup() doesn't wrap its text, so a long line would open it mostly off the screen.
    /// </summary>
    /// <param name="text">What went wrong</param>
    /// <param name="tryAgain">What a "Try again" button does. Without it there is no such button.</param>
    private void ShowConnectFailed(string text, Action? tryAgain = null) {
        var label = new RichTextLabel { MaxWidth = 600 };
        label.SetMessage(text, Color.White);

        var copyButton = new Button { Text = "Copy" };
        copyButton.OnPressed += _ => _clipboardManager.SetText(text);

        var buttons = new BoxContainer {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalAlignment = Control.HAlignment.Right,
            Children = { copyButton }
        };

        var window = new DefaultWindow { Title = "Alert!" };
        if (tryAgain != null) {
            var tryAgainButton = new Button { Text = "Try again" };
            tryAgainButton.OnPressed += _ => {
                window.Close();
                tryAgain();
            };
            buttons.AddChild(tryAgainButton);
        }

        window.Contents.AddChild(new BoxContainer {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children = { label, buttons }
        });
        window.OpenCentered();
    }
}
