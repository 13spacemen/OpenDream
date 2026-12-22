using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Moq;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamShared.Dream;
using OpenDreamShared.Interface.DMF;
using OpenDreamShared.Network.Messages;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Timing;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// What's in an info control's panels after a skin has had another pane in its place, as vgstation13's does with its
/// Info, Browser and Text buttons. Lines and verbs still come and go then.
/// </summary>
[TestFixture]
public sealed class InfoPaneLayoutTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    // An info control in a pane, like vgstation13's
    private const string Skin = """
                                window "infowindow"
                                	elem "infowindow"
                                		type = MAIN
                                		size = 640x480
                                		is-pane = true
                                	elem "info"
                                		type = INFO
                                		size = 640x480
                                		anchor1 = 0,0
                                		anchor2 = 100,100
                                """;

    private ControlWindow _pane = default!;
    private ControlInfo _info = default!;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real ones need a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
        IoCManager.RegisterInstance<IClientNetManager>(new Mock<IClientNetManager>().Object, true);
    }

    [OneTimeSetUp]
    public void Setup() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();

        // An empty one, as there's nothing to load it with
        IoCManager.Resolve<IResourceCache>().CacheResource("/Textures/Interface/PanelBorder.png", new TextureResource());

        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.InitializeTesting();
        uiManager.Stylesheet = new Stylesheet([]);
    }

    /// <returns>The splitter that has the info control in it</returns>
    private Splitter CreateInfo(string tabColor) {
        var parser = new DMFParser(new DMFLexer(Skin), IoCManager.Resolve<ISerializationManager>());
        _pane = new ControlWindow(parser.Interface().WindowDescriptors.Single());
        _pane.CreateChildControls();
        _info = (ControlInfo)_pane.ChildControls.Single();
        _info.SetProperty("tab-background-color", tabColor, manualWinset: true);

        // Tabs in the skin's colors have a stylesheet of their own. Its fonts can't be used here.
        var tabs = Descendants(_info.UIElement).OfType<TabContainer>().Single();
        Assert.That(tabs.Stylesheet, tabColor == "" ? Is.Null : Is.Not.Null);
        if (tabs.Stylesheet != null)
            tabs.Stylesheet = new Stylesheet([]);

        var splitter = new Splitter { Left = _pane.UIElement, SetSize = new Vector2(400, 300) };
        IoCManager.Resolve<IUserInterfaceManager>().RootControl.AddChild(splitter);
        return splitter;
    }

    private static void UpdateFrame() {
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        uiManager.GetType().GetMethod("FrameUpdate")!.Invoke(uiManager, [new FrameEventArgs(0.01f)]);
    }

    private static IEnumerable<Control> Descendants(Control control) {
        return control.Children.SelectMany(child => Descendants(child).Prepend(child));
    }

    private static void RefreshVerbs(VerbPanel panel, params string[] names) {
        panel.RefreshVerbs(names.Select(name =>
            (0, ClientObjectReference.Client, new VerbSystem.VerbInfo {Name = name, Category = panel.PanelName, Arguments = []})));
    }

    /// <summary>Controls that were never laid out are all in the corner</summary>
    private static void AssertLaidOut(Control grid, int children) {
        Assert.That(grid.Children.Select(child => child.Position).Distinct().Count(), Is.EqualTo(children));
    }

    [Test]
    public void VerbsChangedWhileAnotherPaneIsShown([Values("", "#222222")] string tabColor) {
        var splitter = CreateInfo(tabColor);
        _info.CreateVerbPanel("Object");
        var panel = Descendants(splitter).OfType<VerbPanel>().Single();
        var grid = Descendants(panel).OfType<VerbPanelGrid>().Single();
        RefreshVerbs(panel, "Flip", "Point To");
        UpdateFrame();
        AssertLaidOut(grid, 2);

        splitter.Left = new Control();
        RefreshVerbs(panel, "Pick up", "Toggle Flashlight", "Rotate", "Eject");
        UpdateFrame();

        splitter.Left = _pane.UIElement;
        UpdateFrame();
        AssertLaidOut(grid, 4);

        RefreshVerbs(panel, "Pick up", "Toggle Flashlight", "Rotate", "Examine", "Unload");
        UpdateFrame();
        AssertLaidOut(grid, 5);
    }

    [Test]
    public void LinesAddedWhileAnotherPaneIsShown([Values("", "#222222")] string tabColor) {
        var splitter = CreateInfo(tabColor);
        Stat(1);
        UpdateFrame();
        var grid = Descendants(splitter).OfType<StatPanelGrid>().Single();
        AssertLaidOut(grid, 3);

        splitter.Left = new Control();
        Stat(4);
        UpdateFrame();

        splitter.Left = _pane.UIElement;
        UpdateFrame();
        AssertLaidOut(grid, 12);

        void Stat(int lines) {
            _info.UpdateStatPanels(new MsgUpdateStatPanels(new() {
                ["Status"] = Enumerable.Range(0, lines).Select(i => new MsgUpdateStatPanels.Line($"Line {i}:", "Value")).ToList()
            }));
        }
    }
}
