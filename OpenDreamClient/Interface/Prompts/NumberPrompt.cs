using System.Globalization;
using OpenDreamShared.Dream;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

internal sealed class NumberPrompt : InputWindow {
    private readonly LineEdit _numberInput;

    public NumberPrompt(string title, string message, string defaultValue, bool canCancel,
        Action<DreamValueType, object?>? onClose) : base(title, message, canCancel, onClose) {
        _numberInput = new() {
            Text = defaultValue,
            VerticalAlignment = VAlignment.Top,
            IsValid = IsValidWhileTyping
        };

        SelectAll(_numberInput);

        _numberInput.OnTextEntered += NumberInput_TextEntered;
        SetPromptControl(_numberInput);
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
