using System.Linq;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace OpenDreamClient.Interface.Controls.UI;

/// <summary>
/// Similar functionality to RobustToolbox's OutputPanel
/// Works with inline controls in the rich texts
/// </summary>
public sealed partial class OutputControl : Control {
    public StyleBox? StyleBoxOverride {
        get => _panelContainer.PanelOverride;
        set => _panelContainer.PanelOverride = value;
    }

    private readonly PanelContainer _panelContainer;
    private readonly ScrollContainer _scrollContainer;
    private readonly BoxContainer _messageContainer;
    private readonly VScrollBar[] _scrollBars;

    // Frames left to keep scrolling to the end, since the scroll range only grows once new lines are laid out
    private int _scrollToEndFrames;

    // As of the last frame. If it isn't at the end anymore but didn't scroll, the text below it got longer: a line was added,
    // or the text wraps differently as the window was resized or the scroll bar appeared.
    private bool _wasScrolledToEnd = true;
    private float _lastScroll;

    /// <summary>Whether the newest message ends with a heading or paragraph</summary>
    private bool _endsWithBlock;

    public OutputControl() {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Pass;

        _panelContainer = new PanelContainer {
            HorizontalExpand = true,
            VerticalExpand = true,
            Children = {
                (_scrollContainer = new ScrollContainer {
                    HorizontalExpand = true,
                    VerticalExpand = true,
                    HScrollEnabled = false,
                    DefaultCursorShape = CursorShape.IBeam,
                    Children = {
                        (_messageContainer = new BoxContainer {
                            Orientation = BoxContainer.LayoutOrientation.Vertical,
                            Margin = new Thickness(1, 0, 1, 0)
                        })
                    }
                })
            }
        };

        _scrollBars = _scrollContainer.Children.OfType<VScrollBar>().ToArray();
        foreach (var bar in _scrollBars)
            bar.AddStyleClass(DreamStylesheet.StyleClassOutput);

        AddChild(_panelContainer);
    }

    /// <param name="linkClicked">Called with the address of a link in it that's clicked, or null if it has none</param>
    /// <param name="background">The color behind its text, or null for none</param>
    /// <param name="endsWithBlock">Whether there's an empty line below it because it ends with a heading or paragraph</param>
    /// <remarks>Scrolls down to it, unless the player has scrolled up to read something</remarks>
    public void AddMessage(FormattedMessage message, Action<string>? linkClicked = null, Color? background = null, bool endsWithBlock = false) {
        if (IsScrolledToEnd)
            ScrollToEnd();

        var label = new OutputLabel(message, background, (StyleBoxOverride as StyleBoxFlat)?.BackgroundColor ?? Color.White) {
            StyleClasses = { DreamStylesheet.StyleClassOutput }
        };
        if (linkClicked != null)
            label.LinkClicked += linkClicked;

        if (_endsWithBlock && _messageContainer.ChildCount > 0)
            ((OutputLabel)_messageContainer.GetChild(_messageContainer.ChildCount - 1)).Next = label;

        _endsWithBlock = endsWithBlock;
        _messageContainer.AddChild(label);
    }

    /// <summary>
    /// Removes the newest messages
    /// </summary>
    public void RemoveLast(int count) {
        var stayAtEnd = IsScrolledToEnd;

        for (; count > 0 && _messageContainer.ChildCount > 0; count--) {
            var label = _messageContainer.GetChild(_messageContainer.ChildCount - 1);
            if (_selection?.End.Label == label || _dragStart?.End.Label == label)
                ClearSelection();

            _messageContainer.RemoveChild(label);
        }

        _endsWithBlock = false;
        if (_messageContainer.ChildCount > 0 && _messageContainer.GetChild(_messageContainer.ChildCount - 1) is OutputLabel { Next: not null } last) {
            last.Next = null;
            _endsWithBlock = true;
        }

        if (stayAtEnd)
            ScrollToEnd();
    }

    public void Clear() {
        ClearSelection();
        _messageContainer.RemoveAllChildren();
        _endsWithBlock = false;
    }

    /// <summary>
    /// Whether the newest line is in view
    /// </summary>
    public bool IsScrolledToEnd {
        get {
            var scrolled = _scrollContainer.GetScrollValue().Y;
            var end = _messageContainer.Height - _scrollContainer.Height;

            return _scrollToEndFrames > 0 || scrolled >= end - 4 || (_wasScrolledToEnd && scrolled == _lastScroll);
        }
    }

    /// <summary>
    /// Scrolls to the newest line
    /// </summary>
    public void ScrollToEnd() {
        _scrollToEndFrames = 2;
    }

    protected override void FrameUpdate(FrameEventArgs args) {
        base.FrameUpdate(args);

        if (_scrollToEndFrames == 0 && IsScrolledToEnd)
            ScrollToEnd();

        ScrollWhileDragging(args.DeltaSeconds);

        if (_scrollToEndFrames > 0) {
            _scrollToEndFrames--;
            _scrollContainer.SetScrollValue(new Vector2(0, float.MaxValue));
        }

        _wasScrolledToEnd = IsScrolledToEnd;
        _lastScroll = _scrollContainer.GetScrollValue().Y;
    }
}
