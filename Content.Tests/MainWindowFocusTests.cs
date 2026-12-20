using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Moq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Prompts;
using OpenDreamShared.Interface.Descriptors;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// Closing one of the game's windows gives the focus to the main window, never to another program's
/// </summary>
[TestFixture]
public sealed class MainWindowFocusTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private readonly List<string> _steps = [];
    private int _lastId = 2000;
    private bool _isFocused;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void Initialize() {
        IoCManager.Resolve<ISerializationManager>().Initialize(); // Winsets go through it

        // Gives the prompt a font
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.GetType().GetMethod("InitializeTesting")!.Invoke(uiManager, null);
    }

    [SetUp]
    public void UseMockedWindows() {
        var steppingWindow = new OSWindow();
        UseMockedWindow(steppingWindow, "step");
        steppingWindow.Create();
        _steps.Clear();

        SetField(typeof(MainWindowFocus), IoCManager.Resolve<MainWindowFocus>(), "_steppingWindow", steppingWindow);
    }

    [Test]
    public void SteppingWindowIsOneThatWindowsLeavesForItsOwner() {
        var focus = new MainWindowFocus { IsWindows = true };
        IoCManager.InjectDependencies(focus);
        focus.Prepare();

        var steppingWindow = (OSWindow)typeof(MainWindowFocus)
            .GetField("_steppingWindow", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(focus)!;
        Assert.That(steppingWindow.ClydeWindow, Is.Not.Null);
        Assert.That(steppingWindow.Owner, Is.EqualTo(IoCManager.Resolve<IClyde>().MainWindow));
        Assert.That(steppingWindow.WindowStyles, Is.EqualTo(OSWindowStyles.NoTitleBar));
    }

    /// <summary>
    /// The window that takes the focus has to be shown before the one that has it goes away: otherwise Windows has
    /// given another program the focus by then, and doesn't let the game take it back
    /// </summary>
    [Test]
    public void ClosedPopupGivesTheFocusToTheMainWindow([Values] bool byPlayer) {
        _isFocused = true;
        var popup = OpenPopup();

        if (byPlayer)
            popup.CreateWindow().Close();
        else
            popup.CloseChildWindow();

        Assert.That(_steps, Is.EqualTo(new[] { "show step", "close popup", "hide step" }));
    }

    [Test]
    public void HiddenPopupGivesTheFocusToTheMainWindow() {
        _isFocused = true;
        var popup = OpenPopup();

        popup.SetProperty("is-visible", "false");

        Assert.That(_steps, Is.EqualTo(new[] { "show step", "hide popup", "hide step" }));
    }

    [Test]
    public void AnsweredPromptGivesTheFocusToTheMainWindow() {
        _isFocused = true;
        var host = new PromptHostWindow(new Mock<IClydeWindow>().Object);
        UseMockedWindow(host, "prompt");
        var prompt = new TextPrompt("Title", "Message", "", false, null);
        host.ShowPrompt(prompt);
        _steps.Clear();

        prompt.Dismiss();

        Assert.That(_steps, Is.EqualTo(new[] { "show step", "hide prompt", "hide step" }));
    }

    /// <summary>
    /// The player is in another program, or in another of the game's windows, and stays there
    /// </summary>
    [Test]
    public void WindowWithoutTheFocusLeavesItAlone([Values] bool hide) {
        _isFocused = false;
        var popup = OpenPopup();

        if (hide)
            popup.SetProperty("is-visible", "false");
        else
            popup.CloseChildWindow();

        Assert.That(_steps, Is.EqualTo(new[] { hide ? "hide popup" : "close popup" }));
    }

    private ControlWindow OpenPopup() {
        var popup = new ControlWindow(new WindowDescriptor("popup"));
        var window = popup.CreateWindow();
        window.Close(); // Made with the headless window system, whose windows never have the focus

        UseMockedWindow(window, "popup");
        SetField(typeof(ControlWindow), popup, "_myWindow", ((OSWindow?, IClydeWindow?))(window, null));
        window.Show();
        _steps.Clear();
        return popup;
    }

    private void UseMockedWindow(OSWindow window, string name) {
        var clydeWindow = CreateMock(name).Object;
        var clyde = new Mock<IClyde>();
        clyde.Setup(mock => mock.CreateWindow(It.IsAny<WindowCreateParameters>())).Returns(clydeWindow);
        SetField(typeof(OSWindow), window, "_clyde", clyde.Object);
    }

    private Mock<IClydeWindow> CreateMock(string name) {
        var visible = false;
        var window = new Mock<IClydeWindow>();
        window.SetupGet(mock => mock.Id).Returns(new WindowId(_lastId++));
        window.SetupGet(mock => mock.Title).Returns(name);
        window.SetupGet(mock => mock.RenderTarget.Size).Returns(new Vector2i(1000, 1000));
        window.SetupGet(mock => mock.ContentScale).Returns(Vector2.One);
        window.SetupGet(mock => mock.IsFocused).Returns(() => _isFocused && visible && name != "step");
        window.SetupGet(mock => mock.IsVisible).Returns(() => visible);
        window.SetupSet(mock => mock.IsVisible = It.IsAny<bool>()).Callback((bool value) => {
            if (value != visible)
                _steps.Add($"{(value ? "show" : "hide")} {name}");
            visible = value;
        });
        window.Setup(mock => mock.Dispose()).Callback(() => {
            _steps.Add($"close {name}");
            window.Raise(mock => mock.Destroyed += null, new WindowDestroyedEventArgs(window.Object));
        });
        return window;
    }

    private static void SetField(Type type, object target, string name, object? value) {
        type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
    }
}
