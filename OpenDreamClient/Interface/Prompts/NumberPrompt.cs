using System.Globalization;
using OpenDreamShared.Dream;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

internal sealed class NumberPrompt : InputWindow {
    private readonly LineEdit _numberInput;

    public NumberPrompt(string title, string message, string defaultValue, bool canCancel,
        Action<DreamValueType, object?>? onClose) : base(title, message, canCancel, onClose) {
        _numberInput = new() {
            Text = defaultValue,
            StyleClasses = { DreamStylesheet.StyleClassPromptEdit },
            VerticalAlignment = VAlignment.Top,
            SetSize = new Vector2(59, 23),
            IsValid = IsValidWhileTyping
        };

        SelectAll(_numberInput);

        _numberInput.OnTextEntered += NumberInput_TextEntered;
        SetPromptControl(new BoxContainer {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            Children = {
                new Control {
                    Children = {
                        _numberInput,
                        new SelectedText(() => _numberInput.SelectionLength == _numberInput.Text.Length ? _numberInput.Text : string.Empty) { Margin = new Thickness(3) }
                    }
                },
                new Label {
                    Text = "as number",
                    Margin = new Thickness(10, 3, 0, 0),
                    VerticalAlignment = VAlignment.Top
                }
            }
        }, grabKeyboard: false);
        FocusOnOpen(_numberInput);
    }

    protected override void OkButtonClicked() {
        if (!TryParse(_numberInput.Text, out float num)) {
            // Stay open until there's a number, as BYOND does
            _numberInput.GrabKeyboardFocus();
            return;
        }

        FinishPrompt(DreamValueType.Num, num);
    }

    /// <summary>
    /// The text must be able to become a number, or typing over the old one isn't possible
    /// </summary>
    private static bool IsValidWhileTyping(string text) {
        return text is "" or "-" or "." or "-." || TryParse(text, out _);
    }

    private static bool TryParse(string text, out float num) {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out num);
    }

    private void NumberInput_TextEntered(LineEdit.LineEditEventArgs obj) {
        ButtonClicked(DefaultButton);
    }
}
