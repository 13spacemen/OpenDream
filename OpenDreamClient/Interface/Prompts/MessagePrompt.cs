using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamShared.Dream;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface.Prompts;

internal sealed class MessagePrompt : InputWindow {
    private readonly TextEdit _textEdit;

    public MessagePrompt(string title, string message, string defaultValue, bool canCancel,
        Action<DreamValueType, object?>? onClose) : base(title, message, canCancel, onClose, 402, 6) {
        _textEdit = new TextEdit {
            TextRope = new Rope.Leaf(defaultValue),
            MinHeight = 242,
            Margin = new Thickness(1, 1, 0, 0),

            // Select all the text by default
            CursorPosition = new TextEdit.CursorPos(defaultValue.Length, TextEdit.LineBreakBias.Bottom),
            SelectionStart = new TextEdit.CursorPos(0, TextEdit.LineBreakBias.Bottom)
        };

        SetPromptControl(new PanelContainer {
            PanelOverride = new StyleBoxBevel(StyleBoxBevel.Shape.Sunken, Color.White),
            Children = {
                _textEdit,
                new SelectedText(() => _textEdit.SelectionLength == _textEdit.TextLength ? Rope.Collapse(_textEdit.TextRope) : string.Empty) {
                    Margin = new Thickness(1, 1, 0, 0)
                }
            }
        }, grabKeyboard: false, margin: new Thickness(11, 5, 10, 0));
        FocusOnOpen(_textEdit);
    }

    protected override void FrameUpdate(FrameEventArgs args) {
        base.FrameUpdate(args);

        // As in BYOND, there's only a scroll bar if there's something to scroll
        foreach (var child in _textEdit.Children) {
            if (child is VScrollBar scrollBar)
                scrollBar.Visible = scrollBar.MaxValue > scrollBar.Page;
        }
    }

    protected override void OkButtonClicked() {
        FinishPrompt(DreamValueType.Message, ControlInput.GetMultiLineText(_textEdit));
    }
}
