using System.Linq;
using OpenDreamShared.Dream;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace OpenDreamClient.Interface.Prompts;

/// <summary>
/// What's in a prompt's window. The window itself is a <see cref="PromptHostWindow"/>.
/// The sizes and positions of everything in it were measured with BYOND 516.1689.
/// </summary>
public abstract class PromptWindow : Control {
    /// <summary>
    /// How high the message can be before it scrolls, so that the buttons below it stay on the screen
    /// </summary>
    private const float MaxMessageHeight = 300;

    public event Action? Closed;

    public readonly string Title;

    /// <summary>
    /// The window this is shown in, while it's open
    /// </summary>
    internal PromptHostWindow? Host;

    /// <summary>
    /// Whether there's a dotted line around what has the keyboard. Windows only has it in a window that was opened with a
    /// key, or once one of the keys that move the focus is pressed.
    /// </summary>
    internal bool ShowsFocus;

    protected const string CancelButton = "Cancel";

    protected readonly Control InputControl;
    protected string DefaultButton;

    private protected readonly PromptLabel MessageLabel;

    private readonly PromptButtonRow _buttonPanel;
    private bool _promptFinished;

    private readonly Action<DreamValueType, object?>? _closeAction;

    /// <param name="messageWidth">How wide the message can be before it goes on to the next line</param>
    /// <param name="messageMargin">The space around the message</param>
    /// <param name="buttonsMargin">The space above and below the buttons</param>
    protected PromptWindow(string? title, string? message, Action<DreamValueType, object?>? onClose, float messageWidth,
        Thickness messageMargin, Thickness buttonsMargin) {
        _closeAction = onClose;

        Title = !string.IsNullOrEmpty(title) ? title : "OpenDream";

        MessageLabel = new PromptLabel(message, messageWidth) {
            Margin = messageMargin
        };

        var messageScroll = new MessageScrollContainer(MessageLabel);

        _buttonPanel = new PromptButtonRow(this) {
            Margin = buttonsMargin,
            VerticalAlignment = VAlignment.Bottom
        };

        InputControl = new Control {
            VerticalExpand = true,
            RectClipContent = true // In a window that's too small, a list would be drawn over the rest
        };

        var dockPanel = new ButtonsFirstContainer();
        dockPanel.Orientation = BoxContainer.LayoutOrientation.Vertical;
        dockPanel.Children.Add(messageScroll);
        dockPanel.Children.Add(InputControl);
        dockPanel.Children.Add(_buttonPanel);

        AddChild(dockPanel);
    }

    /// <summary>
    /// How much further to the right the buttons are than they would be with the same space everywhere
    /// </summary>
    protected virtual float GetButtonOffset(int count) => 16;

    /// <summary>
    /// The least space there is around and between the buttons
    /// </summary>
    protected virtual float GetMinButtonSpace(int count) => 0;

    protected void CreateButton(string text, bool isDefault) {
        Button button = new Button() {
            MinSize = new Vector2(75, 23),
            Children = {
                new PromptLabel(text, 280) {
                    Margin = new Thickness(3, 0, 3, 2),
                    HorizontalAlignment = HAlignment.Center,
                    VerticalAlignment = VAlignment.Center
                }
            }
        };

        if (isDefault) {
            DefaultButton = text;
            button.AddStyleClass(DreamStylesheet.StyleClassDefaultButton);
        }

        button.OnPressed += _ => ButtonClicked(text);
        _buttonPanel.Children.Add(button);
    }

    /// <summary>
    /// Has Enter press the button this many further on, and shows which one that is
    /// </summary>
    protected void MoveDefaultButton(int by) {
        ShowsFocus = true;

        var buttons = _buttonPanel.Children.OfType<Button>().ToList();
        var current = buttons.FindIndex(button => button.HasStyleClass(DreamStylesheet.StyleClassDefaultButton));
        if (current == -1)
            return;

        buttons[current].RemoveStyleClass(DreamStylesheet.StyleClassDefaultButton);
        buttons[current].RemoveStyleClass(DreamStylesheet.StyleClassFocusedButton);

        var next = buttons[(current + by + buttons.Count) % buttons.Count];
        next.AddStyleClass(DreamStylesheet.StyleClassDefaultButton);
        next.AddStyleClass(DreamStylesheet.StyleClassFocusedButton);
        DefaultButton = next.Children.OfType<PromptLabel>().Single().UnwrappedText;
    }

