using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenDreamClient.Interface;
using OpenDreamClient.Interface.Controls;
using OpenDreamClient.Interface.Controls.UI;
using OpenDreamShared.Interface.DMF;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Serialization.Manager;
using Robust.UnitTesting;

namespace Content.Tests;

/// <summary>
/// INPUT controls with multi-line = true, like vgstation13's telecomms script editor
/// </summary>
[TestFixture]
public sealed class MultiLineInputTests : ContentUnitTest {
    public override UnitTestProject Project => UnitTestProject.Client;

    private const string Skin = """
                                window "editor"
                                	elem "editor"
                                		type = MAIN
                                		pos = 0,0
                                		size = 640x480
                                		is-pane = true
                                	elem "code"
                                		type = INPUT
                                		pos = 0,0
                                		size = 640x240
                                		text = "start"
                                		command = "cancel"
                                		multi-line = true
                                	elem "line"
                                		type = INPUT
                                		pos = 0,240
                                		size = 640x20
                                """;

    protected override void OverrideIoC() {
        base.OverrideIoC();

        // The real one needs a running client
        IoCManager.Register<IDreamInterfaceManager, DummyDreamInterfaceManager>(overwrite: true);
    }

    [OneTimeSetUp]
    public void InitializeSerialization() {
        // RobustUnitTest leaves it uninitialized
        IoCManager.Resolve<ISerializationManager>().Initialize();
    }

    private static InterfaceControl CreateInput(string id) {
        var parser = new DMFParser(new DMFLexer(Skin), IoCManager.Resolve<ISerializationManager>());
        var window = new ControlWindow(parser.Interface().WindowDescriptors.Single());
        Assert.That(parser.Errors, Is.Empty);

        window.CreateChildControls();
        return window.ChildControls.Single(control => control.Id.Value == id);
    }

    private static string GetText(InterfaceControl input) {
        Assert.That(input.TryGetProperty("text", out var text), Is.True);
        return text!.AsRaw();
    }

    [Test]
    public void KeepsLineBreaks() {
        var input = CreateInput("code");
        Assert.That(input.UIElement.Children.Single(), Is.InstanceOf<TextEdit>());
        Assert.That(GetText(input), Is.EqualTo("start"));

        input.SetProperty("text", "first\nsecond\n\nfourth", manualWinset: true);
        Assert.That(GetText(input), Is.EqualTo("first\nsecond\n\nfourth"));

        // Changing something else must not take away what the player typed
        input.SetProperty("background-color", "#102030", manualWinset: true);
        Assert.That(GetText(input), Is.EqualTo("first\nsecond\n\nfourth"));
        Assert.That(((StyleBoxBevel)((PanelContainer)input.UIElement).PanelOverride!).Background, Is.EqualTo(Color.FromHex("#102030")));
    }

    [Test]
    public void PastedLineBreaks() {
        var input = CreateInput("code");

        input.SetProperty("text", "", manualWinset: true);
        ((TextEdit)input.UIElement.Children.Single()).InsertAtCursor("first\r\nsecond\r\n");
        Assert.That(GetText(input), Is.EqualTo("first\nsecond\n"));
    }

    [Test]
    public void SingleLineByDefault() {
        Assert.That(CreateInput("line").UIElement, Is.InstanceOf<LineEdit>());
    }

    /// <summary>
    /// The engine's text boxes only do what keybinds.yml has a key for. Without TextNewline, Enter did nothing in a multi-line one.
    /// Ctrl+Backspace and Ctrl+Delete stay unbound and delete one character: the engine's TextWordBackspace does nothing at the
    /// end of a multi-line box's text.
    /// </summary>
    [Test]
    public void EveryTextKeyFunctionIsBound() {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Resources", "keybinds.yml")))
            directory = directory.Parent;

        var keybinds = File.ReadAllText(Path.Combine(directory.FullName, "Resources", "keybinds.yml"));
        var bound = new Regex(@"- function: (\w+)").Matches(keybinds).Select(match => match.Groups[1].Value).ToHashSet();
        var textFunctions = typeof(EngineKeyFunctions).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => ((BoundKeyFunction)field.GetValue(null)!).FunctionName)
            .Where(function => function.StartsWith("Text") && function is not ("TextWordBackspace" or "TextWordDelete"))
            .ToList();

        Assert.That(textFunctions, Is.Not.Empty);
        Assert.That(textFunctions.Where(function => !bound.Contains(function)), Is.Empty);
    }
}
