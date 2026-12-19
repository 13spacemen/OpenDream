using System.Linq;
using OpenDreamShared.Dream;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;

namespace OpenDreamClient.Interface.Prompts;

internal sealed class ListPrompt : InputWindow {
    private readonly ItemList _itemList;

    public ListPrompt(string title, string message, string defaultValue, bool canCancel, string[] values,
        Action<DreamValueType, object?>? onClose) : base(title, message, canCancel, onClose) {
        var scrollingList = new PromptItemList(values);
        _itemList = scrollingList.Items;

        // The list's own height, or a message of several lines leaves no room for it in the window
        // really this should check for fontHeight not hacky const 24
        _itemList.MinHeight = Math.Clamp(24 * values.Length, 50, 200);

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
        SetPromptControl(scrollingList, grabKeyboard: false); // The list takes it itself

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
