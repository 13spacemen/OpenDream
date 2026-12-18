using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamShared.Interface.Descriptors;
using OpenDreamShared.Interface.DMF;
using OpenDreamShared.Network.Messages;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Analyzers;
using Robust.Shared.IoC;
using Robust.Shared.Network;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// Which panel of an info control is on top as the game chooses one and panels come and go
/// </summary>
[TestFixture]
public sealed class StatPanelSelectionTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private const string Skin = """
                                window "infowindow"
                                	elem "infowindow"
                                		type = MAIN
                                		size = 640x480
                                		is-pane = true
                                """;

    /// <summary>The panels the server was told are on top</summary>
    private readonly List<string> _sent = new();

    private ControlInfo _info = default!;

    /// <summary>Takes note of the panels in the messages sent to the server</summary>
    [Virtual]
    public class FakeNetManager : DispatchProxy {
        public List<string> Sent = default!;

        protected override object? Invoke(MethodInfo? method, object?[]? args) {
            if (method?.Name == nameof(IClientNetManager.ClientSendMessage))
                Sent.Add(((MsgSelectStatPanel)args![0]!).StatPanel);

            return null;
        }
    }

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real ones need a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
        var netManager = DispatchProxy.Create<IClientNetManager, FakeNetManager>();
        ((FakeNetManager)(object)netManager).Sent = _sent;
        IoCManager.RegisterInstance<IClientNetManager>(netManager, true);
    }

    [OneTimeSetUp]
    public void Setup() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();

        // An empty one, as there's nothing to load it with
        IoCManager.Resolve<IResourceCache>().CacheResource("/Textures/Interface/PanelBorder.png", new TextureResource());
    }

    [SetUp]
    public void CreateInfo() {
        var parser = new DMFParser(new DMFLexer(Skin), IoCManager.Resolve<ISerializationManager>());
        var window = new ControlWindow(parser.Interface().WindowDescriptors.Single());
        _info = new ControlInfo(new ControlDescriptorInfo(), window);
        _sent.Clear();
    }

    /// <summary>What a Stat() that adds these panels sends</summary>
    private void Stat(params string[] panels) {
        var message = new MsgUpdateStatPanels(new());
        foreach (var panel in panels)
            message.StatPanels.Add(panel, []);

        _info.UpdateStatPanels(message);
    }

    private void AssertOnTop(string panel) {
        var tabs = _info.UIElement.Children.OfType<TabContainer>().Single();
        Assert.Multiple(() => {
            Assert.That(tabs.GetActualTabTitle(tabs.CurrentTab), Is.EqualTo(panel), "The wrong tab is highlighted");
            Assert.That(Enumerable.Range(0, tabs.ChildCount).Where(tab => tabs.GetChild(tab).Visible).Select(tabs.GetActualTabTitle),
                Is.EqualTo(new[] { panel }), "The wrong panel is showing");
            Assert.That(_sent.LastOrDefault(), Is.EqualTo(panel), "The server sends the lines of another panel");
        });
    }

    [Test]
    public void FirstStatPanelIsTheDefault() {
        _info.CreateVerbPanel("Admin");
        Stat("Status", "MC");
        AssertOnTop("Status");
        Assert.That(_sent, Is.EqualTo(new[] { "Status" }));
    }

    /// <summary>A player can join before the game has any stat panels</summary>
    [Test]
    public void StatPanelsReplaceAVerbPanelNobodyChose() {
        _info.CreateVerbPanel("OOC");
        Stat();
        AssertOnTop("OOC");

        _info.CreateVerbPanel("Admin");
        Stat("Status", "MC");
        AssertOnTop("Status");

        // The same once they're all gone
        Stat();
        AssertOnTop("Admin");
        Stat("Status");
        AssertOnTop("Status");
    }

    /// <summary>vgstation13 does this when a turf is alt-clicked</summary>
    [Test]
    public void PanelChosenBeforeItIsAddedGoesOnTop() {
        _info.CreateVerbPanel("Admin");
        Stat("Status", "MC");
        _info.SelectStatPanel("floor");
        AssertOnTop("Status");

        Stat("Status", "MC", "floor");
        AssertOnTop("floor");

        // The game stops adding it: the first one takes its place
        Stat("Status", "MC");
        AssertOnTop("Status");

        // It was only chosen once
        Stat("Status", "MC", "floor");
        AssertOnTop("Status");
    }

    [Test]
    public void PanelStaysOnTopAsOthersComeAndGo() {
        Stat("Status", "MC");
        _info.CreateVerbPanel("Admin");
        _info.CreateVerbPanel("OOC");
        _info.SelectStatPanel("OOC");
        AssertOnTop("OOC");

        Stat("Status", "MC", "floor");
        AssertOnTop("OOC");

        _info.CreateVerbPanel("Fun");
        AssertOnTop("OOC");

        Stat("Status");
        AssertOnTop("OOC");
    }

    [Test]
    public void PlayersChoiceReplacesTheGames() {
        Stat("Status", "MC");
        _info.SelectStatPanel("floor");
        _info.UIElement.Children.OfType<TabContainer>().Single().CurrentTab = 1; // As a click on the tab does
        AssertOnTop("MC");

        Stat("Status", "MC", "floor");
        AssertOnTop("MC");
    }
}
