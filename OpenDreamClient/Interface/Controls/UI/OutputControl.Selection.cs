using System.Linq;
using System.Text;
using OpenDreamClient.Input;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Timing;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// Selecting text with the mouse, and copying it. BYOND's output is one of Windows' text boxes, so it's done the way they do:
/// a double-click selects a word and a triple-click a message, and dragging on from there selects more of them.
/// </summary>
public sealed partial class OutputControl {
    /// <summary>A place in the text: a message, and a position in it</summary>
    private readonly record struct TextPosition(OutputLabel Label, int Index);

    /// <summary>What a press of the mouse selects at a time</summary>
    private enum SelectionUnit { Letter, Word, Message }

    private static readonly TimeSpan TripleClickTime = TimeSpan.FromMilliseconds(500);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IInputManager _inputManager = default!;
    [Dependency] private IClipboardManager _clipboard = default!;

    /// <summary>Raised when the player presses a mouse button on it</summary>
    public event Action? Pressed;

    private readonly DoubleClickTracker _doubleClicks = new();
    private (TimeSpan Time, Vector2 Position)? _lastDoubleClick;

    // Both are in the same order as the text. Null if nothing is selected.
    private (TextPosition Start, TextPosition End)? _selection;

    /// <summary>What the mouse button went down on, while it's held. The selection always has it in it.</summary>
    private (TextPosition Start, TextPosition End)? _dragStart;

    private SelectionUnit _dragUnit;

    /// <summary>Whether everything is selected, with the end of the last message</summary>
    private bool _isAllSelected;

    private MenuPopup? _menu;

    public bool HasSelection => _selection is { } selection && (selection.Start != selection.End || _isAllSelected);

    private IEnumerable<OutputLabel> Labels => _messageContainer.Children.Cast<OutputLabel>();

    /// <summary>The selected text, without its colors, fonts and icons</summary>
    public string GetSelectedText() {
        if (_selection is not var (start, end))
            return string.Empty;

        var text = new StringBuilder();
        for (var i = start.Label.GetPositionInParent(); i <= end.Label.GetPositionInParent(); i++) {
            var label = (OutputLabel)_messageContainer.GetChild(i);
            if (label != start.Label)
                text.Append("\r\n");

            text.Append(label.GetText(label == start.Label ? start.Index : 0, label == end.Label ? end.Index : label.TextLength));
        }

        return text.ToString();
    }

    /// <summary>
    /// Copies the selected text, if there is any
    /// </summary>
    public void Copy() {
        var text = GetSelectedText();
        if (text.Length > 0)
            _clipboard.SetText(text);
    }

    public void SelectAll() {
        if (_messageContainer.ChildCount == 0)
            return;

        var last = (OutputLabel)_messageContainer.GetChild(_messageContainer.ChildCount - 1);
        SetSelection(new TextPosition((OutputLabel)_messageContainer.GetChild(0), 0), new TextPosition(last, last.TextLength), isAll: true);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args) {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick && args.Function != EngineKeyFunctions.UIRightClick)
            return;

        var pixel = args.PointerLocation.Position;
        if (!IsOverText(pixel))
            return;

        Pressed?.Invoke();
        args.Handle();

        if (args.Function == EngineKeyFunctions.UIRightClick) {
            OpenMenu(pixel);
            return;
        }

        var time = _timing.RealTime;
        if (_doubleClicks.Press(this, pixel, args.Function, time)) {
            _dragUnit = SelectionUnit.Word;
            _lastDoubleClick = (time, pixel);
        } else if (_lastDoubleClick is { } last && time - last.Time <= TripleClickTime && (last.Position - pixel).Length() <= 2) {
            _dragUnit = SelectionUnit.Message;
            _lastDoubleClick = null;
        } else {
            _dragUnit = SelectionUnit.Letter;
        }

        _dragStart = GetUnitAt(pixel);
        if (_dragStart is var (start, end))
            SetSelection(start, end);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args) {
        base.KeyBindUp(args);

        if (args.Function == EngineKeyFunctions.UIClick)
            _dragStart = null;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args) {
        base.MouseMove(args);
        DragTo(args.GlobalPixelPosition.Position);
    }

    private void DragTo(Vector2 pixel) {
        if (_dragStart is not var (dragStart, dragEnd) || GetUnitAt(pixel) is not var (start, end))
            return;

        SetSelection(Compare(start, dragStart) < 0 ? start : dragStart, Compare(end, dragEnd) > 0 ? end : dragEnd);
    }

    /// <summary>
    /// Scrolls while the mouse is dragged out of the top or bottom, and selects what that brings into view
    /// </summary>
    private void ScrollWhileDragging(float time) {
        if (_dragStart == null)
            return;

        var pixel = _inputManager.MouseScreenPosition.Position;
        var outside = Math.Min(0, pixel.Y - GlobalPixelPosition.Y) + Math.Max(0, pixel.Y - GlobalPixelPosition.Y - PixelHeight);
        if (outside == 0)
            return;

        _scrollToEndFrames = 0;
        _scrollContainer.SetScrollValue(_scrollContainer.GetScrollValue() + new Vector2(0, outside / UIScale * 10 * time));
        DragTo(pixel);
    }

    private bool IsOverText(Vector2 pixel) {
        return !_scrollBars.Any(bar => bar.Visible && ((UIBox2)bar.GlobalPixelRect).Contains(pixel));
    }

    private (TextPosition Start, TextPosition End)? GetUnitAt(Vector2 pixel) {
        OutputLabel? label = null;
        foreach (var candidate in Labels) {
            label = candidate;
            if (pixel.Y < candidate.GlobalPixelPosition.Y + candidate.PixelHeight)
                break;
        }

        if (label == null)
            return null;

        pixel -= label.GlobalPixelPosition;
        var (start, end) = _dragUnit switch {
            SelectionUnit.Word => label.GetWordAt(pixel),
            SelectionUnit.Message => (0, label.TextLength),
            _ => (label.GetPositionAt(pixel), label.GetPositionAt(pixel))
        };
        return (new TextPosition(label, start), new TextPosition(label, end));
    }

    private static int Compare(TextPosition a, TextPosition b) {
        return a.Label == b.Label ? a.Index.CompareTo(b.Index) : a.Label.GetPositionInParent().CompareTo(b.Label.GetPositionInParent());
    }

    private void SetSelection(TextPosition start, TextPosition end, bool isAll = false) {
        if (_selection == (start, end) && _isAllSelected == isAll)
            return;

        _selection = (start, end);
        _isAllSelected = isAll;

        var isInside = false;
        foreach (var label in Labels) {
            isInside |= label == start.Label;
            if (isInside)
                label.Select(label == start.Label ? start.Index : 0, label == end.Label ? end.Index : label.TextLength, label != end.Label || isAll);
            else
                label.Select(0, 0, false);

            isInside &= label != end.Label;
        }
    }

    private void ClearSelection() {
        _selection = null;
        _dragStart = null;
        _isAllSelected = false;
        foreach (var label in Labels)
            label.Select(0, 0, false);
    }

    private void OpenMenu(Vector2 pixel) {
        _menu?.Close();
        _menu = new MenuPopup(new MenuItem(string.Empty, Children: [
            new MenuItem("Copy", Pressed: Copy, IsEnabled: HasSelection),
            new MenuItem("Select All", Pressed: SelectAll),
            new MenuItem(string.Empty),
            new MenuItem("Log...", IsEnabled: false) // TODO: BYOND can write the text to a file
        ]), null);
        _menu.OpenAt(pixel / UIScale);
    }
}
