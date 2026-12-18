using System.Diagnostics.CodeAnalysis;
using System.Linq;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Controls;

internal sealed class ControlInput(ControlDescriptor controlDescriptor, ControlWindow window) : InterfaceControl(controlDescriptor, window) {
    private LineEdit _textBox = default!;

    private ControlDescriptorInput InputDescriptor => (ControlDescriptorInput)ControlDescriptor;

    protected override Control CreateUIElement() {
        _textBox = new InputLineEdit(InterfaceManager);
        _textBox.OnTextEntered += TextBox_OnSubmit;

        return _textBox;
    }

    private void TextBox_OnSubmit(LineEdit.LineEditEventArgs lineEditEventArgs) {
        if (InputDescriptor.NoCommand.Value)
            return;

        ResetText();

        var command = InputDescriptor.Command.Value;
        if (command.StartsWith('!')) {
            InterfaceManager.RunCommand(lineEditEventArgs.Text, typed: true);
        } else {
            InterfaceManager.RunCommand(command + lineEditEventArgs.Text, typed: command.Length == 0);
        }
    }

    protected override void UpdateElementDescriptor() {
        base.UpdateElementDescriptor();

        ResetText();
    }

    public override bool TryGetProperty(string property, [NotNullWhen(true)] out IDMFProperty? value) {
        switch (property) {
            case "text":
                value = new DMFPropertyString(_textBox.Text);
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
                    _textBox.GrabKeyboardFocus();
                break;
            case "text":
                _textBox.Text = value;
                break;
            default:
                base.SetProperty(property, value, manualWinset);
                break;
        }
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

/// <summary>
/// An INPUT control's text box. Macros keep working while it has the focus, unless they're on a key that types in it,
/// so a skin's Tab macro can switch from the command bar back to the map.
/// </summary>
internal sealed partial class InputLineEdit : LineEdit {
    [Dependency] private IInputManager _inputManager = default!;

    private readonly IDreamInterfaceManager _interfaceManager;

    public InputLineEdit(IDreamInterfaceManager interfaceManager) {
        IoCManager.InjectDependencies(this);
        _interfaceManager = interfaceManager;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args) {
        if (HasKeyboardFocus() && _interfaceManager.MacroSets.Values.FirstOrDefault(set => set.IsActive) is { } macroSet) {
            var macro = macroSet.Macros.Values.FirstOrDefault(macro => macro.Binding?.Function == args.Function);
            if (macro != null) {
                // Not marked as handled, as the key can have a +UP macro too
                if (macro.WorksWhileTyping)
                    _inputManager.ViewportKeyEvent(this, args);
                return;
            }

            // The macro goes before what the text box does with the key, such as moving the caret with the arrows
            if (_inputManager.GetKeyBindings(args.Function).Any(binding => _inputManager.IsKeyDown(binding.BaseKey) && macroSet.HasMacroWhileTyping(binding)))
                return;
        }

        base.KeyBindDown(args);
    }
}
