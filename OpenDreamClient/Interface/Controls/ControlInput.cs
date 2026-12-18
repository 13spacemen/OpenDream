using System.Diagnostics.CodeAnalysis;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface.Controls;

internal sealed class ControlInput(ControlDescriptor controlDescriptor, ControlWindow window) : InterfaceControl(controlDescriptor, window) {
    private LineEdit _textBox = default!;

    /// <summary>
    /// Takes the place of <see cref="_textBox"/> if this is a multi-line input. It never runs a command, as Enter starts a new line.
    /// </summary>
    private TextEdit? _multiLineBox;

    private ControlDescriptorInput InputDescriptor => (ControlDescriptorInput)ControlDescriptor;

    protected override Control CreateUIElement() {
        if (InputDescriptor.MultiLine.Value) { // Can't be changed afterwards
            _multiLineBox = new TextEdit { TextRope = new Rope.Leaf(InputDescriptor.Text.Value) };

            return new PanelContainer { Children = { _multiLineBox } };
        }

        _textBox = new LineEdit();
        _textBox.OnTextEntered += TextBox_OnSubmit;

        return _textBox;
    }

    private void TextBox_OnSubmit(LineEdit.LineEditEventArgs lineEditEventArgs) {
        if (InputDescriptor.NoCommand.Value)
            return;

        ResetText();

        var command = InputDescriptor.Command.Value;
        if (command.StartsWith('!')) {
            InterfaceManager.RunCommand(lineEditEventArgs.Text);
        } else {
            InterfaceManager.RunCommand(command + lineEditEventArgs.Text);
        }
    }

    protected override void UpdateElementDescriptor() {
        base.UpdateElementDescriptor();

        if (_multiLineBox != null) {
            UpdateMultiLineStyle();
            return;
        }

        ResetText();
    }

    public override bool TryGetProperty(string property, [NotNullWhen(true)] out IDMFProperty? value) {
        switch (property) {
            case "text":
                value = new DMFPropertyString(_multiLineBox != null ? Rope.Collapse(_multiLineBox.TextRope) : _textBox.Text);
                return true;
            default:
                return base.TryGetProperty(property, out value);
        }
    }

    public override void SetProperty(string property, string value, bool manualWinset = false) {
        switch (property) {
            case "focus":
                var focusValue = new DMFPropertyBool(value);
                if (focusValue.Value)
                    ((Control?)_multiLineBox ?? _textBox).GrabKeyboardFocus();
                break;
            case "text" when _multiLineBox != null:
                _multiLineBox.TextRope = new Rope.Leaf(value);
                _multiLineBox.CursorPosition = new TextEdit.CursorPos(value.Length, TextEdit.LineBreakBias.Top);
                break;
            case "text":
                _textBox.Text = value;
                break;
            default:
                base.SetProperty(property, value, manualWinset);
                break;
        }
    }

    private void UpdateMultiLineStyle() {
        var backgroundColor = ControlDescriptor.BackgroundColor.Value;
        if (backgroundColor == Color.Transparent)
            backgroundColor = Color.White;

        var textColor = ControlDescriptor.TextColor.Value;
        if (textColor == Color.Transparent)
            textColor = DreamStylesheet.ContrastingTextColor(backgroundColor);

        ((PanelContainer)UIElement).PanelOverride = DreamStylesheet.MakeLineEditStyleBox(backgroundColor);
        _multiLineBox!.Stylesheet = DreamStylesheet.Extend(DreamStylesheet.MakeThemedInputRule<TextEdit>(textColor));
        _multiLineBox.AddStyleClass(DreamStylesheet.StyleClassThemedInput);
    }

    private void ResetText() {
        var command = InputDescriptor.Command.Value;

        if (command.StartsWith('!')) {
            _textBox.Text = command[1..];
        } else {
            _textBox.Clear();
        }
    }
}
