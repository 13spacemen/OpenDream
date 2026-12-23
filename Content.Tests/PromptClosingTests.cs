using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using Moq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Prompts;
using OpenDreamShared.Dream;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Timing;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// The X of a prompt's window, Alt+F4 and Escape, and windows that are smaller than the prompt asked for
/// </summary>
[TestFixture]
public sealed class PromptClosingTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private readonly List<(string Prompt, DreamValueType Type, object? Value)> _answers = [];
    private Mock<IClydeWindow> _window = default!;
#pragma warning disable NUnit1032 // Disposing controls is obsolete
    private PromptHostWindow _host = default!;
#pragma warning restore NUnit1032
    private TimeSpan _time;

    public enum Closing { Button, Escape }

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void InitializeUserInterface() {
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.GetType().GetMethod("InitializeTesting")!.Invoke(uiManager, null);
    }

    [SetUp]
    public void CreateHost() {
        _answers.Clear();
        _time = TimeSpan.FromMinutes(1);

        _window = new Mock<IClydeWindow>();
        _window.SetupGet(mock => mock.Id).Returns(new WindowId(3000));
        _window.SetupGet(mock => mock.RenderTarget.Size).Returns(new Vector2i(1000, 1000));
        _window.SetupGet(mock => mock.ContentScale).Returns(Vector2.One);
        _window.SetupProperty(mock => mock.IsVisible);
        _window.SetupProperty(mock => mock.Size);
        _window.SetupGet(mock => mock.IsFocused).Returns(() => _window.Object.IsVisible);

        var clyde = new Mock<IClyde>();
        clyde.Setup(mock => mock.CreateWindow(It.IsAny<WindowCreateParameters>())).Returns(_window.Object);
        var timing = new Mock<IGameTiming>();
        timing.SetupGet(mock => mock.RealTime).Returns(() => _time);

        _host = new PromptHostWindow(new Mock<IClydeWindow>().Object);
        SetField(typeof(OSWindow), "_clyde", clyde.Object);
        SetField(typeof(PromptHostWindow), "_timing", timing.Object);
    }

    [TearDown]
    public void DestroyWindow() {
        _host.HidePrompt();
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.DestroyWindowRoot(_window.Object);
        uiManager.ReleaseKeyboardFocus();
    }

    private void SetField(Type type, string name, object value) {
        type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_host, value);
    }

    private void Close(Closing closing) {
        if (closing == Closing.Button)
            _window.Raise(mock => mock.RequestClosed += null, new WindowRequestClosedEventArgs(_window.Object));
        else
            Press(Keyboard.Key.Escape);
    }

    /// <returns>Whether the prompt took it. If not, it goes on to macros.</returns>
    private static bool Press(Keyboard.Key key, bool isRepeat = false) {
        var input = IoCManager.Resolve<IInputManager>();
        var args = new KeyEventArgs(key, isRepeat, false, false, false, false, 0);
        input.KeyDown(args);
        input.KeyUp(new KeyEventArgs(key, false, false, false, false, false, 0));
        return args.Handled;
    }

    private PromptWindow Create(string type, bool canCancel = true, string name = "first") {
        Action<DreamValueType, object?> onClose = (answerType, value) => _answers.Add((name, answerType, value));

        return type switch {
            "text" => new TextPrompt("Title", "Message", "default", canCancel, onClose),
            "message" => new MessagePrompt("Title", "Message", "default", canCancel, onClose),
            "num" => new NumberPrompt("Title", "Message", "1", canCancel, onClose),
            "list" => new ListPrompt("Title", "Message", "", canCancel, ["Zero", "One"], onClose),
            _ => new AlertWindow("Title", "Message", "Yes", "Cancel", null, onClose)
        };
    }

    [Test]
    public void ClosingIsCancelling([Values("text", "message", "num", "list")] string type, [Values] Closing closing) {
        var prompt = Create(type);
        _host.ShowPrompt(prompt);
        _time += TimeSpan.FromSeconds(1);

        Close(closing);
        Close(closing);

        Assert.That(_answers, Is.EqualTo(new[] { ("first", DreamValueType.Null, (object?)null) }));
        Assert.That(_host.IsFree);
        Assert.That(_window.Object.IsVisible, Is.False);
        _window.Verify(mock => mock.Dispose(), Times.Never, "The window is for the next prompt");
    }

    /// <summary>
    /// BYOND ignores both for an alert(), also with a button that happens to be called Cancel
    /// </summary>
    [Test]
    public void PromptWithoutCancelStaysOpen([Values("text", "list", "alert")] string type, [Values] Closing closing) {
        _host.ShowPrompt(Create(type, canCancel: false));
        _time += TimeSpan.FromSeconds(1);

        Close(closing);

        Assert.That(_answers, Is.Empty);
        Assert.That(_host.IsFree, Is.False);
        Assert.That(_window.Object.IsVisible);
    }

    /// <summary>An alert's buttons have the keyboard: Enter and Space press one, Tab and the arrows go to another</summary>
    [TestCase("Yes", Keyboard.Key.Return)]
    [TestCase("Yes", Keyboard.Key.Space)]
    [TestCase("Cancel", Keyboard.Key.Tab, Keyboard.Key.Return)]
    [TestCase("Cancel", Keyboard.Key.Right, Keyboard.Key.Return)]
    [TestCase("Yes", Keyboard.Key.Right, Keyboard.Key.Left, Keyboard.Key.Return)]
    public void AlertsTakeKeys(string answer, params Keyboard.Key[] keys) {
        _host.ShowPrompt(Create("alert"));
        _time += TimeSpan.FromSeconds(1);

        foreach (var key in keys)
            Assert.That(Press(key), key.ToString());

        Assert.That(_answers, Is.EqualTo(new[] { ("first", DreamValueType.Text, (object?)answer) }));
    }

    [Test]
    public void DoubleClickDoesNotAnswerTheNextPrompt([Values] Closing closing) {
        _host.ShowPrompt(Create("text"));
        _time += TimeSpan.FromSeconds(1);
        Close(closing);

        _host.ShowPrompt(Create("text", name: "next"));
        _time += TimeSpan.FromSeconds(0.4);
        Close(closing);
        Assert.That(_answers.Select(answer => answer.Prompt), Is.EqualTo(new[] { "first" }));

        _time += TimeSpan.FromSeconds(1);
        Assert.That(Press(Keyboard.Key.Escape, isRepeat: true), "A key held down");
        Assert.That(_answers.Select(answer => answer.Prompt), Is.EqualTo(new[] { "first" }));

        Close(closing);
        Assert.That(_answers.Select(answer => answer.Prompt), Is.EqualTo(new[] { "first", "next" }));
    }

    [Test]
    public void EscapeIsLeftAloneWithoutPromptInFront() {
        Assert.That(Press(Keyboard.Key.Escape), Is.False);

        _host.ShowPrompt(Create("text"));
        _time += TimeSpan.FromSeconds(1);
        _window.SetupGet(mock => mock.IsFocused).Returns(false);
        Assert.That(Press(Keyboard.Key.Escape), Is.False);
        Assert.That(_answers, Is.Empty);

        _host.HidePrompt();
        _window.SetupGet(mock => mock.IsFocused).Returns(true);
        Assert.That(Press(Keyboard.Key.Escape), Is.False);
    }

    [Test]
    public void DiscardedWindowIsDestroyed() {
        _host.ShowPrompt(Create("text"));
        _host.HidePrompt();

        _host.Discard();

        _window.Verify(mock => mock.Dispose(), Times.Once);
        Assert.That(_answers, Is.Empty);
    }

    /// <summary>
    /// The window manager can make the window smaller, such as one that tiles windows
    /// </summary>
    [Test]
    public void ButtonsStayInSmallWindow([Values("text", "message", "num", "list", "alert")] string type,
        [Values(230, 300, 600)] int width, [Values(50, 100, 400)] int height) {
        var prompt = Create(type);
        prompt.Stylesheet = new Stylesheet([StylesheetHelpers.Element().Prop("font", new TestFont())]);
        _host.ShowPrompt(prompt);

        _host.SetSize = new Vector2(width, height); // As OSWindow does when the window system reports its size
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.GetType().GetMethod("FrameUpdate")!.Invoke(uiManager, [new FrameEventArgs(0.01f)]);

        var window = _host.GlobalRect;
        Assert.That(window.Size, Is.EqualTo(new Vector2(width, height)));
        var buttons = Descendants(prompt).OfType<Button>().ToArray();
        Assert.That(buttons, Has.Length.EqualTo(2));
        foreach (var button in buttons) {
            var label = button.Children.OfType<Label>().Single(label => !string.IsNullOrEmpty(label.Text));
            Assert.That(label.Width, Is.GreaterThanOrEqualTo(label.Text!.Length * 10), label.Text);
            Assert.That(label.Height, Is.GreaterThanOrEqualTo(20), label.Text);
            Assert.That(button.GlobalRect.Left, Is.GreaterThanOrEqualTo(window.Left), label.Text);
            Assert.That(button.GlobalRect.Right, Is.LessThanOrEqualTo(window.Right), label.Text);
            Assert.That(button.GlobalRect.Top, Is.GreaterThanOrEqualTo(window.Top), label.Text);
            Assert.That(button.GlobalRect.Bottom, Is.LessThanOrEqualTo(window.Bottom), label.Text);
        }
    }

    private static IEnumerable<Control> Descendants(Control control) =>
        control.Children.SelectMany(child => Descendants(child).Prepend(child));

    /// <summary>Every character is 10 pixels wide</summary>
    private sealed class TestFont : Font {
        public override int GetAscent(float scale) => 15;
        public override int GetHeight(float scale) => 20;
        public override int GetDescent(float scale) => 5;
        public override int GetLineHeight(float scale) => 20;
        public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true) => new CharMetrics(0, 15, 10, 10, 15);

        public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, Color color,
            bool fallback = true) => 10;

        public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale,
            TextOutline outline, bool fallback = true) => 10;
    }
}
