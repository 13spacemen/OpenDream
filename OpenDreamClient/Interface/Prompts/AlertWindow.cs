using JetBrains.Annotations;
using OpenDreamShared.Dream;
using Robust.Client.Input;
using Robust.Shared.Console;

namespace OpenDreamClient.Interface.Prompts;

internal sealed class AlertWindow : PromptWindow {
    private const float MaxMessageWidth = 390;

    public AlertWindow(string title, string message, string button1, string? button2, string? button3, Action<DreamValueType, object?>? onClose) :
        base(title, message, onClose, MaxMessageWidth, new Thickness(25, 10, 9, 0), new Thickness(0, 10)) {
        MessageLabel.HorizontalAlignment = HAlignment.Center;
        CreateButton(button1, true);
        if (!string.IsNullOrEmpty(button2)) CreateButton(button2, false);
        if (!string.IsNullOrEmpty(button3)) CreateButton(button3, false);
    }

    protected override float GetButtonOffset(int count) => 16 - 4 * count;

    protected override float GetMinButtonSpace(int count) => 34 + 4 * count;

    protected internal override void Shown() {
        base.Shown();

        if (ShowsFocus)
            MoveDefaultButton(0);
    }

    /// <summary>Its buttons have the keyboard, as there's nothing to type in</summary>
    internal override bool KeyPressed(KeyEventArgs args) {
        switch (args.Key) {
            case Keyboard.Key.Return or Keyboard.Key.NumpadEnter or Keyboard.Key.Space:
                ButtonClicked(DefaultButton);
                return true;
            case Keyboard.Key.Right or Keyboard.Key.Down:
            case Keyboard.Key.Tab when !args.Shift:
                MoveDefaultButton(1);
                return true;
            case Keyboard.Key.Left or Keyboard.Key.Up or Keyboard.Key.Tab:
                MoveDefaultButton(-1);
                return true;
            default:
                return false;
        }
    }

    protected override void ButtonClicked(string button) {
        FinishPrompt(DreamValueType.Text, button);

        base.ButtonClicked(button);
    }
}

[UsedImplicitly]
public sealed class AlertCommand : IConsoleCommand {
    public string Command => "alert";
    public string Description => "Opens a test alert";
    public string Help => "alert";

    public void Execute(IConsoleShell shell, string argStr, string[] args) {
        var mgr = (DreamInterfaceManager)IoCManager.Resolve<IDreamInterfaceManager>();
        mgr.OpenAlert("A", "B", "C", null, null, null);
    }
}
