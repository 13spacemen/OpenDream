using System.Collections.Generic;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// A window's on-close command, which runs when the player closes the window but not when the game does, as in BYOND
/// </summary>
[TestFixture]
public sealed class WindowOnCloseTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private readonly List<string> _commandsRun = new();

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void Setup() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();

        var interfaceManager = (DummyDreamInterfaceManager)IoCManager.Resolve<IDreamInterfaceManager>();
        interfaceManager.CommandRun += _commandsRun.Add;
    }

    [SetUp]
    public void ClearCommands() {
        _commandsRun.Clear();
    }

    /// <summary>
    /// A tgui window as browse() opens it, a popup (its browser left out: a unit test has no CEF),
    /// then told to run uiclose when it's closed
    /// </summary>
    private static ControlWindow OpenTguiWindow(out OSWindow osWindow) {
        var descriptor = new WindowDescriptor("tgui-window-1") {
            Size = new DMFPropertySize(400, 300)
        };

        var window = new ControlWindow(descriptor);
        window.CreateChildControls();
        osWindow = window.CreateWindow();
        osWindow.Show();

        // winset(client, "tgui-window-1", "on-close=\"uiclose tgui-window-1\"")
        window.SetProperty("on-close", "uiclose tgui-window-1");
        return window;
    }

    [Test]
    public void ClosedByThePlayerRunsOnClose() {
        OpenTguiWindow(out var osWindow);

        // The title bar's X: the OS asks the window to close, and it closes itself
        osWindow.Close();

        Assert.That(osWindow.ClydeWindow, Is.Null);
        Assert.That(_commandsRun, Is.EqualTo(new[] { "uiclose tgui-window-1" }));
    }

    [Test]
    public void ClosedByTheGameRunsNoOnClose() {
        var window = OpenTguiWindow(out var osWindow);

        // browse(null, "window=tgui-window-1"). The uiclose this sent reached the server after the next UI was opened
        // in the same pooled window, and closed that one.
        window.CloseChildWindow();

        Assert.That(osWindow.ClydeWindow, Is.Null);
        Assert.That(_commandsRun, Is.Empty);

        // Opened again and closed by the player, it still tells the server
        var reopened = OpenTguiWindow(out var reopenedOSWindow);
        reopenedOSWindow.Close();

        Assert.That(_commandsRun, Is.EqualTo(new[] { "uiclose tgui-window-1" }));
        Assert.That(reopened.GetClydeWindow(), Is.Null);
    }
}