    /// <summary>
    /// Called when a key is pressed while the prompt's window has the focus
    /// </summary>
    /// <returns>Whether the key did something</returns>
    internal virtual bool KeyPressed(KeyEventArgs args) => false;

    protected virtual void ButtonClicked(string button) {
        Close();
    }

    protected void FinishPrompt(DreamValueType responseType, object? value) {
        if (_promptFinished) return;
        _promptFinished = true;

        _closeAction?.Invoke(responseType, value);
    }

    /// <summary>
    /// Closes the prompt without an answer, when there's no longer a server to take one
    /// </summary>
    public void Dismiss() {
        _promptFinished = true;
        Close();
    }

    /// <summary>
    /// Whether this has a Cancel button. Closing the window and Escape do the same as that button, or nothing without one.
    /// </summary>
    internal virtual bool CanCancel => false;

    internal void Cancel() {
        if (CanCancel)
            ButtonClicked(CancelButton);
    }

    /// <summary>
    /// Called once the prompt's window is visible
    /// </summary>
    protected internal virtual void Shown() {
    }

    internal void OnClosed() {
        Closed?.Invoke();
    }

    /// <summary>
    /// A vertical <see cref="BoxContainer"/> whose last child, the buttons, gets its room first, and then the one above it.
    /// The window can be smaller than it was asked to be, as the window manager has the last word. The buttons would
    /// be outside of it then, or get no room at all.
    /// </summary>
    private sealed class ButtonsFirstContainer : BoxContainer {
        protected override Vector2 MeasureOverride(Vector2 availableSize) {
            var size = Vector2.Zero;

            for (var i = ChildCount - 1; i >= 0; i--) {
                var child = GetChild(i);
                child.Measure(availableSize with { Y = Math.Max(0, availableSize.Y - size.Y) });
                size = new Vector2(Math.Max(size.X, child.DesiredSize.X), size.Y + child.DesiredSize.Y);
            }

            return size;
        }
    }

    /// <summary>
    /// The buttons, spread over the width of the window
    /// </summary>
    private sealed class PromptButtonRow(PromptWindow prompt) : Container {
        protected override Vector2 MeasureOverride(Vector2 availableSize) {
            var size = new Vector2(prompt.GetMinButtonSpace(ChildCount), 0);

            foreach (var button in Children) {
                button.Measure(availableSize);
                size = new Vector2(size.X + button.DesiredSize.X, Math.Max(size.Y, button.DesiredSize.Y));
            }

            return size;
        }

        protected override Vector2 ArrangeOverride(Vector2 finalSize) {
            var space = finalSize.X - Children.Sum(button => button.DesiredSize.X);
            var gap = (space + prompt.GetButtonOffset(ChildCount)) / (ChildCount + 1);
            if (gap * ChildCount > space) // They'd go over the edge
                gap = Math.Max(0, space / (ChildCount + 1));

            var x = gap;
            foreach (var button in Children) {
                button.Arrange(UIBox2.FromDimensions(new Vector2(MathF.Floor(x), 0), button.DesiredSize));
                x += button.DesiredSize.X + gap;
            }

            return finalSize;
        }
    }

    private void Close() {
        //Don't allow closing if there hasn't been a response to the prompt
        if (_promptFinished)
            Host?.HidePrompt();
    }

    private sealed class MessageScrollContainer : ScrollContainer {
        private readonly Control _message;

        public MessageScrollContainer(Control message) {
            _message = message;
            AddChild(message);
            HScrollEnabled = false;
            ReturnMeasure = true;
            MaxHeight = MaxMessageHeight;
        }

        protected override Vector2 MeasureOverride(Vector2 availableSize) {
            // The message wraps by itself. With a limited width, room for the scroll bar is taken from it, also without one.
            // It would be at least as high as its scroll bar can be, too.
            return base.MeasureOverride(availableSize with { X = float.PositiveInfinity }) with { Y = _message.DesiredSize.Y };
        }
    }
}
