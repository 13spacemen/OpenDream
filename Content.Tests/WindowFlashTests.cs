using System.Linq;
using System.Reflection;
using Moq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamShared.Interface.DMF;
using Robust.Client.Graphics;
using Robust.Shared.IoC;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// winset(client, "mainwindow", "flash=5") flashes the game's icon on the taskbar
/// </summary>
[TestFixture]
public sealed class WindowFlashTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private const string Skin = """
                                window "mainwindow"
                                	elem "mainwindow"
                                		type = MAIN
                                		size = 640x480
                                window "pane"
                                	elem "pane"
                                		type = MAIN
                                		size = 640x480
                                		is-pane = true
                                """;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void Setup() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();
    }

    [Test]
    public void EveryWinsetFlashes() {
        var parser = new DMFParser(new DMFLexer(Skin), IoCManager.Resolve<ISerializationManager>());
        var windows = parser.Interface().WindowDescriptors.Select(descriptor => new ControlWindow(descriptor)).ToArray();
        var (window, pane) = (windows[0], windows[1]);
        var osWindow = window.CreateWindow(); // Unfocused, like every window of a unit test

        // Nothing is known of a flash after it's asked of the window system
        var flashes = 0;
        var clyde = new Mock<IClyde>();
        clyde.Setup(mock => mock.RequestWindowAttention()).Callback(() => flashes++);
        foreach (var created in windows)
            typeof(ControlWindow).GetField("_clyde", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(created, clyde.Object);

        window.SetProperty("flash", "5", manualWinset: true);
        window.SetProperty("flash", "5", manualWinset: true);
        Assert.That(flashes, Is.EqualTo(2), "The same number flashes again");

        window.SetProperty("flash", "-1", manualWinset: true);
        Assert.That(flashes, Is.EqualTo(3));

        window.SetProperty("flash", "0", manualWinset: true);
        window.SetProperty("title", "Space Station 13", manualWinset: true);
        pane.SetProperty("flash", "5", manualWinset: true);
        Assert.That(flashes, Is.EqualTo(3));

        osWindow.Close();
    }
}
