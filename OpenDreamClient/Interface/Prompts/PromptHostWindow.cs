using System.ComponentModel;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

/// <summary>
/// The window a prompt is shown in. It's hidden when the prompt closes, and the next prompt is shown in it:
/// RobustToolbox never frees the graphics context of a window it destroys, which is several megabytes each time.
/// </summary>
internal sealed class PromptHostWindow : OSWindow {
    private readonly IClydeWindow _owner;
    private readonly Vector2i _ownerSize;
    private readonly Vector2 _ownerScale;

    private PromptWindow? _prompt;
    private bool _discarding;

    public PromptHostWindow(IClydeWindow owner) {
        Owner = _owner = owner;
        _ownerSize = owner.Size;
        _ownerScale = owner.ContentScale;

        SizeToContent = WindowSizeToContent.WidthAndHeight;
        StartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyles = OSWindowStyles.NoTitleOptions;
        Closing += OnClosing;
        Closed += RemovePrompt;
    }

    /// <summary>
    /// Whether there's no prompt in this window
    /// </summary>
    public bool IsFree => _prompt == null;

    /// <summary>
    /// Whether another prompt shouldn't be shown in this window
    /// </summary>
    public bool IsOutdated =>
        ClydeWindow is not { } window ||
        // A window can't be moved, so one centered on the main window before that was maximized may now be far from it
        _owner.Size != _ownerSize || _owner.ContentScale != _ownerScale ||
        // A size that changed while the window was hidden never reached what's drawn in it
        window.Size != window.RenderTarget.Size;

    public void ShowPrompt(PromptWindow prompt) {
        _prompt = prompt;
        prompt.Host = this;
        Title = prompt.Title;

        if (ClydeWindow is { } window) {
            // As OSWindow does it for a new window: measured on its own, then scaled
            prompt.Measure(Vector2Helpers.Infinity);
            var size = (Vector2i)prompt.DesiredSize;

            AddChild(prompt);
            window.Size = new Vector2i((int)(size.X * UIScale), (int)(size.Y * UIScale));
        } else {
            AddChild(prompt);
        }

        Show();
    }

    public void HidePrompt() {
        if (ClydeWindow is { } window)
            window.IsVisible = false;

        RemovePrompt();
    }

    /// <summary>
    /// Destroys the window
    /// </summary>
    public void Discard() {
        _discarding = true;
        Close();
    }

    protected override void Shown() {
        base.Shown();

        _prompt?.Shown();
    }

    private void RemovePrompt() {
        if (_prompt is not { } prompt)
            return;

        _prompt = null;
        prompt.Host = null;
        prompt.Orphan();
        prompt.OnClosed();
    }

    private void OnClosing(CancelEventArgs e) {
        // The player can't close a prompt without answering it
        e.Cancel = !_discarding;
    }
}
