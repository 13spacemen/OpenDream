using JetBrains.Annotations;
using OpenDreamClient.States.Connecting;
using OpenDreamClient.States.MainMenu;
using Robust.Client;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Network;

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
    [Dependency] private IClipboardManager _clipboardManager = default!;

    public void Initialize() {
        // Not done by the states themselves, as a refused connection switches from one to another
        _netManager.ConnectFailed += (_, args) => ShowConnectFailed(args.Reason);

        _client.RunLevelChanged += ((_, args) => {
            switch (args.NewLevel) {
                case ClientRunLevel.InGame:
                case ClientRunLevel.Connected:
                case ClientRunLevel.SinglePlayerGame:
                    _stateManager.RequestStateChange<InGameState>();
                    break;

                case ClientRunLevel.Initialize when args.OldLevel < ClientRunLevel.Connected:
                case ClientRunLevel.Initialize when args.OldLevel == ClientRunLevel.SinglePlayerGame: // A replay stopped
                    _stateManager.RequestStateChange<MainMenuState>();
                    break;

                // When we disconnect from the server:
                case ClientRunLevel.Error:
                case ClientRunLevel.Initialize when args.OldLevel >= ClientRunLevel.Connected:
                    // TODO: Reconnect without returning to the launcher
                    // The client currently believes its still connected at this point and will refuse
                    if (_gameController.LaunchState is {
                            FromLauncher: true,
                            Ss14Address: not null
                        }) {
                        _gameController.Redial(_gameController.LaunchState.Ss14Address, "Connection lost; attempting reconnect");

                        break;
                    }

                    _stateManager.RequestStateChange<MainMenuState>();
                    break;

                case ClientRunLevel.Connecting:
                    _stateManager.RequestStateChange<ConnectingState>();
                    break;
            }
        });
    }

    /// <summary>
    /// Opens a pop-up with the reason, which can be as long as the server's admins made it when it's for a ban.
    /// IUserInterfaceManager.Popup() doesn't wrap its text, so a long line would open it mostly off the screen.
    /// </summary>
    private void ShowConnectFailed(string reason) {
        var text = $"Failed to connect: {reason}";

        var label = new RichTextLabel { MaxWidth = 600 };
        label.SetMessage(text, Color.White);

        var copyButton = new Button { Text = "Copy", HorizontalAlignment = Control.HAlignment.Right };
        copyButton.OnPressed += _ => _clipboardManager.SetText(text);

        var window = new DefaultWindow { Title = "Alert!" };
        window.Contents.AddChild(new BoxContainer {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children = { label, copyButton }
        });
        window.OpenCentered();
    }
}
