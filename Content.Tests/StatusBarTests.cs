using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Html;
using OpenDreamShared.Interface.DMF;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// A window's status bar and on-status command, which say what the mouse is over in any of its panes
/// </summary>
[TestFixture]
public sealed class StatusBarTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private readonly List<string> _commandsRun = new();
    private DummyDreamInterfaceManager _interfaceManager = default!;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void Setup() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();

        _interfaceManager = (DummyDreamInterfaceManager)IoCManager.Resolve<IDreamInterfaceManager>();
        _interfaceManager.CommandRun += _commandsRun.Add;
    }

    [SetUp]
    public void ClearInterface() {
        _commandsRun.Clear();
        _interfaceManager.Windows.Clear();
    }

    // A map's pane in a window, like vgstation13's mapwindow in its mainwindow
    private const string Skin = """
                                window "mapwindow"
                                	elem "mapwindow"
                                		type = MAIN
                                		size = 640x480
                                		is-pane = true
                                		on-status = "pane-status [[*]]"
                                window "mainwindow"
                                	elem "mainwindow"
                                		type = MAIN
                                		size = 640x480
                                		on-status = "main-status [[*]]"
                                """;

    private (ControlWindow Pane, ControlWindow Window) CreateWindows() {
        var parser = new DMFParser(new DMFLexer(Skin), IoCManager.Resolve<ISerializationManager>());
        var windows = parser.Interface().WindowDescriptors.Select(descriptor => new ControlWindow(descriptor)).ToArray();
        Assert.That(parser.Errors, Is.Empty);

        // What the window's CHILD control does, with controls of its own in between
        windows[1].UIElement.AddChild(new BoxContainer { Children = { windows[0].UIElement } });
        return (windows[0], windows[1]);
    }

    private static bool IsStatusShown(ControlWindow window, string status) {
        return Descendants(window.UIElement).OfType<Label>().Any(label => label.Text == status && label.Parent!.Visible);
    }

    private static IEnumerable<Control> Descendants(Control control) {
        return control.Children.SelectMany(child => Descendants(child).Prepend(child));
    }

    [Test]
    public void PaneStatusReachesItsWindow() {
        var (pane, window) = CreateWindows();

        pane.SetStatus("toolbox");
        Assert.That(_commandsRun, Is.EqualTo(new[] { "pane-status \"toolbox\"", "main-status \"toolbox\"" }));
        Assert.That(IsStatusShown(window, "toolbox"), Is.True);
        Assert.That(Descendants(pane.UIElement).OfType<Label>().Any(label => label.Parent!.Visible), Is.False, "A pane has no status bar");

        // Still over the same thing
        pane.SetStatus("toolbox");
        Assert.That(_commandsRun, Has.Count.EqualTo(2));

        // Over nothing
        pane.SetStatus("");
        Assert.That(_commandsRun.Skip(2), Is.EqualTo(new[] { "pane-status \"\"", "main-status \"\"" }));
        Assert.That(IsStatusShown(window, ""), Is.True);
    }

    [Test]
    public void StatusBarCanBeTurnedOff() {
        var (pane, window) = CreateWindows();

        window.SetProperty("statusbar", "false", manualWinset: true);
        pane.SetStatus("toolbox");
        Assert.That(IsStatusShown(window, "toolbox"), Is.False);
        Assert.That(_commandsRun, Has.Count.EqualTo(2), "on-status runs without a status bar too");

        window.SetProperty("statusbar", "true", manualWinset: true);
        Assert.That(IsStatusShown(window, "toolbox"), Is.True);
    }

    /// <summary>
    /// The size a window is given is that of its contents, whichever comes first, as in BYOND.
    /// vgstation13's html_interface windows set their size and then turn the status bar off.
    /// </summary>
    [TestCase("size=500x300", "statusbar=false", 300)]
    [TestCase("statusbar=false", "size=500x300", 300)]
    [TestCase("statusbar=false", "statusbar=false", 480)]
    [TestCase("size=500x300", "statusbar=true", 319)]
    public void StatusBarIsNotPartOfTheSize(string first, string second, int expectedHeight) {
        var (_, window) = CreateWindows();
        var osWindow = window.CreateWindow();
        Assert.That(osWindow.SetHeight, Is.EqualTo(499));
        osWindow.ClydeWindow!.Size = new(640, 499); // A unit test's window opens at its own size

        foreach (var param in new[] { first, second }) {
            var (property, value) = (param.Split('=')[0], param.Split('=')[1]);
            window.SetProperty(property, value, manualWinset: true);
        }

        Assert.That(osWindow.ClydeWindow.Size.Y, Is.EqualTo(expectedHeight));

        // And back on, with or without a size in between
        window.SetProperty("statusbar", "false", manualWinset: true);
        window.SetProperty("statusbar", "true", manualWinset: true);
        Assert.That(osWindow.ClydeWindow.Size.Y, Is.EqualTo(first == second ? 499 : 319));
        osWindow.Close();
    }

    [Test]
    // What BYOND shows for each of these names
    [TestCase("<b>bold</b> <span class='x'>text</span>", "bold text")]
    [TestCase("AT&amp;T &#39;q&#39; &lt;x&gt;", "AT&T 'q' <x>")]
    [TestCase("&lt;b&gt;not a tag&lt;/b&gt;", "<b>not a tag</b>")]
    [TestCase("&amp;amp;", "&amp;")]
    [TestCase("a < b", "a < b")]
    [TestCase("x <3 y> z", "x <3 y> z")]
    [TestCase("Bob & co; AT&T", "Bob & co; AT&T")]
    public void NameIsPlainText(string name, string expected) {
        Assert.That(HtmlParser.GetPlainText(name), Is.EqualTo(expected));
    }
}
