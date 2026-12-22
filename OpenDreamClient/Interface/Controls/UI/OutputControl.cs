using OpenDreamClient.Interface.Html;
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
public sealed class OutputControl : Control {
    public StyleBox? StyleBoxOverride {
        get => _panelContainer.PanelOverride;
        set => _panelContainer.PanelOverride = value;
    }

    private readonly PanelContainer _panelContainer;
    private readonly ScrollContainer _scrollContainer;
    private readonly BoxContainer _messageContainer;

    // Frames left to keep scrolling to the end, since the scroll range only grows once new lines are laid out
    private int _scrollToEndFrames;

    // As of the last frame, to stay at the end when the window is resized
    private bool _wasScrolledToEnd = true;
    private Vector2 _lastSize;

    public OutputControl() {
        _panelContainer = new PanelContainer {
            HorizontalExpand = true,
            VerticalExpand = true,
            Children = {
                (_scrollContainer = new ScrollContainer {
                    HorizontalExpand = true,
                    VerticalExpand = true,
                    HScrollEnabled = false,
                    Children = {
                        (_messageContainer = new BoxContainer {
                            Orientation = BoxContainer.LayoutOrientation.Vertical,
                            Margin = new Thickness(1, 0, 2, 0)
                        })
                    }
                })
            }
        };

        AddChild(_panelContainer);
    }

    /// <param name="linkClicked">Called with the address of a link in it that's clicked, or null if it has none</param>
    /// <param name="background">The color behind its text, or null for none</param>
    /// <remarks>Scrolls down to it, unless the player has scrolled up to read something</remarks>
    public void AddMessage(FormattedMessage message, Action<string>? linkClicked = null, Color? background = null) {
        if (IsScrolledToEnd)
            ScrollToEnd();

        RichTextLabel label;
        if (IconLabel.HasIcons(message)) {
            label = new IconLabel(message, background ?? (StyleBoxOverride as StyleBoxFlat)?.BackgroundColor ?? Color.White);
        } else {
            label = linkClicked != null ? new LinkLabel() : new RichTextLabel();
            label.SetMessage(message, HtmlParser.LabelTags);
        }

        if (label is LinkLabel linkLabel && linkClicked != null)
            linkLabel.LinkClicked += linkClicked;

        label.AddStyleClass(DreamStylesheet.StyleClassOutput);
        if (background is { } color) {
            _messageContainer.AddChild(new PanelContainer {
                HorizontalAlignment = HAlignment.Left, // Only behind the text
                PanelOverride = new StyleBoxFlat(color),
                Children = { label }
            });
        } else {
            _messageContainer.AddChild(label);
        }
    }

    /// <summary>
    /// Removes the newest messages
    /// </summary>
    public void RemoveLast(int count) {
        var stayAtEnd = IsScrolledToEnd;

        for (; count > 0 && _messageContainer.ChildCount > 0; count--)
            _messageContainer.RemoveChild(_messageContainer.ChildCount - 1);

        if (stayAtEnd)
            ScrollToEnd();
    }

    public void Clear() {
        _messageContainer.RemoveAllChildren();
    }

    /// <summary>
    /// Whether the newest line is in view
    /// </summary>
    public bool IsScrolledToEnd {
        get {
            var scrolled = _scrollContainer.GetScrollValue().Y;
            var end = _messageContainer.Height - _scrollContainer.Height;

            return _scrollToEndFrames > 0 || scrolled >= end - 4;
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

        if (Size != _lastSize) {
            _lastSize = Size;
            if (_wasScrolledToEnd)
                ScrollToEnd();
        }

        if (_scrollToEndFrames > 0) {
            _scrollToEndFrames--;
            _scrollContainer.SetScrollValue(new Vector2(0, float.MaxValue));
        }

        _wasScrolledToEnd = IsScrolledToEnd;
    }
}
