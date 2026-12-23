using OpenDreamClient.Interface.Controls.UI;
using System.Linq;
using OpenDreamShared.Dream;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace OpenDreamClient.Interface.Prompts;

internal sealed class ListPrompt : InputWindow {
    private readonly ItemList _itemList;

    public ListPrompt(string title, string message, string defaultValue, bool canCancel, string[] values,
        Action<DreamValueType, object?>? onClose) : base(title, message, canCancel, onClose, spaceAboveButtons: 8) {
        var scrollingList = new PromptItemList(values, this);
        _itemList = scrollingList.Items;

        MessageLabel.AddStyleClass(DreamStylesheet.StyleClassPromptList);
        _itemList.AddStyleClass(DreamStylesheet.StyleClassPromptList);

        // However many entries there are. If there's a horizontal scroll bar, which BYOND doesn't have, it's in there too.
        scrollingList.MinHeight = 154;
        _itemList.MinHeight = 72;
        MessageLabel.Margin = new Thickness(11, 10, 10, 0);

        var foundDefault = false;
        foreach (var item in _itemList) {
            // Clicking the selected item deselects it, but there's always one selected in BYOND
            item.OnDeselected += _ => {
                if (!_itemList.GetSelected().Any())
                    item.Selected = true;
            };

            if (item.Text == defaultValue) {
                item.Selected = true;
                foundDefault = true;
            }
        }

        if (!foundDefault) _itemList[0].Selected = true;
        SetPromptControl(new PanelContainer {
            PanelOverride = new StyleBoxBevel(StyleBoxBevel.Shape.Sunken, Color.White),
            Children = { scrollingList }
        }, grabKeyboard: false, margin: new Thickness(9, 5, 12, 0)); // The list takes it itself

        // Keys go to what's under the mouse, then up through its parents
        MouseFilter = MouseFilterMode.Pass;
        OnKeyBindDown += SubmitOnEnter;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize) {
        // The window's size is being decided. Once its width is known, the list knows if it needs a horizontal scroll bar.
        if (float.IsPositiveInfinity(availableSize.X))
            availableSize.X = Math.Max(MinWidth, base.MeasureOverride(availableSize).X);

        return base.MeasureOverride(availableSize);
    }

    protected override void OkButtonClicked() {;
        foreach (ItemList.Item item in _itemList) {
            if (!item.Selected)
                continue;

            FinishPrompt(DreamValueType.Num, (float)_itemList.IndexOf(item));
            return;
        }

        // Prompt is not finished if nothing was selected
    }

    private void SubmitOnEnter(GUIBoundKeyEventArgs e) {
        if (e.Function == EngineKeyFunctions.TextSubmit) {
            e.Handle();
            ButtonClicked(DefaultButton);
        }
    }
}
