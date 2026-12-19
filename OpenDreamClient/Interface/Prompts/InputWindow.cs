using OpenDreamShared.Dream;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

[Virtual]
internal class InputWindow : PromptWindow {
    private Control? _focusControl;

    protected InputWindow(string title, string message, bool canCancel,
        Action<DreamValueType, object?>? onClose) : base(title, message, onClose) {
        CreateButton("Ok", true);
        if (canCancel) CreateButton("Cancel", false);
    }

    protected void SetPromptControl(Control promptControl, bool grabKeyboard = true) {
        InputControl.RemoveAllChildren();
        InputControl.AddChild(promptControl);
        if (grabKeyboard) _focusControl = promptControl;
    }

    protected internal override void Shown() {
        base.Shown();

        _focusControl?.GrabKeyboardFocus();
    }

    protected override void ButtonClicked(string button) {
        if (button == "Ok") OkButtonClicked();
        else FinishPrompt(DreamValueType.Null, null);

        base.ButtonClicked(button);
    }

    protected virtual void OkButtonClicked() {
        throw new NotImplementedException();
    }

    /// <summary>
    /// Selects the default value, so that typing replaces it
    /// </summary>
    protected static void SelectAll(LineEdit lineEdit) {
        lineEdit.CursorPosition = lineEdit.Text.Length;
        lineEdit.SelectionStart = 0;
    }
}
