using OpenDreamShared.Dream;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

internal sealed class TextPrompt : InputWindow {
    private readonly LineEdit _textEdit;

    public TextPrompt(string title, string message, string defaultValue, bool canCancel,
        Action<DreamValueType, object?>? onClose) : base(title, message, canCancel, onClose) {
        _textEdit = new LineEdit {
            Text = defaultValue,
            StyleClasses = { DreamStylesheet.StyleClassPromptEdit },
            VerticalAlignment = VAlignment.Top,
            SetHeight = 23
        };

        SelectAll(_textEdit);
        _textEdit.OnTextEntered += TextEdit_TextEntered;
        SetPromptControl(new Control {
            Children = {
                _textEdit,
                new SelectedText(() => _textEdit.SelectionLength == _textEdit.Text.Length ? _textEdit.Text : string.Empty) { Margin = new Thickness(3) }
            }
        }, grabKeyboard: false);
        FocusOnOpen(_textEdit);
    }

    protected override void OkButtonClicked() {
        FinishPrompt(DreamValueType.Text, _textEdit.Text);
    }

    private void TextEdit_TextEntered(LineEdit.LineEditEventArgs e) {
        ButtonClicked(DefaultButton);
    }
}
