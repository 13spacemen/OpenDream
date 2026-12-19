using System.Linq;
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
/// The main window's title is world.name, before any title from the skin or a winset, as the DM reference says
/// </summary>
[TestFixture]
public sealed class WindowTitleTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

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

    private static ControlWindow CreateWindow(string skinTitle) {
        var skin = $"window \"mainwindow\"\n\telem \"mainwindow\"\n\t\ttype = MAIN\n\t\tsize = 640x480\n\t\ttitle = \"{skinTitle}\"\n";
        var parser = new DMFParser(new DMFLexer(skin), IoCManager.Resolve<ISerializationManager>());
        var window = new ControlWindow(parser.Interface().WindowDescriptors.Single());
        Assert.That(parser.Errors, Is.Empty);
        return window;
    }

    [TestCase("", "Server: Station", "Server: Station")]
    [TestCase("Skin", "Server: Station", "Server: Station")]
    [TestCase("Skin", "", "Skin")]
    [TestCase("", "", "OpenDream")]
    [TestCase("", "\uFF06Station", "Station", Description = @"\improper")]
    [TestCase("Skin", "\uFF06", "Skin")]
    [TestCase("", "<b>A</b> &amp; B", "<b>A</b> &amp; B")]
    public void MainWindow(string skinTitle, string worldName, string expected) {
        var clydeWindow = IoCManager.Resolve<IClyde>().MainWindow;

        // Named before and after it's the main window
        var window = CreateWindow(skinTitle);
        window.SetWorldName(worldName);
        window.RegisterOnClydeWindow(clydeWindow);
        Assert.That(clydeWindow.Title, Is.EqualTo(expected));

        window = CreateWindow(skinTitle);
        window.RegisterOnClydeWindow(clydeWindow);
        window.SetWorldName(worldName);
        Assert.That(clydeWindow.Title, Is.EqualTo(expected));
    }

    [Test]
    public void WinsetTitleShowsOnceThereIsNoName() {
        var clydeWindow = IoCManager.Resolve<IClyde>().MainWindow;
        var window = CreateWindow("Skin");
        window.RegisterOnClydeWindow(clydeWindow);
        window.SetWorldName("Station");

        window.SetProperty("title", "Winset", manualWinset: true);
        Assert.That(clydeWindow.Title, Is.EqualTo("Station"));
        Assert.That(window.TryGetProperty("title", out var title));
        Assert.That(title!.AsRaw(), Is.EqualTo("Winset"));

        window.SetWorldName("");
        Assert.That(clydeWindow.Title, Is.EqualTo("Winset"));
    }

    [Test]
    public void LongNameIsCut() {
        var clydeWindow = IoCManager.Resolve<IClyde>().MainWindow;
        var window = CreateWindow("");
        window.RegisterOnClydeWindow(clydeWindow);
        window.SetWorldName(new string('a', 100_000));
        Assert.That(clydeWindow.Title, Is.EqualTo(new string('a', 512)));
    }

    [Test]
    public void OtherWindowsKeepTheirTitle() {
        var window = CreateWindow("");
        var osWindow = window.CreateWindow();
        Assert.That(osWindow.Title, Is.Empty);

        window.SetProperty("title", "Browser", manualWinset: true);
        Assert.That(osWindow.Title, Is.EqualTo("Browser"));
        osWindow.Close();
    }
}
