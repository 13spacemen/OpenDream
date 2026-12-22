using OpenDreamShared.Dream;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

[Virtual]
internal class InputWindow : PromptWindow {
    internal override bool CanCancel { get; }

    private Control? _focusControl;

    protected InputWindow(string title, string message, bool canCancel,
        Action<DreamValueType, object?>? onClose, float width = 302, float spaceAboveButtons = 12) :
        base(title, message, onClose, width - 21, new Thickness(11, 11, 10, 0), new Thickness(0, spaceAboveButtons, 0, 11)) {
        MinWidth = width;
        CreateButton("OK", true);
        if (canCancel) CreateButton(CancelButton, false);
        CanCancel = canCancel;
    }

    /// <summary>
    /// Adds a button that answers with no value, when Cancel does something else
    /// </summary>
    public void AddNoneButton() {
        CreateButton("None", false);
    }

    protected void SetPromptControl(Control promptControl, bool grabKeyboard = true, Thickness? margin = null) {
        InputControl.Margin = margin ?? new Thickness(11, 10, 10, 0);
        InputControl.RemoveAllChildren();
        InputControl.AddChild(promptControl);
        if (grabKeyboard) _focusControl = promptControl;
    }

    /// <summary>
    /// Has a control take the keyboard once the prompt is open, when it isn't the prompt's control but in it
    /// </summary>
    protected void FocusOnOpen(Control control) {
        _focusControl = control;
    }

    protected internal override void Shown() {
        base.Shown();

        _focusControl?.GrabKeyboardFocus();
    }

    protected override void ButtonClicked(string button) {
        if (button == "OK") OkButtonClicked();
        else if (button == "None") FinishPrompt(DreamValueType.Anything, null);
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
