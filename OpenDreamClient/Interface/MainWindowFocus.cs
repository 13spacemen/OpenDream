using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface;

/// <summary>
/// Gives the focus to the main window when another of the game's windows closes, as in BYOND.
/// </summary>
/// <remarks>
/// When the window in front closes, Windows goes back to the one that had the focus before it, but remembers only one.
/// Once a prompt over a popup has closed, or the player has been in another program, it has none to go back to when the
/// popup closes. It then brings the last other program to the front, which can cover the whole game.
/// <br/>
/// The engine can't bring a window to the front. But a window without a title bar has the WS_POPUP style, and when one of
/// those is hidden, Windows goes to the window that owns it. So a tiny one of the main window's takes the focus for the
/// moment that the other window closes.
/// </remarks>
internal sealed partial class MainWindowFocus {
    [Dependency] private IClyde _clyde = default!;

    /// <summary>Whether this is needed. Elsewhere the window manager picks the next window, by other rules.</summary>
    internal bool IsWindows = Environment.NewLine == "\r\n"; // The sandbox allows no better way to tell

    private OSWindow? _steppingWindow;

    /// <summary>
    /// Gives the main window the focus when the player or the game closes this window while it has the focus
    /// </summary>
    public void ReturnAfterClosing(OSWindow window) {
        Prepare();
        window.Closing += args => {
            if (!args.Cancel)
                TakeFrom(window.ClydeWindow);
        };
        window.Closed += GiveToMain;
    }

    /// <summary>
    /// Hides a window, and gives the main window the focus if the hidden one had it
    /// </summary>
    public void Hide(IClydeWindow window) {
        TakeFrom(window);
        window.IsVisible = false;
        GiveToMain();
    }

    /// <summary>
    /// Creates the window this needs. Best done along with another window, as it takes a moment.
    /// </summary>
    public void Prepare() {
        if (!IsWindows || _steppingWindow is { ClydeWindow: not null })
            return;

        // An OSWindow, though there's nothing in it: the engine has errors every frame for a window it never draws to
        _steppingWindow = new OSWindow {
            SetWidth = 2, // So it's still a pixel at half UI scale
            SetHeight = 2,
            Owner = _clyde.MainWindow,
            StartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyles = OSWindowStyles.NoTitleBar
        };
        _steppingWindow.Create();
    }

    private void TakeFrom(IClydeWindow? window) {
        // Not if the player is in another program: that one has to stay in front
        if (window is { IsVisible: true, IsFocused: true } && _steppingWindow?.ClydeWindow is { } steppingWindow)
            steppingWindow.IsVisible = true;
    }

    private void GiveToMain() {
        if (_steppingWindow?.ClydeWindow is { IsVisible: true } steppingWindow)
            steppingWindow.IsVisible = false;
    }
}
