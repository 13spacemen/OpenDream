using System.Linq;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamClient.Resources;
using OpenDreamClient.Resources.ResourceTypes;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Controls;

internal sealed partial class ControlButton(ControlDescriptor controlDescriptor, ControlWindow window) : InterfaceControl(controlDescriptor, window) {
    public const string StyleClassDMFButton = "DMFbutton";

    private Button _button;

    protected override Control CreateUIElement() {
        _button = new Button() {
            ClipText = true
        };

        _button.OnPressed += OnButtonClick;
        _button.OnButtonDown += _ => UpdateStyleBox(true);
        _button.OnButtonUp += _ => UpdateStyleBox(false);
        _button.Label.AddStyleClass(StyleClassDMFButton);

        return _button;
    }

    protected override void UpdateElementDescriptor() {
        base.UpdateElementDescriptor();

        ControlDescriptorButton controlDescriptor = (ControlDescriptorButton)ElementDescriptor;

        _button.Text = controlDescriptor.Text.Value;
        UpdateStyleBox(false);

        if (!string.IsNullOrEmpty(controlDescriptor.Image.Value)) {
            TextureRect image = new();
            var dreamResourceManager = IoCManager.Resolve<IDreamResourceManager>();
            dreamResourceManager.LookupResourceAsync(controlDescriptor.Image.AsRaw().Replace("\\","/"),
                (resourceId) => dreamResourceManager.LoadResourceAsync<DMIResource>(resourceId, dmi => {
                    image.Texture = dmi.Texture;
                }),
                () => _button.Text = "Bad Image Ref" //todo broken image texture
            );

            image.Stretch = TextureRect.StretchMode.KeepCentered;
            image.RectClipContent = true;
            _button.RemoveAllChildren();
            _button.AddChild(image);
        }
    }

    private void UpdateStyleBox(bool pressed) {
        var descriptor = (ControlDescriptorButton)ElementDescriptor;
        var background = descriptor.BackgroundColor.Value;

        _button.StyleBoxOverride = new StyleBoxBevel(
            pressed ? StyleBoxBevel.Shape.Pressed : descriptor.IsChecked.Value ? StyleBoxBevel.Shape.Checked : StyleBoxBevel.Shape.Raised,
            background != Color.Transparent ? background : DreamStylesheet.DefaultBackgroundColor);
    }

    public override void SetProperty(string property, string value, bool manualWinset = false) {
        base.SetProperty(property, value, manualWinset);
        if (property == "is-checked")
            SetChecked(((ControlDescriptorButton)ElementDescriptor).IsChecked.Value);
    }

    /// <summary>Only one button of a group can be down, so the others go up when this goes down</summary>
    private void SetChecked(bool isChecked) {
        var descriptor = (ControlDescriptorButton)ElementDescriptor;
        descriptor.IsChecked = new DMFPropertyBool(isChecked);
        UpdateStyleBox(false);

        var group = descriptor.Group.Value;
        if (!isChecked || string.IsNullOrEmpty(group) || Window == null)
            return;

        foreach (var other in Window.ChildControls.OfType<ControlButton>()) {
            if (other != this && other.ElementDescriptor is ControlDescriptorButton { IsChecked.Value: true } otherDescriptor && otherDescriptor.Group.Value == group)
                other.SetChecked(false);
        }
    }

    private void OnButtonClick(BaseButton.ButtonEventArgs args) {
        ControlDescriptorButton controlDescriptor = (ControlDescriptorButton)ElementDescriptor;

        if (controlDescriptor.ButtonType.Value == "pushbox") {
            // One in a group is only let up by another one of it
            SetChecked(!controlDescriptor.IsChecked.Value || !string.IsNullOrEmpty(controlDescriptor.Group.Value));
        }

        if (!string.IsNullOrEmpty(controlDescriptor.Command.Value)) {
            InterfaceManager.RunCommand(controlDescriptor.Command.AsRaw());
        }
    }
}
